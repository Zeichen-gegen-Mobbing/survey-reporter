# Bootstrap: the plan, apply and staging identities for GitHub Actions (OIDC).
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

override_resource {
  target = azuread_application.staging
  values = {
    id        = "/applications/99999999-9999-9999-9999-999999999999"
    object_id = "99999999-9999-9999-9999-999999999999"
    client_id = "99999999-9999-9999-9999-999999999998"
  }
}

override_resource {
  target = azuread_service_principal.staging
  values = {
    object_id = "88888888-8888-8888-8888-888888888888"
  }
}

run "identities" {
  command = plan

  assert {
    condition     = azuread_application_federated_identity_credential.apply.subject == "repo:Zeichen-gegen-Mobbing@111111111/survey-reporter@222222222:environment:production"
    error_message = "The apply identity must only trust production jobs, with GitHub's immutable subject (owner and repository IDs)."
  }

  assert {
    condition     = azuread_application_federated_identity_credential.plan.subject == "repo:Zeichen-gegen-Mobbing@111111111/survey-reporter@222222222:pull_request"
    error_message = "The plan identity must only trust pull request jobs, with GitHub's immutable subject (owner and repository IDs)."
  }

  assert {
    condition     = azuread_application_federated_identity_credential.staging.subject == "repo:Zeichen-gegen-Mobbing@111111111/survey-reporter@222222222:environment:staging"
    error_message = "The staging identity must only trust jobs in the staging environment, with GitHub's immutable subject (owner and repository IDs)."
  }

  assert {
    condition = alltrue([
      for c in [azuread_application_federated_identity_credential.apply, azuread_application_federated_identity_credential.plan, azuread_application_federated_identity_credential.staging] :
      c.issuer == "https://token.actions.githubusercontent.com" && c.audiences == tolist(["api://AzureADTokenExchange"])
    ])
    error_message = "Federated credentials must trust only GitHub Actions tokens for Entra ID."
  }

  assert {
    condition     = azuread_application_federated_identity_credential.apply.application_id == azuread_application.apply.id && azuread_application_federated_identity_credential.plan.application_id == azuread_application.plan.id && azuread_application_federated_identity_credential.staging.application_id == azuread_application.staging.id
    error_message = "Each federated credential must belong to its own identity."
  }

  assert {
    condition     = azuread_application.apply.display_name == "github-survrep-prd-infra-apply" && azuread_application.plan.display_name == "github-survrep-prd-infra-plan" && azuread_application.staging.display_name == "github-survrep-stg-infra-apply"
    error_message = "Identity names must say what they are for."
  }

  assert {
    condition     = azuread_application.apply.sign_in_audience == "AzureADMyOrg" && azuread_application.plan.sign_in_audience == "AzureADMyOrg" && azuread_application.staging.sign_in_audience == "AzureADMyOrg"
    error_message = "Identities must be single tenant."
  }

  assert {
    condition     = azuread_app_role_assignment.apply_graph.app_role_id == "18a4783c-866b-4cc7-a460-3d5e5662c884" && azuread_app_role_assignment.apply_graph.principal_object_id == azuread_service_principal.apply.object_id && azuread_app_role_assignment.apply_graph.resource_object_id == data.azuread_service_principal.msgraph.object_id
    error_message = "The apply identity must get Microsoft Graph Application.ReadWrite.OwnedBy (admin consent)."
  }

  assert {
    condition     = azuread_app_role_assignment.plan_graph.app_role_id == "9a5d68dd-52b0-4cc2-bd40-abcf44ac3a30" && azuread_app_role_assignment.plan_graph.principal_object_id == azuread_service_principal.plan.object_id && azuread_app_role_assignment.plan_graph.resource_object_id == data.azuread_service_principal.msgraph.object_id
    error_message = "The plan identity must get Microsoft Graph Application.Read.All, so the app registrations refresh in pull request plans."
  }

  assert {
    condition     = azuread_app_role_assignment.staging_graph.app_role_id == "18a4783c-866b-4cc7-a460-3d5e5662c884" && azuread_app_role_assignment.staging_graph.principal_object_id == azuread_service_principal.staging.object_id && azuread_app_role_assignment.staging_graph.resource_object_id == data.azuread_service_principal.msgraph.object_id
    error_message = "The staging identity must get Microsoft Graph Application.ReadWrite.OwnedBy."
  }

  assert {
    condition     = length(regexall("resource \"azuread_app_role_assignment\"", join("\n", [for f in fileset(path.module, "*.tf") : file("${path.module}/${f}")]))) == 3
    error_message = "Each identity must have exactly one Graph permission. Check every new one here."
  }

  # Application.ReadWrite.OwnedBy allows changing every application the identity owns.
  assert {
    condition = alltrue([
      for o in [
        azuread_application.apply, azuread_service_principal.apply,
        azuread_application.plan, azuread_service_principal.plan,
        azuread_application.staging, azuread_service_principal.staging,
      ] : o.owners == toset([data.azuread_client_config.current.object_id])
    ])
    error_message = "Only the admin may own the CI identities, so no identity can change itself or another one."
  }

  assert {
    condition     = data.github_organization.this.summary_only
    error_message = "The organization data source must not read the members (logins, emails, roles) into the bootstrap state (GDPR)."
  }
}
