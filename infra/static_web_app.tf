# Serves only the static frontend. The Free plan can't link a Function App,
# so the frontend calls the API directly (CORS, see function_app.tf).
# The static content is distributed globally; the location below only holds
# the resource and is not where survey data is processed.

resource "azurerm_static_web_app" "this" {
  name                = "stapp-${var.workload}-${var.environment}-${local.swa_region}${local.name_suffix}"
  resource_group_name = data.azurerm_resource_group.this.name
  location            = var.static_web_app_location
  sku_tier            = "Free"
  sku_size            = "Free"
  tags                = local.tags
}
