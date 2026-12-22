# The workload resource group is created once in the bootstrap (see README.md),
# so the apply identity needs roles only on this group, not on the subscription.

data "azurerm_resource_group" "this" {
  name = "rg-${var.workload}-${var.environment}-${local.region}"
}
