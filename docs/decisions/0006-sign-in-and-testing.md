# 0006: Sign-in, token validation and how to test them without Entra ID

- **Status:** proposed
- **Date:** 2026-12-24
- **Issue:** #2
- **Updates:** [0001](0001-tech-stack.md) (authentication row) if accepted

## Context

[Decision 0001](0001-tech-stack.md) chose MSAL React in the frontend and token validation in the API with Microsoft.Identity.Web plus an app role check, with "assignment required" on the API's enterprise application. [`infra/entra.tf`](../../infra/entra.tf) defines the API app registration (scope `access_as_user`, app role `SocialVisionary`) and the frontend SPA registration.

Constraints for #2:

- **NFR-34:** only Social Visionaries may use the API. Tests must show that unauthenticated or unauthorized requests are rejected.
- **No Entra ID in CI and for most contributors:** CI has no test tenant and no test users, and contributors should run the app without tenant access. Real tokens, tenant IDs or user data must never be in the repository.
- **NFR-41:** sign-in must work in Chromium, Firefox and WebKit, tested end to end.
- **NFR-31/32:** no secret reaches the client; the frontend gets only public settings.
- Maintainer's decisions in #2: `/api/hello` is removed; an anonymous `/api/health` answers 200 if the API is healthy and 500 if not (first: the LamaPoll API key is readable; in the review of #35: also the authorization and other things that can go wrong), and never returns the key; the deploy smoke test uses it. The test strategy was left to the implementer to propose (this record).

## Proposal

Everything below is proposed by the implementer; none of it is decided yet.

### API

