# Resource groups and the remote state storage. The state lives in its own
# resource group, so the main configuration can't delete it.

resource "azurerm_resource_group" "workload" {
  name     = "rg-${var.workload}-${var.environment}-${local.region}"
  location = var.location
  tags     = local.tags

  lifecycle {
    # Holds the Key Vault with the API key and all app resources.
    prevent_destroy = true
  }
}

# Shared by all pull request environments (decision 0005).
resource "azurerm_resource_group" "staging" {
  name     = "rg-${var.workload}-${local.staging_environment}-${local.region}"
  location = var.location
  tags     = merge(local.tags, { environment = local.staging_environment })
}

resource "azurerm_resource_group" "state" {
  name     = "rg-${var.workload}-tfstate-${local.region}"
  location = var.location
  tags     = local.tags

  lifecycle {
    prevent_destroy = true
  }
}

resource "azurerm_storage_account" "this" {
  name                     = "st${var.workload}tfstate${local.region}${random_string.suffix.result}"
  resource_group_name      = azurerm_resource_group.state.name
  location                 = var.location
  account_kind             = "StorageV2"
  account_tier             = "Standard"
  account_replication_type = "LRS"

  # Entra ID access only. The backends use use_azuread_auth.
  shared_access_key_enabled       = false
  default_to_oauth_authentication = true
  allow_nested_items_to_be_public = false
  https_traffic_only_enabled      = true
  min_tls_version                 = "TLS1_2"

  # Versions and soft delete allow restoring an older state.
  blob_properties {
    versioning_enabled = true

    delete_retention_policy {
      days = 30
    }

    container_delete_retention_policy {
      days = 30
    }
  }

  tags = local.tags

  lifecycle {
    prevent_destroy = true
  }
}

# Production state of the main configuration. The plan and apply identities can access it (access.tf).
resource "azurerm_storage_container" "state" {
  name                  = "tfstate"
  storage_account_id    = azurerm_storage_account.this.id
  container_access_type = "private"

  lifecycle {
    prevent_destroy = true
  }
}

# State of the pull request environments. Only the staging identity can access it (access.tf).
resource "azurerm_storage_container" "staging_state" {
  name                  = "tfstate-stg"
  storage_account_id    = azurerm_storage_account.this.id
  container_access_type = "private"

  lifecycle {
    prevent_destroy = true
  }
}

# State of the bootstrap. No CI identity gets access: otherwise CI could
# tamper with state that an admin later applies with high rights.
resource "azurerm_storage_container" "bootstrap_state" {
  name                  = "tfstate-bootstrap"
  storage_account_id    = azurerm_storage_account.this.id
  container_access_type = "private"

  lifecycle {
    prevent_destroy = true
  }
}
