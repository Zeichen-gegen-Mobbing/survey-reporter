# Values for the backend configuration of both root modules (see ../README.md).
# The GitHub secrets and variables are set by github.tf, so there is no need
# to copy IDs by hand.

output "workload_resource_group_name" {
  description = "Resource group the main configuration deploys into."
  value       = azurerm_resource_group.production.name
}

output "state_resource_group_name" {
  description = "Resource group of the state storage."
  value       = azurerm_resource_group.state.name
}

output "state_storage_account_name" {
  description = "Storage account that holds the state of both root modules, in separate containers."
  value       = azurerm_storage_account.this.name
}

output "state_container_name" {
  description = "Blob container that holds the production state of the main configuration. The plan and apply identities can access it."
  value       = azurerm_storage_container.state.name
}

output "bootstrap_state_container_name" {
  description = "Blob container that holds the bootstrap state. Only admins can access it, no CI identity."
  value       = azurerm_storage_container.bootstrap_state.name
}

output "backend_config" {
  description = "-backend-config values for the bootstrap and the main configuration. Each has its own container."
  value = {
    bootstrap = {
      resource_group_name  = azurerm_resource_group.state.name
      storage_account_name = azurerm_storage_account.this.name
      container_name       = azurerm_storage_container.bootstrap_state.name
      key                  = "bootstrap.tfstate"
      use_azuread_auth     = true
    }
    main = {
      resource_group_name  = azurerm_resource_group.state.name
      storage_account_name = azurerm_storage_account.this.name
      container_name       = azurerm_storage_container.state.name
      key                  = "survey-reporter.tfstate"
      use_azuread_auth     = true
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

output "github_oidc_subject_prefix" {
  description = "Immutable OIDC subject prefix the federated credentials trust. Compare it with the owner and repository IDs from GitHub (see ../README.md)."
  value       = local.github_subject_prefix
}
