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
}
