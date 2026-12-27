# Entra ID (single tenant) app registrations. The API validates tokens in
# code and checks the SocialVisionary app role (see decision 0001).
# "Assignment required" means only users assigned to the API get a token
# (NFR-34). With Entra ID Free, users are assigned one by one, not via
# groups. Assignment is a manual step, see infra/README.md.
#
# User-facing texts are German (NFR-42).

data "azuread_client_config" "current" {}

locals {
  app_owners = [data.azuread_client_config.current.object_id]
}

resource "random_uuid" "api_scope_id" {}

resource "random_uuid" "social_visionary_role_id" {}

resource "azuread_application" "api" {
  display_name            = "Survey Reporter API (${var.environment}${local.name_suffix})"
  sign_in_audience        = "AzureADMyOrg"
  owners                  = local.app_owners
  prevent_duplicate_names = true

  api {
    requested_access_token_version = 2

    oauth2_permission_scope {
      id                         = random_uuid.api_scope_id.result
      value                      = "access_as_user"
      type                       = "User"
      enabled                    = true
      admin_consent_display_name = "Survey Reporter verwenden"
      admin_consent_description  = "Erlaubt der Survey-Reporter-Weboberfläche, im Namen der angemeldeten Person die API aufzurufen."
      user_consent_display_name  = "Survey Reporter verwenden"
      user_consent_description   = "Erlaubt der Survey-Reporter-Weboberfläche, in deinem Namen die API aufzurufen."
    }
  }

  app_role {
    id                   = random_uuid.social_visionary_role_id.result
    value                = "SocialVisionary"
    display_name         = "Social Visionary"
    description          = "Darf Umfrageergebnisse aus LamaPoll abrufen und Klassenberichte erstellen."
    allowed_member_types = ["User"]
    enabled              = true
  }

  lifecycle {
    # - identifier_uris: managed by azuread_application_identifier_uri.api, which needs the client ID.
    # - owners: project coordination is added by hand, see infra/README.md.
    ignore_changes = [identifier_uris, owners]
  }
}

resource "azuread_application_identifier_uri" "api" {
  application_id = azuread_application.api.id
  identifier_uri = "api://${azuread_application.api.client_id}"
}

resource "azuread_service_principal" "api" {
  client_id                    = azuread_application.api.client_id
  app_role_assignment_required = true
  owners                       = local.app_owners

  lifecycle {
    # Project coordination is added by hand, see infra/README.md.
    ignore_changes = [owners]
  }
}

resource "azuread_application" "web" {
  display_name            = "Survey Reporter (${var.environment}${local.name_suffix})"
  sign_in_audience        = "AzureADMyOrg"
  owners                  = local.app_owners
  prevent_duplicate_names = true

  single_page_application {
    redirect_uris = ["https://${azurerm_static_web_app.this.default_host_name}/"]
  }

  required_resource_access {
    resource_app_id = azuread_application.api.client_id

    resource_access {
      id   = random_uuid.api_scope_id.result
      type = "Scope"
    }
  }
}

resource "azuread_service_principal" "web" {
  client_id = azuread_application.web.client_id
  owners    = local.app_owners
}

# Users aren't asked to consent: the frontend is trusted by the API.
resource "azuread_application_pre_authorized" "web" {
  application_id       = azuread_application.api.id
  authorized_client_id = azuread_application.web.client_id
  permission_ids       = [random_uuid.api_scope_id.result]
}
