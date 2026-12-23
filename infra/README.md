# Infrastructure

Azure, Entra ID and GitHub settings as [OpenTofu](https://opentofu.org/) code. Why it looks like this, and which risks remain: [decision 0001](../docs/decisions/0001-tech-stack.md) and [decision 0004](../docs/decisions/0004-infrastructure-access.md).

| Folder | What | Applied by |
| --- | --- | --- |
| [`bootstrap/`](bootstrap/) | State storage, workload resource group, CI identities, GitHub environment, secrets, variables and the "Required CI checks" ruleset | An admin, by hand |
| `infra/` (this folder) | Static Web App, Function App, Key Vault, monitoring, Entra ID app registrations | The [Infrastructure and deploy workflow](../.github/workflows/infra.yml) on `main` |

## Bootstrap

Needed rights:

- **Azure:** Owner on the subscription.
- **Entra ID:** Privileged Role Administrator (grants the Graph permission `Application.ReadWrite.OwnedBy` to the apply identity).
- **GitHub:** repository admin, logged in with `gh auth login` (the GitHub provider uses its token if `GITHUB_TOKEN` is not set).

### Required CI checks

The bootstrap manages the repository ruleset **Required CI checks**: every job of [ci.yml](../.github/workflows/ci.yml) must pass (reported by GitHub Actions) before a pull request can merge into `main`. Repository admins can bypass it only by merging a pull request, not by pushing to `main`. Branches don't need to be up to date before merging, so the merged result on `main` isn't checked again before the deploy (accepted risk, maintainer's decision). After this ruleset is added or a ci.yml job is renamed, run the bootstrap again ([Later runs](#later-runs)); a test fails if the names no longer match ci.yml.

The ruleset **Default** (pull requests, CodeQL, secret scanning) stays hand-made and unmanaged: the GitHub provider 6.13 can't model two of its rules (secret scanning alert resolution, extra approval for unattributed changes) and would drop them on an update.

### First run

The first run uses a local state, then moves it into the storage it created. The override file is ignored by git.

In Git Bash on Windows, run `export MSYS_NO_PATHCONV=1` first. Otherwise Git Bash turns the `/subscriptions/…` scope into a Windows path, and `az role assignment create` fails with `MissingSubscription`.

```bash
az login
az account set --subscription "[SUBSCRIPTION_ID]"
export ARM_SUBSCRIPTION_ID="$(az account show --query id -o tsv)"
cd infra/bootstrap

# 1. Apply with a local state
printf 'terraform {\n  backend "local" {}\n}\n' > backend_override.tf
tofu init
tofu apply

# 2. Give yourself access to the bootstrap state container (keep it for later runs)
STATE_RG=$(tofu output -raw state_resource_group_name)
STATE_SA=$(tofu output -raw state_storage_account_name)
STATE_SA_ID=$(az storage account show --name "$STATE_SA" --resource-group "$STATE_RG" --query id -o tsv)
az role assignment create --assignee "$(az ad signed-in-user show --query id -o tsv)" \
  --role "Storage Blob Data Contributor" \
  --scope "${STATE_SA_ID}/blobServices/default/containers/tfstate-bootstrap"

# 3. Move the state (answer "yes")
rm backend_override.tf
tofu init -migrate-state \
  -backend-config="resource_group_name=${STATE_RG}" \
  -backend-config="storage_account_name=${STATE_SA}" \
  -backend-config="container_name=tfstate-bootstrap" \
  -backend-config="key=bootstrap.tfstate" \
  -backend-config="use_azuread_auth=true"

# 4. Check, then delete the local copies
tofu plan   # must show no changes
rm -f terraform.tfstate terraform.tfstate.backup
```

If step 3 fails with an authorization error, wait a few minutes for the role assignment and retry.

After the first run, check the OIDC subject: `tofu output github_oidc_subject_prefix` must be `repo:<owner>@<owner_id>/<repo>@<repo_id>` with the IDs from `gh api orgs/<owner> --jq .id` and `gh api repos/<owner>/<repo> --jq .id`.

### Later runs

After the change is merged, from `main`, with the same login and exports as above:

```bash
cd infra/bootstrap
tofu init \
  -backend-config="resource_group_name=[TFSTATE_RESOURCE_GROUP]" \
  -backend-config="storage_account_name=[TFSTATE_STORAGE_ACCOUNT]" \
  -backend-config="container_name=tfstate-bootstrap" \
  -backend-config="key=bootstrap.tfstate" \
  -backend-config="use_azuread_auth=true"
tofu apply
```

The names are in the repository variables `TFSTATE_RESOURCE_GROUP` and `TFSTATE_STORAGE_ACCOUNT`.

**Lost bootstrap state:** restore an older version of `bootstrap.tfstate` in the `tfstate-bootstrap` container (versions and soft delete are kept for 30 days).

## First apply of the main configuration

Before the first apply, check that Flex Consumption is offered in the region: `az functionapp list-flexconsumption-locations --query "[?name=='germanywestcentral']" -o table`.

Merge to `main` (or run the workflow with *Run workflow*).

With azurerm 5.16.0, the first apply failed once with `Provider produced inconsistent final plan` for `site_config[0].cors` (`block count changed from 0 to 1`). The provider source suggests the cause: while the Static Web App host name is unknown (both apps created in the same run), the plan drops the CORS block. If it happens, the Static Web App exists by then, so re-run the failed jobs; the second apply sets CORS.

Then:

1. Restart the Function App once, so it resolves the Key Vault reference: `az functionapp restart --name <function_app_name> --resource-group <resource_group_name>`.
2. Set the API key.
3. Assign users.

`tofu output` lists the names, URLs, client IDs and the API scope for the app deployment (#15).

## Set the LamaPoll API key

The key is never stored in code, state, GitHub or logs (NFR-31). Never put a secret into an app setting or any other attribute the provider doesn't mark as sensitive: such values are stored in the state and appear in the plan comment on the public pull request. Use Key Vault references.

1. Assign yourself **Key Vault Secrets Officer** on the Key Vault (`key_vault_name` output).
2. Portal → Key Vault → *Secrets* → *Generate/Import*: name `lamapoll-api-key`, paste the key. Use the portal, not the CLI, so the key isn't in the shell history.
3. Remove your role assignment.
4. Restart the Function App (otherwise it reloads the key within 24 hours).

To rotate the key, add a new version of the secret and restart the Function App.

## Assign users

Only assigned users get a token for the API (NFR-34). With Entra ID Free, users are assigned one by one.

Portal → *Microsoft Entra ID* → *Enterprise applications* → **Survey Reporter API (prd)** → *Users and groups* → *Add user/group* → role **Social Visionary**. This needs an owner of the application or the role *Application Administrator*.

## Change the infrastructure

Locally, no Azure access needed (in `infra/` and in `infra/bootstrap/`):

```bash
tofu fmt -recursive
tofu init -backend=false
tofu validate
tflint --init --config "$(git rev-parse --show-toplevel)/infra/.tflint.hcl"
tflint --config "$(git rev-parse --show-toplevel)/infra/.tflint.hcl"
tofu test
```

The tests mock Azure and GitHub. The pull request runs the same checks and posts a refreshing `tofu plan` of `infra/`, so changes made outside OpenTofu (drift) show up there too and are approved with the pull request. After the merge, the workflow applies `infra/`; the bootstrap is applied by hand.

If a pull request plan fails with an authorization error, add exactly the missing list action named in the error to the custom role in [`bootstrap/access.tf`](bootstrap/access.tf) and run the bootstrap.

## Deploy the app

The [Infrastructure and deploy workflow](../.github/workflows/infra.yml) deploys the Hello World app on `main` (minimal, the full deployment follows in #15). It runs on every push to `main` after a successful apply, in three jobs, so no build code runs where a token for the apply identity can be requested:

1. **Read infrastructure outputs** (`production` environment, apply identity): only `tofu init` and `tofu output`; passes the names and URLs on.
2. **Build app** (no Azure access): `dotnet publish` of the API, and the frontend built with `VITE_API_BASE_URL=<function_app_url>/api`, so the browser calls the Function App directly (CORS). The deploy doesn't run the CI checks (including the NFR-32 secret scan) again: it relies on the required CI checks having passed in the pull request (see [Required CI checks](#required-ci-checks)). If an admin merges a pull request with failing checks (bypass), it still deploys without them (accepted risk, maintainer's decision). Both are uploaded as artifacts (kept 1 day).
3. **Deploy** (`production` environment, apply identity): downloads the artifacts, publishes the API with `az functionapp deployment source config-zip`, and uploads the frontend. The Static Web App deployment token is fetched with `az staticwebapp secrets list` during the run and never stored in GitHub.
4. **Smoke tests** (in the deploy job): `GET /api/hello` must answer and return `Access-Control-Allow-Origin` with the Static Web App URL. The Static Web App must answer.

Expected, but not verified until the first deploy has run:

- With basic publishing auth disabled, config-zip falls back to Microsoft Entra ID authentication ([Disable basic authentication](https://learn.microsoft.com/azure/app-service/configure-basic-auth-disable), Azure CLI 2.48.1 or later).
- The apply identity's Contributor role covers the deploy and `az staticwebapp secrets list`: [Contributor](https://learn.microsoft.com/azure/role-based-access-control/built-in-roles/privileged#contributor) allows all control-plane actions (`*`) except authorization, blueprint, gallery sharing, Purview consents, deployment stack deny settings and subscription cancel or enable. Microsoft names Website Contributor on the Function App for OIDC deploys ([GitHub Actions for Azure Functions](https://learn.microsoft.com/azure/azure-functions/functions-how-to-github-actions)).

To apply and deploy without a push, run the workflow with *Run workflow*.

If the apply fails, nothing is deployed. Re-run the failed jobs, or let the next push apply and deploy again.

## Measure the cold start

Flex Consumption has no always-ready instances (NFR-51), so the first request after an idle period starts an instance. To measure it:

1. Leave the app idle for at least 30 minutes (no requests, no deploy).
2. Measure the first request, then a second one right after it as the warm baseline:

   ```bash
   for i in 1 2; do
     curl --silent --output /dev/null --write-out "HTTP %{http_code}, %{time_total} s\n" "<function_app_url>/api/hello"
   done
   ```

3. Repeat on three different days and note date, HTTP status and both times below. The frontend's first page load adds the same delay, because it calls the API directly.

| Date | Cold (first request) | Warm (second request) |
| --- | --- | --- |
| *not measured yet* | | |
