using System.IO.Compression;
using MoBro.Plugin.Cli.Helper;
using Xunit;

namespace MoBro.Plugin.CLI.Tests.Helper;

public class PluginPublisherTests
{
  [Fact]
  public void Publish_ShouldCreateZip_WhenPathsContainSpaces()
  {
    var root = Directory.CreateTempSubdirectory().FullName;
    var projectPath = CreateProject(root, "public class Plugin;");
    var zipFile = Path.Combine(root, "my output", "plugin.zip");

    try
    {
      var reader = new PluginMetaDataReader();
      new PluginPublisher().Publish(projectPath, zipFile, reader.FromProject(projectPath));

      var meta = reader.FromZip(zipFile);
      Assert.Equal("publish_test", meta.Name);
      Assert.Equal(new Version(1, 2, 3), meta.Version);
      Assert.Equal(new Version(4, 5, 6), meta.SdkVersion);
    }
    finally
    {
      Directory.Delete(root, true);
    }
  }

  [Fact]
  public void Publish_ShouldThrowAndKeepExistingZip_WhenBuildFails()
  {
    var root = Directory.CreateTempSubdirectory().FullName;
    var projectPath = CreateProject(root, "this does not compile");
    var zipFile = Path.Combine(root, "plugin.zip");
    File.WriteAllText(zipFile, "last good build");

    try
    {
      var meta = new PluginMetaDataReader().FromProject(projectPath);

      var ex = Assert.Throws<Exception>(() => new PluginPublisher().Publish(projectPath, zipFile, meta));

      Assert.Contains("Failed to publish plugin. Code: 1", ex.Message);
      Assert.Equal("last good build", File.ReadAllText(zipFile));
    }
    finally
    {
      Directory.Delete(root, true);
    }
  }

  [Theory]
  // as before there were platforms
  [InlineData(null, "", "native.dll")]
  [InlineData("[\"windows\"]", "", "native.dll")]
  [InlineData("[\"windows\"]", "<RuntimeIdentifier>win-x64</RuntimeIdentifier>", "native.dll")]
  [InlineData("[\"linux\"]", "", "libnative.so")]
  [InlineData("[\"linux\"]", "<RuntimeIdentifier>win-x64</RuntimeIdentifier>", "libnative.so")]
  [InlineData("[\"windows\", \"linux\"]", "",
    "runtimes/linux-x64/native/libnative.so", "runtimes/win-x64/native/native.dll")]
  [InlineData("[\"windows\", \"linux\"]",
    "<RuntimeIdentifier>win-x64</RuntimeIdentifier><PublishReadyToRun>true</PublishReadyToRun>",
    "runtimes/linux-x64/native/libnative.so", "runtimes/win-x64/native/native.dll")]
  // without its .deps.json file, the plugin would not find any of them
  [InlineData("[\"linux\"]", "<GenerateDependencyFile>false</GenerateDependencyFile>", "libnative.so")]
  [InlineData("[\"windows\", \"linux\"]", "<GenerateDependencyFile>false</GenerateDependencyFile>",
    "runtimes/linux-x64/native/libnative.so", "runtimes/win-x64/native/native.dll")]
  public void Publish_ShouldPackNativeLibrariesOfThePlatforms(string? platforms, string properties,
    params string[] expectedNativeFiles)
  {
    var root = Directory.CreateTempSubdirectory().FullName;
    // an executable, like the plugins of the template
    var projectPath = CreateProject(root, "System.Console.WriteLine();", $"<OutputType>Exe</OutputType>{properties}",
      """<PackageReference Include="Native.Test" Version="1.0.0" />""",
      platforms == null ? "" : $", \"platforms\": {platforms}");
    CreateNativePackage(projectPath);
    var zipFile = Path.Combine(root, "plugin.zip");

    try
    {
      new PluginPublisher().Publish(projectPath, zipFile, new PluginMetaDataReader().FromProject(projectPath));

      using var archive = ZipFile.OpenRead(zipFile);
      string[] pluginFiles = ["Plugin.deps.json", "Plugin.dll", "build_info.json", "mobro_plugin_config.json"];
      Assert.Equal(pluginFiles.Concat(expectedNativeFiles).Order(), archive.Entries.Select(e => e.FullName).Order());
    }
    finally
    {
      Directory.Delete(root, true);
    }
  }

  /// <summary>
  /// Creates a NuGet package with a native library for each of several runtimes, and lets the project restore it from
  /// and to its own directory.
  /// </summary>
  private static void CreateNativePackage(string projectPath)
  {
    File.WriteAllText(Path.Combine(projectPath, "nuget.config"), """
      <configuration>
        <config><add key="globalPackagesFolder" value="packages" /></config>
        <packageSources><clear /><add key="local" value="." /></packageSources>
      </configuration>
      """);

    using var package = ZipFile.Open(Path.Combine(projectPath, "Native.Test.1.0.0.nupkg"), ZipArchiveMode.Create);
    AddEntry("Native.Test.nuspec", """
      <package>
        <metadata>
          <id>Native.Test</id><version>1.0.0</version><authors>Test</authors><description>Test</description>
        </metadata>
      </package>
      """);
    AddEntry("runtimes/win-x64/native/native.dll", "windows");
    AddEntry("runtimes/win-x86/native/native.dll", "windows x86");
    AddEntry("runtimes/linux-x64/native/libnative.so", "linux");
    AddEntry("runtimes/linux-musl-x64/native/libnative.so", "linux musl");
    AddEntry("runtimes/osx-arm64/native/libnative.dylib", "macos");
    return;

    void AddEntry(string name, string content)
    {
      using var writer = new StreamWriter(package.CreateEntry(name).Open());
      writer.Write(content);
    }
  }

  private static string CreateProject(string root, string source, string properties = "", string items = "",
    string config = "")
  {
    var projectPath = Directory.CreateDirectory(Path.Combine(root, "my plugin")).FullName;
    // the SDK reference is only read for its version => never restored
    File.WriteAllText(Path.Combine(projectPath, "Plugin.csproj"), $"""
      <Project Sdk="Microsoft.NET.Sdk">
        <PropertyGroup>
          <TargetFramework>net10.0</TargetFramework>
          <Version>1.2.3</Version>
          {properties}
        </PropertyGroup>
        <ItemGroup>
          <PackageReference Include="MoBro.Plugin.SDK" Version="4.5.6" Condition="false" />
          <None Update="mobro_plugin_config.json" CopyToOutputDirectory="Always" />
          {items}
        </ItemGroup>
      </Project>
      """);
    File.WriteAllText(Path.Combine(projectPath, "mobro_plugin_config.json"),
      $$"""{ "name": "publish_test"{{config}} }""");
    File.WriteAllText(Path.Combine(projectPath, "Plugin.cs"), source);
    return projectPath;
  }
}
