# mobro-plugin-cli

[![Nuget](https://img.shields.io/nuget/v/MoBro.Plugin.CLI?style=flat-square)](https://www.nuget.org/packages/MoBro.Plugin.CLI)
![GitHub](https://img.shields.io/github/license/ModBros/mobro-plugin-cli)
[![MoBro](https://img.shields.io/badge/-MoBro-red.svg)](https://mobro.app)
[![Discord](https://img.shields.io/discord/620204412706750466.svg?color=7389D8&labelColor=6A7EC2&logo=discord&logoColor=ffffff&style=flat-square)](https://discord.com/invite/DSNX4ds)

The official command line tool to build, test and publish [MoBro](https://mobro.app) plugins that use the
[MoBro Plugin SDK](https://github.com/ModBros/mobro-plugin-sdk).

This page is a short overview. For the details, see the developer documentation:

- [Create your first plugin](https://developer.mobro.app/plugins/intro/)
- [Publish to the marketplace](https://developer.mobro.app/plugins/in-depth/marketplace/)
- [CLI reference](https://developer.mobro.app/plugins/reference-cli/)

## Installation

Requires the [.NET SDK](https://dotnet.microsoft.com/download) 10.0 or later.

```
dotnet tool install --global MoBro.Plugin.CLI
```

To update to the latest version:

```
dotnet tool update --global MoBro.Plugin.CLI
```

## Quick start

Run these commands in the directory of your plugin project:

```
# build the plugin and install it to the MoBro running on this PC
mobro install .

# build the plugin and pack it into a .zip file
mobro publish .

# publish the .zip file to the marketplace
mobro marketplace-publish --api-key API_KEY .\example_plugin_0.0.1.zip
```

## Commands

| Command                             | Description                                                      |
|-------------------------------------|------------------------------------------------------------------|
| `publish`                           | Build a plugin and pack it into a .zip file                      |
| `install`                           | Install a plugin project or .zip file to MoBro                   |
| `marketplace-publish`               | Publish a version of a plugin to the marketplace                 |
| `marketplace-update-info`           | Update the display name, description, tags and links            |
| `marketplace-update-logo`           | Update the logo in the marketplace                               |
| `marketplace-update-store-page`     | Update the store page in the marketplace                         |
| `marketplace-update-install-notice` | Update the notice that users see when they install the plugin    |

Run `mobro --help` to list all commands, or `mobro COMMAND --help` for the options of a command. Commands exit with
code `0` on success and `1` on failure.

### Build a plugin

```
mobro publish .\Plugin.Template --output .\dist
```

Creates `[plugin_name]_[version].zip` in the output directory, which defaults to the current directory. The name comes
from the `mobro_plugin_config.json` file and the version from the `.csproj` file. The version must consist of numbers
only, such as `1.2.3`. Suffixes such as `1.2.3-beta` are not supported.

### Choose the platforms

The `platforms` field in the `mobro_plugin_config.json` file tells on which systems the plugin runs:

```json
"platforms": ["windows", "linux"]
```

| `platforms`            | .zip file                                  | Marketplace                                                |
|------------------------|--------------------------------------------|------------------------------------------------------------|
| `["windows", "linux"]` | One for both systems                       | For Windows and Linux                                      |
| `["windows"]`          | For Windows (`win-x64`)                    | Only for Windows, can't be installed on Linux              |
| `["linux"]`            | For Linux (`linux-x64`)                    | Only for Linux, can't be installed on Windows              |
| not set                | For Windows (`win-x64`)                    | Made for Windows, Linux users can try it at their own risk |

Add `linux` first and then run `mobro install` on Linux to test the plugin there before you publish it. Without `linux`
in the list, the CLI builds for Windows or refuses to install. Some hints for a plugin for both systems:

- Use `OperatingSystem.IsWindows()` and `OperatingSystem.IsLinux()` where the code has to differ.
- Native libraries of NuGet packages are included for both systems, if the package supports both. Your code has to pick
  the right file itself if you add native libraries directly to the project.
- A `RuntimeIdentifier` or `PublishReadyToRun` in the project file is ignored. Conditions on `RuntimeIdentifier` do not
  apply.
- The marketplace rejects large files. If the .zip file gets too big, build one per system: set `platforms` to
  `["windows"]`, then to `["linux"]`, and publish both with the same version. Use a separate `--output` directory for
  each, because the files have the same name.

### Install a plugin for testing

```
mobro install .\Plugin.Template
```

Accepts a project directory or a .zip file. MoBro must be running on the same PC.

> [!WARNING]
> Installing over an existing version deletes the data that the plugin stored. If the installed version is the same or
> newer, the CLI asks before replacing it, which also resets the plugin's settings.

### Publish a plugin to the marketplace

```
mobro marketplace-publish --api-key API_KEY .\example_plugin_0.0.1.zip
```

You need an [API key](https://developer.mobro.app/plugins/in-depth/marketplace/), which you can create in the MoBro
settings. Keep it secret: anyone with the key can publish in your name.

Each version can only be published once per platform. What else happens depends on the plugin:

- **New plugin:** the CLI asks for confirmation and creates the listing. It uses the following files if they are in the
  same directory as the .zip file, and prompts for the missing ones:

  | File                                 | Content                                                 |
  |--------------------------------------|---------------------------------------------------------|
  | `logo.svg`, `logo.jpg` or `logo.png` | Logo                                                    |
  | `marketplace.md`                     | Store page                                              |
  | `install_notice.md`                  | Notice that users see when they install the plugin      |

- **Existing plugin:** the CLI also updates the display name, description, tags and links if they changed in
  the `mobro_plugin_config.json` file. The logo, store page and install notice stay as they are.

### Update a marketplace listing

These commands change the listing without publishing a new version:

```
mobro marketplace-update-info --api-key API_KEY PLUGIN_NAME
mobro marketplace-update-logo --api-key API_KEY --logo-file .\logo.png PLUGIN_NAME
mobro marketplace-update-store-page --api-key API_KEY --store-page-file .\marketplace.md PLUGIN_NAME
mobro marketplace-update-install-notice --api-key API_KEY --install-notice-file .\install_notice.md PLUGIN_NAME
```

`PLUGIN_NAME` is the `name` in the `mobro_plugin_config.json` file.

`marketplace-update-info` prompts for each value. Leave a prompt empty to keep the current value. Change the values in
the `mobro_plugin_config.json` file as well, because the next `marketplace-publish` overwrites the listing with the
values set there.

## Support

Questions or problems? Visit us on [Discord](https://discord.com/invite/DSNX4ds). For changes between versions, see the
[changelog](CHANGELOG.md).

## License

[MIT](LICENSE)
