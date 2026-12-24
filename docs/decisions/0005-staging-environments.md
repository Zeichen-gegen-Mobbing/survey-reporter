# ADR-0005: Staging environments for pull requests

**Date**: 2026-12-24
**Status**: proposed
**Deciders**: maintainer

## Context

Deployments can only be tested on `main`, because `production` is the only environment ([0004](0004-infrastructure-access.md)). #24 asks for deployments from pull requests, so infrastructure and app can be tested on real Azure resources before the merge. LamaPoll offers no synthetic data, and staging must never get the production key.

## Decision

- One staging resource group, created by the bootstrap. Each pull request automatically applies its own resources into it (its own state workspace) and destroys them when it closes.
- CI uses the ephemeral-environment pattern of [dflook/terraform-github-actions](https://github.com/dflook/terraform-github-actions#ephemeral-test-environments): `tofu-new-workspace` and `tofu-apply` (`auto_approve`) on `pull_request`, then tests against the outputs; `tofu-destroy-workspace` on `pull_request: closed`. Only `pull_request` triggers; in the staging workflow only the apply and destroy jobs get `id-token: write`.
- LamaPoll is replaced by a fake LamaPoll API, a separate Function App in each pull request environment. The app gets the LamaPoll base URL from configuration, so the app code doesn't change.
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
  - the Key Vault has `prevent_destroy` and purge protection with `purge_soft_delete_on_destroy = false`, so each closed pull request would leave a soft-deleted vault for 90 days;
  - each pull request creates its own app registrations, so the staging identity gets `Application.ReadWrite.OwnedBy`;
  - Static Web Apps Free allows 10 apps per subscription ([quotas](https://learn.microsoft.com/azure/static-web-apps/quotas)) and the subscription already has others, so at most three pull request environments exist at a time.
- The bootstrap needs a staging resource group, a `tfstate-stg` container, a staging identity and GitHub environment, and must be extended, not re-run: the state resource group name has no environment in it.

### Risks
- Pull request code gets the staging identity without approval (forks get no OIDC token). Mitigation: roles only on the staging resource group and `tfstate-stg`, a federated credential only for `environment:<staging>`, and no real data in staging.
- Dependabot runs can raise `GITHUB_TOKEN` permissions ([docs](https://docs.github.com/code-security/dependabot/troubleshooting-dependabot/troubleshooting-dependabot-on-github-actions)); an OIDC token for them isn't verified. Mitigation: exclude Dependabot in the job.
- A staging frontend could obtain a production token from a maintainer who signs in there. Mitigation: an `azp` check in the production API (open in #2) or staging testers without a production role.
- A missed close event leaves resources behind; a run can create access outside its state. Mitigation: a scheduled sweep.
- The dflook actions are third-party. Mitigation: SHA-pinned and on the repository's action allowlist.

## Open questions

1. App registrations: per pull request or shared staging registrations from the bootstrap?
2. Sign-in in staging: which test accounts?
3. Key Vault in staging: none or one without purge protection?
4. dflook actions or the plain `tofu` commands?
5. Cleanup of leftovers: a scheduled sweep, or by hand?
