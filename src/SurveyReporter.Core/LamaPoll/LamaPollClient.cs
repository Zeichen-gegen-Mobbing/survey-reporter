using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using CsvHelper;

namespace SurveyReporter.Core.LamaPoll;

/// <summary>
/// Reads the configured survey from the LamaPoll API v2 (https://app.lamapoll.de/api/v2/index.html). Nothing is stored (NFR-21).
/// </summary>
internal sealed class LamaPollClient(HttpClient http, LamaPollOptions options)
{
    private const char Delimiter = ';';

    private static readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.Web) { RespectNullableAnnotations = true };

    // Strict: a malformed row must not move values to other columns, which would give wrong counts.
    // Values never get into exception messages, because these are logged (NFR-22).
    private static readonly CsvReaderOptions _csvOptions = new()
    {
        Separator = Delimiter,
        MalformedData = CsvMalformedDataHandling.Throw,
        FieldCountMismatch = CsvFieldCountHandling.Throw,
        IncludeValuesInExceptions = false,
    };

    /// <summary>
    /// Finds the ID of the survey with exactly the configured name. LamaPoll's search also returns surveys whose name
    /// only contains it. No survey or several surveys with this name are an error, because the counts could belong to
    /// the wrong survey.
    /// </summary>
    /// <exception cref="SurveyProviderException">LamaPoll can't be used or doesn't have exactly one such survey.</exception>
    public async Task<long> GetSurveyIdAsync(CancellationToken cancellationToken = default)
    {
        var found = await GetAsync<List<Survey>>(
            $"polls?search={Uri.EscapeDataString(options.SurveyName)}&limit=1000", cancellationToken);

        return found.FindAll(survey => survey.Name == options.SurveyName) switch
        {
            [var survey] => survey.Id,
            [] => throw new SurveyProviderException(SurveyProviderError.SurveyNotFound, $"LamaPoll has no survey named '{options.SurveyName}'."),
            _ => throw new SurveyProviderException(SurveyProviderError.SurveyNotUnique, $"LamaPoll has several surveys named '{options.SurveyName}'."),
        };
    }

    /// <summary>Reads the question catalog, in LamaPoll's order.</summary>
    /// <exception cref="SurveyProviderException">The questions can't be read.</exception>
    public async Task<IReadOnlyList<Question>> GetQuestionsAsync(long surveyId, CancellationToken cancellationToken = default) =>
        await GetAsync<List<Question>>($"polls/{surveyId}/questions?limit=1000", cancellationToken);

    /// <summary>Reads the responses. Unfinished ones give only their class.</summary>
    /// <remarks>
    /// LamaPoll returned all columns even with the documented parameter <c>variables</c> set (checked by the maintainer
    /// on 2026-12-24).
    /// </remarks>
    /// <exception cref="SurveyProviderException">The responses can't be read.</exception>
    public async Task<SurveyResponses> GetResponsesAsync(long surveyId, CancellationToken cancellationToken = default)
    {
        var results = await GetAsync<LegacyResults>(
            $"polls/{surveyId}/legacyResults?delimiter={Uri.EscapeDataString(Delimiter.ToString())}", cancellationToken);

        return string.IsNullOrEmpty(results.Data)
            ? throw new SurveyProviderException(SurveyProviderError.UnexpectedData, "LamaPoll's results have no data.")
            : ReadCsv(results.Data);
    }

    private async Task<T> GetAsync<T>(string path, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{options.BaseUrl.TrimEnd('/')}/{path}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiKey);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        using var response = await SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new SurveyProviderException(
                response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden
                    ? SurveyProviderError.AccessDenied
                    : SurveyProviderError.Unavailable,
                $"LamaPoll answered with status {(int)response.StatusCode}.");
        }

        try
        {
            var body = await response.Content.ReadAsStreamAsync(cancellationToken);
            return await JsonSerializer.DeserializeAsync<T>(body, _jsonOptions, cancellationToken)
                ?? throw new JsonException();
        }
        catch (JsonException)
        {
            // Not passed on as inner exception, because its message can quote the answer (NFR-22).
            throw new SurveyProviderException(SurveyProviderError.UnexpectedData, "LamaPoll's answer isn't the expected JSON.");
        }
    }

    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        try
        {
            return await http.SendAsync(request, cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            throw new SurveyProviderException(SurveyProviderError.Unavailable, "LamaPoll can't be reached.", exception);
        }
        catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new SurveyProviderException(SurveyProviderError.Unavailable, "LamaPoll didn't answer in time.", exception);
        }
    }

    private static SurveyResponses ReadCsv(string csv)
    {
        using var reader = CsvReader.FromText(csv, _csvOptions);
        try
        {
            reader.ValidateHeader<SurveyResponse>();
            List<SurveyResponse> finished = [];
            List<SchoolClass> unfinished = [];
            while (reader.Read())
            {
                if (reader.GetString("vFINISHED") == "1")
                {
                    finished.Add(reader.GetRecord<SurveyResponse>());
                }
                else
                {
                    // The answers aren't read: an unknown code in an unfinished response must not fail the read.
                    unfinished.Add(new SchoolClass(reader.GetString("vATTR1"), reader.GetString("vATTR2"), reader.GetString("vATTR3")));
                }
            }

            return new SurveyResponses(finished, unfinished);
        }
        catch (Exception exception) when (exception is CsvFormatException or KeyNotFoundException)
        {
            // CsvHelper reports missing columns as KeyNotFoundException.
            throw new SurveyProviderException(SurveyProviderError.UnexpectedData, $"LamaPoll's results can't be read. {exception.Message}");
        }
    }
}
