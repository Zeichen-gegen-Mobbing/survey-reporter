namespace SurveyReporter.Core;

/// <summary>
/// Evaluates the bullying criteria for survey responses.
/// </summary>
/// <remarks>
/// A response maps LamaPoll column names to answer codes. Any other code, e.g. of a skipped question, never meets a criterion.
/// Never log responses or their answers!
/// </remarks>
public static class BullyingCriteria
{
    /// <summary>
    /// The answers (variable and code) that meet each criterion in the survey <c>zgm-v</c>. One of them is enough.
    /// </summary>
    private static readonly Dictionary<BullyingCriterion, (string Variable, string Code)[]> _qualifyingAnswers = new()
    {
        [BullyingCriterion.Frequency] = [("V14", "1")],
        [BullyingCriterion.Duration] = [("V15", "2"), ("V15", "3")],
        // More than one person, or one person who is stronger, older, more popular, smarter or "other".
        [BullyingCriterion.PowerImbalance] =
            [("V197", "2"), ("V17", "1"), ("V18", "1"), ("V19", "1"), ("V20", "1"), ("V21", "1")],
        [BullyingCriterion.Harm] = [("V93", "1"), ("V93", "2")],
        // Feels helpless, or doesn't believe to be able to stop it alone.
        [BullyingCriterion.Helplessness] = [("V198", "1"), ("V102", "2")],
    };

    /// <summary>
    /// The LamaPoll column names that the criteria need.
    /// </summary>
    public static IReadOnlyList<string> Variables { get; } =
        [.. _qualifyingAnswers.Values.SelectMany(answers => answers).Select(answer => answer.Variable).Distinct()];

    /// <summary>
    /// The <see cref="Variables"/> that at least one response doesn't contain, not even as an empty answer. If there are
    /// any, the questionnaire may have changed. Always empty without responses.
    /// </summary>
    public static IReadOnlyList<string> MissingVariables(IReadOnlyCollection<IReadOnlyDictionary<string, string>> responses) =>
        [.. Variables.Where(variable => responses.Any(response => !response.ContainsKey(variable)))];

    /// <summary>
    /// The criteria that a single response meets.
    /// </summary>
    public static IReadOnlySet<BullyingCriterion> MetBy(IReadOnlyDictionary<string, string> response) =>
        _qualifyingAnswers
            .Where(criterion => criterion.Value.Any(answer => response.GetValueOrDefault(answer.Variable) == answer.Code))
            .Select(criterion => criterion.Key)
            .ToHashSet();
}
