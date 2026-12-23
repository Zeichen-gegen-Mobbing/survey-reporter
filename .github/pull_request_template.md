## What

Closes #  <!-- or "Refs #" if the pull request solves only part of the issue -->

Affected NFRs:

## Checklist

- [ ] `code-reviewer`, `nfr-reviewer` and `security-review` run, no open findings
- [ ] No real survey data, personal data or secrets (code, tests, logs, screenshots)

NFRs without automated checks (see `docs/non-functional-requirements.md`):

- [ ] NFR-21: survey data is not stored
- [ ] NFR-22: no answers in logs
- [ ] NFR-23: processing stays in the EU
- [ ] NFR-31: API key only in the secret store
- [ ] NFR-42: UI is in German
- [ ] NFR-51: no always-on or costly Azure resources
