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

run "hosting" {
  command = plan

  variables {
    lamapoll_survey_name = "test-survey"
  }

  plan_options {
    # Role assignments to the Function App's identity are left out: mocked
    # identity blocks get random strings, which fail the provider's UUID check.
    target = [azurerm_function_app_flex_consumption.this, azurerm_static_web_app.this, azurerm_storage_account.this, azuread_application_identifier_uri.api]
  }

  assert {
    condition     = data.azurerm_resource_group.this.name == "rg-survrep-prd-gwc" && data.azurerm_resource_group.this.location == "germanywestcentral"
    error_message = "The bootstrapped resource group rg-survrep-prd-gwc must be used, in the configured EU region."
  }

  assert {
    condition     = azurerm_function_app_flex_consumption.this.location == "germanywestcentral" && azurerm_storage_account.this.location == "germanywestcentral"
    error_message = "Function App and its storage must be in the configured EU region (NFR-23)."
  }

  assert {
    condition     = azurerm_static_web_app.this.sku_tier == "Free" && azurerm_static_web_app.this.sku_size == "Free"
    error_message = "Static Web App must use the Free plan (NFR-51)."
  }

  assert {
    condition     = azurerm_static_web_app.this.location == "westeurope"
    error_message = "Static Web App must use static_web_app_location."
  }

  assert {
    condition     = azurerm_service_plan.this.sku_name == "FC1" && azurerm_service_plan.this.os_type == "Linux"
    error_message = "Function App must run on the Flex Consumption plan (FC1)."
  }

  assert {
    condition     = azurerm_function_app_flex_consumption.this.maximum_instance_count == 10
    error_message = "Function App must be capped at 10 instances by default (NFR-51)."
  }

  assert {
    condition     = length(azurerm_function_app_flex_consumption.this.always_ready) == 0
    error_message = "Function App must not have always-ready instances (NFR-51)."
  }

  assert {
    condition     = azurerm_function_app_flex_consumption.this.runtime_name == "dotnet-isolated" && azurerm_function_app_flex_consumption.this.runtime_version == "10.0"
    error_message = "Function App must run .NET 10 isolated."
  }

  assert {
    condition     = azurerm_function_app_flex_consumption.this.https_only && !azurerm_function_app_flex_consumption.this.webdeploy_publish_basic_authentication_enabled
    error_message = "Function App must be HTTPS only and must not allow basic publishing credentials."
  }

  # The plan identity can list the publishing credentials (sites/config/list).
  # They stay unusable as long as basic publishing auth is off. Flex
  # Consumption has no FTP setting in azurerm 5.16, only WebDeploy (SCM).
  assert {
    condition     = azurerm_function_app_flex_consumption.this.webdeploy_publish_basic_authentication_enabled == false
    error_message = "Basic publishing auth must stay disabled, so the publishing credentials the plan identity can read are unusable."
  }

  assert {
    condition     = toset(azurerm_function_app_flex_consumption.this.site_config[0].cors[0].allowed_origins) == toset(["https://example-1234.azurestaticapps.net"])
    error_message = "CORS must allow only the Static Web App origin."
  }

  assert {
    condition     = !azurerm_function_app_flex_consumption.this.site_config[0].cors[0].support_credentials
    error_message = "CORS must not allow credentials (the API uses bearer tokens)."
  }

  assert {
    condition     = azurerm_function_app_flex_consumption.this.storage_authentication_type == "SystemAssignedIdentity" && azurerm_function_app_flex_consumption.this.identity[0].type == "SystemAssigned"
    error_message = "Function App must access its storage with its system-assigned managed identity."
  }

  assert {
    condition     = azurerm_function_app_flex_consumption.this.app_settings["AzureWebJobsStorage__accountName"] == "stsurvrepprdgwca1b2" && azurerm_function_app_flex_consumption.this.app_settings["AzureWebJobsStorage"] == ""
    error_message = "The Functions host must reach its storage by managed identity (AzureWebJobsStorage__accountName), and the provider's key-based AzureWebJobsStorage connection string must be blanked."
  }

  assert {
    condition     = azurerm_function_app_flex_consumption.this.app_settings["Auth__Authority"] == "https://login.microsoftonline.com/00000000-0000-0000-0000-000000000000/v2.0"
    error_message = "The API must accept only v2 tokens issued by the own tenant (Auth__Authority)."
  }

  assert {
    condition     = azurerm_function_app_flex_consumption.this.app_settings["Auth__Audience"] == azuread_application.api.client_id
    error_message = "The API must accept only tokens for itself (Auth__Audience)."
  }

  assert {
    condition     = !contains(keys(azurerm_function_app_flex_consumption.this.app_settings), "Auth__MetadataAddress")
    error_message = "In Azure the API must read the issuer's metadata from the authority, never from another address."
  }

  assert {
    condition     = azurerm_function_app_flex_consumption.this.app_settings["LamaPoll__BaseUrl"] == "https://app.lamapoll.de/api/v2"
    error_message = "The API must read the surveys from LamaPoll (LamaPoll__BaseUrl)."
  }

  assert {
    condition     = azurerm_function_app_flex_consumption.this.app_settings["LamaPoll__SurveyName"] == "test-survey"
    error_message = "The API must evaluate the configured survey (LamaPoll__SurveyName)."
  }

  assert {
    condition     = length(azurerm_function_app_flex_consumption.fake_lamapoll) == 0
    error_message = "Production must not have the fake LamaPoll API."
  }

  assert {
    condition     = !azurerm_storage_account.this.shared_access_key_enabled && !azurerm_storage_account.this.allow_nested_items_to_be_public
    error_message = "Function storage must not allow shared keys or public blobs."
  }

  assert {
    condition     = azurerm_storage_account.this.min_tls_version == "TLS1_2"
    error_message = "Function storage must require TLS 1.2."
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

run "rejects_zero_maximum_instances" {
  command = plan

  variables {
    function_maximum_instance_count = 0
  }

  expect_failures = [var.function_maximum_instance_count]
}
