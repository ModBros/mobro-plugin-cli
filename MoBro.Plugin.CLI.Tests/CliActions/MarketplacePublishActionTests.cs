using System.Net;
using MoBro.Plugin.Cli.CliActions;
using MoBro.Plugin.Cli.CliArgs;
using MoBro.Plugin.Cli.Helper;
using MoBro.Plugin.Cli.Marketplace;
using MoBro.Plugin.Cli.Marketplace.Requests;
using MoBro.Plugin.Cli.Marketplace.Responses;
using MoBro.Plugin.Cli.Model;
using Moq;
using Refit;
using Xunit;
using PluginDependency = MoBro.Plugin.Cli.Model.PluginDependency;

namespace MoBro.Plugin.CLI.Tests.CliActions;

public class MarketplacePublishActionTests
{
  private readonly Mock<ICliConsole> _cliConsoleMock = new();
  private readonly Mock<IPluginMetaDataReader> _metaReaderMock = new();
  private readonly Mock<IApiClientFactory> _apiClientFactoryMock = new();
  private readonly Mock<IMarketplacePluginApi> _pluginApiMock = new();
  private readonly Mock<IMarketplacePluginVersionApi> _versionApiMock = new();
  private readonly Mock<IMarketplaceResourceApi> _resourceApiMock = new();
  private readonly MarketplacePublishAction _sut;

  public MarketplacePublishActionTests()
  {
    _apiClientFactoryMock.Setup(x => x.CreateMarketplacePluginApi(It.IsAny<bool>())).Returns(_pluginApiMock.Object);
    _apiClientFactoryMock.Setup(x => x.CreateMarketplacePluginVersionApi(It.IsAny<bool>())).Returns(_versionApiMock.Object);
    _apiClientFactoryMock.Setup(x => x.CreateMarketplaceResourceApi(It.IsAny<bool>())).Returns(_resourceApiMock.Object);

    _sut = new MarketplacePublishAction(_cliConsoleMock.Object, _metaReaderMock.Object, _apiClientFactoryMock.Object);

    // Default setup for CliConsole.Execute to run the action/func
    _cliConsoleMock.Setup(x => x.Execute(It.IsAny<string>(), It.IsAny<Action>()))
      .Callback<string, Action>((_, action) => action());
    _cliConsoleMock.Setup(x => x.Execute(It.IsAny<string>(), It.IsAny<Func<PluginDto?>>()))
      .Returns<string, Func<PluginDto?>>((_, func) => func());
    _cliConsoleMock.Setup(x => x.Execute(It.IsAny<string>(), It.IsAny<Func<PluginMeta>>()))
      .Returns<string, Func<PluginMeta>>((_, func) => func());
    _cliConsoleMock.Setup(x => x.Execute(It.IsAny<string>(), It.IsAny<Func<ResourceDto>>()))
      .Returns<string, Func<ResourceDto>>((_, func) => func());
    _cliConsoleMock.Setup(x => x.Execute(It.IsAny<string>(), It.IsAny<Func<PluginVersionDto>>()))
      .Returns<string, Func<PluginVersionDto>>((_, func) => func());
    _cliConsoleMock.Setup(x => x.Execute(It.IsAny<string>(), It.IsAny<Func<bool>>()))
      .Returns<string, Func<bool>>((_, func) => func());
  }

  [Fact]
  public void Invoke_ShouldPublishNewPlugin_WhenPluginDoesNotExist()
  {
    // Arrange
    var tempFile = Path.GetTempFileName() + ".zip";
    File.WriteAllText(tempFile, "dummy zip");
    var args = new MarketplacePublishArgs { Zip = tempFile, ApiKey = "key" };

    var meta = new PluginMeta(
      "test-plugin", "Display Name", "Description", "Assembly",
      "http://home", "http://repo", ["tag1"], new Version(1, 0, 0),
      new Version(2, 0, 0), Array.Empty<PluginDependency>());

    _metaReaderMock.Setup(x => x.FromZip(args.Zip)).Returns(meta);

    // Get plugin returns 404
    var getPluginResponseMock = new Mock<IApiResponse<PluginDto>>();
    getPluginResponseMock.SetupGet(x => x.IsSuccessStatusCode).Returns(false);
    getPluginResponseMock.SetupGet(x => x.StatusCode).Returns(HttpStatusCode.NotFound);
    _pluginApiMock.Setup(x => x.Get(args.ApiKey, meta.Name)).ReturnsAsync(getPluginResponseMock.Object);

    // Confirm creation
    _cliConsoleMock.Setup(x => x.Confirm(It.IsAny<string>())).Returns(true);

    // Create plugin
    var pluginDto = new PluginDto { Name = meta.Name, Version = new Dictionary<string, string>(), Published = false };
    _pluginApiMock.Setup(x => x.Create(args.ApiKey, It.IsAny<CreatePluginDto>())).ReturnsAsync(pluginDto);

    // Check version exists returns 404
    var getVersionResponseMock = new Mock<IApiResponse<PluginVersionDto>>();
    getVersionResponseMock.SetupGet(x => x.IsSuccessStatusCode).Returns(false);
    getVersionResponseMock.SetupGet(x => x.StatusCode).Returns(HttpStatusCode.NotFound);
    _versionApiMock.Setup(x => x.Get(args.ApiKey, meta.Name, "WINDOWS", "1.0.0")).ReturnsAsync(getVersionResponseMock.Object);

    // Create resource
    var resourceDto = new ResourceDto { Id = "res-id", FileName = "file.zip", Bytes = 100, Md5 = "md5", Sha256 = "sha256" };
    _resourceApiMock.Setup(x => x.Create(args.ApiKey, It.IsAny<StreamPart>())).ReturnsAsync(resourceDto);

    // Publish version
    var versionDto = new PluginVersionDto { PluginName = meta.Name, Platforms = new[] { "WINDOWS" }, Version = "1.0.0" };
    _versionApiMock.Setup(x => x.Create(args.ApiKey, meta.Name, It.IsAny<CreatePluginVersionDto>())).ReturnsAsync(versionDto);

    // No prompts for logo, store page, etc (empty string returns)
    _cliConsoleMock.Setup(x => x.Prompt(It.IsAny<string>())).Returns("");

    try
    {
      // Act
      _sut.Invoke(args);

      // Assert
      _pluginApiMock.Verify(x => x.Create(args.ApiKey, It.Is<CreatePluginDto>(d => d.Name == meta.Name)), Times.Once);
      _resourceApiMock.Verify(x => x.Create(args.ApiKey, It.IsAny<StreamPart>()), Times.Once);
      _versionApiMock.Verify(x => x.Create(args.ApiKey, meta.Name, It.Is<CreatePluginVersionDto>(v => v.Version == "1.0.0")), Times.Once);
      // Since initial plugin.Published was false, it should call Update to publish
      _pluginApiMock.Verify(x => x.Update(args.ApiKey, meta.Name, It.Is<UpdatePluginDto>(u => u.Publish == true)), Times.Once);
    }
    finally
    {
      if (File.Exists(tempFile)) File.Delete(tempFile);
    }
  }

