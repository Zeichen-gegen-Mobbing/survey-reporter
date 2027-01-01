using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SurveyReporter.Core;
using SurveyReporter.Core.Bullying;
using SurveyReporter.Core.LamaPoll;
using SurveyReporter.Core.Reports;

namespace SurveyReporter.Api;

public static class SurveyServiceCollectionExtensions
{
    /// <summary>The survey services with LamaPoll as the survey provider, and the health check (part of /api/health).</summary>
    public static IServiceCollection AddSurvey(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddLamaPoll(configuration);

        // Holds the survey data, so there must be one per request (NFR-21).
        services.AddScoped<SurveyService>();
        services.AddTransient<ClassService>();
        services.AddTransient<BullyingService>();
        services.AddTransient<ReportService>();
        services.AddHealthChecks().AddCheck<SurveyProviderHealthCheck>("survey-provider");
        return services;
    }
}
