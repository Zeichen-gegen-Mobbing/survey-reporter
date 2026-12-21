using System.Xml.Linq;

namespace SurveyReporter.Core.Tests;

/// <summary>
/// NFR-11: the core (business logic) must not depend on hosting, so hosting can be replaced.
/// </summary>
public class HostingIndependenceTests
{
    private static readonly string[] _hostingPrefixes =
    [
        "Azure.",
        "Microsoft.Azure.",
        "Microsoft.AspNetCore.",
        "Microsoft.Extensions.Hosting",
        "Microsoft.Identity.",
        "Microsoft.Graph",
        "SurveyReporter.Api",
    ];

    [Test]
    public async Task CoreAssemblyReferencesNoHostingAssemblies()
    {
        var hostingReferences = typeof(HelloWorld).Assembly
            .GetReferencedAssemblies()
            .Select(reference => reference.Name ?? string.Empty)
            .Where(IsHosting)
            .ToList();

        await Assert.That(hostingReferences).IsEmpty();
    }

    [Test]
    public async Task CoreProjectReferencesNoHostingPackagesOrFrameworks()
    {
        var project = XDocument.Load(FindCoreProjectFile());

        var hostingReferences = project
            .Descendants()
            .Where(element => element.Name.LocalName is "PackageReference" or "FrameworkReference" or "ProjectReference")
            .Select(element => Path.GetFileNameWithoutExtension((string?)element.Attribute("Include") ?? string.Empty))
            .Where(IsHosting)
            .ToList();

        await Assert.That(hostingReferences).IsEmpty();
    }

    [Test]
    [Arguments("Azure.Security.KeyVault.Secrets")]
    [Arguments("Microsoft.Azure.Functions.Worker")]
    [Arguments("Microsoft.AspNetCore.App")]
    [Arguments("Microsoft.Extensions.Hosting.Abstractions")]
    [Arguments("Microsoft.Identity.Web")]
    [Arguments("SurveyReporter.Api")]
    public async Task HostingNamesAreDetected(string name)
    {
        await Assert.That(IsHosting(name)).IsTrue();
    }

    private static bool IsHosting(string name) =>
        name.Equals("Azure", StringComparison.OrdinalIgnoreCase)
        || _hostingPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

    private static string FindCoreProjectFile()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "SurveyReporter.slnx")))
        {
            directory = directory.Parent;
        }

        if (directory is null)
        {
            throw new InvalidOperationException("Repository root (SurveyReporter.slnx) not found.");
        }

        return Path.Combine(directory.FullName, "src", "SurveyReporter.Core", "SurveyReporter.Core.csproj");
    }
}
