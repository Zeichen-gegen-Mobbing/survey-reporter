# Monitoring without survey answers (NFR-22): request and response bodies are
# never collected by the Functions host or Application Insights, the log level
# of the Functions host and the .NET worker defaults to Warning (see
# function_app.tf), client IPs are masked and logs are kept for 30 days only.
# The application code must not log answers either; that is checked in code
# review.

resource "azurerm_log_analytics_workspace" "this" {
  # A deleted workspace reserves its name for 14 days, so environments that come and go also get the random suffix.
  name                = "log-${var.workload}-${var.environment}-${local.region}${var.name_suffix == "" ? "" : "${local.name_suffix}-${random_string.suffix.result}"}"
  resource_group_name = data.azurerm_resource_group.this.name
  location            = var.location
  sku                 = "PerGB2018"
  retention_in_days   = 30
  # Caps ingestion (about 3 GB per month), so a logging bug can't cause costs (NFR-51).
  daily_quota_gb = 0.1
  # Only Entra ID access: the shared keys in the state can't be used (NFR-34).
  local_authentication_enabled = false
  tags                         = local.tags
}

resource "azurerm_application_insights" "this" {
  name                = "appi-${var.workload}-${var.environment}-${local.region}${local.name_suffix}"
  resource_group_name = data.azurerm_resource_group.this.name
  location            = var.location
  workspace_id        = azurerm_log_analytics_workspace.this.id
  application_type    = "web"

  # Only Entra ID authenticated telemetry is accepted.
  local_authentication_enabled = false
  ip_masking_enabled           = true

  tags = local.tags
}

resource "azurerm_role_assignment" "function_application_insights" {
  scope                = azurerm_application_insights.this.id
  role_definition_name = "Monitoring Metrics Publisher"
  principal_id         = azurerm_function_app_flex_consumption.this.identity[0].principal_id
  principal_type       = "ServicePrincipal"
}
