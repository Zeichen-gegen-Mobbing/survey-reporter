namespace SurveyReporter.Core;

/// <param name="Key">Unique within the survey.</param>
/// <param name="Text">The question itself.</param>
public abstract record QuestionInformation(string Key, string Text);