  [Fact]
  public void Invoke_ShouldAutoUseExistingLogo_WhenLogoFileExistsNextToZip()
  {
    // Arrange
    var tempDir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName())).FullName;
    var tempFile = Path.Combine(tempDir, "plugin.zip");
    File.WriteAllText(tempFile, "dummy zip");
    var logoFile = Path.Combine(tempDir, "logo.png");
    File.WriteAllText(logoFile, "dummy logo");
    var args = new MarketplacePublishArgs { Zip = tempFile, ApiKey = "key" };

    var meta = new PluginMeta(
      "test-plugin", "Display Name", "Description", "Assembly",
      "http://home", "http://repo", ["tag1"], new Version(1, 0, 0),
      new Version(2, 0, 0), Array.Empty<PluginDependency>());

    _metaReaderMock.Setup(x => x.FromZip(args.Zip)).Returns(meta);

    // Get plugin returns 404
    var getPluginResponseMock = new Mock<IApiResponse<PluginDto>>();
    getPluginResponseMock.SetupGet(x => x.IsSuccessStatusCode).Returns(false);
    getPluginResponseMock.SetupGet(x => x.StatusCode).Returns(HttpStatusCode.NotFound);
    _pluginApiMock.Setup(x => x.Get(args.ApiKey, meta.Name)).ReturnsAsync(getPluginResponseMock.Object);

    // Confirm creation
    _cliConsoleMock.Setup(x => x.Confirm(It.IsAny<string>())).Returns(true);

    // Create plugin
    var pluginDto = new PluginDto { Name = meta.Name, Version = new Dictionary<string, string>(), Published = false };
    _pluginApiMock.Setup(x => x.Create(args.ApiKey, It.IsAny<CreatePluginDto>())).ReturnsAsync(pluginDto);

    // Check version exists returns 404
    var getVersionResponseMock = new Mock<IApiResponse<PluginVersionDto>>();
    getVersionResponseMock.SetupGet(x => x.IsSuccessStatusCode).Returns(false);
    getVersionResponseMock.SetupGet(x => x.StatusCode).Returns(HttpStatusCode.NotFound);
    _versionApiMock.Setup(x => x.Get(args.ApiKey, meta.Name, "WINDOWS", "1.0.0")).ReturnsAsync(getVersionResponseMock.Object);

    // Create resource
    var resourceDto = new ResourceDto { Id = "res-id", FileName = "file.zip", Bytes = 100, Md5 = "md5", Sha256 = "sha256" };
    _resourceApiMock.Setup(x => x.Create(args.ApiKey, It.IsAny<StreamPart>())).ReturnsAsync(resourceDto);

    // Publish version
    var versionDto = new PluginVersionDto { PluginName = meta.Name, Platforms = new[] { "WINDOWS" }, Version = "1.0.0" };
    _versionApiMock.Setup(x => x.Create(args.ApiKey, meta.Name, It.IsAny<CreatePluginVersionDto>())).ReturnsAsync(versionDto);

    // No prompts for store page, install notice (empty string returns)
    _cliConsoleMock.Setup(x => x.Prompt(It.IsAny<string>())).Returns("");

    try
    {
      // Act
      _sut.Invoke(args);

      // Assert
      _pluginApiMock.Verify(
        x => x.SetLogo(args.ApiKey, meta.Name, It.Is<StreamPart>(s => s.FileName == "logo.png")), Times.Once);
      // The logo prompt should never be shown since an existing logo file was found automatically
      _cliConsoleMock.Verify(x => x.Prompt(It.Is<string>(p => p.Contains("logo"))), Times.Never);
    }
    finally
    {
      Directory.Delete(tempDir, true);
    }
  }

  [Fact]
  public void Invoke_ShouldPromptForLogo_WhenNoLogoFileExistsNextToZip()
  {
    // Arrange
    var tempFile = Path.GetTempFileName() + ".zip";
    File.WriteAllText(tempFile, "dummy zip");
    var args = new MarketplacePublishArgs { Zip = tempFile, ApiKey = "key" };

    var meta = new PluginMeta(
      "test-plugin", "Display Name", "Description", "Assembly",
      "http://home", "http://repo", ["tag1"], new Version(1, 0, 0),
      new Version(2, 0, 0), Array.Empty<PluginDependency>());

    _metaReaderMock.Setup(x => x.FromZip(args.Zip)).Returns(meta);

    // Get plugin returns 404
    var getPluginResponseMock = new Mock<IApiResponse<PluginDto>>();
    getPluginResponseMock.SetupGet(x => x.IsSuccessStatusCode).Returns(false);
    getPluginResponseMock.SetupGet(x => x.StatusCode).Returns(HttpStatusCode.NotFound);
    _pluginApiMock.Setup(x => x.Get(args.ApiKey, meta.Name)).ReturnsAsync(getPluginResponseMock.Object);

    // Confirm creation
    _cliConsoleMock.Setup(x => x.Confirm(It.IsAny<string>())).Returns(true);

    // Create plugin
    var pluginDto = new PluginDto { Name = meta.Name, Version = new Dictionary<string, string>(), Published = false };
    _pluginApiMock.Setup(x => x.Create(args.ApiKey, It.IsAny<CreatePluginDto>())).ReturnsAsync(pluginDto);

    // Check version exists returns 404
    var getVersionResponseMock = new Mock<IApiResponse<PluginVersionDto>>();
    getVersionResponseMock.SetupGet(x => x.IsSuccessStatusCode).Returns(false);
    getVersionResponseMock.SetupGet(x => x.StatusCode).Returns(HttpStatusCode.NotFound);
    _versionApiMock.Setup(x => x.Get(args.ApiKey, meta.Name, "WINDOWS", "1.0.0")).ReturnsAsync(getVersionResponseMock.Object);

    // Create resource
    var resourceDto = new ResourceDto { Id = "res-id", FileName = "file.zip", Bytes = 100, Md5 = "md5", Sha256 = "sha256" };
    _resourceApiMock.Setup(x => x.Create(args.ApiKey, It.IsAny<StreamPart>())).ReturnsAsync(resourceDto);

    // Publish version
    var versionDto = new PluginVersionDto { PluginName = meta.Name, Platforms = new[] { "WINDOWS" }, Version = "1.0.0" };
    _versionApiMock.Setup(x => x.Create(args.ApiKey, meta.Name, It.IsAny<CreatePluginVersionDto>())).ReturnsAsync(versionDto);

    // No prompts for logo, store page, etc (empty string returns)
    _cliConsoleMock.Setup(x => x.Prompt(It.IsAny<string>())).Returns("");

    try
    {
      // Act
      _sut.Invoke(args);

      // Assert
      _cliConsoleMock.Verify(x => x.Prompt(It.Is<string>(p => p.Contains("logo"))), Times.Once);
      _pluginApiMock.Verify(x => x.SetLogo(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<StreamPart>()), Times.Never);
    }
    finally
    {
      if (File.Exists(tempFile)) File.Delete(tempFile);
    }
  }

  [Fact]
  public void Invoke_ShouldAutoUseExistingStorePage_WhenMarketplaceMdFileExistsNextToZip()
  {
    // Arrange
    var tempDir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName())).FullName;
    var tempFile = Path.Combine(tempDir, "plugin.zip");
    File.WriteAllText(tempFile, "dummy zip");
    var storePageFile = Path.Combine(tempDir, "marketplace.md");
    File.WriteAllText(storePageFile, "# Store page content");
    var args = new MarketplacePublishArgs { Zip = tempFile, ApiKey = "key" };

    var meta = new PluginMeta(
      "test-plugin", "Display Name", "Description", "Assembly",
      "http://home", "http://repo", ["tag1"], new Version(1, 0, 0),
      new Version(2, 0, 0), Array.Empty<PluginDependency>());

    _metaReaderMock.Setup(x => x.FromZip(args.Zip)).Returns(meta);

    // Get plugin returns 404
    var getPluginResponseMock = new Mock<IApiResponse<PluginDto>>();
    getPluginResponseMock.SetupGet(x => x.IsSuccessStatusCode).Returns(false);
    getPluginResponseMock.SetupGet(x => x.StatusCode).Returns(HttpStatusCode.NotFound);
    _pluginApiMock.Setup(x => x.Get(args.ApiKey, meta.Name)).ReturnsAsync(getPluginResponseMock.Object);

    // Confirm creation
    _cliConsoleMock.Setup(x => x.Confirm(It.IsAny<string>())).Returns(true);

    // Create plugin
    var pluginDto = new PluginDto { Name = meta.Name, Version = new Dictionary<string, string>(), Published = false };
    _pluginApiMock.Setup(x => x.Create(args.ApiKey, It.IsAny<CreatePluginDto>())).ReturnsAsync(pluginDto);

    // Check version exists returns 404
    var getVersionResponseMock = new Mock<IApiResponse<PluginVersionDto>>();
    getVersionResponseMock.SetupGet(x => x.IsSuccessStatusCode).Returns(false);
    getVersionResponseMock.SetupGet(x => x.StatusCode).Returns(HttpStatusCode.NotFound);
    _versionApiMock.Setup(x => x.Get(args.ApiKey, meta.Name, "WINDOWS", "1.0.0")).ReturnsAsync(getVersionResponseMock.Object);

    // Create resource
    var resourceDto = new ResourceDto { Id = "res-id", FileName = "file.zip", Bytes = 100, Md5 = "md5", Sha256 = "sha256" };
    _resourceApiMock.Setup(x => x.Create(args.ApiKey, It.IsAny<StreamPart>())).ReturnsAsync(resourceDto);

    // Publish version
    var versionDto = new PluginVersionDto { PluginName = meta.Name, Platforms = new[] { "WINDOWS" }, Version = "1.0.0" };
    _versionApiMock.Setup(x => x.Create(args.ApiKey, meta.Name, It.IsAny<CreatePluginVersionDto>())).ReturnsAsync(versionDto);

    // No prompts for logo, install notice (empty string returns)
    _cliConsoleMock.Setup(x => x.Prompt(It.IsAny<string>())).Returns("");

    try
    {
      // Act
      _sut.Invoke(args);

      // Assert
      _pluginApiMock.Verify(x => x.SetStorePage(args.ApiKey, meta.Name, "# Store page content"), Times.Once);
      // The store page prompt should never be shown since an existing marketplace.md file was found automatically
      _cliConsoleMock.Verify(x => x.Prompt(It.Is<string>(p => p.Contains("store page"))), Times.Never);
    }
    finally
    {
      Directory.Delete(tempDir, true);
    }
  }

  [Fact]
  public void Invoke_ShouldPromptForStorePage_WhenNoMarketplaceMdFileExistsNextToZip()
  {
    // Arrange
    var tempFile = Path.GetTempFileName() + ".zip";
    File.WriteAllText(tempFile, "dummy zip");
    var args = new MarketplacePublishArgs { Zip = tempFile, ApiKey = "key" };

    var meta = new PluginMeta(
      "test-plugin", "Display Name", "Description", "Assembly",
      "http://home", "http://repo", ["tag1"], new Version(1, 0, 0),
      new Version(2, 0, 0), Array.Empty<PluginDependency>());

    _metaReaderMock.Setup(x => x.FromZip(args.Zip)).Returns(meta);

    // Get plugin returns 404
    var getPluginResponseMock = new Mock<IApiResponse<PluginDto>>();
    getPluginResponseMock.SetupGet(x => x.IsSuccessStatusCode).Returns(false);
    getPluginResponseMock.SetupGet(x => x.StatusCode).Returns(HttpStatusCode.NotFound);
    _pluginApiMock.Setup(x => x.Get(args.ApiKey, meta.Name)).ReturnsAsync(getPluginResponseMock.Object);

    // Confirm creation
    _cliConsoleMock.Setup(x => x.Confirm(It.IsAny<string>())).Returns(true);

    // Create plugin
    var pluginDto = new PluginDto { Name = meta.Name, Version = new Dictionary<string, string>(), Published = false };
    _pluginApiMock.Setup(x => x.Create(args.ApiKey, It.IsAny<CreatePluginDto>())).ReturnsAsync(pluginDto);

    // Check version exists returns 404
    var getVersionResponseMock = new Mock<IApiResponse<PluginVersionDto>>();
    getVersionResponseMock.SetupGet(x => x.IsSuccessStatusCode).Returns(false);
    getVersionResponseMock.SetupGet(x => x.StatusCode).Returns(HttpStatusCode.NotFound);
    _versionApiMock.Setup(x => x.Get(args.ApiKey, meta.Name, "WINDOWS", "1.0.0")).ReturnsAsync(getVersionResponseMock.Object);

    // Create resource
    var resourceDto = new ResourceDto { Id = "res-id", FileName = "file.zip", Bytes = 100, Md5 = "md5", Sha256 = "sha256" };
    _resourceApiMock.Setup(x => x.Create(args.ApiKey, It.IsAny<StreamPart>())).ReturnsAsync(resourceDto);

    // Publish version
    var versionDto = new PluginVersionDto { PluginName = meta.Name, Platforms = new[] { "WINDOWS" }, Version = "1.0.0" };
    _versionApiMock.Setup(x => x.Create(args.ApiKey, meta.Name, It.IsAny<CreatePluginVersionDto>())).ReturnsAsync(versionDto);

    // No prompts for logo, store page, etc (empty string returns)
    _cliConsoleMock.Setup(x => x.Prompt(It.IsAny<string>())).Returns("");

    try
    {
      // Act
      _sut.Invoke(args);

      // Assert
      _cliConsoleMock.Verify(x => x.Prompt(It.Is<string>(p => p.Contains("store page"))), Times.Once);
      _pluginApiMock.Verify(x => x.SetStorePage(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }
    finally
    {
      if (File.Exists(tempFile)) File.Delete(tempFile);
    }
  }

  [Fact]
  public void Invoke_ShouldAutoUseExistingInstallNotice_WhenInstallNoticeMdFileExistsNextToZip()
  {
    // Arrange
    var tempDir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName())).FullName;
    var tempFile = Path.Combine(tempDir, "plugin.zip");
    File.WriteAllText(tempFile, "dummy zip");
    var installNoticeFile = Path.Combine(tempDir, "install_notice.md");
    File.WriteAllText(installNoticeFile, "# Install notice content");
    var args = new MarketplacePublishArgs { Zip = tempFile, ApiKey = "key" };

    var meta = new PluginMeta(
      "test-plugin", "Display Name", "Description", "Assembly",
      "http://home", "http://repo", ["tag1"], new Version(1, 0, 0),
      new Version(2, 0, 0), Array.Empty<PluginDependency>());

    _metaReaderMock.Setup(x => x.FromZip(args.Zip)).Returns(meta);

    // Get plugin returns 404
    var getPluginResponseMock = new Mock<IApiResponse<PluginDto>>();
    getPluginResponseMock.SetupGet(x => x.IsSuccessStatusCode).Returns(false);
    getPluginResponseMock.SetupGet(x => x.StatusCode).Returns(HttpStatusCode.NotFound);
    _pluginApiMock.Setup(x => x.Get(args.ApiKey, meta.Name)).ReturnsAsync(getPluginResponseMock.Object);

    // Confirm creation
    _cliConsoleMock.Setup(x => x.Confirm(It.IsAny<string>())).Returns(true);

    // Create plugin
    var pluginDto = new PluginDto { Name = meta.Name, Version = new Dictionary<string, string>(), Published = false };
    _pluginApiMock.Setup(x => x.Create(args.ApiKey, It.IsAny<CreatePluginDto>())).ReturnsAsync(pluginDto);

    // Check version exists returns 404
    var getVersionResponseMock = new Mock<IApiResponse<PluginVersionDto>>();
    getVersionResponseMock.SetupGet(x => x.IsSuccessStatusCode).Returns(false);
    getVersionResponseMock.SetupGet(x => x.StatusCode).Returns(HttpStatusCode.NotFound);
    _versionApiMock.Setup(x => x.Get(args.ApiKey, meta.Name, "WINDOWS", "1.0.0")).ReturnsAsync(getVersionResponseMock.Object);

    // Create resource
    var resourceDto = new ResourceDto { Id = "res-id", FileName = "file.zip", Bytes = 100, Md5 = "md5", Sha256 = "sha256" };
    _resourceApiMock.Setup(x => x.Create(args.ApiKey, It.IsAny<StreamPart>())).ReturnsAsync(resourceDto);

    // Publish version
    var versionDto = new PluginVersionDto { PluginName = meta.Name, Platforms = new[] { "WINDOWS" }, Version = "1.0.0" };
    _versionApiMock.Setup(x => x.Create(args.ApiKey, meta.Name, It.IsAny<CreatePluginVersionDto>())).ReturnsAsync(versionDto);

    // No prompts for logo, store page (empty string returns)
    _cliConsoleMock.Setup(x => x.Prompt(It.IsAny<string>())).Returns("");

    try
    {
      // Act
      _sut.Invoke(args);

      // Assert
      _pluginApiMock.Verify(x => x.SetInstallNotice(args.ApiKey, meta.Name, "# Install notice content"), Times.Once);
      // The install notice prompt should never be shown since an existing install_notice.md file was found automatically
      _cliConsoleMock.Verify(x => x.Prompt(It.Is<string>(p => p.Contains("first install"))), Times.Never);
    }
    finally
    {
      Directory.Delete(tempDir, true);
    }
  }

  [Fact]
  public void Invoke_ShouldPromptForInstallNotice_WhenNoInstallNoticeMdFileExistsNextToZip()
  {
    // Arrange
    var tempFile = Path.GetTempFileName() + ".zip";
    File.WriteAllText(tempFile, "dummy zip");
    var args = new MarketplacePublishArgs { Zip = tempFile, ApiKey = "key" };

    var meta = new PluginMeta(
      "test-plugin", "Display Name", "Description", "Assembly",
      "http://home", "http://repo", ["tag1"], new Version(1, 0, 0),
      new Version(2, 0, 0), Array.Empty<PluginDependency>());

    _metaReaderMock.Setup(x => x.FromZip(args.Zip)).Returns(meta);

    // Get plugin returns 404
    var getPluginResponseMock = new Mock<IApiResponse<PluginDto>>();
    getPluginResponseMock.SetupGet(x => x.IsSuccessStatusCode).Returns(false);
    getPluginResponseMock.SetupGet(x => x.StatusCode).Returns(HttpStatusCode.NotFound);
    _pluginApiMock.Setup(x => x.Get(args.ApiKey, meta.Name)).ReturnsAsync(getPluginResponseMock.Object);

    // Confirm creation
    _cliConsoleMock.Setup(x => x.Confirm(It.IsAny<string>())).Returns(true);

    // Create plugin
    var pluginDto = new PluginDto { Name = meta.Name, Version = new Dictionary<string, string>(), Published = false };
    _pluginApiMock.Setup(x => x.Create(args.ApiKey, It.IsAny<CreatePluginDto>())).ReturnsAsync(pluginDto);

    // Check version exists returns 404
    var getVersionResponseMock = new Mock<IApiResponse<PluginVersionDto>>();
    getVersionResponseMock.SetupGet(x => x.IsSuccessStatusCode).Returns(false);
    getVersionResponseMock.SetupGet(x => x.StatusCode).Returns(HttpStatusCode.NotFound);
    _versionApiMock.Setup(x => x.Get(args.ApiKey, meta.Name, "WINDOWS", "1.0.0")).ReturnsAsync(getVersionResponseMock.Object);

    // Create resource
    var resourceDto = new ResourceDto { Id = "res-id", FileName = "file.zip", Bytes = 100, Md5 = "md5", Sha256 = "sha256" };
    _resourceApiMock.Setup(x => x.Create(args.ApiKey, It.IsAny<StreamPart>())).ReturnsAsync(resourceDto);

    // Publish version
    var versionDto = new PluginVersionDto { PluginName = meta.Name, Platforms = new[] { "WINDOWS" }, Version = "1.0.0" };
    _versionApiMock.Setup(x => x.Create(args.ApiKey, meta.Name, It.IsAny<CreatePluginVersionDto>())).ReturnsAsync(versionDto);

    // No prompts for logo, store page, install notice, etc (empty string returns)
    _cliConsoleMock.Setup(x => x.Prompt(It.IsAny<string>())).Returns("");

    try
    {
      // Act
      _sut.Invoke(args);

      // Assert
      _cliConsoleMock.Verify(x => x.Prompt(It.Is<string>(p => p.Contains("first install"))), Times.Once);
      _pluginApiMock.Verify(x => x.SetInstallNotice(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }
    finally
    {
      if (File.Exists(tempFile)) File.Delete(tempFile);
    }
  }

  [Theory]
  [InlineData("logo")]
  [InlineData("store page")]
  [InlineData("first install")]
  public void Invoke_ShouldNotCreatePlugin_WhenPromptedFileDoesNotExist(string prompt)
  {
    // Arrange
    var tempDir = Directory.CreateTempSubdirectory().FullName;
    var args = new MarketplacePublishArgs { Zip = Path.Combine(tempDir, "plugin.zip"), ApiKey = "key" };
    File.WriteAllText(args.Zip, "dummy zip");

    var meta = new PluginMeta(
      "test-plugin", "Display Name", "Description", "Assembly",
      "http://home", "http://repo", ["tag1"], new Version(1, 0, 0),
      new Version(2, 0, 0), Array.Empty<PluginDependency>());
    _metaReaderMock.Setup(x => x.FromZip(args.Zip)).Returns(meta);

    var getPluginResponseMock = new Mock<IApiResponse<PluginDto>>();
    getPluginResponseMock.SetupGet(x => x.StatusCode).Returns(HttpStatusCode.NotFound);
    _pluginApiMock.Setup(x => x.Get(args.ApiKey, meta.Name)).ReturnsAsync(getPluginResponseMock.Object);

    _cliConsoleMock.Setup(x => x.Confirm(It.IsAny<string>())).Returns(true);
    _cliConsoleMock.Setup(x => x.Prompt(It.Is<string>(p => p.Contains(prompt))))
      .Returns(Path.Combine(tempDir, "missing"));

    try
    {
      // Act & Assert
      var ex = Assert.Throws<Exception>(() => _sut.Invoke(args));
      Assert.Contains("does not exist", ex.Message);
      _pluginApiMock.Verify(x => x.Create(It.IsAny<string>(), It.IsAny<CreatePluginDto>()), Times.Never);
    }
    finally
    {
      Directory.Delete(tempDir, true);
    }
  }

  [Fact]
  public void Invoke_ShouldThrow_WhenVersionAlreadyExists()
  {
    // Arrange
    var tempFile = Path.GetTempFileName() + ".zip";
    File.WriteAllText(tempFile, "dummy zip");
    var args = new MarketplacePublishArgs { Zip = tempFile, ApiKey = "key" };

    var meta = new PluginMeta(
      "test-plugin", "Display Name", "Description", "Assembly",
      "http://home", "http://repo", ["tag1"], new Version(1, 0, 0),
      new Version(2, 0, 0), Array.Empty<PluginDependency>());

    _metaReaderMock.Setup(x => x.FromZip(args.Zip)).Returns(meta);

    // Plugin exists
    var pluginDto = new PluginDto { Name = meta.Name, Version = new Dictionary<string, string>(), Published = true };
    var getPluginResponseMock = new Mock<IApiResponse<PluginDto>>();
    getPluginResponseMock.SetupGet(x => x.IsSuccessStatusCode).Returns(true);
    getPluginResponseMock.SetupGet(x => x.Content).Returns(pluginDto);
    _pluginApiMock.Setup(x => x.Get(args.ApiKey, meta.Name)).ReturnsAsync(getPluginResponseMock.Object);

    // Version exists
    var getVersionResponseMock = new Mock<IApiResponse<PluginVersionDto>>();
    getVersionResponseMock.SetupGet(x => x.IsSuccessStatusCode).Returns(true);
    _versionApiMock.Setup(x => x.Get(args.ApiKey, meta.Name, "WINDOWS", "1.0.0")).ReturnsAsync(getVersionResponseMock.Object);

    try
    {
      // Act & Assert
      var ex = Assert.Throws<Exception>(() => _sut.Invoke(args));
      Assert.Contains("already exists", ex.Message);
      // a rejected publish must not touch the live listing, even though its data differs from the .zip
      _pluginApiMock.Verify(
        x => x.Update(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<UpdatePluginDto>()), Times.Never);
    }
    finally
    {
      if (File.Exists(tempFile)) File.Delete(tempFile);
    }
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  public void Invoke_ShouldNotUpdatePluginData_WhenNothingChanged(string? emptyValue)
  {
    // the plugin has no homepage and repository, which the marketplace may return as null
    var meta = CreateMeta() with { HomepageUrl = "", RepositoryUrl = "" };
    SetupExistingPlugin(meta, new PluginDto
    {
      Name = meta.Name, Version = new Dictionary<string, string>(), Published = true, DisplayName = meta.DisplayName,
      Description = meta.Description, Tags = ["tag1"], HomepageUrl = emptyValue, RepositoryUrl = emptyValue
    });

    InvokeWithZip(meta);

    _pluginApiMock.Verify(
      x => x.Update(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<UpdatePluginDto>()), Times.Never);
    _versionApiMock.Verify(x => x.Create("key", meta.Name, It.IsAny<CreatePluginVersionDto>()), Times.Once);
  }

  [Fact]
  public void Invoke_ShouldUpdateDataAndPublishVersion_WhenExistingPluginChanged()
  {
    var meta = CreateMeta() with
    {
      Dependencies = [new PluginDependency("dep", "Dep Label", "Dep Description", "http://dep", "3.2.1", true)]
    };
    SetupExistingPlugin(meta, new PluginDto
    {
      Name = meta.Name, Version = new Dictionary<string, string>(), Published = true, DisplayName = "Old Name"
    });

    InvokeWithZip(meta);

    _pluginApiMock.Verify(
      x => x.Update(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<UpdatePluginDto>()), Times.Once);
    _pluginApiMock.Verify(x => x.Update("key", meta.Name, It.Is<UpdatePluginDto>(d =>
      d.Publish &&
      d.DisplayName == "Display Name" &&
      d.Description == "Description" &&
      d.HomepageUrl == "http://home" &&
      d.RepositoryUrl == "http://repo" &&
      d.Tags!.Single() == "tag1"
    )), Times.Once);
    _versionApiMock.Verify(x => x.Create("key", meta.Name, It.Is<CreatePluginVersionDto>(v =>
      v.Version == "1.0.0" &&
      v.MinSdk == "2.3.0" &&
      v.ResourceId == "res-id" &&
      v.Dependencies!.Single().Name == "dep" &&
      v.Dependencies!.Single().Label == "Dep Label" &&
      v.Dependencies!.Single().Description == "Dep Description" &&
      v.Dependencies!.Single().Link == "http://dep" &&
      v.Dependencies!.Single().Version == "3.2.1" &&
      v.Dependencies!.Single().Required == true
    )), Times.Once);
  }

  [Fact]
  public void Invoke_ShouldKeepMarketplaceTags_WhenPluginHasNoTags()
  {
    // the tags may have been set by marketplace-update-info => null leaves them unchanged, an empty list removes them
    var meta = CreateMeta() with { Tags = [] };
    SetupExistingPlugin(meta, new PluginDto
    {
      Name = meta.Name, Version = new Dictionary<string, string>(), Published = true, DisplayName = "Old Name",
      Tags = ["hardware"]
    });

    InvokeWithZip(meta);

    _pluginApiMock.Verify(
      x => x.Update("key", meta.Name, It.Is<UpdatePluginDto>(d => d.DisplayName == "Display Name" && d.Tags == null)),
      Times.Once);
  }

  [Theory]
  [InlineData(HttpStatusCode.Unauthorized)]
  [InlineData(HttpStatusCode.InternalServerError)]
  public void Invoke_ShouldNotOfferToCreatePlugin_WhenPluginCheckFails(HttpStatusCode status)
  {
    var meta = CreateMeta();
    var responseMock = new Mock<IApiResponse<PluginDto>>();
    responseMock.SetupGet(x => x.StatusCode).Returns(status);
    _pluginApiMock.Setup(x => x.Get("key", meta.Name)).ReturnsAsync(responseMock.Object);

    var ex = Assert.Throws<Exception>(() => InvokeWithZip(meta));

    Assert.Contains(((int)status).ToString(), ex.Message);
    _cliConsoleMock.Verify(x => x.Confirm(It.IsAny<string>()), Times.Never);
  }

  [Fact]
  public void Invoke_ShouldChangeNothing_WhenVersionCheckFails()
  {
    var meta = CreateMeta();
    SetupExistingPlugin(meta, new PluginDto { Name = meta.Name, Version = new Dictionary<string, string>() });
    SetupVersionStatus(meta, HttpStatusCode.InternalServerError);

    var ex = Assert.Throws<Exception>(() => InvokeWithZip(meta));

    Assert.Contains("500", ex.Message);
    _pluginApiMock.Verify(
      x => x.Update(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<UpdatePluginDto>()), Times.Never);
    _resourceApiMock.Verify(x => x.Create(It.IsAny<string>(), It.IsAny<StreamPart>()), Times.Never);
  }

  [Theory]
  [InlineData(null, new[] { "WINDOWS" }, null)]
  [InlineData(new[] { "windows" }, new[] { "WINDOWS" }, new[] { "LINUX" })]
  [InlineData(new[] { "linux" }, new[] { "LINUX" }, new[] { "WINDOWS" })]
  [InlineData(new[] { "windows", "linux" }, new[] { "WINDOWS", "LINUX" }, null)]
  public void Invoke_ShouldPublishForThePlatformsOfThePlugin(string[]? platforms, string[] supported,
    string[]? unsupported)
  {
    var meta = CreateMeta() with { Platforms = platforms };
    SetupExistingPlugin(meta, new PluginDto { Name = meta.Name, Version = new Dictionary<string, string>() });

    InvokeWithZip(meta);

    var version = (CreatePluginVersionDto)Assert.Single(_versionApiMock.Invocations,
      i => i.Method.Name == nameof(IMarketplacePluginVersionApi.Create)).Arguments[2]!;
    Assert.Equal(supported, version.Platforms);
    Assert.Equal(unsupported, version.UnsupportedPlatforms);
    _cliConsoleMock.Verify(x => x.PrintLine(It.Is<string>(line => line.StartsWith("Platforms: "))), Times.Once);
  }

  [Theory]
  [InlineData("WINDOWS")]
  [InlineData("LINUX")]
  public void Invoke_ShouldChangeNothing_WhenVersionExistsForOneOfThePlatforms(string existingPlatform)
  {
    var meta = CreateMeta() with { Platforms = ["windows", "linux"] };
    SetupExistingPlugin(meta, new PluginDto { Name = meta.Name, Version = new Dictionary<string, string>() });
    var existing = new Mock<IApiResponse<PluginVersionDto>>();
    existing.SetupGet(x => x.IsSuccessStatusCode).Returns(true);
    _versionApiMock.Setup(x => x.Get("key", meta.Name, existingPlatform, "1.0.0")).ReturnsAsync(existing.Object);

    var ex = Assert.Throws<Exception>(() => InvokeWithZip(meta));

    Assert.Contains("already exists", ex.Message);
    _pluginApiMock.Verify(
      x => x.Update(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<UpdatePluginDto>()), Times.Never);
    _resourceApiMock.Verify(x => x.Create(It.IsAny<string>(), It.IsAny<StreamPart>()), Times.Never);
  }

  [Fact]
  public void Invoke_ShouldNotCareAboutTheVersionOfAnotherPlatform()
  {
    // the same version can be published as one .zip file per platform
    var meta = CreateMeta() with { Platforms = ["linux"] };
    SetupExistingPlugin(meta, new PluginDto { Name = meta.Name, Version = new Dictionary<string, string>() });
    SetupVersionStatus(meta, HttpStatusCode.OK, "WINDOWS");

    InvokeWithZip(meta);

    _versionApiMock.Verify(x => x.Create("key", meta.Name, It.IsAny<CreatePluginVersionDto>()), Times.Once);
    _versionApiMock.Verify(x => x.Get(It.IsAny<string>(), It.IsAny<string>(), "WINDOWS", It.IsAny<string>()),
      Times.Never);
  }

  private static PluginMeta CreateMeta() => new(
    "test-plugin", "Display Name", "Description", "Assembly",
    "http://home", "http://repo", ["tag1"], new Version(1, 0, 0),
    new Version(2, 3, 4), []);

  private void SetupExistingPlugin(PluginMeta meta, PluginDto plugin)
  {
    var pluginResponseMock = new Mock<IApiResponse<PluginDto>>();
    pluginResponseMock.SetupGet(x => x.IsSuccessStatusCode).Returns(true);
    pluginResponseMock.SetupGet(x => x.Content).Returns(plugin);
    _pluginApiMock.Setup(x => x.Get("key", meta.Name)).ReturnsAsync(pluginResponseMock.Object);

    SetupVersionStatus(meta, HttpStatusCode.NotFound);
    SetupVersionStatus(meta, HttpStatusCode.NotFound, "LINUX");

    _resourceApiMock.Setup(x => x.Create("key", It.IsAny<StreamPart>())).ReturnsAsync(
      new ResourceDto { Id = "res-id", FileName = "plugin.zip", Bytes = 1, Md5 = "md5", Sha256 = "sha256" });
  }

  private void SetupVersionStatus(PluginMeta meta, HttpStatusCode status, string platform = "WINDOWS")
  {
    var versionResponseMock = new Mock<IApiResponse<PluginVersionDto>>();
    versionResponseMock.SetupGet(x => x.StatusCode).Returns(status);
    _versionApiMock.Setup(x => x.Get("key", meta.Name, platform, "1.0.0")).ReturnsAsync(versionResponseMock.Object);
  }

  private void InvokeWithZip(PluginMeta meta)
  {
    var tempDir = Directory.CreateTempSubdirectory().FullName;
    var zip = Path.Combine(tempDir, "plugin.zip");
    File.WriteAllText(zip, "dummy zip");
    _metaReaderMock.Setup(x => x.FromZip(zip)).Returns(meta);

    try
    {
      _sut.Invoke(new MarketplacePublishArgs { Zip = zip, ApiKey = "key" });
    }
    finally
    {
      Directory.Delete(tempDir, true);
    }
  }
}
