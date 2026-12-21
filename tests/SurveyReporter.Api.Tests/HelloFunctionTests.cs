using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace SurveyReporter.Api.Tests;

public class HelloFunctionTests
{
    [Test]
    public async Task ReturnsGreetingFromCore()
    {
        var result = HelloFunction.Run(new DefaultHttpContext().Request);

        var ok = await Assert.That(result).IsTypeOf<OkObjectResult>();
        await Assert.That(ok!.Value).IsEqualTo(new GreetingResponse("Hallo Welt!"));
    }
}
