using SurveyReporter.Core.Questions;

namespace SurveyReporter.Core.Tests.Unit;

/// <summary>A survey with synthetic questions and participants, without a provider.</summary>
internal sealed class FakeSurveyClient(IReadOnlyList<QuestionInformation> questions, IReadOnlyList<ParticipantAnswers> participants) : ISurveyClient
{
    /// <summary>A participant of class 7a without any answers.</summary>
    public static ParticipantAnswers NoAnswers { get; } = new("schule-a", "7", "a", null, null, null, [], null, null, null, []);

    /// <summary>The class of <see cref="NoAnswers"/>.</summary>
    public static SchoolClass Class7a { get; } = new("schule-a", "7", "a");

    public int Reads { get; private set; }

    public Task<IReadOnlyList<QuestionInformation>> GetQuestionsAsync(CancellationToken cancellationToken = default)
    {
        Reads++;
        return Task.FromResult(questions);
    }

    public Task<IReadOnlyList<ParticipantAnswers>> GetParticipantsAsync(CancellationToken cancellationToken = default)
    {
        Reads++;
        return Task.FromResult(participants);
    }

    public Task CheckHealthAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
}
