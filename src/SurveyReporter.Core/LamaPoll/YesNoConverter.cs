using CsvHelper;

namespace SurveyReporter.Core.LamaPoll;

/// <summary><c>1</c> is yes and <c>2</c> is no. Anything else, such as no answer, is <c>null</c>.</summary>
internal sealed class YesNoConverter : ICsvConverter<bool?>
{
    public bool? Read(CsvReader reader, int index)
    {
        ArgumentNullException.ThrowIfNull(reader);
        return reader.GetString(index) switch
        {
            "1" => true,
            "2" => false,
            _ => null,
        };
    }

    void ICsvConverter<bool?>.Write(CsvWriter writer, bool? value) => throw new NotSupportedException();
}
