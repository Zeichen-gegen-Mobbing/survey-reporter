# Non-functional requirements

These requirements apply to **every change**. Functional requirements are tracked as GitHub issues.

**IDs:** `NFR-<topic><no>` (topic = tens digit). New requirements get the next free number in their topic. Never reuse an ID.

**Check:** *Automated* checks run in CI; *planned* ones are created with the first code that touches the NFR. *Review* NFRs are listed in the pull request template and checked by the `code-reviewer` subagent and the human reviewer.

| ID | Requirement | Check |
| --- | --- | --- |
| **0x Performance** | | |
| NFR-01 | PDF generation **must** take < 1 s. | Automated (planned): performance test on synthetic data |
| **1x Portability** | | |
| NFR-11 | Business logic (filtering, counting, anonymity, report) **must** be independent of hosting (e.g. Azure Functions / Key Vault), so hosting can be changed. | Automated (planned): test that the core module has no hosting dependencies |
| **2x Privacy** | | |
| NFR-21 | Survey data **must not** be stored. | Review |
| NFR-22 | Answers **must not** appear in logs. | Review |
| NFR-23 | Processing **must** happen in the EU. | Review |
| **3x Security** | | |
| NFR-31 | The API key **must** be kept only in a secret store. | Automated: GitHub secret scanning and push protection (enabled). LamaPoll keys have no known pattern, so also Review |
| NFR-32 | The API key **must** never reach the client. | Review. ESLint allows only listed public `import.meta.env` values in the frontend |
| NFR-33 | The API key **could** belong to a read-only LamaPoll user. | One-time setup, no per-change check |
| NFR-34 | Access **must** be restricted to Social Visionaries. | Automated (planned): test that unauthenticated or unauthorized requests are rejected |
| **4x Usability** | | |
| NFR-41 | The app **must** work in current browsers on Windows and macOS. | Automated (planned): end-to-end browser tests in Chromium, Firefox and WebKit (Safari engine) |
| NFR-42 | The UI **must** be in German. | Review |
| **5x Cost** | | |
| NFR-51 | The app **must** run within the existing Azure grant (Functions + static website, no always-on hosting). | Review |
| **6x Correctness** | | |
| NFR-61 | Results **must** match the manual evaluation for reference classes. | Automated (planned): reference tests (synthetic or anonymized data only) |
