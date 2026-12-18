# Non-functional requirements

These requirements apply to **every change**. Functional requirements are tracked as GitHub issues.

**IDs:** `NFR-<topic><no>` (topic = tens digit). New requirements get the next free number in their topic. Never reuse an ID.

| ID | Requirement | Check |
| --- | --- | --- |
| **0x Performance** | | |
| NFR-01 | PDF generation **must** take < 1 s. | Performance test on synthetic data |
| **1x Portability** | | |
| NFR-11 | Business logic (filtering, counting, anonymity, report) **must** be independent of Azure Functions / Key Vault, so hosting adapters can be replaced. | Test: core module has no Azure dependencies |
| **2x Privacy** | | |
| NFR-21 | Survey data **must not** be stored. | Review |
| NFR-22 | Answers **must not** appear in logs. | Review of logging calls |
| NFR-23 | Processing **must** happen in the EU. | Review (Azure region) |
| **3x Security** | | |
| NFR-31 | The API key **must** be kept only in a secret store. | GitHub secret scanning |
| NFR-32 | The API key **must** never reach the client. | Check of the frontend bundle |
| NFR-33 | The API key **could** belong to a read-only LamaPoll user. | – |
| NFR-34 | Access **must** be restricted to Social Visionaries. | Review |
| **4x Usability** | | |
| NFR-41 | The app **must** work in current browsers on Windows and macOS. | Manual test |
| NFR-42 | The UI **must** be in German. | Review |
| **5x Cost** | | |
| NFR-51 | The app **must** run within the existing Azure grant (Functions + static website, no always-on hosting). | Review |
| **6x Correctness** | | |
| NFR-61 | Results **must** match the manual evaluation for reference classes. | Reference tests (synthetic or anonymized data only) |
