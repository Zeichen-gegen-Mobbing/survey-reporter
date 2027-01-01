using System.Globalization;
using CsvHelper;

namespace SurveyReporter.Core.LamaPoll;

/// <summary>
/// Reads the code of a chosen option. LamaPoll numbers the options from 1, and the enums list them in the same order
/// (codes in issue #11). No answer is <c>null</c>, any other value is an error.
/// </summary>
internal sealed class AnswerCodeConverter<T> : ICsvConverter<T?>
    where T : struct, Enum
{
    private static readonly T[] _options = Enum.GetValues<T>();

    public T? Read(CsvReader reader, int index)
    {
        ArgumentNullException.ThrowIfNull(reader);
        var value = reader.GetString(index);
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var code)
            && code >= 1
            && code <= _options.Length
                ? _options[code - 1]
                : throw SurveyResponse.UnknownCode(reader.Headers[index]);
    }

    void ICsvConverter<T?>.Write(CsvWriter writer, T? value) => throw new NotSupportedException();
}
