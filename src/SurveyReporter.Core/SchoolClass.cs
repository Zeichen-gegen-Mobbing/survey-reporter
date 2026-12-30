namespace SurveyReporter.Core;

/// <summary>A school class as LamaPoll knows it. Every key can be empty.</summary>
public sealed record SchoolClass(string School = "", string Grade = "", string Class = "");
