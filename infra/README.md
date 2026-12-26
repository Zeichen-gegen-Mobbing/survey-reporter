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

## Set the LamaPoll API key

The key is never stored in code, state, GitHub or logs (NFR-31). Never put a secret into an app setting or any other attribute the provider doesn't mark as sensitive: such values are stored in the state and appear in the plan comment on the public pull request. Use Key Vault references.

1. Assign yourself **Key Vault Secrets Officer** on the Key Vault (`key_vault_name` output).
2. Portal → Key Vault → *Secrets* → *Generate/Import*: name `lamapoll-api-key`, paste the key. Use the portal, not the CLI, so the key isn't in the shell history.
3. Remove your role assignment.
4. Restart the Function App (otherwise it reloads the key within 24 hours).

To rotate the key, add a new version of the secret and restart the Function App.

## Assign users

Only assigned users get a token for the API (NFR-34). With Entra ID Free, users are assigned one by one. Project coordination does this for each Social Visionary app ([decision 0007](../docs/decisions/0007-access-management.md)).

In the [Entra admin center](https://entra.microsoft.com) ([docs](https://learn.microsoft.com/entra/identity/enterprise-apps/assign-user-or-group-access-portal)):

1. *Entra ID* → *Enterprise apps* → *All applications* → set the filter *Application Type* to *All applications* ([docs](https://learn.microsoft.com/entra/identity/enterprise-apps/view-applications-portal)) → search for **Survey Reporter API (prd)** → *Users and groups*.
2. **Give access:** *Add user/group* → select the users → role **Social Visionary** → *Assign*.
3. **Remove access:** select the user → *Remove*.
4. Repeat this in the enterprise application of the other app, with its role.

### Let project coordination assign users

Done once per person and app by an admin with the role *Privileged Role Administrator* ([docs](https://learn.microsoft.com/entra/identity/role-based-access-control/custom-enterprise-apps#assignment-tips)).

**Not tried yet:** limiting this built-in role to one application. If the role isn't offered in step 2 or a check in step 3 fails, stop. Never assign it under *Entra ID* → *Roles & admins*, where it applies to all applications.

1. Open **Survey Reporter API (prd)** as above → *Roles and administrators*.
2. **Cloud Application Administrator** → *Add assignments* → select the person → *Add*.
3. The person signs in and checks *Users and groups*:
   - In this application, *Add user/group* must be enabled.
   - In an enterprise application the person has no role for and doesn't own, it must be disabled. If it is enabled, remove the assignment under *Entra ID* → *Roles & admins* → **Cloud Application Administrator**.
4. Repeat this for the other app, but only if its enterprise application has no application permissions, Entra roles or Azure roles.

The person can also change the settings of the enterprise application, delete it, and add a credential to act as the application, with all permissions it has. That is why step 4 has a condition.

To take the right away, remove the assignment in the same place. Don't add owners instead: OpenTofu removes them at the next apply, and their user IDs would get into the state.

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

## Pending

### Cold Start

Flex Consumption has no always-ready instances (NFR-51), so the first request after an idle period starts an instance. To measure it:

1. Leave the app idle for at least 30 minutes (no requests, no deploy).
2. Measure the first request, then a second one right after it as the warm baseline:

   ```bash
   for i in 1 2; do
     curl --silent --output /dev/null --write-out "HTTP %{http_code}, %{time_total} s\n" "<function_app_url>/api/health"
   done
   ```

3. Repeat on three different days and note date, HTTP status and both times below. The frontend's first page load adds the same delay, because it calls the API directly.

| Date | Cold (first request) | Warm (second request) |
| --- | --- | --- |
| *not measured yet* | | |
