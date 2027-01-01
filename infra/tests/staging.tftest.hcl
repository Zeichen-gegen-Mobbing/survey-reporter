# Staging environments (decision 0005): the Key Vault can be destroyed and holds a random secret instead of the LamaPoll key,
# and the API reads from the fake LamaPoll API.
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
      identity         = { principal_id = "55555555-5555-5555-5555-555555555555" }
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
  target = azurerm_function_app_flex_consumption.fake_lamapoll
  values = {
    id               = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg-test/providers/Microsoft.Web/sites/func-fake-test"
    default_hostname = "func-fake-test.azurewebsites.net"
    identity         = { principal_id = "66666666-6666-6666-6666-666666666666" }
  }
}

override_resource {
  target = azurerm_storage_account.fake_lamapoll
  values = {
    id                    = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg-test/providers/Microsoft.Storage/storageAccounts/stfaketest"
    primary_blob_endpoint = "https://stfaketest.blob.core.windows.net/"
  }
}

override_resource {
  target = azurerm_key_vault_secret.lamapoll_api_key
  values = {
    resource_versionless_id = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg-test/providers/Microsoft.KeyVault/vaults/kv-test/secrets/lamapoll-api-key"
  }
}

override_resource {
  target = random_string.suffix
  values = {
    result = "a1b2"
  }
}

variables {
  environment = "stg"
  name_suffix = "1234"
}

# Applies with mocked providers, so the next run has a vault to replace.
run "key_vault_is_not_protected" {
  plan_options {
    target = [azurerm_key_vault.this]
  }

  assert {
    condition     = !azurerm_key_vault.this.purge_protection_enabled && azurerm_key_vault.this.soft_delete_retention_days == 7
    error_message = "A staging vault must have no purge protection and the shortest retention period."
  }
}

# OpenTofu rejects the replacement if prevent_destroy is set.
run "key_vault_can_be_destroyed" {
  command = plan

  plan_options {
    target  = [azurerm_key_vault.this]
    replace = [azurerm_key_vault.this]
  }
}

run "random_secret_replaces_the_lamapoll_key" {
  command = plan

  plan_options {
    target = [azurerm_key_vault_secret.lamapoll_api_key]
  }

  assert {
    condition     = one(azurerm_key_vault_secret.lamapoll_api_key[*].name) == local.lamapoll_api_key_secret_name
    error_message = "Staging must create the secret the Function App reads as LamaPoll API key."
  }

  assert {
    condition     = one(azurerm_key_vault_secret.lamapoll_api_key[*].value_wo_version) == 1
    error_message = "The secret must be write-only, so its value never gets into the state (NFR-31)."
  }
}

run "api_reads_the_surveys_from_the_fake_lamapoll" {
  variables {
    lamapoll_survey_name = "test-survey"
  }

  plan_options {
    target = [azurerm_function_app_flex_consumption.this, azurerm_role_assignment.fake_lamapoll_storage]
  }

  assert {
    condition     = azurerm_function_app_flex_consumption.this.app_settings["LamaPoll__BaseUrl"] == "https://func-fake-test.azurewebsites.net/api/v2"
    error_message = "In staging the API must call the fake LamaPoll API, never the real one."
  }

  assert {
    condition     = one(azurerm_function_app_flex_consumption.fake_lamapoll[*].app_settings["SURVEY_NAME"]) == azurerm_function_app_flex_consumption.this.app_settings["LamaPoll__SurveyName"]
    error_message = "The fake LamaPoll API must have the survey the API looks for."
  }

  assert {
    condition     = one(azurerm_service_plan.fake_lamapoll[*].sku_name) == "FC1" && length(one(azurerm_function_app_flex_consumption.fake_lamapoll[*].always_ready)) == 0
    error_message = "The fake LamaPoll API must scale to zero (NFR-51)."
  }

  assert {
    condition     = one(azurerm_function_app_flex_consumption.fake_lamapoll[*].https_only) && !one(azurerm_function_app_flex_consumption.fake_lamapoll[*].webdeploy_publish_basic_authentication_enabled)
    error_message = "The fake LamaPoll API must be HTTPS only and must not allow basic publishing credentials."
  }
}

# The fake runs pull request code and its endpoint is public, so its identity must not reach the API's package.
run "fake_lamapoll_has_its_own_storage" {
  plan_options {
    target = [azurerm_function_app_flex_consumption.fake_lamapoll, azurerm_role_assignment.fake_lamapoll_storage]
  }

  assert {
    condition     = one(azurerm_role_assignment.fake_lamapoll_storage[*].scope) == one(azurerm_storage_account.fake_lamapoll[*].id)
    error_message = "The fake LamaPoll API's identity must have access to its own storage account only (least privilege)."
  }

  assert {
    condition     = one(azurerm_function_app_flex_consumption.fake_lamapoll[*].app_settings["AzureWebJobsStorage__accountName"]) == one(azurerm_storage_account.fake_lamapoll[*].name) && startswith(one(azurerm_function_app_flex_consumption.fake_lamapoll[*].storage_container_endpoint), "https://stfaketest.")
    error_message = "The fake LamaPoll API must keep its host state and package in its own storage account."
  }

  assert {
    condition     = one(azurerm_storage_account.fake_lamapoll[*].name) == "stsurvrepfstggwc1234a1b2"
    error_message = "The fake's storage account name must stay within Azure's 24 characters."
  }

  assert {
    condition     = !one(azurerm_storage_account.fake_lamapoll[*].shared_access_key_enabled) && !one(azurerm_storage_account.fake_lamapoll[*].allow_nested_items_to_be_public) && one(azurerm_storage_account.fake_lamapoll[*].min_tls_version) == "TLS1_2"
    error_message = "The fake's storage must not allow shared keys or public blobs and must require TLS 1.2."
  }
}

run "fake_lamapoll_accepts_only_the_key_of_the_api" {
  plan_options {
    target = [azurerm_function_app_flex_consumption.this, azurerm_role_assignment.fake_lamapoll_key]
  }

  assert {
    condition     = one(azurerm_function_app_flex_consumption.fake_lamapoll[*].app_settings["LAMAPOLL_API_KEY"]) == azurerm_function_app_flex_consumption.this.app_settings["LamaPoll__ApiKey"] && startswith(azurerm_function_app_flex_consumption.this.app_settings["LamaPoll__ApiKey"], "@Microsoft.KeyVault(")
    error_message = "The fake LamaPoll API must read the key the API sends from the Key Vault."
  }

  assert {
    condition     = one(azurerm_role_assignment.fake_lamapoll_key[*].scope) == one(azurerm_key_vault_secret.lamapoll_api_key[*].resource_versionless_id) && one(azurerm_role_assignment.fake_lamapoll_key[*].role_definition_name) == "Key Vault Secrets User" && one(azurerm_role_assignment.fake_lamapoll_key[*].principal_id) == "66666666-6666-6666-6666-666666666666"
    error_message = "The fake LamaPoll API's identity must only read the LamaPoll key secret, not the whole vault (least privilege)."
  }
}
