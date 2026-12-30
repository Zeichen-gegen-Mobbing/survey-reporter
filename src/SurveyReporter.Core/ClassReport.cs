using System.Text.Json.Serialization;

namespace SurveyReporter.Core;

/// <summary>The survey results of one class. The anonymity rules of issue #10 are already applied.</summary>
/// <param name="FinishedResponses">The number of finished responses of the class.</param>
/// <param name="Content">What the report may contain.</param>
/// <param name="HiddenQuestions">The number of questions left out because too few pupils answered them.</param>
/// <param name="Questions">In the order of the survey.</param>
public sealed record ClassReport(
    int FinishedResponses,
    ReportContent Content,
    int HiddenQuestions,
    IReadOnlyList<ReportQuestion> Questions)
{
    private const int MinimumAnswers = 5;

    /// <summary>Only asks whether the pupil has read the introduction.</summary>
    private const string IntroductionVariable = "V1";

    /// <param name="questions">All questions of the survey.</param>
    /// <param name="responses">The answers in the finished responses of the class.</param>
    public static ClassReport Of(IReadOnlyList<Question> questions, IReadOnlyList<IReadOnlyDictionary<string, string>> responses)
    {
        ArgumentNullException.ThrowIfNull(questions);
        ArgumentNullException.ThrowIfNull(responses);

        var content = ReportContent.For(responses.Count);
        if (content == ReportContent.None)
        {
            return new ClassReport(responses.Count, content, HiddenQuestions: 0, []);
        }

        var evaluated = questions
            .Where(question => !question.Variables.Contains(IntroductionVariable))
            .Where(question => question.Type != QuestionType.Input || content == ReportContent.Full)
            .Select(question => (
                Question: question,
                Answered: responses.Where(answers => question.Variables.Any(variable => IsAnswered(answers[variable]))).ToList()))
            .ToList();
        var shown = evaluated
            .Where(item => item.Question.Type == QuestionType.Input || item.Answered.Count >= MinimumAnswers)
            .ToList();

        return new ClassReport(
            responses.Count,
            content,
            evaluated.Count - shown.Count,
            [.. shown.Select(item => Evaluate(item.Question, item.Answered, content == ReportContent.Full))]);
    }

    private static ReportQuestion Evaluate(Question question, List<IReadOnlyDictionary<string, string>> answered, bool isFull)
    {
        var choice = question.Groups.FirstOrDefault(group => !group.IsFreeText);

        return new ReportQuestion(
            question.Text,
            question.Type switch
            {
                QuestionType.Input => ReportQuestionType.FreeText,
                QuestionType.Matrix => ReportQuestionType.Matrix,
                _ => choice!.Variables.Count > 1 ? ReportQuestionType.MultipleChoice : ReportQuestionType.SingleChoice,
            },
            isFull ? answered.Count : null,
            question.Type == QuestionType.Choice ? Options(choice!, answered, isFull) : [],
            question.Type == QuestionType.Matrix ? Items(choice!, answered, isFull) : [],
            isFull ? FreeTexts(question, answered) : []);
    }

    private static List<ReportOption> Options(
        QuestionGroup group, List<IReadOnlyDictionary<string, string>> answered, bool withCounts) =>
        OptionsOf(group, index => group.Variables[group.Variables.Count > 1 ? index : 0], answered, withCounts);

    private static List<ReportItem> Items(
        QuestionGroup group, List<IReadOnlyDictionary<string, string>> answered, bool withCounts) =>
        [.. group.Items.Zip(group.Variables, (text, variable) => new ReportItem(
            text,
            OptionsOf(group, _ => variable, [.. answered.Where(answers => IsAnswered(answers[variable]))], withCounts)))];

    private static List<ReportOption> OptionsOf(
        QuestionGroup group,
        Func<int, string> variableOfOption,
        List<IReadOnlyDictionary<string, string>> answered,
        bool withCounts) =>
        [.. group.Labels.Select((label, index) =>
        {
            var count = answered.Count(answers => answers[variableOfOption(index)] == group.Codes[index]);
            var percent = answered.Count == 0 ? 0 : (int)Math.Round(100m * count / answered.Count, MidpointRounding.AwayFromZero);
            return new ReportOption(label, percent, withCounts ? count : null);
        })];

    private static List<string> FreeTexts(Question question, List<IReadOnlyDictionary<string, string>> answered) =>
        [.. question.Groups
            .Where(group => group.IsFreeText)
            .SelectMany(group => group.Variables)
            .SelectMany(variable => answered.Select(answers => answers[variable].Trim()))
            .Where(text => text.Length > 0)];

    private static bool IsAnswered(string value) => !string.IsNullOrWhiteSpace(value);
}

/// <param name="Text">The question itself.</param>
/// <param name="Type">Tells which of the following lists are filled.</param>
/// <param name="Answers">How many pupils answered. <c>null</c> if the report has only percentages, like all counts.</param>
/// <param name="Options">The answers to a choice question.</param>
/// <param name="Items">The rows of a matrix question.</param>
/// <param name="FreeTexts">The answers to a free-text question, or the texts for "andere:" of a choice question.</param>
public sealed record ReportQuestion(
    string Text,
    ReportQuestionType Type,
    int? Answers,
    IReadOnlyList<ReportOption> Options,
    IReadOnlyList<ReportItem> Items,
    IReadOnlyList<string> FreeTexts);

[JsonConverter(typeof(JsonStringEnumConverter<ReportQuestionType>))]
public enum ReportQuestionType
{
    SingleChoice,
    MultipleChoice,
    Matrix,
    FreeText,
}

/// <param name="Text">The row's text.</param>
/// <param name="Options">Percentages refer to those who answered this row.</param>
public sealed record ReportItem(string Text, IReadOnlyList<ReportOption> Options);

/// <param name="Label">The option's text.</param>
/// <param name="Percent">Whole percentage of those who answered.</param>
/// <param name="Count">How many chose it.</param>
public sealed record ReportOption(string Label, int Percent, int? Count);
