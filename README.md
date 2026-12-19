# Collapse Launcher Plugin Core Library
[![NuGet Downloads](https://img.shields.io/nuget/dt/Hi3Helper.Plugin.Core.svg?style=flat-square)](https://www.nuget.org/packages/Hi3Helper.Plugin.Core/) [![NuGet version](https://img.shields.io/nuget/v/Hi3Helper.Plugin.Core.svg?style=flat-square)](https://www.nuget.org/packages/Hi3Helper.Plugin.Core/)

This is the main repository of the ``Hi3Helper.Plugin.Core`` library (aka Collapse Launcher Standard Core Plugin Library), broadly used as a base to develop Game Plugin Support system for Collapse, implementing standards of API contracts and core functionalities which are used by both the plugin and the launcher, including: Platform Invocation, COM Interop and Marshalling.

# Using the Core library

Choose either the NuGet package or a direct project reference to build your plugin with Core.

## NuGet package

Install [Hi3Helper.Plugin.Core 0.1.7](https://www.nuget.org/packages/Hi3Helper.Plugin.Core/0.1.7) from your plugin project directory:

```sh
dotnet add package Hi3Helper.Plugin.Core --version 0.1.7 --source https://api.nuget.org/v3/index.json
```

Or add the reference to your `.csproj`:

```xml
<ItemGroup>
  <PackageReference Include="Hi3Helper.Plugin.Core" Version="0.1.7" />
</ItemGroup>
```

The package supports .NET 10 and .NET 11 and includes all four Core build variants. See [Getting Started](docs/getting-started.md#nuget-package) for the plugin project settings.

Newly published versions can take time to appear in NuGet search. Use the direct package link or explicit version command above while indexing completes.

The `0.1.7` package includes updates 1–7. [Update8](docs/update8.md) requires Core `0.1.8.0` or newer; the project-reference option below includes the implementation in this checkout.

## Project reference

To build Core from a local checkout, use this reference in your plugin's `.csproj` instead of the package reference:

```xml
<ItemGroup>
  <ProjectReference Include="..\Hi3Helper.Plugin.Core\Hi3Helper.Plugin.Core.csproj" />
</ItemGroup>
```

Adjust the path to your checkout. The development project currently targets .NET 11. See the [project-reference setup](docs/getting-started.md#project-reference) for details. Both options use the same plugin implementation steps.

# How to Contribute?
You can contribute to this library by providing a proposal of new API contracts, or by improving the existing API contract implementation. You can expect some changes in the near future as the existing APIs are still under development.

Keep in mind that the code included in this repository are mainly unsafe due to marshalling nature from Managed .NET code to Unmanaged code platform invocation.

Make sure that your code is **as reflection-free** as possible, as the code is entirely purposed to work with NativeAOT Compilation. Minimal reflection-based features (such as ``GetType``) are still supported, but ensure that you set the ``IlcDisableReflection`` on your ``.csproj`` project file (or ``.pubxml`` publish profile) to ``false``. If you need to perform JSON Serialization/Deserialization, please ensure that your code uses source-generated ``JsonSerializerContext`` or use Lightweight/No-Reflection (manually deserialize the JSON with some interface implementation ([See below](http://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/README.md#:~:text=Lightweight/No%2DReflection%20Supported%20JSON%20Serializer/Deserializer))) via ``JsonDocument``, ``Utf8JsonReader`` and ``Utf8JsonWriter``.

# What's Included?
This Core Library includes various APIs to make the plugin development faster, without needing to implement the entire functions from scratch. Here's a list of what's included currently:

### V1 (v0.1.8.0) Implementation Standard

This repository follows the V1 implementation standard (current library version: ``v0.1.8.0``). The standard collects base API contracts, COM interop helpers, marshallers and small utility primitives that plugin authors and the launcher can rely on.

> [!WARNING] 
> The API contracts and implementations are still under development, so expect some breaking changes in the future.
> This list is subject to change without prior notice.

> [!NOTE]
> This list is not exhaustive. Some utility classes and helper functions are not listed here.
> Please explore the source code for more details.

> [!TIP]
> If a new version of the API standard is released, you will need to make sure that your plugin is updated to the latest version to take advantage of the new features and improvements.

* Base/Abstract API Classes
  * [``FreeableObject``](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/FreeableObject.cs) (Implement: ``IFree``)
  * [``InitializableTask``](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/InitializableTask.cs) (Implement: ``IInitializableTask``)
  * [``PluginBase``](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/PluginBase.cs) (Implement: ``IPlugin``)
  * [``PluginPresetConfigBase``](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/Management/PresetConfig/PluginPresetConfigBase.cs) (Inherit: ``InitializableTask``, Implement: ``IPluginPresetConfig``)
  * [``PluginSelfUpdateBase``](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/Update/PluginSelfUpdateBase.cs) (Implement: ``IPluginSelfUpdate``)
  * [``GameInstallerBase``](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/Management/GameInstallerBase.cs) (Inherit: ``InitializableTask``, Implement: ``IGameInstaller``)
  * [``GameManagerBase``](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/Management/GameManagerBase.cs) (Inherit: ``LauncherApiBase``, Implement: ``IGameManager``)
  * [``LauncherApiBase``](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/Management/Api/LauncherApiBase.cs) (Inherit: ``InitializableTask``, Implement: ``ILauncherApi``)
  * [``LauncherApiMediaBase``](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/Management/Api/LauncherApiMediaBase.cs) (Inherit: ``LauncherApiBase``, Implement: ``ILauncherApiMedia``)
  * [``LauncherApiNewsBase``](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/Management/Api/LauncherApiNewsBase.cs) (Inherit: ``LauncherApiBase``, Implement: ``ILauncherApiNews``)

* Export Registry
  * [``SharedStatic``](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/SharedStatic.cs) - Registers and exposes all **v0.1 core** and **v0.1-update1** function-pointer exports via ``TryGetApiExport``:
    * v0.1 core: ``GetPluginStandardVersion``, ``GetPluginVersion``, ``GetPlugin``, ``FreePlugin``, ``SetLoggerCallback``, ``SetDnsResolverCallback``
    * v0.1-update1: ``GetPluginUpdateCdnList``, ``SetDnsResolverCallbackAsync``
  * [``SharedStaticV1Ext<T>``](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/SharedStatic.V1Ext.cs) (Inherit: ``SharedStaticV1Ext``) — Registers all additional optional extension exports on top of ``SharedStatic``:
    * v0.1-update1 ([source](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/SharedStatic.V1Ext_Update1.cs)): ``LaunchGameFromGameManagerAsync``, ``IsGameRunning``, ``WaitRunningGameAsync``, ``KillRunningGame`` ([guide](docs/update1.md))
    * v0.1-update2 ([source](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/SharedStatic.V1Ext_Update2.cs)): ``GetCurrentDiscordPresenceInfo`` ([guide](docs/update2.md))
    * v0.1-update3 ([source](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/SharedStatic.V1Ext_Update3.cs)): ``StartResizableWindowHookAsync`` ([guide](docs/update3.md))
    * v0.1-update4 ([source](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/SharedStatic.V1Ext_Update4.cs)): ``RegisterSpeedThrottlerService`` ([guide](docs/update4.md))
    * v0.1-update5 ([source](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/SharedStatic.V1Ext_Update5.cs)): ``SetPerFileProgressCallback`` ([guide](docs/update5.md))
    * v0.1-update6 ([source](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/SharedStatic.V1Ext_Update6.cs)): ``GetGameSettingsPage``, ``SetGameSettingValue``, ``ApplyGameSettings`` — declarative game settings pages ([guide](docs/advanced.md#6-game-settings-pages))
    * v0.1-update7 ([source](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/SharedStatic.V1Ext_Update7.cs)): ``GetCurrentPluginPath``, ``GetCurrentPluginDirectory``, ``GetCurrentLoaderPath``, ``GetCurrentLoaderDirectory`` — plugin and loader locations ([guide](docs/update7.md)).
    * v0.1-update8 ([source](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/SharedStatic.V1Ext_Update8.cs)): ``RegisterSpeedThrottlerService2`` — download speed throttling v2 with service-owned contexts ([guide](docs/update8.md)).

* COM-API Interfaces/Contracts
  * [``IFree``](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/IFree.cs)
  * [``IPlugin``](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/IPlugin.cs) (Inherit: ``IFree``)
  * [``IInitializableTask``](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/IInitializableTask.cs) (Inherit: ``IFree``)
  * [``IPluginPresetConfig``](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/Management/PresetConfig/IPluginPresetConfig.cs) (Inherit: ``IInitializableTask``)
  * [``IPluginSelfUpdate``](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/Update/IPluginSelfUpdate.cs) (Inherit: ``IFree``)
  * [``IGameManager``](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/Management/IGameManager.cs) (Inherit: ``IInitializableTask``)
  * [``IGameUninstaller``](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/Management/IGameUninstaller.cs) (Inherit: ``IInitializableTask``)
  * [``IGameInstaller``](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/Management/IGameInstaller.cs) (Inherit: ``IGameUninstaller``)
  * [``ILauncherApi``](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/Management/Api/ILauncherApi.cs) (Inherit: ``IInitializableTask``)
  * [``ILauncherApiMedia``](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/Management/Api/ILauncherApiMedia.cs) (Inherit: ``ILauncherApi``)
  * [``ILauncherApiNews``](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/Management/Api/ILauncherApiNews.cs) (Inherit: ``ILauncherApi``)

* COM Interop, Marshallers and Extensions
  * Asynchronous Task/ValueTask Marshaller with ``Exception`` throw and ``CancellationToken`` support (via: [``ComAsyncResult``](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/ComAsyncResult.cs) and [``ComAsyncExtension``](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/Utility/ComAsyncExtension.cs))
  * COM-Interop ABI For Manual Marshalling to Support ``No-Reflection`` mode if ``MANUALCOM`` "constant define" included inside the ``.csproj`` file (via: [``ABI\ABI_I***Wrappers``](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/tree/main/ABI))
    > Source-generated COM ABI and Wrapper is used by default if ``MANUALCOM`` isn't defined.
  * COM ``HRESULT`` wrapper struct with implicit conversions to/from ``int``, ``uint``, and ``bool`` (via: [``HResult``](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/Utility/HResult.cs))
  * Disposable Plugin Memory for managing data in unmanaged memory between the plugin and the main application (via: [``PluginDisposableMemory``](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/PluginDisposableMemory.cs))
  * Memory and String Tools (via: [``Mem``](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/Utility/Mem.cs) and [``Mem.String``](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/Utility/Mem.String.cs))
  * Pre-configured ``HttpClient`` builder with system proxy, custom DNS resolver, server certificate override and timeout support (via: [``PluginHttpClientBuilder``](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/Utility/PluginHttpClientBuilder.cs))
  * Retry-able HTTP stream copy helper with configurable retry count and buffer size (via: [``RetryableCopyToStreamTask``](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/Utility/RetryableCopyToStreamTask.cs) and [``PluginFiles``](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/Utility/PluginFiles.cs))
  * Download speed throttling service that integrates with the ``RegisterSpeedThrottlerService`` and ``RegisterSpeedThrottlerService2`` launcher exports (via: [``SpeedLimiterService``](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/Utility/SpeedLimiterService.cs))
  * Unmanaged struct for DNS A/AAAA record resolver results shared across the COM boundary (via: [``DnsARecordResult``](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/Utility/DnsARecordResult.cs))
  * Discord Rich Presence information retrieval via ``SharedStaticV1Ext<T>.GetCurrentDiscordPresenceInfoCore`` ([guide](docs/update2.md))
  * Game launch/wait/kill implementation through ``SharedStaticV1Ext<T>`` hooks ([guide](docs/update1.md))
  * Lightweight/No-Reflection Supported JSON Serializer/Deserializer Contracts (using: ``JsonDocument``, ``Utf8JsonWriter`` and ``Utf8JsonReader``) via:
    * [``IJsonElementParsable<out T>``](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/Utility/Json/IJsonElementParsable.cs)
    * [``IJsonStreamParsable<T>``](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/Utility/Json/IJsonStreamParsable.cs)
    * [``IJsonStreamSerializable<in T>``](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/Utility/Json/IJsonStreamSerializable.cs)
    * [``IJsonStringSerializable<in T>``](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/Utility/Json/IJsonStringSerializable.cs)
    * [``IJsonWriterSerializable<in T>``](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/Utility/Json/IJsonWriterSerializable.cs)
    * JSON Converters: [``HexStringToArrayJsonConverter``](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/Utility/Json/Converters/HexStringToArrayJsonConverter.cs), [``Utf16SpanParsableJsonConverter``](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/Utility/Json/Converters/Utf16SpanParsableJsonConverter.cs), [``Utf8SpanParsableJsonConverter``](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/Utility/Json/Converters/Utf8SpanParsableJsonConverter.cs), [``Utf8SpanParsableToBytesJsonConverter``](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/blob/main/Utility/Json/Converters/Utf8SpanParsableToBytesJsonConverter.cs)

# How to Start Developing Plugins
Full documentation is available on the [GitHub Pages site](https://plugin-docs.collapselauncher.com/).

Quick-start links:

- **[Introduction](https://plugin-docs.collapselauncher.com/docs/introduction.html)** — architecture overview and key concepts
- **[Getting Started](https://plugin-docs.collapselauncher.com/docs/getting-started.html)** — create and publish a minimal plugin in 5 steps
- **[Creating a Plugin (full guide)](https://plugin-docs.collapselauncher.com/docs/create-plugin.html)** — in-depth walkthrough covering every interface, async patterns, self-update, and NativeAOT build configurations
- **[Utilities](docs/utilities.md)** — HTTP clients, downloads, speed limiting, and memory helpers
- **[Advanced Topics](docs/advanced.md)** — optional plugin integrations
- **[API Extensions](docs/extensions.md)** — plugin guides for update1 through update8
- **[Async Interop](docs/async-interop.md)** — initialization, cancellation, and Task/ValueTask marshalling
- **[Wuthering Waves Example](docs/plugin-example-wuwa.md)** — plugin implementation walkthrough
- **[Heaven Burns Red Example](docs/plugin-example-hbr.md)** — Seraphim implementation walkthrough
- **[Hot-Swappable Plugin](docs/native-dll-main.md)** — optional NativeDllMain integration and test project check
- **[Validation](docs/testing.md)** — publishing and troubleshooting
- **[API Reference](https://plugin-docs.collapselauncher.com/api/)** — auto-generated XML-doc reference for every public type

# Plugin Examples
To see the example of how the plugin implemented using this Core Library, check the link below:
* [Hi3Helper.Plugin.Seraphim](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Seraphim) (A basic plugin implementation for Game: [Heaven Burns Red](https://heavenburnsred.yo-star.com/) by [Key](https://key.visualarts.gr.jp/))
* [Hi3Helper.Plugin.Wuwa](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Wuwa) (A plugin implementation for [Wuthering Waves](https://wutheringwaves.kurogames.com/en/main) by [Kuro Games](https://kurogames.com))
* [Hi3Helper.Plugin.DNA](https://github.com/CollapseLauncher/Hi3Helper.Plugin.DNA) (A plugin implementation for [Duet Night Abyss](https://duetnightabyss.dna-panstudio.com/) by [Hero Games](https://herogame.com/))
