# ADR-0005: Staging environments for pull requests

**Date**: 2026-12-24
**Status**: proposed
**Deciders**: maintainer

## Context

Deployments can only be tested on `main`, because `production` is the only environment ([0004](0004-infrastructure-access.md)). #24 asks for deployments from pull requests, so infrastructure and app can be tested on real Azure resources before the merge. LamaPoll offers no synthetic data, and staging must never get the production key.

## Decision

- Each pull request automatically applies its own environment (own state workspace) into one staging resource group and destroys it on close. At most three exist at a time; a CI check before creating a workspace enforces this (not designed yet).
- CI uses the [dflook ephemeral-environment actions](https://github.com/dflook/terraform-github-actions#ephemeral-test-environments) (`tofu-new-workspace`, `tofu-apply`, `tofu-destroy-workspace`), triggered only by `pull_request`. The existing infrastructure workflow switches to them too (a later change).
- LamaPoll is replaced by a fake LamaPoll API, a separate Function App in each pull request environment; the app gets the LamaPoll base URL from configuration.
- The bootstrap creates one staging API app registration, assigns a configurable set of user IDs to its app role and makes the staging identity an owner. Each pull request creates only its frontend registration and pre-authorizes it on that API.
- No redeploy of `main` to staging.

## Alternatives Considered

### Standing `stg` environment shared by all pull requests
- **Pros**: fixed resources, nothing to destroy
- **Cons**: one pull request at a time; leftovers between pull requests
- **Why not**: no parallel testing

### Static Web App preview environments
- **Pros**: no extra resources
- **Cons**: frontend only; Flex Consumption has no deployment slots ([docs](https://learn.microsoft.com/azure/azure-functions/flex-consumption-plan#considerations))
- **Why not**: the API can't be tested per pull request

### LamaPoll stub in the app
- **Pros**: no extra Function App
- **Cons**: code changes in the hosting wiring (never in the business logic, NFR-11); the real HTTP client isn't tested
- **Why not**: the fake API needs no code changes

## Consequences

### Positive
- Infrastructure and app are tested on real Azure resources before the merge, in the same EU regions as production (NFR-23).

### Negative
- Cost (NFR-51): up to three environments with two Flex Consumption Function Apps each (API and fake API). These scale to zero and share the subscription's free grant. Storage, Key Vault and logs (0.1 GB daily cap each) are billed per use; exact prices are not verified.
- `infra/` must run several times side by side:
  - `environment` stays `stg`; a new optional name suffix (the pull request number) goes into every resource name and the frontend registration name. In staging, `entra.tf` uses the bootstrap's API registration instead of creating one (not designed yet). The Key Vault name already has 23 of its 24 characters (`kv-survrep-stg-gwc-` plus the random suffix), so it needs a shorter scheme;
  - each pull request environment gets a Key Vault with a random secret in place of the LamaPoll key, so the Key Vault access is tested like in production. In staging, the vault has no purge protection and no `prevent_destroy`; how to switch `prevent_destroy` per environment is not verified. Soft delete can't be turned off, so each closed pull request leaves a soft-deleted vault for the retention period (at least 7 days, [docs](https://learn.microsoft.com/azure/key-vault/general/soft-delete-overview));
  - the staging identity gets `Application.ReadWrite.OwnedBy`, which lets it create applications and manage those it owns ([docs](https://learn.microsoft.com/graph/permissions-reference)). Assigning users needs `AppRoleAssignment.ReadWrite.All` ([docs](https://learn.microsoft.com/graph/api/serviceprincipal-post-approleassignedto)), which "allows the app to manage permission grants for application permissions to any API (including Microsoft Graph)". Pull request code could grant itself any Graph permission, so only the bootstrap assigns users. All pull request APIs share the staging API registration, so a staging token works on every pull request environment;
  - Static Web Apps Free allows 10 apps per subscription ([quotas](https://learn.microsoft.com/azure/static-web-apps/quotas)), and the subscription already has others, hence the limit of three.
- The bootstrap adds a staging resource group, a `tfstate-stg` container, a staging identity and GitHub environment. It must be extended, not re-run, because the state resource group name has no environment in it.

### Risks
- Pull request code gets the staging identity without approval (forks get no OIDC token: their write permissions, including `id-token`, become read-only, [docs](https://docs.github.com/actions/reference/workflows-and-actions/workflow-syntax)). Mitigation: Contributor and Role Based Access Control Administrator only on the staging resource group (plus `tfstate-stg`), the production ABAC condition also excludes the staging identity, a federated credential only for `environment:<staging>`, `id-token: write` only in the apply and destroy jobs, and no real data in staging.
- The dflook actions are third-party. Mitigation: SHA-pinned and on the repository's action allowlist.
