using Microsoft.Azure.Functions.Worker.Builder;
using Microsoft.Extensions.Hosting;
using SurveyReporter.Api;

var builder = FunctionsApplication.CreateBuilder(args);

builder.ConfigureFunctionsWebApplication();

builder.Services.AddApiHealthChecks(builder.Configuration);
builder.Services.AddApiAuthentication(builder.Configuration);
builder.UseMiddleware<AuthorizationMiddleware>();

builder.Build().Run();
