namespace SurveyReporter.Core.Tests.Unit;

/// <summary>
/// Builds synthetic responses that contain every variable of the bullying questions.
/// </summary>
internal static class SyntheticResponse
{
    private static readonly string[] _variables =
        ["V14", "V15", "V197", "V17", "V18", "V19", "V20", "V21", "V42", "V93", "V198", "V102"];

    /// <summary>A response with the given answers; all other questions are not answered.</summary>
    public static Dictionary<string, string> With(params (string Variable, string Code)[] answers)
    {
        var response = _variables.ToDictionary(variable => variable, _ => string.Empty);
        foreach (var (variable, code) in answers)
        {
            response[variable] = code;
        }

        return response;
    }

    /// <summary>A response that meets all five criteria, with the given answers changed.</summary>
    public static Dictionary<string, string> MeetingAllCriteria(params (string Variable, string Code)[] changes) =>
        With([("V14", "1"), ("V15", "2"), ("V197", "2"), ("V93", "1"), ("V198", "1"), .. changes]);
}
