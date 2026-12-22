# Names follow the Microsoft Cloud Adoption Framework (CAF), like ../naming.tf.
# The workload resource group name must be the same as in ../naming.tf,
# because the main configuration looks it up by name.

locals {
  # EU regions only (NFR-23). Must match ../naming.tf; tests/state.tftest.hcl checks this.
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

  names = {
    workload_resource_group   = "rg-${var.workload}-${var.environment}-${local.region}"
    state_resource_group      = "rg-${var.workload}-tfstate-${local.region}"
    state_storage_account     = "st${var.workload}tfstate${local.region}${random_string.suffix.result}"
    state_container           = "tfstate"
    bootstrap_state_container = "tfstate-bootstrap"
  }

  tags = {
    workload    = var.workload
    environment = var.environment
    managed-by  = "opentofu-bootstrap"
  }
}

resource "random_string" "suffix" {
  length  = 4
  lower   = true
  numeric = true
  upper   = false
  special = false

  lifecycle {
    # "tofu import" sets these to their defaults (e.g. upper = true), which would
    # force a new suffix and rename every resource that uses it. The suffix must
    # stay stable once created. Not verified with a real import yet.
    ignore_changes = [length, lower, numeric, upper, special]
  }
}
