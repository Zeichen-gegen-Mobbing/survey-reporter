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
        var surveyId = await FindSurveyAsync(cancellationToken);
        var csv = await GetCsvAsync(surveyId, cancellationToken);
        return ReadCsv(csv, reader => reader.GetRecord<SurveyResponse>());
    }

    /// <summary>Reads the question catalog and all responses, finished or not, with the answers to its questions.</summary>
    /// <exception cref="LamaPollException">The catalog or the responses can't be read.</exception>
    public async Task<SurveyResults> GetResultsAsync(CancellationToken cancellationToken = default)
    {
        var surveyId = await FindSurveyAsync(cancellationToken);
        var catalog = GetAsync<List<QuestionCatalog.Entry>>($"polls/{surveyId}/questions?limit=1000", cancellationToken);
        var csv = GetCsvAsync(surveyId, cancellationToken);
        await Task.WhenAll(catalog, csv);

        var questions = QuestionCatalog.Read(await catalog);
        var variables = questions.SelectMany(question => question.Variables).Distinct().ToList();
        return new SurveyResults(questions, ReadCsv(await csv, reader => new ResponseWithAnswers(
            reader.GetRecord<SurveyResponse>(),
            variables.ToDictionary(variable => variable, reader.GetString))));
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
            $"polls?search={Uri.EscapeDataString(options.SurveyName)}&limit=1000", cancellationToken);

        return found.FindAll(survey => survey.Name == options.SurveyName) switch
        {
            [var survey] => survey.Id,
            [] => throw new LamaPollException(LamaPollError.SurveyNotFound, $"LamaPoll has no survey named '{options.SurveyName}'."),
            _ => throw new LamaPollException(LamaPollError.SurveyNotUnique, $"LamaPoll has several surveys named '{options.SurveyName}'."),
        };
    }

    private async Task<string> GetCsvAsync(long surveyId, CancellationToken cancellationToken)
    {
        var results = await GetAsync<Results>(
            $"polls/{surveyId}/legacyResults?delimiter={Uri.EscapeDataString(Delimiter.ToString())}", cancellationToken);

        return string.IsNullOrEmpty(results.Data)
            ? throw new LamaPollException(LamaPollError.UnexpectedData, "LamaPoll's results have no data.")
            : results.Data;
    }

    private async Task<T> GetAsync<T>(string path, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{options.BaseUrl.TrimEnd('/')}/{path}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiKey);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        using var response = await SendAsync(request, cancellationToken);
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
            var body = await response.Content.ReadAsStreamAsync(cancellationToken);
            return await JsonSerializer.DeserializeAsync<T>(body, JsonSerializerOptions.Web, cancellationToken)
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
            return await http.SendAsync(request, cancellationToken);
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

    private static List<T> ReadCsv<T>(string csv, Func<CsvReader, T> readRow)
    {
        using var reader = CsvReader.FromText(csv, _csvOptions);
        try
        {
            reader.ValidateHeader<SurveyResponse>();
            var rows = new List<T>();
            while (reader.Read())
            {
                rows.Add(readRow(reader));
            }

            return rows;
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
