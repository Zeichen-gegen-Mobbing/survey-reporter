using SurveyReporter.Core.Questions;

namespace SurveyReporter.Core;

/// <summary>
/// Reads the survey once and holds it for the other services. The only user of <see cref="ISurveyClient"/>. Use one
/// instance per request, because survey data must not be stored (NFR-21).
/// </summary>
public sealed class SurveyService(ISurveyClient client)
{
    private Task<IReadOnlyList<QuestionInformation>>? _questions;
    private Task<IReadOnlyList<ParticipantAnswers>>? _participants;

    public Task<IReadOnlyList<QuestionInformation>> GetQuestionsAsync(CancellationToken cancellationToken = default) =>
        _questions ??= client.GetQuestionsAsync(cancellationToken);

    public Task<IReadOnlyList<ParticipantAnswers>> GetParticipantsAsync(CancellationToken cancellationToken = default) =>
        _participants ??= client.GetParticipantsAsync(cancellationToken);

    public async Task<ILookup<SchoolClass, ParticipantAnswers>> GetParticipantsByClassAsync(CancellationToken cancellationToken = default) =>
        (await GetParticipantsAsync(cancellationToken))
            .ToLookup(participant => new SchoolClass(participant.School, participant.Grade, participant.Class));

    public async Task<IReadOnlyList<ParticipantAnswers>> GetParticipantsAsync(SchoolClass schoolClass, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(schoolClass);
        return [.. (await GetParticipantsByClassAsync(cancellationToken))[schoolClass]];
    }

    /// <summary>Checks that the survey can be read. Reads no answers.</summary>
    public Task CheckHealthAsync(CancellationToken cancellationToken = default) => client.CheckHealthAsync(cancellationToken);
}
