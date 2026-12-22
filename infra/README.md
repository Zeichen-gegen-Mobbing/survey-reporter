# Infrastructure

All Azure and Entra ID resources are defined as code with [OpenTofu](https://opentofu.org/) in this folder and deployed by the [Infrastructure workflow](../.github/workflows/infra.yml). See [decision 0001](../docs/decisions/0001-tech-stack.md) for why the stack looks like this.

## What is created

| Resource | Name (prod) | Notes |
| --- | --- | --- |
| Resource group | `rg-survrep-prod-gwc` | Created in the [bootstrap](#1-resource-providers-and-resource-groups), only read by OpenTofu. Holds all resources below. |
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

## One-time bootstrap

Done once by someone with **Owner** on the subscription and a role that can grant admin consent in Entra ID (e.g. Privileged Role Administrator). Replace the placeholders in square brackets. Never commit the real values.

```bash
SUBSCRIPTION_ID="[SUBSCRIPTION_ID]"
LOCATION="germanywestcentral"
WORKLOAD_RG="rg-survrep-prod-gwc"     # must match the naming convention, OpenTofu looks it up by name
STATE_RG="rg-survrep-tfstate-gwc"
STATE_SA="[STATE_STORAGE_ACCOUNT]"   # 3-24 lowercase letters/digits, globally unique, e.g. stsurvreptfstategwc<random>
REPO="Zeichen-gegen-Mobbing/survey-reporter"

az login
az account set --subscription "$SUBSCRIPTION_ID"
SUBSCRIPTION="/subscriptions/${SUBSCRIPTION_ID}"
```

### 1. Resource providers and resource groups

The CI identities have no permissions on the subscription. So resource providers are registered and both resource groups are created here. OpenTofu reads the workload resource group but doesn't create it.

```bash
for rp in Microsoft.Web Microsoft.Storage Microsoft.KeyVault Microsoft.OperationalInsights Microsoft.Insights Microsoft.AlertsManagement; do
  az provider register --namespace "$rp"
done

az group create --name "$WORKLOAD_RG" --location "$LOCATION" --tags workload=survrep environment=prod
az group create --name "$STATE_RG" --location "$LOCATION" --tags workload=survrep environment=prod
WORKLOAD_SCOPE="${SUBSCRIPTION}/resourceGroups/${WORKLOAD_RG}"
```

### 2. Remote state

The state lives in its own resource group, so OpenTofu can't delete it. The azurerm backend locks the state with a blob lease. Versioning and soft delete allow restoring an older state.

```bash
az storage account create --name "$STATE_SA" --resource-group "$STATE_RG" --location "$LOCATION" \
  --sku Standard_LRS --kind StorageV2 --min-tls-version TLS1_2 \
  --allow-blob-public-access false --allow-shared-key-access false
az storage account blob-service-properties update --account-name "$STATE_SA" --resource-group "$STATE_RG" \
  --enable-versioning true --enable-delete-retention true --delete-retention-days 30
az storage container-rm create --storage-account "$STATE_SA" --resource-group "$STATE_RG" --name tfstate
STATE_SCOPE="${SUBSCRIPTION}/resourceGroups/${STATE_RG}/providers/Microsoft.Storage/storageAccounts/${STATE_SA}/blobServices/default/containers/tfstate"
```

The state contains no LamaPoll key. It does contain other secrets:

- the Static Web App deployment token
- the Log Analytics shared keys (unusable, because local authentication is disabled)
- the keys of the function storage account (unusable, because shared keys are disabled)

Both CI identities can read the state, see [accepted risk](#accepted-risk-the-plan-identity-can-read-the-state).

### 3. Identities for GitHub Actions (OIDC)

GitHub gets short-lived tokens through federated credentials. No Azure secret is stored in GitHub. There are two identities, each with exactly one federated credential:

| Identity | Federated credential (subject) | Used by | Permissions |
| --- | --- | --- | --- |
| `github-survrep-infra-apply` | `repo:<repo>:environment:production` | `Apply` job on `main` | Contributor and limited RBAC Administrator on the workload resource group, write access to the state, manages its own app registrations |
| `github-survrep-infra-plan` | `repo:<repo>:pull_request` | `Plan` job on pull requests | Custom role *Survey Reporter Plan* (read the workload resource group only), read access to the state, nothing in Entra ID |

The plan job runs code from the pull request and isn't protected by the `production` environment, so it gets the read-only identity. It plans with `-refresh=false`: a refresh would list app settings and keys, which a read-only identity must not do. As a consequence, drift (changes made outside OpenTofu) only shows up in the plan of the `Apply` job.

```bash
create_identity() { # <display name> <credential name> <subject>
  local client_id
  client_id=$(az ad app create --display-name "$1" --query appId -o tsv)
  az ad sp create --id "$client_id" > /dev/null
  az ad app federated-credential create --id "$client_id" --parameters "{\"name\":\"$2\",\"issuer\":\"https://token.actions.githubusercontent.com\",\"subject\":\"$3\",\"audiences\":[\"api://AzureADTokenExchange\"]}" > /dev/null
  echo "$client_id"
}

APPLY_CLIENT_ID=$(create_identity "github-survrep-infra-apply" "github-production" "repo:${REPO}:environment:production")
PLAN_CLIENT_ID=$(create_identity "github-survrep-infra-plan" "github-pull-request" "repo:${REPO}:pull_request")
APPLY_SP=$(az ad sp show --id "$APPLY_CLIENT_ID" --query id -o tsv)
PLAN_SP=$(az ad sp show --id "$PLAN_CLIENT_ID" --query id -o tsv)

assign() { # <principal object ID> <role> <scope> [extra arguments]
  az role assignment create --assignee-object-id "$1" --assignee-principal-type ServicePrincipal \
    --role "$2" --scope "$3" "${@:4}" > /dev/null
}
```

Permissions of the **apply** identity. They are limited to the workload resource group and the state container; none is on the subscription:

```bash
# Create and change the resources.
assign "$APPLY_SP" Contributor "$WORKLOAD_SCOPE"

# Assign or remove only the three roles the Function App identity needs
# (Storage Blob Data Owner, Key Vault Secrets User, Monitoring Metrics Publisher),
# only to service principals (managed identities), and never to the apply identity itself.
ROLES="b7e6dc6d-f1e8-4753-8033-0f276bb0955b, 4633458b-17de-408a-b874-0445c86b69e6, 3913510d-42f4-4e42-8a64-420c390055eb"
WRITE_ALLOWED="@Request[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {${ROLES}} AND @Request[Microsoft.Authorization/roleAssignments:PrincipalType] ForAnyOfAnyValues:StringEqualsIgnoreCase {'ServicePrincipal'} AND @Request[Microsoft.Authorization/roleAssignments:PrincipalId] ForAnyOfAllValues:GuidNotEquals {${APPLY_SP}}"
DELETE_ALLOWED="@Resource[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {${ROLES}} AND @Resource[Microsoft.Authorization/roleAssignments:PrincipalType] ForAnyOfAnyValues:StringEqualsIgnoreCase {'ServicePrincipal'} AND @Resource[Microsoft.Authorization/roleAssignments:PrincipalId] ForAnyOfAllValues:GuidNotEquals {${APPLY_SP}}"
CONDITION="((!(ActionMatches{'Microsoft.Authorization/roleAssignments/write'})) OR (${WRITE_ALLOWED})) AND ((!(ActionMatches{'Microsoft.Authorization/roleAssignments/delete'})) OR (${DELETE_ALLOWED}))"
assign "$APPLY_SP" "Role Based Access Control Administrator" "$WORKLOAD_SCOPE" \
  --condition "$CONDITION" --condition-version 2.0

# Read and write the state (with lock).
assign "$APPLY_SP" "Storage Blob Data Contributor" "$STATE_SCOPE"
```

The condition combines the documented examples *Constrain roles*, *Constrain roles and principal types* and *Constrain roles and specific groups* (principal ID) from [Examples to delegate Azure role assignment management with conditions](https://learn.microsoft.com/azure/role-based-access-control/delegate-role-assignments-examples). The operator `ForAnyOfAllValues:GuidNotEquals` is described in [Azure condition format](https://learn.microsoft.com/azure/role-based-access-control/conditions-format#foranyofallvalues). OpenTofu assigns roles with `principal_type = "ServicePrincipal"`, which matches the condition.

The apply identity also needs an Entra ID permission to create the two app registrations. `Application.ReadWrite.OwnedBy` only allows managing applications the identity owns, and OpenTofu makes it the owner:

```bash
GRAPH="00000003-0000-0000-c000-000000000000"
APPLICATION_READWRITE_OWNEDBY="18a4783c-866b-4cc7-a460-3d5e5662c884"
az ad app permission add --id "$APPLY_CLIENT_ID" --api "$GRAPH" --api-permissions "${APPLICATION_READWRITE_OWNEDBY}=Role"
az ad app permission admin-consent --id "$APPLY_CLIENT_ID"
```

Permissions of the **plan** identity. With `-refresh=false`, the plan reads only the data sources:

- `azurerm_resource_group` needs `Microsoft.Resources/subscriptions/resourceGroups/read`.
- `azurerm_client_config` and `azuread_client_config` come from the token and need no permission.

The built-in Reader role would also allow `*/read`, including querying logs and telemetry (`Microsoft.OperationalInsights/workspaces/query/read`, `Microsoft.Insights/components/query/read`). So the plan identity gets a custom role that can only read the resource group. It needs no Microsoft Graph permission, because it doesn't read the app registrations.

```bash
cat > plan-role.json <<JSON
{
  "Name": "Survey Reporter Plan",
  "Description": "Read the Survey Reporter resource group for tofu plan -refresh=false. No access to resources or their data.",
  "Actions": ["Microsoft.Resources/subscriptions/resourceGroups/read"],
  "NotActions": [],
  "DataActions": [],
  "NotDataActions": [],
  "AssignableScopes": ["${WORKLOAD_SCOPE}"]
}
JSON
az role definition create --role-definition @plan-role.json
rm plan-role.json

assign "$PLAN_SP" "Survey Reporter Plan" "$WORKLOAD_SCOPE"
assign "$PLAN_SP" "Storage Blob Data Reader" "$STATE_SCOPE"
```

If the first PR plan fails with an authorization error, add exactly the missing action named in the error to the custom role.

#### Accepted risk: the plan identity can read the state

To plan, the plan identity reads the whole state, including the secrets listed under [Remote state](#2-remote-state). The most relevant one is the Static Web App deployment token: whoever has it can deploy a different frontend. Anyone who can push a branch to this repository could read the state through a modified workflow in a pull request. This is accepted, because those people are trusted maintainers and the LamaPoll key isn't in the state.

**Option to reduce it later:** create the Static Web App with `azapi_resource` instead of `azurerm_static_web_app`. azapi doesn't read the deployment token, so the token stays out of the state. The deployment (#15) then fetches it with `az staticwebapp secrets list`, using the apply identity.

### 4. GitHub configuration

Repository secrets and variables (Settings → Secrets and variables → Actions):

| Kind | Name | Value |
| --- | --- | --- |
| Repository secret | `AZURE_PLAN_CLIENT_ID` | `$PLAN_CLIENT_ID` |
| Repository secret | `AZURE_TENANT_ID` | tenant ID (`az account show --query tenantId -o tsv`) |
| Repository secret | `AZURE_SUBSCRIPTION_ID` | `$SUBSCRIPTION_ID` |
| Repository variable | `TFSTATE_RESOURCE_GROUP` | `$STATE_RG` |
| Repository variable | `TFSTATE_STORAGE_ACCOUNT` | `$STATE_SA` |

Create the environment **`production`** (Settings → Environments):

- **Deployment branches and tags (required):** choose *Selected branches and tags* and add only `main`. Without this rule, a workflow on any branch could declare `environment: production` and get a token for the apply identity.
- **Environment secret** `AZURE_CLIENT_ID` = `$APPLY_CLIENT_ID`. Only jobs that run in `production`, and so only on `main`, can read it.
- **No required reviewers:** changes reach `main` only through reviewed pull requests.

### 5. First apply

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
3. Open a pull request. The workflow runs the same checks and posts the `tofu plan` (without refresh, see [identities](#3-identities-for-github-actions-oidc)) as a comment. Review the plan like code.
4. After the merge, the workflow plans again with refresh and applies on `main`.

To run a plan locally against the real state, log in with `az login` and run `tofu init` with the `-backend-config` values from [scripts/init-backend.sh](scripts/init-backend.sh), except `use_oidc=true` (that script is meant for CI). Your account needs the same permissions as the plan identity (plan with `-refresh=false`) or the apply identity.

## Pending

- **Hello World deploy and cold start:** the Hello World app (#20) isn't deployed yet. After the first deploy, measure the first request after at least 30 minutes idle and document it here, e.g. `curl -o /dev/null -s -w "%{time_total}\n" https://<function_app>/api/<function>`.
