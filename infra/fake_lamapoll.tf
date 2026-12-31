# Only in stg: the fake LamaPoll API (tools/fake-lamapoll) with synthetic data as its own Function App,
# because stg never gets the LamaPoll key (decision 0005).

# tflint-ignore: azurerm_resources_missing_prevent_destroy
resource "azurerm_storage_container" "fake_lamapoll" {
  count = local.isStaging ? 1 : 0

  name                  = "fake-lamapoll-package"
  storage_account_id    = azurerm_storage_account.this.id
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
  storage_container_endpoint  = "${azurerm_storage_account.this.primary_blob_endpoint}${azurerm_storage_container.fake_lamapoll[0].name}"
  storage_authentication_type = "SystemAssignedIdentity"

  app_settings = {
    # Host storage with the managed identity, see function_app.tf.
    "AzureWebJobsStorage"              = ""
    "AzureWebJobsStorage__accountName" = azurerm_storage_account.this.name

    "SURVEY_NAME" = var.lamapoll_survey_name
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

  scope                = azurerm_storage_account.this.id
  role_definition_name = "Storage Blob Data Owner"
  principal_id         = azurerm_function_app_flex_consumption.fake_lamapoll[0].identity[0].principal_id
  principal_type       = "ServicePrincipal"
}
