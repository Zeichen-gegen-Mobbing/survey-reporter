# Naming follows the Microsoft Cloud Adoption Framework (CAF), see docs/decisions/0004-infrastructure-access.md.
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

  mock_data "azurerm_resource_group" {
    defaults = {
      id       = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg-test"
      location = "germanywestcentral"
    }
  }

  mock_resource "azurerm_static_web_app" {
    defaults = {
      id                = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg-test/providers/Microsoft.Web/staticSites/stapp-test"
      default_host_name = "example-1234.azurestaticapps.net"
    }
  }

  mock_resource "azurerm_storage_account" {
    defaults = {
      id                    = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg-test/providers/Microsoft.Storage/storageAccounts/sttest"
      primary_blob_endpoint = "https://sttest.blob.core.windows.net/"
    }
  }

  mock_resource "azurerm_service_plan" {
    defaults = {
      id = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg-test/providers/Microsoft.Web/serverFarms/asp-test"
    }
  }

  mock_resource "azurerm_function_app_flex_consumption" {
    defaults = {
      id               = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg-test/providers/Microsoft.Web/sites/func-test"
      default_hostname = "func-test.azurewebsites.net"
    }
  }

  mock_resource "azurerm_key_vault" {
    defaults = {
      id        = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg-test/providers/Microsoft.KeyVault/vaults/kv-test"
      vault_uri = "https://kv-test.vault.azure.net/"
    }
  }

  mock_resource "azurerm_log_analytics_workspace" {
    defaults = {
      id = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg-test/providers/Microsoft.OperationalInsights/workspaces/log-test"
    }
  }

  mock_resource "azurerm_application_insights" {
    defaults = {
      id                = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg-test/providers/Microsoft.Insights/components/appi-test"
      connection_string = "InstrumentationKey=00000000-0000-0000-0000-000000000000"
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

override_resource {
  target = random_string.suffix
  values = {
    result = "a1b2"
  }
}

run "default_names_follow_caf" {
  command = plan

  plan_options {
    # Role assignments to the Function App's identity are left out: mocked
    # identity blocks get random strings, which fail the provider's UUID check.
    target = [azurerm_function_app_flex_consumption.this, azurerm_static_web_app.this, azurerm_storage_account.this, azuread_application.api, azuread_application.web]
  }

  assert {
    condition     = data.azurerm_resource_group.this.name == "rg-survrep-prd-gwc"
    error_message = "Resource group name must be rg-<workload>-<env>-<region>."
  }

  assert {
    condition     = can(regex("^st[a-z0-9]+$", azurerm_storage_account.this.name)) && length(azurerm_storage_account.this.name) <= 24
    error_message = "Storage account name must be lowercase alphanumeric, start with 'st' and have at most 24 characters."
  }

  assert {
    condition     = can(regex("^kv-[a-z0-9-]+$", azurerm_key_vault.this.name)) && length(azurerm_key_vault.this.name) <= 24
    error_message = "Key Vault name must start with 'kv-' and have at most 24 characters."
  }

  assert {
    condition     = azurerm_function_app_flex_consumption.this.name == "func-survrep-prd-gwc-a1b2"
    error_message = "Function App name must be func-<workload>-<env>-<region>-<suffix>."
  }

  assert {
    condition     = azurerm_static_web_app.this.name == "stapp-survrep-prd-we"
    error_message = "Static Web App name must use the abbreviation of its own location."
  }

  # A changed name replaces the resource, so the names without a name suffix are fixed.
  assert {
    condition     = azurerm_key_vault.this.name == "kv-survrep-prd-gwc-a1b2" && azurerm_storage_account.this.name == "stsurvrepprdgwca1b2"
    error_message = "Without a name suffix, Key Vault and storage account names must not change."
  }

  assert {
    condition     = azurerm_log_analytics_workspace.this.name == "log-survrep-prd-gwc" && azurerm_application_insights.this.name == "appi-survrep-prd-gwc" && azurerm_service_plan.this.name == "asp-survrep-prd-gwc"
    error_message = "Without a name suffix, monitoring and service plan names must not change."
  }

  assert {
    condition     = azuread_application.api.display_name == "Survey Reporter API (prd)" && azuread_application.web.display_name == "Survey Reporter (prd)"
    error_message = "Without a name suffix, app registration names must not change."
  }
}

run "longest_names_respect_length_limits" {
  command = plan

  plan_options {
    target = [azurerm_function_app_flex_consumption.this, azurerm_static_web_app.this, azurerm_storage_account.this]
  }

  variables {
    workload    = "abcdefg"
    environment = "test"
  }

  assert {
    condition     = length(azurerm_storage_account.this.name) <= 24
    error_message = "Storage account name exceeds 24 characters."
  }

  assert {
    condition     = length(azurerm_key_vault.this.name) <= 24
    error_message = "Key Vault name exceeds 24 characters."
  }
}

run "name_suffix_separates_environments" {
  command = plan

  plan_options {
    target = [azurerm_function_app_flex_consumption.this, azurerm_static_web_app.this, azurerm_storage_account.this, azuread_application.api, azuread_application.web]
  }

  variables {
    environment = "stg"
    name_suffix = "1234"
  }

  assert {
    condition     = data.azurerm_resource_group.this.name == "rg-survrep-stg-gwc"
    error_message = "Environments with a name suffix must share the bootstrapped resource group."
  }

  assert {
    condition     = azurerm_function_app_flex_consumption.this.name == "func-survrep-stg-gwc-1234-a1b2" && azurerm_service_plan.this.name == "asp-survrep-stg-gwc-1234"
    error_message = "Function App and service plan names must contain the name suffix."
  }

  assert {
    condition     = azurerm_static_web_app.this.name == "stapp-survrep-stg-we-1234"
    error_message = "Static Web App name must contain the name suffix."
  }

  assert {
    condition     = azurerm_storage_account.this.name == "stsurvrepstggwc1234a1b2"
    error_message = "Storage account name must contain the name suffix without hyphens."
  }

  assert {
    condition     = azurerm_key_vault.this.name == "kv-survrep-stg1234-a1b2"
    error_message = "Key Vault name must contain the name suffix instead of the region, to stay within 24 characters."
  }

  assert {
    condition     = azurerm_application_insights.this.name == "appi-survrep-stg-gwc-1234"
    error_message = "Application Insights name must contain the name suffix."
  }

  assert {
    condition     = azurerm_log_analytics_workspace.this.name == "log-survrep-stg-gwc-1234-a1b2"
    error_message = "Log Analytics workspace name must contain the name suffix and the random suffix, because a deleted workspace reserves its name for 14 days."
  }

  assert {
    condition     = azuread_application.api.display_name == "Survey Reporter API (stg-1234)" && azuread_application.web.display_name == "Survey Reporter (stg-1234)"
    error_message = "App registration names must contain the name suffix (prevent_duplicate_names)."
  }
}

run "longest_names_with_suffix_respect_length_limits" {
  command = plan

  plan_options {
    target = [azurerm_function_app_flex_consumption.this, azurerm_storage_account.this]
  }

  variables {
    workload    = "abcdefg"
    environment = "test"
    name_suffix = "1234"
  }

  assert {
    condition     = length(azurerm_storage_account.this.name) <= 24
    error_message = "Storage account name exceeds 24 characters."
  }

  assert {
    condition     = length(azurerm_key_vault.this.name) <= 24
    error_message = "Key Vault name exceeds 24 characters."
  }
}

run "rejects_too_long_name_suffix" {
  command = plan

  variables {
    name_suffix = "12345"
  }

  expect_failures = [var.name_suffix]
}

run "rejects_name_suffix_with_invalid_characters" {
  command = plan

  variables {
    name_suffix = "PR-1"
  }

  expect_failures = [var.name_suffix]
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

run "rejects_static_web_app_location_outside_eu" {
  command = plan

  variables {
    static_web_app_location = "centralus"
  }

  expect_failures = [var.static_web_app_location]
}
