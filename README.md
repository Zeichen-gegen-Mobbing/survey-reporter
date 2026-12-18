# survey-reporter

Web app for **Social Visionaries** of *Zeichen gegen Mobbing* to evaluate class surveys from LamaPoll.

It turns survey results into a PDF class report ("Umfrageergebnisse") for the teacher and shows the bullying count for the Situationserfassung. Anonymity rules are applied automatically, and free-text answers are reviewed before export.

## Goals

- **Easy to use:** sign in with your work account and download the PDF. No setup or API key on the user's machine (Windows or Mac).
- **Privacy first:** survey data is not stored, nothing personal is logged, and processing happens in the EU.
- **Low cost:** runs on Azure Functions and a static website within the existing Azure grant.
- **Portable:** business logic is independent of Azure, so hosting can be replaced.

## Documentation

- [User stories](docs/user-stories.md): functional and non-functional requirements (MoSCoW).

## Workflow

1. User stories are discussed and agreed via pull request.
2. Agreed stories become GitHub issues, one per story ID (e.g. `FR-SV-11`).
3. Issues are implemented by coding agents and reviewed via pull request.
