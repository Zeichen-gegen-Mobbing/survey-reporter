using System.Globalization;
using System.Text.Json;
using SurveyReporter.Core.LamaPoll;

namespace SurveyReporter.Core;

/// <summary>Evaluates the responses of the configured survey. The only user of <see cref="LamaPollClient"/>.</summary>
public sealed class SurveyService(LamaPollClient lamaPoll)
{
    private const int MinimumAnswers = 5;

    /// <summary>Only asks whether the pupil has read the introduction.</summary>
    private const string IntroductionVariable = "V1";

    /// <summary>
    /// The results per school, grade and class with finished responses, sorted by the same.
    /// Case is ignored, like in the maintainer's manual evaluation.
    /// </summary>
    /// <exception cref="SurveyProviderException">The questions or responses can't be read.</exception>
    public async Task<IReadOnlyList<ClassResults>> GetClassesAsync(CancellationToken cancellationToken = default)
    {
        var surveyId = await lamaPoll.GetSurveyIdAsync(cancellationToken);
        var questionsTask = lamaPoll.GetQuestionsAsync(surveyId, cancellationToken);
        var responsesTask = lamaPoll.GetResponsesAsync(surveyId, cancellationToken);
        await Task.WhenAll(questionsTask, responsesTask);

        var questions = (await questionsTask).OrderBy(question => question.PagePosition).ThenBy(question => question.Position).ToList();
        var responses = await responsesTask;
        CheckQuestions(questions, responses);

        return responses
            .Where(response => response.Finished == "1")
            .GroupBy(response => (response.School.ToUpperInvariant(), response.Grade.ToUpperInvariant(), response.Class.ToUpperInvariant()))
            .Select(group => Evaluate(questions, [.. group]))
            .OrderBy(c => c.School, StringComparer.OrdinalIgnoreCase)
            .ThenBy(c => GradeNumber(c.Grade))
            .ThenBy(c => c.Grade, StringComparer.OrdinalIgnoreCase)
            .ThenBy(c => c.Class, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>Checks that LamaPoll answers, accepts the API key and has the configured survey. Reads no responses.</summary>
    /// <exception cref="SurveyProviderException">LamaPoll can't be used.</exception>
    public Task CheckAsync(CancellationToken cancellationToken = default) => lamaPoll.GetSurveyIdAsync(cancellationToken);

    /// <summary>Anything unknown is an error, because the report would be wrong or incomplete.</summary>
    private static void CheckQuestions(List<Question> questions, IReadOnlyList<SurveyResponse> responses)
    {
        if (questions.Find(question => !CanBeEvaluated(question)) is { } unexpected)
        {
            throw new SurveyProviderException(
                SurveyProviderError.UnexpectedData,
                $"LamaPoll's question catalog has an unexpected question of type '{unexpected.Type}' (page {unexpected.PagePosition}, position {unexpected.Position}).");
        }

        if (responses.Count > 0
            && questions.SelectMany(Variables).FirstOrDefault(variable => !responses[0].Answers.ContainsKey(variable)) is { } missing)
        {
            throw new SurveyProviderException(SurveyProviderError.UnexpectedData, $"LamaPoll's results have no column '{missing}'.");
        }
    }

    private static bool CanBeEvaluated(Question question)
    {
        var choices = question.Groups.Where(group => !IsFreeText(group)).ToList();
        _ = Text(question.Text);
        return question.Groups.All(group => group.InputType is null or "SINGLELINE" or "MULTILINE")
            && Variables(question).Any()
            && question.Type switch
            {
                "INPUT" => choices is [],
                "MATRIX" => question.Groups.Count == 1
                    && choices is [var matrix]
                    && Texts(matrix.Items).Count == matrix.Variables.Count
                    && Texts(matrix.Labels).Count == matrix.Codes.Count,
                "CHOICE" => choices is [var choice]
                    && Texts(choice.Labels).Count == choice.Codes.Count
                    && (choice.Variables.Count == 1 || choice.Variables.Count == choice.Codes.Count),
                _ => false,
            };
    }

    /// <param name="questions">All questions of the survey.</param>
    /// <param name="finished">The finished responses of one class.</param>
    private static ClassResults Evaluate(List<Question> questions, List<SurveyResponse> finished) => new(
        finished[0].School,
        finished[0].Grade,
        finished[0].Class,
        finished.Count,
        EvaluateBullying(finished),
        EvaluateReport(questions, finished));

    private static BullyingEvaluation EvaluateBullying(List<SurveyResponse> finished)
    {
        var criteria = Enum.GetValues<BullyingCriterion>();
        var participants = finished
            .Select(BullyingAnswers.Of)
            .Select(answers => new ParticipantAnswers([.. criteria.Where(criterion => criterion.IsMetBy(answers))], answers))
            .Where(participant => participant.MetCriteria.Count > 0)
            .ToList();

        return new BullyingEvaluation(
            participants.Count(participant => participant.MetCriteria.Count == criteria.Length),
            participants);
    }

    /// <summary>Applies the anonymity rules of issue #10.</summary>
    private static ClassReport EvaluateReport(List<Question> questions, List<SurveyResponse> finished)
    {
        var level = finished.Count switch
        {
            < 5 => AnonymityLevel.NoReport,
            < 10 => AnonymityLevel.PercentagesOnly,
            _ => AnonymityLevel.Everything,
        };
        if (level == AnonymityLevel.NoReport)
        {
            return new ClassReport(level, HiddenQuestions: 0, []);
        }

        var evaluated = questions
            .Where(question => !Variables(question).Contains(IntroductionVariable))
            .Select(question => (
                Question: question,
                Type: TypeOf(question),
                Answered: finished.FindAll(response => Variables(question).Any(variable => IsAnswered(response, variable)))))
            .Where(item => item.Type != ReportQuestionType.FreeText || level == AnonymityLevel.Everything)
            .ToList();
        var shown = evaluated.FindAll(item => item.Type == ReportQuestionType.FreeText || item.Answered.Count >= MinimumAnswers);

        return new ClassReport(
            level,
            evaluated.Count - shown.Count,
            [.. shown.Select(item => EvaluateQuestion(item.Question, item.Type, item.Answered, isFull: level == AnonymityLevel.Everything))]);
    }

    private static ReportQuestionType TypeOf(Question question) => question.Type switch
    {
        "INPUT" => ReportQuestionType.FreeText,
        "MATRIX" => ReportQuestionType.Matrix,
        _ => question.Groups.First(group => !IsFreeText(group)).Variables.Count > 1
            ? ReportQuestionType.MultipleChoice
            : ReportQuestionType.SingleChoice,
    };

    /// <param name="question">The question.</param>
    /// <param name="type">Its type in the report.</param>
    /// <param name="answered">The responses that answer it.</param>
    /// <param name="isFull">With counts and free text.</param>
    private static ReportQuestion EvaluateQuestion(Question question, ReportQuestionType type, List<SurveyResponse> answered, bool isFull)
    {
        var choice = question.Groups.FirstOrDefault(group => !IsFreeText(group));

        return new ReportQuestion(
            Text(question.Text),
            type,
            isFull ? answered.Count : null,
            type switch
            {
                ReportQuestionType.SingleChoice => EvaluateOptions(choice!, _ => choice!.Variables[0], answered, isFull),
                ReportQuestionType.MultipleChoice => EvaluateOptions(choice!, option => choice!.Variables[option], answered, isFull),
                _ => [],
            },
            type == ReportQuestionType.Matrix
                ? [.. Texts(choice!.Items).Zip(choice.Variables, (text, variable) => new ReportItem(
                    text,
                    EvaluateOptions(choice, _ => variable, answered.FindAll(response => IsAnswered(response, variable)), isFull)))]
                : [],
            isFull ? FreeTexts(question, answered) : []);
    }

    private static List<ReportOption> EvaluateOptions(
        QuestionGroup group,
        Func<int, string> variableOfOption,
        List<SurveyResponse> answered,
        bool withCounts) =>
        [.. Texts(group.Labels).Select((label, index) =>
        {
            var count = answered.Count(response => response.Answers[variableOfOption(index)] == group.Codes[index]);
            var percent = answered.Count == 0 ? 0 : (int)Math.Round(100m * count / answered.Count, MidpointRounding.AwayFromZero);
            return new ReportOption(label, percent, withCounts ? count : null);
        })];

    private static List<string> FreeTexts(Question question, List<SurveyResponse> answered) =>
        [.. question.Groups
            .Where(IsFreeText)
            .SelectMany(group => group.Variables)
            .SelectMany(variable => answered.Select(response => response.Answers[variable].Trim()))
            .Where(text => text.Length > 0)];

    private static bool IsAnswered(SurveyResponse response, string variable) => !string.IsNullOrWhiteSpace(response.Answers[variable]);

    private static bool IsFreeText(QuestionGroup group) => group.InputType is not null;

    private static IEnumerable<string> Variables(Question question) => question.Groups.SelectMany(group => group.Variables);

    /// <summary>Sorts grade 9 before 10. Grades that are no number come first.</summary>
    private static int GradeNumber(string grade) =>
        int.TryParse(grade, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : -1;

    /// <summary>The texts of options, or the names of matrix rows.</summary>
    private static List<string> Texts(JsonElement list) =>
        list.ValueKind == JsonValueKind.Array
            ? [.. list.EnumerateArray().Select(item => Text(item.ValueKind == JsonValueKind.Object && item.TryGetProperty("name", out var name) ? name : item))]
            : [];

    /// <summary>The German text. A plain text instead of one per language is read as well.</summary>
    private static string Text(JsonElement text) => text.ValueKind switch
    {
        JsonValueKind.String => text.GetString()!,
        JsonValueKind.Object when text.TryGetProperty("de", out var german) && german.ValueKind == JsonValueKind.String => german.GetString()!,
        _ => throw new SurveyProviderException(SurveyProviderError.UnexpectedData, "LamaPoll's question catalog has a text without German."),
    };
}
