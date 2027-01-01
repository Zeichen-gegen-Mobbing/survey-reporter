using System.Text.Json;
using SurveyReporter.Core.Bullying;
using SurveyReporter.Core.Questions;

namespace SurveyReporter.Core.LamaPoll;

/// <summary>
/// Turns LamaPoll's question catalog and responses into the models of the core. Anything unknown in the catalog is an
/// error, because the report would be wrong or incomplete. Loads the ID and the questions of the survey only once.
/// </summary>
internal sealed class LamaPollSurveyClient(LamaPollClient lamaPoll) : ISurveyClient
{
    /// <summary>Only asks whether the pupil has read the introduction.</summary>
    private const string IntroductionVariable = "V1";

    private Task<long>? _surveyId;
    private Task<List<ReadableQuestion>>? _questions;

    public async Task<IReadOnlyList<QuestionInformation>> GetQuestionsAsync(CancellationToken cancellationToken = default) =>
        [.. (await ReadQuestionsAsync(cancellationToken)).Select(question => question.Information)];

    public async Task<IReadOnlyList<ParticipantAnswers>> GetParticipantsAsync(CancellationToken cancellationToken = default)
    {
        var surveyId = await GetSurveyIdAsync(cancellationToken);
        var questionsTask = ReadQuestionsAsync(cancellationToken);
        var responsesTask = lamaPoll.GetResponsesAsync(surveyId, cancellationToken);
        await Task.WhenAll(questionsTask, responsesTask);

        var questions = await questionsTask;
        return [.. (await responsesTask).Where(response => response.Finished == "1").Select(response => ToParticipant(response, questions))];
    }

    public Task CheckHealthAsync(CancellationToken cancellationToken = default) => GetSurveyIdAsync(cancellationToken);

    private Task<long> GetSurveyIdAsync(CancellationToken cancellationToken) => _surveyId ??= lamaPoll.GetSurveyIdAsync(cancellationToken);

    private Task<List<ReadableQuestion>> ReadQuestionsAsync(CancellationToken cancellationToken)
    {
        return _questions ??= ReadAsync();

        async Task<List<ReadableQuestion>> ReadAsync() =>
        [
            .. (await lamaPoll.GetQuestionsAsync(await GetSurveyIdAsync(cancellationToken), cancellationToken))
                .Where(question => !Variables(question).Contains(IntroductionVariable))
                .OrderBy(question => question.PagePosition)
                .ThenBy(question => question.Position)
                .Select(ToReadable),
        ];
    }

    private static ParticipantAnswers ToParticipant(SurveyResponse response, List<ReadableQuestion> questions) => new(
        response.School,
        response.Grade,
        response.Class,
        response.Frequency,
        response.Duration,
        response.NumberOfPersons,
        [
            .. new (bool? IsChosen, PersonCharacteristic Characteristic)[]
            {
                (response.IsStronger, PersonCharacteristic.Stronger),
                (response.IsOlder, PersonCharacteristic.Older),
                (response.IsMorePopular, PersonCharacteristic.MorePopular),
                (response.IsSmarter, PersonCharacteristic.Smarter),
                (response.IsSuperiorOtherwise, PersonCharacteristic.Other),
                (response.HasNoCharacteristic, PersonCharacteristic.None),
            }
            .Where(option => option.IsChosen is true)
            .Select(option => option.Characteristic),
        ],
        response.Feeling,
        response.FeelsHelpless,
        response.CanStopItAlone,
        [.. questions.Select(question => question.ReadAnswer(response)).OfType<Answer>()]);

    private static ReadableQuestion ToReadable(Question question)
    {
        var choices = question.Groups.Where(group => group.InputType is null).ToList();
        List<string> textVariables = [.. question.Groups.Where(group => group.InputType is not null).SelectMany(group => group.Variables)];
        if (!Variables(question).Any() || question.Groups.Any(group => group.InputType is not (null or "SINGLELINE" or "MULTILINE")))
        {
            throw Unexpected(question);
        }

        return (question.Type, choices) switch
        {
            ("INPUT", []) => ToFreeText(question, textVariables),
            ("CHOICE", [{ Variables: [var variable] } choice]) => ToSingleChoice(question, choice, variable, textVariables),
            ("CHOICE", [{ Variables.Count: > 1 } choice]) => ToMultipleChoice(question, choice, textVariables),
            ("MATRIX", [var matrix]) when textVariables is [] => ToMatrix(question, matrix),
            _ => throw Unexpected(question),
        };
    }

