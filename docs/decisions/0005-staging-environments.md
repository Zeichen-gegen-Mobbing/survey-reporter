# ADR-0005: Staging environments for pull requests

**Date**: 2026-12-24
**Status**: proposed
**Deciders**: maintainer

## Context

Deployments can only be tested on `main`, because `production` is the only environment ([0004](0004-infrastructure-access.md)). #24 asks for deployments from pull requests, so infrastructure and app can be tested on real Azure resources before the merge. LamaPoll offers no synthetic data, and staging must never get the production key.

## Decision

- One staging resource group, created by the bootstrap. Each pull request automatically applies its own resources into it (its own state workspace) and destroys them when it closes.
- CI uses the ephemeral-environment pattern of [dflook/terraform-github-actions](https://github.com/dflook/terraform-github-actions#ephemeral-test-environments): `tofu-new-workspace` and `tofu-apply` (`auto_approve`) on `pull_request`, then tests against the outputs; `tofu-destroy-workspace` on `pull_request: closed`. Only `pull_request` triggers; in the staging workflow only the apply and destroy jobs get `id-token: write`. The existing infrastructure workflow switches to the dflook actions too (a later change).
- LamaPoll is replaced by a fake LamaPoll API, a separate Function App in each pull request environment. The app gets the LamaPoll base URL from configuration, so the app code doesn't change.
- The bootstrap creates one staging API app registration, assigns a configurable set of user IDs to its app role and makes the staging identity an owner. Each pull request creates only its frontend registration and pre-authorizes it on that API.
- No redeploy of `main` to staging.

## Alternatives Considered

### Standing `stg` environment shared by all pull requests
- **Pros**: fixed resources, nothing to destroy
- **Cons**: one pull request at a time; leftovers between pull requests
- **Why not**: no parallel testing

### Static Web App preview environments
- **Pros**: no extra resources
- **Cons**: frontend only; Flex Consumption has no deployment slots
- **Why not**: the API can't be tested per pull request

### LamaPoll stub in the app
- **Pros**: no extra Function App
- **Cons**: code changes in the hosting wiring (never in the business logic, NFR-11); the real HTTP client isn't tested
- **Why not**: the fake API needs no code changes

## Consequences

### Positive
- Infrastructure and app are tested on real Azure resources before the merge.

### Negative
- `infra/` must run several times side by side:
  - `environment` stays `stg`; a new optional name suffix (the pull request number) goes into every resource and app registration name. The Key Vault name already has 23 of its 24 characters (`kv-survrep-stg-gwc-` plus the random suffix), so it needs a shorter scheme;
  - each pull request environment gets a Key Vault with a random secret in place of the LamaPoll key, so the Key Vault access is tested like in production. In staging, the vault has no `prevent_destroy` and no purge protection. Soft delete can't be turned off, so each closed pull request leaves a soft-deleted vault for the retention period (at least 7 days, [docs](https://learn.microsoft.com/azure/key-vault/general/soft-delete-overview));
  - the staging identity gets `Application.ReadWrite.OwnedBy`, which lets it create applications and manage those it owns ([docs](https://learn.microsoft.com/graph/permissions-reference)). Assigning users needs `AppRoleAssignment.ReadWrite.All` ([docs](https://learn.microsoft.com/graph/api/serviceprincipal-post-approleassignedto)), which "allows the app to manage permission grants for application permissions to any API (including Microsoft Graph)". Pull request code could grant itself any Graph permission, so only the bootstrap assigns users. All pull request APIs share the staging API registration, so a staging token works on every pull request environment;
  - Static Web Apps Free allows 10 apps per subscription ([quotas](https://learn.microsoft.com/azure/static-web-apps/quotas)) and the subscription already has others, so at most three pull request environments exist at a time.
- The bootstrap needs a staging resource group, a `tfstate-stg` container, a staging identity and GitHub environment, and must be extended, not re-run: the state resource group name has no environment in it.

### Risks
- Pull request code gets the staging identity without approval (forks get no OIDC token). Mitigation: Contributor and Role Based Access Control Administrator only on the staging resource group (plus `tfstate-stg`), the production ABAC condition also excludes the staging identity, a federated credential only for `environment:<staging>`, and no real data in staging.
- The dflook actions are third-party. Mitigation: SHA-pinned and on the repository's action allowlist.
