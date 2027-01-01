using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SurveyReporter.Core;

namespace SurveyReporter.Api.Models;

/// <summary>Why the API got no usable answer from the survey provider.</summary>
public sealed class SurveyProviderProblem : ProblemDetails
{
    public SurveyProviderProblem(SurveyProviderError error)
    {
        Title = "The survey data can't be read from the survey provider.";
        Status = StatusCodes.Status500InternalServerError;
        Error = error;
    }

    public SurveyProviderError Error { get; }
}
