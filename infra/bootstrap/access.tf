# Azure roles of the CI identities. Least privilege: nothing on the
# subscription, only the workload resource group and the state container.

locals {
  # Built-in roles the main configuration assigns to the Function App identity.
  # https://learn.microsoft.com/azure/role-based-access-control/built-in-roles
  function_app_role_ids = [
    "b7e6dc6d-f1e8-4753-8033-0f276bb0955b", # Storage Blob Data Owner
    "4633458b-17de-408a-b874-0445c86b69e6", # Key Vault Secrets User
    "3913510d-42f4-4e42-8a64-420c390055eb", # Monitoring Metrics Publisher
  ]

  # ABAC condition for the apply identity's RBAC Administrator role: add or
  # remove only these roles, only for service principals, and never for the
  # CI identities: not for itself, and not for the plan identity, which runs
  # unreviewed pull request code.
  # https://learn.microsoft.com/azure/role-based-access-control/delegate-role-assignments-examples
  role_ids_list           = join(", ", local.function_app_role_ids)
  ci_principals           = join(", ", [azuread_service_principal.apply.object_id, azuread_service_principal.plan.object_id])
  role_assignment_allowed = "@%s[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {${local.role_ids_list}} AND @%s[Microsoft.Authorization/roleAssignments:PrincipalType] ForAnyOfAnyValues:StringEqualsIgnoreCase {'ServicePrincipal'} AND @%s[Microsoft.Authorization/roleAssignments:PrincipalId] ForAnyOfAllValues:GuidNotEquals {${local.ci_principals}}"
  apply_rbac_condition = join(" AND ", [
    "((!(ActionMatches{'Microsoft.Authorization/roleAssignments/write'})) OR (${format(local.role_assignment_allowed, "Request", "Request", "Request")}))",
    "((!(ActionMatches{'Microsoft.Authorization/roleAssignments/delete'})) OR (${format(local.role_assignment_allowed, "Resource", "Resource", "Resource")}))",
  ])
}

# Apply identity

resource "azurerm_role_assignment" "apply_contributor" {
  scope                = azurerm_resource_group.workload.id
  role_definition_name = "Contributor"
  principal_id         = azuread_service_principal.apply.object_id
  principal_type       = "ServicePrincipal"
}

resource "azurerm_role_assignment" "apply_rbac_admin" {
  scope                = azurerm_resource_group.workload.id
  role_definition_name = "Role Based Access Control Administrator"
  principal_id         = azuread_service_principal.apply.object_id
  principal_type       = "ServicePrincipal"
  condition            = local.apply_rbac_condition
  condition_version    = "2.0"
}

resource "azurerm_role_assignment" "apply_state" {
  scope                = azurerm_storage_container.state.id
  role_definition_name = "Storage Blob Data Contributor"
  principal_id         = azuread_service_principal.apply.object_id
  principal_type       = "ServicePrincipal"
}

# Plan identity: "tofu plan -refresh=false" only reads the resource group
# data source. The built-in Reader role would also allow querying logs and
# telemetry (*/read), so it gets a custom role instead.

resource "azurerm_role_definition" "plan" {
  name        = "Survey Reporter Plan (${var.environment})"
  description = "Read the Survey Reporter resource group for tofu plan -refresh=false. No access to resources or their data."
  scope       = azurerm_resource_group.workload.id

  permissions {
    actions = ["Microsoft.Resources/subscriptions/resourceGroups/read"]
  }

  assignable_scopes = [azurerm_resource_group.workload.id]
}

resource "azurerm_role_assignment" "plan_resource_group" {
  scope              = azurerm_resource_group.workload.id
  role_definition_id = azurerm_role_definition.plan.role_definition_resource_id
  principal_id       = azuread_service_principal.plan.object_id
  principal_type     = "ServicePrincipal"
}

resource "azurerm_role_assignment" "plan_state" {
  scope                = azurerm_storage_container.state.id
  role_definition_name = "Storage Blob Data Reader"
  principal_id         = azuread_service_principal.plan.object_id
  principal_type       = "ServicePrincipal"
}
