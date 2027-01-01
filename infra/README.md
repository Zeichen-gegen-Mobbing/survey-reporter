# Infrastructure

Azure, Entra ID and GitHub settings as [OpenTofu](https://opentofu.org/) code. Why it looks like this, and which risks remain: [decision 0001](../docs/decisions/0001-tech-stack.md) and [decision 0004](../docs/decisions/0004-infrastructure-access.md).

| Folder | What | Applied by |
| --- | --- | --- |
| [`bootstrap/`](bootstrap/) | State storage, production and staging resource groups, staging budget alert, CI identities, GitHub environments, secrets, variables and the "Required CI checks" ruleset | An admin, by hand |
| `infra/` (this folder) | Static Web App, Function App, Key Vault, monitoring, Entra ID app registrations; in staging also the [fake LamaPoll API](../tools/fake-lamapoll/) | The [Infrastructure and deploy workflow](../.github/workflows/infra.yml) on `main` |

## Bootstrap

Needed rights:

- **Azure:** Owner on the subscription.
- **Entra ID:** Privileged Role Administrator (grants Graph permissions to the CI identities).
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

Before you confirm, check that the plan replaces or destroys nothing unless the pull request says so: a mistake here affects the production state and access.

**Lost bootstrap state:** restore an older version of `bootstrap.tfstate` in the `tfstate-bootstrap` container (versions and soft delete are kept for 30 days).

## Set the LamaPoll API key

Not for staging (`stg`), which gets a random value instead ([decision 0005](../docs/decisions/0005-staging-environments.md)).

The key is never stored in code, state, GitHub or logs (NFR-31). Never put a secret into an app setting or any other attribute the provider doesn't mark as sensitive: such values are stored in the state and appear in the plan comment on the public pull request. Use Key Vault references.

1. Assign yourself **Key Vault Secrets Officer** on the Key Vault (`key_vault_name` output).
2. Portal → Key Vault → *Secrets* → *Generate/Import*: name `lamapoll-api-key`, paste the key. Use the portal, not the CLI, so the key isn't in the shell history.
3. Remove your role assignment.
4. Make the Function App load the key ([docs](https://learn.microsoft.com/azure/app-service/app-service-key-vault-references#understand-rotation)). A restart is not enough: Azure caches the key for up to 24 hours. After `az login`, in PowerShell or bash, with the outputs `resource_group_name` and `function_app_name`:

   ```bash
   az account set --subscription "[SUBSCRIPTION_ID]"
   az rest --method post --url "https://management.azure.com/subscriptions/{subscriptionId}/resourceGroups/[RESOURCE_GROUP]/providers/Microsoft.Web/sites/[FUNCTION_APP]/config/configreferences/appsettings/refresh?api-version=2022-03-01"
   ```

   Keep `{subscriptionId}` as it is: `az rest` fills it in.
5. Check that `<function_app_url>/api/health` answers 200. If LamaPoll rejects the key, it answers 500 and the reason is in the logs. While the old key is still valid, 200 does not prove that the new one is used. If LamaPoll still rejects the key, add any app setting to the Function App, because that restarts the app and reloads the key, and remove the setting again afterwards.

To rotate the key, add a new version of the secret in step 2 and follow all steps.

## Change the survey

The API evaluates the LamaPoll survey whose name is exactly `lamapoll_survey_name` ([variables.tf](variables.tf)).

## Assign users

Only assigned users get a token for the API (NFR-34). With Entra ID Free, users are assigned one by one. Project coordination does this for each Social Visionary app ([decision 0007](../docs/decisions/0007-access-management.md)).

In the [Entra admin center](https://entra.microsoft.com) ([docs](https://learn.microsoft.com/entra/identity/enterprise-apps/assign-user-or-group-access-portal)):

1. *Entra ID* → *Enterprise apps* → *All applications* → set the filter *Application Type* to *All applications* ([docs](https://learn.microsoft.com/entra/identity/enterprise-apps/view-applications-portal)) → search for **Survey Reporter API (prd)** → *Users and groups*.
2. **Give access:** *Add user/group* → select the users → role **Social Visionary** → *Assign*.
3. **Remove access:** select the user → *Remove*.
4. Repeat this in the enterprise application of the other app, with its role.

### Let project coordination assign users

An owner of an enterprise application can assign users to it, without an admin role. An admin with at least the role *Cloud Application Administrator* adds the owner, once per person and app ([docs](https://learn.microsoft.com/entra/identity/enterprise-apps/assign-app-owners)):

1. Open **Survey Reporter API (prd)** as above → *Owners* → *Add* → select the person → *Select*.
2. The person signs in to the admin center and checks that *Users and groups* → *Add user/group* is enabled. If the person can't use the admin center, check the tenant setting *Restrict access to Microsoft Entra administration portal*: *Yes* can keep owners without an admin role out ([docs](https://learn.microsoft.com/entra/identity/enterprise-apps/assign-app-owners#assign-an-owner)).
3. Repeat this for the other app, but only if its enterprise application has no application permissions, Entra roles or Azure roles: an owner can act as the application, with all permissions it has. If code manages that app's owners, its next deployment may remove the person.

Owners can also change or delete the application and add other owners. For single-tenant OpenID Connect and SAML applications, such as this one, the person also becomes an owner of the app registration ([docs](https://learn.microsoft.com/entra/identity/enterprise-apps/overview-assign-app-owners)).

To take the right away, remove the person under *Owners* in the enterprise application and, if listed there, in the app registration. Never remove the deploy identity there: it can only change applications it owns.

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

## Cold Start

Flex Consumption has no always-ready instances (NFR-51), so the first request after an idle period starts an instance. To measure it:

1. Leave the app idle for at least 30 minutes (no requests, no deploy). Check it without calling the app, otherwise wait longer:
   - In the Function App's Azure Monitor metrics, `InstanceCount` has no data point and `OnDemandFunctionExecutionCount` no executions for at least 30 minutes. That a minute without an `InstanceCount` data point means zero instances is not confirmed in Microsoft's docs.
   - No newer run on `main` has deployed.

   Don't rely on `az webapp list-instances`: on Flex Consumption it listed no instances while `InstanceCount` showed one.

2. Measure the first request, then a second one right after it as the warm baseline:

   ```bash
   for i in 1 2; do
     curl --silent --output /dev/null --write-out "HTTP %{http_code}, %{time_total} s\n" "<function_app_url>/api/health"
   done
   ```

3. Take several measurements per day, on three different days (by UTC date), and note date and time, HTTP status and both times below. Between two measurements, wait about 60 minutes, then repeat the check in step 1. The frontend's first page load adds the same delay, because it calls the API directly.

The times are measured with curl from a local machine, so they include its network latency. The rows with `/api/hello` were measured before #2 replaced it with `/api/health`, which also reads the Entra ID metadata, so the times of the two endpoints are not directly comparable. "Idle before" is how long `InstanceCount` had no data point and `OnDemandFunctionExecutionCount` no executions before the cold request.

| Date and time (UTC) | Endpoint | HTTP status | Cold (first request) | Warm (second request) | Idle before (no `InstanceCount` / no execution) |
| --- | --- | --- | --- | --- | --- |
| 2026-12-23 23:05 | `/api/hello` | 200, 200 | 2.05 s | 0.51 s | 34 min / 36 min |
| 2026-12-24 00:51 | `/api/hello` | 200, 200 | 4.21 s | 0.57 s | 32 min / 104 min |
| 2026-12-24 09:08 | `/api/hello` | 200, 200 | 7.92 s | 1.36 s | 493 min / 496 min |
| 2026-12-24 12:29 | `/api/hello` | 200, 200 | 1.68 s | 0.18 s | 171 min / 199 min |
| 2026-12-24 13:30 | `/api/hello` | 200, 200 | 2.21 s | 1.56 s | 33 min / 59 min |
| 2026-12-24 14:42 | `/api/hello` | 200, 200 | 3.75 s | 2.64 s | 33 min / 71 min |
| 2026-12-24 15:43 | `/api/hello` | 200, 200 | 1.88 s | 0.41 s | 57 min / 59 min |
| 2026-12-24 16:55 | `/api/hello` | 200, 200 | 5.13 s | 0.52 s | 32 min / 33 min |
| 2026-12-25 13:47 | `/api/health` | 200, 200 | 2.26 s | 0.35 s | 815 min / 906 min |
