using SurveyReporter.Core.Questions;

namespace SurveyReporter.Core.Reports;

/// <summary>Creates the report of a class with the anonymity rules of issue #10.</summary>
public sealed class ReportService(SurveyService survey)
{
    private const int MinimumResponses = 5;
    private const int MinimumResponsesForEverything = 10;
    private const int MinimumAnswersPerQuestion = 5;
    private static readonly ReportLimits _limits = new(MinimumResponses, MinimumResponsesForEverything, MinimumAnswersPerQuestion);

    public async Task<ClassReport> CreateReportAsync(SchoolClass schoolClass, CancellationToken cancellationToken = default)
    {
        var participants = await survey.GetParticipantsAsync(schoolClass, cancellationToken);
        var level = participants.Count switch
        {
            < MinimumResponses => AnonymityLevel.NoReport,
            < MinimumResponsesForEverything => AnonymityLevel.PercentagesOnly,
            _ => AnonymityLevel.Everything,
        };
        if (level == AnonymityLevel.NoReport)
        {
            return new ClassReport(level, _limits, HiddenQuestions: 0, []);
        }

        var isFull = level == AnonymityLevel.Everything;
        var answers = participants.SelectMany(participant => participant.Answers).ToLookup(answer => answer.Question.Key);
        var questions = (await survey.GetQuestionsAsync(cancellationToken))
            .Where(question => isFull || question is not FreeTextQuestion)
            .ToList();
        var shown = questions.FindAll(question => question is FreeTextQuestion || answers[question.Key].Count() >= MinimumAnswersPerQuestion);

        return new ClassReport(
            level,
            _limits,
            questions.Count - shown.Count,
            [.. shown.Select(question => Evaluate(question, [.. answers[question.Key]], isFull))]);
    }

    /// <param name="question">The question.</param>
    /// <param name="answers">All answers to it.</param>
    /// <param name="isFull">With counts and free text.</param>
    private static ReportQuestion Evaluate(QuestionInformation question, List<Answer> answers, bool isFull)
    {
        int? count = isFull ? answers.Count : null;
        switch (question)
        {
            case ChoiceQuestion choice:
                var choices = answers.OfType<ChoiceAnswer>().ToList();
                return new ReportQuestion(
                    choice.Text,
                    choice is MultipleChoiceQuestion ? ReportQuestionType.MultipleChoice : ReportQuestionType.SingleChoice,
                    count,
                    EvaluateOptions(choice, choices, isFull),
                    [],
                    isFull ? ByField(choices.Select(answer => answer.Texts)) : []);
            case MatrixQuestion matrix:
                var rows = answers.OfType<MatrixAnswer>().SelectMany(answer => answer.Rows).ToLookup(row => row.Question.Key);
                return new ReportQuestion(
                    matrix.Text,
                    ReportQuestionType.Matrix,
                    count,
                    [],
                    [.. matrix.Rows.Select(row => new ReportRow(row.Text, EvaluateOptions(row, [.. rows[row.Key]], isFull)))],
                    []);
            case FreeTextQuestion:
                return new ReportQuestion(
                    question.Text,
                    ReportQuestionType.FreeText,
                    count,
                    [],
                    [],
                    isFull ? ByField(answers.OfType<FreeTextAnswer>().Select(answer => answer.Texts)) : []);
            default:
                throw new ArgumentOutOfRangeException(nameof(question));
        }
    }

    /// <summary>Field by field, so that the texts of one participant don't stand next to each other.</summary>
    private static List<string> ByField(IEnumerable<IReadOnlyList<string>> texts) =>
    [
        .. texts
            .SelectMany(fields => fields.Select((text, field) => (Text: text, Field: field)))
            .Where(item => item.Text.Length > 0)
            .OrderBy(item => item.Field)
            .Select(item => item.Text),
    ];

    private static List<ReportOption> EvaluateOptions(ChoiceQuestion question, List<ChoiceAnswer> answers, bool withCounts) =>
    [
        .. question.Options.Select(option =>
        {
            var count = answers.Count(answer => answer.Options.Contains(option));
            var percent = answers.Count == 0 ? 0 : (int)Math.Round(100m * count / answers.Count, MidpointRounding.AwayFromZero);
            return new ReportOption(option.Text, percent, withCounts ? count : null);
        }),
    ];
}
