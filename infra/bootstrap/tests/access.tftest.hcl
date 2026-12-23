# Bootstrap: Azure roles of the identities. Least privilege, nothing on the subscription.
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
  target = azuread_service_principal.plan
  values = {
    object_id = "77777777-7777-7777-7777-777777777777"
  }
}

override_resource {
  target = azurerm_storage_container.bootstrap_state
  values = {
    id = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg-state/providers/Microsoft.Storage/storageAccounts/sttest/blobServices/default/containers/tfstate-bootstrap"
  }
}

run "access" {
  command = plan

  assert {
    condition     = azurerm_role_assignment.apply_contributor.role_definition_name == "Contributor" && azurerm_role_assignment.apply_contributor.scope == azurerm_resource_group.workload.id && azurerm_role_assignment.apply_contributor.principal_id == azuread_service_principal.apply.object_id
    error_message = "The apply identity must be Contributor on the workload resource group only."
  }

  assert {
    condition     = azurerm_role_assignment.apply_state.role_definition_name == "Storage Blob Data Contributor" && azurerm_role_assignment.apply_state.scope == azurerm_storage_container.state.id
    error_message = "The apply identity must write the state container only."
  }

  assert {
    condition     = azurerm_role_assignment.apply_rbac_admin.role_definition_name == "Role Based Access Control Administrator" && azurerm_role_assignment.apply_rbac_admin.scope == azurerm_resource_group.workload.id && azurerm_role_assignment.apply_rbac_admin.condition_version == "2.0"
    error_message = "The apply identity must be RBAC Administrator on the workload resource group, with a condition."
  }

  assert {
    condition = alltrue([
      for role in [
        "b7e6dc6d-f1e8-4753-8033-0f276bb0955b", # Storage Blob Data Owner
        "4633458b-17de-408a-b874-0445c86b69e6", # Key Vault Secrets User
        "3913510d-42f4-4e42-8a64-420c390055eb", # Monitoring Metrics Publisher
      ] : strcontains(azurerm_role_assignment.apply_rbac_admin.condition, role)
    ])
    error_message = "The condition must allow the three roles the Function App identity needs."
  }

  assert {
    condition     = length(regexall("RoleDefinitionId\\] ForAnyOfAnyValues:GuidEquals", azurerm_role_assignment.apply_rbac_admin.condition)) == 2 && length(regexall("PrincipalType\\] ForAnyOfAnyValues:StringEqualsIgnoreCase \\{'ServicePrincipal'\\}", azurerm_role_assignment.apply_rbac_admin.condition)) == 2
    error_message = "Adding and removing role assignments must be limited to the allowed roles and to service principals."
  }

  assert {
    condition     = length(regexall("PrincipalId\\] ForAnyOfAllValues:GuidNotEquals \\{44444444-4444-4444-4444-444444444444, 77777777-7777-7777-7777-777777777777\\}", azurerm_role_assignment.apply_rbac_admin.condition)) == 2
    error_message = "The apply identity must not add or remove role assignments for itself or for the plan identity, which runs unreviewed pull request code."
  }

  # The plan identity refreshes the main configuration in pull request plans
  # (maintainer's decision): built-in Reader plus a custom role with exactly the
  # list actions the azurerm refresh needs, and Graph Application.Read.All.
  assert {
    condition     = azurerm_role_assignment.plan_reader.role_definition_name == "Reader" && azurerm_role_assignment.plan_reader.scope == azurerm_resource_group.workload.id && azurerm_role_assignment.plan_reader.principal_id == azuread_service_principal.plan.object_id
    error_message = "The plan identity must be Reader on the workload resource group only."
  }

  assert {
    condition = toset(azurerm_role_definition.plan.permissions[0].actions) == toset([
      "Microsoft.Web/sites/config/list/action",
      "Microsoft.Web/staticSites/listSecrets/action",
      "Microsoft.Web/staticSites/listAppSettings/action",
    ]) && length(coalesce(azurerm_role_definition.plan.permissions[0].data_actions, [])) == 0
    error_message = "The custom plan role must contain exactly the list actions the refresh needs, and no data actions."
  }

  assert {
    condition     = azurerm_role_definition.plan.scope == azurerm_resource_group.workload.id && azurerm_role_definition.plan.assignable_scopes == tolist([azurerm_resource_group.workload.id])
    error_message = "The custom plan role must only be assignable on the workload resource group."
  }

  assert {
    condition     = azurerm_role_assignment.plan_list.role_definition_id == azurerm_role_definition.plan.role_definition_resource_id && azurerm_role_assignment.plan_list.scope == azurerm_resource_group.workload.id && azurerm_role_assignment.plan_list.principal_id == azuread_service_principal.plan.object_id
    error_message = "The plan identity must get the custom list role on the workload resource group."
  }

  assert {
    condition     = azurerm_role_assignment.plan_state.role_definition_name == "Storage Blob Data Reader" && azurerm_role_assignment.plan_state.scope == azurerm_storage_container.state.id
    error_message = "The plan identity must only read the state container."
  }

  # Add every new azurerm_role_assignment to this list and to the one below.
  assert {
    condition = alltrue([
      for a in [
        azurerm_role_assignment.apply_contributor,
        azurerm_role_assignment.apply_rbac_admin,
        azurerm_role_assignment.apply_state,
        azurerm_role_assignment.plan_reader,
        azurerm_role_assignment.plan_list,
        azurerm_role_assignment.plan_state,
      ] : strcontains(a.scope, "/resourceGroups/")
    ])
    error_message = "No identity may get a role on the whole subscription."
  }

  assert {
    condition     = azurerm_storage_container.bootstrap_state.name == "tfstate-bootstrap" && azurerm_storage_container.bootstrap_state.storage_account_id == azurerm_storage_account.this.id
    error_message = "The bootstrap state must have its own container in the state storage account."
  }

  # Add every new azurerm_role_assignment to this list and to the one above.
  assert {
    condition = alltrue([
      for a in [
        azurerm_role_assignment.apply_contributor,
        azurerm_role_assignment.apply_rbac_admin,
        azurerm_role_assignment.apply_state,
        azurerm_role_assignment.plan_reader,
        azurerm_role_assignment.plan_list,
        azurerm_role_assignment.plan_state,
      ] : a.scope != azurerm_storage_container.bootstrap_state.id && a.scope != azurerm_storage_account.this.id
    ])
    error_message = "CI identities must not access the bootstrap state: CI could otherwise tamper with state an admin applies with high rights."
  }
}
