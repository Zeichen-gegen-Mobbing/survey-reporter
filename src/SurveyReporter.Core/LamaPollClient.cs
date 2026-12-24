using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace SurveyReporter.Core;

/// <summary>
/// Reads responses from the LamaPoll API v2 (https://app.lamapoll.de/api/v2/index.html). Nothing is stored (NFR-21).
/// </summary>
public sealed class LamaPollClient(HttpClient http, LamaPollOptions options)
{
    private const char Delimiter = ';';

    /// <summary>
    /// All responses of the configured survey, finished or not, as column name to value. An unanswered column is an
    /// empty string.
    /// </summary>
    /// <param name="columns">
    /// Only these columns are requested. LamaPoll documents this filter ("variables"); if an answer has other columns
    /// anyway, it is rejected.
    /// </param>
    /// <param name="cancellationToken">Cancels the requests.</param>
    /// <exception cref="LamaPollException">The responses can't be read.</exception>
    public async Task<IReadOnlyList<IReadOnlyDictionary<string, string>>> GetResponsesAsync(
        IReadOnlyCollection<string> columns, CancellationToken cancellationToken = default)
    {
        var surveyId = await FindSurveyAsync(cancellationToken).ConfigureAwait(false);
        var results = await GetAsync<Results>(
            $"polls/{surveyId}/legacyResults?variables={Uri.EscapeDataString(string.Join(';', columns))}&delimiter={Uri.EscapeDataString(Delimiter.ToString())}",
            cancellationToken).ConfigureAwait(false);

        return string.IsNullOrEmpty(results.Data)
            ? throw new LamaPollException(LamaPollError.UnexpectedData, "LamaPoll's results have no data.")
            : ReadRows(results.Data, columns);
    }

    private async Task<long> FindSurveyAsync(CancellationToken cancellationToken)
    {
        // The search also finds surveys whose name only contains the text. If several have the same name, the first wins.
        var surveys = await GetAsync<List<Survey>>(
            $"polls?search={Uri.EscapeDataString(options.SurveyName)}&limit=1000", cancellationToken).ConfigureAwait(false);

        return surveys.Find(survey => survey.Name == options.SurveyName)?.Id
            ?? throw new LamaPollException(LamaPollError.SurveyNotFound, $"LamaPoll has no survey named '{options.SurveyName}'.");
    }

    private async Task<T> GetAsync<T>(string path, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{options.BaseUrl.TrimEnd('/')}/{path}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiKey);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        using var response = await SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw new LamaPollException(
                response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden
                    ? LamaPollError.AccessDenied
                    : LamaPollError.Unavailable,
                $"LamaPoll answered with status {(int)response.StatusCode}.");
        }

        try
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            return JsonSerializer.Deserialize<T>(body, JsonSerializerOptions.Web) ?? throw new JsonException();
        }
        catch (JsonException)
        {
            // Not passed on as inner exception, because its message can quote the answer (NFR-22).
            throw new LamaPollException(LamaPollError.UnexpectedData, "LamaPoll's answer isn't the expected JSON.");
        }
    }

    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        try
        {
            return await http.SendAsync(request, cancellationToken).ConfigureAwait(false);
        }
        catch (HttpRequestException exception)
        {
            throw new LamaPollException(LamaPollError.Unavailable, "LamaPoll can't be reached.", exception);
        }
        catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new LamaPollException(LamaPollError.Unavailable, "LamaPoll didn't answer in time.", exception);
        }
    }

    private static List<IReadOnlyDictionary<string, string>> ReadRows(string csv, IReadOnlyCollection<string> columns)
    {
        var lines = Csv.Parse(csv, Delimiter);
        var header = lines.Count > 0 ? lines[0] : [];
        var missing = columns.Where(column => !header.Contains(column)).ToList();
        if (missing.Count > 0)
        {
            throw new LamaPollException(LamaPollError.UnexpectedData, $"LamaPoll's results have no column {string.Join(", ", missing)}.");
        }

        // Column names can be survey content, so the message doesn't name them. LamaPoll's lines can end with a
        // delimiter, which gives a column without a name.
        if (header.Exists(name => name.Length > 0 && !columns.Contains(name)))
        {
            throw new LamaPollException(LamaPollError.UnexpectedData, "LamaPoll's results have columns that weren't requested.");
        }

        var positions = columns.Select(column => (Column: column, Index: header.IndexOf(column))).ToList();
        var rows = new List<IReadOnlyDictionary<string, string>>();
        foreach (var line in lines.Skip(1))
        {
            if (positions.Exists(position => position.Index >= line.Count))
            {
                throw new LamaPollException(LamaPollError.UnexpectedData, "A row of LamaPoll's results has too few columns.");
            }

            rows.Add(positions.ToDictionary(position => position.Column, position => line[position.Index]));
        }

        return rows;
    }

    private sealed record Survey(long Id, string? Name);

    private sealed record Results(string? Data);
}
