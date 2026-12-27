# Entra ID app registrations for the API and the frontend (NFR-34).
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
      identity         = { principal_id = "66666666-6666-6666-6666-666666666666" }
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

run "entra" {
  command = plan

  plan_options {
    # Only the Entra ID resources.
    target = [azuread_application.api, azuread_application_identifier_uri.api, azuread_service_principal.api, azuread_application.web, azuread_application_pre_authorized.web]
  }

  assert {
    condition     = azuread_application.api.sign_in_audience == "AzureADMyOrg"
    error_message = "API app must be single tenant."
  }

  assert {
    condition     = azuread_application.api.api[0].requested_access_token_version == 2
    error_message = "API must request v2 access tokens."
  }

  assert {
    condition     = one([for s in azuread_application.api.api[0].oauth2_permission_scope : s.value if s.enabled]) == "access_as_user"
    error_message = "API must expose exactly one enabled scope access_as_user."
  }

  assert {
    condition     = one([for r in azuread_application.api.app_role : r.value if r.enabled && r.allowed_member_types == toset(["User"])]) == "SocialVisionary"
    error_message = "API must define the user app role SocialVisionary."
  }

  assert {
    condition     = azuread_application_identifier_uri.api.identifier_uri == "api://33333333-3333-3333-3333-333333333333"
    error_message = "API identifier URI must be api://<client ID>."
  }

  assert {
    condition     = azuread_service_principal.api.app_role_assignment_required
    error_message = "Only assigned users may get tokens for the API (NFR-34)."
  }

  assert {
    condition     = azuread_application.web.sign_in_audience == "AzureADMyOrg"
    error_message = "Frontend app must be single tenant."
  }

  assert {
    condition     = azuread_application.web.single_page_application[0].redirect_uris == toset(["https://example-1234.azurestaticapps.net/"])
    error_message = "The only redirect URI must be the Static Web App URL."
  }

  assert {
    condition     = length(azuread_application.web.web) == 0 && length(azuread_application.web.password) == 0
    error_message = "Frontend must be a public SPA client without web redirect URIs or secrets."
  }

  assert {
    condition     = azuread_application_pre_authorized.web.authorized_client_id == azuread_application.web.client_id
    error_message = "Frontend must be pre-authorized for the API scope, so users aren't asked for consent."
  }
}

# Project coordination is added as owner by hand (infra/README.md). Changing the configured owners
# between two runs shows that an apply leaves the existing owners of the API alone.
run "create_api" {
  command = apply

  plan_options {
    target = [azuread_application.api, azuread_service_principal.api]
  }

  assert {
    condition = alltrue([
      for owners in [azuread_application.api.owners, azuread_service_principal.api.owners] :
      owners == toset(["00000000-0000-0000-0000-000000000000"])
    ])
    error_message = "The identity that creates the API app must own it (Application.ReadWrite.OwnedBy)."
  }
}

run "keep_api_owners" {
  command = plan

  plan_options {
    target = [azuread_application.api, azuread_service_principal.api]
  }

  override_data {
    target = data.azuread_client_config.current
    values = {
      object_id = "55555555-5555-5555-5555-555555555555"
    }
  }

  assert {
    condition = alltrue([
      for owners in [azuread_application.api.owners, azuread_service_principal.api.owners] :
      owners == toset(["00000000-0000-0000-0000-000000000000"])
    ])
    error_message = "An apply must not change the owners of the API app."
  }
}
