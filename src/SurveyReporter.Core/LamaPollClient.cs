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
    /// The given columns of all responses of the configured survey, finished or not, as column name to value. An
    /// empty value is an empty string.
    /// </summary>
    /// <remarks>
    /// LamaPoll returned all columns, with all answers and free text, even with the documented parameter
    /// <c>variables</c> set (checked by the maintainer on 2026-12-24). All other columns are dropped while the export
    /// is parsed.
    /// </remarks>
    /// <param name="columns">The columns the caller needs. All of them must exist.</param>
    /// <param name="optionalColumns">Columns that are left out of every response if they don't exist.</param>
    /// <param name="cancellationToken">Cancels the requests.</param>
    /// <exception cref="LamaPollException">The responses can't be read.</exception>
    public async Task<IReadOnlyList<IReadOnlyDictionary<string, string>>> GetResponsesAsync(
        IReadOnlyCollection<string> columns,
        IReadOnlyCollection<string>? optionalColumns = null,
        CancellationToken cancellationToken = default)
    {
        var surveyId = await FindSurveyAsync(cancellationToken).ConfigureAwait(false);
        var results = await GetAsync<Results>(
            $"polls/{surveyId}/legacyResults?delimiter={Uri.EscapeDataString(Delimiter.ToString())}", cancellationToken).ConfigureAwait(false);

        return string.IsNullOrEmpty(results.Data)
            ? throw new LamaPollException(LamaPollError.UnexpectedData, "LamaPoll's results have no data.")
            : ReadRows(results.Data, columns, optionalColumns ?? []);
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
            var body = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            return await JsonSerializer.DeserializeAsync<T>(body, JsonSerializerOptions.Web, cancellationToken).ConfigureAwait(false)
                ?? throw new JsonException();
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

    private static List<IReadOnlyDictionary<string, string>> ReadRows(
        string csv, IReadOnlyCollection<string> columns, IReadOnlyCollection<string> optionalColumns)
    {
        var rows = new List<IReadOnlyDictionary<string, string>>();
        List<(string Column, int Index)>? positions = null;
        var headerCount = 0;
        foreach (var line in Csv.ReadLines(csv, Delimiter))
        {
            if (positions is null)
            {
                positions = columns.Select(column => (column, line.IndexOf(column))).ToList();
                var missing = positions.Where(position => position.Index < 0).Select(position => position.Column).ToList();
                if (missing.Count > 0)
                {
                    throw new LamaPollException(LamaPollError.UnexpectedData, $"LamaPoll's results have no column {string.Join(", ", missing)}.");
                }

                positions.AddRange(optionalColumns
                    .Select(column => (column, line.IndexOf(column)))
                    .Where(position => position.Item2 >= 0));
                headerCount = line.Count;
                continue;
            }

            // Otherwise the values could belong to other columns, which would give wrong counts.
            if (line.Count != headerCount)
            {
                throw new LamaPollException(LamaPollError.UnexpectedData, "A row of LamaPoll's results has another number of columns than the header.");
            }

            rows.Add(positions.ToDictionary(position => position.Column, position => line[position.Index]));
        }

        return positions is null
            ? throw new LamaPollException(LamaPollError.UnexpectedData, "LamaPoll's results have no header.")
            : rows;
    }

    private sealed record Survey(long Id, string? Name);

    private sealed record Results(string? Data);
}
