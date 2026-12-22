# Credentials, subscription and tenant come from the environment
# (ARM_SUBSCRIPTION_ID, ARM_TENANT_ID, ARM_CLIENT_ID, ARM_USE_OIDC in CI,
# or the Azure CLI locally). They are never written to the code.

provider "azurerm" {
  # Resource providers are registered once in the bootstrap. The CI identities
  # have no subscription-wide permissions to register them.
  resource_provider_registrations = "none"

  # Storage data plane calls use Entra ID, because shared keys are disabled.
  storage_use_azuread = true

  features {
    key_vault {
      # Never purge a soft-deleted vault on destroy: the API key must be recoverable.
      purge_soft_delete_on_destroy = false
    }
  }
}

provider "azuread" {}
