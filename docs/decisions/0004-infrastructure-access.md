# 0004: Infrastructure access and CI identities

- **Status:** proposed
- **Date:** 2026-12-22
- **Issue:** #21

## Context

The infrastructure is OpenTofu code in `infra/` and is applied by GitHub Actions. CI needs Azure access, and anyone who can push a branch can change what CI runs. The maintainer asked for least privilege.

## Accepted risks

These risks remain with the setup in [infra/](../../infra/README.md). They need to be accepted with this ADR.

### The plan identity can read the main state

The main state contains no LamaPoll key, but it does contain the Static Web App deployment token. Other keys in it can't be used: the function storage and the Log Analytics workspace accept only Entra ID. To plan, the plan identity reads the whole state. Whoever has the deployment token can deploy a different frontend, and anyone who can push a branch to this repository could read the state through a modified workflow in a pull request. Those people are trusted maintainers.

**Option to reduce it later:** create the Static Web App with `azapi_resource` instead of `azurerm_static_web_app`. azapi doesn't read the deployment token, so the token stays out of the state. The deployment (#15) then fetches it with `az staticwebapp secrets list`, using the apply identity.

### The apply identity can reach the API key

The apply identity has no role on the Key Vault's secrets, but as Contributor on the workload resource group it can reach the LamaPoll API key indirectly, for example by deploying Function App code that reads it. It could also create another identity in the resource group (e.g. a user-assigned managed identity with a `pull_request` federated credential) and grant it Key Vault Secrets User, which the role assignment condition allows for service principals. This is inherent to any identity that deploys the app. Only reviewed code on `main` runs as the apply identity (environment `production`, restricted to `main`).

**Optional hardening:** an Azure Policy that denies Key Vaults with `enableRbacAuthorization = false` stops anyone with Contributor from switching the vault to access policies and granting themselves access that way.
