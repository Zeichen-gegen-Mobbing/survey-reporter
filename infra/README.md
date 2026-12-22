# Infrastructure

All Azure and Entra ID resources are defined as code with [OpenTofu](https://opentofu.org/) in this folder and deployed by the [Infrastructure workflow](../.github/workflows/infra.yml). See [decision 0001](../docs/decisions/0001-tech-stack.md) for why the stack looks like this.

## What is created

| Resource | Name (prod) | Notes |
| --- | --- | --- |
| Resource group | `rg-survrep-prod-gwc` | All resources below. |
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
- Two app settings make both processes log only warnings and errors by default: `AzureFunctionsJobHost__logging__logLevel__default=Warning` for the Functions host (overrides `host.json`) and `Logging__LogLevel__Default=Warning` for the .NET isolated worker (overrides the app's logging configuration).
- The application code must never log survey answers. This is checked in code review, not by the infrastructure.
- Application Insights dependency telemetry records the full URL of every outgoing HTTP call. The LamaPoll client must therefore send the API key in a header, never in the query string, or filter or disable dependency telemetry for the LamaPoll host (NFR-22, NFR-31).

## One-time bootstrap

Done once by someone with **Owner** on the subscription and a role that can grant admin consent in Entra ID (e.g. Privileged Role Administrator). Replace the placeholders in square brackets. Never commit the real values.

```bash
SUBSCRIPTION_ID="[SUBSCRIPTION_ID]"
LOCATION="germanywestcentral"
STATE_RG="rg-survrep-tfstate-gwc"
STATE_SA="[STATE_STORAGE_ACCOUNT]"   # 3-24 lowercase letters/digits, globally unique, e.g. stsurvreptfstategwc<random>
REPO="Zeichen-gegen-Mobbing/survey-reporter"

az login
az account set --subscription "$SUBSCRIPTION_ID"
```

### 1. Remote state

The state lives in a separate resource group, so `tofu destroy` can't delete it. The azurerm backend locks the state with a blob lease. Versioning and soft delete allow restoring an older state.

```bash
az group create --name "$STATE_RG" --location "$LOCATION"
az storage account create --name "$STATE_SA" --resource-group "$STATE_RG" --location "$LOCATION" \
  --sku Standard_LRS --kind StorageV2 --min-tls-version TLS1_2 \
  --allow-blob-public-access false --allow-shared-key-access false
az storage account blob-service-properties update --account-name "$STATE_SA" --resource-group "$STATE_RG" \
  --enable-versioning true --enable-delete-retention true --delete-retention-days 30
az storage container-rm create --storage-account "$STATE_SA" --resource-group "$STATE_RG" --name tfstate
```

The state contains no LamaPoll key. It does contain the Static Web App deployment token, so only the CI identity and admins may read it.

### 2. Identity for GitHub Actions (OIDC)

GitHub gets short-lived tokens through federated credentials. No Azure secret is stored in GitHub.

```bash
CLIENT_ID=$(az ad app create --display-name "github-survrep-infra" --query appId -o tsv)
az ad sp create --id "$CLIENT_ID"
SP_OBJECT_ID=$(az ad sp show --id "$CLIENT_ID" --query id -o tsv)

# apply on main (environment "production") and plan on pull requests
az ad app federated-credential create --id "$CLIENT_ID" --parameters "{\"name\":\"github-production\",\"issuer\":\"https://token.actions.githubusercontent.com\",\"subject\":\"repo:${REPO}:environment:production\",\"audiences\":[\"api://AzureADTokenExchange\"]}"
az ad app federated-credential create --id "$CLIENT_ID" --parameters "{\"name\":\"github-pull-request\",\"issuer\":\"https://token.actions.githubusercontent.com\",\"subject\":\"repo:${REPO}:pull_request\",\"audiences\":[\"api://AzureADTokenExchange\"]}"
```

Azure permissions:

```bash
SCOPE="/subscriptions/${SUBSCRIPTION_ID}"

# Create and change the resources (OpenTofu creates the resource group).
az role assignment create --assignee-object-id "$SP_OBJECT_ID" --assignee-principal-type ServicePrincipal \
  --role Contributor --scope "$SCOPE"

# Assign only the three roles the Function App identity needs:
# Storage Blob Data Owner, Key Vault Secrets User, Monitoring Metrics Publisher.
ROLES="b7e6dc6d-f1e8-4753-8033-0f276bb0955b, 4633458b-17de-408a-b874-0445c86b69e6, 3913510d-42f4-4e42-8a64-420c390055eb"
CONDITION="((!(ActionMatches{'Microsoft.Authorization/roleAssignments/write'})) OR (@Request[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {${ROLES}})) AND ((!(ActionMatches{'Microsoft.Authorization/roleAssignments/delete'})) OR (@Resource[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {${ROLES}}))"
az role assignment create --assignee-object-id "$SP_OBJECT_ID" --assignee-principal-type ServicePrincipal \
  --role "Role Based Access Control Administrator" --scope "$SCOPE" \
  --condition "$CONDITION" --condition-version 2.0

# Read and write the state.
az role assignment create --assignee-object-id "$SP_OBJECT_ID" --assignee-principal-type ServicePrincipal \
  --role "Storage Blob Data Contributor" \
  --scope "${SCOPE}/resourceGroups/${STATE_RG}/providers/Microsoft.Storage/storageAccounts/${STATE_SA}"
```

Entra ID permission to create the two app registrations. `Application.ReadWrite.OwnedBy` only allows managing applications the identity owns, and OpenTofu makes it the owner:

```bash
GRAPH="00000003-0000-0000-c000-000000000000"
APPLICATION_READWRITE_OWNEDBY="18a4783c-866b-4cc7-a460-3d5e5662c884"
az ad app permission add --id "$CLIENT_ID" --api "$GRAPH" --api-permissions "${APPLICATION_READWRITE_OWNEDBY}=Role"
az ad app permission admin-consent --id "$CLIENT_ID"
```

### 3. GitHub configuration

In the repository settings:

| Kind | Name | Value |
| --- | --- | --- |
| Secret | `AZURE_CLIENT_ID` | `$CLIENT_ID` |
| Secret | `AZURE_TENANT_ID` | tenant ID (`az account show --query tenantId -o tsv`) |
| Secret | `AZURE_SUBSCRIPTION_ID` | `$SUBSCRIPTION_ID` |
| Variable | `TFSTATE_RESOURCE_GROUP` | `$STATE_RG` |
| Variable | `TFSTATE_STORAGE_ACCOUNT` | `$STATE_SA` |

Create the environment **`production`**:

- **Deployment branches:** `main` only. Only runs on `main` can then get the token for the `environment:production` subject.
- **Required reviewers (optional):** add reviewers to approve every apply. No code change is needed.

### 4. First apply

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
3. Open a pull request. The workflow runs the same checks and posts the `tofu plan` as a comment. Review the plan like code.
4. After the merge, the workflow applies the plan on `main` (after approval, if configured for `production`).

To run a plan locally against the real state, log in with `az login` and pass the backend settings from the workflow to `tofu init`. Your account needs the same permissions as the CI identity.

## Pending

- **Hello World deploy and cold start:** the Hello World app (#20) isn't deployed yet. After the first deploy, measure the first request after at least 30 minutes idle and document it here, e.g. `curl -o /dev/null -s -w "%{time_total}\n" https://<function_app>/api/<function>`.
