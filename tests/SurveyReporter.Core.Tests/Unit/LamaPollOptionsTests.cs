using System.ComponentModel.DataAnnotations;
using SurveyReporter.Core.LamaPoll;

namespace SurveyReporter.Core.Tests.Unit;

public class LamaPollOptionsTests
{
    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("   ")]
    public async Task MissingOrBlankKeyIsInvalid(string? apiKey)
    {
        await Assert.That(IsValid(Options(apiKey: apiKey!))).IsFalse();
    }

    [Test]
    [Arguments("@Microsoft.KeyVault(VaultName=[VAULT];SecretName=[SECRET])")]
    [Arguments("  @microsoft.keyvault(SecretUri=https://[VAULT].vault.azure.net/secrets/[SECRET])")]
    public async Task UnresolvedKeyVaultReferenceIsInvalid(string apiKey)
    {
        // Azure keeps the reference string as the value if it can't resolve the reference.
        await Assert.That(IsValid(Options(apiKey: apiKey))).IsFalse();
    }

    [Test]
    public async Task CompleteSettingsAreValid()
    {
        await Assert.That(IsValid(Options())).IsTrue();
    }

    [Test]
    public async Task ValidationErrorsNeverContainTheKey()
    {
        var options = Options(apiKey: "@Microsoft.KeyVault(SYNTHETIC)");
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(options, new ValidationContext(options), results, validateAllProperties: true);

        await Assert.That(results).IsNotEmpty();
        await Assert.That(string.Join("\n", results.Select(result => result.ErrorMessage))).DoesNotContain("SYNTHETIC");
    }

    [Test]
    [Arguments(null)]
    [Arguments("  ")]
    public async Task MissingSurveyNameIsInvalid(string? surveyName)
    {
        await Assert.That(IsValid(Options(surveyName: surveyName!))).IsFalse();
    }

    [Test]
    [Arguments("https://lamapoll.test/api/v2")]
    [Arguments("http://127.0.0.1:7073/api/v2")]
    [Arguments("http://localhost:7073")]
    public async Task HttpsOrLoopbackBaseUrlIsValid(string baseUrl)
    {
        await Assert.That(IsValid(Options(baseUrl: baseUrl))).IsTrue();
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("lamapoll.test")]
    [Arguments("http://lamapoll.test/api/v2")]
    [Arguments("http://localhost.lamapoll.test/api/v2")]
    public async Task OtherBaseUrlIsInvalid(string? baseUrl)
    {
        // The API key is sent there, so it must be HTTPS except on this machine.
        await Assert.That(IsValid(Options(baseUrl: baseUrl!))).IsFalse();
    }

    [Test]
    public async Task SettingsHaveNoDefault()
    {
        // The options binder creates the options without values, so a missing setting must stay null, not "".
        var options = Activator.CreateInstance<LamaPollOptions>();

        await Assert.That(options.ApiKey).IsNull();
        await Assert.That(options.BaseUrl).IsNull();
        await Assert.That(options.SurveyName).IsNull();
    }

    private static LamaPollOptions Options(
        string apiKey = "[API_KEY]", string baseUrl = "https://lamapoll.test/api/v2", string surveyName = "test-survey") =>
        new() { ApiKey = apiKey, BaseUrl = baseUrl, SurveyName = surveyName };

    private static bool IsValid(LamaPollOptions options) =>
        Validator.TryValidateObject(options, new ValidationContext(options), [], validateAllProperties: true);
}
