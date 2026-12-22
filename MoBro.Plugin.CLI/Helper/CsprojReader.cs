using System.Xml;
using System.Xml.Linq;

namespace MoBro.Plugin.Cli.Helper;

/// <summary>
/// Shared logic to read metadata (target framework, plugin version, plugin SDK version) from a plugin
/// project's .csproj file. Used by both <see cref="PluginPublisher" /> and <see cref="PluginMetaDataReader" />.
/// </summary>
internal static class CsprojReader
{
  public static string FindSingleCsprojFile(string projectPath, string errorMessage)
  {
    var csprojFiles = Directory.GetFiles(projectPath, "*.csproj");
    if (csprojFiles.Length != 1)
    {
      throw new Exception(errorMessage);
    }

    return csprojFiles[0];
  }

  public static string ParseTargetFramework(string projectPath)
  {
    var csprojFile = FindSingleCsprojFile(projectPath, "Failed to determine target framework");

    var doc = new XmlDocument();
    doc.Load(csprojFile);

    var nsMgr = new XmlNamespaceManager(doc.NameTable);
    nsMgr.AddNamespace("ns", "http://schemas.microsoft.com/developer/msbuild/2003");

    var targetFrameworkNode = doc.SelectSingleNode("//Project/PropertyGroup/TargetFramework", nsMgr);
    return targetFrameworkNode?.InnerText ?? throw new Exception("Failed to determine target framework");
  }

  public static Version ParsePluginVersion(string projectPath)
  {
    var csprojFile = FindSingleCsprojFile(projectPath, "Failed to determine plugin version");

    var doc = new XmlDocument();
    doc.Load(csprojFile);

    var nsMgr = new XmlNamespaceManager(doc.NameTable);
    nsMgr.AddNamespace("ns", "http://schemas.microsoft.com/developer/msbuild/2003");

    var versionNode = doc.SelectSingleNode("//Project/PropertyGroup/Version", nsMgr);
    var versionPrefixNode = doc.SelectSingleNode("//Project/PropertyGroup/VersionPrefix", nsMgr);
    var versionSuffixNode = doc.SelectSingleNode("//Project/PropertyGroup/VersionSuffix", nsMgr);
    return ParseVersion("plugin version", versionNode != null
      ? versionNode.InnerText
      : $"{versionPrefixNode?.InnerText ?? ""}{versionSuffixNode?.InnerText ?? ""}".Trim());
  }

  public static Version ParsePluginSdkVersion(string projectPath)
  {
    var csprojFile = FindSingleCsprojFile(projectPath, "Failed to determine plugin SDK version");

    var document = XDocument.Load(csprojFile);
    var version = document
      .Descendants("PackageReference")
      .FirstOrDefault(e => e.Attribute("Include")?.Value == "MoBro.Plugin.SDK")
      ?.Attribute("Version")
      ?.Value;

    return ParseVersion("plugin SDK version", version);
  }

  private static Version ParseVersion(string label, string? value)
  {
    if (string.IsNullOrWhiteSpace(value)) throw new Exception($"Failed to determine {label}");
    if (!Version.TryParse(value, out var version))
    {
      throw new Exception($"Invalid {label} '{value}' in .csproj: must look like 1.2.3");
    }

    // the third number is optional (e.g. 1.2) and reported as -1 if missing
    return new Version(version.Major, version.Minor, Math.Max(version.Build, 0));
  }
}
