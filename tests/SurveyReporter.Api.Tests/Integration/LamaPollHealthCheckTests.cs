using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace SurveyReporter.Api.Tests.Integration;

/// <summary>The LamaPoll health check registered by AddLamaPoll, with the real options validation.</summary>
public class LamaPollHealthCheckTests
{
    [Test]
    public async Task IsHealthyWithAKey()
    {
        var entry = await Check("[API_KEY]");

        await Assert.That(entry.Status).IsEqualTo(HealthStatus.Healthy);
    }

    [Test]
    [Arguments(null)]
    [Arguments("@Microsoft.KeyVault(VaultName=[VAULT];SecretName=[SECRET])")]
    public async Task IsUnhealthyWithoutDetails(string? apiKey)
    {
        var entry = await Check(apiKey);

        await Assert.That(entry.Status).IsEqualTo(HealthStatus.Unhealthy);
        await Assert.That(entry.Description).IsNull();
        await Assert.That(entry.Exception).IsNull();
    }

    private static async Task<HealthReportEntry> Check(string? apiKey)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["LamaPoll:ApiKey"] = apiKey })
            .Build();
        using var services = new ServiceCollection().AddLogging().AddLamaPoll(configuration).BuildServiceProvider();

        var report = await services.GetRequiredService<HealthCheckService>().CheckHealthAsync();

        return report.Entries["lamapoll"];
    }
}
