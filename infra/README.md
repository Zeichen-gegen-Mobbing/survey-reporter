# Infrastructure

All Azure and Entra ID resources are defined as code with [OpenTofu](https://opentofu.org/) in this folder and deployed by the [Infrastructure workflow](../.github/workflows/infra.yml). See [decision 0001](../docs/decisions/0001-tech-stack.md) for why the stack looks like this.

## What is created

| Resource | Name (prod) | Notes |
| --- | --- | --- |
| Resource group | `rg-survrep-prod-gwc` | Created in the [bootstrap](#bootstrap), only read by OpenTofu. Holds all resources below. |
| Static Web App, **Free** | `stapp-survrep-prod-we` | Serves only the static frontend. Not linked to the Function App. |
| Function App, **Flex Consumption** | `func-survrep-prod-gwc-<suffix>` | .NET 10 isolated, no always-ready instances, at most 10 instances. CORS allows only the Static Web App origin. System-assigned managed identity. |
| App Service plan (FC1) | `asp-survrep-prod-gwc` | Required by Flex Consumption, no fixed cost. |
| Storage account | `stsurvrepprodgwc<suffix>` | Deployment packages and runtime state of the Function App only, never survey data (NFR-21). Entra ID access only, no shared keys. |
| Key Vault | `kv-survrep-prod-gwc-<suffix>` | Holds the LamaPoll API key (NFR-31). RBAC, purge protection, `prevent_destroy`. |
| Log Analytics workspace | `log-survrep-prod-gwc` | 30 days retention, 0.1 GB daily cap. |
| Application Insights | `appi-survrep-prod-gwc` | Workspace-based, Entra ID authenticated ingestion only, IPs masked. |
| App registration "Survey Reporter API (prod)" | | Scope `access_as_user`, app role `SocialVisionary`, **assignment required** (NFR-34). |
| App registration "Survey Reporter (prod)" | | Single-page application, redirect URI = Static Web App URL, pre-authorized for the API scope. |

`<suffix>` is a random 4-character string created once and kept in the state. It makes globally unique names unique, and a re-created Key Vault doesn't collide with a soft-deleted one.

### Naming convention

Names follow the Microsoft Cloud Adoption Framework (CAF) [naming convention](https://learn.microsoft.com/azure/cloud-adoption-framework/ready/azure-best-practices/resource-naming) and [abbreviations](https://learn.microsoft.com/azure/cloud-adoption-framework/ready/azure-best-practices/resource-abbreviations):

```text
<abbreviation>-<workload>-<environment>-<region>[-<suffix>]
```

- **Workload** `survrep` (at most 7 characters), **environment** `prod` (at most 4 characters).
- **Region** abbreviations aren't defined by CAF. They are defined in [naming.tf](naming.tf), e.g. `gwc` for Germany West Central and `we` for West Europe.
- **Storage accounts** allow only lowercase letters and digits, so they have no hyphens: `st<workload><environment><region><suffix>`.
- **Length limits:** storage account and Key Vault names have at most 24 characters. The variable validation and [tests](tests/naming.tftest.hcl) enforce this.

### Regions

- **Everything except the Static Web App** runs in `germanywestcentral` (variable `location`, NFR-23). The variable only accepts EU regions.
  - Microsoft announced Flex Consumption for Germany West Central (Message Center AZ492047). The [Flex Consumption docs](https://learn.microsoft.com/azure/azure-functions/flex-consumption-how-to#view-currently-supported-regions) only list regions via the CLI. Check before the first apply: `az functionapp list-flexconsumption-locations --query "[?name=='germanywestcentral']" -o table`.
- **Static Web App:** the service is offered in only one EU region, `westeurope`, **not in Germany**. The variable `static_web_app_location` defaults to `westeurope` and accepts no other region. What the location means:
  - The static files are distributed globally, independent of the location.
  - The location holds the resource itself (and managed functions, which this app doesn't use).
  - No survey data passes through the Static Web App: the browser calls the Function App directly.

### Privacy and logging (NFR-21, NFR-22)

- The Functions host and Application Insights don't collect request or response bodies.
- Two app settings make both processes log only warnings and errors by default: `AzureFunctionsJobHost__logging__logLevel__default=Warning` for the Functions host (overrides `host.json`) and `Logging__LogLevel__Default=Warning` for the .NET isolated worker (overrides the app's logging configuration). These settings only set the default: a category-specific level in `host.json` (`logging.logLevel.<category>`) or in the worker's configuration (`Logging:LogLevel:<category>`) overrides it and must therefore also be `Warning` or higher.
- The application code must never log survey answers. This is checked in code review, not by the infrastructure.
- Application Insights dependency telemetry records the full URL of every outgoing HTTP call. The LamaPoll client must therefore send the API key in a header, never in the query string, or filter or disable dependency telemetry for the LamaPoll host (NFR-22, NFR-31).

## Bootstrap

Before the main configuration and the workflow can run, some things must exist that they can't create themselves. The [bootstrap](bootstrap/) is a separate OpenTofu configuration that creates them. It is **run by hand, never by CI**. CI only checks it (fmt, validate, tflint, `tofu test`).

| What | Name (prod) | Why |
| --- | --- | --- |
| Workload resource group | `rg-survrep-prod-gwc` | The apply identity gets roles only on this group, not on the subscription. The main configuration reads it by name. |
| State resource group, storage account and two containers | `rg-survrep-tfstate-gwc`, `stsurvreptfstategwc<suffix>`, `tfstate`, `tfstate-bootstrap` | Remote state: `survey-reporter.tfstate` (main configuration) in `tfstate`, which the CI identities can access, and `bootstrap.tfstate` in `tfstate-bootstrap`, which no CI identity can access. Entra ID access only, 30 days of versions and soft delete, `prevent_destroy`. |
| Resource provider registrations | | The CI identities can't register providers on the subscription. |
| Apply identity | `github-survrep-prod-infra-apply` | See [Identities](#identities-for-github-actions-oidc). |
| Plan identity and its custom role | `github-survrep-prod-infra-plan`, *Survey Reporter Plan (prod)* | See [Identities](#identities-for-github-actions-oidc). |
| GitHub environment `production` | | Only the `main` branch may use it (custom deployment branch policy), admins can't bypass it, no required reviewers. |
| GitHub secrets and variables | see [below](#github-settings) | Everything [infra.yml](../.github/workflows/infra.yml) reads. A test checks that the names match the workflow. |

### Who runs it, with which rights

- **Azure:** Owner on the subscription (creates resource groups, a custom role and role assignments, registers resource providers).
- **Entra ID:** Privileged Role Administrator (or Global Administrator). Creating the two app registrations needs Application Administrator, and granting the Microsoft Graph application permission `Application.ReadWrite.OwnedBy` to the apply identity is an admin consent.
- **GitHub:** admin of the repository (environments, secrets, variables). OpenTofu reads the token from `GITHUB_TOKEN`, e.g. `export GITHUB_TOKEN="$(gh auth token)"`. Never write the token to a file.
- **State storage:** the person needs **Storage Blob Data Contributor** on both state containers: `tfstate-bootstrap` to read and write the bootstrap state, and `tfstate` for local plans of the main configuration. Owner doesn't include data access. The first run assigns this role by hand (see below). The assignment stays in place, because it is needed for every later bootstrap run; it isn't managed by OpenTofu, so different admins don't overwrite each other.

### First run: local state, then migrate it

On the first run, the state storage doesn't exist yet. So the first run uses a local state, and afterwards the state is moved into the storage it created. The local backend comes from an override file (`*_override.tf` files are ignored by git), so the code itself always declares the azurerm backend.

```bash
az login
az account set --subscription "[SUBSCRIPTION_ID]"
export ARM_SUBSCRIPTION_ID="$(az account show --query id -o tsv)"
export GITHUB_TOKEN="$(gh auth token)"
cd infra/bootstrap

# 1. Apply with a local state
printf 'terraform {\n  backend "local" {}\n}\n' > backend_override.tf
tofu init
tofu apply

# 2. Give yourself access to both state containers (stays in place for later runs)
STATE_RG=$(tofu output -raw state_resource_group_name)
STATE_SA=$(tofu output -raw state_storage_account_name)
STATE_SA_ID=$(az storage account show --name "$STATE_SA" --resource-group "$STATE_RG" --query id -o tsv)
for container in tfstate-bootstrap tfstate; do
  az role assignment create --assignee "$(az ad signed-in-user show --query id -o tsv)" \
    --role "Storage Blob Data Contributor" \
    --scope "${STATE_SA_ID}/blobServices/default/containers/${container}"
done

# 3. Move the state into the bootstrap state container (answer "yes" to copy it)
rm backend_override.tf
tofu init -migrate-state \
  -backend-config="resource_group_name=${STATE_RG}" \
  -backend-config="storage_account_name=${STATE_SA}" \
  -backend-config="container_name=tfstate-bootstrap" \
  -backend-config="key=bootstrap.tfstate" \
  -backend-config="use_azuread_auth=true"

# 4. Check, then delete the local copies
tofu plan            # must show no changes
rm -f terraform.tfstate terraform.tfstate.backup
```

Role assignments can take a few minutes to take effect. If step 3 fails with an authorization error, wait and retry.

The app registrations of the main configuration are owned by the apply identity, not by the person running the bootstrap.

### Later changes: remote state

```bash
az login
az account set --subscription "[SUBSCRIPTION_ID]"
export ARM_SUBSCRIPTION_ID="$(az account show --query id -o tsv)"
export GITHUB_TOKEN="$(gh auth token)"
cd infra/bootstrap
tofu init \
  -backend-config="resource_group_name=[STATE_RESOURCE_GROUP]" \
  -backend-config="storage_account_name=[STATE_STORAGE_ACCOUNT]" \
  -backend-config="container_name=tfstate-bootstrap" \
  -backend-config="key=bootstrap.tfstate" \
  -backend-config="use_azuread_auth=true"
tofu plan
tofu apply
```

The state resource group and storage account names are in the repository variables `TFSTATE_RESOURCE_GROUP` and `TFSTATE_STORAGE_ACCOUNT`. Changes go through a pull request like everything else; apply them after the merge, from `main`.

### Recover a lost bootstrap state

1. **Restore it first:** the state storage keeps blob versions and soft-deleted blobs for 30 days. In the portal, open the `tfstate-bootstrap` container, show deleted blobs and versions, and restore `bootstrap.tfstate`.
2. **Otherwise, import the existing resources** into an empty state, using the first-run override with a local state:
   - Import every address listed by `tofu plan` as "will be created". Use the `tofu import` ID format in each resource's provider documentation (section *Import*). The random suffix is imported with its current value, e.g. `tofu import random_string.suffix <suffix of the storage account name>`. Its settings (`upper`, `special`, …) are ignored after the import (`ignore_changes`), so the import doesn't force a new suffix. This hasn't been tried with a real import yet: if the plan still wants to replace the suffix, stop and don't apply.
   - The Graph app role assignment, the federated credentials and the GitHub deployment policy have IDs that only Azure or GitHub know. Read them in the portal or with `az` / `gh api` before importing.
   - GitHub secrets can't be read back. Delete them in the repository settings and let `tofu apply` create them again.
   - Repeat `tofu plan` until it shows no changes. Then migrate the state as in step 3 of the first run.

### What the bootstrap state contains

The bootstrap state contains the values of the GitHub secrets: the client IDs of both identities, the tenant ID and the subscription ID. These are identifiers, not credentials: Azure access uses OIDC, so there is no client secret.

The bootstrap state is stored in its own private container, `tfstate-bootstrap`, which only admins can access. No CI identity has a role on it: an admin applies the bootstrap with high rights, so CI must not be able to change that state. The CI identities only access the `tfstate` container with the main state.

### Identities for GitHub Actions (OIDC)

GitHub gets short-lived tokens through federated credentials. No Azure secret is stored in GitHub. There are two identities, each with exactly one federated credential:

| Identity | Federated credential (subject) | Used by | Permissions |
| --- | --- | --- | --- |
| `github-survrep-prod-infra-apply` | `repo:<repo>:environment:production` | `Apply` job on `main` | Contributor and limited RBAC Administrator on the workload resource group, Storage Blob Data Contributor on the main state container `tfstate`, Graph `Application.ReadWrite.OwnedBy` |
| `github-survrep-prod-infra-plan` | `repo:<repo>:pull_request` | `Plan` job on pull requests | Custom role *Survey Reporter Plan* (only `Microsoft.Resources/subscriptions/resourceGroups/read`) on the workload resource group, Storage Blob Data Reader on the main state container `tfstate`, nothing in Entra ID |

- **No identity has a role on the subscription.** Both work only on the workload resource group and the main state container. Neither can access the bootstrap state container.
- **Apply identity, RBAC Administrator:** an ABAC condition allows it to add or remove only the three roles the Function App identity needs (Storage Blob Data Owner, Key Vault Secrets User, Monitoring Metrics Publisher), only for service principals, and never for itself or the plan identity (which runs unreviewed pull request code). The condition combines the documented examples *Constrain roles*, *Constrain roles and principal types* and *Constrain roles and specific groups* from [Examples to delegate Azure role assignment management with conditions](https://learn.microsoft.com/azure/role-based-access-control/delegate-role-assignments-examples). The operator `ForAnyOfAllValues:GuidNotEquals` is described in [Azure condition format](https://learn.microsoft.com/azure/role-based-access-control/conditions-format#foranyofallvalues). OpenTofu assigns roles with `principal_type = "ServicePrincipal"`, which matches the condition.
- **Apply identity, Entra ID:** `Application.ReadWrite.OwnedBy` only allows managing applications the identity owns, and the main configuration makes it the owner of the API and frontend app registrations.
- **Plan identity:** the plan job runs code from the pull request and isn't protected by the `production` environment, so it gets a read-only identity. It plans with `-refresh=false`: a refresh would list app settings and keys, which a read-only identity must not do. Drift (changes made outside OpenTofu) therefore only shows up in the plan of the `Apply` job. With `-refresh=false` the plan only reads the resource group data source; the client configs come from the token. The built-in Reader role would also allow `*/read`, including querying logs and telemetry, so the identity gets a custom role instead. If the first PR plan fails with an authorization error, add exactly the missing action to the custom role in [bootstrap/access.tf](bootstrap/access.tf).

#### Accepted risk: the plan identity can read the main state

The main state contains no LamaPoll key, but it does contain the Static Web App deployment token. Other keys in it can't be used: the function storage and the Log Analytics workspace accept only Entra ID. To plan, the plan identity reads the whole state. Whoever has the deployment token can deploy a different frontend, and anyone who can push a branch to this repository could read the state through a modified workflow in a pull request. This is accepted, because those people are trusted maintainers.

**Option to reduce it later:** create the Static Web App with `azapi_resource` instead of `azurerm_static_web_app`. azapi doesn't read the deployment token, so the token stays out of the state. The deployment (#15) then fetches it with `az staticwebapp secrets list`, using the apply identity.

#### Accepted risk: the apply identity can reach the API key

The apply identity has no role on the Key Vault's secrets, but as Contributor on the workload resource group it can reach the LamaPoll API key indirectly, for example by deploying Function App code that reads it. It could also create another identity in the resource group (e.g. a user-assigned managed identity with a `pull_request` federated credential) and grant it Key Vault Secrets User, which the role assignment condition allows for service principals. This is inherent to any identity that deploys the app. It is accepted, because only reviewed code on `main` runs as the apply identity (environment `production`, restricted to `main`).

**Optional hardening:** an Azure Policy that denies Key Vaults with `enableRbacAuthorization = false` stops anyone with Contributor from switching the vault to access policies and granting themselves access that way.

### GitHub settings

The bootstrap manages these settings with the GitHub provider:

| Kind | Name | Value |
| --- | --- | --- |
| Environment | `production` | Deployment branches: custom policy, only `main`. Admins can't bypass it (`can_admins_bypass = false`). No required reviewers: changes reach `main` only through reviewed pull requests. |
| Environment secret (`production`) | `AZURE_CLIENT_ID` | Client ID of the apply identity. Only jobs in `production`, and so only on `main`, can read it. |
| Repository secret | `AZURE_PLAN_CLIENT_ID` | Client ID of the plan identity |
| Repository secret | `AZURE_TENANT_ID` | Tenant ID |
| Repository secret | `AZURE_SUBSCRIPTION_ID` | Subscription ID |
| Repository variable | `TFSTATE_RESOURCE_GROUP` | State resource group |
| Repository variable | `TFSTATE_STORAGE_ACCOUNT` | State storage account |

The branch policy on `production` is essential: without it, a workflow on any branch could declare `environment: production` and get a token for the apply identity. Branch protection and required status checks for `main` are not managed by the bootstrap.

## First apply of the main configuration

Merge the pull request (or run the workflow on `main` with *Run workflow*). The `Apply` job creates everything. Afterwards:

1. **Restart the Function App** once, so that it resolves the Key Vault reference with its new role: `az functionapp restart --name <function_app_name> --resource-group <resource_group_name>`.
2. Set the API key (next section).
3. Assign users (section after that).

The outputs of the apply (`tofu output`) contain the names, URLs, client IDs and the API scope that the app deployment (#15) and the frontend need.

## Set the LamaPoll API key

The key is never stored in code, state, GitHub or logs (NFR-31). An admin sets it by hand in the Key Vault (`key_vault_name` output, secret `lamapoll-api-key`):

1. Temporarily assign yourself **Key Vault Secrets Officer** on the Key Vault (Owner on the subscription can do this in the portal under *Access control (IAM)*).
2. Portal → Key Vault → *Secrets* → *Generate/Import*, name `lamapoll-api-key`, paste the key. Prefer the portal over the CLI, so the key doesn't end up in the shell history.
3. Remove your role assignment again.
4. Restart the Function App, or wait up to 24 hours until it reloads Key Vault references.

To rotate the key, add a new version of the same secret and restart the Function App. The Function App reads it as app setting `LamaPoll__ApiKey` (configuration key `LamaPoll:ApiKey` in .NET).

## Assign users (Social Visionaries)

Only users assigned to the API get a token (NFR-34). With Entra ID Free, each user is assigned individually; groups need Entra ID P1. Assignment is a manual step in the portal, so no personal data (user IDs) ends up in the repository:

1. Portal → *Microsoft Entra ID* → *Enterprise applications* → **Survey Reporter API (prod)** → *Users and groups* → *Add user/group*.
2. Select the user and the role **Social Visionary**, then *Assign*.
3. To remove access, delete the assignment there.

This needs an owner of the application or the role *Application Administrator* / *Cloud Application Administrator*. Who does this is still open (see #21).

## Change the infrastructure

1. Create a branch and change the `.tf` files in this folder.
2. Locally (no Azure access needed):

   ```bash
   cd infra
   tofu fmt -recursive
   tofu init -backend=false
   tofu validate
   tofu test
   tflint --init && tflint
   ```

   `tofu test` mocks the Azure providers. Role assignments to the Function App's identity can't be mocked, so the tests leave them out with `plan_options.target`; the plan in the pull request covers them.

   For the bootstrap, run the same commands in `bootstrap/`, with `tflint --config ../.tflint.hcl`. Its tests mock Azure and GitHub. CI never plans or applies the bootstrap: after the merge, [apply it by hand](#later-changes-remote-state).
3. Open a pull request. The workflow runs the same checks and posts the `tofu plan` (without refresh, see [identities](#identities-for-github-actions-oidc)) as a comment. Review the plan like code.
4. After the merge, the workflow plans again with refresh and applies on `main`.

To run a plan locally against the real state, log in with `az login` and run `tofu init` with the `-backend-config` values from [scripts/init-backend.sh](scripts/init-backend.sh), except `use_oidc=true` (that script is meant for CI). Your account needs the same permissions as the plan identity (plan with `-refresh=false`) or the apply identity.

## Pending

- **Hello World deploy and cold start:** the Hello World app (#20) isn't deployed yet. After the first deploy, measure the first request after at least 30 minutes idle and document it here, e.g. `curl -o /dev/null -s -w "%{time_total}\n" https://<function_app>/api/<function>`.
