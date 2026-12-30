using Microsoft.Azure.Functions.Worker.Builder;
using Microsoft.Extensions.Hosting;
using SurveyReporter.Api;

var builder = FunctionsApplication.CreateBuilder(args);

builder.ConfigureFunctionsWebApplication();

builder.Services.AddLamaPoll(builder.Configuration);
builder.Services.AddApiAuthentication(builder.Configuration);
builder.UseMiddleware<NoStoreMiddleware>();
builder.UseMiddleware<AuthorizationMiddleware>();
builder.UseMiddleware<LamaPollProblemMiddleware>();

builder.Build().Run();
