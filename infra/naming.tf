# Resource names follow the Microsoft Cloud Adoption Framework (CAF):
# <abbreviation>-<workload>-<environment>-<region>[-<suffix>]
# https://learn.microsoft.com/azure/cloud-adoption-framework/ready/azure-best-practices/resource-naming
# https://learn.microsoft.com/azure/cloud-adoption-framework/ready/azure-best-practices/resource-abbreviations
#
# CAF doesn't define region abbreviations, so they are defined here.
# Globally unique names (storage account, Key Vault, Function App) get a
# random suffix, because soft-deleted Key Vault names stay reserved.

locals {
  # EU regions only (NFR-23).
  # Must match bootstrap/naming.tf; bootstrap/tests/state.tftest.hcl checks this.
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
  suffix     = random_string.suffix.result
  base       = "${var.workload}-${var.environment}-${local.region}"

  names = {
    resource_group          = "rg-${local.base}"
    storage_account         = "st${var.workload}${var.environment}${local.region}${local.suffix}"
    key_vault               = "kv-${local.base}-${local.suffix}"
    function_app            = "func-${local.base}-${local.suffix}"
    app_service_plan        = "asp-${local.base}"
    static_web_app          = "stapp-${var.workload}-${var.environment}-${local.swa_region}"
    log_analytics_workspace = "log-${local.base}"
    application_insights    = "appi-${local.base}"
  }

  tags = {
    workload    = var.workload
    environment = var.environment
    managed-by  = "opentofu"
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
