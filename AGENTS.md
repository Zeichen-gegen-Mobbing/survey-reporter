# Agent instructions

Web app for Social Visionaries to turn LamaPoll survey results into PDF class reports and bullying counts. See [README.md](README.md).

## Workflow

1. Pick one GitHub issue and create a branch for it.
2. Work **test first**, in small steps. Each step is **Test → Commit → Change → Commit**:
   1. Write a failing test for the next piece of behavior and commit it (`test: …`).
   2. Implement the change until the test passes and commit it (`feat: …`, `fix: …`, …).
3. Before opening the pull request, run the **`nfr-reviewer`** subagent ([.claude/agents/nfr-reviewer.md](.claude/agents/nfr-reviewer.md)) on your changes and fix every violation it reports. Without subagent support, follow its checklist yourself.
4. Open the pull request using the template, reference the issue (`Closes #<no>`) and list the affected NFR IDs.

## Commits

- Use [Conventional Commits](https://www.conventionalcommits.org/) and reference the issue, e.g. `feat(report): add PDF export (#12)`.
- One logical change per commit. Commit right after each change instead of collecting several changes.

## Rules

- **Follow [docs/non-functional-requirements.md](docs/non-functional-requirements.md) in every change.**
- Keep business logic separate from hosting-specific code (NFR-11).
- **Never use real survey data, personal data or API keys** in code, tests, fixtures, logs or commits. Use synthetic data and placeholders (e.g. `[NAME]`, `[API_KEY]`).
- The UI is in German. Code, comments and docs are in English.
