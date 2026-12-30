using System.Text.Json;

namespace SurveyReporter.Core;

/// <summary>Reads LamaPoll's question catalog. Anything unknown is an error, because the report would be wrong or incomplete.</summary>
internal static class QuestionCatalog
{
    public static List<Question> Read(List<Entry> entries) =>
        [.. entries.OrderBy(entry => entry.PagePosition).ThenBy(entry => entry.Position).Select(ToQuestion)];

    private static Question ToQuestion(Entry entry)
    {
        var type = entry.Type switch
        {
            "CHOICE" => QuestionType.Choice,
            "MATRIX" => QuestionType.Matrix,
            "INPUT" => QuestionType.Input,
            _ => throw Unexpected(entry),
        };
        var question = new Question(Text(entry.Question), type, [.. (entry.Groups ?? []).Select(group => ToGroup(entry, group))]);
        return HasExpectedGroups(question) ? question : throw Unexpected(entry);
    }

    private static QuestionGroup ToGroup(Entry entry, Group group) => new(
        group.InputType switch
        {
            null => false,
            "SINGLELINE" or "MULTILINE" => true,
            _ => throw Unexpected(entry),
        },
        group.Varnames ?? [],
        group.Codes ?? [],
        entry.Type == "INPUT" ? [] : Texts(group.Labels, label => label),
        entry.Type == "MATRIX" ? Texts(group.Items, item => item.TryGetProperty("name", out var name) ? name : default) : []);

    private static bool HasExpectedGroups(Question question)
    {
        var choices = question.Groups.Where(group => !group.IsFreeText).ToList();
        return question.Variables.Any() && question.Type switch
        {
            QuestionType.Input => choices is [],
            QuestionType.Matrix => question.Groups.Count == 1
                && choices is [var matrix]
                && matrix.Items.Count == matrix.Variables.Count
                && matrix.Labels.Count == matrix.Codes.Count,
            _ => choices is [var choice]
                && choice.Labels.Count == choice.Codes.Count
                && (choice.Variables.Count == 1 || choice.Variables.Count == choice.Labels.Count),
        };
    }

    /// <summary>LamaPoll documents an array, but its own example has an empty object if there are no texts.</summary>
    private static List<string> Texts(JsonElement list, Func<JsonElement, JsonElement> text) =>
        list.ValueKind == JsonValueKind.Array ? [.. list.EnumerateArray().Select(item => Text(text(item)))] : [];

    /// <summary>LamaPoll documents a text per language, e.g. <c>{"de": "…"}</c>. A plain text is read as well.</summary>
    private static string Text(JsonElement text) => text.ValueKind switch
    {
        JsonValueKind.String => text.GetString()!,
        JsonValueKind.Object when text.TryGetProperty("de", out var german) && german.ValueKind == JsonValueKind.String => german.GetString()!,
        _ => throw new LamaPollException(LamaPollError.UnexpectedData, "LamaPoll's question catalog has a text without German."),
    };

    private static LamaPollException Unexpected(Entry entry) => new(
        LamaPollError.UnexpectedData,
        $"LamaPoll's question catalog has an unexpected question of type '{entry.Type}' (page {entry.PagePosition}, position {entry.Position}).");

    internal sealed record Entry(int PagePosition, int Position, JsonElement Question, string? Type, List<Group>? Groups);

    internal sealed record Group(string? InputType, List<string>? Varnames, List<string>? Codes, JsonElement Labels, JsonElement Items);
}
