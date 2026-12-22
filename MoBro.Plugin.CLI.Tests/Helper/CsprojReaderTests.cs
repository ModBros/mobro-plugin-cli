using MoBro.Plugin.Cli.Helper;
using Xunit;

namespace MoBro.Plugin.CLI.Tests.Helper;

public class CsprojReaderTests
{
  [Theory]
  [InlineData("<Version>1.2.3</Version>", "1.2.3")]
  [InlineData("<Version>1.2.3.4</Version>", "1.2.3")]
  [InlineData("<Version>1.2</Version>", "1.2.0")]
  [InlineData("<VersionPrefix>1.2.3</VersionPrefix>", "1.2.3")]
  public void ParsePluginVersion_ShouldReturnThreePartVersion(string properties, string expected)
  {
    Assert.Equal(Version.Parse(expected), WithProject(properties, "", CsprojReader.ParsePluginVersion));
  }

  [Theory]
  [InlineData("", "Failed to determine plugin version")]
  [InlineData("<Version>1.2.3-beta.1</Version>", "must look like 1.2.3")]
  [InlineData("<VersionPrefix>1.2.3</VersionPrefix><VersionSuffix>beta</VersionSuffix>", "must look like 1.2.3")]
  public void ParsePluginVersion_ShouldExplainTheProblem_WhenVersionIsInvalid(string properties, string expected)
  {
    var ex = Assert.Throws<Exception>(() => WithProject(properties, "", CsprojReader.ParsePluginVersion));
    Assert.Contains(expected, ex.Message);
  }

  [Fact]
  public void ParsePluginSdkVersion_ShouldAcceptTwoPartVersion()
  {
    Assert.Equal(new Version(4, 5, 0), WithProject("", "4.5", CsprojReader.ParsePluginSdkVersion));
  }

  [Theory]
  [InlineData("", "Failed to determine plugin SDK version")]
  [InlineData("4.*", "must look like 1.2.3")]
  public void ParsePluginSdkVersion_ShouldExplainTheProblem_WhenVersionIsInvalid(string version, string expected)
  {
    var ex = Assert.Throws<Exception>(() => WithProject("", version, CsprojReader.ParsePluginSdkVersion));
    Assert.Contains(expected, ex.Message);
  }

  private static Version WithProject(string properties, string sdkVersion, Func<string, Version> parse)
  {
    var dir = Directory.CreateTempSubdirectory().FullName;
    try
    {
      File.WriteAllText(Path.Combine(dir, "test.csproj"), $"""
        <Project>
          <PropertyGroup>{properties}</PropertyGroup>
          <ItemGroup><PackageReference Include="MoBro.Plugin.SDK" Version="{sdkVersion}" /></ItemGroup>
        </Project>
        """);
      return parse(dir);
    }
    finally
    {
      Directory.Delete(dir, true);
    }
  }
}
