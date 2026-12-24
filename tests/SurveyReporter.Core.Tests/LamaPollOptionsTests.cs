namespace SurveyReporter.Core.Tests;

public class LamaPollOptionsTests
{
    [Test]
    public async Task ReadsTheLamaPollSection()
    {
        await Assert.That(LamaPollOptions.SectionName).IsEqualTo("LamaPoll");
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("   ")]
    public async Task MissingOrBlankKeyIsNotConfigured(string? apiKey)
    {
        await Assert.That(new LamaPollOptions { ApiKey = apiKey }.IsApiKeyConfigured).IsFalse();
    }

    [Test]
    public async Task NonBlankKeyIsConfigured()
    {
        await Assert.That(new LamaPollOptions { ApiKey = "[API_KEY]" }.IsApiKeyConfigured).IsTrue();
    }

    [Test]
    [Arguments("@Microsoft.KeyVault(VaultName=[VAULT];SecretName=[SECRET])")]
    [Arguments("  @microsoft.keyvault(SecretUri=https://[VAULT].vault.azure.net/secrets/[SECRET])")]
    public async Task UnresolvedKeyVaultReferenceIsNotConfigured(string apiKey)
    {
        // Azure keeps the reference string as the value if it can't resolve the reference.
        await Assert.That(new LamaPollOptions { ApiKey = apiKey }.IsApiKeyConfigured).IsFalse();
    }
}
