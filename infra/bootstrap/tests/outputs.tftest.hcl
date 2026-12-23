# Bootstrap: outputs for the backend configuration and the runbook.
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

run "outputs" {
  command = plan

  assert {
    condition     = output.state_resource_group_name == "rg-survrep-tfstate-gwc" && output.state_storage_account_name == "stsurvreptfstategwca1b2" && output.state_container_name == "tfstate"
    error_message = "The outputs must name the state storage."
  }

  assert {
    condition     = output.backend_config.bootstrap.key == "bootstrap.tfstate" && output.backend_config.main.key == "survey-reporter.tfstate"
    error_message = "Bootstrap and main configuration must keep their state under different keys."
  }

  assert {
    condition = alltrue([
      for c in values(output.backend_config) :
      c.resource_group_name == output.state_resource_group_name && c.storage_account_name == output.state_storage_account_name && c.use_azuread_auth
    ])
    error_message = "Both backends must use the bootstrap's state storage with Entra ID auth."
  }

  assert {
    condition     = output.backend_config.main.container_name == output.state_container_name && output.backend_config.bootstrap.container_name == output.bootstrap_state_container_name && output.bootstrap_state_container_name == "tfstate-bootstrap"
    error_message = "The bootstrap state must be in its own container, separate from the main state that CI can access."
  }

  assert {
    condition     = strcontains(file("${path.module}/../../.github/actions/tofu-init-backend/action.yml"), "default: ${output.backend_config.main.key}") && strcontains(file("${path.module}/../../.github/actions/tofu-init-backend/action.yml"), "default: ${output.state_container_name}")
    error_message = "The tofu-init-backend action must default to the same state key and container as the bootstrap outputs."
  }

  assert {
    condition     = output.workload_resource_group_name == "rg-survrep-prd-gwc"
    error_message = "The workload resource group output must match the main configuration's name."
  }

  assert {
    condition     = output.github_oidc_subject_prefix == "repo:Zeichen-gegen-Mobbing@111111111/survey-reporter@222222222" && startswith(azuread_application_federated_identity_credential.apply.subject, "${output.github_oidc_subject_prefix}:")
    error_message = "github_oidc_subject_prefix must show the prefix the federated credentials use, so it can be compared with GitHub's IDs."
  }
}
