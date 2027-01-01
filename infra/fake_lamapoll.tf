# Only in stg: the fake LamaPoll API (tools/fake-lamapoll) with synthetic data as its own Function App,
# because stg never gets the LamaPoll key (decision 0005).

# Its own account: the fake's identity must not reach the API's deployment package.
# "f" instead of "-fake", so the name stays within 24 characters.
# tflint-ignore: azurerm_resources_missing_prevent_destroy
resource "azurerm_storage_account" "fake_lamapoll" {
  count = local.isStaging ? 1 : 0

  name                     = "st${var.workload}f${var.environment}${local.region}${var.name_suffix}${random_string.suffix.result}"
  resource_group_name      = data.azurerm_resource_group.this.name
  location                 = var.location
  account_kind             = "StorageV2"
  account_tier             = "Standard"
  account_replication_type = "LRS"

  shared_access_key_enabled       = false
  default_to_oauth_authentication = true
  allow_nested_items_to_be_public = false
  https_traffic_only_enabled      = true
  min_tls_version                 = "TLS1_2"

  tags = local.tags
}

# tflint-ignore: azurerm_resources_missing_prevent_destroy
resource "azurerm_storage_container" "fake_lamapoll" {
  count = local.isStaging ? 1 : 0

  name                  = "fake-lamapoll-package"
  storage_account_id    = azurerm_storage_account.fake_lamapoll[0].id
  container_access_type = "private"
}

# A Flex Consumption plan hosts only one app.
resource "azurerm_service_plan" "fake_lamapoll" {
  count = local.isStaging ? 1 : 0

  name                = "asp-${var.workload}-fake-${var.environment}-${local.region}${local.name_suffix}"
  resource_group_name = data.azurerm_resource_group.this.name
  location            = var.location
  os_type             = "Linux"
  sku_name            = "FC1"
  tags                = local.tags
}

resource "azurerm_function_app_flex_consumption" "fake_lamapoll" {
  count = local.isStaging ? 1 : 0

  name                = "func-${var.workload}-fake-${var.environment}-${local.region}${local.name_suffix}-${random_string.suffix.result}"
  resource_group_name = data.azurerm_resource_group.this.name
  location            = var.location
  service_plan_id     = azurerm_service_plan.fake_lamapoll[0].id

  runtime_name           = "node"
  runtime_version        = "26"
  instance_memory_in_mb  = 512
  maximum_instance_count = var.function_maximum_instance_count

  storage_container_type      = "blobContainer"
  storage_container_endpoint  = "${azurerm_storage_account.fake_lamapoll[0].primary_blob_endpoint}${azurerm_storage_container.fake_lamapoll[0].name}"
  storage_authentication_type = "SystemAssignedIdentity"

  app_settings = {
    # Host storage with the managed identity, see function_app.tf.
    "AzureWebJobsStorage"              = ""
    "AzureWebJobsStorage__accountName" = azurerm_storage_account.fake_lamapoll[0].name

    "SURVEY_NAME" = var.lamapoll_survey_name
    # The fake accepts only the key the API sends.
    "LAMAPOLL_API_KEY" = "@Microsoft.KeyVault(VaultName=${azurerm_key_vault.this.name};SecretName=${local.lamapoll_api_key_secret_name})"
  }

  https_only                                     = true
  webdeploy_publish_basic_authentication_enabled = false

  identity {
    type = "SystemAssigned"
  }

  site_config {
    minimum_tls_version = "1.2"
  }

  tags = local.tags
}

resource "azurerm_role_assignment" "fake_lamapoll_storage" {
  count = local.isStaging ? 1 : 0

  scope                = azurerm_storage_account.fake_lamapoll[0].id
  role_definition_name = "Storage Blob Data Owner"
  principal_id         = azurerm_function_app_flex_consumption.fake_lamapoll[0].identity[0].principal_id
  principal_type       = "ServicePrincipal"
}

# Only the one secret, not the vault.
resource "azurerm_role_assignment" "fake_lamapoll_key" {
  count = local.isStaging ? 1 : 0

  scope                = azurerm_key_vault_secret.lamapoll_api_key[0].resource_versionless_id
  role_definition_name = "Key Vault Secrets User"
  principal_id         = azurerm_function_app_flex_consumption.fake_lamapoll[0].identity[0].principal_id
  principal_type       = "ServicePrincipal"
}
