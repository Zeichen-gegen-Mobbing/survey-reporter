# 0004: Infrastructure setup and CI access

- **Status:** accepted
- **Date:** 2026-12-22
- **Issue:** #21

## Context

[Decision 0001](0001-tech-stack.md) defines the hosting: Static Web App (Free) for the frontend, a standalone Function App on Flex Consumption for the API, Key Vault for the LamaPoll API key and Entra ID app registrations. #21 defines all of it as OpenTofu code and applies it from GitHub Actions.

Constraints:

- **NFR-23:** processing in the EU.
- **NFR-31:** the API key only in a secret store.
- **NFR-21/22:** no survey data stored or logged.
- **Least privilege** (maintainer's rule).
- **Public repository:** anyone can open a pull request; collaborators can push branches and change what CI runs.

## Decision

"Maintainer" marks choices the maintainer made in #21 or in the review of #23. "Proposal" marks choices first proposed by this ADR; the maintainer accepted them with it.

### Regions and names

| Topic | Choice | Source |
| --- | --- | --- |
| Region | `germanywestcentral` for everything except the Static Web App. Only EU regions are accepted: the `location` variables of both configurations validate it, and every resource uses `var.location` (there is no separate check of the resource group's location). | Maintainer |
| Static Web App | `westeurope`: it is the only EU region that offers Static Web Apps. The static files are distributed globally; no survey data passes through the Static Web App, because the browser calls the Function App directly. | Maintainer |
| Names | Cloud Adoption Framework: `<abbreviation>-<workload>-<environment>-<region>[-<suffix>]`, e.g. `rg-survrep-prd-gwc`. CAF has no region abbreviations, so they are defined in `infra/locals.tf`. Globally unique names get a random 4-character suffix. | Maintainer |
| Subscription and tenant | Come from the environment (CI secrets, Azure CLI), never from the code. | Maintainer |

### Bootstrap and state

| Topic | Choice | Source |
| --- | --- | --- |
| Bootstrap | A separate OpenTofu configuration (`infra/bootstrap/`), run by hand by an admin, never by CI. First run with a local state, then the state is migrated into the storage it created. | Maintainer |
| What the bootstrap creates | Workload resource group, state storage, resource provider registrations, both CI identities and their roles, and the GitHub environment, secrets and variables (GitHub provider). The main configuration only reads the workload resource group. | Maintainer |
| State | One storage account, Entra ID access only, with 30 days of versions and soft delete. Two containers: `tfstate` for the main configuration (CI can access it) and `tfstate-bootstrap` (only admins). Otherwise CI could change state that an admin later applies with high rights. | Proposal |

### CI identities

| Topic | Choice | Source |
| --- | --- | --- |
| No subscription roles | Every role is scoped to the workload resource group or the main state container. | Maintainer |
| Federated credentials | GitHub OIDC with the **immutable subject** (`repo:<owner>@<owner_id>/<repo>@<repo_id>:…`). Name-based subjects could be matched by a renamed or recreated repository. | Maintainer |
| Apply identity | Only the `environment:production` credential. Contributor and RBAC Administrator on the workload resource group, Storage Blob Data Contributor on `tfstate`, Graph `Application.ReadWrite.OwnedBy` (it creates and owns the API and frontend app registrations). | Proposal |
| RBAC Administrator condition | The apply identity may only add or remove the three roles the Function App identity needs (Storage Blob Data Owner, Key Vault Secrets User, Monitoring Metrics Publisher), only for service principals, and never for itself or the plan identity. Built from Microsoft's [delegation examples](https://learn.microsoft.com/azure/role-based-access-control/delegate-role-assignments-examples). | Proposal |
| Plan identity | Only the `pull_request` credential. Built-in Reader on the workload resource group, a custom role with only the list actions the refresh needs (`Microsoft.Web/sites/config/list/action`, `Microsoft.Web/staticSites/listSecrets/action`, `Microsoft.Web/staticSites/listAppSettings/action`; see `infra/bootstrap/access.tf`), Graph `Application.Read.All`, and Storage Blob Data Reader on `tfstate`. No Key Vault data-plane access. `Application.Read.All` is needed because the refresh reads the API and frontend app registrations, their service principals, identifier URI and pre-authorization through Microsoft Graph; without it the plan fails with 403. It is the only read-only application permission for app registrations: `Application.ReadWrite.OwnedBy` would only read apps the identity owns, but owning them means it could change them, and `Directory.Read.All` reads far more. | Maintainer |
| Drift | Pull request plans refresh, so drift (changes made outside OpenTofu) shows up in the review and is approved with the pull request. There is no separate drift stop in the apply job. | Maintainer |
| `production` environment | Only `main` may use it (custom branch policy), admins can't bypass it, no required reviewers: changes reach `main` only through reviewed pull requests. The apply identity's client ID is an environment secret. | Maintainer |
| CODEOWNERS | None. | Maintainer |

### App configuration

| Topic | Choice | Source |
| --- | --- | --- |
| API key | Key Vault (RBAC, purge protection) with the key as a Key Vault reference, read by the Function App's system-assigned identity. The value is set by hand and never in code or state. | Proposal (follows 0001) |
| Function storage | Entra ID access only. The Functions host uses `AzureWebJobsStorage__accountName`, and `AzureWebJobsStorage` is set to `""`, because the azurerm provider writes a key-based connection string with an empty key (provider issue 33211; every plan shows this setting as a change). | Proposal |
| Logging | Host and .NET worker log at `Warning` by default. Application Insights is workspace-based, accepts only Entra ID ingestion and masks IPs; logs are kept 30 days with a 0.1 GB daily cap. | Proposal |

### App deployment (proposed addition)

- **Status of this addition:** proposed (follow-up of #21). The rest of this ADR stays accepted.

| Topic | Choice | Source |
| --- | --- | --- |
| Deploy identity | The deploy job reuses the apply identity in the `production` environment; there is no separate deploy identity and no bootstrap change. Its Contributor role is expected to cover publishing to the Function App and listing the Static Web App deployment token: [Contributor](https://learn.microsoft.com/azure/role-based-access-control/built-in-roles/privileged#contributor) allows all control-plane actions except authorization and a few others, none of them in `Microsoft.Web`. Not verified until the first deploy. | Maintainer |
| Job layout | Three jobs: *infra-outputs* (apply identity, only `tofu init` and `tofu output`) passes names and URLs to *build* (no `id-token`, builds the app, uploads artifacts kept 1 day) and *deploy* (apply identity, only downloads and deploys the artifacts). No build code runs in a job that can request a token for the apply identity. | Maintainer |
| Trigger | Every push to `main` (and manual runs): apply, then deploy after a successful apply. No change detection. | Maintainer |
| Function App | Published with `az functionapp deployment source config-zip`; basic publishing auth stays disabled. Per [Disable basic authentication](https://learn.microsoft.com/azure/app-service/configure-basic-auth-disable), config-zip then falls back to Microsoft Entra ID (Azure CLI 2.48.1 or later). Not verified until the first deploy. | Proposal |
| Static Web App token | The deployment token is fetched with `az staticwebapp secrets list` during each run and never stored as a GitHub secret. | Proposal |
| Static Web App deploy image | The `Azure/static-web-apps-deploy` action runs the image `mcr.microsoft.com/appsvc/staticappsclient:stable`, a moving tag that the action's SHA pin doesn't pin. Accepted risk: the container runs in the deploy job, which has `id-token: write`. A changed image could request an OIDC token for the apply identity and, with its Contributor role, publish code to the Function App, which can read the LamaPoll API key: an indirect path to the API key. | Maintainer |
| Required CI checks | The bootstrap adds the ruleset "Required CI checks" (name: proposal) on the default branch: every ci.yml job is a required status check, reported by GitHub Actions (app 15368). Repository admins can bypass it only via a pull request, not by pushing to `main`. The deploy on `main` relies on these checks having passed in the pull request. Accepted risks: (a) an admin bypass merge of a pull request with failing checks deploys without them, including the NFR-32 scan; (b) strict is off, so the merged result on `main` isn't re-checked before the deploy. The hand-made "Default" ruleset stays unmanaged, because the GitHub provider 6.13 can't model two of its rules. Once accepted, this replaces the "Possible follow-up" line about required status checks under Consequences. | Maintainer |

## Accepted risks

These risks remain and need to be accepted with this ADR.

### Unreviewed pull request code runs as the plan identity

The plan job runs code from the pull request, so anyone who can push a branch to this repository can use the plan identity through a modified workflow. Those people are trusted maintainers. The maintainer explicitly accepts what the plan identity can read:

- **Logs and telemetry:** Reader allows querying Log Analytics and Application Insights. They must never contain survey answers (NFR-22).
- **App settings:** the Function App's and Static Web App's settings. Secrets must never be app settings, only Key Vault references (NFR-31).
- **The main state:** it contains no LamaPoll key, but it does contain the Static Web App deployment token, which the plan identity can also read directly. Whoever has it can deploy a different frontend. Other keys in the state can't be used: the function storage and the Log Analytics workspace accept only Entra ID.
- **Current secrets via list actions:** unreviewed pull request code can fetch the *current* Static Web App deployment token (also after a rotation) and the Function App's publishing credentials. The publishing credentials are unusable while basic publishing auth is disabled (a test checks this).
- **All app registrations in the tenant:** Graph `Application.Read.All` is tenant-wide. The plan identity can read all app registrations and service principals, including the display names of the users assigned to the API (`appRoleAssignedTo`; personal data under GDPR).

**Option to reduce it later:** create the Static Web App with `azapi_resource` instead of `azurerm_static_web_app`. azapi doesn't read the deployment token, so the token stays out of the state and the plan identity no longer needs `listSecrets`. The deployment (#15) then fetches it with `az staticwebapp secrets list`, using the apply identity.

### Drifted values in the public plan

The pull request plan is posted unfiltered (maintainer's decision). Drifted values of attributes the provider doesn't mark as sensitive appear publicly in the plan comment and the Actions log before anyone reviews them; in azurerm 5.16, `app_settings` isn't sensitive. The mitigation is the rule that secrets are only Key Vault references, never app settings or other non-sensitive attributes.

### Drift between the pull request plan and the merge

Pull request plans show drift, but drift that appears after the plan and before the merge is applied without a separate review.

### The apply identity can reach the API key

The apply identity has no role on the Key Vault's secrets, but as Contributor on the workload resource group it can reach the LamaPoll API key indirectly, for example by deploying Function App code that reads it. It could also create another identity in the resource group (e.g. a user-assigned managed identity with a `pull_request` federated credential) and grant it Key Vault Secrets User, which the role assignment condition allows for service principals. This is inherent to any identity that deploys the app. Only reviewed code on `main` runs as the apply identity (environment `production`, restricted to `main`).

**Optional hardening:** an Azure Policy that denies Key Vaults with `enableRbacAuthorization = false` stops anyone with Contributor from switching the vault to access policies and granting themselves access that way.

### App deployment risks (proposed addition)

These belong to the proposed "App deployment" addition above. The maintainer accepted them in the review of #21; they become part of this ADR when the addition is accepted.

- **Admin bypass merge:** repository admins can merge a pull request with failing required CI checks (bypass via pull request). Such a merge still deploys, without the checks, including the NFR-32 secret scan.
- **No up-to-date requirement:** strict is off, so branches don't need to be up to date before merging. The merged result on `main` isn't checked again before the deploy.
- **Static Web App deploy image:** see the row "Static Web App deploy image" (indirect path to the API key).

## Consequences

- **Application code (#2, #20):**
  - Category-specific log levels in `host.json` or the worker's configuration override the `Warning` default and must also be `Warning` or higher.
  - Application Insights dependency telemetry records the full URL of outgoing calls, so the LamaPoll client must send the API key in a header, never in the query string (or filter dependency telemetry for that host).
- **Verify on first use:**
  - Flex Consumption availability in `germanywestcentral`.
  - That `Application.ReadWrite.OwnedBy` is enough for the apply identity.
  - That Reader plus the custom list role is enough for the refreshing pull request plan; add exactly a missing list action if it fails.
- **Possible follow-up:** branch protection or rulesets and required status checks for `main`. They are not managed by the bootstrap.
