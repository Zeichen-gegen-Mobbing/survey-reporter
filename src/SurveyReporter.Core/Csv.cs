using System.Text;

namespace SurveyReporter.Core;

/// <summary>Reads CSV with quoted values (RFC 4180), which can contain delimiters, quotes and line breaks.</summary>
internal static class Csv
{
    /// <summary>The lines with their values, without blank lines.</summary>
    /// <exception cref="LamaPollException">A quoted value has no end.</exception>
    public static List<List<string>> Parse(string csv, char delimiter)
    {
        var lines = new List<List<string>>();
        var line = new List<string>();
        var value = new StringBuilder();
        var quoted = false;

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
                }
            }
            else if (character == '"')
            {
                quoted = true;
            }
            else if (character == delimiter)
            {
                EndValue();
            }
            else if (character == '\n')
            {
                EndLine();
            }
            else if (character != '\r')
            {
                value.Append(character);
            }
        }

        if (quoted)
        {
            throw new LamaPollException(LamaPollError.UnexpectedData, "LamaPoll's results end within a quoted value.");
        }

        EndLine();
        return lines;

        void EndValue()
        {
            line.Add(value.ToString());
            value.Clear();
        }

        void EndLine()
        {
            EndValue();
            if (line.Count > 1 || line[0].Length > 0)
            {
                lines.Add(line);
            }

            line = [];
        }
    }
}
