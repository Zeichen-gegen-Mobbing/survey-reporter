# Locals used by more than one file.

locals {
  # EU regions only (NFR-23). Must match ../locals.tf; tests/state.tftest.hcl checks this.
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

  region = local.eu_region_abbreviations[var.location]

  tags = {
    workload    = var.workload
    environment = var.environment
    managed-by  = "opentofu-bootstrap"
  }

  # Must match the environment of the Apply job in ../../.github/workflows/infra.yml.
  github_environment = "production"
}
