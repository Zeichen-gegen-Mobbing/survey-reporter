# Holds the LamaPoll API key (NFR-31). The secret value is set by hand and
# never appears in code or state: OpenTofu creates the vault and the access,
# not the secret. See infra/README.md.

data "azurerm_client_config" "current" {}

locals {
  lamapoll_api_key_secret_name = "lamapoll-api-key"
}

resource "azurerm_key_vault" "this" {
  name                = "kv-${var.workload}-${var.environment}-${local.region}-${random_string.suffix.result}"
  resource_group_name = data.azurerm_resource_group.this.name
  location            = var.location
  tenant_id           = data.azurerm_client_config.current.tenant_id
  sku_name            = "standard"

  rbac_authorization_enabled = true
  purge_protection_enabled   = true
  soft_delete_retention_days = 90

  # Flex Consumption without a virtual network reaches the vault over its
  # public endpoint. Access still requires an Entra ID token and an RBAC role.
  public_network_access_enabled = true

  tags = local.tags

  lifecycle {
    # Deleting the vault would lose the hand-set API key.
    prevent_destroy = true
  }
}

# The Function App resolves the Key Vault reference with its system-assigned
# identity (Flex Consumption has no setting for a user-assigned one).
resource "azurerm_role_assignment" "function_key_vault" {
  scope                = azurerm_key_vault.this.id
  role_definition_name = "Key Vault Secrets User"
  principal_id         = azurerm_function_app_flex_consumption.this.identity[0].principal_id
  principal_type       = "ServicePrincipal"
}
