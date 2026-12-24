namespace SurveyReporter.Core;

/// <summary>LamaPoll's result columns that say where a response belongs and if it is finished.</summary>
public static class ResponseColumns
{
    /// <summary><c>1</c> if the response is finished.</summary>
    public const string Finished = "vFINISHED";
    public const string School = "vATTR1";
    public const string Grade = "vATTR2";
    public const string Class = "vATTR3";
}
