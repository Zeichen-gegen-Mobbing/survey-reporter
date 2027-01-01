namespace SurveyReporter.Core;

/// <summary>Reads the configured survey from its provider. One instance reads one state of the survey and must not be kept (NFR-21).</summary>
/// <exception cref="SurveyProviderException">Thrown by every function if the provider can't be used or answers something unexpected.</exception>
public interface ISurveyClient
{
    /// <summary>The questions for the report, in the order of the survey.</summary>
    Task<IReadOnlyList<QuestionInformation>> GetQuestionsAsync(CancellationToken cancellationToken = default);

    /// <summary>The answers of everyone who finished the survey.</summary>
    Task<IReadOnlyList<ParticipantAnswers>> GetParticipantsAsync(CancellationToken cancellationToken = default);

    /// <summary>Checks that the provider answers, accepts the API key and has the survey. Reads no answers.</summary>
    Task CheckHealthAsync(CancellationToken cancellationToken = default);
}
