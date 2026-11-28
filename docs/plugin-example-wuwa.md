# Plugin Implementation Example — Wuthering Waves

[Hi3Helper.Plugin.Wuwa](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Wuwa) is a complete plugin that adds **Wuthering Waves** support to Collapse Launcher. This guide connects its implementation to the base classes and extension hooks covered in the other pages.

The repository uses `Wuwa` in its project, class, and file names. The game name used in this guide is Wuthering Waves.

> [!NOTE]
> The examples below adapt patterns from that plugin to the `MyPlugin` classes in these guides. Game-specific types, endpoints, store integrations, and dependencies remain in the original repository. Match its Core reference and build configuration when exploring the complete implementation.

## Table of contents

1. [Exports and plugin registration](#1-exports-and-plugin-registration)
2. [Cached preset instances](#2-cached-preset-instances)
3. [Subsystem initialization](#3-subsystem-initialization)
4. [Game launch and process tracking](#4-game-launch-and-process-tracking)
5. [Discord Rich Presence](#5-discord-rich-presence)
6. [Downloads and speed throttling](#6-downloads-and-speed-throttling)
7. [Plugin self-update](#7-plugin-self-update)

---

## 1. Exports and plugin registration

[Exports.cs](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Wuwa/blob/main/Hi3Helper.Plugin.Wuwa/Exports.cs) derives from `SharedStaticV1Ext<Exports>`, loads the plugin in a static constructor, and exposes the Cdecl `TryGetApiExport` entry point.

Use the same structure in your plugin:

```csharp
using Hi3Helper.Plugin.Core;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

public partial class MyPluginExports : SharedStaticV1Ext<MyPluginExports>
{
    static MyPluginExports() => Load<MyPlugin>();

    [UnmanagedCallersOnly(EntryPoint = "TryGetApiExport", CallConvs = [typeof(CallConvCdecl)])]
    public static unsafe int TryGetApiExport(char* exportName, void** delegateP)
        => TryGetApiExportPointer(exportName, delegateP);
}
```

This example uses Update7's automatic plugin version detection. Set your project's `<Version>` as described in [automatic versioning](update7.md#automatic-versioning); an existing plugin may use an explicit version override instead.

---

## 2. Cached preset instances

[Plugin.cs](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Wuwa/blob/main/Hi3Helper.Plugin.Wuwa/Plugin.cs) keeps an array of presets for the standalone, Steam, and Epic distributions. Each preset is created once and returned by index.

Use the same pattern for your own regions or distribution channels. These members replace `_preset`, `GetPresetConfigCount`, and `GetPresetConfig` in the quick-start plugin:

```csharp
private readonly IPluginPresetConfig[] _presets =
    [new MyPresetConfig(), new MySeaPresetConfig()];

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

`MySeaPresetConfig` is defined in [multi-region plugins](advanced.md#4-multi-region-plugins). Keeping stable instances also lets `PluginBase.Dispose()` revisit the actual presets used during the plugin lifetime.

---

## 3. Subsystem initialization

[WuwaGlobalPresetConfig.cs](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Wuwa/blob/main/Hi3Helper.Plugin.Wuwa/Management/PresetConfig/WuwaGlobalPresetConfig.cs) creates its manager, installer, media, and news objects lazily. Its installer receives the same manager exposed by the preset.

As an alternative to creating all subsystems in `InitAsync`, replace the corresponding properties in your `MyPresetConfig` with:

```csharp
public override IGameManager? GameManager
{
    get => field ??= new MyGameManager();
    set;
}

public override IGameInstaller? GameInstaller
{
    get => field ??= new MyGameInstaller(GameManager!);
    set;
}

public override ILauncherApiMedia? LauncherApiMedia
{
    get => field ??= new MyLauncherApiMedia();
    set;
}

public override ILauncherApiNews? LauncherApiNews
{
    get => field ??= new MyLauncherApiNews();
    set;
}

protected override Task<int> InitAsync(CancellationToken token)
{
    token.ThrowIfCancellationRequested();
    return Task.FromResult(0);
}
```

The subsystem classes come from the [full plugin creation guide](create-plugin.md). Lazy construction does not perform their asynchronous initialization: keep network requests and other asynchronous setup in each subsystem's own `InitAsync` override.

> [!TIP]
> Choose one construction pattern for a preset. Keep its subsystem instances stable, synchronize creation if needed, and define cleanup for resources owned by the preset.

---

## 4. Game launch and process tracking

[Exports.GameLaunch.cs](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Wuwa/blob/main/Hi3Helper.Plugin.Wuwa/Exports.GameLaunch.cs) implements the update1 runtime hooks. It accounts for a launcher executable handing off to the actual game process, and keeps launch, running-state, wait, and kill behavior together.

The Steam and Epic launch paths are separated into [Exports.GameLaunch.Steam.cs](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Wuwa/blob/main/Hi3Helper.Plugin.Wuwa/Exports.GameLaunch.Steam.cs) and [Exports.GameLaunch.Epic.cs](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Wuwa/blob/main/Hi3Helper.Plugin.Wuwa/Exports.GameLaunch.Epic.cs).

Use the [Update1 hook signatures](update1.md#game-runtime-hooks) when implementing this in your plugin. Track the process that belongs to the selected preset, keep temporary launch state during executable hand-off, and release log-reader and process resources when the operation finishes.

The plugin's `WuwaPresetConfig.StartExecutableName` is a game-specific property. It supplements Core's `GameExecutableName` when the executable used to start a game differs from the process that must be tracked. You can extend your own preset base in the same way.

---

## 5. Discord Rich Presence

[Exports.DiscordPresence.cs](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Wuwa/blob/main/Hi3Helper.Plugin.Wuwa/Exports.DiscordPresence.cs) overrides `GetCurrentDiscordPresenceInfoCore`, supplying the plugin's Discord application ID and large-icon URL from constants.

Follow the [Update2 example](update2.md) with your own application ID and assets. Optional tooltip and small-icon values can be null. Return the feature's support flag directly from your override; do not gate it on the incoming context's `IsFeatureAvailable` property.

---

## 6. Downloads and speed throttling

[WuwaGameInstaller.cs](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Wuwa/blob/main/Hi3Helper.Plugin.Wuwa/Management/WuwaGameInstaller.cs) organizes installer operations, while [WuwaGameInstaller.Download.cs](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Wuwa/blob/main/Hi3Helper.Plugin.Wuwa/Management/WuwaGameInstaller.Download.cs) contains the download routines.

The downloader creates a `SpeedLimiterService` context, accounts for bytes in its copy loop, and frees the context in `finally`. Use the same lifetime pattern shown in [Update4](update4.md). Report aggregate progress independently, and add [per-file reporting](update5.md) when your downloader can identify a meaningful current file.

Keep game-specific patching, verification, and manifest handling in the installer. Core supplies common contracts and helpers; it does not define your game's asset format or update algorithm.

---

## 7. Plugin self-update

[WuwaPluginSelfUpdate.cs](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Wuwa/blob/main/Hi3Helper.Plugin.Wuwa/WuwaPluginSelfUpdate.cs) inherits `PluginSelfUpdateBase`, exposes multiple CDN roots through `BaseCdnUrlSpan`, and creates its HTTP client with `PluginHttpClientBuilder`.

The [self-update example](create-plugin.md#7-implementing-plugin-self-update) follows the same pattern. Supply roots and manifests for your plugin, configure only the HTTP options those endpoints require, and release the updater when your plugin is disposed.

---

## Related guides

- [Heaven Burns Red Example](plugin-example-hbr.md) — Seraphim's preset, manifest, media, and runtime implementation.
- [Creating a Plugin](create-plugin.md) — base classes and complete override signatures.
- [API Extensions](extensions.md) — plugin hooks for update1 through update7.
- [Utilities](utilities.md) — HTTP clients, downloads, throttling, and unmanaged memory.
