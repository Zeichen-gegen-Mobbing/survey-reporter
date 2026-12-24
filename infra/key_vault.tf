# Holds the LamaPoll API key (NFR-31). In production, the secret value is set
# by hand and never appears in code or state: OpenTofu creates the vault and
# the access, not the secret. See infra/README.md.
# Other environments never get the LamaPoll key, only a random value (decision 0005).

data "azurerm_client_config" "current" {}

resource "azurerm_key_vault" "this" {
  # At most 24 characters: a name suffix takes the place of the region.
  name                = "kv-${var.workload}-${var.environment}${var.name_suffix == "" ? "-${local.region}" : var.name_suffix}-${random_string.suffix.result}"
  resource_group_name = data.azurerm_resource_group.this.name
  location            = var.location
  tenant_id           = data.azurerm_client_config.current.tenant_id
  sku_name            = "standard"

  rbac_authorization_enabled = true
  purge_protection_enabled   = local.production
  soft_delete_retention_days = local.production ? 90 : 7

  # Flex Consumption without a virtual network reaches the vault over its
  # public endpoint. Access still requires an Entra ID token and an RBAC role.
  public_network_access_enabled = true

  tags = local.tags

  lifecycle {
    # Deleting the production vault would lose the hand-set API key.
    prevent_destroy = local.production
  }
}

resource "azurerm_role_assignment" "function_key_vault" {
  scope                = azurerm_key_vault.this.id
  role_definition_name = "Key Vault Secrets User"
  principal_id         = azurerm_function_app_flex_consumption.this.identity[0].principal_id
  principal_type       = "ServicePrincipal"
}

ephemeral "random_password" "lamapoll_api_key" {
  count = local.production ? 0 : 1

  length  = 32
  special = false
}

# Holds only a random value.
# tflint-ignore: azurerm_resources_missing_prevent_destroy
resource "azurerm_key_vault_secret" "lamapoll_api_key" {
  count = local.production ? 0 : 1

  name         = local.lamapoll_api_key_secret_name
  key_vault_id = azurerm_key_vault.this.id

  # Write-only: the value is in neither the plan nor the state. It is written
  # only on creation or with a new version, although every run generates another one.
  value_wo         = ephemeral.random_password.lamapoll_api_key[0].result
  value_wo_version = 1
}
