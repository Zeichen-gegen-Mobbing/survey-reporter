# Resource groups of the app: production and staging.

resource "azurerm_resource_group" "production" {
  name     = "rg-${var.workload}-${var.environment}-${local.region}"
  location = var.location
  tags     = local.tags

  lifecycle {
    # Holds the Key Vault with the API key and all app resources.
    prevent_destroy = true
  }
}

# Renamed: without this, the bootstrap would replace the existing resource group.
moved {
  from = azurerm_resource_group.workload
  to   = azurerm_resource_group.production
}

# Shared by all pull request environments (decision 0005).
resource "azurerm_resource_group" "staging" {
  name     = "rg-${var.workload}-${local.staging_environment}-${local.region}"
  location = var.location
  tags     = merge(local.tags, { environment = local.staging_environment })
}
