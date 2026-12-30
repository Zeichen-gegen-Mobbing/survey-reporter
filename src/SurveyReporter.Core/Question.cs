namespace SurveyReporter.Core;

/// <summary>A question of the survey as LamaPoll's question catalog describes it.</summary>
/// <param name="Text">The question itself.</param>
/// <param name="Type">How the pupils answer.</param>
/// <param name="Groups">Together they hold all answers to the question, e.g. the options and the text for "andere:".</param>
public sealed record Question(string Text, QuestionType Type, IReadOnlyList<QuestionGroup> Groups)
{
    public IEnumerable<string> Variables => Groups.SelectMany(group => group.Variables);
}

public enum QuestionType
{
    Choice,
    Matrix,
    Input,
}

/// <param name="IsFreeText">The pupils write a text. Otherwise they choose from <paramref name="Labels"/>.</param>
/// <param name="Variables">The columns of the answers: one, one per option (multiple choice) or one per item (matrix).</param>
/// <param name="Codes">The value of each option.</param>
/// <param name="Labels">The text of each option.</param>
/// <param name="Items">The texts of the rows of a matrix.</param>
public sealed record QuestionGroup(
    bool IsFreeText,
    IReadOnlyList<string> Variables,
    IReadOnlyList<string> Codes,
    IReadOnlyList<string> Labels,
    IReadOnlyList<string> Items);
