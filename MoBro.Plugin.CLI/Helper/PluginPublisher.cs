using System.Diagnostics;
using System.IO.Compression;
using System.Text.Json;
using MoBro.Plugin.Cli.Model;

namespace MoBro.Plugin.Cli.Helper;

internal class PluginPublisher : IPluginPublisher
{
  // the runtimes whose files .NET uses in the versions of MoBro that can be built (see publish_service_* of its service)
  private static readonly string?[] UsedRuntimes =
    ["win-x64", "win", "linux-x64", "linux-arm64", "linux", "unix-x64", "unix-arm64", "unix", "any"];

  public void Publish(string projectPath, string outputFile, PluginMeta meta)
  {
    if (string.IsNullOrWhiteSpace(projectPath)
        || !Directory.Exists(projectPath)
        || Directory.GetFiles(projectPath).Length <= 0)
    {
      throw new Exception("Invalid project path: " + projectPath);
    }

    if (string.IsNullOrWhiteSpace(outputFile) || !outputFile.EndsWith(".zip"))
    {
      throw new Exception("Invalid output file");
    }


    // start publish process
    // a random name only this user can enter: the temp directory of Linux is shared, others could exchange the files
    var buildPath = Directory.CreateTempSubdirectory("mobro_").FullName;
    var platforms = PluginPlatforms.Supported(meta);
    int exitCode;
    using (var process = PublishProcess(projectPath, buildPath, platforms))
    {
      process.Start();
      process.WaitForExit();
      exitCode = process.ExitCode;
    }

    if (exitCode != 0)
    {
      throw new Exception("Failed to publish plugin. Code: " + exitCode);
    }

    if (!Directory.Exists(buildPath) || Directory.GetFiles(buildPath).Length <= 2)
    {
      throw new Exception("Failed to publish plugin");
    }

    if (platforms.Length > 1) RemoveUnusedRuntimeFiles(buildPath);

    // add build.json
    WriteBuildJson(projectPath, buildPath);

    // remove files that are not required
    Directory.GetFiles(buildPath, "MoBro.Plugin.SDK.dll")
      .Concat(Directory.GetFiles(buildPath, "*.exe"))
      .ToList()
      .ForEach(File.Delete);

    // remove existing .zip file if exists
    if (File.Exists(outputFile))
    {
      File.Delete(outputFile);
    }

    // create output directory if not exists
    var outputDir = Path.GetDirectoryName(outputFile);
    if (outputDir != null && !Directory.Exists(outputDir))
    {
      Directory.CreateDirectory(outputDir);
    }

    // pack build directory to .zip file
    ZipFile.CreateFromDirectory(buildPath, outputFile);

    // clearing up build directory
    if (Directory.Exists(buildPath))
    {
      Directory.Delete(buildPath, true);
    }
  }

  private static void WriteBuildJson(string projectPath, string outputPath)
  {
    var buildJson = new BuildInfo
    {
      Date = DateTime.UtcNow,
      SdkVersion = CsprojReader.ParsePluginSdkVersion(projectPath)
    };
    var jsonContent = JsonSerializer.Serialize(buildJson);
    var buildFilePath = Path.Combine(outputPath, Constants.BuildInfoFile);
    File.WriteAllText(buildFilePath, jsonContent);
  }

  /// <summary>
  /// A build for all platforms contains the libraries that NuGet packages bring for any system and processor, easily
  /// more than the marketplace accepts. Removes those that MoBro never loads.
  /// </summary>
  private static void RemoveUnusedRuntimeFiles(string buildPath)
  {
    foreach (var depsFile in Directory.GetFiles(buildPath, "*.deps.json"))
    {
      using var deps = JsonDocument.Parse(File.ReadAllText(depsFile));
      var unusedFiles = deps.RootElement.GetProperty("targets").EnumerateObject()
        .SelectMany(target => target.Value.EnumerateObject())
        .Where(library => library.Value.TryGetProperty("runtimeTargets", out _))
        .SelectMany(library => library.Value.GetProperty("runtimeTargets").EnumerateObject())
        .Where(file => !UsedRuntimes.Contains(file.Value.GetProperty("rid").GetString()))
        .Select(file => Path.Combine(buildPath, file.Name))
        // a project can exclude files from the build that are still listed here
        .Where(File.Exists);
      foreach (var file in unusedFiles) File.Delete(file);
    }

    var runtimesPath = Path.Combine(buildPath, "runtimes");
    if (!Directory.Exists(runtimesPath)) return;
    foreach (var runtimePath in Directory.GetDirectories(runtimesPath))
    {
      if (Directory.GetFiles(runtimePath, "*", SearchOption.AllDirectories).Length == 0)
      {
        Directory.Delete(runtimePath, true);
      }
    }
  }

  private static Process PublishProcess(string projectPath, string outputPath, string[] platforms)
  {
    var framework = CsprojReader.ParseTargetFramework(projectPath);
    var process = new Process();
    process.StartInfo.FileName = "dotnet";
    string[] runtime = platforms switch
    {
      [PluginPlatforms.Windows] => ["--runtime", "win-x64"],
      // MoBro does not need the app host. Without the extension .exe it would not be removed below
      [PluginPlatforms.Linux] => ["--runtime", "linux-x64", "-p:UseAppHost=false", "-p:GenerateDependencyFile=true"],
      // without a runtime, the build contains the native libraries of NuGet packages for each platform and .NET picks the
      // right ones when it loads the plugin. The empty value overrides a runtime set in the project, and
      // PublishReadyToRun does not work without a runtime. The libraries are only found with a .deps.json file, which a
      // project can turn off
      _ =>
      [
        "-p:RuntimeIdentifier=", "-p:PublishReadyToRun=false", "-p:UseAppHost=false", "-p:GenerateDependencyFile=true"
      ]
    };
    // passed as a list, so that paths containing spaces are quoted
    string[] arguments =
    [
      "publish",
      // lets projects for a Windows SDK version or with Windows Forms be built on Linux as well, no effect otherwise
      "-p:EnableWindowsTargeting=true",
      "--framework", framework,
      ..runtime,
      "--self-contained", "false",
      "--configuration", "Release",
      "-p:DebugType=None",
      "-p:DebugSymbols=false",
      "-p:GenerateRuntimeConfigurationFiles=false",
      "--output", outputPath,
      projectPath
    ];
    foreach (var argument in arguments)
    {
      process.StartInfo.ArgumentList.Add(argument);
    }

    process.StartInfo.UseShellExecute = false;
    process.StartInfo.CreateNoWindow = true;
    return process;
  }
}