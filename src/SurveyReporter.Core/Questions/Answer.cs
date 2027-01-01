namespace SurveyReporter.Core.Questions;

/// <summary>What one participant answered to a question. There is none for a question without an answer.</summary>
public abstract record Answer(QuestionInformation Question);
