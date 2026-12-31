namespace SurveyReporter.Core;

/// <summary>Several rows with the same options.</summary>
public sealed record MatrixQuestion(string Key, string Text, IReadOnlyList<ChoiceQuestion> Rows)
    : QuestionInformation(Key, Text);
