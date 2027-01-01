namespace SurveyReporter.Core.Questions;

/// <param name="Key">Unique among the questions of the survey; a matrix has the same key as its first row.</param>
/// <param name="Text">The question itself.</param>
public abstract record QuestionInformation(string Key, string Text);
