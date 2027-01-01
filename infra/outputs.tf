# Values the app deployment (#15) and the frontend configuration need.
# None of them is a secret: client IDs and URLs end up in the frontend bundle anyway.

output "resource_group_name" {
  description = "Name of the resource group."
  value       = data.azurerm_resource_group.this.name
}

output "static_web_app_name" {
  description = "Name of the Static Web App."
  value       = azurerm_static_web_app.this.name
}

output "static_web_app_url" {
  description = "Public URL of the frontend."
  value       = "https://${azurerm_static_web_app.this.default_host_name}"
}

output "function_app_name" {
  description = "Name of the Function App."
  value       = azurerm_function_app_flex_consumption.this.name
}

output "function_app_url" {
  description = "Base URL of the API."
  value       = "https://${azurerm_function_app_flex_consumption.this.default_hostname}"
}

output "fake_lamapoll_function_app_name" {
  description = "Name of the Function App with the fake LamaPoll API, only in stg."
  value       = one(azurerm_function_app_flex_consumption.fake_lamapoll[*].name)
}

output "key_vault_name" {
  description = "Name of the Key Vault that holds the LamaPoll API key."
  value       = azurerm_key_vault.this.name
}

output "lamapoll_api_key_secret_name" {
  description = "Name of the Key Vault secret for the LamaPoll API key. Its value is set by hand, except in stg."
  value       = local.lamapoll_api_key_secret_name
}

output "api_client_id" {
  description = "Client ID of the API app registration (token audience)."
  value       = azuread_application.api.client_id
}

output "api_scope" {
  description = "Scope the frontend requests for the API."
  value       = "${azuread_application_identifier_uri.api.identifier_uri}/access_as_user"
}

output "web_client_id" {
  description = "Client ID of the frontend app registration (MSAL)."
  value       = azuread_application.web.client_id
}
