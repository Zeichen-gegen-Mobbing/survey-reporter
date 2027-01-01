# Standalone Function App on Flex Consumption (scales to zero, no always-ready
# instances). It is not linked to the Static Web App.

# Holds only deployment packages and runtime state that a deploy recreates.
# tflint-ignore: azurerm_resources_missing_prevent_destroy
resource "azurerm_storage_account" "this" {
  name                     = "st${var.workload}${var.environment}${local.region}${var.name_suffix}${random_string.suffix.result}"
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
resource "azurerm_storage_container" "this" {
  name                  = "app-package"
  storage_account_id    = azurerm_storage_account.this.id
  container_access_type = "private"
}

resource "azurerm_service_plan" "this" {
  name                = "asp-${var.workload}-${var.environment}-${local.region}${local.name_suffix}"
  resource_group_name = data.azurerm_resource_group.this.name
  location            = var.location
  os_type             = "Linux"
  sku_name            = "FC1"
  tags                = local.tags
}

resource "azurerm_function_app_flex_consumption" "this" {
  name                = "func-${var.workload}-${var.environment}-${local.region}${local.name_suffix}-${random_string.suffix.result}"
  resource_group_name = data.azurerm_resource_group.this.name
  location            = var.location
  service_plan_id     = azurerm_service_plan.this.id

  runtime_name           = "dotnet-isolated"
  runtime_version        = "10.0"
  instance_memory_in_mb  = var.function_instance_memory_mb
  maximum_instance_count = var.function_maximum_instance_count

  storage_container_type      = "blobContainer"
  storage_container_endpoint  = "${azurerm_storage_account.this.primary_blob_endpoint}${azurerm_storage_container.this.name}"
  storage_authentication_type = "SystemAssignedIdentity"

  app_settings = {
    # The Functions host reaches its storage with the managed identity.
    # With SystemAssignedIdentity, the provider writes AzureWebJobsStorage as a
    # connection string with an empty account key and never sets the identity
    # setting. The empty value overrides it, so the host uses accountName.
    # Known provider bug: every plan shows AzureWebJobsStorage = "" as a change
    # (https://github.com/hashicorp/terraform-provider-azurerm/issues/33211).
    # Don't use ignore_changes: the next update would re-inject the broken value.
    "AzureWebJobsStorage"              = ""
    "AzureWebJobsStorage__accountName" = azurerm_storage_account.this.name

    # Key Vault reference without a version, so it always resolves the latest secret.
    "LamaPoll__ApiKey" = "@Microsoft.KeyVault(VaultName=${azurerm_key_vault.this.name};SecretName=${local.lamapoll_api_key_secret_name})"

    "LamaPoll__BaseUrl"    = local.isStaging ? "https://${azurerm_function_app_flex_consumption.fake_lamapoll[0].default_hostname}/api/v2" : "https://app.lamapoll.de/api/v2"
    "LamaPoll__SurveyName" = var.lamapoll_survey_name

    # Token validation in the API (decision 0006), public values only: v2 tokens of this
    # tenant, for the API.
    "Auth__Authority" = "https://login.microsoftonline.com/${data.azuread_client_config.current.tenant_id}/v2.0"
    "Auth__Audience"  = azuread_application.api.client_id

    # Telemetry is sent with the managed identity, not the instrumentation key.
    "APPLICATIONINSIGHTS_AUTHENTICATION_STRING" = "Authorization=AAD"

    # Log only warnings and errors by default (NFR-22), in both processes:
    # the Functions host (overrides host.json) and the .NET isolated worker
    # (overrides the app's logging configuration, e.g. appsettings.json).
    "AzureFunctionsJobHost__logging__logLevel__default" = "Warning"
    "Logging__LogLevel__Default"                        = "Warning"
  }

  https_only                                     = true
  webdeploy_publish_basic_authentication_enabled = false

  identity {
    type = "SystemAssigned"
  }

  site_config {
    minimum_tls_version = "1.2"

    application_insights_connection_string = azurerm_application_insights.this.connection_string

    # With azurerm 5.16.0, the first apply failed once with "Provider produced
    # inconsistent final plan ... site_config[0].cors: block count changed".
    # The provider source suggests the cause: while the Static Web App host
    # name is unknown (both apps created in the same run), the plan drops this
    # block. If it happens, re-run the failed jobs.
    cors {
      allowed_origins     = ["https://${azurerm_static_web_app.this.default_host_name}"]
      support_credentials = false
    }
  }

  tags = merge(local.tags, {
    # Links the app to Application Insights in the portal. Azure writes the provider name in
    # lower case, and tag values are case-sensitive.
    "hidden-link: /app-insights-resource-id" = replace(azurerm_application_insights.this.id, "Microsoft.Insights", "microsoft.insights")
  })
}

resource "azurerm_role_assignment" "function_storage" {
  scope                = azurerm_storage_account.this.id
  role_definition_name = "Storage Blob Data Owner"
  principal_id         = azurerm_function_app_flex_consumption.this.identity[0].principal_id
  principal_type       = "ServicePrincipal"
}
