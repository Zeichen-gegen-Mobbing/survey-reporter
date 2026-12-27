# Secrets (Key Vault, NFR-31) and monitoring without logged answers (NFR-22).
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

run "secrets_and_monitoring" {
  command = plan

  plan_options {
    # Role assignments to the Function App's identity are left out: mocked
    # identity blocks get random strings, which fail the provider's UUID check.
    target = [azurerm_function_app_flex_consumption.this, azurerm_key_vault.this, azurerm_key_vault_secret.lamapoll_api_key]
  }

  assert {
    condition     = azurerm_key_vault.this.rbac_authorization_enabled
    error_message = "Key Vault must use Azure RBAC, not access policies."
  }

  assert {
    condition     = azurerm_key_vault.this.purge_protection_enabled
    error_message = "Key Vault must have purge protection, so the API key can't be lost by accident."
  }

  assert {
    condition     = azurerm_key_vault.this.soft_delete_retention_days == 90
    error_message = "The production vault must keep a deleted vault as long as possible."
  }

  assert {
    condition     = azurerm_key_vault.this.location == "germanywestcentral"
    error_message = "Key Vault must be in the configured EU region (NFR-23)."
  }

  assert {
    condition     = azurerm_function_app_flex_consumption.this.app_settings["LamaPoll__ApiKey"] == "@Microsoft.KeyVault(VaultName=kv-survrep-prd-gwc-a1b2;SecretName=lamapoll-api-key)"
    error_message = "The API key must be a Key Vault reference to the latest secret version, never a value (NFR-31)."
  }

  assert {
    condition     = length(azurerm_key_vault_secret.lamapoll_api_key) == 0
    error_message = "In production the API key must be set by hand, never by OpenTofu (NFR-31)."
  }

  assert {
    condition     = azurerm_application_insights.this.workspace_id == azurerm_log_analytics_workspace.this.id
    error_message = "Application Insights must be workspace-based."
  }

  assert {
    condition     = !azurerm_application_insights.this.local_authentication_enabled && azurerm_function_app_flex_consumption.this.app_settings["APPLICATIONINSIGHTS_AUTHENTICATION_STRING"] == "Authorization=AAD"
    error_message = "Telemetry must be sent with the managed identity, not the instrumentation key."
  }

  assert {
    condition     = !azurerm_log_analytics_workspace.this.local_authentication_enabled
    error_message = "The Log Analytics workspace must not accept its shared keys, only Entra ID (NFR-34)."
  }

  assert {
    condition     = azurerm_function_app_flex_consumption.this.tags["hidden-link: /app-insights-resource-id"] == "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg-test/providers/microsoft.insights/components/appi-test"
    error_message = "The Function App must be linked to Application Insights, with the provider name in lower case as Azure writes it."
  }

  assert {
    condition     = azurerm_application_insights.this.ip_masking_enabled
    error_message = "Client IP addresses must be masked."
  }

  assert {
    condition     = azurerm_log_analytics_workspace.this.retention_in_days == 30 && azurerm_log_analytics_workspace.this.daily_quota_gb > 0 && azurerm_log_analytics_workspace.this.daily_quota_gb <= 0.5
    error_message = "Logs must be kept for 30 days with a small daily cap (NFR-51)."
  }

  assert {
    condition     = azurerm_function_app_flex_consumption.this.app_settings["AzureFunctionsJobHost__logging__logLevel__default"] == "Warning"
    error_message = "Functions host logs must default to Warning, so that no request details are logged by default (NFR-22)."
  }

  assert {
    condition     = azurerm_function_app_flex_consumption.this.app_settings["Logging__LogLevel__Default"] == "Warning"
    error_message = "The isolated worker's logs must default to Warning as well (NFR-22)."
  }
}

# Only stg relaxes the protection, so a new or mistyped environment name is protected too.
run "other_environments_are_protected_like_production" {
  command = plan

  plan_options {
    target = [azurerm_key_vault.this, azurerm_key_vault_secret.lamapoll_api_key]
  }

  variables {
    environment = "prod"
  }

  assert {
    condition     = !local.isStaging && azurerm_key_vault.this.purge_protection_enabled && azurerm_key_vault.this.soft_delete_retention_days == 90
    error_message = "Only stg may have a vault without protection."
  }

  assert {
    condition     = length(azurerm_key_vault_secret.lamapoll_api_key) == 0
    error_message = "Only stg may get a random secret in place of the LamaPoll API key."
  }
}
