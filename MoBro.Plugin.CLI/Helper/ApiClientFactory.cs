using MoBro.Plugin.Cli.Marketplace;
using MoBro.Plugin.Cli.MoBro;
using Refit;

namespace MoBro.Plugin.Cli.Helper;

internal sealed class ApiClientFactory(HttpMessageHandler? handler = null) : IApiClientFactory
{
  // the HttpClient default of 100 seconds covers the whole upload => too short for large plugins on slow connections
  private static readonly TimeSpan UploadTimeout = TimeSpan.FromMinutes(30);

  public IMoBroServicePluginApi CreateMoBroServicePluginApi()
  {
    return Create<IMoBroServicePluginApi>(Constants.MoBroServiceBaseUrl);
  }

  public IMarketplacePluginApi CreateMarketplacePluginApi(bool dev)
  {
    return Create<IMarketplacePluginApi>(GetMarketplaceBaseUrl(dev));
  }

  public IMarketplacePluginVersionApi CreateMarketplacePluginVersionApi(bool dev)
  {
    return Create<IMarketplacePluginVersionApi>(GetMarketplaceBaseUrl(dev));
  }

  public IMarketplaceResourceApi CreateMarketplaceResourceApi(bool dev)
  {
    return Create<IMarketplaceResourceApi>(GetMarketplaceBaseUrl(dev), UploadTimeout);
  }

  private T Create<T>(string baseUrl, TimeSpan? timeout = null) where T : class
  {
    var client = new HttpClient(handler ?? new HttpClientHandler()) { BaseAddress = new Uri(baseUrl) };
    if (timeout != null) client.Timeout = timeout.Value;
    return RestService.For<T>(client);
  }

  private static string GetMarketplaceBaseUrl(bool dev)
  {
    return dev ? Constants.MarketPlaceBaseUrlDev : Constants.MarketPlaceBaseUrl;
  }
}