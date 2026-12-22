# The workload resource group is created once in the bootstrap (see README.md),
# so the apply identity needs roles only on this group, not on the subscription.
# Its location is checked by a precondition on the Function App.

data "azurerm_resource_group" "this" {
  name = local.names.resource_group
}
