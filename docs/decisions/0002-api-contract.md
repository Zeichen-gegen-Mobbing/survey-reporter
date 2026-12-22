# 0002: API contract

- **Status:** proposed
- **Date:** 2026-12-21
- **Issue:** #20

## Context

[0001](0001-tech-stack.md) uses a C# API and a TypeScript frontend, so the frontend's types for the API are not shared automatically. 0001 left open whether to generate a TypeScript client from an OpenAPI description or to keep the types in sync by hand, to be decided in #20.

## Proposal

In #20 the maintainer asked for a **TypeScript client generated from an OpenAPI description** that the API exposes. This ADR proposes how the description is produced and checked. It awaits the maintainer's decision.

How it works:

- **Contract file:** [`src/SurveyReporter.Api/openapi.json`](../../src/SurveyReporter.Api/openapi.json) (OpenAPI 3.1) describes every HTTP endpoint. It is embedded in the API and served at `GET /api/openapi.json`.
- **API side:** a contract test (`tests/SurveyReporter.Api.Tests/OpenApiContractTests.cs`) fails if the HTTP functions and the description drift apart: every function route and method must be described, every described operation must exist, and every schema must match the properties of the C# type with the same name.
- **Frontend side:** [openapi-typescript](https://openapi-ts.dev/) generates `web/src/api/schema.d.ts` from the contract file (`pnpm generate:api`), and [openapi-fetch](https://openapi-ts.dev/openapi-fetch/) is the typed client. The generated file is committed.
- **CI** regenerates the client and fails if the result differs from the committed file.

To change the API: edit the C# code and `openapi.json` together (the contract test enforces this), then run `pnpm generate:api` and commit the result.

## Considered options

- **Keep the types in sync by hand.** Fewest tools, but drift is only caught by end-to-end tests. Not chosen by the maintainer.
- **Generate the description from the C# code** (e.g. [Azure Functions OpenAPI extension](https://github.com/Azure/azure-functions-openapi-extension)). The extension needs hand-written attributes on every function, which can drift from the code just like a hand-written file, and it brings Newtonsoft.Json and extra Swagger UI endpoints. Not proposed. It can replace the hand-written file later without changing the frontend.
- **Hand-written contract file with a contract test.** Proposed. No extra packages in the API, and drift is caught on both sides.

## Consequences

- API changes touch three files: the C# code, `openapi.json` and the generated `schema.d.ts`.
- The contract test checks routes, methods and property names, not property types or status codes. Review those in pull requests.
