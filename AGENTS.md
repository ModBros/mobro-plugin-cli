# mobro-plugin-cli

The `mobro` .NET global tool. Plugin developers use it to build and package MoBro plugins, install them into a locally
running MoBro, and publish them to the MoBro marketplace. Commands and usage: see `README.md`.

## Commands

```
dotnet build
dotnet test
dotnet test --filter FullyQualifiedName~CliActions.PublishActionTests
```

- Keep the folder in the filter: `~PublishActionTests` alone also matches `MarketplacePublishActionTests`.
- Create the NuGet package with `dotnet build -c Release`, which writes it to `bin/Release`. `dotnet pack` fails on a
  clean checkout because of `GeneratePackageOnBuild`.
- For manual runs, pass `--dev` to every `marketplace-*` command. Without it they change the production marketplace.

## Architecture

`Program.cs` maps each verb to an action: `CliArgs/XArgs` → `CliActions/XAction` → `Helper/` and the Refit clients in
`Marketplace/` (marketplace API) and `MoBro/` (local MoBro service).

- **New command:** add the `XArgs` and `XAction` classes, register both in `Program.cs` (type list and `.WithParsed`),
  and document the command in `README.md`.
- **Verbs derive only from abstract, non-verb classes** such as `MarketplaceUpdateBaseArgs`. `WithParsed<T>` also runs
  for subclasses of `T`, so a verb that derives from another verb runs both actions.
- **Errors:** throw an exception with a message written for the user. `Program.cs` prints it and exits with code 1.
- **Console:** all input and output goes through `ICliConsole`. Wrap each slow or failing step in `Execute`.
- **API clients** are created only in `ApiClientFactory`. `RestService.For` comes from the `Refit.Reflection` package,
  so keep its version equal to `Refit`.

## Marketplace rules

`marketplace-publish` changes live listings, so keep its calls in this order:

```mermaid
flowchart TD
  find{Plugin in marketplace?} -->|yes| version{Version exists?}
  find -->|no| files[Confirm, then check all local files]
  version -->|yes| stop[Stop with an error]
  version -->|no| update[Update listing if changed]
  files --> create[Create plugin, set logo, store page, install notice]
  update --> upload[Upload .zip]
  create --> upload
  upload --> publish[Publish version]
  publish --> visible[Publish plugin if still unpublished]
```

- The version check comes before any change, so a rejected publish leaves the listing untouched.
- The file check comes before creating the plugin, so a wrong path does not leave a half-configured plugin behind.
- The listing update comes before the upload, so running the command again repairs a failed upload. In the reverse
  order, the retry would stop at "version already exists".

In `UpdatePluginDto`, `null` means "leave unchanged" and an empty `Tags` array removes all tags. Send `null` for values
the user did not set.

## Platforms

`PluginPlatforms` holds the rules for the `platforms` field. A missing field is not the same as `["windows"]`: it means
that nothing is known about Linux, so never send `unsupportedPlatforms` for it.

- **One platform, or no field:** built with `--runtime`. Plugins for Windows must keep exactly this layout.
- **Both platforms:** built without a runtime, so the native libraries are in `runtimes/<rid>/native` and .NET finds them
  through the `.deps.json` file. Never remove that file. `PluginPublisher` deletes the libraries of all other systems,
  because the marketplace has a size limit.

## Conventions

- Types are `internal`, and `sealed` where possible. Indent C# with 2 spaces and `.csproj` files with 4.
- C# files are UTF-8 with BOM.
- Commit messages: `feat:`, `fix:`, `refactor:`, `test:`, `docs:`, `chore:`, `release:`, followed by a short summary.
- Add every user-facing change to the top `## x.y.z - Unreleased` section of `CHANGELOG.md`. Create the section if the
  top entry is already released.

## Tests

Tests use xUnit and Moq, and the test folders mirror the main project. They need Windows, because
`ProgramExitCodeTests` starts the built `.exe`.

- **Actions:** mock the API interfaces and `ICliConsole`.
- **Refit interfaces, DTOs or a Refit update:** cover them in `ApiClientFactoryTests`, which sends real requests to a
  fake server. The action tests cannot notice a broken request.
- **Packaging:** `PluginPublisherTests` runs a real `dotnet publish` on a generated project.

## Ask the maintainer first

- Changing `LICENSE` or `PackageLicenseExpression`.
- Changing the base URLs in `Constants.cs`. They affect every user of the published tool.
- Releasing: version bumps, tags and pushing packages. A release is a `release: vX.Y.Z` commit that only sets
  `VersionPrefix` and the changelog date, tagged `X.Y.Z` without the `v`.

Use placeholders such as `key` for marketplace API keys in code, tests and examples. Real keys stay out of the repo.
