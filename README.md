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
| `src/web` | German web UI | React, TypeScript, Vite |

Tests live in `tests/` (.NET, TUnit), `src/web/src` and `src/web/scripts` (Vitest), `src/web/e2e` (Playwright) and `api-tests/` (Bruno collection for the HTTP API). `tools/SurveyReporter.OpenApi` generates the OpenAPI description. Architecture decisions are in [docs/decisions](docs/decisions).

### Prerequisites

Install these once. The commands work in PowerShell on Windows and in the Terminal on macOS.

| Tool | Version | Windows | macOS |
| --- | --- | --- | --- |
| .NET SDK | 10 (see `global.json`) | `winget install Microsoft.DotNet.SDK.10` | `brew install --cask dotnet-sdk` |
| fnm (Node.js version manager) | any | `winget install Schniz.fnm` | `brew install fnm` |
| Node.js | 26 LTS (see `.node-version`) | `fnm install` in the repository root | `fnm install` in the repository root |
| pnpm | pinned in `package.json` | `npm install --global pnpm` | `npm install --global pnpm` |
| Azure Functions Core Tools | 4 | `winget install Microsoft.Azure.FunctionsCoreTools` | `brew tap azure/functions && brew install azure-functions-core-tools@4` |

fnm reads `.node-version`. Set up your shell once so that fnm switches the Node.js version when you enter the folder (see the [fnm README](https://github.com/Schniz/fnm#shell-setup)), e.g. `fnm env --use-on-cd | Out-String | Invoke-Expression` in your PowerShell profile or `eval "$(fnm env --use-on-cd)"` in `~/.zshrc`. Without fnm, install Node.js 26 from <https://nodejs.org>.

Node.js 26 no longer ships Corepack, so install pnpm with npm. pnpm then switches to the version pinned in `package.json` by itself.

Install Azure Functions Core Tools with the official installers above (winget or the [MSI](https://github.com/Azure/azure-functions-core-tools/releases/tag/4.17.0) on Windows, Homebrew on macOS), or unzip the release zip for your platform from the [4.17.0 release](https://github.com/Azure/azure-functions-core-tools/releases/tag/4.17.0) and add the folder to your `PATH`. That is what CI does, including a SHA-256 check ([.github/actions/setup-func](.github/actions/setup-func/action.yml)). The npm package is not recommended: with npm 11 its install script doesn't download `func` reliably.

Then install the dependencies in the repository root:

```sh
pnpm install
```

### Run locally

```sh
pnpm dev
```

This starts the API on <http://localhost:7071/api>, the web app on <https://localhost:5173> and a local mock token issuer on <http://127.0.0.1:7072/mock-issuer> (`scripts/mock-issuer.mjs`). The mock stands in for Entra ID, so you need no tenant access: everyone is signed in as a synthetic test user ([decision 0006](docs/decisions/0006-sign-in-and-testing.md)). The web app proxies `/api` to the API and `/mock-issuer` to the mock issuer. It serves HTTPS with a generated certificate, because MSAL accepts only HTTPS sign-in addresses; accept the browser's certificate warning once. On the first run it creates `src/SurveyReporter.Api/local.settings.json` from `local.settings.sample.json`. That file is ignored by git: never commit secrets. The sample sets `LamaPoll__ApiKey` to the placeholder `[API_KEY]`, so <http://localhost:7071/api/health> answers 200; it answers 500 if the key is missing or empty. The `Auth__*` settings point the API to the mock issuer. The mock keeps its throwaway signing key in the system temp folder (`survey-reporter-mock-issuer`), so the API keeps accepting its tokens after a restart of the mock. If you delete that folder, restart the API too. If your `local.settings.json` is older than the sample, copy the missing settings or delete the file.

### Build and test

.NET (in the repository root):

```sh
dotnet format SurveyReporter.slnx --verify-no-changes   # format check
dotnet build SurveyReporter.slnx                         # build, analyzer warnings are errors
dotnet test --solution SurveyReporter.slnx               # unit tests, incl. NFR-11 and OpenAPI checks
```

API tests with [Bruno](https://www.usebruno.com/) (in the repository root, with the API and the mock issuer running, e.g. from `pnpm dev`, or `pnpm dev:issuer` and `pnpm dev:api`):

```sh
pnpm test:api        # runs the api-tests/ collection with the local environment
```

You can also open `api-tests/` in the Bruno app. The `local` environment points to <http://localhost:7071> and the mock issuer and holds no secrets. The requests get synthetic tokens from the mock issuer. Never add real keys to it. If a request ever needs a key, use a [Bruno secret variable](https://docs.usebruno.com/secrets-management/overview) (not saved in the collection) and pass it to the CLI with `--env-var`.

Web (in `src/web/`):

```sh
pnpm lint            # ESLint
pnpm format:check    # Prettier (pnpm format fixes it)
pnpm test            # unit tests (Vitest)
pnpm build           # type check and production build
pnpm check:secrets   # NFR-32: no secret references in the build output (run after build)
pnpm test:e2e        # end-to-end tests in Chromium, Firefox and WebKit
pnpm test:e2e:edge   # end-to-end test in Microsoft Edge (Edge must be installed)
```

`pnpm check:secrets` also fails if the value of the `NFR32_CANARY` environment variable appears in the build output. CI builds with that canary in every variable that could hold the API key. In CI (`CI` set), the scan fails if `NFR32_CANARY` is missing. ESLint only allows Vite's built-in values and `VITE_API_BASE_URL` from `import.meta.env` (allowlist in `src/web/eslint.config.js`), because Vite inlines every value the code reads into the bundle.

Before the first end-to-end run, install the browsers with `pnpm exec playwright install`. The end-to-end tests build the web app in `e2e` mode (sign-in settings from `src/web/.env.e2e`) and start the mock issuer, the API and a preview server themselves. A running API (e.g. from `pnpm dev`) is reused.

Playwright traces and reports contain the pages and API responses of the tests, and CI uploads the report as an artifact when a test fails. End-to-end tests must therefore use synthetic data only, never real survey data (NFR-22).

### Change the API

The frontend client is generated from the OpenAPI description (see [ADR 0002](docs/decisions/0002-api-contract.md)):

1. Change the function in `src/SurveyReporter.Api`. Declare every response with `[ProducesResponseType]`.
2. Run `pnpm generate:openapi` in the repository root. It writes `src/SurveyReporter.Api/openapi.json`; a .NET test fails if the file is outdated.
3. Run `pnpm generate:api` in `src/web/`. It writes `src/web/src/api/schema.d.ts`; CI fails if the file is outdated.
4. Commit all three changes.

### Continuous integration

GitHub Actions ([.github/workflows/ci.yml](.github/workflows/ci.yml)) runs on every pull request and on `main`:

- `dotnet`: format check, build, unit tests (incl. NFR-11 and the OpenAPI check).
- `web`: lint, format check, API client check, unit tests, build with an NFR-32 canary and the NFR-32 scan.
- `api`: Bruno API tests against the Functions host and the mock issuer.
- `e2e`: end-to-end tests in Chromium, Firefox and WebKit on Linux, WebKit on macOS and Edge on Windows (NFR-41).

### Dependency updates

Dependabot ([.github/dependabot.yml](.github/dependabot.yml)) checks NuGet, npm (pnpm), GitHub Actions, the .NET SDK in `global.json` and the OpenTofu providers in `infra/` and `infra/bootstrap/` weekly. It proposes a version only 7 days after its release (cooldown). Minor and patch updates come as one pull request per ecosystem, major updates as separate pull requests. Dependabot pull requests run CI and are reviewed like any other pull request.

The cooldown applies to version updates only. Security updates come without delay if "Dependabot security updates" is enabled in the repository settings. Dependabot has no security updates for the .NET SDK and OpenTofu.

pnpm also installs only versions released at least 7 days ago (`minimumReleaseAge` in [pnpm-workspace.yaml](pnpm-workspace.yaml)), including transitive dependencies and packages added by hand. `pnpm install --frozen-lockfile` fails if the lockfile contains a younger version.

## Infrastructure

Azure and Entra ID resources are defined as code with OpenTofu in [infra/](infra/) and deployed from GitHub Actions. [infra/README.md](infra/README.md) describes the one-time bootstrap, how to change the infrastructure, where the LamaPoll API key is set and how users are assigned.
