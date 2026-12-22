using CommandLine;

namespace MoBro.Plugin.Cli.CliArgs;

/// <summary>
/// The arguments shared by all marketplace update commands. Not a verb itself: the parser would also run the action of
/// a verb for every verb deriving from it.
/// </summary>
internal abstract class MarketplaceUpdateBaseArgs
{
  [Value(
    index: 0,
    HelpText = "The plugin id",
    Required = true
  )]
  public required string Plugin { get; set; }

  [Option(
    longName: "api-key",
    Required = true,
    HelpText = "The marketplace api key"
  )]
  public required string ApiKey { get; set; }

  [Option(
    longName: "dev",
    Required = false,
    Default = false,
    HelpText = "Whether to use the DEV marketplace"
  )]
  public bool Dev { get; set; } = false;
}