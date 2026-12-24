# Bootstrap: GitHub environment, secrets and variables for the Infrastructure and deploy workflow,
# and the required CI checks ruleset.
# Azure and GitHub providers are mocked, so the tests need no access.
# All IDs are synthetic placeholders, never real tenant or subscription IDs.

mock_provider "azurerm" {
  mock_data "azurerm_client_config" {
    defaults = {
      tenant_id       = "00000000-0000-0000-0000-000000000000"
      subscription_id = "00000000-0000-0000-0000-000000000000"
      object_id       = "00000000-0000-0000-0000-000000000000"
      client_id       = "00000000-0000-0000-0000-000000000000"
    }
  }

  mock_data "azurerm_subscription" {
    defaults = {
      id              = "/subscriptions/00000000-0000-0000-0000-000000000000"
      subscription_id = "00000000-0000-0000-0000-000000000000"
      tenant_id       = "00000000-0000-0000-0000-000000000000"
    }
  }

  mock_resource "azurerm_resource_group" {
    defaults = {
      id = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg-test"
    }
  }

  mock_resource "azurerm_storage_account" {
    defaults = {
      id = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg-state/providers/Microsoft.Storage/storageAccounts/sttest"
    }
  }

  mock_resource "azurerm_storage_container" {
    defaults = {
      id = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg-state/providers/Microsoft.Storage/storageAccounts/sttest/blobServices/default/containers/tfstate"
    }
  }

  mock_resource "azurerm_role_definition" {
    defaults = {
      role_definition_resource_id = "/subscriptions/00000000-0000-0000-0000-000000000000/providers/Microsoft.Authorization/roleDefinitions/55555555-5555-5555-5555-555555555555"
    }
  }
}

mock_provider "azuread" {
  mock_data "azuread_client_config" {
    defaults = {
      tenant_id = "00000000-0000-0000-0000-000000000000"
      object_id = "00000000-0000-0000-0000-000000000000"
      client_id = "00000000-0000-0000-0000-000000000000"
    }
  }

  mock_data "azuread_service_principal" {
    defaults = {
      object_id = "66666666-6666-6666-6666-666666666666"
      app_role_ids = {
        "Application.ReadWrite.OwnedBy" = "18a4783c-866b-4cc7-a460-3d5e5662c884"
        "Application.Read.All"          = "9a5d68dd-52b0-4cc2-bd40-abcf44ac3a30"
      }
    }
  }

  mock_resource "azuread_application" {
    defaults = {
      id        = "/applications/22222222-2222-2222-2222-222222222222"
      object_id = "22222222-2222-2222-2222-222222222222"
      client_id = "33333333-3333-3333-3333-333333333333"
    }
  }

  mock_resource "azuread_service_principal" {
    defaults = {
      object_id = "44444444-4444-4444-4444-444444444444"
    }
  }
}

mock_provider "github" {
  mock_data "github_organization" {
    defaults = {
      id = "111111111"
    }
  }

  mock_data "github_repository" {
    defaults = {
      repo_id = 222222222
    }
  }
}

override_resource {
  target = random_string.suffix
  values = {
    result = "a1b2"
  }
}

override_resource {
  target = azurerm_storage_container.bootstrap_state
  values = {
    id = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg-state/providers/Microsoft.Storage/storageAccounts/sttest/blobServices/default/containers/tfstate-bootstrap"
  }
}

override_resource {
  target = azuread_application.staging
  values = {
    id        = "/applications/99999999-9999-9999-9999-999999999999"
    object_id = "99999999-9999-9999-9999-999999999999"
    client_id = "99999999-9999-9999-9999-999999999998"
  }
}

