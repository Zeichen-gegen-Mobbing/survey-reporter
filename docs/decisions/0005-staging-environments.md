# 0005: Staging environments for pull requests

- **Status:** proposed
- **Date:** 2026-12-23
- **Issue:** #24

## Context

Infrastructure and app changes can only be tested after they reach `main`: the `production` environment is the only one, and only `main` may deploy to it ([0004](0004-infrastructure-access.md)). #24 asks for deployments from pull requests, either to an ephemeral environment per pull request that is destroyed afterwards, or to standing environments that pull requests use.

The maintainer asked for this proposed decision record first. No infrastructure or workflow code changes until the maintainer chooses an option.

Constraints:

- **NFR-51:** Functions + static website within the existing Azure grant, no always-on hosting. [0001](0001-tech-stack.md): free tiers only, a few cents per month for storage and Key Vault are acceptable.
- **NFR-23:** processing in the EU. The Function App runs in `germanywestcentral`; Static Web Apps is only offered in `westeurope` within the EU ([0004](0004-infrastructure-access.md)).
- **NFR-21/22/31/32:** no stored or logged survey data; the LamaPoll API key only in a secret store and never in the client.
- **NFR-34:** only Social Visionaries get access. The `SocialVisionary` app role already exists (`infra/entra.tf`); #2 (in progress) adds MSAL sign-in and the role check in the API.
- **Least privilege** (maintainer's rule) and 0004's rules: no subscription roles, immutable OIDC subjects, bootstrap run by hand.
- **Public repository:** anyone can open a pull request. A deployment from a pull request runs **unreviewed code** with whatever identity and data the environment has.

### Facts that shape the options

Checked against official documentation on 2026-12-23 and 2026-12-24. Nothing was run against Azure.

**Azure Functions (Flex Consumption)**

- **No deployment slots:** "Deployment slots aren't currently supported." A second API version therefore needs a second Function App. ([Flex Consumption plan](https://learn.microsoft.com/azure/azure-functions/flex-consumption-plan#considerations))
- **One app per plan:** "You can only have one app per Flex Consumption plan." Each Function App comes with its own plan; the plan, storage account and Function App exist per environment. (same page)
- **Free grant per subscription:** 250,000 executions and 100,000 GB-s per month "per subscription … across all function apps in that subscription". A staging app shares the grant with production. ([Functions pricing](https://azure.microsoft.com/pricing/details/functions/))
- **Scale to zero:** on-demand billing charges only while functions run. Always-ready instances are billed continuously and have no free grant; the current code uses none. (Flex Consumption plan, Billing)

**Static Web Apps (Free)**

- **Apps:** at most 10 Free apps per subscription. ([quotas](https://learn.microsoft.com/azure/static-web-apps/quotas))
- **Preview environments:** 3 per app on Free (10 on Standard). Total storage 500 MB for all environments, 250 MB per environment. ([quotas](https://learn.microsoft.com/azure/static-web-apps/quotas), [plans](https://learn.microsoft.com/azure/static-web-apps/plans))
- **Kinds:** pull request environments (`<host>-<pr number>.<location>.azurestaticapps.net`, deleted when the pull request closes), branch environments and named environments (`deployment_environment` input of the deploy action, stable URL `<host>-<name>.<location>.azurestaticapps.net`). ([preview environments](https://learn.microsoft.com/azure/static-web-apps/preview-environments), [named environments](https://learn.microsoft.com/azure/static-web-apps/named-environments))
- **Environment names:** the note on the [preview environments](https://learn.microsoft.com/azure/static-web-apps/preview-environments#deployment-types) page, under "Deployment types": "Valid characters for environment names are `0-9`,`a-z`, and `A-Z`. The maximum character string limit allowed is 16."
- **Public:** "Anyone can access the staged versions of your application via their URL, even if your GitHub repo is private." ([review pull requests](https://learn.microsoft.com/azure/static-web-apps/review-publish-pull-requests#limitations))
- **Not geo-distributed:** "Pre-production environments aren't geo-distributed." They are served from the app's location (here `westeurope`, EU). (same page)
- **Cleanup:** `az staticwebapp environment delete --environment-name` deletes one environment. ([az staticwebapp environment](https://learn.microsoft.com/cli/azure/staticwebapp/environment))
- **One deployment token per app:** `az staticwebapp secrets list` and `reset-api-key` take only the app, no environment. The docs show one token used for production and preview deployments. Conclusion (not stated in the docs as such): whoever can deploy a preview environment of an app can also deploy its production environment. ([az staticwebapp secrets](https://learn.microsoft.com/cli/azure/staticwebapp/secrets))

**Entra ID**

- **Redirect URIs:** at most 256 per app registration for single-tenant apps; wildcards are allowed only via the manifest for work or school accounts, and Microsoft "strongly" recommends absolute URIs. Microsoft recommends separate app registrations for development and production. ([redirect URI limits](https://learn.microsoft.com/entra/identity-platform/reply-url))
- **Federated credentials:** at most 20 per app registration; wildcards are not supported in any property. ([workload identity federation considerations](https://learn.microsoft.com/entra/workload-id/workload-identity-federation-considerations))
- **`Application.ReadWrite.OwnedBy`:** "Allows the app to create other applications, and fully manage those applications … It cannot update any apps that it is not an owner of." ([Graph permissions](https://learn.microsoft.com/graph/permissions-reference))

**GitHub Actions**

- **OIDC subject:** a job that references an environment gets the subject `…:environment:<name>`; the `…:pull_request` subject applies "only if the job doesn't reference an environment". ([OIDC reference](https://docs.github.com/actions/reference/security/oidc))
- **Forks:** "secrets are not passed to the runner when a workflow is triggered from a forked repository" (except `GITHUB_TOKEN`, read-only). ([events](https://docs.github.com/actions/reference/workflows-and-actions/events-that-trigger-workflows#pull_request))
- **Dependabot:** the `GITHUB_TOKEN` is read-only by default but can be raised with the `permissions` key; "the only secrets available to the workflow are Dependabot secrets". ([Dependabot on Actions](https://docs.github.com/code-security/dependabot/troubleshooting-dependabot/troubleshooting-dependabot-on-github-actions))
- **Environments:** on GitHub Free, Pro and Team, required reviewers are available for public repositories, with an option to prevent self-review. A deployment branch rule is matched against `GITHUB_REF`; for `pull_request` runs that is `refs/pull/<n>/merge`. ([deployments and environments](https://docs.github.com/actions/reference/workflows-and-actions/deployments-and-environments))

**Key Vault**

- Soft delete is always on for new vaults (7–90 days). With purge protection, a deleted vault can't be purged before the retention ends, and its name stays reserved until then. ([soft delete](https://learn.microsoft.com/azure/key-vault/general/soft-delete-overview))

**This repository**

- The bootstrap creates the state resource group `rg-<workload>-tfstate-<region>` without the environment in its name, and hard-codes the GitHub environment `production` (`infra/bootstrap/locals.tf`, `state.tf`). Running it again with `environment = "stg"` would collide with the production state resources; the bootstrap has to be extended, not re-run.
- The main configuration already takes `environment` (2–4 characters) and derives every name from it. The Key Vault name uses all 24 characters with a 7-character workload and a 4-character environment (`kv-` + 7 + `-` + 4 + `-` + 3 + `-` + 4, `infra/key_vault.tf`).
- The Key Vault has `prevent_destroy`, so `tofu destroy` of an environment fails while the vault is part of it.
- The `tofu-init-backend` action already takes `container` and `key` inputs.

## Options

All options keep production as it is: the production identities, the `production` environment, `tfstate` and the production resource group stay unchanged, except the production apply identity's RBAC condition. The goal is that it can't grant roles to any staging principal; only the allow-list variant fully achieves this (see Security, "Production condition").

### A: Ephemeral environment per pull request

CI creates a full environment for each pull request (Function App with plan and storage, Static Web App, monitoring, app registrations) and destroys it when the pull request closes.

- **Isolation:** every pull request is tested on its own, in parallel. Infrastructure changes are applied from scratch, which also tests a first deployment.
- **Resource group:** a new resource group per pull request needs a subscription role, which 0004 rules out. All pull request environments would share one staging resource group, separated only by names.
- **Names:** `environment` allows 4 characters (e.g. `p123`); pull request numbers above 999 need a shorter scheme or longer limits, and the Key Vault name is already at 24 characters (a shared staging vault avoids this, see below).
- **Static Web Apps:** one Free app per open pull request counts toward the 10 apps per subscription, together with production.
- **Key Vault:** a vault per pull request leaves soft-deleted vaults behind (names reserved for up to 90 days) and conflicts with `prevent_destroy`. A shared staging vault, created once, avoids this.
- **Entra ID:** a new API and frontend app registration per pull request. The staging identity needs `Application.ReadWrite.OwnedBy`, a tenant-wide right to create app registrations, while running unreviewed code. With Entra ID Free, test users must be assigned to each new API enterprise application one by one (NFR-34), or the identity would need a permission to assign them (not researched).
- **State:** one state key per pull request (e.g. `pr-<n>.tfstate`) in a staging container.
- **Cleanup:** a job on `pull_request: closed` runs `tofu destroy`. A failed or skipped destroy leaves resources behind, so a scheduled sweep that compares open pull requests with state keys is also needed. `tofu destroy` removes only what is in the state; resources and role assignments that pull request code created directly need a sweep of the staging resource group as well.
- **Duration:** every new pull request waits for a full apply (Function App, Key Vault references, app registrations).
- **Cost:** idle environments scale to zero; storage, Key Vault and log ingestion are billed per use. Exact prices were not verified (the pricing pages showed no figures). The number of environments isn't bounded except by the Static Web App quota. Each environment has its own Log Analytics workspace with its own daily cap of 0.1 GB (`infra/monitoring.tf`), so the worst-case ingestion cost grows with every open pull request.

### B: Standing `stg` environment, one pull request at a time

A second, permanent environment (`stg`) that is a copy of production. A pull request deploys its infrastructure and app to it; the next pull request deploys over it.

- **Isolation:** only one pull request at a time. A GitHub concurrency group serializes deployments, but the last deployment wins, so reviewers must check which commit is deployed (the GitHub environment shows the latest deployment).
- **Resources:** the same as production, created once: resource group, Function App with plan and storage, Static Web App (one more of the 10 Free apps), Key Vault, monitoring, app registrations.
- **Entra ID:** fixed staging app registrations with one redirect URI. They can be created by the `stg` configuration itself (staging identity needs `Application.ReadWrite.OwnedBy`) or once outside CI, so the staging identity needs no Graph write permission (the main configuration would then have to skip `entra.tf` for `stg`).
- **State:** one key in a separate `tfstate-stg` container.
- **Cleanup:** nothing to destroy. After a pull request closes, `stg` may keep its code until the next deployment; optionally, merges to `main` redeploy `main` to `stg`.
- **Drift:** experiments in `stg` (e.g. a pull request that is closed unmerged) stay applied until the next deployment. The next `stg` plan shows and reverts them, but only for resources in the staging state. Resources and role assignments that pull request code creates directly (Azure CLI, REST) aren't in the state and survive every later deployment. They need a separate inventory or sweep of the staging resource group and its role assignments (also in option A).
- **Cost:** about the same as production while idle (scale to zero, per-use storage and Key Vault). The free Functions grant is shared with production. `stg` gets its own Log Analytics workspace with its own 0.1 GB daily cap (`infra/monitoring.tf`), so the worst-case ingestion cost doubles.

### C: Static Web App preview environments

Preview environments give each pull request its own frontend URL, but only for the frontend: the Function App has no slots, so the API must come from a separate Function App (option A) or from a shared staging Function App (option B).

- **On the production Static Web App:** previews use the production deployment token, which can also deploy the production frontend. Unreviewed pull request code can already read this token today: the plan identity has `listSecrets` and reads the main state, which contains it (accepted risk in [0004](0004-infrastructure-access.md#unreviewed-pull-request-code-runs-as-the-plan-identity)). Option C on production would go further and add a pull request job that actually deploys with it. The production app registration would also need the preview redirect URIs. Not recommended. 0004's option to create the Static Web App with `azapi_resource` would remove the token from the state and the plan identity's `listSecrets`, but a preview deployment job would still need the token.
- **On a staging Static Web App (with option B):** up to 3 previews at a time on Free, all calling the one `stg` API. Useful for parallel frontend reviews; API changes still go one at a time.
  - Pull request environments get a new hostname per pull request. Each needs its redirect URI on the staging frontend registration (at most 256) and a CORS entry on the staging Function App, which means an apply per pull request.
  - Three named environments (e.g. `pr1`–`pr3`) have stable hostnames, so redirect URIs and CORS can be fixed once. CI then has to assign pull requests to free slots and clear them (`az staticwebapp environment delete`).
  - What happens when a fourth preview is deployed on Free was not verified.

## Cross-cutting topics

### Security: identity and permissions

Any staging deployment runs code that no one has reviewed: the workflow file itself, build scripts and the deployed app. Whoever can push a branch can make that code do anything the staging identity and the staging Function App's managed identity can do.

- **Separate staging identity:** an app registration with one federated credential for `…:environment:staging` (immutable subject). The plan identity (`…:pull_request`) stays unchanged. It isn't strictly read-only: it can already read the production Static Web App deployment token and app settings (accepted risk in 0004). Staging adds no rights to it.
- **Roles only on staging:** Contributor and a conditional RBAC Administrator on the staging resource group (like 0004, limited to the roles the staging Function App needs), Storage Blob Data Contributor on `tfstate-stg`. No role on the production resource group, `tfstate`, `tfstate-bootstrap` or the production Key Vault.
- **Risk: lasting access that bypasses approval (A and B).** One approved run is enough for staging code to give itself access that later needs no approval:
  - In option A, and in option B if CI creates the staging registrations: with `Application.ReadWrite.OwnedBy`, the code can create an app registration it owns and add a client secret or a federated credential to it.
  - In both options, without any Graph permission: Contributor on the staging resource group allows creating a user-assigned managed identity with a federated identity credential that trusts an issuer and subject the attacker controls. Contributor allows every control-plane action except authorization and a few others (see 0004), which includes `Microsoft.ManagedIdentity/userAssignedIdentities/*`.
  - In both options, the staging RBAC Administrator role (a deny-list condition like production's) can assign Storage Blob Data Owner or Key Vault Secrets User on the staging resource group to such a new principal, in the same run, or to any other existing service principal in the tenant.
  - In both options, without RBAC Administrator: Contributor can switch the staging Key Vault to access policies (`enableRbacAuthorization = false`) and grant any principal access to the secrets that way (the same path [0004](0004-infrastructure-access.md#the-apply-identity-can-reach-the-api-key) describes for production). The next `stg` apply reverts the flag, because it is in the state, but access granted in the meantime can be used.
  - In both options: an approved run can read the staging Static Web App deployment token (`listSecrets`, or the `tfstate-stg` state). Nothing rotates it, so whoever holds it can deploy any frontend to the staging URL without approval until it is reset.

  The new principal or token then gives access from outside GitHub (to the staging Key Vault and storage, or to the staging frontend), with no further approval. Mitigations (options, not decided):
  - A staging RBAC condition as an allow-list: only the staging Function App's principal may receive the roles. This closes the role assignment paths for app registrations and managed identities, but not the Key Vault access policy path. That principal exists only after the first staging apply, and a pull request that recreates the Function App changes it, so the condition has to be maintained outside CI (not designed here).
  - Against the access policy path: an Azure Policy that denies Key Vaults with `enableRbacAuthorization = false` on the staging vault (0004's optional hardening), or a custom role without `Microsoft.KeyVault/vaults/write`. The custom role would also stop the staging configuration from creating or changing the vault, so the vault would then be created outside CI (e.g. by the bootstrap).
  - A custom role instead of Contributor that leaves out `Microsoft.ManagedIdentity/userAssignedIdentities/*`, so staging code can't create managed identities (and their federated credentials) at all. The exact action list is not designed here.
  - Staging app registrations created outside CI, so the staging identity has no Graph write permission. This closes only the app registration path, not the managed identity path.
  - Against the deployment token: reset the staging token (`az staticwebapp secrets reset-api-key`) from outside the pull request's workflow: on a schedule (a workflow on the default branch), in a job on `main`, or by hand. A reset step in the pull request's own workflow doesn't help against a malicious pull request, because for `pull_request` runs the workflow comes from the pull request, which can remove the step. The identity for a CI reset is open: the staging identity trusts only `environment:staging`, so a scheduled run or a job on `main` in that environment would wait for the required reviewers each time, and the branch rule would also have to allow `main`. The alternative is a separate identity with only the reset (and sweep) rights and its own federated credential.
  - Staging holds no real data and no production key, so the remaining damage is limited to staging. Exception: whoever holds the staging deployment token can deploy a frontend without approval, and that frontend can cause the production-token risk described under "Entra ID and sign-in".
- **Production condition:** the production apply identity's RBAC Administrator condition is a deny-list: any service principal except the CI identities (`GuidNotEquals`, `infra/bootstrap/access.tf`). Adding the staging CI identity to that list covers only that identity. It doesn't cover principals that staging code controls: the staging Function App's managed identity, user-assigned managed identities created in the staging resource group, and, in option A (or B if CI creates registrations), app registrations and service principals the staging identity creates. Options:
  - Extend the deny-list with the staging CI identity only. This is the smallest change; the other principals stay possible targets.
  - Change the condition to an allow-list: only the production Function App's principal ID may receive the three roles. This covers every staging principal. The production Function App's identity is created by the main configuration, not the bootstrap, so the condition would have to be updated after it exists (not designed here).
- **GitHub environment `staging`:** holds the staging client ID as an environment secret. Options to gate it:
  - **Required reviewers:** the maintainer approves each deployment after reading the diff. This turns "unreviewed code" into "code a reviewer looked at before it ran". An approval approves the waiting run and the commit it runs, not the pull request, so the reviewer must check that the run's head SHA is the commit they reviewed. With "prevent self-review", the author of a pull request can't approve its own deployment; whether that fits a single maintainer is open.
  - **Deployment branch rule:** `pull_request` runs have `GITHUB_REF = refs/pull/<n>/merge`, so a rule for `refs/pull/*/merge` (or no rule) is needed. A branch rule alone doesn't stop anyone who can push a branch.
- **Forks and Dependabot:** the protection doesn't come from hiding the client ID, which is an ID, not a credential.
  - **Forks:** for pull requests from forks, GitHub changes "any write permissions to read only" ([workflow syntax, `permissions`](https://docs.github.com/actions/reference/workflows-and-actions/workflow-syntax)). `id-token: write` is one of them, so such runs can't request an OIDC token. The exception, the setting "Send write tokens to workflows from pull requests", is "Available to private repositories only" ([Actions settings](https://docs.github.com/repositories/managing-your-repositorys-settings-and-features/enabling-features-for-your-repository/managing-github-actions-settings-for-a-repository)), so it doesn't apply to this public repository. In addition, the staging identity trusts only the `environment:staging` subject.
  - **Dependabot:** its runs are not forced read-only in the same way. A Dependabot workflow can raise the `GITHUB_TOKEN` permissions with the `permissions` key ([Dependabot on Actions](https://docs.github.com/code-security/dependabot/troubleshooting-dependabot/troubleshooting-dependabot-on-github-actions)), so a job that declares `id-token: write` could get an OIDC token. The protection is:
    - the job's `if` that excludes `dependabot[bot]` (as for the plan job, `.github/workflows/infra.yml`);
    - required reviewers on `staging`;
    - Dependabot runs get only Dependabot secrets, so no Actions or environment secret such as the staging client ID.

  Changes from forks and Dependabot reach staging only after they are merged (if merges redeploy `main` to `stg`).
- **Rule:** never use `pull_request_target` or `workflow_run` for staging. These triggers run with the base repository's rights and secrets; GitHub warns against them with untrusted pull request code ([secure use](https://docs.github.com/actions/reference/security/secure-use)).
- **Same job layout as production:** infra outputs → build without `id-token` → deploy. For `pull_request` runs, the workflow file itself comes from the pull request. The job split therefore protects only against compromised build dependencies in a benign pull request, not against a malicious one, which can simply change the jobs. Per-run approval (required reviewers) is the real control. The accepted risk of the moving Static Web App deploy image (0004) applies to staging too, limited to staging rights.
- **Separate subscription:** would isolate staging more strongly (no shared resource group, quotas or free grant). Whether the Azure grant allows a second subscription was not checked.

### Security: LamaPoll API key and data

The staging Function App runs unreviewed code with its own managed identity. Whatever key it can read, that code can use and send anywhere.

- **Never the production key in staging.** It would give unreviewed code access to real survey answers (NFR-21/22/31), could reach a client built from a pull request (NFR-32), and would bypass the access restriction (NFR-34), because the pull request's code decides whether the check runs.
- **Options:** (a) no key: features that call LamaPoll can't be tested end to end in staging; (b) a separate LamaPoll user or account that sees only synthetic test surveys (NFR-33: read-only), stored in the staging Key Vault by hand like the production key. Such a key counts as exposed: unreviewed code can read and send it anywhere, also later through the lasting-access paths above. It is acceptable only because it is read-only (NFR-33) and sees only synthetic test surveys; (c) a LamaPoll stub served by the staging environment; it replaces only the LamaPoll client adapter, never the core, so the business logic stays the same and independent of hosting (NFR-11). Whether LamaPoll offers a separate user or test account with only test surveys was not verified.
- **Logs:** staging uses the same logging settings as production (NFR-22), even though it only ever sees synthetic data.

### Entra ID and sign-in (#2)

- Separate staging app registrations ("Survey Reporter (stg)", "Survey Reporter API (stg)"), as Microsoft recommends, so staging redirect URIs never reach the production registrations. The main configuration already names them by `environment`.
- **Testers:** with Entra ID Free, each tester is assigned to the staging API enterprise application one by one. Option A repeats this for every pull request.
- **Who signs in:** staging URLs are public. The staging API enforces the token and the `SocialVisionary` role like production (NFR-34), but only as long as the deployed pull request keeps that check: in staging, the pull request's own code decides whether it is enforced. Staging must therefore never hold real data or the production key. Which accounts are assigned (maintainers, a dedicated test account for end-to-end tests) is open. A test account for automated sign-in in CI would itself be a credential to store; that is not covered here.
- Recommended for #2 (not decided): keep the client ID, authority and API scope configurable per environment (build-time variables), not hard-coded. Per-environment configuration stays in the hosting code (Functions project, frontend build), not in the core (NFR-11).
- **Risk: production tokens in a staging frontend.** The staging frontend runs unreviewed pull request code. It can ask Entra ID for a token for the *production* API scope under the staging client ID, because `access_as_user` is a scope of type `User` (`infra/entra.tf`). If a maintainer who holds the production `SocialVisionary` role signs in to staging, the page receives a production access token and can call the production API with real survey data. "Assignment required" on the production API (already on, `infra/entra.tf`) checks the user, and a maintainer is assigned, so it probably doesn't stop this (not verified). Whether a consent prompt appears depends on the tenant's user consent settings (not checked). The same applies to any other delegated scope users may consent to, for example Microsoft Graph scopes that read the signed-in user's mail or files: the staging frontend can ask for them under its own client ID. Mitigations:
  - The production API accepts only tokens whose `azp` (or `appid`) is the production frontend's client ID (recommended for #2, not decided).
  - Optionally, make the production scope admin-consent-only (type `Admin`), so no user can consent to it for another client.
  - Staging testers use accounts that have no production role assignment.
  - Restrict user consent so the staging client gets no scopes without an admin ([configure user consent](https://learn.microsoft.com/entra/identity/enterprise-apps/configure-user-consent)):
    - Turn on "Assignment required" for the staging frontend's enterprise application. Per Microsoft, "Applications that require users to be assigned to the application must have their permissions consented by an administrator", even if the tenant would otherwise allow user consent. This changes only the staging app.
    - Or restrict user consent tenant-wide. The built-in option "Allow user consent for apps from verified publishers, for selected permissions" still covers "apps that are registered in your tenant", so excluding the staging app this way needs "Do not allow user consent" or a custom app consent policy.

    The tenant's current setting wasn't checked.

  Required reviewers on the `staging` environment only make this less likely; they don't prevent it.

### State

- A separate container `tfstate-stg`, created by the bootstrap; the staging identity gets access only to it. Container scope keeps the staging identity out of the production state, which holds the production Static Web App deployment token (see 0004). This doesn't change the existing accepted risk that pull request code can read that state and token through the plan identity.
- Option A: one key per pull request in that container, plus a sweep for orphaned keys. Option B: one key.

### NFR summary

| NFR | A: per pull request | B: standing `stg` | C: SWA previews (with B) |
| --- | --- | --- | --- |
| NFR-11 portability | Per-environment configuration and any LamaPoll stub only in hosting code, never in the core | Same | Same as B |
| NFR-21/22 survey data | Synthetic data only; same log settings as production | Same | Same as B |
| NFR-23 EU | Same regions as production | Same | Previews served from `westeurope` |
| NFR-31/32/33 key | Separate (read-only) key or none; never production. A staging key counts as exposed and is acceptable only because it is read-only and sees only synthetic test surveys. The NFR-32 build-output check runs on staging builds, but the pull request can change the check, so it is only meaningful after a reviewer approved the run | Same | Same as B |
| NFR-34 access | New registrations and assignments per pull request. Enforcement in staging depends on the pull request's code. Risk of production or other tokens in a staging frontend; mitigations: `azp` check, testers without production roles, optional admin-only scope, restricted user consent | Fixed staging registrations. Same dependency on the pull request's code, same token risk and mitigations | Extra redirect URIs or fixed slots. Same dependency, same token risk and mitigations, for every preview |
| NFR-51 cost | Scales to zero; number of environments grows with open pull requests; max 10 Free SWAs per subscription; one log workspace and daily cap per open pull request; all share the Functions free grant with production | One more set of idle resources; worst-case log ingestion doubles; shares the Functions free grant with production | No extra cost |

Not affected: NFR-01, NFR-41, NFR-42, NFR-61.

## Effort and changes

| Area | A | B | C (on top of B) |
| --- | --- | --- | --- |
| Bootstrap | Staging resource group, `tfstate-stg`, staging identity with `Application.ReadWrite.OwnedBy`, roles, GitHub environment `staging`, shared staging Key Vault; fix the state resource group name collision; production RBAC condition: extend the deny-list or switch to an allow-list (open question 11) | Same, without Graph write rights if the staging registrations are created outside CI. For the proposal also: production RBAC condition changed to an allow-list, staging RBAC condition as an allow-list (both maintained after the Function Apps exist), and an Azure Policy or custom role against the Key Vault access policy path. If the reset or sweep runs in CI: an identity with only those rights, and how it is gated (open questions 14 and 17) | None |
| Main configuration | Per-pull-request naming, environment without `prevent_destroy` on the vault (shared vault outside), Key Vault lookup instead of creation | `environment = "stg"` works mostly as is; Key Vault stays in the configuration (moves to the bootstrap if the custom role without `Microsoft.KeyVault/vaults/write` is chosen); switch to skip `entra.tf` for `stg` (needed for the proposal) | CORS and redirect URIs for preview hosts |
| `infra.yml` | Per-pull-request apply, outputs, build (with the NFR-32 build-output check), deploy, destroy on close, scheduled sweep; trigger widened from `infra/**` to app paths | Staging apply, outputs, build (with the NFR-32 build-output check), deploy (copies of the production jobs, or a reusable workflow with the environment as input); one concurrency group `staging`; trigger widened to app paths. For the proposal also: the token reset and the sweep, if done by CI (open questions 14 and 17), in workflows on the default branch, not in the pull request workflow | `deployment_environment` on the deploy step; slot assignment and cleanup for named environments |
| Manual setup | Tester assignments per pull request | Tester assignments once, staging LamaPoll key (if any) once; for the proposal, staging app registrations created once outside CI | None |

## Proposal

Proposal (not decided): **option B**, a standing `stg` environment, with

- a GitHub environment `staging` with required reviewers, so a maintainer approves each deployment after reading the diff;
- a separate staging identity with roles only on the staging resource group and `tfstate-stg`, and a production RBAC condition as an allow-list for the production Function App's principal, so no staging principal can match it (the alternative, extending the deny-list, is open question 11);
- staging app registrations created outside CI, so the staging identity needs no Graph write permission;
- a staging RBAC Administrator condition as an allow-list for the staging Function App's principal only. The proposal needs it: creating app registrations outside CI doesn't stop the managed identity path. Optionally, a custom role instead of Contributor without `Microsoft.ManagedIdentity/userAssignedIdentities/*`;
- against the Key Vault access policy path, which the allow-list doesn't cover: an Azure Policy denying `enableRbacAuthorization = false` on the staging vault, or a custom role without `Microsoft.KeyVault/vaults/write`;
- a production API that accepts only tokens issued to the production frontend (`azp` check, recommended for #2, not decided), and staging testers without a production role assignment;
- no production LamaPoll key in staging (option (a) or (b) above, the maintainer's choice);
- a reset of the staging deployment token outside pull request workflows; how and how often is left to open question 17;
- a way to find and remove resources and role assignments outside the staging state, left to open question 14;
- option C on the staging Static Web App later, if parallel frontend reviews are needed.

Reasons: fixed resources and app registrations, no tenant-wide Graph write right for code from pull requests, no destroy of abandoned environments (apart from the sweep in open question 14), and a smaller change to the bootstrap and `infra.yml` than option A. The costs are that only one pull request can be deployed at a time, and that the hardening above (allow-list conditions, Key Vault protection, token reset) adds bootstrap and maintenance work.

## Not verified

- What happens when a fourth preview environment is deployed on Static Web Apps Free.
- Exact prices (Functions on-demand, Key Vault operations, Log Analytics ingestion): the pricing pages showed no figures.
- Whether the Azure grant allows a second subscription.
- Whether LamaPoll offers a separate user or test account that sees only test surveys.
- Whether `Application.ReadWrite.OwnedBy` is enough to assign users to an owned app's roles, or which permission would be needed.
- Whether the GitHub provider (6.13) can manage required reviewers and "prevent self-review" for the `staging` environment.
- That the preview hostname's `<location>` part is `westeurope` for this app.
- Whether the tenant's user consent settings would let a staging client get a production API token without an admin. "Assignment required" is already on for the production API (`app_role_assignment_required = true`, `infra/entra.tf`). Whether it stops an *assigned* maintainer from getting a production-scope token through the staging client is open; probably not, because that check is on the user, who is assigned. The `azp` check and testers without production roles therefore remain the actual mitigations.

## Open questions for the maintainer

1. Which option: A, B, B + C, or another? With C: pull request environments (new hostname per pull request, an apply each) or three named environments with fixed hostnames?
2. Who approves staging deployments (required reviewers), and should self-review be prevented, given that most pull requests are opened by agents for the maintainer?
3. LamaPoll in staging: no key, a separate test user or account with synthetic surveys, or a stub?
4. Staging app registrations: created by the `stg` configuration (staging identity with `Application.ReadWrite.OwnedBy`) or once outside CI?
5. Which accounts are assigned to the staging API (maintainers only, a test account for automated tests)?
6. Deploy every same-repository pull request automatically (after approval), or only on request (label or manual run)?
7. Should merges to `main` also redeploy `main` to `stg`?
8. Same subscription with a separate resource group, or a separate subscription if the grant allows it?
9. Should the production API accept only tokens issued to the production frontend (`azp`/`appid` check in #2)?
10. Should the production API scope `access_as_user` become admin-consent-only, in addition to or instead of that check?
11. Production RBAC condition: extend the deny-list with the staging identity, or switch to an allow-list for the production Function App's principal?
12. Staging RBAC condition: an allow-list for the staging Function App's principal (the identity of a resource the staging configuration itself creates), or the same deny-list pattern as production?
13. Restrict consent for the staging frontend by turning on "Assignment required" on its enterprise application, by disabling user consent tenant-wide, or both? How is user consent configured in the tenant today?
14. How should resources and role assignments outside the staging state be found and removed: a scheduled sweep by CI (which identity?) or a manual review?
15. Should the staging identity get a custom role without `Microsoft.ManagedIdentity/userAssignedIdentities/*` instead of Contributor?
16. Against the Key Vault access policy path in staging: an Azure Policy denying `enableRbacAuthorization = false`, a custom role without `Microsoft.KeyVault/vaults/write`, or accept it because staging holds only synthetic data?
17. Reset the staging Static Web App deployment token on a schedule (default-branch workflow), in a job on `main`, by hand, or not at all? If in CI: which identity and which GitHub environment (the `staging` environment with required reviewers, or a separate identity with only reset rights)?
