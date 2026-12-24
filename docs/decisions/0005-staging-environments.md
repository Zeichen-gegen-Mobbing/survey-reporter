# ADR-0005: Staging environments for pull requests

**Date**: 2026-12-24
**Status**: accepted
**Deciders**: maintainer

## Context

Deployments can only be tested on `main`, because `production` is the only environment ([0004](0004-infrastructure-access.md)). #24 asks for deployments from pull requests, so infrastructure and app can be tested on real Azure resources before the merge. LamaPoll offers no synthetic data, and staging must never get the production key.

## Decision

Each pull request that changes more than docs or agent files automatically creates its own environment (its own state workspace) in one staging resource group with the [dflook ephemeral-environment actions](https://github.com/dflook/terraform-github-actions#ephemeral-test-environments) and destroys it on close; staging jobs use only the `pull_request` trigger, never `pull_request_target` or `workflow_run`, and `main` isn't redeployed to staging. LamaPoll is replaced by a fake LamaPoll API, a separate Function App whose base URL the app reads from configuration. Each environment creates its own app registrations like production, and a workflow step assigns a dedicated test account to the API's app role with `Application.ReadWrite.OwnedBy`. OpenTofu doesn't assign it, because the state and the public log could then contain the account's display name ([docs](https://registry.terraform.io/providers/hashicorp/azuread/latest/docs/resources/app_role_assignment#attributes-reference)).

## Alternatives Considered

### Alternative 1: Standing `stg` environment shared by all pull requests
- **Pros**: fixed resources, nothing to destroy
- **Cons**: one pull request at a time; leftovers between pull requests
- **Why not**: no parallel testing

### Alternative 2: Static Web App preview environments
- **Pros**: no extra resources
- **Cons**: frontend only; Flex Consumption has no deployment slots ([docs](https://learn.microsoft.com/azure/azure-functions/flex-consumption-plan#considerations))
- **Why not**: the API can't be tested per pull request

### Alternative 3: LamaPoll stub in the app
- **Pros**: no extra Function App
- **Cons**: code changes in the hosting wiring (never in the business logic, NFR-11); the real HTTP client isn't tested
- **Why not**: the fake API needs no code changes

## Consequences

### Positive
- Infrastructure and app are tested on real Azure resources before the merge, in the same EU regions as production (NFR-23).

### Negative
- At most three environments exist at a time, because Static Web Apps Free allows 10 apps per subscription ([quotas](https://learn.microsoft.com/azure/static-web-apps/quotas)) and the subscription already has others; a CI check before creating a workspace enforces this: the staging job of a fourth pull request fails, but it isn't a required check. It is no security control, because pull request code can change the check.
- An environment stays if its pull request is closed with a merge conflict, because GitHub then runs no `pull_request` workflows ([docs](https://docs.github.com/actions/reference/workflows-and-actions/events-that-trigger-workflows#pull_request)); there is no automatic cleanup.
- The existing infrastructure workflow switches to the dflook actions too, including their plan comment, which requires extra work. That comment can show the subscription and tenant IDs, which today's workflow replaces, because GitHub masks secrets only in logs (to be verified before the switch).
- Cost (NFR-51): up to three environments with two Flex Consumption Function Apps each (API and fake API). These scale to zero and share the subscription's free grant ([pricing](https://azure.microsoft.com/pricing/details/functions/)). Storage, Key Vault and logs are billed per use, and logs are capped at 0.1 GB per day per environment; exact prices are not verified.
- `infra/` must run several times side by side:
  - `environment` stays `stg`; a new optional name suffix (the pull request number) goes into every resource and app registration name. In the Key Vault name (at most 24 characters), the suffix replaces the region: `kv-survrep-stg<suffix>-<random>`. The Log Analytics workspace also gets the random suffix, because a deleted workspace reserves its name for 14 days ([docs](https://learn.microsoft.com/azure/azure-monitor/logs/delete-workspace));
  - each pull request environment gets a Key Vault with a random secret in place of the LamaPoll key, so the Key Vault access is tested like in production. In staging, the vault has no purge protection and no `prevent_destroy` (switchable since [OpenTofu 1.12](https://github.com/opentofu/opentofu/blob/v1.12/CHANGELOG.md)). Vaults aren't purged (`purge_soft_delete_on_destroy` stays `false`, no subscription role), so each closed environment leaves a soft-deleted vault for the retention period (at least 7 days, [docs](https://learn.microsoft.com/azure/key-vault/general/soft-delete-overview)). Its name stays reserved meanwhile, so each new workspace gets a new random name suffix;
  - the staging identity gets `Application.ReadWrite.OwnedBy`, which lets it create applications and manage those it owns ([docs](https://learn.microsoft.com/graph/permissions-reference)). For assigning users to an app role, Graph lists `AppRoleAssignment.ReadWrite.All` (with `Application.Read.All`) or broader permissions, but not `OwnedBy` ([docs](https://learn.microsoft.com/graph/api/serviceprincipal-post-approleassignedto)), so the first staging run tests whether `OwnedBy` is enough. `AppRoleAssignment.ReadWrite.All` is no option: it covers "application assignments for any app" and grants to "any API (including Microsoft Graph)" ([permissions reference](https://learn.microsoft.com/graph/permissions-reference)), so pull request code could reach production data and tenant admin.
- The bootstrap adds a staging resource group, a `tfstate-stg` container, a staging identity and a GitHub environment (for `refs/pull/*/merge`, and for `main`, because a merged pull request runs its `closed` workflow there, [docs](https://docs.github.com/actions/reference/workflows-and-actions/events-that-trigger-workflows#pull_request)), grants the staging identity Key Vault Secrets Officer on the staging resource group (to write the random secret, a data-plane action), and extends the production ABAC condition to exclude the staging identity. It must be extended, not re-run, because the state resource group name has no environment in it.

### Risks
- Pull request code gets the staging identity without approval (in a public repository, forks can't get write access, including `id-token`, [docs](https://docs.github.com/actions/reference/workflows-and-actions/workflow-syntax#changing-the-permissions-in-a-forked-repository)). Mitigation: Contributor and RBAC Administrator (with a condition like production's: only the roles staging needs, only `ServicePrincipal`, never the CI identities) only on the staging resource group, blob data access only on the `tfstate-stg` container (never on the storage account, which also holds the production and bootstrap state), and no real data in staging.
- The dflook actions are third-party. Mitigation: use the published action repositories (e.g. `dflook/tofu-apply`), whose image is pinned by digest ([action.yaml](https://github.com/dflook/tofu-apply/blob/v2/action.yaml)), not the monorepo subdirectories, which build `FROM danielflook/terraform-github-actions-base:latest` ([Dockerfile](https://github.com/dflook/terraform-github-actions/blob/main/image/Dockerfile)); SHA-pinned and on the repository's action allowlist.
