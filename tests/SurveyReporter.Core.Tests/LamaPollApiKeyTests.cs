namespace SurveyReporter.Core.Tests;

public class LamaPollApiKeyTests
{
    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("   ")]
    public async Task MissingOrBlankKeyIsNotConfigured(string? apiKey)
    {
        await Assert.That(LamaPollApiKey.IsConfigured(apiKey)).IsFalse();
    }

    [Test]
    public async Task NonBlankKeyIsConfigured()
    {
        await Assert.That(LamaPollApiKey.IsConfigured("[API_KEY]")).IsTrue();
    }
}
