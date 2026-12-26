using MoBro.Plugin.Cli.Model;

namespace MoBro.Plugin.Cli.Helper;

/// <summary>
/// The operating systems a plugin is made for, named as in the plugin configuration. The marketplace uses the same
/// names in upper case.
/// </summary>
internal static class PluginPlatforms
{
  public const string Windows = "windows";
  public const string Linux = "linux";

  public static readonly string[] All = [Windows, Linux];

  /// <summary>The operating system of this PC.</summary>
  public static string Current => OperatingSystem.IsLinux() ? Linux : Windows;

  /// <summary>The platforms to build and publish for: without a statement of the author only Windows.</summary>
  public static string[] Supported(PluginMeta meta) => meta.Platforms ?? [Windows];

  /// <summary>The platforms the author ruled out by not naming them. Empty without a statement of the author.</summary>
  public static string[] Unsupported(PluginMeta meta) =>
    meta.Platforms == null ? [] : All.Except(meta.Platforms).ToArray();

  /// <summary>Tells which platforms the plugin is published for, and how to change it if the author did not say.</summary>
  public static void Print(ICliConsole console, PluginMeta meta)
  {
    if (meta.Platforms != null)
    {
      console.PrintLine($"Platforms: {DisplayNames(meta.Platforms)}{(Unsupported(meta).Length == 0 ? "" : " only")}");
      return;
    }

    console.PrintLine($"Platforms: Windows ('platforms' is not set in {Constants.PluginConfigFile})");
    console.PrintLine("The marketplace will show the plugin as made for Windows. If it also runs on Linux, add");
    console.PrintLine("\"platforms\": [\"windows\", \"linux\"] to that file and run 'mobro publish' again.");
  }

  public static string DisplayNames(IEnumerable<string> platforms) =>
    string.Join(" and ", platforms.Select(platform => platform == Windows ? "Windows" : "Linux"));
}
