# Three identities for GitHub Actions, each with exactly one federated
# credential (OIDC), so no Azure secret is stored in GitHub:
# - apply: jobs in the "production" environment (only the main branch, see github.tf)
# - plan: pull request jobs, read-only
# - staging: jobs in the "staging" environment, which run unreviewed pull
#   request code and create the pull request environments (decision 0005)

data "azuread_client_config" "current" {}

# Owner and repository IDs for GitHub's immutable OIDC subject
# (repo:<owner>@<owner_id>/<repo>@<repo_id>:...). Unlike names, the IDs are
# never reused, so a renamed or recreated repository can't match the
# credentials. The repository already emits this format.
# https://learn.microsoft.com/entra/workload-id/workload-identities-github-immutable-subjects
data "github_organization" "this" {
  name = var.github_owner

  # Only the organization itself: don't read the members (logins, emails,
  # roles) into the bootstrap state (GDPR).
  summary_only = true
}

data "github_repository" "this" {
  name = var.github_repository
}

locals {
  github_repository_path = "${var.github_owner}/${var.github_repository}"
  github_oidc_issuer     = "https://token.actions.githubusercontent.com"
  entra_token_audience   = "api://AzureADTokenExchange"
  identity_owners        = [data.azuread_client_config.current.object_id]
}

resource "azuread_application" "apply" {
  display_name     = "github-${var.workload}-${var.environment}-infra-apply"
  sign_in_audience = "AzureADMyOrg"
  owners           = local.identity_owners
}

resource "azuread_service_principal" "apply" {
  client_id = azuread_application.apply.client_id
  owners    = local.identity_owners
}

resource "azuread_application_federated_identity_credential" "apply" {
  application_id = azuread_application.apply.id
  display_name   = "github-${local.github_environment}"
  description    = "GitHub Actions jobs in the ${local.github_environment} environment of ${local.github_repository_path}"
  issuer         = local.github_oidc_issuer
  subject        = "${local.github_subject_prefix}:environment:${local.github_environment}"
  audiences      = [local.entra_token_audience]
}

resource "azuread_application" "plan" {
  display_name     = "github-${var.workload}-${var.environment}-infra-plan"
  sign_in_audience = "AzureADMyOrg"
  owners           = local.identity_owners
}

resource "azuread_service_principal" "plan" {
  client_id = azuread_application.plan.client_id
  owners    = local.identity_owners
}

resource "azuread_application_federated_identity_credential" "plan" {
  application_id = azuread_application.plan.id
  display_name   = "github-pull-request"
  description    = "GitHub Actions pull request jobs of ${local.github_repository_path}"
  issuer         = local.github_oidc_issuer
  subject        = "${local.github_subject_prefix}:pull_request"
  audiences      = [local.entra_token_audience]
}

resource "azuread_application" "staging" {
  display_name     = "github-${var.workload}-${local.staging_environment}-infra-apply"
  sign_in_audience = "AzureADMyOrg"
  owners           = local.identity_owners
}

resource "azuread_service_principal" "staging" {
  client_id = azuread_application.staging.client_id
  owners    = local.identity_owners
}

resource "azuread_application_federated_identity_credential" "staging" {
  application_id = azuread_application.staging.id
  display_name   = "github-${local.github_staging_environment}"
  description    = "GitHub Actions jobs in the ${local.github_staging_environment} environment of ${local.github_repository_path}"
  issuer         = local.github_oidc_issuer
  subject        = "${local.github_subject_prefix}:environment:${local.github_staging_environment}"
  audiences      = [local.entra_token_audience]
}

# The apply identity creates the API and frontend app registrations of the
# main configuration. Application.ReadWrite.OwnedBy only allows managing
# applications it owns. For an application permission, this app role
# assignment is the grant itself: it is what "grant admin consent" creates in
# the portal, so there is no separate consent step. The permission isn't
# declared on the app registration (required_resource_access), because the
# identity never requests consent interactively. Creating the assignment needs
# Privileged Role Administrator (or Global Administrator).
data "azuread_service_principal" "msgraph" {
  client_id = "00000003-0000-0000-c000-000000000000"
}

resource "azuread_app_role_assignment" "apply_graph" {
  app_role_id         = data.azuread_service_principal.msgraph.app_role_ids["Application.ReadWrite.OwnedBy"]
  principal_object_id = azuread_service_principal.apply.object_id
  resource_object_id  = data.azuread_service_principal.msgraph.object_id
}

# The staging identity creates the app registrations of the pull request
# environments. It owns neither the production ones nor any CI identity.
resource "azuread_app_role_assignment" "staging_graph" {
  app_role_id         = data.azuread_service_principal.msgraph.app_role_ids["Application.ReadWrite.OwnedBy"]
  principal_object_id = azuread_service_principal.staging.object_id
  resource_object_id  = data.azuread_service_principal.msgraph.object_id
}

# The plan identity refreshes the API and frontend app registrations in pull
# request plans, so it reads applications and service principals.
resource "azuread_app_role_assignment" "plan_graph" {
  app_role_id         = data.azuread_service_principal.msgraph.app_role_ids["Application.Read.All"]
  principal_object_id = azuread_service_principal.plan.object_id
  resource_object_id  = data.azuread_service_principal.msgraph.object_id
}
