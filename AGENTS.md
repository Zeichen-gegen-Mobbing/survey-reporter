# Agent instructions

Web app for Social Visionaries to turn LamaPoll survey results into PDF class reports and bullying counts. See [README.md](README.md).

## Rules

- **Follow [docs/non-functional-requirements.md](docs/non-functional-requirements.md) in every change.** Mention affected NFR IDs in the pull request.
- Work on one GitHub issue per pull request and reference it (`Closes #<no>`).
- Keep business logic separate from Azure-specific code (NFR-11).
- **Never use real survey data, personal data or API keys** in code, tests, fixtures, logs or commits. Use synthetic data and placeholders (e.g. `[NAME]`, `[API_KEY]`).
- The UI is in German. Code, comments and docs are in English.
