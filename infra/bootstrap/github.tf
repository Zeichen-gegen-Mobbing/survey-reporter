# GitHub settings the Infrastructure and deploy workflow (../../.github/workflows/infra.yml)
# needs. The names must match the workflow; tests/github.tftest.hcl checks this.
# The values are IDs and names, not credentials: Azure access uses OIDC.
# The required status checks are managed here (ruleset below); the hand-made
# "Default" ruleset is not.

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

# Jobs that create, deploy and destroy the pull request environments (decision 0005).
# No required reviewers: each pull request deploys automatically.
resource "github_repository_environment" "staging" {
  repository        = var.github_repository
  environment       = local.github_staging_environment
  can_admins_bypass = false

  deployment_branch_policy {
    protected_branches     = false
    custom_branch_policies = true
  }
}

# main is needed to destroy the environment of a merged pull request: its closed workflow runs there.
resource "github_repository_environment_deployment_policy" "staging" {
  for_each = toset(["refs/pull/*/merge", "main"])

  repository     = var.github_repository
  environment    = github_repository_environment.staging.environment
  branch_pattern = each.key
}

resource "github_actions_environment_secret" "staging_client_id" {
  repository  = var.github_repository
  environment = github_repository_environment.staging.environment
  secret_name = "AZURE_CLIENT_ID"
  value       = azuread_application.staging.client_id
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

# Required status checks on the default branch: every job of ci.yml must pass in
# the pull request, because the deploy on main doesn't run the CI checks again.
# The names must match ci.yml as GitHub reports them; tests/github.tftest.hcl checks this.
# A separate ruleset: the hand-made "Default" ruleset stays unmanaged, because
# the provider (6.13) can't model two of its rules (secret scanning alert
# resolution, extra approval for unattributed changes) and would drop them.
resource "github_repository_ruleset" "this" {
  name        = "Required CI checks"
  repository  = var.github_repository
  target      = "branch"
  enforcement = "active"

  conditions {
    ref_name {
      include = ["~DEFAULT_BRANCH"]
      exclude = []
    }
  }

  # Repository admins can bypass only by merging a pull request (e.g. to fix a broken CI),
  # never by pushing to main directly.
  bypass_actors {
    actor_id    = 5 # Repository role "Admin"
    actor_type  = "RepositoryRole"
    bypass_mode = "pull_request"
  }

  rules {
    required_status_checks {
      # Branches don't need to be up to date before merging (maintainer's decision).
      strict_required_status_checks_policy = false

      dynamic "required_check" {
        for_each = toset([
          ".NET (format, build, unit tests, NFR-11)",
          "Web (lint, format, unit tests, build, API client)",
          "API tests (Bruno)",
          "End-to-end (Chromium, Firefox, WebKit on Linux, NFR-41)",
          "End-to-end (WebKit on macOS, NFR-41)",
          "End-to-end (Edge on Windows, NFR-41)",
        ])

        content {
          context        = required_check.value
          integration_id = 15368 # GitHub Actions, so no other app can report these checks
        }
      }
    }
  }
}
