using MoBro.Plugin.Cli.Marketplace;
using MoBro.Plugin.Cli.MoBro;
using Refit;

namespace MoBro.Plugin.Cli.Helper;

internal sealed class ApiClientFactory(HttpMessageHandler? handler = null) : IApiClientFactory
{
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
    return Create<IMarketplaceResourceApi>(GetMarketplaceBaseUrl(dev));
  }

  private T Create<T>(string baseUrl) where T : class
  {
    var client = new HttpClient(handler ?? new HttpClientHandler()) { BaseAddress = new Uri(baseUrl) };
    return RestService.For<T>(client);
  }

  private static string GetMarketplaceBaseUrl(bool dev)
  {
    return dev ? Constants.MarketPlaceBaseUrlDev : Constants.MarketPlaceBaseUrl;
  }
}