namespace SurveyReporter.Core.Questions;

/// <param name="Key">Unique within the question.</param>
/// <param name="Text">The option's text.</param>
public sealed record AnswerOption(string Key, string Text);
