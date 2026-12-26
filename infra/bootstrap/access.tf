# Azure roles of the CI identities. Least privilege: nothing on the
# subscription, only the resource group and the state container of production
# or of staging.

locals {
  # Built-in roles the main configuration assigns to the Function App identity.
  # https://learn.microsoft.com/azure/role-based-access-control/built-in-roles
  function_app_role_ids = [
    "b7e6dc6d-f1e8-4753-8033-0f276bb0955b", # Storage Blob Data Owner
    "4633458b-17de-408a-b874-0445c86b69e6", # Key Vault Secrets User
    "3913510d-42f4-4e42-8a64-420c390055eb", # Monitoring Metrics Publisher
  ]

  # ABAC condition for the RBAC Administrator role of the apply and staging
  # identities: add or remove only these roles, only for service principals,
  # and never for the CI identities: not for themselves, and not for the plan
  # and staging identities, which run unreviewed pull request code.
  # https://learn.microsoft.com/azure/role-based-access-control/delegate-role-assignments-examples
  role_ids_list           = join(", ", local.function_app_role_ids)
  ci_principals           = join(", ", [azuread_service_principal.apply.object_id, azuread_service_principal.plan.object_id, azuread_service_principal.staging.object_id])
  role_assignment_allowed = "@%s[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {${local.role_ids_list}} AND @%s[Microsoft.Authorization/roleAssignments:PrincipalType] ForAnyOfAnyValues:StringEqualsIgnoreCase {'ServicePrincipal'} AND @%s[Microsoft.Authorization/roleAssignments:PrincipalId] ForAnyOfAllValues:GuidNotEquals {${local.ci_principals}}"
  rbac_condition = join(" AND ", [
    "((!(ActionMatches{'Microsoft.Authorization/roleAssignments/write'})) OR (${format(local.role_assignment_allowed, "Request", "Request", "Request")}))",
    "((!(ActionMatches{'Microsoft.Authorization/roleAssignments/delete'})) OR (${format(local.role_assignment_allowed, "Resource", "Resource", "Resource")}))",
  ])
}

# Apply identity

resource "azurerm_role_assignment" "apply_contributor" {
  scope                = azurerm_resource_group.production.id
  role_definition_name = "Contributor"
  principal_id         = azuread_service_principal.apply.object_id
  principal_type       = "ServicePrincipal"
}

resource "azurerm_role_assignment" "apply_rbac_admin" {
  scope                = azurerm_resource_group.production.id
  role_definition_name = "Role Based Access Control Administrator"
  principal_id         = azuread_service_principal.apply.object_id
  principal_type       = "ServicePrincipal"
  condition            = local.rbac_condition
  condition_version    = "2.0"
}

resource "azurerm_role_assignment" "apply_state" {
  scope                = azurerm_storage_container.state.id
  role_definition_name = "Storage Blob Data Contributor"
  principal_id         = azuread_service_principal.apply.object_id
  principal_type       = "ServicePrincipal"
}

# Plan identity: pull request plans refresh the main configuration, so drift
# shows up in the review (maintainer's decision, see ADR 0004). Built-in
# Reader covers every GET. The custom role adds exactly the list (POST)
# actions the azurerm v5.16 refresh fails without:
# - Microsoft.Web/sites/config/list/action: azurerm_function_app_flex_consumption
#   (app settings, connection strings, publishing credentials, auth settings;
#   the publishing credentials are useless, basic publishing auth is disabled)
# - Microsoft.Web/staticSites/listSecrets/action: azurerm_static_web_app api_key
#   (the deployment token, also in the state)
# - Microsoft.Web/staticSites/listAppSettings/action: azurerm_static_web_app app_settings
# Not needed: storage listKeys and Log Analytics sharedKeys (the provider
# tolerates 403; the keys are useless anyway, shared keys and local auth are
# disabled) and the Key Vault certificate contacts (data plane, 403 tolerated).

resource "azurerm_role_assignment" "plan_reader" {
  scope                = azurerm_resource_group.production.id
  role_definition_name = "Reader"
  principal_id         = azuread_service_principal.plan.object_id
  principal_type       = "ServicePrincipal"
}

resource "azurerm_role_definition" "plan" {
  name        = "Survey Reporter Plan (${var.environment})"
  description = "List actions the OpenTofu refresh of Survey Reporter needs in addition to Reader."
  scope       = azurerm_resource_group.production.id

  permissions {
    actions = [
      "Microsoft.Web/sites/config/list/action",
      "Microsoft.Web/staticSites/listSecrets/action",
      "Microsoft.Web/staticSites/listAppSettings/action",
    ]
  }

  assignable_scopes = [azurerm_resource_group.production.id]
}

resource "azurerm_role_assignment" "plan_list" {
  scope              = azurerm_resource_group.production.id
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

# Staging identity: runs unreviewed pull request code, so it must not reach
# production resources or production state (decision 0005).

resource "azurerm_role_assignment" "staging_contributor" {
  scope                = azurerm_resource_group.staging.id
  role_definition_name = "Contributor"
  principal_id         = azuread_service_principal.staging.object_id
  principal_type       = "ServicePrincipal"
}

resource "azurerm_role_assignment" "staging_rbac_admin" {
  scope                = azurerm_resource_group.staging.id
  role_definition_name = "Role Based Access Control Administrator"
  principal_id         = azuread_service_principal.staging.object_id
  principal_type       = "ServicePrincipal"
  condition            = local.rbac_condition
  condition_version    = "2.0"
}

# Writes the random secret that replaces the LamaPoll API key. Contributor has no data actions.
resource "azurerm_role_assignment" "staging_secrets" {
  scope                = azurerm_resource_group.staging.id
  role_definition_name = "Key Vault Secrets Officer"
  principal_id         = azuread_service_principal.staging.object_id
  principal_type       = "ServicePrincipal"
}

resource "azurerm_role_assignment" "staging_state" {
  scope                = azurerm_storage_container.staging_state.id
  role_definition_name = "Storage Blob Data Contributor"
  principal_id         = azuread_service_principal.staging.object_id
  principal_type       = "ServicePrincipal"
}
