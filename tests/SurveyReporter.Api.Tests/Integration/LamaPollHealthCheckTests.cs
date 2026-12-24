using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;

namespace SurveyReporter.Api.Tests.Integration;

/// <summary>The LamaPoll health check registered by AddLamaPoll, with the real options validation.</summary>
public class LamaPollHealthCheckTests
{
    [Test]
    public async Task IsHealthyWithAKey()
    {
        var (entry, _) = await Check("[API_KEY]");

        await Assert.That(entry.Status).IsEqualTo(HealthStatus.Healthy);
    }

    [Test]
    [Arguments(null)]
    [Arguments("@Microsoft.KeyVault(VaultName=[VAULT];SecretName=[SECRET])")]
    public async Task IsUnhealthyWithoutDetails(string? apiKey)
    {
        var (entry, _) = await Check(apiKey);

        await Assert.That(entry.Status).IsEqualTo(HealthStatus.Unhealthy);
        await Assert.That(entry.Description).IsNull();
        await Assert.That(entry.Exception).IsNull();
    }

    [Test]
    public async Task LogsTheValidationFailureButNeverTheKey()
    {
        // Synthetic value; the unresolved reference string stands in for a key.
        var (_, logs) = await Check("@Microsoft.KeyVault(VaultName=SYNTHETIC;SecretName=SYNTHETIC)");

        var warnings = logs.Where(log => log.Level >= LogLevel.Warning).Select(log => log.Message).ToList();
        await Assert.That(warnings).Contains(message => message.Contains("The LamaPoll API key is an unresolved Key Vault reference.", StringComparison.Ordinal));
        await Assert.That(string.Join("\n", logs.Select(log => log.Message))).DoesNotContain("SYNTHETIC");
    }

    private static async Task<(HealthReportEntry Entry, List<(LogLevel Level, string Message)> Logs)> Check(string? apiKey)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["LamaPoll:ApiKey"] = apiKey,
                ["LamaPoll:BaseUrl"] = "https://lamapoll.test/api/v2",
                ["LamaPoll:SurveyName"] = "test-survey",
            })
            .Build();
        var logs = new CapturingLoggerProvider();
        using var services = new ServiceCollection()
            .AddLogging(logging => logging.AddProvider(logs))
            .AddLamaPoll(configuration)
            .BuildServiceProvider();

        var report = await services.GetRequiredService<HealthCheckService>().CheckHealthAsync();

        return (report.Entries["lamapoll"], logs.Entries);
    }

    private sealed class CapturingLoggerProvider : ILoggerProvider, ILogger
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, $"{formatter(state, exception)} {exception}"));

        public void Dispose()
        {
        }
    }
}
