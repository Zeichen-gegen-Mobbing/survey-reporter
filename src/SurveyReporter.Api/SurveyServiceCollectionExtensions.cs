using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SurveyReporter.Core;

namespace SurveyReporter.Api;

public static class SurveyServiceCollectionExtensions
{
    /// <summary>The survey services with LamaPoll as the survey provider, its settings and the health check (part of /api/health).</summary>
    public static IServiceCollection AddSurvey(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<LamaPollOptions>().Bind(configuration.GetSection(LamaPollOptions.SectionName)).ValidateDataAnnotations();
        services.AddHttpClient<LamaPollClient, LamaPollClient>(
            (http, provider) => new LamaPollClient(http, provider.GetRequiredService<IOptions<LamaPollOptions>>().Value));
        services.AddTransient<SurveyService>();
        services.AddHealthChecks().AddCheck<SurveyProviderHealthCheck>("survey-provider");
        return services;
    }
}
