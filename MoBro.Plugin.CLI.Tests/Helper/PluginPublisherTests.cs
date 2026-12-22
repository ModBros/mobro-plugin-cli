using MoBro.Plugin.Cli.Helper;
using Xunit;

namespace MoBro.Plugin.CLI.Tests.Helper;

public class PluginPublisherTests
{
  [Fact]
  public void PublishProcess_ShouldPassPathsAsSingleArguments_WhenPathsContainSpaces()
  {
    var projectPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString(), "my plugin");
    Directory.CreateDirectory(projectPath);
    File.WriteAllText(
      Path.Combine(projectPath, "test.csproj"),
      "<Project><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>"
    );

    try
    {
      using var process = PluginPublisher.PublishProcess(projectPath, @"C:\some dir\output");

      Assert.Contains(projectPath, process.StartInfo.ArgumentList);
      Assert.Contains(@"C:\some dir\output", process.StartInfo.ArgumentList);
    }
    finally
    {
      Directory.Delete(Path.GetDirectoryName(projectPath)!, true);
    }
  }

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

  private static string CreateProject(string root, string source)
  {
    var projectPath = Directory.CreateDirectory(Path.Combine(root, "my plugin")).FullName;
    // the SDK reference is only read for its version => never restored
    File.WriteAllText(Path.Combine(projectPath, "Plugin.csproj"), """
      <Project Sdk="Microsoft.NET.Sdk">
        <PropertyGroup>
          <TargetFramework>net10.0</TargetFramework>
          <Version>1.2.3</Version>
        </PropertyGroup>
        <ItemGroup>
          <PackageReference Include="MoBro.Plugin.SDK" Version="4.5.6" Condition="false" />
          <None Update="mobro_plugin_config.json" CopyToOutputDirectory="Always" />
        </ItemGroup>
      </Project>
      """);
    File.WriteAllText(Path.Combine(projectPath, "mobro_plugin_config.json"), """{ "name": "publish_test" }""");
    File.WriteAllText(Path.Combine(projectPath, "Plugin.cs"), source);
    return projectPath;
  }
}
