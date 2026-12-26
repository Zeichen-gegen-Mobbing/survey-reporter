# Monthly cost alert for staging. It only notifies, it doesn't stop anything.
# Budget and action group are outside the staging resource group, because the
# staging identity could change them there.

# Mails the users and groups with the Owner role directly on the subscription,
# so no email address is in the code or the state.
resource "azurerm_monitor_action_group" "this" {
  name                = "ag-${var.workload}-${local.staging_environment}-budget"
  resource_group_name = azurerm_resource_group.state.name
  location            = var.location
  short_name          = "${var.workload}-${local.staging_environment}"
  tags                = merge(local.tags, { environment = local.staging_environment })

  arm_role_receiver {
    name                    = "subscription-owners"
    role_id                 = "8e3af657-a8ff-443c-a75c-2fe8c4bcb635" # Owner
    use_common_alert_schema = true
  }
}

resource "azurerm_consumption_budget_subscription" "this" {
  name            = "budget-${var.workload}-${local.staging_environment}"
  subscription_id = "/subscriptions/${data.azurerm_client_config.current.subscription_id}"
  amount          = var.staging_budget_amount
  time_grain      = "Monthly"

  time_period {
    start_date = formatdate("YYYY-MM-01'T'00:00:00'Z'", plantimestamp())
  }

  filter {
    dimension {
      name   = "ResourceGroupName"
      values = [azurerm_resource_group.staging.name]
    }
  }

  notification {
    operator       = "GreaterThanOrEqualTo"
    threshold      = 80
    contact_groups = [azurerm_monitor_action_group.this.id]
  }

  lifecycle {
    # Azure wants the current month when the budget is created. Later runs must not replace it.
    ignore_changes = [time_period]
  }
}
