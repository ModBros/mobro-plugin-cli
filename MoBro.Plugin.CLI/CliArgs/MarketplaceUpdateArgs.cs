using CommandLine;

namespace MoBro.Plugin.Cli.CliArgs;

[Verb("marketplace-update-info", HelpText = "Update the information on a plugin in the MoBro marketplace")]
internal sealed class MarketplaceUpdateArgs : MarketplaceUpdateBaseArgs;
