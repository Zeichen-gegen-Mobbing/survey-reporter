using System.Text.Json.Nodes;
using System.Xml.Linq;
using SurveyReporter.Core.LamaPoll;

namespace SurveyReporter.Core.Tests.Unit;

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
        "SurveyReporter.OpenApi",
    ];

    private static readonly string[] _referenceElements =
        ["Project", "PackageReference", "GlobalPackageReference", "FrameworkReference", "ProjectReference", "Sdk", "Import"];

    private static readonly string[] _referenceAttributes = ["Include", "Project", "Sdk", "Name"];

    [Test]
    public async Task CoreAssemblyReferencesNoHostingAssemblies()
    {
        var hostingReferences = typeof(LamaPollOptions).Assembly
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
    public async Task DirectoryFilesAddNoHostingReferences()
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
    [Arguments("SurveyReporter.OpenApi")]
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

    // Synthetic MSBuild snippets: every way a project or Directory.* file can pull in hosting code.
    [Test]
    [Arguments("<Project><ItemGroup><PackageReference Include=\"Azure.Identity\" /></ItemGroup></Project>")]
    [Arguments("<Project><ItemGroup><FrameworkReference Include=\"Microsoft.AspNetCore.App\" /></ItemGroup></Project>")]
    [Arguments("<Project><ItemGroup><GlobalPackageReference Include=\"Microsoft.ApplicationInsights\" /></ItemGroup></Project>")]
    [Arguments("<Project><ItemGroup><ProjectReference Include=\"..\\..\\tools\\SurveyReporter.OpenApi\\SurveyReporter.OpenApi.csproj\" /></ItemGroup></Project>")]
    [Arguments("<Project><Sdk Name=\"Microsoft.Azure.Functions.Worker.Sdk\" Version=\"2.1.0\" /></Project>")]
    [Arguments("<Project Sdk=\"Microsoft.Azure.Functions.Worker.Sdk\" />")]
    [Arguments("<Project><Import Project=\"Sdk.targets\" Sdk=\"Microsoft.Azure.Functions.Worker.Sdk\" /></Project>")]
    [Arguments("<Project Sdk=\"Microsoft.NET.Sdk;Microsoft.Azure.Functions.Worker.Sdk\" />")]
    [Arguments("<Project><ItemGroup><PackageReference Include=\"System.Text.Json; Azure.Identity\" /></ItemGroup></Project>")]
    public async Task HostingReferencesInMsBuildAreDetected(string msbuild)
    {
        await Assert.That(HostingReferencesIn(XDocument.Parse(msbuild))).IsNotEmpty();
    }

    [Test]
    [Arguments("<Project Sdk=\"Microsoft.NET.Sdk\"><ItemGroup><PackageReference Include=\"System.Text.Json\" /></ItemGroup></Project>")]
    [Arguments("<Project><ItemGroup><PackageVersion Include=\"Azure.Identity\" Version=\"1.0.0\" /></ItemGroup></Project>")]
    public async Task OtherMsBuildContentIsNotHosting(string msbuild)
    {
        // Central package versions (PackageVersion) only set versions; they don't reference anything.
        await Assert.That(HostingReferencesIn(XDocument.Parse(msbuild))).IsEmpty();
    }

    private static bool IsHosting(string name) =>
        name.Equals("Azure", StringComparison.OrdinalIgnoreCase)
        || _hostingPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

    private static List<string> HostingReferencesIn(string msbuildFile) => HostingReferencesIn(XDocument.Load(msbuildFile));

    private static List<string> HostingReferencesIn(XDocument msbuild) =>
        msbuild.Root!
            .DescendantsAndSelf()
            .Where(element => _referenceElements.Contains(element.Name.LocalName))
            .SelectMany(element => _referenceAttributes.Select(attribute => (string?)element.Attribute(attribute)))
            .OfType<string>()
            .SelectMany(value => value.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Select(ReferenceName)
            .Where(IsHosting)
            .ToList();

    /// <summary>
    /// Package and framework names as they are; project and MSBuild file paths reduced to the file name.
    /// MSBuild paths use backslashes, which are not path separators on Linux and macOS.
    /// </summary>
    private static string ReferenceName(string value) =>
        value.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase)
        || value.EndsWith(".props", StringComparison.OrdinalIgnoreCase)
        || value.EndsWith(".targets", StringComparison.OrdinalIgnoreCase)
            ? Path.GetFileNameWithoutExtension(value.Replace('\\', '/'))
            : value;

    /// <summary>
    /// Directory.Build.props/.targets and Directory.Packages.props (GlobalPackageReference) from the core
    /// project directory up to the repository root.
    /// </summary>
    private static IEnumerable<string> DirectoryBuildFiles()
    {
        var root = RepositoryRoot().FullName;
        for (var directory = new DirectoryInfo(CoreProjectDirectory()); directory is not null; directory = directory.Parent)
        {
            foreach (var name in new[] { "Directory.Build.props", "Directory.Build.targets", "Directory.Packages.props" })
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
