# Bootstrap: names (CAF), region and the remote state storage.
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

run "names_follow_caf" {
  command = plan

  assert {
    condition     = azurerm_resource_group.workload.name == "rg-survrep-prod-gwc"
    error_message = "The workload resource group must be named like in the main configuration (rg-<workload>-<env>-<region>)."
  }

  assert {
    condition     = azurerm_resource_group.state.name == "rg-survrep-tfstate-gwc"
    error_message = "The state resource group must be rg-<workload>-tfstate-<region>."
  }

  assert {
    condition     = azurerm_storage_account.state.name == "stsurvreptfstategwca1b2" && length(azurerm_storage_account.state.name) <= 24
    error_message = "The state storage account must be st<workload>tfstate<region><suffix> with at most 24 characters."
  }

  assert {
    condition     = azurerm_storage_container.state.name == "tfstate"
    error_message = "The state container must be named tfstate, like in scripts/init-backend.sh."
  }
}

run "everything_in_the_eu_region" {
  command = plan

  assert {
    condition     = azurerm_resource_group.workload.location == "germanywestcentral" && azurerm_resource_group.state.location == "germanywestcentral" && azurerm_storage_account.state.location == "germanywestcentral"
    error_message = "Resource groups and state storage must be in the configured EU region (NFR-23)."
  }
}

run "rejects_non_eu_location" {
  command = plan

  variables {
    location = "eastus"
  }

  expect_failures = [var.location]
}

run "longest_names_respect_length_limits" {
  command = plan

  variables {
    workload = "abcdefg"
  }

  assert {
    condition     = length(azurerm_storage_account.state.name) <= 24
    error_message = "State storage account name exceeds 24 characters."
  }
}

run "state_storage_is_locked_down" {
  command = plan

  assert {
    condition     = !azurerm_storage_account.state.shared_access_key_enabled && !azurerm_storage_account.state.allow_nested_items_to_be_public && azurerm_storage_account.state.min_tls_version == "TLS1_2"
    error_message = "State storage must allow only Entra ID access, no public blobs, and TLS 1.2."
  }

  assert {
    condition     = azurerm_storage_account.state.blob_properties[0].versioning_enabled && azurerm_storage_account.state.blob_properties[0].delete_retention_policy[0].days >= 30 && azurerm_storage_account.state.blob_properties[0].container_delete_retention_policy[0].days >= 30
    error_message = "State storage must keep versions and soft-deleted blobs and containers for at least 30 days, so an older state can be restored."
  }

  assert {
    condition     = azurerm_storage_container.state.container_access_type == "private" && azurerm_storage_container.bootstrap_state.container_access_type == "private"
    error_message = "Both state containers must be private."
  }
}

run "region_abbreviations_match_the_main_configuration" {
  command = plan

  assert {
    condition = local.eu_region_abbreviations == {
      for entry in regexall(
        "([a-z]+)\\s*=\\s*\"([a-z]+)\"",
        regex("eu_region_abbreviations = \\{([^}]*)\\}", file("${path.module}/../naming.tf"))[0],
      ) : entry[0] => entry[1]
    }
    error_message = "The EU region map must be the same as in ../naming.tf, so both configurations derive the same workload resource group name."
  }
}
