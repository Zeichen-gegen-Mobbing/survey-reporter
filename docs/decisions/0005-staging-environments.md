# 0005: Staging environments for pull requests

- **Status:** proposed
- **Date:** 2026-12-24
- **Issue:** #24

## Context

Deployments can only be tested on `main`, because `production` is the only environment ([0004](0004-infrastructure-access.md)). #24 asks for deployments from pull requests, so infrastructure and app can be tested on real Azure resources before the merge.

## Proposal (maintainer's suggestion in the review of this record)

- **One staging resource group**, created by the bootstrap like the production one. Each pull request automatically applies its own set of resources into it (its own state workspace) and destroys them when the pull request closes.
- **CI** uses the ephemeral-environment pattern of [dflook/terraform-github-actions](https://github.com/dflook/terraform-github-actions#ephemeral-test-environments). On `pull_request`, `tofu-new-workspace` and `tofu-apply` (with `auto_approve`) run, then the tests run against the outputs. On `pull_request: closed`, `tofu-destroy-workspace` runs. There is no manual approval.
- **Triggers:** only `pull_request` (including `closed`), never `pull_request_target` or `workflow_run`. In the staging workflow, only the apply and destroy jobs get `id-token: write`, and `pull-requests: write` only if dflook needs it.
- **LamaPoll** is replaced by a stub in staging, because LamaPoll offers no synthetic data. The stub replaces only the LamaPoll client in the hosting or test wiring, never the business logic (NFR-11). Staging never gets the production key.
- **No redeploy** of `main` to staging.

Alternatives (not proposed): a standing `stg` environment shared by all pull requests (one at a time, leftovers between pull requests) and Static Web App preview environments (frontend only, because Flex Consumption has no deployment slots).

## What `infra/` needs to run several times side by side

- **Resource group:** `main.tf` derives the group from `environment`. A per-PR environment needs a variable for the shared staging group.
- **Names:** global names (storage, Key Vault, Function App) have a random suffix. The others (`asp-`, `log-`, `appi-`, `stapp-`, app registration names) differ only by `environment`, which allows 2–4 characters, so `p` plus the pull request number works up to #999.
- **Key Vault:** `prevent_destroy` blocks the destroy. With purge protection (90 days) and `purge_soft_delete_on_destroy = false` (`infra/key_vault.tf`, `infra/providers.tf`), every closed pull request would also leave a soft-deleted vault for 90 days. With the stub, staging may need no vault, or one without these settings.
- **App registrations:** created per environment (`entra.tf`), so CI needs `Application.ReadWrite.OwnedBy` (tenant-wide right to create app registrations). The alternative is shared staging registrations from the bootstrap, but each pull request's frontend URL still has to be added as a redirect URI.
- **Static Web Apps Free:** 10 apps per subscription, including production ([quotas](https://learn.microsoft.com/azure/static-web-apps/quotas)), so at most 9 pull request environments at once.
- **Bootstrap:** staging resource group, a `tfstate-stg` container, a staging identity and GitHub environment, and the production role assignment condition extended to exclude it. The state resource group name has no environment in it, so the bootstrap must be extended, not re-run with `stg`.

## Risks and open points

- Automatic runs give pull request code the staging identity without approval. Forks get no OIDC token. Branches in this repository get one. Dependabot possibly does too: its runs can raise `GITHUB_TOKEN` permissions ([docs](https://docs.github.com/code-security/dependabot/troubleshooting-dependabot/troubleshooting-dependabot-on-github-actions)), but an OIDC token for them isn't verified. So the job should exclude Dependabot.
- So the staging identity may hold roles only on the staging resource group and `tfstate-stg`, never on production, and staging must never hold real data.
- Its only federated credential subject is exactly `<immutable prefix>:environment:<staging environment>`, never `:pull_request` (which the plan identity already trusts, `infra/bootstrap/identities.tf`) or a wildcard.
- With per-PR app registrations, unreviewed pull request code gets the tenant-wide `Application.ReadWrite.OwnedBy`; shared staging registrations from the bootstrap avoid that. The staging identity never owns production registrations, and the production API never pre-authorizes staging clients.
- A staging frontend could obtain a production token from a maintainer who signs in there. This needs either an `azp` check in the production API (open in #2) or staging testers without a production role.
- A missed or failed close event leaves resources behind, which costs money and uses one of the Static Web App slots. A scheduled sweep would catch this.
- A run can also create access outside its state (role assignments, identities, federated credentials, deployment tokens). The sweep has to remove these too, and the staging identity must not be able to assign roles outside the staging resource group.
- The dflook actions are third-party: they must be SHA-pinned and on the repository's action allowlist, which the maintainer changes.

## Open questions

1. App registrations: per pull request (CI gets `Application.ReadWrite.OwnedBy`) or shared staging registrations from the bootstrap?
2. Sign-in in staging: which test accounts, and the `azp` check or testers without a production role?
3. Key Vault in staging: none (stub) or a vault without purge protection?
4. dflook actions (allowlist) or the plain `tofu` commands the repository already uses?
5. Cleanup of leftovers: a scheduled sweep, or by hand?
