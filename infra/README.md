# Infrastructure

Azure, Entra ID and GitHub settings as [OpenTofu](https://opentofu.org/) code. Why it looks like this, and which risks remain: [decision 0001](../docs/decisions/0001-tech-stack.md) and [decision 0004](../docs/decisions/0004-infrastructure-access.md).

| Folder | What | Applied by |
| --- | --- | --- |
| [`bootstrap/`](bootstrap/) | State storage, workload resource group, CI identities, GitHub environment, secrets and variables | An admin, by hand |
| `infra/` (this folder) | Static Web App, Function App, Key Vault, monitoring, Entra ID app registrations | The [Infrastructure workflow](../.github/workflows/infra.yml) on `main` |

## Bootstrap

Needed rights:

- **Azure:** Owner on the subscription.
- **Entra ID:** Privileged Role Administrator (grants the Graph permission `Application.ReadWrite.OwnedBy` to the apply identity).
- **GitHub:** repository admin, logged in with `gh auth login` (the GitHub provider uses its token if `GITHUB_TOKEN` is not set).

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

Merge to `main` (or run the workflow with *Run workflow*). Then:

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

To plan against the real state locally, log in and export as in the bootstrap steps (`az login`, `az account set`, `ARM_SUBSCRIPTION_ID`), then use the backend settings of the [`tofu-init-backend` action](../.github/actions/tofu-init-backend/action.yml) without `use_oidc`:

```bash
cd infra
tofu init \
  -backend-config="resource_group_name=[TFSTATE_RESOURCE_GROUP]" \
  -backend-config="storage_account_name=[TFSTATE_STORAGE_ACCOUNT]" \
  -backend-config="container_name=tfstate" \
  -backend-config="key=survey-reporter.tfstate" \
  -backend-config="use_azuread_auth=true"
tofu plan -lock=false
```

The plan refreshes, so your account needs:

- Storage Blob Data Contributor on the `tfstate` container (step 2 of the first bootstrap run);
- on the workload resource group, Reader plus the list actions in [`bootstrap/access.tf`](bootstrap/access.tf), or Contributor/Owner;
- read access to the two Entra ID app registrations (e.g. as an owner, or a directory role that can read applications).

## Pending

- **Hello World deploy and cold start** (#20): after the first deploy, measure the first request after at least 30 minutes idle and document it here.
