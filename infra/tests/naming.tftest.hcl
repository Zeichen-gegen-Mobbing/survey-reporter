# Naming follows the Microsoft Cloud Adoption Framework (CAF), see infra/README.md.
# Azure providers are mocked, so the tests need no Azure access.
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

  mock_resource "azurerm_static_web_app" {
    defaults = {
      default_host_name = "example-1234.azurestaticapps.net"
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
}

override_resource {
  target = random_string.suffix
  values = {
    result = "a1b2"
  }
}

variables {
  static_web_app_location = "westeurope"
}

run "default_names_follow_caf" {
  command = plan

  assert {
    condition     = local.names.resource_group == "rg-survrep-prod-gwc"
    error_message = "Resource group name must be rg-<workload>-<env>-<region>."
  }

  assert {
    condition     = can(regex("^st[a-z0-9]+$", local.names.storage_account)) && length(local.names.storage_account) <= 24
    error_message = "Storage account name must be lowercase alphanumeric, start with 'st' and have at most 24 characters."
  }

  assert {
    condition     = can(regex("^kv-[a-z0-9-]+$", local.names.key_vault)) && length(local.names.key_vault) <= 24
    error_message = "Key Vault name must start with 'kv-' and have at most 24 characters."
  }

  assert {
    condition     = local.names.function_app == "func-survrep-prod-gwc-a1b2"
    error_message = "Function App name must be func-<workload>-<env>-<region>-<suffix>."
  }

  assert {
    condition     = local.names.static_web_app == "stapp-survrep-prod-we"
    error_message = "Static Web App name must use the abbreviation of its own location."
  }
}

run "longest_names_respect_length_limits" {
  command = plan

  variables {
    workload    = "abcdefg"
    environment = "test"
  }

  assert {
    condition     = length(local.names.storage_account) <= 24
    error_message = "Storage account name exceeds 24 characters."
  }

  assert {
    condition     = length(local.names.key_vault) <= 24
    error_message = "Key Vault name exceeds 24 characters."
  }
}

run "rejects_too_long_workload" {
  command = plan

  variables {
    workload = "abcdefgh"
  }

  expect_failures = [var.workload]
}

run "rejects_non_eu_location" {
  command = plan

  variables {
    location = "eastus"
  }

  expect_failures = [var.location]
}

run "rejects_unsupported_static_web_app_location" {
  command = plan

  variables {
    static_web_app_location = "germanywestcentral"
  }

  expect_failures = [var.static_web_app_location]
}
