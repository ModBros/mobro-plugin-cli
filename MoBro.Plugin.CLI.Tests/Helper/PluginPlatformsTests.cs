using MoBro.Plugin.Cli.Helper;
using MoBro.Plugin.Cli.Model;
using Moq;
using Xunit;

namespace MoBro.Plugin.CLI.Tests.Helper;

public class PluginPlatformsTests
{
  [Theory]
  [InlineData(new[] { "windows" }, "Platforms: Windows only")]
  [InlineData(new[] { "linux" }, "Platforms: Linux only")]
  [InlineData(new[] { "windows", "linux" }, "Platforms: Windows and Linux")]
  public void Print_ShouldNamePlatforms(string[] platforms, string expected)
  {
    Assert.Equal([expected], Print(platforms));
  }

  [Fact]
  public void Print_ShouldExplainHowToSetPlatforms_WhenTheyAreMissing()
  {
    var output = string.Join(" ", Print(null));

    Assert.StartsWith("Platforms: Windows ('platforms' is not set in mobro_plugin_config.json)", output);
    Assert.Contains("made for Windows", output);
    Assert.Contains("\"platforms\": [\"windows\", \"linux\"]", output);
  }

  private static List<string> Print(string[]? platforms)
  {
    var lines = new List<string>();
    var console = new Mock<ICliConsole>();
    console.Setup(x => x.PrintLine(It.IsAny<string>())).Callback<string>(lines.Add);
    PluginPlatforms.Print(console.Object, new PluginMeta(
      "p", "", "", "Plugin.dll", "", "", [], new Version(1, 0, 0), new Version(1, 0, 0), []) { Platforms = platforms });
    return lines;
  }
}
