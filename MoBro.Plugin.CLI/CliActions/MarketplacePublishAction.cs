using System.Net;
using MoBro.Plugin.Cli.CliArgs;
using MoBro.Plugin.Cli.Helper;
using MoBro.Plugin.Cli.Marketplace;
using MoBro.Plugin.Cli.Marketplace.Requests;
using MoBro.Plugin.Cli.Marketplace.Responses;
using MoBro.Plugin.Cli.Model;
using Refit;
using PluginDependency = MoBro.Plugin.Cli.Marketplace.Requests.PluginDependency;

namespace MoBro.Plugin.Cli.CliActions;

internal sealed class MarketplacePublishAction
{
  private static readonly string[] LogoFileNames = ["logo.svg", "logo.jpg", "logo.png"];

  private const string StorePageFileName = "marketplace.md";
  private const string InstallNoticeFileName = "install_notice.md";

  private readonly ICliConsole _cliConsole;
  private readonly IPluginMetaDataReader _pluginMetaDataReader;
  private readonly IApiClientFactory _apiClientFactory;

  public MarketplacePublishAction(
    ICliConsole cliConsole,
    IPluginMetaDataReader pluginMetaDataReader,
    IApiClientFactory apiClientFactory
  )
  {
    _cliConsole = cliConsole;
    _pluginMetaDataReader = pluginMetaDataReader;
    _apiClientFactory = apiClientFactory;
  }

  public void Invoke(MarketplacePublishArgs args)
  {
    // input validation
    if (string.IsNullOrWhiteSpace(args.Zip)) throw new Exception("Invalid path to .zip file");
    if (!File.Exists(args.Zip)) throw new Exception("File not found at: " + args.Zip);
    if (!args.Zip.EndsWith(".zip")) throw new Exception("Invalid file at: " + args.Zip);
    if (string.IsNullOrWhiteSpace(args.ApiKey)) throw new Exception("Invalid ApiKey");

    // get plugin meta data
    var meta = _cliConsole.Execute("Checking plugin .zip file",
      () => _pluginMetaDataReader.FromZip(args.Zip));
    PluginPlatforms.Print(_cliConsole, meta);

    // create api clients
    var resourceApi = _apiClientFactory.CreateMarketplaceResourceApi(args.Dev);
    var pluginApi = _apiClientFactory.CreateMarketplacePluginApi(args.Dev);
    var versionApi = _apiClientFactory.CreateMarketplacePluginVersionApi(args.Dev);

    // check marketplace for the plugin => create if not exists
    var plugin = FindPlugin(pluginApi, args.ApiKey, meta);
    if (plugin == null)
    {
      plugin = CreatePlugin(pluginApi, args.ApiKey, meta, args.Zip);
    }
    else
    {
      // check if this specific version is already published, before changing the live listing
      if (CheckVersionExists(versionApi, args.ApiKey, meta))
      {
        // TODO ask to update (include dangerous warning that old install will not see update)
        throw new Exception(
          $"Version {VersionString(meta.Version)} already exists in marketplace for plugin '{plugin.Name}'");
      }

      UpdatePluginIfChanged(pluginApi, args.ApiKey, meta, plugin);
    }

    // create resource
    var resource = CreateResource(resourceApi, args.ApiKey, args.Zip);

    // create and publish version
    PublishVersion(versionApi, args.ApiKey, meta, resource);

    // make sure the plugin is published
    if (!plugin.Published)
    {
      pluginApi.Update(args.ApiKey, plugin.Name, new UpdatePluginDto
      {
        Publish = true
      }).GetAwaiter().GetResult();
    }
  }

