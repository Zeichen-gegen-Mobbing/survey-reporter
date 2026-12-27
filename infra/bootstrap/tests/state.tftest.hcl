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

  mock_resource "azurerm_monitor_action_group" {
    defaults = {
      id = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg-state/providers/Microsoft.Insights/actionGroups/ag-test"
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
  target = azurerm_resource_group.staging
  values = {
    id = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg-staging"
  }
}

override_resource {
  target = time_static.this
  values = {
    rfc3339 = "2026-10-17T12:34:56Z"
  }
}

run "state_storage_names_and_regions" {
  command = plan

  assert {
    condition     = azurerm_resource_group.production.name == "rg-survrep-prd-gwc"
    error_message = "The workload resource group must be named like in the main configuration (rg-<workload>-<env>-<region>)."
  }

  assert {
    condition     = azurerm_resource_group.state.name == "rg-survrep-tfstate-gwc"
    error_message = "The state resource group must be rg-<workload>-tfstate-<region>."
  }

  assert {
    condition     = azurerm_storage_account.this.name == "stsurvreptfstategwca1b2" && length(azurerm_storage_account.this.name) <= 24
    error_message = "The state storage account must be st<workload>tfstate<region><suffix> with at most 24 characters."
  }

  assert {
    condition     = azurerm_storage_container.state.name == "tfstate"
    error_message = "The state container must be named tfstate, like in .github/actions/tofu-init-backend."
  }

  assert {
    condition     = azurerm_resource_group.staging.name == "rg-survrep-stg-gwc" && azurerm_resource_group.staging.tags["environment"] == "stg"
    error_message = "The staging resource group must be named like in the main configuration with environment stg."
  }

  assert {
    condition     = azurerm_storage_container.staging_state.name == "tfstate-stg" && azurerm_storage_container.staging_state.container_access_type == "private"
    error_message = "Staging must keep its state in its own private container, separate from the production and bootstrap state."
  }

  assert {
    condition     = azurerm_resource_group.staging.location == "germanywestcentral"
    error_message = "The staging resource group must be in the configured EU region (NFR-23)."
  }

  assert {
    condition     = azurerm_resource_group.production.location == "germanywestcentral" && azurerm_resource_group.state.location == "germanywestcentral" && azurerm_storage_account.this.location == "germanywestcentral"
    error_message = "Resource groups and state storage must be in the configured EU region (NFR-23)."
  }

  assert {
    condition     = !azurerm_storage_account.this.shared_access_key_enabled && !azurerm_storage_account.this.allow_nested_items_to_be_public && azurerm_storage_account.this.min_tls_version == "TLS1_2"
    error_message = "State storage must allow only Entra ID access, no public blobs, and TLS 1.2."
  }

  assert {
    condition     = azurerm_storage_account.this.blob_properties[0].versioning_enabled && azurerm_storage_account.this.blob_properties[0].delete_retention_policy[0].days >= 30 && azurerm_storage_account.this.blob_properties[0].container_delete_retention_policy[0].days >= 30
    error_message = "State storage must keep versions and soft-deleted blobs and containers for at least 30 days, so an older state can be restored."
  }

  assert {
    condition     = azurerm_storage_container.state.container_access_type == "private" && azurerm_storage_container.bootstrap_state.container_access_type == "private"
    error_message = "Both state containers must be private."
  }

  assert {
    condition = local.eu_region_abbreviations == {
      for entry in regexall(
        "([a-z]+)\\s*=\\s*\"([a-z]+)\"",
        regex("eu_region_abbreviations = \\{([^}]*)\\}", file("${path.module}/../locals.tf"))[0],
      ) : entry[0] => entry[1]
    }
    error_message = "The EU region map must be the same as in ../locals.tf, so both configurations derive the same workload resource group name."
  }
}

run "staging_budget" {
  command = plan

  assert {
    condition     = azurerm_consumption_budget_resource_group.this.time_grain == "Monthly" && azurerm_consumption_budget_resource_group.this.amount == 1
    error_message = "Staging must have a monthly budget with a low default amount."
  }

  assert {
    condition     = azurerm_consumption_budget_resource_group.this.resource_group_id == azurerm_resource_group.staging.id
    error_message = "The budget must be on the staging resource group."
  }

  assert {
    condition     = one(azurerm_consumption_budget_resource_group.this.time_period).start_date == "2026-10-01T00:00:00Z"
    error_message = "The budget must start on the first day of the month it is created in."
  }

  assert {
    condition     = one(azurerm_consumption_budget_resource_group.this.notification).enabled != false && one(azurerm_consumption_budget_resource_group.this.notification).threshold <= 100 && one(azurerm_consumption_budget_resource_group.this.notification).contact_groups == tolist([azurerm_monitor_action_group.this.id])
    error_message = "The budget must notify the action group at the latest when the amount is reached."
  }

  assert {
    condition     = one(azurerm_monitor_action_group.this.arm_role_receiver).role_id == "8e3af657-a8ff-443c-a75c-2fe8c4bcb635" && length(azurerm_monitor_action_group.this.email_receiver) == 0 && length(coalesce(one(azurerm_consumption_budget_resource_group.this.notification).contact_emails, [])) == 0
    error_message = "The budget must notify the Owner role, without an email address in the code or the state."
  }

  assert {
    condition     = azurerm_monitor_action_group.this.resource_group_name == azurerm_resource_group.staging.name && azurerm_monitor_action_group.this.location == "germanywestcentral"
    error_message = "The action group must be in the staging resource group and in the configured EU region."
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
    condition     = length(azurerm_storage_account.this.name) <= 24
    error_message = "State storage account name exceeds 24 characters."
  }
}