    private static ReadableQuestion ToFreeText(Question question, List<string> variables)
    {
        var information = new FreeTextQuestion(variables[0], Text(question.Text));
        return new(information, response => variables.Any(variable => IsAnswered(response, variable))
            ? new FreeTextAnswer(information, Texts(response, variables))
            : null);
    }

    private static ReadableQuestion ToSingleChoice(Question question, QuestionGroup choice, string variable, List<string> textVariables)
    {
        var options = Options(question, choice, choice.Codes);
        return ToChoice(
            new SingleChoiceQuestion(variable, Text(question.Text), options),
            [.. options.Select(option => (option, variable, option.Key))],
            textVariables);
    }

    private static ReadableQuestion ToMultipleChoice(Question question, QuestionGroup choice, List<string> textVariables)
    {
        var options = Options(question, choice, choice.Variables);
        return ToChoice(
            new MultipleChoiceQuestion(choice.Variables[0], Text(question.Text), options),
            [.. options.Zip(choice.Codes, (option, code) => (option, option.Key, code))],
            textVariables);
    }

    /// <param name="information">The question for the core.</param>
    /// <param name="options">Each option with its column, and the code in it if the option is chosen.</param>
    /// <param name="textVariables">The columns of the texts, e.g. for "andere:".</param>
    private static ReadableQuestion ToChoice(
        ChoiceQuestion information, List<(AnswerOption Option, string Variable, string Code)> options, List<string> textVariables)
    {
        List<string> variables = [.. options.Select(option => option.Variable), .. textVariables];
        return new(information, response =>
        {
            var unknown = options
                .Select(option => option.Variable)
                .FirstOrDefault(variable => IsAnswered(response, variable)
                    && !options.Exists(option => option.Variable == variable && option.Code == Value(response, variable)));
            if (unknown is not null)
            {
                throw SurveyResponse.UnknownCode(unknown);
            }

            return variables.Any(variable => IsAnswered(response, variable))
                ? new ChoiceAnswer(
                    information,
                    [.. options.Where(option => Value(response, option.Variable) == option.Code).Select(option => option.Option)],
                    Texts(response, textVariables))
                : null;
        });
    }

    private static ReadableQuestion ToMatrix(Question question, QuestionGroup matrix)
    {
        var rowTexts = Texts(matrix.Items);
        if (rowTexts.Count != matrix.Variables.Count)
        {
            throw Unexpected(question);
        }

        var options = Options(question, matrix, matrix.Codes);
        List<SingleChoiceQuestion> rows = [.. matrix.Variables.Zip(rowTexts, (variable, text) => new SingleChoiceQuestion(variable, text, options))];
        var information = new MatrixQuestion(matrix.Variables[0], Text(question.Text), rows);

        return new(information, response =>
        {
            List<ChoiceAnswer> answers =
            [
                .. rows
                    .Where(row => IsAnswered(response, row.Key))
                    .Select(row => new ChoiceAnswer(
                        row,
                        [options.Find(option => option.Key == Value(response, row.Key)) ?? throw SurveyResponse.UnknownCode(row.Key)],
                        [])),
            ];
            return answers is [] ? null : new MatrixAnswer(information, answers);
        });
    }

    private static List<AnswerOption> Options(Question question, QuestionGroup group, IReadOnlyList<string> keys)
    {
        var labels = Texts(group.Labels);
        return labels.Count == group.Codes.Count && labels.Count == keys.Count
            ? [.. keys.Zip(labels, (key, label) => new AnswerOption(key, label))]
            : throw Unexpected(question);
    }

    private static IEnumerable<string> Variables(Question question) => question.Groups.SelectMany(group => group.Variables);

    private static bool IsAnswered(SurveyResponse response, string variable) => !string.IsNullOrWhiteSpace(Value(response, variable));

    private static List<string> Texts(SurveyResponse response, List<string> variables) =>
        [.. variables.Select(variable => Value(response, variable).Trim())];

    private static string Value(SurveyResponse response, string variable) =>
        response.Answers.TryGetValue(variable, out var value)
            ? value
            : throw new SurveyProviderException(SurveyProviderError.UnexpectedData, $"LamaPoll's results have no column '{variable}'.");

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

    private static SurveyProviderException Unexpected(Question question) => new(
        SurveyProviderError.UnexpectedData,
        $"LamaPoll's question catalog has an unexpected question of type '{question.Type}' (page {question.PagePosition}, position {question.Position}).");

    /// <param name="Information">The question for the core.</param>
    /// <param name="ReadAnswer">Reads the answer to it from a response, <c>null</c> without an answer.</param>
    private sealed record ReadableQuestion(QuestionInformation Information, Func<SurveyResponse, Answer?> ReadAnswer);
}
