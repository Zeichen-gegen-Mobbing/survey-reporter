# 0001: Tech stack

- **Status:** accepted
- **Date:** 2026-12-21
- **Issue:** #19
- **Updated:** 2026-12-22 in #20: Node.js 26 LTS instead of 24 (maintainer decision)
- **Updated:** 2026-12-24 in #2: build output scan for NFR-32 removed (maintainer decision)
- **Updated:** 2026-12-26 in #5: MUI X Data Grid for tables
- **Updated:** 2026-12-28 in #11: react-router for URLs (maintainer decision)
- **Updated:** 2026-12-30 in #9: pdfmake and MUI X Charts for the PDF report
- **Updated:** 2026-12-31 in #10: the API returns all classes at once (maintainer decision)
- **Updated:** 2027-01-01 in #57: authentication as decided in [0006](0006-sign-in-and-testing.md)
- **Updated:** 2027-01-01 in #56: Noto Emoji for emoji in the PDF report

## Context

The app turns LamaPoll survey results into PDF class reports and bullying counts for Social Visionaries. The stack must meet the [non-functional requirements](../non-functional-requirements.md), in particular:

- NFR-01: PDF generation < 1 s.
- NFR-11: business logic runs without any hosting dependency.
- NFR-21/22: survey data is not stored or logged.
- NFR-23: processing happens in the EU.
- NFR-31/32: the API key is kept only in a secret store and never reaches the client.
- NFR-34: access is restricted to Social Visionaries.
- NFR-41/42: current browsers on Windows and macOS, German UI.
- NFR-51: Azure Functions + Static Web App within the existing Azure grant.

Further constraints:

- **Free tiers only.** No paid plans such as Static Web Apps Standard. A few cents per month for storage and Key Vault operations are acceptable.
- **Entra ID Free.** The tenant has no Entra ID P1, so app access can't be granted to a group.
- **Small, mostly volunteer team** working with coding agents.

### Azure facts that shape the decision

Checked against Microsoft docs in December 2026:

