# Run by hand with the Azure CLI login of an admin and a GitHub token
# (GITHUB_TOKEN), see ../README.md. Subscription and tenant come from the
# Azure CLI or ARM_* environment variables, never from the code.

provider "azurerm" {
  # Register exactly the resource providers the main configuration needs.
  # The CI identities have no permissions on the subscription to do it.
  resource_provider_registrations = "none"
  resource_providers_to_register = [
    "Microsoft.AlertsManagement",
    "Microsoft.Insights",
    "Microsoft.KeyVault",
    "Microsoft.OperationalInsights",
    "Microsoft.Storage",
    "Microsoft.Web",
  ]

  # Storage data plane calls use Entra ID, because shared keys are disabled.
  storage_use_azuread = true

  features {}
}

provider "azuread" {}

provider "github" {
  owner = var.github_owner
}
