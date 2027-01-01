using System.Globalization;
using CsvHelper;

namespace SurveyReporter.Core.LamaPoll;

/// <summary>
/// Reads the code of a chosen option. LamaPoll numbers the options from 1, and the enums list them in the same order
/// (codes in issue #11). Anything else, such as no answer, is <c>null</c>.
/// </summary>
internal sealed class AnswerCodeConverter<T> : ICsvConverter<T?>
    where T : struct, Enum
{
    private static readonly T[] _options = Enum.GetValues<T>();

    public T? Read(CsvReader reader, int index)
    {
        ArgumentNullException.ThrowIfNull(reader);
        return int.TryParse(reader.GetString(index), NumberStyles.None, CultureInfo.InvariantCulture, out var code)
            && code >= 1
            && code <= _options.Length
                ? _options[code - 1]
                : null;
    }

    void ICsvConverter<T?>.Write(CsvWriter writer, T? value) => throw new NotSupportedException();
}
