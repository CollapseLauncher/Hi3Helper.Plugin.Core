# Plugin Implementation Example — Heaven Burns Red

[Hi3Helper.Plugin.Seraphim](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Seraphim) adds **Heaven Burns Red** support to Collapse Launcher. This guide follows its plugin implementation, from the Global preset and launcher APIs to game installation and runtime hooks.

The repository is named Seraphim, while the project directory, namespace, and many types use `Hi3Helper.Plugin.HBR` or `HBR`. The native assembly is named `Seraphim`.

> [!NOTE]
> The snippets below adapt the implementation to the classes in these guides. Game-specific API models, authentication, endpoints, and build dependencies remain in the Seraphim repository. Match its Core reference and configuration when exploring the complete plugin.

## Table of contents

1. [Exports and plugin registration](#1-exports-and-plugin-registration)
2. [The Global preset](#2-the-global-preset)
3. [HTTP clients and game configuration](#3-http-clients-and-game-configuration)
4. [Manifest-based installation](#4-manifest-based-installation)
5. [Launcher media and social links](#5-launcher-media-and-social-links)
6. [Game launch and Discord Rich Presence](#6-game-launch-and-discord-rich-presence)
7. [Plugin self-update](#7-plugin-self-update)

---

## 1. Exports and plugin registration

[Exports.cs](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Seraphim/blob/main/Hi3Helper.Plugin.HBR/Exports.cs) derives `Seraphim` from `SharedStaticV1Ext<Seraphim>`, loads `HBRPlugin` in its static constructor, and exposes `TryGetApiExport` with Cdecl calling convention.

The same structure works with `MyPlugin` from [Getting Started](getting-started.md):

```csharp
using Hi3Helper.Plugin.Core;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

public partial class Seraphim : SharedStaticV1Ext<Seraphim>
{
    static Seraphim() => Load<MyPlugin>();

    [UnmanagedCallersOnly(EntryPoint = "TryGetApiExport", CallConvs = [typeof(CallConvCdecl)])]
    public static unsafe int TryGetApiExport(char* exportName, void** delegateP)
        => TryGetApiExportPointer(exportName, delegateP);

    [UnmanagedCallersOnly(EntryPoint = "DllProcessAttach")]
    private static void DllProcessAttach(nint hModule) { }
}
```

The C# exports class and native assembly can have game-specific names. Keep the native entry-point name and signature required by Core. Use the project version with `Load<TPlugin>()` as described in [automatic versioning](update7.md#automatic-versioning).

Seraphim also references `NativeDllMain` and exposes an empty `DllProcessAttach` method for the optional **Hot-Swappable Plugin** feature. See [NativeDllMain Integration](native-dll-main.md) for the package reference, additional export, and test project check.

[Plugin.cs](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Seraphim/blob/main/Hi3Helper.Plugin.HBR/Plugin.cs) provides plugin metadata, embedded icon/poster data, a cached Global preset, and a lazily created self-updater.

---

## 2. The Global preset

[HBRGlobalPresetConfig.cs](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Seraphim/blob/main/Hi3Helper.Plugin.HBR/Management/PresetConfig/HBRGlobalPresetConfig.cs) describes the Global release: its executable, vendor, paths, language information, branding, and API configuration.

This smaller example inherits the complete quick-start preset and replaces a few metadata values:

```csharp
using System.Runtime.InteropServices.Marshalling;

[GeneratedComClass]
public partial class MyHbrPresetConfig : MyPresetConfig
{
    public override string? GameName           => "Heaven Burns Red";
    public override string  GameExecutableName => "HeavenBurnsRed.exe";
    public override string  GameVendorName     => "yostar";
    public override string  ProfileName        => "HBRGlobal";
    public override string  ZoneName           => "Global";
    public override string  ZoneFullName       => "Heaven Burns Red (Global)";
}
```

The remaining properties still use the quick-start placeholders. Replace them with your own game's values before using this as a preset.

As in Seraphim, keep the preset instance in the plugin. These members replace `_preset`, `GetPresetConfigCount`, and `GetPresetConfig` in `MyPlugin`:

```csharp
private readonly IPluginPresetConfig[] _presets = [new MyHbrPresetConfig()];

public override void GetPresetConfigCount(out int count)
    => count = _presets.Length;

public override void GetPresetConfig(int index, out IPluginPresetConfig result)
{
    if ((uint)index >= (uint)_presets.Length)
    {
        throw new ArgumentOutOfRangeException(nameof(index));
    }

    result = _presets[index];
}
```

The actual preset creates `HBRGameManager`, `HBRGameInstaller`, `HBRGlobalLauncherApiMedia`, and `HBRGlobalLauncherApiNews` lazily. The installer receives the same manager exposed by the preset. See the [Wuthering Waves walkthrough](plugin-example-wuwa.md#3-subsystem-initialization) for the corresponding property pattern.

> [!TIP]
> Keep object construction separate from asynchronous initialization. The preset can construct its subsystems lazily, while each subsystem performs its network or file setup in its own `InitAsync` override. Define cleanup for every object the preset owns; see [preset disposal](create-plugin.md#3-implementing-ipluginpresetconfig).

---

## 3. HTTP clients and game configuration

[HBRUtility.cs](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Seraphim/blob/main/Hi3Helper.Plugin.HBR/Utility/HBRUtility.cs) builds HTTP clients with `PluginHttpClientBuilder` and adds the game's user agent, authentication, and request headers. Its API and download clients can use different authentication and decompression settings.

Keep game-specific authentication in a helper and reuse the Core builder for common HTTP configuration. For example:

```csharp
using Hi3Helper.Plugin.Core.Utility;
using System.Net.Http;

public static class GameApiClients
{
    public static HttpClient Create(string  userAgent,
                                    string? authorization)
        => new PluginHttpClientBuilder()
            .SetUserAgent(userAgent)
            .SetAuthHeader(authorization)
            .Create();
}
```

This helper accepts an already-created authorization value. The actual token format and signing rules belong to the game implementation; they are not part of Core's HTTP contract.

[HBRGameManager.cs](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Seraphim/blob/main/Hi3Helper.Plugin.HBR/Management/HBRGameManager.cs) first retrieves the game configuration, then requests a version-specific reference to the asset manifest. It validates the responses and records the API version, manifest URL, asset base URL, and package basis path for installation.

The manager also implements local path/version configuration through `LoadConfig` and `SaveConfig`. It offers a plugin-specific `InitAsyncInner` method so the installer can reuse initialized configuration or request a refresh. This is an implementation choice; Core does not provide automatic initialization caching.

---

## 4. Manifest-based installation

[HBRGameInstaller.cs](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Seraphim/blob/main/Hi3Helper.Plugin.HBR/Management/HBRGameInstaller.cs) obtains the manifest URL from its manager, loads the game asset list, and implements the installer overrides. The install and update routines share the download logic in [HBRGameInstaller.InstallOrUpdate.cs](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Seraphim/blob/main/Hi3Helper.Plugin.HBR/Management/HBRGameInstaller.InstallOrUpdate.cs).

The implementation connects these steps:

1. Refresh the manager and asset manifest when required.
2. Obtain the selected directory through `EnsureAndGetGamePath()`.
3. For updates, identify files whose size or CRC64 checksum differs from the manifest.
4. Download the required files with `RetryableCopyToStreamTask` and `CreateHttpBridgedStream`.
5. Report aggregate bytes, file counts, and installation phases.
6. Save the game version and a local manifest after the operation completes.

A throttle context is shared across the parallel asset-download loop and freed in `finally` after that loop finishes. Each copy task receives the context through `RetryableCopyToStreamTaskOptions.SpeedLimiterServiceContext`.

Follow the same lifetime pattern in [Update4](update4.md), and see [retrying downloads](utilities.md#2-retryablecopytostreamtask) for the source-offset and stream-ownership rules. Add [per-file progress](update5.md) separately when your downloader can identify a meaningful current file.

> [!NOTE]
> The referenced implementation leaves preload unimplemented and its uninstall override returns without removing files. Treat it as an example of the implemented install/update pipeline, and implement or clearly disable other operations in your own plugin.

---

## 5. Launcher media and social links

[HBRGlobalLauncherApiMedia.cs](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Seraphim/blob/main/Hi3Helper.Plugin.HBR/Management/Api/HBRGlobalLauncherApiMedia.cs) loads launcher backgrounds and optional background overrides. Its getters allocate `LauncherPathEntry` arrays, populate paths/checksums, and return the corresponding count and ownership flags.

[HBRGlobalLauncherApiNews.cs](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Seraphim/blob/main/Hi3Helper.Plugin.HBR/Management/Api/HBRGlobalLauncherApiNews.cs) loads social media data and builds `LauncherSocialMediaEntry` arrays with embedded icons, descriptions, click URLs, and optional QR images. Its news and carousel getters return empty results.

Use the same separation in your plugin: fetch and cache managed API data in `InitAsync`, then populate the entry structs in the synchronous getters. Core's `Write` and `WriteIcon` helpers allocate the nested entry data. Keep transferred arrays valid and clean up plugin-owned allocations according to the [entry-array ownership rules](utilities.md#entry-array-ownership).

The API response types support source-generated JSON in normal builds and explicit parsing under `USELIGHTWEIGHTJSONPARSER`. Keep your models compatible with the configurations you distribute; see [build configurations](create-plugin.md#11-build-configurations).

---

## 6. Game launch and Discord Rich Presence

[Exports.Ext1Update1.cs](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Seraphim/blob/main/Hi3Helper.Plugin.HBR/Exports.Ext1Update1.cs) implements launch, running-state, wait, and kill hooks on the `Seraphim` exports class. It resolves the executable through the selected manager and preset, applies process settings, and forwards game-log output through the supplied callback.

Use the [Update1 hook signatures](update1.md#game-runtime-hooks) when implementing this behavior. Keep the support flag separate from the process state or operation result, and release process/log-reader resources when the operation ends.

[Exports.Ext1Update2.cs](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Seraphim/blob/main/Hi3Helper.Plugin.HBR/Exports.Ext1Update2.cs) supplies the Discord application ID and large-icon URL through `GetCurrentDiscordPresenceInfoCore`. Follow the [Update2 example](update2.md) with your own application ID and assets, including its Core implementation notes.

---

## 7. Plugin self-update

[HBRPluginSelfUpdate.cs](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Seraphim/blob/main/Hi3Helper.Plugin.HBR/HBRPluginSelfUpdate.cs) inherits `PluginSelfUpdateBase`. It exposes the CDN roots collected by [HBRCDNUtility.cs](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Seraphim/blob/main/Hi3Helper.Plugin.HBR/Utility/HBRCDNUtility.cs) and creates an HTTP client for plugin updates.

The root `HBRPlugin` returns a cached updater from `GetPluginSelfUpdater`. Use the [self-update guide](create-plugin.md#7-implementing-plugin-self-update) to provide your own CDN roots, publish a matching manifest, and release an updater owned by your plugin.

Game updates and plugin updates use different manifests and lifetimes. Keep game asset downloads in the installer and plugin binary updates in the self-updater.

---

## Related guides

- [Creating a Plugin](create-plugin.md) — base classes and override signatures.
- [Wuthering Waves Example](plugin-example-wuwa.md) — another complete plugin with multiple distribution presets.
- [API Extensions](extensions.md) — optional plugin features.
- [Utilities](utilities.md) — HTTP, download, throttling, and memory helpers.
