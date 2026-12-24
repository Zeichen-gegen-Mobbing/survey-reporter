# ADR-0005: Staging environments for pull requests

**Date**: 2026-12-24
**Status**: proposed
**Deciders**: maintainer

## Context

Deployments can only be tested on `main`, because `production` is the only environment ([0004](0004-infrastructure-access.md)). #24 asks for deployments from pull requests, so infrastructure and app can be tested on real Azure resources before the merge. LamaPoll offers no synthetic data, and staging must never get the production key.

## Decision

Each pull request automatically creates its own environment (its own state workspace) in one staging resource group with the [dflook ephemeral-environment actions](https://github.com/dflook/terraform-github-actions#ephemeral-test-environments) and destroys it on close; staging jobs use only the `pull_request` trigger, never `pull_request_target` or `workflow_run`, and `main` isn't redeployed to staging. LamaPoll is replaced by a fake LamaPoll API, a separate Function App whose base URL the app reads from configuration. Each environment creates its own app registrations like production, and a configurable set of user IDs gets the API's app role (how: see the open question).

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
- At most three environments exist at a time, because Static Web Apps Free allows 10 apps per subscription ([quotas](https://learn.microsoft.com/azure/static-web-apps/quotas)) and the subscription already has others; a CI check before creating a workspace enforces this (not designed yet). It is no security control, because pull request code can change the check.
- The existing infrastructure workflow switches to the dflook actions too requires extra work.
- Cost (NFR-51): up to three environments with two Flex Consumption Function Apps each (API and fake API). These scale to zero and share the subscription's free grant ([pricing](https://azure.microsoft.com/pricing/details/functions/)). Storage, Key Vault and logs are billed per use, and logs are capped at 0.1 GB per day per environment; exact prices are not verified.
- `infra/` must run several times side by side:
  - `environment` stays `stg`; a new optional name suffix (the pull request number) goes into every resource and app registration name. The Key Vault name already has 23 of its 24 characters (`kv-survrep-stg-gwc-` plus the random suffix), so it needs a shorter scheme;
  - each pull request environment gets a Key Vault with a random secret in place of the LamaPoll key, so the Key Vault access is tested like in production. In staging, the vault has no purge protection and no `prevent_destroy`, and the destroy purges it: azurerm `purge_soft_delete_on_destroy` ([docs](https://registry.terraform.io/providers/hashicorp/azurerm/latest/docs/guides/features-block)) is `true` in staging and stays `false` in `prd` (`infra/providers.tf`); how to switch both per environment is not verified. Only "the subscription owner or a user with the 'Key Vault Purge Operator'" role can purge ([soft delete](https://learn.microsoft.com/azure/key-vault/general/soft-delete-overview)), and the deleted vault sits at subscription level ([REST](https://learn.microsoft.com/rest/api/keyvault/keyvault/vaults/purge-deleted)), so the staging identity needs that role on the subscription (scope inferred, not tested), an exception to 0004's rule against subscription roles. Its cost: unreviewed pull request code could permanently purge any soft-deleted vault in the subscription without purge protection, including other workloads' vaults (the production vault has purge protection). Alternative (not verified): skip purging, accept the 7-day retention and avoid name collisions on re-create; azurerm recovers soft-deleted vaults by default (`recover_soft_deleted_key_vaults`);
  - the staging identity gets `Application.ReadWrite.OwnedBy`, which lets it create applications and manage those it owns ([docs](https://learn.microsoft.com/graph/permissions-reference)). For assigning users to an app role, Graph lists `AppRoleAssignment.ReadWrite.All` (with `Application.Read.All`) or broader permissions such as `Application.ReadWrite.All`, but not `Application.ReadWrite.OwnedBy` ([docs](https://learn.microsoft.com/graph/api/serviceprincipal-post-approleassignedto)). That permission "allows the app to manage permission grants for application permissions to any API (including Microsoft Graph) and application assignments for any app, without a signed-in user" ([permissions reference](https://learn.microsoft.com/graph/permissions-reference)). With it, unreviewed pull request code could add any user to the production API's `SocialVisionary` role (a path to production survey data) and grant itself e.g. `RoleManagement.ReadWrite.Directory` (tenant admin), which voids the staging mitigation below. Production doesn't assign users in OpenTofu; they are assigned by hand (`infra/entra.tf`).
- The bootstrap adds a staging resource group, a `tfstate-stg` container, a staging identity and GitHub environment, grants the staging identity Key Vault Secrets Officer on the staging resource group (to write the random secret, a data-plane action), and extends the production ABAC condition to exclude the staging identity. It must be extended, not re-run, because the state resource group name has no environment in it.

### Risks
- Pull request code gets the staging identity without approval (in a public repository, forks can't get write access, including `id-token`, [docs](https://docs.github.com/actions/reference/workflows-and-actions/workflow-syntax#changing-the-permissions-in-a-forked-repository)). Mitigation: Contributor and RBAC Administrator (with a condition like production's: only the roles staging needs, only `ServicePrincipal`, never the CI identities) only on the staging resource group, blob data access only on the `tfstate-stg` container (never on the storage account, which also holds the production and bootstrap state), and no real data in staging.
- The dflook actions are third-party. Mitigation: use the published action repositories (e.g. `dflook/tofu-apply`), whose image is pinned by digest ([action.yaml](https://github.com/dflook/tofu-apply/blob/v2/action.yaml)), not the monorepo subdirectories, which build `FROM danielflook/terraform-github-actions-base:latest` ([Dockerfile](https://github.com/dflook/terraform-github-actions/blob/main/image/Dockerfile)); SHA-pinned and on the repository's action allowlist.

## Open questions

1. Assigning the user IDs: by hand per environment like production, or try `Application.ReadWrite.OwnedBy` in the first staging run (not documented to work)? Granting `AppRoleAssignment.ReadWrite.All` instead would give unreviewed pull request code a path to production data and tenant admin (see above).
2. Purging staging vaults: accept the subscription-wide Key Vault Purge Operator role, or skip purging?
