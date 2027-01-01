using CsvHelper;

namespace SurveyReporter.Core.LamaPoll;

/// <summary><c>1</c> is yes and <c>2</c> is no. No answer is <c>null</c>, any other value is an error.</summary>
internal sealed class YesNoConverter : ICsvConverter<bool?>
{
    public bool? Read(CsvReader reader, int index)
    {
        ArgumentNullException.ThrowIfNull(reader);
        var value = reader.GetString(index);
        return value switch
        {
            "1" => true,
            "2" => false,
            _ when string.IsNullOrWhiteSpace(value) => null,
            _ => throw SurveyResponse.UnknownCode(reader.Headers[index]),
        };
    }

    void ICsvConverter<bool?>.Write(CsvWriter writer, bool? value) => throw new NotSupportedException();
}
