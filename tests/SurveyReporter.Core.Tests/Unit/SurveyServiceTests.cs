namespace SurveyReporter.Core.Tests.Unit;

public class SurveyServiceTests
{
    [Test]
    public async Task ReadsTheSurveyOnlyOnceForAllServices()
    {
        var client = new FakeSurveyClient([], [FakeSurveyClient.NoAnswers]);
        var survey = new SurveyService(client);

        await survey.GetQuestionsAsync();
        await survey.GetQuestionsAsync();
        await survey.GetParticipantsAsync();
        await survey.GetParticipantsAsync(FakeSurveyClient.Class7a);

        await Assert.That(client.Reads).IsEqualTo(2);
    }

    [Test]
    public async Task TreatsClassesThatDifferOnlyInCaseAsTheSame()
    {
        var written = new SchoolClass("Schule-A", "7", "A");

        await Assert.That(written.Equals(FakeSurveyClient.Class7a)).IsTrue();
        await Assert.That(written.GetHashCode()).IsEqualTo(FakeSurveyClient.Class7a.GetHashCode());
    }

    [Test]
    public async Task GivesTheParticipantsOfOneClassIgnoringCase()
    {
        ParticipantAnswers[] ofTheClass =
        [
            FakeSurveyClient.NoAnswers,
            FakeSurveyClient.NoAnswers with { School = "Schule-A", Class = "A" },
        ];
        var survey = new SurveyService(new FakeSurveyClient(
            [],
            [
                .. ofTheClass,
                FakeSurveyClient.NoAnswers with { School = "schule-b" },
                FakeSurveyClient.NoAnswers with { Grade = "8" },
                FakeSurveyClient.NoAnswers with { Class = "" },
            ]));

        await Assert.That(await survey.GetParticipantsAsync(FakeSurveyClient.Class7a)).IsEquivalentTo(ofTheClass);
    }
}
