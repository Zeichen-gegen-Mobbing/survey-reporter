# Resource names follow the Microsoft Cloud Adoption Framework (CAF):
# <abbreviation>-<workload>-<environment>-<region>[-<name_suffix>][-<random suffix>]
# https://learn.microsoft.com/azure/cloud-adoption-framework/ready/azure-best-practices/resource-naming
# https://learn.microsoft.com/azure/cloud-adoption-framework/ready/azure-best-practices/resource-abbreviations
#
# Each resource sets its name directly. The region abbreviations are in
# locals.tf. Globally unique names (storage account, Key Vault, Function App)
# get this random suffix, because soft-deleted Key Vault names stay reserved.

resource "random_string" "suffix" {
  length  = 4
  lower   = true
  numeric = true
  upper   = false
  special = false
}
