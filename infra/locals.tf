locals {
  # EU regions only (NFR-23). CAF doesn't define region abbreviations, so they
  # are defined here. Must match bootstrap/locals.tf; bootstrap/tests/state.tftest.hcl checks this.
  eu_region_abbreviations = {
    germanywestcentral = "gwc"
    germanynorth       = "gn"
    westeurope         = "we"
    northeurope        = "ne"
    francecentral      = "frc"
    francesouth        = "frs"
    swedencentral      = "sdc"
    italynorth         = "itn"
    polandcentral      = "plc"
    spaincentral       = "spc"
  }

  # EU regions that offer Azure Static Web Apps (NFR-23). Germany isn't one of them.
  static_web_app_region_abbreviations = {
    westeurope = "we"
  }

  region     = local.eu_region_abbreviations[var.location]
  swa_region = local.static_web_app_region_abbreviations[var.static_web_app_location]

  # Without a suffix, names have no trailing hyphen.
  name_suffix = var.name_suffix == "" ? "" : "-${var.name_suffix}"

  # Only stg relaxes the Key Vault protection and gets a random secret and the fake LamaPoll API (decision 0005).
  isStaging = var.environment == "stg"

  tags = {
    workload    = var.workload
    environment = var.environment
    managed-by  = "opentofu"
  }

  # Key Vault secret with the LamaPoll API key. Its value is set by hand, except in stg.
  lamapoll_api_key_secret_name = "lamapoll-api-key"
}
