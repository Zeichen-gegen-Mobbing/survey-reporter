# Survey Evaluation App – User Stories

Web app that turns LamaPoll survey data (`zgm-v`) into class reports (PDF) and bullying counts for the Situationserfassung.

**IDs:** `FR-<persona>-<topic><no>` (topic = tens digit, e.g. FR-SV-11 = Social Visionary, topic 1, story 1).
**Priority (MoSCoW):** expressed in the story as **must** / **should** / **could**. Won't haves are listed separately.

## Personas

| Persona | Description |
| --- | --- |
| **Social Visionary (SV)** | Creates class reports and uses the bullying count. Not technical, Windows or Mac. |
| **Project coordination (PC)** | Owns the questionnaire and evaluation rules; changes them per school year. Not IT. |
| **Admin (AD)** | Runs the app: hosting, users, API key. |

Stakeholders (drive non-functional requirements): **Teacher** (receives the PDF), **Student** (data subject), **Data protection**.

## Functional requirements

### Social Visionary

| ID | Story |
| --- | --- |
| **0x Access** | |
| FR-SV-01 | As a Social Visionary, I **must** be able to sign in with my work account, so that I need no setup or API key. |
| **1x Overview & selection** | |
| FR-SV-11 | As a Social Visionary, I **must** be able to see all schools/classes with the number of finished responses, so that I know what can be evaluated. |
| FR-SV-12 | As a Social Visionary, I **should** be able to see all schools/classes with the number of unfinished responses, so that I know if something went wrong. |
| FR-SV-13 | As a Social Visionary, I **must** be able to select a school and class, so that I get the matching results. |
| FR-SV-14 | As a Social Visionary, I **should** be able to select a school and multiple classes, so that I can prepare a combined evaluation. |
| **2x Free-text review** | |
| FR-SV-21 | As a Social Visionary, I **must** be able to review and edit free-text answers before export, so that no names reach the teacher. |
| FR-SV-22 | As a Social Visionary, it could be nice to see possible names highlighted, so that I don't overlook them. |
| **3x Report** | |
| FR-SV-31 | As a Social Visionary, I **must** be able to download the report as PDF titled "Umfrageergebnisse (Schule, Klasse)", so that I can send it to the teacher. |
| FR-SV-32 | As a Social Visionary, I **must** be able to rely on anonymity rules being applied automatically (<5: no report, 5–9: percentages only/no free text, ≥10: full; questions with <5 answers hidden), so that I can't accidentally break them. |
| **4x Bullying analysis** | |
| FR-SV-41 | As a Social Visionary, I **must** be able to see the bullying count for the selected class, so that I can fill in the Situationserfassung. |
| FR-SV-42 | As a Social Visionary, I **should** be able to view the raw answers of possible bullying situations, so that I can spot cases that just missed one criterion. |

### Project coordination

| ID | Story |
| --- | --- |
| **0x Access** | |
| FR-PC-01 | As project coordination, I **must** be able to rely on all Social Visionaries having access to the tool. |

### Admin

| ID | Story |
| --- | --- |
| **0x Secrets** | |
| FR-AD-01 | As an admin, I **must** be able to rotate the LamaPoll API key without code changes. |
| **1x Operations** | |
| FR-AD-11 | As an admin, I **should** be able to deploy updates without user action. |

### Mixed

Stories that either project coordination or an admin may carry out (see [Responsibilities](#responsibilities)).

| ID | Story | Note |
| --- | --- | --- |
| **0x Evaluation rules** | | |
| FR-Mi-01 | As project coordination, I **must** be able to adjust bullying criteria, anonymity thresholds and excluded questions. | Done by an admin in code is probably easier, as it avoids configuration in the architecture. |
| **1x Access** | | |
| FR-Mi-11 | As project coordination (alternatively admin), I **must** be able to manage access for all Social Visionary apps in one place. | |
| **2x Survey** | | |
| FR-Mi-21 | As project coordination, I **must** be able to switch to the new school year's survey. | Done by an admin in code is probably easier, as it avoids configuration in the architecture. |

## Won't have (for now)

- Self-service for teachers or schools (they receive PDFs from Social Visionaries).
- PowerPoint export.
- Excel export of bullying counts.
- Storing survey data or report history in the app.
- Automatic name removal without human review.
- Saving PDFs to SharePoint (download is enough).

## Non-functional requirements

| ID | Requirement |
| --- | --- |
| **0x Performance** | |
| NFR-01 | PDF generation **must** take < 1 s. |
| **1x Portability** | |
| NFR-11 | Business logic (filtering, counting, anonymity, report) **must** be independent of Azure Functions / Key Vault, so hosting adapters can be replaced. |
| **2x Privacy** | |
| NFR-21 | Survey data **must not** be stored. |
| NFR-22 | Answers **must not** appear in logs. |
| NFR-23 | Processing **must** happen in the EU. |
| **3x Security** | |
| NFR-31 | The API key **must** be kept only in a secret store. |
| NFR-32 | The API key **must** never reach the client. |
| NFR-33 | The API key **could** belong to a read-only LamaPoll user. |
| NFR-34 | Access **must** be restricted to Social Visionaries. |
| **4x Usability** | |
| NFR-41 | The app **must** work in current browsers on Windows and macOS. |
| NFR-42 | The UI **must** be in German. |
| **5x Cost** | |
| NFR-51 | The app **must** run within the existing Azure grant (Functions + static website, no always-on hosting). |
| **6x Correctness** | |
| NFR-61 | Results **must** match the manual evaluation for reference classes. |

## Responsibilities

| Task | Responsible |
| --- | --- |
| Grant / remove access for Social Visionaries (FR-PC-01, FR-Mi-11) | TBD – Admin or Project coordination |
| Adjust evaluation rules (FR-Mi-01) | Project coordination or Admin |
| Switch to new school year's survey (FR-Mi-21) | Project coordination or Admin |
| Rotate API key (FR-AD-01) | Admin |

## Open questions

- No Entra ID P1: access via group membership check in the app (FR-Mi-11)?
