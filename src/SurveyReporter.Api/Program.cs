using Microsoft.Azure.Functions.Worker.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SurveyReporter.Api;
using SurveyReporter.Core;

var builder = FunctionsApplication.CreateBuilder(args);

builder.ConfigureFunctionsWebApplication();

builder.Services.AddOptions<LamaPollOptions>().Bind(builder.Configuration.GetSection(LamaPollOptions.SectionName));
builder.Services.AddApiAuthentication(builder.Configuration);
builder.UseMiddleware<AuthorizationMiddleware>();

builder.Build().Run();
