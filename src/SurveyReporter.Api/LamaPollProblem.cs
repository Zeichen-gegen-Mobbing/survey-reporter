using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SurveyReporter.Core;

namespace SurveyReporter.Api;

/// <summary>Why the API got no usable answer from LamaPoll.</summary>
public sealed class LamaPollProblem : ProblemDetails
{
    public LamaPollProblem(LamaPollError error)
    {
        Title = "The survey data can't be read from LamaPoll.";
        Status = StatusCodes.Status500InternalServerError;
        Error = error;
    }

    public LamaPollError Error { get; }
}
