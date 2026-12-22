using MoBro.Plugin.Cli.Marketplace.Requests;
using MoBro.Plugin.Cli.Marketplace.Responses;
using Refit;

namespace MoBro.Plugin.Cli.Marketplace;

[Headers("Accept: application/json")]
internal interface IMarketplacePluginApi
{
  [Get("/item/plugin/{plugin}")]
  Task<IApiResponse<PluginDto>> Get([Header("x-api-key")] string apiKey, string plugin);

  [Post("/item/plugin")]
  Task<PluginDto> Create([Header("x-api-key")] string apiKey, [Body] CreatePluginDto body);

  [Patch("/item/plugin/{plugin}")]
  Task<PluginDto> Update([Header("x-api-key")] string apiKey, string plugin, [Body] UpdatePluginDto body);

  [Multipart]
  [Put("/item/plugin/{plugin}/logo")]
  Task SetLogo([Header("x-api-key")] string apiKey, string plugin, StreamPart file);

  [Put("/item/plugin/{plugin}/storepage")]
  Task SetStorePage([Header("x-api-key")] string apiKey, string plugin, [Body] string markdown);

  [Put("/item/plugin/{plugin}/installnotice")]
  Task SetInstallNotice([Header("x-api-key")] string apiKey, string plugin, [Body] string markdown);
}