| Topic | Proposal |
| --- | --- |
| Validation | `Microsoft.AspNetCore.Authentication.JwtBearer` (not Microsoft.Identity.Web): authority `https://login.microsoftonline.com/<tenant>/v2.0`, audience = API client ID, issuer from the metadata, lifetime, RS256 signature, `MapInboundClaims = false`. |
| Authorization | A Functions worker middleware runs before every HTTP function. It requires the `SocialVisionary` role and the `access_as_user` scope. 401 without a valid token, 403 without role or scope. |
| Secure by default | Only functions marked with `[AllowAnonymous]` (now only `Health`) run without a token; a new function is protected without extra code. A unit test fixes that list. |
| Configuration | `AuthOptions` (section `Auth`) via `IOptions`: app settings `Auth__Authority` and `Auth__Audience` (public values) set by OpenTofu. They are validated on startup: the host doesn't start if one is missing, and the error names only the missing settings. `Auth__MetadataAddress` exists only for the local mock issuer; an OpenTofu test makes sure Azure never sets it. |
| Health | Anonymous `GET /api/health` (maintainer's decision) runs the health checks that each service registers: `AddLamaPoll` checks that `LamaPollOptions` are valid (API key set and no unresolved Key Vault reference, base URL and survey name set), `AddApiAuthentication` that the issuer's metadata with signing keys can be read (cached). Missing auth settings stop the host from starting. 200 if healthy, otherwise 500, no body; the deploy smoke test uses it. |
| Access check | No separate endpoint (maintainer's decision in #3). After sign-in the frontend loads `GET /api/classes`. A 403 means that the user has no access; a 401 shows the message for a failed sign-in. |

Why JwtBearer instead of Microsoft.Identity.Web:

- Microsoft.Identity.Web's issuer validation is built for Entra ID's issuer formats and instance discovery, so it can't validate tokens of a local test issuer. With JwtBearer, local runs, CI and production run the same validation code; only the configuration differs.
- Its Azure Functions helpers target the in-process model. With JwtBearer in the isolated worker, `HttpContext.AuthenticateAsync` works as shown by the API tests against the Functions host (Bruno).
- Single tenant needs only one exact issuer, which JwtBearer validates from the metadata.

Trade-off: Microsoft.Identity.Web would add Entra-specific checks out of the box (e.g. multi-tenant issuer validation, token decryption, Graph helpers), which this app doesn't need now.

Calling client: the API doesn't check which client app requested the token (`azp`). Other frontends may call the API for a signed-in Social Visionary (maintainer's decision in the review of #35); role and scope decide.

### Frontend

| Topic | Proposal |
| --- | --- |
| Library | `@azure/msal-browser` behind a small `Auth` interface (`src/web/src/auth/`), instead of MSAL React. Components depend on the interface, so unit tests use a fake, and the MSAL adapter is tested with a fake MSAL client. MSAL React would add React context and hooks but not change what is tested. The interface also keeps the app open to switching to another identity provider later, which the maintainer considers fine (review of #35); only the adapter would change. |
| Flow | Redirect, not popup: popups are often blocked, especially in Safari. Tokens stay in MSAL's default session storage (cleared when the tab closes). |
| Users without access | Not assigned (Entra ID refuses the token, AADSTS50105) or no role (API 403): "Dein Konto [account] ist nicht für die Umfrageauswertung freigeschaltet. Wende dich an die IT, um freigeschaltet zu werden." with the signed-in account (without it if Entra ID refused the sign-in) and a sign-out button. Other failures have their own messages: "Die Anmeldung hat nicht geklappt. Versuche es später noch einmal." (sign-in error or 401) and "Die Umfrageauswertung ist gerade nicht erreichbar. Versuche es später noch einmal." (any other answer or a network error). If LamaPoll is the cause, the message says so. All texts use "Du" (maintainer's review). Whether Entra ID redirects AADSTS50105 back to the app or shows it on its own page is not verified; the app handles both. |
| Build-time settings | `VITE_AUTH_AUTHORITY`, `VITE_AUTH_CLIENT_ID`, `VITE_AUTH_API_SCOPE` (all public, in the ESLint allowlist). The deploy builds them from the OpenTofu outputs `web_client_id` and `api_scope` and the existing `AZURE_TENANT_ID` secret (a job output containing the tenant ID would be dropped by GitHub as it matches a secret). `vite build` fails without them (maintainer's decision in #35); CI builds with synthetic placeholders. |

### Testing without Entra ID

Unit tests need no issuer at all. Only the tests that run the real Functions host or the real MSAL redirect use a local mock issuer, because they need real OpenID Connect endpoints.

`scripts/mock-issuer.mjs` is a small OpenID Connect issuer for local runs and tests only (Node.js, no dependencies, never deployed):

- Listens on `127.0.0.1:7072`. Generates a throwaway RSA key on the first start and keeps it in the system temp folder (`survey-reporter-mock-issuer`, outside the repository; delete it for a new key and restart the API), so a running API keeps trusting the mock after a restart (JwtBearer refreshes keys at most every 5 minutes).
- Serves metadata, keys, an authorize endpoint (signs in without a password, PKCE checked), a token endpoint (authorization code and refresh token) and a logout endpoint. Redirects only to the redirect URI of the local dev server (`https://localhost:5173/`), from a fixed allowlist.
- Synthetic personas: `social-visionary` (role), `no-role`, `unassigned` (refuses the token like AADSTS50105). Tests choose them with a `persona` query parameter.
- `/test-token` returns a token directly for API tests, with optional `client_id`, `audience` and `scope` to test rejections.

How each test level works:

| Level | How |
| --- | --- |
| .NET unit and integration tests | No mock issuer and no network. Integration tests (`tests/*/Integration`) create an RSA key, sign tokens in memory and hand key and issuer to the real JwtBearer handler as a fixed configuration. They cover missing, malformed, expired, foreign and unsigned tokens, wrong audience, issuer, role and scope, tokens from any client being accepted, and the startup failure without settings. Unit tests (`tests/*/Unit`) cover single rules. |
| API tests (Bruno) | Get tokens from `/test-token` in a pre-request script and call the real Functions host, whose `local.settings.json` points `Auth__*` to the mock. CI starts the mock next to the API. |
| Frontend unit tests (Vitest) | No mock issuer and no network: a fake `Auth` and a fake MSAL client. |
| End-to-end (Playwright) | The real MSAL library signs in through the mock in Chromium, Firefox, WebKit and Edge. MSAL accepts only HTTPS authorities, so the Vite dev server serves HTTPS with a generated certificate (`@vitejs/plugin-basic-ssl`) and proxies `/mock-issuer` to the mock (same origin). The tests run against the same dev server and `.env.development` as local development, so there is only one local path; the production bundle is built in CI but not driven by e2e tests. Playwright ignores the certificate error. |
| Local development | `pnpm dev` starts the mock with the API and the web app; `.env.development` points MSAL to it. The browser shows a certificate warning once for `https://localhost:5173`. |

The mock's issuer is `https://localhost/mock-issuer` (no port) so that the API and both servers agree on it; MSAL trusts it through `VITE_AUTH_KNOWN_AUTHORITIES=localhost:<port>,localhost`, which only the local `.env` files set.

### Considered options for testing

- **Test signing key trusted by the API in dev/test configuration** (e.g. a symmetric key in settings). Simple, but adds a second validation path to production code that a wrong app setting could enable. Rejected in favour of the mock issuer, which uses the production path.
- **Mock MSAL in the browser** (e.g. an e2e-only `Auth` implementation, or intercepting `login.microsoftonline.com` with Playwright). Doesn't test the real MSAL redirect flow, or needs test code in the bundle. Rejected.
- **Real Entra ID test tenant with test users in CI.** Highest fidelity, but needs a tenant, user credentials as CI secrets and MFA exceptions. Not available; could be added later as a separate, manually triggered smoke test.
- **Mock issuer (chosen proposal).** Same code paths as production for the API and MSAL, no secrets, works offline. Costs: one more local process, HTTPS on the local servers with a generated certificate, a mock to maintain.

## Consequences

- **Not tested automatically:** the real Entra ID flow (tenant authority, consent, AADSTS50105 page, token contents of Entra ID such as `roles` and `scp` in v2 tokens). Test it by hand after the deploy with an assigned and an unassigned account.
- MSAL runs in Entra ID mode against the mock (the mock returns `client_info` like Entra ID); differences to Entra ID can still exist.
- Contributors with an existing `src/SurveyReporter.Api/local.settings.json` must add the new `Auth__*` and `LamaPoll__*` settings (API key, base URL, survey name) or delete the file.
- `pnpm dev` now serves `https://localhost:5173`.
- **NFR-32 scan:** removed together with its canary (maintainer's review of #35). The ESLint allowlist for `import.meta.env` stays.
- **OpenAPI:** protected operations declare a bearer security requirement; only `/health` has none.
