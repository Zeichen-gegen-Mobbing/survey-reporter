# ADR-0007: Manage access for all Social Visionary apps in one place

**Date**: 2026-12-25
**Status**: proposed
**Deciders**: maintainer

## Context

Project coordination must be able to give all Social Visionaries access to all their apps (#13, #17). There are two apps, each with its own app role. The tenant has Entra ID Free, so a role can't be assigned to a group, only to each user ([docs](https://learn.microsoft.com/entra/identity/enterprise-apps/assign-user-or-group-access-portal)).

## Decision

App roles stay. Project coordination assigns the roles of both apps to each user by hand in the Entra admin center. An automation that assigns both can follow.

For this, an admin gives project coordination the built-in role Cloud Application Administrator, limited to the enterprise application of each app ([how](../../infra/README.md#let-project-coordination-assign-users)).

## Alternatives Considered

### Alternative 1: One group that each app checks
- **Pros**: one change per person for all apps
- **Cons**: "assignment required" must be turned off, so only the app's code would refuse people without access; both apps need code changes
- **Why not**: weaker protection and more work than two assignments per person

### Alternative 2: Assignments as code in OpenTofu
- **Pros**: reviewed and repeatable
- **Cons**: the names and IDs of all users would be in the state ([docs](https://registry.terraform.io/providers/hashicorp/azuread/latest/docs/resources/app_role_assignment#attributes-reference))
- **Why not**: personal data in the pipeline, and project coordination would need GitHub

### Alternative 3: Project coordination as owner of the enterprise applications
- **Pros**: no admin role
- **Cons**: OpenTofu manages the owners and removes others at the next apply. Ignoring that change doesn't help, because the provider still reads all owner IDs into the state. The admin center also makes the person an owner of the app registration ([docs](https://learn.microsoft.com/entra/identity/enterprise-apps/overview-assign-app-owners)).
- **Why not**: the limited role needs no change in `infra/` and keeps user IDs out of the state

### Alternative 4: Custom role that can only assign users, or Entra ID P1 groups
- **Pros**: least privilege, or one group for both roles
- **Cons**: both need paid Entra ID P1 licenses ([custom role](https://learn.microsoft.com/entra/identity/role-based-access-control/custom-enterprise-apps))
- **Why not**: only free tiers ([0001](0001-tech-stack.md))

## Consequences

### Positive
- No change to code or infrastructure; Entra ID and the API both keep checking access (NFR-34).

### Negative
- Two assignments per person, and two removals when someone leaves.
- The limited role allows more than assigning users: changing the enterprise application's settings, deleting it, and adding a credential to act as the application, with all permissions it has. So it is only assigned for applications without application permissions, Entra roles or Azure roles.

### Not verified
- Limiting this built-in role to one enterprise application with Entra ID Free. The docs allow enterprise applications as scope and built-in roles for free ([docs](https://learn.microsoft.com/entra/identity/role-based-access-control/custom-overview)), but don't show this combination.