run "github_settings" {
  command = plan

  assert {
    condition     = github_repository_environment.production.environment == "production" && github_repository_environment.production.repository == "survey-reporter"
    error_message = "The environment of the Apply job must be called production."
  }

  assert {
    condition     = !github_repository_environment.production.deployment_branch_policy[0].protected_branches && github_repository_environment.production.deployment_branch_policy[0].custom_branch_policies
    error_message = "The production environment must use a custom branch policy, so only listed branches can use it."
  }

  assert {
    condition     = github_repository_environment_deployment_policy.main.branch_pattern == "main" && github_repository_environment_deployment_policy.main.environment == github_repository_environment.production.environment
    error_message = "Only the main branch may deploy to production, so no other branch gets the apply identity's token."
  }

  assert {
    condition     = github_repository_environment.production.can_admins_bypass == false
    error_message = "Admins must not bypass the production branch policy."
  }

  assert {
    condition     = length(github_repository_environment.production.reviewers) == 0
    error_message = "production has no required reviewers: changes reach main only through reviewed pull requests."
  }

  assert {
    condition     = github_actions_environment_secret.apply_client_id.secret_name == "AZURE_CLIENT_ID" && github_actions_environment_secret.apply_client_id.environment == github_repository_environment.production.environment
    error_message = "The apply identity's client ID must be a production environment secret, so only main can use it."
  }

  assert {
    condition     = github_repository_environment.staging.environment == "staging" && github_repository_environment.staging.repository == "survey-reporter" && github_repository_environment.staging.environment != github_repository_environment.production.environment
    error_message = "The staging jobs must have their own environment."
  }

  assert {
    condition     = !github_repository_environment.staging.deployment_branch_policy[0].protected_branches && github_repository_environment.staging.deployment_branch_policy[0].custom_branch_policies && !github_repository_environment.staging.can_admins_bypass
    error_message = "The staging environment must use a custom branch policy that admins can't bypass."
  }

  assert {
    condition     = toset([for p in github_repository_environment_deployment_policy.staging : p.branch_pattern]) == toset(["refs/pull/*/merge", "main"]) && alltrue([for p in github_repository_environment_deployment_policy.staging : p.environment == github_repository_environment.staging.environment])
    error_message = "Only pull request runs and main (closed workflow of a merged pull request) may use the staging environment."
  }

  assert {
    condition     = length(github_repository_environment.staging.reviewers) == 0
    error_message = "staging has no required reviewers: each pull request deploys automatically (decision 0005)."
  }

  assert {
    condition     = github_actions_environment_secret.staging_client_id.secret_name == "AZURE_CLIENT_ID" && github_actions_environment_secret.staging_client_id.environment == github_repository_environment.staging.environment && github_actions_environment_secret.staging_client_id.value == azuread_application.staging.client_id
    error_message = "The staging environment must get the staging identity's client ID, never the apply identity's."
  }

  assert {
    condition     = toset(keys(github_actions_secret.repository)) == toset(["AZURE_PLAN_CLIENT_ID", "AZURE_TENANT_ID", "AZURE_SUBSCRIPTION_ID"])
    error_message = "Plan client ID, tenant ID and subscription ID must be repository secrets."
  }

  assert {
    condition     = toset(keys(github_actions_variable.repository)) == toset(["TFSTATE_RESOURCE_GROUP", "TFSTATE_STORAGE_ACCOUNT"])
    error_message = "The state resource group and storage account must be repository variables."
  }

  assert {
    condition     = github_actions_variable.repository["TFSTATE_RESOURCE_GROUP"].value == "rg-survrep-tfstate-gwc" && github_actions_variable.repository["TFSTATE_STORAGE_ACCOUNT"].value == "stsurvreptfstategwca1b2"
    error_message = "The state variables must point to the bootstrap's state storage."
  }

  assert {
    condition = toset(flatten(regexall("secrets\\.([A-Za-z0-9_]+)", file("${path.module}/../../.github/workflows/infra.yml")))) == toset(concat(
      keys(github_actions_secret.repository),
      [github_actions_environment_secret.apply_client_id.secret_name],
    ))
    error_message = "The secrets the bootstrap sets must be exactly the secrets .github/workflows/infra.yml reads."
  }

  assert {
    condition     = toset(flatten(regexall("vars\\.([A-Za-z0-9_]+)", file("${path.module}/../../.github/workflows/infra.yml")))) == toset(keys(github_actions_variable.repository))
    error_message = "The variables the bootstrap sets must be exactly the variables .github/workflows/infra.yml reads."
  }

  assert {
    condition     = strcontains(file("${path.module}/../../.github/workflows/infra.yml"), "environment: ${github_repository_environment.production.environment}")
    error_message = "The Apply job must run in the environment the bootstrap creates."
  }

  # Drift (maintainer's decision, see docs/decisions/0004-infrastructure-access.md):
  # pull request plans refresh, so drift shows up in the review. No drift stop.
  assert {
    condition     = strcontains(file("${path.module}/../../.github/workflows/infra.yml"), "run: tofu plan -lock=false -no-color -out=tfplan") && !strcontains(file("${path.module}/../../.github/workflows/infra.yml"), "-refresh=false")
    error_message = "The pull request plan must refresh, so drift shows up in the review."
  }

  assert {
    condition     = !strcontains(file("${path.module}/../../.github/workflows/infra.yml"), "apply_despite_drift") && !strcontains(file("${path.module}/../../.github/workflows/infra.yml"), "-refresh-only")
    error_message = "The apply job has no drift stop and no override input."
  }
}

# The deploy on main relies on the CI checks having passed in the pull request,
# so every ci.yml job is a required status check of the default branch.
run "required_ci_checks" {
  command = plan

  assert {
    # Only matrix.include with ${{ matrix.name }} in the job name is expanded (the e2e job);
    # other matrix forms in ci.yml would need this expression extended.
    condition = toset([for check in github_repository_ruleset.this.rules[0].required_status_checks[0].required_check : check.context]) == toset(flatten([
      for id, job in yamldecode(file("${path.module}/../../.github/workflows/ci.yml")).jobs :
      can(job.strategy.matrix.include) ? [for entry in job.strategy.matrix.include : replace(job.name, "$${{ matrix.name }}", entry.name)] : [job.name]
    ]))
    error_message = "The required status checks must be exactly the job names of .github/workflows/ci.yml, as GitHub reports them (matrix names expanded)."
  }

  assert {
    condition     = alltrue([for check in github_repository_ruleset.this.rules[0].required_status_checks[0].required_check : check.integration_id == 15368])
    error_message = "Only GitHub Actions (app ID 15368) may satisfy the required checks."
  }

  assert {
    condition     = github_repository_ruleset.this.rules[0].required_status_checks[0].strict_required_status_checks_policy != true
    error_message = "Branches don't need to be up to date before merging (maintainer's decision)."
  }

  assert {
    condition     = github_repository_ruleset.this.target == "branch" && github_repository_ruleset.this.enforcement == "active" && github_repository_ruleset.this.repository == "survey-reporter"
    error_message = "The ruleset must be an active branch ruleset of the repository."
  }

  assert {
    condition     = github_repository_ruleset.this.conditions[0].ref_name[0].include == tolist(["~DEFAULT_BRANCH"]) && length(github_repository_ruleset.this.conditions[0].ref_name[0].exclude) == 0
    error_message = "The ruleset must apply to the default branch only."
  }

  assert {
    condition     = length(github_repository_ruleset.this.bypass_actors) == 1 && github_repository_ruleset.this.bypass_actors[0].actor_type == "RepositoryRole" && github_repository_ruleset.this.bypass_actors[0].actor_id == 5 && github_repository_ruleset.this.bypass_actors[0].bypass_mode == "pull_request"
    error_message = "Only repository admins (RepositoryRole 5) may bypass the required checks, and only by merging a pull request, never by pushing to main."
  }
}
