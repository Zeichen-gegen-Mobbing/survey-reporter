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

override_resource {
  target = azuread_service_principal.staging
  values = {
    object_id = "88888888-8888-8888-8888-888888888888"
  }
}

override_resource {
  target = azurerm_resource_group.staging
  values = {
    id = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg-staging"
  }
}

override_resource {
  target = azurerm_storage_container.staging_state
  values = {
    id = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg-state/providers/Microsoft.Storage/storageAccounts/sttest/blobServices/default/containers/tfstate-stg"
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
    condition     = azurerm_role_assignment.staging_contributor.role_definition_name == "Contributor" && azurerm_role_assignment.staging_contributor.scope == azurerm_resource_group.staging.id && azurerm_role_assignment.staging_contributor.principal_id == azuread_service_principal.staging.object_id
    error_message = "The staging identity must be Contributor on the staging resource group only."
  }

  assert {
    condition     = azurerm_role_assignment.staging_rbac_admin.role_definition_name == "Role Based Access Control Administrator" && azurerm_role_assignment.staging_rbac_admin.scope == azurerm_resource_group.staging.id && azurerm_role_assignment.staging_rbac_admin.principal_id == azuread_service_principal.staging.object_id && azurerm_role_assignment.staging_rbac_admin.condition_version == "2.0"
    error_message = "The staging identity must be RBAC Administrator on the staging resource group only, with a condition."
  }

  assert {
    condition     = azurerm_role_assignment.staging_secrets.role_definition_name == "Key Vault Secrets Officer" && azurerm_role_assignment.staging_secrets.scope == azurerm_resource_group.staging.id && azurerm_role_assignment.staging_secrets.principal_id == azuread_service_principal.staging.object_id
    error_message = "The staging identity must write secrets only in the staging resource group."
  }

  assert {
    condition     = azurerm_role_assignment.staging_state.role_definition_name == "Storage Blob Data Contributor" && azurerm_role_assignment.staging_state.scope == azurerm_storage_container.staging_state.id && azurerm_role_assignment.staging_state.principal_id == azuread_service_principal.staging.object_id
    error_message = "The staging identity must write the staging state container only."
  }

  # The complete condition, because its logic matters as much as its parts.
  # Allowed roles: Storage Blob Data Owner, Key Vault Secrets User, Monitoring Metrics Publisher.
  # Excluded principals: the apply, plan and staging identities (synthetic IDs, see above).
  assert {
    condition = alltrue([
      for a in [azurerm_role_assignment.apply_rbac_admin, azurerm_role_assignment.staging_rbac_admin] :
      a.condition == "((!(ActionMatches{'Microsoft.Authorization/roleAssignments/write'})) OR (@Request[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {b7e6dc6d-f1e8-4753-8033-0f276bb0955b, 4633458b-17de-408a-b874-0445c86b69e6, 3913510d-42f4-4e42-8a64-420c390055eb} AND @Request[Microsoft.Authorization/roleAssignments:PrincipalType] ForAnyOfAnyValues:StringEqualsIgnoreCase {'ServicePrincipal'} AND @Request[Microsoft.Authorization/roleAssignments:PrincipalId] ForAnyOfAllValues:GuidNotEquals {44444444-4444-4444-4444-444444444444, 77777777-7777-7777-7777-777777777777, 88888888-8888-8888-8888-888888888888})) AND ((!(ActionMatches{'Microsoft.Authorization/roleAssignments/delete'})) OR (@Resource[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {b7e6dc6d-f1e8-4753-8033-0f276bb0955b, 4633458b-17de-408a-b874-0445c86b69e6, 3913510d-42f4-4e42-8a64-420c390055eb} AND @Resource[Microsoft.Authorization/roleAssignments:PrincipalType] ForAnyOfAnyValues:StringEqualsIgnoreCase {'ServicePrincipal'} AND @Resource[Microsoft.Authorization/roleAssignments:PrincipalId] ForAnyOfAllValues:GuidNotEquals {44444444-4444-4444-4444-444444444444, 77777777-7777-7777-7777-777777777777, 88888888-8888-8888-8888-888888888888}))"
    ])
    error_message = "Both RBAC administrators may add and remove only the three roles the Function App identity needs, only for service principals, and never for a CI identity."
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

  # Add every new azurerm_role_assignment to the three lists below.
  assert {
    condition     = length(regexall("resource \"azurerm_role_assignment\"", join("\n", [for f in fileset(path.module, "*.tf") : file("${path.module}/${f}")]))) == 10
    error_message = "A role assignment was added or removed: update the three lists below and this number."
  }

  # Production resources, including the Key Vault, are in the workload resource
  # group; production state is in the tfstate container.
  assert {
    condition = alltrue([
      for a in [
        azurerm_role_assignment.apply_contributor,
        azurerm_role_assignment.apply_rbac_admin,
        azurerm_role_assignment.apply_state,
        azurerm_role_assignment.plan_reader,
        azurerm_role_assignment.plan_list,
        azurerm_role_assignment.plan_state,
        azurerm_role_assignment.staging_contributor,
        azurerm_role_assignment.staging_rbac_admin,
        azurerm_role_assignment.staging_secrets,
        azurerm_role_assignment.staging_state,
      ] : contains([azurerm_resource_group.staging.id, azurerm_storage_container.staging_state.id], a.scope) == (a.principal_id == azuread_service_principal.staging.object_id)
    ])
    error_message = "The staging identity must have roles only on staging, and no other CI identity may have any there."
  }

  assert {
    condition = alltrue([
      for a in [
        azurerm_role_assignment.apply_contributor,
        azurerm_role_assignment.apply_rbac_admin,
        azurerm_role_assignment.apply_state,
        azurerm_role_assignment.plan_reader,
        azurerm_role_assignment.plan_list,
        azurerm_role_assignment.plan_state,
        azurerm_role_assignment.staging_contributor,
        azurerm_role_assignment.staging_rbac_admin,
        azurerm_role_assignment.staging_secrets,
        azurerm_role_assignment.staging_state,
      ] : strcontains(a.scope, "/resourceGroups/")
    ])
    error_message = "No identity may get a role on the whole subscription."
  }

  assert {
    condition     = azurerm_storage_container.bootstrap_state.name == "tfstate-bootstrap" && azurerm_storage_container.bootstrap_state.storage_account_id == azurerm_storage_account.this.id
    error_message = "The bootstrap state must have its own container in the state storage account."
  }

  assert {
    condition = alltrue([
      for a in [
        azurerm_role_assignment.apply_contributor,
        azurerm_role_assignment.apply_rbac_admin,
        azurerm_role_assignment.apply_state,
        azurerm_role_assignment.plan_reader,
        azurerm_role_assignment.plan_list,
        azurerm_role_assignment.plan_state,
        azurerm_role_assignment.staging_contributor,
        azurerm_role_assignment.staging_rbac_admin,
        azurerm_role_assignment.staging_secrets,
        azurerm_role_assignment.staging_state,
      ] : a.scope != azurerm_storage_container.bootstrap_state.id && a.scope != azurerm_storage_account.this.id
    ])
    error_message = "CI identities must not access the bootstrap state: CI could otherwise tamper with state an admin applies with high rights."
  }
}