- **Static Web Apps (SWA) Free can't link a Function App** ("bring your own functions"). That, custom authentication (single-tenant Entra ID) and role assignment via a function all require the Standard plan. SWA Free's preconfigured Entra ID provider lets *any* Microsoft account sign in. ([plans](https://learn.microsoft.com/en-us/azure/static-web-apps/plans), [bring your own functions](https://learn.microsoft.com/en-us/azure/static-web-apps/functions-bring-your-own), [custom authentication](https://learn.microsoft.com/en-us/azure/static-web-apps/authentication-custom))
- **SWA managed functions** (the built-in `api` folder) support neither managed identity nor Key Vault references, so the API key would have to sit in app settings, which conflicts with NFR-31. ([API support](https://learn.microsoft.com/en-us/azure/static-web-apps/apis-functions))
- **Linux Consumption** is retired for new apps (hard retirement on 30 Sep 2028). **Flex Consumption** is the recommended serverless plan:
  - Scales to zero, with a monthly free grant (250,000 executions, 100,000 GB-s).
  - Supports .NET isolated, managed identity, Key Vault references and CORS.
  - Available in many EU regions.
  - Requires a storage account. ([Flex Consumption](https://learn.microsoft.com/en-us/azure/azure-functions/flex-consumption-plan), [hosting plans](https://learn.microsoft.com/en-us/azure/azure-functions/functions-scale))
- **Easy Auth (App Service Authentication) on Flex Consumption** is not explicitly documented: the [Flex Consumption](https://learn.microsoft.com/en-us/azure/azure-functions/flex-consumption-plan) page doesn't mention it.
- **Assigning groups to an Entra application** requires Entra ID P1. Without it, users are assigned one by one. ([assign users and groups](https://learn.microsoft.com/en-us/entra/identity/enterprise-apps/assign-user-or-group-access-portal))

## Decision

| Topic | Choice |
| --- | --- |
| Hosting | **SWA Free** serves only the static frontend. A **standalone Function App on Flex Consumption** in an EU region serves the API. The frontend calls the API directly (CORS limited to the SWA origin). |
| Core and API language | **C# on .NET 10** (LTS) |
| Backend | **Azure Functions runtime 4.x, isolated worker model**, HTTP triggers. 4.x is the only supported runtime, and Flex Consumption supports .NET 10 isolated ([runtime versions](https://learn.microsoft.com/en-us/azure/azure-functions/functions-versions), [supported stacks](https://learn.microsoft.com/en-us/azure/azure-functions/flex-consumption-plan)). The LamaPoll API key is a Key Vault reference, read by the Function App's managed identity. |
| Core | **Separate class library** with no Azure or hosting packages (NFR-11). The Functions project references the core, never the other way round. |
| Authentication | **`@azure/msal-browser`** in the frontend gets an access token for the API (single-tenant app registrations). The API **validates the token in code** with ASP.NET Core `JwtBearer` and checks an app role and a scope. "Assignment required" is enabled on the API's enterprise application. Details in [0006](0006-sign-in-and-testing.md). |
| Frontend | **React + TypeScript, built with Vite** as a static site. German UI. |
| Tables | **MUI X Data Grid**, the free Community edition (MIT), with Material UI: sorting, filtering, row selection and German texts are built in ([docs](https://mui.com/x/react-data-grid/)). |
| Routing | **react-router** (MIT): every class has its own URL for direct links ([docs](https://reactrouter.com/start/declarative/routing)). |
| PDF | **pdfmake** (MIT) in the browser, with **MUI X Charts** (Community edition, MIT) as vector graphics (see below). |
| Unit tests | **TUnit** (.NET), **Vitest** + React Testing Library (frontend) |
| End-to-end tests | **Playwright** in Chromium, Firefox and WebKit (NFR-41) |
| .NET tooling | .NET SDK pinned via `global.json`, central package management, `dotnet format` with `.editorconfig`, analyzers with warnings as errors |
| Frontend tooling | **pnpm** (version pinned via `packageManager`), Node.js 26 LTS (pinned in `.node-version`), ESLint, Prettier |

### PDF generation

The API returns the results of all classes at once, with the anonymity rules of #10 applied to the reports. The browser lets the user edit the free text (#7) and creates the PDF. Edited free text therefore never leaves the browser, and no temporary files are written (NFR-21). Both libraries are loaded only when a report is created. The font is Red Hat Display from its Fontsource package (OFL-1.1), served by the app. pdfmake needs its WOFF files, because it fails to embed the WOFF2 ones. Emoji use the black-and-white Noto Emoji (Fontsource, OFL-1.1, about 570 kB, loaded only when a report is created). Its package is pinned to version 5, because version 6 has no WOFF files.

## Considered options

### Hosting

- **SWA Standard with a linked Function App and SWA authentication.** Simplest setup, but it is a paid plan, which the free-tiers-only constraint rules out.
- **SWA Free with managed functions.** No managed identity or Key Vault references (conflicts with NFR-31). Rejected.
- **Function App on Windows Consumption.** Free and mature, but labelled legacy, with Flex Consumption recommended for new apps. Kept as a fallback if Flex Consumption causes problems.
- **SWA Free + standalone Function App on Flex Consumption.** Chosen. Free, managed identity, EU regions, and the frontend and API stay independent (NFR-11).

### Language for core and API

- **C# / .NET.** Chosen.
  - Strict compiler, well suited to the counting and filtering logic.
  - NFR-11 is enforced by project references: the core project has no Azure packages.
  - Mature token validation (ASP.NET Core `JwtBearer`).
  - First-class Azure Functions support.
- **TypeScript throughout.**
  - One toolchain and types shared with the frontend.
  - The core could also run in the browser if server-side processing were too slow.
  - Rejected: processing on the server is preferred anyway, and C# fits the maintainers better.
- **Python.** Supported on Flex Consumption, but the frontend would still be TypeScript, with no advantage over C#. Rejected.

### Authentication

- **SWA built-in authentication.** Single-tenant restriction needs Standard. Rejected.
- **Easy Auth on the Function App.** Less code, but support on Flex Consumption is not explicitly documented. Rejected for now; it can replace the in-code validation later if it is confirmed.
- **MSAL in the frontend + token validation in the API.** Chosen. Works on every plan and is testable.

### Frontend

- **React + Vite.** Chosen. The largest pool of volunteers who know it.
- **Svelte, Vue, no framework.** Viable, but fewer volunteers know them.

### PDF

- **pdfmake in the browser.** Chosen. Selectable text, page breaks for long free text, and embedded SVG and fonts ([docs](https://pdfmake.github.io/docs/)).
- **A library on the server.** Edited free text would have to be sent back to the API.
- **The browser's print dialog.** No library, but every user would have to choose the right print settings.

### Package manager (frontend)

- **pnpm.** Chosen. Fast, strict dependency resolution, version pinned via `packageManager`. Node.js 25 and later no longer ship Corepack, so pnpm is installed with npm and switches to the pinned version itself.
- **npm.** Ships with Node, but resolution is less strict.

## Consequences

- **NFR-01 is open, tracked in #59:** with 40 synthetic questions, creating the PDF took 1.1-2.2 s in Edge, 2.4-4.1 s in Firefox and 3.2-6.4 s in WebKit (6 runs each on a busy developer machine). Loading from LamaPoll comes on top (5.5 s in one run by the maintainer).
- **Two toolchains:** contributors need the .NET SDK and Node.js with pnpm. The README must explain the setup on Windows and Linux.
- **API contract:** the frontend's types for the API are not shared automatically. Generate a TypeScript client from an OpenAPI description, or keep the few types in sync by hand (decide in #20).
- **#21 changes:**
  - The Function App is not linked to the Static Web App.
  - The infrastructure also needs two Entra app registrations (frontend and API), CORS for the SWA origin, and a Key Vault reference for the API key.
- **Access management (#13, #17):** with Entra ID Free, every Social Visionary must be assigned to the API's enterprise application individually. If the tenant gets Entra ID P1 later, assign a group instead.
- **No stored or logged survey data (NFR-21/22):**
  - Survey data and generated PDFs are processed in memory only. The storage account required by Flex Consumption holds only deployment packages and runtime state, never survey data, and no temporary files are written.
  - If Application Insights is used, request and response bodies are not logged, and log messages contain no LamaPoll answers. #21 configures this.
- **Cold start** of .NET on Flex Consumption is not documented. Measure it with the Hello World (#20/#21). NFR-01 covers PDF generation, but users will notice a slow first request.
- **NFR-11 check (#20):** a test asserts that the core assembly references no Azure or hosting assemblies.
- **NFR-32:** the frontend never receives the API key; this is checked in review. The build output scan added in #20 was removed in #2.
