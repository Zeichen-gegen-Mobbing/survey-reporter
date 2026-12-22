# Values for the backend configuration of both root modules (see ../README.md).
# The GitHub secrets and variables are set by github.tf, so there is no need
# to copy IDs by hand.

output "workload_resource_group_name" {
  description = "Resource group the main configuration deploys into."
  value       = azurerm_resource_group.workload.name
}

output "state_resource_group_name" {
  description = "Resource group of the state storage."
  value       = azurerm_resource_group.state.name
}

output "state_storage_account_name" {
  description = "Storage account that holds the state of both root modules."
  value       = azurerm_storage_account.state.name
}

output "state_container_name" {
  description = "Blob container that holds the state of both root modules."
  value       = azurerm_storage_container.state.name
}

output "backend_config" {
  description = "-backend-config values for the bootstrap (bootstrap.tfstate) and the main configuration (survey-reporter.tfstate)."
  value = {
    for name, key in { bootstrap = "bootstrap.tfstate", main = "survey-reporter.tfstate" } : name => {
      resource_group_name        = azurerm_resource_group.state.name
      storage_account_name       = azurerm_storage_account.state.name
      container_name             = azurerm_storage_container.state.name
      key                        = key
      use_azuread_auth           = true
    }
  }
}

output "apply_client_id" {
  description = "Client ID of the apply identity (GitHub environment secret AZURE_CLIENT_ID)."
  value       = azuread_application.apply.client_id
}

output "plan_client_id" {
  description = "Client ID of the plan identity (GitHub repository secret AZURE_PLAN_CLIENT_ID)."
  value       = azuread_application.plan.client_id
}
