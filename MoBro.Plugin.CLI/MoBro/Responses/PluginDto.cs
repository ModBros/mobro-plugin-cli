using System.Text.Json.Serialization;

namespace MoBro.Plugin.Cli.MoBro.Responses;

internal sealed class PluginDto
{
  [JsonPropertyName("version")] public required string Version { get; set; }
}