# Bootstrap: GitHub environment, secrets and variables for the Infrastructure workflow.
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
  # apply stops when Azure drifted from the state; a manual run can apply anyway.
  assert {
    condition     = strcontains(file("${path.module}/../../.github/workflows/infra.yml"), "tofu plan -refresh-only -no-color -out=drift.tfplan")
    error_message = "The Apply job must check for drift with a refresh-only plan before it applies."
  }

  # -detailed-exitcode also returns 2 for output-only changes (e.g. the first
  # apply or a new output), so drift is counted from the plan's resource_drift.
  assert {
    condition     = !strcontains(file("${path.module}/../../.github/workflows/infra.yml"), "-detailed-exitcode") && strcontains(file("${path.module}/../../.github/workflows/infra.yml"), "[.resource_drift[]?] | length")
    error_message = "The drift check must count resource_drift, not rely on the plan's exit code."
  }

  # app_settings aren't sensitive in the provider schema, so the public log
  # shows only the drifted resource addresses, not their values (NFR-22/31).
  assert {
    condition     = strcontains(file("${path.module}/../../.github/workflows/infra.yml"), ".resource_drift[].address")
    error_message = "The drift log must list only the drifted resource addresses."
  }

  assert {
    condition     = length(regexall("apply_despite_drift:\\s+description: [^\\n]+\\s+type: boolean\\s+default: false", file("${path.module}/../../.github/workflows/infra.yml"))) == 1
    error_message = "Only a manual run may apply despite drift: workflow_dispatch needs a boolean input apply_despite_drift that defaults to false."
  }

  assert {
    condition     = strcontains(file("${path.module}/../../.github/workflows/infra.yml"), "github.event_name == 'workflow_dispatch' && inputs.apply_despite_drift")
    error_message = "The override must only work for manual runs, never for pushes to main."
  }
}
