using System.Collections.Concurrent;
using System.Reflection;
using System.Xml.Linq;

namespace SurveyReporter.OpenApi;

/// <summary>
/// Reads the XML documentation (/// comments) that the compiler writes next to an assembly
/// (GenerateDocumentationFile in Directory.Build.props).
/// </summary>
public static class XmlDocumentation
{
    private static readonly ConcurrentDictionary<Assembly, XDocument> _documents = new();

    /// <summary>The &lt;summary&gt; of a method as one line, or null if it has none.</summary>
    public static string? Summary(MethodInfo method)
    {
        var document = _documents.GetOrAdd(method.Module.Assembly, assembly => Load(Path.ChangeExtension(assembly.Location, ".xml")));
        var id = MemberId(method);
        var summary = document.Root?.Element("members")?
            .Elements("member")
            .FirstOrDefault(member => (string?)member.Attribute("name") == id)?
            .Element("summary");
        if (summary is null)
        {
            return null;
        }

        var text = string.Join(' ', summary.Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return text.Length > 0 ? text : null;
    }

    /// <summary>Loads an XML documentation file. GenerateDocumentationFile must be on for the documented assembly.</summary>
    public static XDocument Load(string path)
    {
        return File.Exists(path)
            ? XDocument.Load(path)
            : throw new InvalidOperationException($"XML documentation file not found at {path}.");
    }

    /// <summary>The documentation ID of a method, e.g. M:Namespace.Type.Run(Microsoft.AspNetCore.Http.HttpRequest).</summary>
    private static string MemberId(MethodInfo method)
    {
        var type = TypeName(method.DeclaringType!);
        var parameters = method.GetParameters();
        var arguments = parameters.Length == 0
            ? string.Empty
            : "(" + string.Join(',', parameters.Select(parameter => TypeName(parameter.ParameterType))) + ")";
        return $"M:{type}.{method.Name}{arguments}";
    }

    private static string TypeName(Type type) => (type.FullName ?? type.Name).Replace('+', '.');
}
