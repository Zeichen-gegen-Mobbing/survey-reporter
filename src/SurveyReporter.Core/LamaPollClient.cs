using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using CsvHelper;

namespace SurveyReporter.Core;

/// <summary>
/// Reads responses from the LamaPoll API v2 (https://app.lamapoll.de/api/v2/index.html). Nothing is stored (NFR-21).
/// </summary>
public sealed class LamaPollClient(HttpClient http, LamaPollOptions options)
{
    private const char Delimiter = ';';

    // Strict: a malformed row must not move values to other columns, which would give wrong counts.
    // Values never get into exception messages, because these are logged (NFR-22).
    private static readonly CsvReaderOptions _csvOptions = new()
    {
        Separator = Delimiter,
        MalformedData = CsvMalformedDataHandling.Throw,
        FieldCountMismatch = CsvFieldCountHandling.Throw,
        IncludeValuesInExceptions = false,
    };

    /// <summary>Reads all responses of the configured survey, finished or not.</summary>
    /// <remarks>
    /// LamaPoll returned all columns, with all answers and free text, even with the documented parameter
    /// <c>variables</c> set (checked by the maintainer on 2026-12-24). Only the columns of
    /// <see cref="SurveyResponse"/> are kept.
    /// </remarks>
    /// <returns>One item per response, in LamaPoll's order.</returns>
    /// <exception cref="LamaPollException">The responses can't be read.</exception>
    public async Task<IReadOnlyList<SurveyResponse>> GetResponsesAsync(CancellationToken cancellationToken = default)
    {
        var surveyId = await FindSurveyAsync(cancellationToken).ConfigureAwait(false);
        var results = await GetAsync<Results>(
            $"polls/{surveyId}/legacyResults?delimiter={Uri.EscapeDataString(Delimiter.ToString())}", cancellationToken).ConfigureAwait(false);

        return string.IsNullOrEmpty(results.Data)
            ? throw new LamaPollException(LamaPollError.UnexpectedData, "LamaPoll's results have no data.")
            : ConvertCsvToResponses(results.Data);
    }

    /// <summary>Checks that LamaPoll answers, accepts the API key and has the configured survey. Reads no responses.</summary>
    /// <exception cref="LamaPollException">LamaPoll can't be used.</exception>
    public Task CheckAsync(CancellationToken cancellationToken = default) => FindSurveyAsync(cancellationToken);

    /// <summary>
    /// Finds the ID of the survey with exactly the configured name. LamaPoll's search also returns surveys whose name
    /// only contains it. No survey or several surveys with this name are an error, because the counts could belong to
    /// the wrong survey.
    /// </summary>
    private async Task<long> FindSurveyAsync(CancellationToken cancellationToken)
    {
        var found = await GetAsync<List<Survey>>(
            $"polls?search={Uri.EscapeDataString(options.SurveyName)}&limit=1000", cancellationToken).ConfigureAwait(false);

        return found.FindAll(survey => survey.Name == options.SurveyName) switch
        {
            [var survey] => survey.Id,
            [] => throw new LamaPollException(LamaPollError.SurveyNotFound, $"LamaPoll has no survey named '{options.SurveyName}'."),
            _ => throw new LamaPollException(LamaPollError.SurveyNotUnique, $"LamaPoll has several surveys named '{options.SurveyName}'."),
        };
    }

    private async Task<T> GetAsync<T>(string path, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{options.BaseUrl.TrimEnd('/')}/{path}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiKey);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        using var response = await SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            var status = (int)response.StatusCode;
            throw response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden
                ? new LamaPollException(
                    LamaPollError.AccessDenied,
                    $"LamaPoll denies access with this API key (status {status}). After a rotation, the app may still use the old key: see \"Set the LamaPoll API key\" in infra/README.md.")
                : new LamaPollException(LamaPollError.Unavailable, $"LamaPoll answered with status {status}.");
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

    private static List<SurveyResponse> ConvertCsvToResponses(string csv)
    {
        using var reader = CsvReader.FromText(csv, _csvOptions);
        try
        {
            return reader.GetRecords<SurveyResponse>().ToList();
        }
        catch (Exception exception) when (exception is CsvFormatException or KeyNotFoundException)
        {
            // CsvHelper reports missing columns as KeyNotFoundException.
            throw new LamaPollException(LamaPollError.UnexpectedData, $"LamaPoll's results can't be read. {exception.Message}");
        }
    }

    private sealed record Survey(long Id, string? Name);

    private sealed record Results(string? Data);
}
