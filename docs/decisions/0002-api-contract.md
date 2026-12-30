# 0002: API contract

- **Status:** accepted
- **Date:** 2026-12-22
- **Issue:** #20
- **Updated:** 2026-12-28 in #11: query parameters in the custom generator (maintainer decision)

## Context

[0001](0001-tech-stack.md) uses a C# API and a TypeScript frontend, so the frontend's types for the API are not shared automatically. 0001 left open whether to generate a TypeScript client from an OpenAPI description or to keep the types in sync by hand, to be decided in #20.

In #20 the maintainer asked for a **TypeScript client generated from an OpenAPI description**, and for research into generating that description at build time instead of writing it by hand. In the review of #20 the maintainer decided that the API does not serve the description: it is only a committed file that the client is generated from.

Criteria for the generator:

- Maintained.
- Works with the Azure Functions isolated worker with ASP.NET Core integration on .NET 10.
- No Newtonsoft.Json.
- Little attribute burden.
- Verifiable in CI.

## Options

Researched in December 2026 against Microsoft Learn, GitHub and NuGet.

### Azure Functions OpenAPI extension

[Microsoft.Azure.Functions.Worker.Extensions.OpenApi](https://www.nuget.org/packages/Microsoft.Azure.Functions.Worker.Extensions.OpenApi) ([repository](https://github.com/Azure/azure-functions-openapi-extension)).

- Last stable release 1.6.0 (October 2025). Targets netstandard2.0, net6.0 and net7.0 only.
- Depends on `Microsoft.Azure.Core.NewtonsoftJson` and Newtonsoft.Json.
- Every function needs extension-specific attributes (`OpenApiOperation`, `OpenApiResponseWithBody`, …), which can drift from the code.
- Generates the document at run time and adds Swagger UI endpoints. Build-time generation needs a separate GitHub Action that starts the app.
- Known problems with the ASP.NET Core integration of the isolated worker ([#617](https://github.com/Azure/azure-functions-openapi-extension/issues/617), [#629](https://github.com/Azure/azure-functions-openapi-extension/issues/629)).
- **Fails** the criteria (Newtonsoft, no .NET 10 target, attribute burden).

### Microsoft.AspNetCore.OpenApi with build-time generation

[Microsoft.AspNetCore.OpenApi](https://learn.microsoft.com/aspnet/core/fundamentals/openapi/aspnetcore-openapi?view=aspnetcore-10.0) plus `Microsoft.Extensions.ApiDescription.Server`.

- Maintained by Microsoft, System.Text.Json based, OpenAPI 3.1 in .NET 10.
- Describes endpoints from ASP.NET Core's ApiExplorer (minimal APIs and controllers). Build-time generation "functions by launching the app's entrypoint with a mock server implementation" (Microsoft Learn).
- Azure Functions are not ASP.NET Core endpoints. Tried on the API project (with the .NET 9 packages): the build-time step starts the Functions worker, which fails without a Functions host (`Configuration is missing the 'HostEndpoint' information`, and with a dummy endpoint a gRPC connection error). Even with a host, the functions would not appear in ApiExplorer.
- **Fails** the criteria (doesn't work with Functions).

### NSwag or Swashbuckle CLI

- Both generate from ASP.NET Core ApiExplorer as well, so they have the same problem as Microsoft.AspNetCore.OpenApi.
- The Functions-specific [AzureExtensions.Swashbuckle](https://www.nuget.org/packages/AzureExtensions.Swashbuckle) (5.0.5) depends on `Swashbuckle.AspNetCore.Newtonsoft` and needs its own attributes.
- **Fails** the criteria.

### Small custom generator

A console tool (`tools/SurveyReporter.OpenApi`) reads the function metadata by reflection and builds the document:

- Routes and methods from `[HttpTrigger]`, which the Functions runtime itself uses, so they can't drift.
- Responses from the standard ASP.NET Core `[ProducesResponseType]`, summaries from the `/// <summary>` doc comment of the function. The only attribute burden is `[ProducesResponseType]`. The generator fails if a function has no `[ProducesResponseType]` or no summary, or if the XML documentation file is missing. Types derived from ASP.NET Core's `ProblemDetails` get the media type `application/problem+json`.
- Schemas from [`JsonSchemaExporter`](https://learn.microsoft.com/dotnet/standard/serialization/system-text-json/extract-schema) with the web serializer defaults (`JsonSerializerOptions.Web`), which the ASP.NET Core integration uses for responses. Property names, types, nullability and `required` match the serializer.
- Only the .NET base library and the packages the API already uses. No Newtonsoft.
- About 200 lines of code that we maintain ourselves, with unit tests. Response types must be declared with `[ProducesResponseType]`; the generator can't infer them from `IActionResult`. Path parameters are typed from the route constraints `int`, `long`, `bool` and `guid`, and are strings otherwise. Query parameters come from the type of the function parameter named `query`, to which the Functions worker binds the query string, so a query parameter can't itself be named `query`. A property with a default value is optional. Request bodies are not supported yet and are added when the first endpoint needs them.

### Hand-written description with a strict contract test

- **Meets the criteria** as well: no packages, no attributes, and a contract test in CI can compare it with the functions.
- The same information is written twice, once in C# and once in OpenAPI syntax, and the contract test has to compare routes, methods and schemas again. It only finds drift that it explicitly compares.

## Decision

**Generate the description with the small custom generator.** The generator and the hand-written file both meet the criteria. The maintainer asked to prefer build-time generation if possible, and with the generator the description is derived from the code instead of written a second time.

How it works:

- **Generate:** `pnpm generate:openapi` writes [`src/SurveyReporter.Api/openapi.json`](../../src/SurveyReporter.Api/openapi.json). The file is committed. The API does not serve it.
- **Check (.NET):** the file is never edited by hand. When the API changes, `pnpm generate:openapi` rewrites it (see "To change the API" below). A test fails only if the committed file is outdated, i.e. the API was changed without regenerating the file. Further tests cover the generator and check that all `$ref`s resolve.
- **Frontend:** [openapi-typescript](https://openapi-ts.dev/) generates `src/web/src/api/schema.d.ts` from the file (`pnpm generate:api`), and [openapi-fetch](https://openapi-ts.dev/openapi-fetch/) is the typed client. The generated file is committed.
- **Check (web):** CI regenerates the client and fails if the result differs from the committed file.

To change the API:

1. Change the function and its `[ProducesResponseType]` attributes.
2. Run `pnpm generate:openapi`, then `pnpm generate:api` in `src/web/`.
3. Commit all three files.

## Consequences

- API changes touch three files: the C# code, `openapi.json` and the generated `schema.d.ts`. CI fails if one is outdated.
- If Azure Functions or ASP.NET Core gain build-time OpenAPI support for Functions later, the custom generator can be replaced without changing the frontend.
- If the generator becomes too complicated to keep up with the real API (for example request bodies or authentication), we switch to a hand-written description with a strict contract test instead of extending it.
