# Monthly cost alert for staging. It only notifies, it doesn't stop anything.

# Mails the users and groups with the Owner role directly on the subscription,
# so no email address is in the code or the state.
resource "azurerm_monitor_action_group" "this" {
  name                = "ag-${var.workload}-${local.staging_environment}-budget"
  resource_group_name = azurerm_resource_group.staging.name
  location            = var.location
  short_name          = "${var.workload}-${local.staging_environment}"
  tags                = merge(local.tags, { environment = local.staging_environment })

  arm_role_receiver {
    name                    = "subscription-owners"
    role_id                 = "8e3af657-a8ff-443c-a75c-2fe8c4bcb635" # Owner
    use_common_alert_schema = true
  }
}

# Azure only accepts the current or a future month when the budget is created.
# The state keeps this time, so later runs don't replace the budget.
resource "time_static" "this" {}

resource "azurerm_consumption_budget_resource_group" "this" {
  name              = "budget-${var.workload}-${local.staging_environment}"
  resource_group_id = azurerm_resource_group.staging.id
  amount            = var.staging_budget_amount
  time_grain        = "Monthly"

  time_period {
    start_date = formatdate("YYYY-MM-01'T'00:00:00'Z'", time_static.this.rfc3339)
  }

  notification {
    operator       = "GreaterThanOrEqualTo"
    threshold      = 80
    contact_groups = [azurerm_monitor_action_group.this.id]
  }
}
