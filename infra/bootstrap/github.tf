# GitHub settings the Infrastructure and deploy workflow (../../.github/workflows/infra.yml)
# needs. The names must match the workflow; tests/github.tftest.hcl checks this.
# The values are IDs and names, not credentials: Azure access uses OIDC.
# Branch protection and required status checks are not managed here.

data "azurerm_client_config" "current" {}

resource "github_repository_environment" "production" {
  repository  = var.github_repository
  environment = local.github_environment

  # No required reviewers: changes reach main only through reviewed pull requests.

  # Admins must not bypass the branch policy either.
  can_admins_bypass = false

  # Only branches listed as deployment policies may use the environment.
  # Without this, a workflow on any branch could declare
  # "environment: production" and get a token for the apply identity.
  deployment_branch_policy {
    protected_branches     = false
    custom_branch_policies = true
  }
}

resource "github_repository_environment_deployment_policy" "main" {
  repository     = var.github_repository
  environment    = github_repository_environment.production.environment
  branch_pattern = "main"
}

# Only jobs in the production environment (main) can read the apply identity's client ID.
resource "github_actions_environment_secret" "apply_client_id" {
  repository  = var.github_repository
  environment = github_repository_environment.production.environment
  secret_name = "AZURE_CLIENT_ID"
  value       = azuread_application.apply.client_id
}

resource "github_actions_secret" "repository" {
  for_each = {
    AZURE_PLAN_CLIENT_ID  = azuread_application.plan.client_id
    AZURE_TENANT_ID       = data.azurerm_client_config.current.tenant_id
    AZURE_SUBSCRIPTION_ID = data.azurerm_client_config.current.subscription_id
  }

  repository  = var.github_repository
  secret_name = each.key
  value       = each.value
}

resource "github_actions_variable" "repository" {
  for_each = {
    TFSTATE_RESOURCE_GROUP  = azurerm_resource_group.state.name
    TFSTATE_STORAGE_ACCOUNT = azurerm_storage_account.this.name
  }

  repository    = var.github_repository
  variable_name = each.key
  value         = each.value
}
