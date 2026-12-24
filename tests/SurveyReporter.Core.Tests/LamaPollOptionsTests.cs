using System.ComponentModel.DataAnnotations;

namespace SurveyReporter.Core.Tests;

public class LamaPollOptionsTests
{
    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("   ")]
    public async Task MissingOrBlankKeyIsInvalid(string? apiKey)
    {
        await Assert.That(IsValid(new LamaPollOptions { ApiKey = apiKey! })).IsFalse();
    }

    [Test]
    [Arguments("@Microsoft.KeyVault(VaultName=[VAULT];SecretName=[SECRET])")]
    [Arguments("  @microsoft.keyvault(SecretUri=https://[VAULT].vault.azure.net/secrets/[SECRET])")]
    public async Task UnresolvedKeyVaultReferenceIsInvalid(string apiKey)
    {
        // Azure keeps the reference string as the value if it can't resolve the reference.
        await Assert.That(IsValid(new LamaPollOptions { ApiKey = apiKey })).IsFalse();
    }

    [Test]
    public async Task NonBlankKeyIsValid()
    {
        await Assert.That(IsValid(new LamaPollOptions { ApiKey = "[API_KEY]" })).IsTrue();
    }

    [Test]
    public async Task ValidationErrorsNeverContainTheKey()
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(
            new LamaPollOptions { ApiKey = "@Microsoft.KeyVault(SYNTHETIC)" },
            new ValidationContext(new object()),
            results,
            validateAllProperties: true);

        await Assert.That(results).IsNotEmpty();
        await Assert.That(string.Join("\n", results.Select(result => result.ErrorMessage))).DoesNotContain("SYNTHETIC");
    }

    private static bool IsValid(LamaPollOptions options) =>
        Validator.TryValidateObject(options, new ValidationContext(options), [], validateAllProperties: true);
}
