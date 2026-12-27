using CsvHelper;

namespace SurveyReporter.Core;

/// <summary>
/// The columns of a survey response that the app needs. Every other column of LamaPoll's export is dropped.
/// Every value can be empty. Never log it (NFR-22).
/// </summary>
/// <remarks>
/// The answers to the bullying questions (codes in issue #11) are <c>null</c> if the survey doesn't have the question.
/// CsvHelper treats parameters with a default value as optional columns.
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
/// <param name="Feeling">How the pupil feels about it.</param>
/// <param name="FeelsHelpless">The pupil feels helpless.</param>
/// <param name="CanStopItAlone">The pupil believes to be able to stop it alone.</param>
[CsvRecord]
public sealed partial record SurveyResponse(
    [property: CsvColumn("vFINISHED")] string Finished,
    [property: CsvColumn("vATTR1")] string School,
    [property: CsvColumn("vATTR2")] string Grade,
    [property: CsvColumn("vATTR3")] string Class,
    [property: CsvColumn("V14")] string? Frequency = null,
    [property: CsvColumn("V15")] string? Duration = null,
    [property: CsvColumn("V197")] string? NumberOfPersons = null,
    [property: CsvColumn("V17")] string? IsStronger = null,
    [property: CsvColumn("V18")] string? IsOlder = null,
    [property: CsvColumn("V19")] string? IsMorePopular = null,
    [property: CsvColumn("V20")] string? IsSmarter = null,
    [property: CsvColumn("V21")] string? IsSuperiorOtherwise = null,
    [property: CsvColumn("V93")] string? Feeling = null,
    [property: CsvColumn("V198")] string? FeelsHelpless = null,
    [property: CsvColumn("V102")] string? CanStopItAlone = null)
{
    public bool IsFinished => Finished == "1";

    public bool HasAllBullyingQuestions => this is
    {
        Frequency: not null,
        Duration: not null,
        NumberOfPersons: not null,
        IsStronger: not null,
        IsOlder: not null,
        IsMorePopular: not null,
        IsSmarter: not null,
        IsSuperiorOtherwise: not null,
        Feeling: not null,
        FeelsHelpless: not null,
        CanStopItAlone: not null,
    };
}
