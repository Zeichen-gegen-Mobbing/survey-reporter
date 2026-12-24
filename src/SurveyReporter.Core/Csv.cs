using System.Text;

namespace SurveyReporter.Core;

/// <summary>Reads CSV with quoted values (RFC 4180), which can contain delimiters, quotes and line breaks.</summary>
internal static class Csv
{
    /// <summary>
    /// The lines with their values, without blank lines. Only one parsed line is held at a time; the whole export is
    /// still in memory as <paramref name="csv"/>.
    /// </summary>
    /// <exception cref="LamaPollException">
    /// The quotes are malformed. Guessing where a value ends could move values to other columns or lines.
    /// </exception>
    public static IEnumerable<List<string>> ReadLines(string csv, char delimiter)
    {
        var line = new List<string>();
        var value = new StringBuilder();
        var quoted = false;
        var closed = false;

        for (var i = 0; i < csv.Length; i++)
        {
            var character = csv[i];
            if (quoted)
            {
                if (character != '"')
                {
                    value.Append(character);
                }
                else if (i + 1 < csv.Length && csv[i + 1] == '"')
                {
                    value.Append('"');
                    i++;
                }
                else
                {
                    quoted = false;
                    closed = true;
                }
            }
            else if (character == '"')
            {
                // A closing quote is never followed by another one here: that is an escaped quote, handled above.
                if (value.Length > 0)
                {
                    throw new LamaPollException(LamaPollError.UnexpectedData, "LamaPoll's results have a quote within an unquoted value.");
                }

                quoted = true;
            }
            else if (character == delimiter)
            {
                EndValue();
            }
            else if (character == '\n')
            {
                EndValue();
                if (!IsBlank(line))
                {
                    yield return line;
                }

                line = [];
            }
            else if (character == '\r')
            {
                // Only valid as part of a line end; the line feed then ends the line.
                if (i + 1 == csv.Length || csv[i + 1] != '\n')
                {
                    throw new LamaPollException(LamaPollError.UnexpectedData, "LamaPoll's results have a carriage return without a line feed.");
                }
            }
            else
            {
                if (closed)
                {
                    throw new LamaPollException(LamaPollError.UnexpectedData, "LamaPoll's results have text after a quoted value.");
                }

                value.Append(character);
            }
        }

        if (quoted)
        {
            throw new LamaPollException(LamaPollError.UnexpectedData, "LamaPoll's results end within a quoted value.");
        }

        EndValue();
        if (!IsBlank(line))
        {
            yield return line;
        }

        void EndValue()
        {
            line.Add(value.ToString());
            value.Clear();
            closed = false;
        }
    }

    private static bool IsBlank(List<string> line) => line.Count == 1 && line[0].Length == 0;
}
