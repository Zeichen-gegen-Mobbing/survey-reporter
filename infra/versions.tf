terraform {
  # 1.12: prevent_destroy from a local (key_vault.tf).
  required_version = ">= 1.12.0"

  required_providers {
    azurerm = {
      source  = "hashicorp/azurerm"
      version = "~> 5.16"
    }
    azuread = {
      source  = "hashicorp/azuread"
      version = "~> 3.10"
    }
    random = {
      source  = "hashicorp/random"
      version = "~> 3.9"
    }
  }

  # Remote state in an Azure storage account with blob lease locking.
  # The values are passed with -backend-config, see infra/README.md.
  backend "azurerm" {}
}
