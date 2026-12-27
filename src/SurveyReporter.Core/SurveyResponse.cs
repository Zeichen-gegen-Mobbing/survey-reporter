using CsvHelper;

namespace SurveyReporter.Core;

/// <summary>
/// The columns of a survey response that the app needs. Every other column of LamaPoll's export is dropped.
/// Every value can be empty. Never log it (NFR-22).
/// </summary>
/// <param name="Finished"><c>1</c> if the response is finished, see <see cref="IsFinished"/>.</param>
/// <param name="School">The school's key, e.g. <c>schule-a</c>.</param>
/// <param name="Grade">The grade, e.g. <c>7</c>.</param>
/// <param name="Class">The class within the grade, e.g. <c>a</c>.</param>
[CsvRecord]
public sealed partial record SurveyResponse(
    [property: CsvColumn("vFINISHED")] string Finished,
    [property: CsvColumn("vATTR1")] string School,
    [property: CsvColumn("vATTR2")] string Grade,
    [property: CsvColumn("vATTR3")] string Class)
{
    public bool IsFinished => Finished == "1";
}
