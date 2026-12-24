# 0005: Staging environments for pull requests

- **Status:** proposed
- **Date:** 2026-12-23
- **Issue:** #24

## Context

Deployments can only be tested on `main`, because `production` is the only environment ([0004](0004-infrastructure-access.md)). #24 asks for deployments from pull requests. These run **unreviewed code**, so staging must never hold real survey data, the production LamaPoll key or any access to production.

Verified constraints:
- Flex Consumption has no deployment slots, so a second API version needs a second Function App ([docs](https://learn.microsoft.com/azure/azure-functions/flex-consumption-plan#considerations)).
- Static Web Apps Free allows 3 preview environments per app and 10 apps per subscription ([quotas](https://learn.microsoft.com/azure/static-web-apps/quotas)), and preview URLs are public ([limitations](https://learn.microsoft.com/azure/static-web-apps/review-publish-pull-requests#limitations)).

## Options

| | A: Ephemeral environment per pull request | B: Standing `stg` environment | C: Static Web App previews |
| --- | --- | --- | --- |
| What | CI creates a full environment per pull request and destroys it on close | One permanent copy of production; each pull request deploys over it | A frontend URL per pull request; the API comes from A or B |
| Parallel | Yes | One pull request at a time | Up to 3 frontends |
| Cost (NFR-51) | Scales to zero, but one Static Web App, Function App and log workspace per open pull request | One more idle set of resources | No extra resources |
| Security | CI needs a tenant-wide right to create app registrations; leftover resources need a destroy job and a sweep | Fixed app registrations, created outside CI | A Static Web App has one deployment token ([az staticwebapp secrets](https://learn.microsoft.com/cli/azure/staticwebapp/secrets)), so on the production app, pull request jobs would likely deploy with the token that also deploys production. C therefore fits only a staging Static Web App |
| Effort | High: per-pull-request naming, state, destroy, sweep, tester assignment per pull request | Medium: staging identity, resource group and state container in the bootstrap; staging jobs in `infra.yml` | Low on top of B |

All options need a separate staging identity whose only federated credential is for `environment:staging`, with roles only on a staging resource group and a `tfstate-stg` container. They also need a GitHub environment `staging` and a change to the production role assignment condition, so production can't grant roles to staging principals.

## Proposal

Proposal (not decided): **option B**.
- Every deployment waits for a maintainer's approval (required reviewers on `staging`).
- Staging jobs use only the `pull_request` trigger, never `pull_request_target` or `workflow_run`, and the approver checks the run's head SHA.
- Staging gets no production LamaPoll key: either no key, or a separate key limited to synthetic surveys, if LamaPoll offers one (open question 2).
- A staging frontend could obtain a production token from a maintainer who signs in there. This needs either an `azp` check in the production API (open in #2) or staging testers without a production role.
- Option C on a staging Static Web App later, if parallel frontend reviews are needed.

Still to work out: the exact role assignment conditions and how to remove resources created outside the staging state. That includes how to stop one approved run from leaving lasting access behind: managed identities it creates, role or Key Vault access-policy grants, and the staging deployment token, which has to be rotated from outside the pull request's workflow.

## Open questions

1. Which option: A, B, B + C?
2. LamaPoll in staging: no key, a separate test key, or a stub? (Not verified: whether LamaPoll offers a test user with only test surveys.)
3. Who approves staging deployments, given that agents open most pull requests for the maintainer?
4. Deploy every pull request automatically after approval, or only on request?
5. Should merges to `main` also redeploy `main` to `stg`?
