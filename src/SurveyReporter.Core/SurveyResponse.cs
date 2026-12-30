using CsvHelper;

namespace SurveyReporter.Core;

/// <summary>
/// The columns of a survey response that the app needs. Every other column of LamaPoll's export is dropped.
/// Every value can be empty. Never log it (NFR-22).
/// </summary>
/// <remarks>
/// The survey must have all these columns, also the ones for the bullying questions (codes in issue #11).
/// </remarks>
/// <param name="Finished"><c>1</c> if the response is finished, see <see cref="IsFinished"/>.</param>
/// <param name="School">The school's key, e.g. <c>schule-a</c>.</param>
/// <param name="Grade">The grade, e.g. <c>7</c>.</param>
/// <param name="Class">The class within the grade, e.g. <c>a</c>.</param>
/// <param name="Frequency">How often the pupil is affected.</param>
/// <param name="Duration">Since when.</param>
/// <param name="NumberOfPersons">One or several persons do it.</param>
/// <param name="IsStronger">The one person is stronger, like the following characteristics.</param>
/// <param name="IsOlder">See <paramref name="IsStronger"/>.</param>
/// <param name="IsMorePopular">See <paramref name="IsStronger"/>.</param>
/// <param name="IsSmarter">See <paramref name="IsStronger"/>.</param>
/// <param name="IsSuperiorOtherwise">See <paramref name="IsStronger"/>.</param>
/// <param name="HasNoCharacteristic">None of these characteristics applies.</param>
/// <param name="Feeling">How the pupil feels about it.</param>
/// <param name="FeelsHelpless">The pupil feels helpless.</param>
/// <param name="CanStopItAlone">The pupil believes to be able to stop it alone.</param>
[CsvRecord]
public sealed partial record SurveyResponse(
    [property: CsvColumn("vFINISHED")] string Finished,
    [property: CsvColumn("vATTR1")] string School,
    [property: CsvColumn("vATTR2")] string Grade,
    [property: CsvColumn("vATTR3")] string Class,
    [property: CsvColumn("V14")] string Frequency,
    [property: CsvColumn("V15")] string Duration,
    [property: CsvColumn("V197")] string NumberOfPersons,
    [property: CsvColumn("V17")] string IsStronger,
    [property: CsvColumn("V18")] string IsOlder,
    [property: CsvColumn("V19")] string IsMorePopular,
    [property: CsvColumn("V20")] string IsSmarter,
    [property: CsvColumn("V21")] string IsSuperiorOtherwise,
    [property: CsvColumn("V42")] string HasNoCharacteristic,
    [property: CsvColumn("V93")] string Feeling,
    [property: CsvColumn("V198")] string FeelsHelpless,
    [property: CsvColumn("V102")] string CanStopItAlone)
{
    public bool IsFinished => Finished == "1";

    /// <summary>Ignores case, like the maintainer's manual evaluation.</summary>
    public bool IsFrom(SchoolClass schoolClass)
    {
        ArgumentNullException.ThrowIfNull(schoolClass);
        return School.Equals(schoolClass.School, StringComparison.OrdinalIgnoreCase)
            && Grade.Equals(schoolClass.Grade, StringComparison.OrdinalIgnoreCase)
            && Class.Equals(schoolClass.Class, StringComparison.OrdinalIgnoreCase);
    }
}