  private PluginVersionDto PublishVersion(IMarketplacePluginVersionApi versionApi, string apiKey,
    PluginMeta meta, ResourceDto resource)
  {
    return _cliConsole.Execute($"Publishing version {VersionString(meta.Version)} of plugin '{meta.Name}'", () =>
      versionApi.Create(apiKey, meta.Name, new CreatePluginVersionDto
      {
        Platforms = MarketplaceNames(PluginPlatforms.Supported(meta)),
        UnsupportedPlatforms = PluginPlatforms.Unsupported(meta) is { Length: > 0 } unsupported
          ? MarketplaceNames(unsupported)
          : null,
        Version = VersionString(meta.Version),
        Publish = true,
        ExternalUrl = null,
        ResourceId = resource.Id,
        MinSdk = VersionString(ToMinSdkVersion(meta.SdkVersion)),
        Dependencies = meta.Dependencies.Select(d => new PluginDependency
          {
            Name = d.Name,
            Label = d.Label,
            Description = d.Description,
            Link = d.Link,
            Version = d.Version,
            Required = d.Required
          }
        ).ToArray()
      }).GetAwaiter().GetResult());
  }

  private PluginDto? FindPlugin(IMarketplacePluginApi pluginApi, string apiKey, PluginMeta meta)
  {
    return _cliConsole.Execute(
      $"Checking marketplace for plugin '{meta.Name}'",
      () =>
      {
        var pluginResponse = pluginApi.Get(apiKey, meta.Name).GetAwaiter().GetResult();
        if (pluginResponse.IsSuccessStatusCode)
        {
          // plugin already exists in marketplace
          return pluginResponse.Content ?? throw new Exception("Failed to check for plugin");
        }

        if (pluginResponse.StatusCode != HttpStatusCode.NotFound)
        {
          // error checking for plugin marketplace
          throw pluginResponse.ToException();
        }

        return null;
      });
  }

  private void UpdatePluginIfChanged(IMarketplacePluginApi pluginApi, string apiKey, PluginMeta meta, PluginDto plugin)
  {
    // values that are not set can be null in the marketplace, but are empty in meta
    if (!string.Equals(plugin.DisplayName ?? "", meta.DisplayName) ||
        !string.Equals(plugin.Description ?? "", meta.Description) ||
        !string.Equals(plugin.HomepageUrl ?? "", meta.HomepageUrl) ||
        !string.Equals(plugin.RepositoryUrl ?? "", meta.RepositoryUrl) ||
        !plugin.Tags.SequenceEqual(meta.Tags))
    {
      _cliConsole.PrintLine("Updating plugin data");
      pluginApi.Update(apiKey, meta.Name, new UpdatePluginDto
      {
        Publish = plugin.Published,
        DisplayName = string.IsNullOrWhiteSpace(meta.DisplayName) ? null : meta.DisplayName,
        Description = string.IsNullOrWhiteSpace(meta.Description) ? null : meta.Description,
        Tags = meta.Tags.Length == 0 ? null : meta.Tags,
        HomepageUrl = string.IsNullOrWhiteSpace(meta.HomepageUrl) ? null : meta.HomepageUrl,
        RepositoryUrl = string.IsNullOrWhiteSpace(meta.RepositoryUrl) ? null : meta.RepositoryUrl,
      }).GetAwaiter().GetResult();
    }
  }

