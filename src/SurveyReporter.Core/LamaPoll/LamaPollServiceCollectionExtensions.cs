using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace SurveyReporter.Core.LamaPoll;

public static class LamaPollServiceCollectionExtensions
{
    /// <summary>LamaPoll as the survey provider, with its settings.</summary>
    public static IServiceCollection AddLamaPoll(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<LamaPollOptions>().Bind(configuration.GetSection(LamaPollOptions.SectionName)).ValidateDataAnnotations();
        services.AddHttpClient<LamaPollClient, LamaPollClient>(
            (http, provider) => new LamaPollClient(http, provider.GetRequiredService<IOptions<LamaPollOptions>>().Value));
        services.AddScoped<ISurveyClient, LamaPollSurveyClient>();
        return services;
    }
}
