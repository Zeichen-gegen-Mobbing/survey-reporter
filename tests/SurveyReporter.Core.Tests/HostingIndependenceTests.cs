using System.Text.Json.Nodes;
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
        "Microsoft.Extensions.Azure",
        "Microsoft.Extensions.Configuration.AzureKeyVault",
        "Microsoft.ApplicationInsights",
        "Microsoft.Identity.",
        "Microsoft.Graph",
        "AWSSDK.",
        "Amazon.Lambda",
        "Google.Cloud.",
        "SurveyReporter.Api",
    ];

    private static readonly string[] _referenceElements =
        ["PackageReference", "FrameworkReference", "ProjectReference", "Sdk", "Import"];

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
        var hostingReferences = HostingReferencesIn(Path.Combine(CoreProjectDirectory(), "SurveyReporter.Core.csproj"));

        await Assert.That(hostingReferences).IsEmpty();
    }

    [Test]
    public async Task CoreProjectUsesThePlainDotNetSdk()
    {
        var project = XDocument.Load(Path.Combine(CoreProjectDirectory(), "SurveyReporter.Core.csproj"));

        await Assert.That((string?)project.Root!.Attribute("Sdk")).IsEqualTo("Microsoft.NET.Sdk");
    }

    [Test]
    public async Task DirectoryBuildFilesAddNoHostingReferences()
    {
        var buildFiles = DirectoryBuildFiles().ToList();

        await Assert.That(buildFiles).IsNotEmpty();
        foreach (var buildFile in buildFiles)
        {
            await Assert.That(HostingReferencesIn(buildFile)).IsEmpty().Because(buildFile);
        }
    }

    [Test]
    public async Task ResolvedCorePackagesAndFrameworksAreNotHosting()
    {
        // project.assets.json lists everything NuGet resolved for the core, including transitive packages.
        var assetsFile = Path.Combine(CoreProjectDirectory(), "obj", "project.assets.json");
        var assets = JsonNode.Parse(File.ReadAllText(assetsFile))!;

        var libraries = assets["libraries"]!.AsObject().Select(library => library.Key.Split('/')[0]);
        var frameworkReferences = assets["project"]!["frameworks"]!.AsObject()
            .SelectMany(framework => framework.Value!["frameworkReferences"]?.AsObject().Select(reference => reference.Key) ?? []);

        var hosting = libraries.Concat(frameworkReferences).Where(IsHosting).ToList();

        await Assert.That(hosting).IsEmpty();
    }

    [Test]
    [Arguments("Azure.Security.KeyVault.Secrets")]
    [Arguments("Microsoft.Azure.Functions.Worker")]
    [Arguments("Microsoft.AspNetCore.App")]
    [Arguments("Microsoft.Extensions.Hosting.Abstractions")]
    [Arguments("Microsoft.Extensions.Azure")]
    [Arguments("Microsoft.Extensions.Configuration.AzureKeyVault")]
    [Arguments("Microsoft.ApplicationInsights.WorkerService")]
    [Arguments("Microsoft.Identity.Web")]
    [Arguments("AWSSDK.SecretsManager")]
    [Arguments("Amazon.Lambda.Core")]
    [Arguments("Google.Cloud.Functions.Framework")]
    [Arguments("SurveyReporter.Api")]
    public async Task HostingNamesAreDetected(string name)
    {
        await Assert.That(IsHosting(name)).IsTrue();
    }

    [Test]
    [Arguments("Microsoft.NETCore.App")]
    [Arguments("System.Text.Json")]
    [Arguments("SurveyReporter.Core")]
    public async Task OtherNamesAreNotHosting(string name)
    {
        await Assert.That(IsHosting(name)).IsFalse();
    }

    private static bool IsHosting(string name) =>
        name.Equals("Azure", StringComparison.OrdinalIgnoreCase)
        || _hostingPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

    private static List<string> HostingReferencesIn(string msbuildFile) => HostingReferencesIn(XDocument.Load(msbuildFile));

    private static List<string> HostingReferencesIn(XDocument msbuild) =>
        msbuild
            .Descendants()
            .Where(element => _referenceElements.Contains(element.Name.LocalName))
            .SelectMany(element => new[] { (string?)element.Attribute("Include"), (string?)element.Attribute("Project"), (string?)element.Attribute("Sdk") })
            .OfType<string>()
            .Select(ReferenceName)
            .Where(IsHosting)
            .ToList();

    /// <summary>Package and framework names as they are; project and MSBuild file paths reduced to the file name.</summary>
    private static string ReferenceName(string value) =>
        value.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase)
        || value.EndsWith(".props", StringComparison.OrdinalIgnoreCase)
        || value.EndsWith(".targets", StringComparison.OrdinalIgnoreCase)
            ? Path.GetFileNameWithoutExtension(value)
            : value;

    /// <summary>Directory.Build.props/.targets from the core project directory up to the repository root.</summary>
    private static IEnumerable<string> DirectoryBuildFiles()
    {
        var root = RepositoryRoot().FullName;
        for (var directory = new DirectoryInfo(CoreProjectDirectory()); directory is not null; directory = directory.Parent)
        {
            foreach (var name in new[] { "Directory.Build.props", "Directory.Build.targets" })
            {
                var path = Path.Combine(directory.FullName, name);
                if (File.Exists(path))
                {
                    yield return path;
                }
            }

            if (directory.FullName == root)
            {
                yield break;
            }
        }
    }

    private static string CoreProjectDirectory() =>
        Path.Combine(RepositoryRoot().FullName, "src", "SurveyReporter.Core");

    private static DirectoryInfo RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "SurveyReporter.slnx")))
        {
            directory = directory.Parent;
        }

        return directory ?? throw new InvalidOperationException("Repository root (SurveyReporter.slnx) not found.");
    }
}
