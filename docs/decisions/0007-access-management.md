# ADR-0007: Manage access for all Social Visionary apps in one place

**Date**: 2026-12-25
**Status**: proposed
**Deciders**: maintainer

## Context

Project coordination must be able to give all Social Visionaries access to all their apps (#13, #17). There are two apps, each with its own app role. The tenant has Entra ID Free, so a role can't be assigned to a group, only to each user ([docs](https://learn.microsoft.com/entra/identity/enterprise-apps/assign-user-or-group-access-portal)).

## Decision

App roles stay. Project coordination assigns the roles of both apps to each user by hand in the Entra admin center. An automation that assigns both can follow.

For this, an admin makes project coordination an owner of the enterprise application of each app ([how](../../infra/README.md#let-project-coordination-assign-users)). OpenTofu sets the owners when it creates the API's app and leaves them alone afterwards.

## Alternatives Considered

### Alternative 1: One group that each app checks
- **Pros**: one change per person for all apps
- **Cons**: "assignment required" must be turned off, so only the app's code would refuse people without access; both apps need code changes
- **Why not**: weaker protection and more work than two assignments per person

### Alternative 2: Assignments as code in OpenTofu
- **Pros**: reviewed and repeatable
- **Cons**: the names and IDs of all users would be in the state ([docs](https://registry.terraform.io/providers/hashicorp/azuread/latest/docs/resources/app_role_assignment#attributes-reference))
- **Why not**: personal data in the pipeline, and project coordination would need GitHub

### Alternative 3: Project coordination as owner in OpenTofu
- **Pros**: the code is the single point of truth for the owners, and an apply removes everyone else
- **Cons**: the deploy identity would need more permissions: at least reading the whole directory, possibly changing all applications. The permission tables ([app registration](https://learn.microsoft.com/graph/api/application-post-owners#permissions), [enterprise application](https://learn.microsoft.com/graph/api/serviceprincipal-post-owners#permissions)) and a note on the first page contradict each other, and it isn't tested. The user IDs would also have to be in the pipeline.
- **Why not**: more permissions and personal data in the pipeline for a change that is rarely needed

### Alternative 4: Entra ID P1 (role for a single application, or groups)
- **Pros**: least privilege, or one group for both roles
- **Cons**: paid licenses ([role](https://learn.microsoft.com/entra/identity/role-based-access-control/custom-enterprise-apps), [groups](https://learn.microsoft.com/entra/identity/enterprise-apps/assign-user-or-group-access-portal))
- **Why not**: only free tiers ([0001](0001-tech-stack.md))

## Consequences

### Positive
- No admin role and no license needed. Entra ID and the API both keep checking access (NFR-34).

### Negative
- Two assignments per person, and two removals when someone leaves.
- The owners aren't in the code, but their user IDs are in the private state.
- Owners can do more than assign users, up to acting as the application. So project coordination only becomes owner of applications without permissions of their own.