  private PluginDto CreatePlugin(IMarketplacePluginApi pluginApi, string apiKey, PluginMeta meta, string zipPath)
  {
    if (!_cliConsole.Confirm($"Plugin '{meta.Name}' does not exist in marketplace. Create?"))
    {
      throw new Exception("Plugin publish to marketplace cancelled");
    }

    // collect and check all files first, so that a wrong path does not leave a half-configured plugin behind
    var logoPath = FindOrPromptFile(zipPath, "logo", "Plugin logo (path to image, optional): ", LogoFileNames);
    var storePagePath = FindOrPromptFile(zipPath, "store page",
      "Marketplace store page (path to markdown file, optional): ", StorePageFileName);
    var installNoticePath = FindOrPromptFile(zipPath, "install notice",
      "Notice to show on first install (path to markdown file, optional): ", InstallNoticeFileName);

    var plugin = _cliConsole.Execute("Creating plugin in marketplace", () =>
    {
      return pluginApi.Create(apiKey, new CreatePluginDto
      {
        Name = meta.Name,
        DisplayName = string.IsNullOrWhiteSpace(meta.DisplayName) ? null : meta.DisplayName,
        Description = string.IsNullOrWhiteSpace(meta.Description) ? null : meta.Description,
        Tags = meta.Tags,
        HomepageUrl = string.IsNullOrWhiteSpace(meta.HomepageUrl) ? null : meta.HomepageUrl,
        RepositoryUrl = string.IsNullOrWhiteSpace(meta.RepositoryUrl) ? null : meta.RepositoryUrl,
      }).GetAwaiter().GetResult();
    });

    if (logoPath != null)
    {
      _cliConsole.Execute("Setting plugin logo", () =>
      {
        using var fileStream = File.OpenRead(logoPath);
        var streamPart = new StreamPart(fileStream, Path.GetFileName(logoPath));
        pluginApi.SetLogo(apiKey, meta.Name, streamPart).GetAwaiter().GetResult();
      });
    }

    if (storePagePath != null)
    {
      _cliConsole.Execute("Setting marketplace store page", () =>
        pluginApi.SetStorePage(apiKey, meta.Name, File.ReadAllText(storePagePath)).GetAwaiter().GetResult());
    }

    if (installNoticePath != null)
    {
      _cliConsole.Execute("Setting marketplace install notice", () =>
        pluginApi.SetInstallNotice(apiKey, meta.Name, File.ReadAllText(installNoticePath)).GetAwaiter().GetResult());
    }

    return plugin;
  }

  private string? FindOrPromptFile(string zipPath, string label, string prompt, params string[] fileNames)
  {
    var rootDir = Path.GetDirectoryName(Path.GetFullPath(zipPath)) ?? "";
    var existing = fileNames.Select(fileName => Path.Combine(rootDir, fileName)).FirstOrDefault(File.Exists);
    if (existing != null)
    {
      _cliConsole.PrintLine($"Using existing {label} found at '{existing}'");
      return existing;
    }

    var path = _cliConsole.Prompt(prompt);
    if (string.IsNullOrWhiteSpace(path)) return null;
    if (!File.Exists(path)) throw new Exception($"Specified {label} file does not exist: {path}");
    return path;
  }

  private ResourceDto CreateResource(IMarketplaceResourceApi resourceApi, string apiKey, string file)
  {
    return _cliConsole.Execute("Uploading plugin", () =>
    {
      using var fileStream = File.OpenRead(file);
      var streamPart = new StreamPart(fileStream, Path.GetFileName(file), "application/zip");
      return resourceApi.Create(apiKey, streamPart).GetAwaiter().GetResult();
    });
  }

  private bool CheckVersionExists(IMarketplacePluginVersionApi versionApi, string apiKey, PluginMeta meta)
  {
    // a version can exist for only one of the platforms
    return _cliConsole.Execute($"Checking marketplace for version {VersionString(meta.Version)}", () =>
      MarketplaceNames(PluginPlatforms.Supported(meta)).Any(platform =>
      {
        var versionResponse =
          versionApi.Get(apiKey, meta.Name, platform, VersionString(meta.Version)).GetAwaiter().GetResult();
        if (versionResponse.IsSuccessStatusCode)
        {
          return true;
        }

        if (versionResponse.StatusCode == HttpStatusCode.NotFound)
        {
          return false;
        }

        throw versionResponse.ToException();
      }));
  }

  private static string[] MarketplaceNames(string[] platforms) =>
    platforms.Select(platform => platform.ToUpperInvariant()).ToArray();

  private static string VersionString(Version version) => $"{version.Major}.{version.Minor}.{version.Build}";

  private static Version ToMinSdkVersion(Version sdkVersion) => new(sdkVersion.Major, sdkVersion.Minor, 0);
}