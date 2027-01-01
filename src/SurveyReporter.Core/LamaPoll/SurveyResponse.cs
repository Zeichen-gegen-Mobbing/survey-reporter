using CsvHelper;
using SurveyReporter.Core.Bullying;

namespace SurveyReporter.Core.LamaPoll;

/// <summary>
/// A response in LamaPoll's export: the columns that the app always needs, and all columns by name.
/// Every value can be empty. Never log it (NFR-22).
/// </summary>
/// <remarks>
/// The survey must have all these columns, also the ones for the bullying questions (codes in issue #11).
/// </remarks>
/// <param name="Finished"><c>1</c> if the response is finished.</param>
/// <param name="School">The school's key, e.g. <c>schule-a</c>.</param>
/// <param name="Grade">The grade, e.g. <c>7</c>.</param>
/// <param name="Class">The class within the grade, e.g. <c>a</c>.</param>
/// <param name="Frequency">How often the pupil is affected. <c>null</c> without an answer, like the following.</param>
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
internal sealed partial record SurveyResponse(
    [property: CsvColumn("vFINISHED")] string Finished,
    [property: CsvColumn("vATTR1")] string School,
    [property: CsvColumn("vATTR2")] string Grade,
    [property: CsvColumn("vATTR3")] string Class,
    [property: CsvColumn("V14"), CsvConverter(typeof(AnswerCodeConverter<BullyingFrequency>))] BullyingFrequency? Frequency,
    [property: CsvColumn("V15"), CsvConverter(typeof(AnswerCodeConverter<BullyingDuration>))] BullyingDuration? Duration,
    [property: CsvColumn("V197"), CsvConverter(typeof(AnswerCodeConverter<BullyingPersons>))] BullyingPersons? NumberOfPersons,
    [property: CsvColumn("V17"), CsvConverter(typeof(YesNoConverter))] bool? IsStronger,
    [property: CsvColumn("V18"), CsvConverter(typeof(YesNoConverter))] bool? IsOlder,
    [property: CsvColumn("V19"), CsvConverter(typeof(YesNoConverter))] bool? IsMorePopular,
    [property: CsvColumn("V20"), CsvConverter(typeof(YesNoConverter))] bool? IsSmarter,
    [property: CsvColumn("V21"), CsvConverter(typeof(YesNoConverter))] bool? IsSuperiorOtherwise,
    [property: CsvColumn("V42"), CsvConverter(typeof(YesNoConverter))] bool? HasNoCharacteristic,
    [property: CsvColumn("V93"), CsvConverter(typeof(AnswerCodeConverter<BullyingFeeling>))] BullyingFeeling? Feeling,
    [property: CsvColumn("V198"), CsvConverter(typeof(YesNoConverter))] bool? FeelsHelpless,
    [property: CsvColumn("V102"), CsvConverter(typeof(YesNoConverter))] bool? CanStopItAlone)
{
    /// <summary>The value of every column by name, e.g. of the variables in the question catalog. <c>Index = 0</c> makes
    /// CsvHelper fill it with all columns from the first one on, also those of the properties above.</summary>
    [CsvColumn(Index = 0)]
    public IReadOnlyDictionary<string, string> Answers { get; init; } = new Dictionary<string, string>();

    /// <summary>A code that the app doesn't know would silently give wrong numbers. The message has no value (NFR-22).</summary>
    public static SurveyProviderException UnknownCode(string column) =>
        new(SurveyProviderError.UnexpectedData, $"LamaPoll's results have an unknown code in column '{column}'.");
}
