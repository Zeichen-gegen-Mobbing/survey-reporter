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

## Infrastructure

Azure and Entra ID resources are defined as code with OpenTofu in [infra/](infra/) and deployed from GitHub Actions. [infra/README.md](infra/README.md) describes the one-time bootstrap, how to change the infrastructure, where the LamaPoll API key is set and how users are assigned.
