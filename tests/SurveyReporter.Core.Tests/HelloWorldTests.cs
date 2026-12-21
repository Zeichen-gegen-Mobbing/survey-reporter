namespace SurveyReporter.Core.Tests;

public class HelloWorldTests
{
    [Test]
    public async Task GreetingIsGermanHelloWorld()
    {
        var greeting = HelloWorld.Greeting();

        await Assert.That(greeting).IsEqualTo("Hallo Welt!");
    }
}
