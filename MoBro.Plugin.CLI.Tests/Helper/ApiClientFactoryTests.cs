using System.Net;
using System.Reflection;
using System.Text;
using MoBro.Plugin.Cli.Helper;
using MoBro.Plugin.Cli.Marketplace.Requests;
using Refit;
using Xunit;

namespace MoBro.Plugin.CLI.Tests.Helper;

/// <summary>
/// Sends requests through the real Refit clients to a fake server, since the action tests mock the API interfaces
/// and would not notice if e.g. a Refit update breaks the actual calls.
/// </summary>
public class ApiClientFactoryTests
{
  private readonly FakeServer _server = new();
  private readonly ApiClientFactory _sut;

  public ApiClientFactoryTests()
  {
    _sut = new ApiClientFactory(_server);
  }

  [Fact]
  public async Task PluginApi_ShouldSendAndReceiveJson()
  {
    _server.Response = """{ "name": "p", "version": {}, "published": true }""";

    var plugin = await _sut.CreateMarketplacePluginApi(true).Update("key", "p", new UpdatePluginDto { Publish = true });

    Assert.True(plugin.Published);
    Assert.Equal("PATCH https://marketplace.modbros.net/item/plugin/p", _server.Request);
    Assert.Equal("key", _server.ApiKey);
    Assert.Equal("application/json", _server.ContentType);
    Assert.Contains("\"publish\":true", _server.Body);
  }

  [Fact]
  public async Task PluginApi_ShouldSendStorePageAsPlainText()
  {
    await _sut.CreateMarketplacePluginApi(false).SetStorePage("key", "p", "# \"Title\"");

    Assert.Equal("PUT https://marketplace.modbros.org/item/plugin/p/storepage", _server.Request);
    Assert.Equal("# \"Title\"", _server.Body);
  }

  [Theory]
  [InlineData(null, false)]
  [InlineData("LINUX", true)]
  public async Task VersionApi_ShouldSendUnsupportedPlatformsOnlyIfKnown(string? unsupported, bool expected)
  {
    _server.Response = """{ "itemName": "p", "platforms": ["WINDOWS"], "version": "1.0.0" }""";

    await _sut.CreateMarketplacePluginVersionApi(true).Create("key", "p", new CreatePluginVersionDto
    {
      Platforms = ["WINDOWS"], Version = "1.0.0", UnsupportedPlatforms = unsupported == null ? null : [unsupported]
    });

    Assert.Contains("\"platforms\":[\"WINDOWS\"]", _server.Body);
    Assert.Equal(expected, _server.Body!.Contains("\"unsupportedPlatforms\":[\"LINUX\"]"));
    Assert.Equal(expected, _server.Body.Contains("unsupportedPlatforms"));
  }

  [Fact]
  public async Task ResourceApi_ShouldUploadFile()
  {
    _server.Response = """{ "id": "r", "fileName": "p.zip", "bytes": 7, "md5": "", "sha256": "" }""";
    using var stream = new MemoryStream("content"u8.ToArray());

    var resource = await _sut.CreateMarketplaceResourceApi(false).Create("key", new StreamPart(stream, "p.zip"));

    Assert.Equal("r", resource.Id);
    Assert.Equal("POST https://marketplace.modbros.org/resource", _server.Request);
    Assert.Equal("multipart/form-data", _server.ContentType);
    Assert.Contains("content", _server.Body);
  }

  [Fact]
  public void ResourceApi_ShouldAllowLongUploads()
  {
    var api = _sut.CreateMarketplaceResourceApi(false);
    var client = (HttpClient)api.GetType()
      .GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
      .First(p => p.PropertyType == typeof(HttpClient))
      .GetValue(api)!;

    Assert.Equal(TimeSpan.FromMinutes(30), client.Timeout);
  }

  [Fact]
  public async Task MoBroServiceApi_ShouldReadInstalledVersion()
  {
    _server.Response = """{ "version": "1.2.3" }""";

    var response = await _sut.CreateMoBroServicePluginApi().Get("p");

    Assert.Equal("1.2.3", response.Content?.Version);
    Assert.Equal("GET http://localhost:42069/api/plugins/p", _server.Request);
  }

  [Fact]
  public async Task MoBroServiceApi_ShouldReturnStatus_WhenPluginIsNotInstalled()
  {
    _server.Status = HttpStatusCode.NotFound;

    var response = await _sut.CreateMoBroServicePluginApi().Get("p");

    Assert.False(response.IsSuccessStatusCode);
    Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
  }

  private sealed class FakeServer : HttpMessageHandler
  {
    public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
    public string Response { get; set; } = "{}";
    public string? Request { get; private set; }
    public string? ApiKey { get; private set; }
    public string? ContentType { get; private set; }
    public string? Body { get; private set; }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
      Request = $"{request.Method} {request.RequestUri}";
      ApiKey = request.Headers.TryGetValues("x-api-key", out var values) ? values.Single() : null;
      ContentType = request.Content?.Headers.ContentType?.MediaType;
      Body = request.Content == null ? null : await request.Content.ReadAsStringAsync(token);
      return new HttpResponseMessage(Status)
      {
        RequestMessage = request,
        Content = new StringContent(Response, Encoding.UTF8, "application/json")
      };
    }
  }
}
