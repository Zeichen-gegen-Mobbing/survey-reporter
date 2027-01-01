using Microsoft.Azure.Functions.Worker.Builder;
using Microsoft.Extensions.Hosting;
using SurveyReporter.Api;

var builder = FunctionsApplication.CreateBuilder(args);

builder.ConfigureFunctionsWebApplication();

builder.Services.AddSurvey(builder.Configuration);
builder.Services.AddApiAuthentication(builder.Configuration);
builder.UseMiddleware<NoStoreMiddleware>();
builder.UseMiddleware<AuthorizationMiddleware>();
builder.UseMiddleware<SurveyProviderProblemMiddleware>();

builder.Build().Run();
