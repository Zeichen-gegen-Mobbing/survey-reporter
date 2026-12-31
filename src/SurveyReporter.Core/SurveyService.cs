using System.Globalization;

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
    /// <exception cref="LamaPollException">The questions or responses can't be read.</exception>
    public async Task<IReadOnlyList<ClassResults>> GetClassesAsync(CancellationToken cancellationToken = default)
    {
        var results = await lamaPoll.GetResultsAsync(cancellationToken);
        return results.Responses
            .Where(item => item.Response.IsFinished)
            .GroupBy(item => (item.Response.School.ToUpperInvariant(), item.Response.Grade.ToUpperInvariant(), item.Response.Class.ToUpperInvariant()))
            .Select(group => Evaluate(results.Questions, [.. group]))
            .OrderBy(c => c.School, StringComparer.OrdinalIgnoreCase)
            .ThenBy(c => GradeNumber(c.Grade))
            .ThenBy(c => c.Grade, StringComparer.OrdinalIgnoreCase)
            .ThenBy(c => c.Class, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <inheritdoc cref="LamaPollClient.CheckAsync"/>
    public Task CheckAsync(CancellationToken cancellationToken = default) => lamaPoll.CheckAsync(cancellationToken);

    /// <param name="questions">All questions of the survey.</param>
    /// <param name="finished">The finished responses of one class.</param>
    private static ClassResults Evaluate(IReadOnlyList<Question> questions, List<ResponseWithAnswers> finished)
    {
        var first = finished[0].Response;
        return new ClassResults(
            first.School,
            first.Grade,
            first.Class,
            finished.Count,
            EvaluateBullying(finished.Select(item => item.Response)),
            EvaluateReport(questions, [.. finished.Select(item => item.Answers)]));
    }

    private static BullyingEvaluation EvaluateBullying(IEnumerable<SurveyResponse> finished)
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
    private static ClassReport EvaluateReport(IReadOnlyList<Question> questions, List<IReadOnlyDictionary<string, string>> finished)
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
            .Where(question => !question.Variables.Contains(IntroductionVariable))
            .Where(question => question.Type != QuestionType.Input || level == AnonymityLevel.Everything)
            .Select(question => (
                Question: question,
                Answered: finished.Where(answers => question.Variables.Any(variable => IsAnswered(answers[variable]))).ToList()))
            .ToList();
        var shown = evaluated
            .Where(item => item.Question.Type == QuestionType.Input || item.Answered.Count >= MinimumAnswers)
            .ToList();

        return new ClassReport(
            level,
            evaluated.Count - shown.Count,
            [.. shown.Select(item => EvaluateQuestion(item.Question, item.Answered, isFull: level == AnonymityLevel.Everything))]);
    }

    /// <param name="question">The question.</param>
    /// <param name="answered">The responses that answer it.</param>
    /// <param name="isFull">With counts and free text.</param>
    private static ReportQuestion EvaluateQuestion(Question question, List<IReadOnlyDictionary<string, string>> answered, bool isFull)
    {
        var choice = question.Groups.FirstOrDefault(group => !group.IsFreeText);
        var isMultipleChoice = question.Type == QuestionType.Choice && choice!.Variables.Count > 1;

        return new ReportQuestion(
            question.Text,
            question.Type switch
            {
                QuestionType.Input => ReportQuestionType.FreeText,
                QuestionType.Matrix => ReportQuestionType.Matrix,
                _ => isMultipleChoice ? ReportQuestionType.MultipleChoice : ReportQuestionType.SingleChoice,
            },
            isFull ? answered.Count : null,
            question.Type == QuestionType.Choice
                ? EvaluateOptions(choice!, option => choice!.Variables[isMultipleChoice ? option : 0], answered, isFull)
                : [],
            question.Type == QuestionType.Matrix
                ? [.. choice!.Items.Zip(choice.Variables, (text, variable) => new ReportItem(
                    text,
                    EvaluateOptions(choice, _ => variable, [.. answered.Where(answers => IsAnswered(answers[variable]))], isFull)))]
                : [],
            isFull ? FreeTexts(question, answered) : []);
    }

    private static List<ReportOption> EvaluateOptions(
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

    /// <summary>Sorts grade 9 before 10. Grades that are no number come first.</summary>
    private static int GradeNumber(string grade) =>
        int.TryParse(grade, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : -1;
}
