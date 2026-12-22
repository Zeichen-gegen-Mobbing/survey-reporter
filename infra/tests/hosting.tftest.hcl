# Hosting: Static Web App (Free) for the frontend, standalone Function App on Flex Consumption for the API.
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

run "all_resources_in_eu_region" {
  command = plan

  plan_options {
    # Role assignments to the system-assigned identity are left out: mocked
    # identity blocks get random strings, which fail the provider's UUID check.
    target = [azurerm_function_app_flex_consumption.api, azurerm_static_web_app.web, azurerm_storage_account.function]
  }

  assert {
    condition     = data.azurerm_resource_group.this.name == "rg-survrep-prod-gwc" && data.azurerm_resource_group.this.location == "germanywestcentral"
    error_message = "The bootstrapped resource group rg-survrep-prod-gwc must be used, in the configured EU region."
  }

  assert {
    condition     = azurerm_function_app_flex_consumption.api.location == "germanywestcentral" && azurerm_storage_account.function.location == "germanywestcentral"
    error_message = "Function App and its storage must be in the configured EU region (NFR-23)."
  }
}

run "static_web_app_uses_free_plan" {
  command = plan

  plan_options {
    # Role assignments to the system-assigned identity are left out: mocked
    # identity blocks get random strings, which fail the provider's UUID check.
    target = [azurerm_function_app_flex_consumption.api, azurerm_static_web_app.web, azurerm_storage_account.function]
  }

  assert {
    condition     = azurerm_static_web_app.web.sku_tier == "Free" && azurerm_static_web_app.web.sku_size == "Free"
    error_message = "Static Web App must use the Free plan (NFR-51)."
  }

  assert {
    condition     = azurerm_static_web_app.web.location == "westeurope"
    error_message = "Static Web App must use static_web_app_location."
  }
}

run "function_app_runs_on_flex_consumption_without_always_ready" {
  command = plan

  plan_options {
    # Role assignments to the system-assigned identity are left out: mocked
    # identity blocks get random strings, which fail the provider's UUID check.
    target = [azurerm_function_app_flex_consumption.api, azurerm_static_web_app.web, azurerm_storage_account.function]
  }

  assert {
    condition     = azurerm_service_plan.api.sku_name == "FC1" && azurerm_service_plan.api.os_type == "Linux"
    error_message = "Function App must run on the Flex Consumption plan (FC1)."
  }

  assert {
    condition     = azurerm_function_app_flex_consumption.api.maximum_instance_count == 10
    error_message = "Function App must be capped at 10 instances by default (NFR-51)."
  }

  assert {
    condition     = length(azurerm_function_app_flex_consumption.api.always_ready) == 0
    error_message = "Function App must not have always-ready instances (NFR-51)."
  }

  assert {
    condition     = azurerm_function_app_flex_consumption.api.runtime_name == "dotnet-isolated" && azurerm_function_app_flex_consumption.api.runtime_version == "10.0"
    error_message = "Function App must run .NET 10 isolated."
  }

  assert {
    condition     = azurerm_function_app_flex_consumption.api.https_only && !azurerm_function_app_flex_consumption.api.webdeploy_publish_basic_authentication_enabled
    error_message = "Function App must be HTTPS only and must not allow basic publishing credentials."
  }
}

run "function_app_cors_allows_only_static_web_app" {
  command = plan

  plan_options {
    # Role assignments to the system-assigned identity are left out: mocked
    # identity blocks get random strings, which fail the provider's UUID check.
    target = [azurerm_function_app_flex_consumption.api, azurerm_static_web_app.web, azurerm_storage_account.function]
  }

  assert {
    condition     = toset(azurerm_function_app_flex_consumption.api.site_config[0].cors[0].allowed_origins) == toset(["https://example-1234.azurestaticapps.net"])
    error_message = "CORS must allow only the Static Web App origin."
  }

  assert {
    condition     = !azurerm_function_app_flex_consumption.api.site_config[0].cors[0].support_credentials
    error_message = "CORS must not allow credentials (the API uses bearer tokens)."
  }
}

run "function_storage_uses_managed_identity_only" {
  command = plan

  plan_options {
    # Role assignments to the system-assigned identity are left out: mocked
    # identity blocks get random strings, which fail the provider's UUID check.
    target = [azurerm_function_app_flex_consumption.api, azurerm_static_web_app.web, azurerm_storage_account.function]
  }

  assert {
    condition     = azurerm_function_app_flex_consumption.api.storage_authentication_type == "SystemAssignedIdentity" && azurerm_function_app_flex_consumption.api.identity[0].type == "SystemAssigned"
    error_message = "Function App must access its storage with its system-assigned managed identity."
  }

  assert {
    condition     = azurerm_function_app_flex_consumption.api.app_settings["AzureWebJobsStorage__accountName"] == "stsurvrepprodgwca1b2" && azurerm_function_app_flex_consumption.api.app_settings["AzureWebJobsStorage"] == ""
    error_message = "The Functions host must reach its storage by managed identity (AzureWebJobsStorage__accountName), and the provider's key-based AzureWebJobsStorage connection string must be blanked."
  }

  assert {
    condition     = !azurerm_storage_account.function.shared_access_key_enabled && !azurerm_storage_account.function.allow_nested_items_to_be_public
    error_message = "Function storage must not allow shared keys or public blobs."
  }

  assert {
    condition     = azurerm_storage_account.function.min_tls_version == "TLS1_2"
    error_message = "Function storage must require TLS 1.2."
  }
}

run "rejects_zero_maximum_instances" {
  command = plan

  variables {
    function_maximum_instance_count = 0
  }

  expect_failures = [var.function_maximum_instance_count]
}

run "outputs_point_to_https_urls_and_api_scope" {
  command = plan

  plan_options {
    target = [azurerm_function_app_flex_consumption.api, azurerm_static_web_app.web, azuread_application_identifier_uri.api]
  }

  assert {
    condition     = output.static_web_app_url == "https://example-1234.azurestaticapps.net"
    error_message = "static_web_app_url must be the HTTPS URL of the Static Web App."
  }

  assert {
    condition     = startswith(output.function_app_url, "https://")
    error_message = "function_app_url must be an HTTPS URL."
  }

  assert {
    condition     = output.api_scope == "api://33333333-3333-3333-3333-333333333333/access_as_user"
    error_message = "api_scope must be the API identifier URI followed by /access_as_user."
  }
}

run "rejects_resource_group_outside_configured_region" {
  command = plan

  override_data {
    target = data.azurerm_resource_group.this
    values = {
      location = "westeurope"
    }
  }

  expect_failures = [azurerm_function_app_flex_consumption.api]
}
