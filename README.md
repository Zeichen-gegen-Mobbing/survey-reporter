# Survey Reporter

Web app for **Social Visionaries** of *Zeichen gegen Mobbing* to evaluate class surveys from LamaPoll.

It turns survey results into a PDF class report ("Umfrageergebnisse") for the teacher and shows the bullying count for the Situationserfassung. Anonymity rules are applied automatically, and free-text answers are reviewed before export.

## Goals

- **Easy to use:** sign in with your work account and download the PDF. No setup or API key on the user's machine (Windows or Mac).
- **Privacy first:** survey data is not stored, nothing personal is logged, and processing happens in the EU.
- **Low cost:** runs on Azure Functions and a static website within the existing Azure grant.
- **Portable:** business logic is independent of Azure, so hosting can be replaced.

## Out of scope (for now)

- Self-service for teachers or schools (they receive PDFs from Social Visionaries).
- PowerPoint export.
- Excel export of bullying counts.
- Storing survey data or report history in the app.
- Automatic name removal without human review.
- Saving PDFs to SharePoint (download is enough).

## Workflow

- **Functional requirements** are tracked as GitHub issues, one per user story, labeled by persona and MoSCoW priority (`priority: must` / `should` / `could`).
- **Non-functional requirements** apply to every change and live in [docs/non-functional-requirements.md](docs/non-functional-requirements.md).
- Coding agents implement the issues following [AGENTS.md](AGENTS.md), and every change is reviewed via pull request.
- Development is test first. Commits follow [Conventional Commits](https://www.conventionalcommits.org/) and reference the issue, e.g. `feat(report): add PDF export (#12)`.

## Development

The repository has three parts:

| Folder | What | Stack |
| --- | --- | --- |
| `src/SurveyReporter.Core` | Business logic, no hosting dependencies (NFR-11) | C# / .NET 10 class library |
| `src/SurveyReporter.Api` | HTTP API on Azure Functions | Azure Functions 4.x, isolated worker |
| `web` | German web UI | React, TypeScript, Vite |

Tests live in `tests/` (.NET, TUnit), `web/src` and `web/scripts` (Vitest) and `web/e2e` (Playwright). Architecture decisions are in [docs/decisions](docs/decisions).

### Prerequisites

Install these once. The commands work in PowerShell on Windows and in the Terminal on macOS.

| Tool | Version | Windows | macOS |
| --- | --- | --- | --- |
| .NET SDK | 10 (see `global.json`) | `winget install Microsoft.DotNet.SDK.10` | `brew install --cask dotnet-sdk` |
| Node.js | 24 LTS (see `.node-version`) | `winget install OpenJS.NodeJS.LTS` | `brew install node@24` |
| pnpm | pinned in `package.json` | `corepack enable pnpm` | `corepack enable pnpm` |
| Azure Functions Core Tools | 4 | `winget install Microsoft.Azure.FunctionsCoreTools` | `brew tap azure/functions && brew install azure-functions-core-tools@4` |

If `corepack enable` fails with a permission error on Windows, run it once in an administrator terminal, or use `npm install --global corepack@latest` first.

Then install the dependencies in the repository root:

```sh
pnpm install
```

### Run locally

```sh
pnpm dev
```

This starts the API on <http://localhost:7071/api/hello> and the web app on <http://localhost:5173>. The web app proxies `/api` to the API. On the first run it creates `src/SurveyReporter.Api/local.settings.json` from `local.settings.sample.json`. That file is ignored by git: never commit secrets.

### Build and test

.NET (in the repository root):

```sh
dotnet format SurveyReporter.slnx --verify-no-changes   # format check
dotnet build SurveyReporter.slnx                         # build, analyzer warnings are errors
dotnet test --solution SurveyReporter.slnx               # unit tests, incl. NFR-11 check
```

Web (in `web/`):

```sh
pnpm lint            # ESLint
pnpm format:check    # Prettier (pnpm format fixes it)
pnpm test            # unit tests (Vitest)
pnpm build           # type check and production build
pnpm check:secrets   # NFR-32: no secret references in the build output (run after build)
pnpm test:e2e        # end-to-end tests in Chromium, Firefox and WebKit
```

Before the first end-to-end run, install the browsers with `pnpm exec playwright install`. The end-to-end tests build the web app and start the API and a preview server themselves. A running API (e.g. from `pnpm dev`) is reused.

### Change the API

The frontend client is generated from the OpenAPI description (see [ADR 0002](docs/decisions/0002-api-contract.md)):

1. Change the function in `src/SurveyReporter.Api` and `src/SurveyReporter.Api/openapi.json` together. The contract test fails if they don't match.
2. Run `pnpm generate:api` in `web/` and commit the generated `web/src/api/schema.d.ts`.

### Continuous integration

GitHub Actions ([.github/workflows/ci.yml](.github/workflows/ci.yml)) runs on every pull request and on `main`: format checks, lint, build, unit tests, the API client check, the NFR-11 and NFR-32 checks, and the end-to-end tests in Chromium, Firefox and WebKit (NFR-41).
