terraform {
  required_version = ">= 1.10.0"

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
    time = {
      source  = "hashicorp/time"
      version = "~> 0.14"
    }
    github = {
      source  = "integrations/github"
      version = "~> 6.13"
    }
  }

  # The bootstrap state lives in the storage account the bootstrap creates,
  # under its own key. The first run uses a local backend override and then
  # migrates the state, see ../README.md.
  backend "azurerm" {}
}
