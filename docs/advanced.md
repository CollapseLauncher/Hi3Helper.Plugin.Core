# Advanced Topics

## Table of contents

1. [DNS resolver callbacks](#1-dns-resolver-callbacks)
2. [Proxy settings](#2-proxy-settings)
3. [Discord Rich Presence](#3-discord-rich-presence)
4. [Multi-region plugins](#4-multi-region-plugins)
5. [Per-file install progress](#5-per-file-install-progress)
6. [Game settings pages](#6-game-settings-pages)
7. [Game launch and window hooks](#7-game-launch-and-window-hooks)

---

## 1. DNS resolver callbacks

The launcher can override how DNS resolution works in the plugin by installing a callback via one of two exports.

| Export | Callback type | Description |
|--------|--------------|-------------|
| `SetDnsResolverCallback` | `SharedDnsResolverCallback` | Synchronous resolver — the launcher writes resolved IP strings into a plugin-provided buffer |
| `SetDnsResolverCallbackAsync` | `SharedDnsResolverCallbackAsync` | Asynchronous resolver — returns a `ComAsyncResult` pointer; preferred when available |

**You do not need to wire these callbacks manually.** `PluginHttpClientBuilder.Create()` automatically hooks them into the `SocketsHttpHandler.ConnectCallback` of every `HttpClient` it produces. As long as you create all HTTP clients through `PluginHttpClientBuilder`, DNS override works transparently.

### How it works under the hood

When `PluginHttpClientBuilder.Create()` builds its `SocketsHttpHandler`, it sets `handler.ConnectCallback = ExternalDnsConnectCallback`. That callback:

1. Checks `SharedStatic.InstanceDnsResolverCallbackAsync` first (async preferred).
2. Falls back to `SharedStatic.InstanceDnsResolverCallback` (sync).
3. If neither is set, falls through to .NET's default DNS resolution.

> [!NOTE]
> The builder's callback controls TCP connections. If an installed async resolver fails and no synchronous callback is available, resolution fails rather than automatically falling back to system DNS.

The sync callback receives a flat UTF-16 write buffer (`char*`) and a count. The async callback returns a `nint` pointing to a `ComAsyncResult` whose result is a linked list of `DnsARecordResult` structs.

### Passing a custom resolver to non-HTTP sockets

The resolver callback fields on `SharedStatic` are internal, so plugin code cannot call them directly for raw TCP sockets. Use .NET's socket/DNS APIs or a separate resolver integration for those connections.

---

## 2. Proxy settings

The launcher calls `IPlugin.SetPluginProxySettings` to push proxy configuration (or to clear it). `PluginBase` already implements this method — it writes the values into the three internal static fields:

| Field | Type | Description |
|-------|------|-------------|
| `SharedStatic.ProxyHost` | `Uri?` | Parsed proxy URI, or `null` when disabled |
| `SharedStatic.ProxyUsername` | `string?` | Proxy username |
| `SharedStatic.ProxyPassword` | `string?` | Proxy password |

`PluginHttpClientBuilder` reads proxy configuration inside `Create()`. In the current implementation, `IsUseSystemProxy` is always `true`, and the supplied custom proxy is assigned only when it is `false`. The builder therefore uses the system proxy rather than applying the stored custom URI and credentials.

**No action is required from the plugin author** to enable system proxy behavior. Changes to stored settings do not reconfigure an existing `HttpClient`; verify custom-proxy support in the Core version you ship.

> [!WARNING]
> If you create `HttpClient` instances manually (e.g. `new HttpClient()`), they will **not** inherit the launcher's DNS callbacks. Always use `PluginHttpClientBuilder.Create()`.

---

## 3. Discord Rich Presence

The launcher can query a plugin for Discord Rich Presence details for the currently active game region. This is an **optional** feature gated behind the `v0.1-update2` extension export `GetCurrentDiscordPresenceInfo`.

### Enabling Discord RP in your plugin

Override `GetCurrentDiscordPresenceInfoCore` in your `SharedStaticV1Ext<T>` subclass:

```csharp
using Hi3Helper.Plugin.Core;
using Hi3Helper.Plugin.Core.DiscordPresence;
using Hi3Helper.Plugin.Core.Management.PresetConfig;
using System.Runtime.CompilerServices;

public partial class MyPluginExports : SharedStaticV1Ext<MyPluginExports>
{
    /// <summary>
    /// Called by the launcher to obtain Discord Rich Presence data for <paramref name="context"/>.
    /// Return false if the active region does not support Discord RP.
    /// </summary>
    protected override bool GetCurrentDiscordPresenceInfoCore(
        DiscordPresenceExtension.DiscordPresenceContext context,
        out ulong   presenceId,
        out string? largeIconUrl,
        out string? largeIconTooltip,
        out string? smallIconUrl,
        out string? smallIconTooltip)
    {
        presenceId       = 1234567890123456789UL; // your Discord Application ID
        largeIconUrl     = "my_game_logo";  // asset name or full URL (max 256 chars)
        largeIconTooltip = "My Awesome Game";
        smallIconUrl     = "my_game_small"; // optional
        smallIconTooltip = "Playing now";
        return true;
    }
}
```

See [Update2](update2.md) for the extension details and current Core implementation limitation. Do not gate the plugin override on `context.IsFeatureAvailable`; that context does not yet contain the presence values supplied by your override.

> [!NOTE]
> The default implementation in `SharedStaticV1Ext<T>` returns `false`, so if you do not override `GetCurrentDiscordPresenceInfoCore`, Discord RP is simply disabled.

---

## 4. Multi-region plugins

A single plugin DLL can expose multiple game regions (e.g. Global, SEA, China) by returning more than one `IPluginPresetConfig` from the `IPlugin` implementation. The launcher iterates from index `0` to `count - 1`.

### Example: two regions

```csharp
using Hi3Helper.Plugin.Core;
using Hi3Helper.Plugin.Core.Management.PresetConfig;
using System;
using System.Runtime.InteropServices.Marshalling;

[GeneratedComClass]
public partial class MyPlugin : PluginBase
{
    private static readonly DateTime[] _creationDate = GC.AllocateArray<DateTime>(1, pinned: true);
    private readonly IPluginPresetConfig[] _presets =
        [new MyGlobalPresetConfig(), new MySeaPresetConfig()];

    static MyPlugin()
        => _creationDate[0] = new DateTime(2025, 6, 1, 0, 0, 0, DateTimeKind.Utc);

    public override void GetPluginName(out string? result)        => result = "My Awesome Game";
    public override void GetPluginDescription(out string? result) => result = "Multi-region plugin";
    public override void GetPluginAuthor(out string? result)      => result = "YourName";

    public override unsafe void GetPluginCreationDate(out DateTime* result)
    {
        fixed (DateTime* ptr = _creationDate)
            result = ptr;
    }

    // Tell the launcher there are two regions
    public override void GetPresetConfigCount(out int count) => count = 2;

    public override void GetPresetConfig(int index, out IPluginPresetConfig result)
    {
        result = index switch
        {
            0 => _presets[0],
            1 => _presets[1],
            _ => throw new ArgumentOutOfRangeException(nameof(index))
        };
    }
}
```

Each preset config is a separate subclass with its own metadata. These examples inherit the remaining properties from `MyPresetConfig` in Getting Started:

```csharp
using Hi3Helper.Plugin.Core.Management;
using Hi3Helper.Plugin.Core.Management.Api;
using System.Runtime.InteropServices.Marshalling;

[GeneratedComClass]
public partial class MyGlobalPresetConfig : MyPresetConfig
{
    public override string? GameName     => "My Awesome Game";
    public override string  ProfileName  => "Global";
    public override string  ZoneName     => "Global";
    public override string  ZoneFullName => "My Awesome Game - Global";

    // ... other required properties
    public override GameReleaseChannel ReleaseChannel => GameReleaseChannel.Public;
    public override System.Collections.Generic.List<string> SupportedLanguages => ["en-US", "ja-JP"];
    public override IGameManager?      GameManager      { get; set; }
    public override IGameInstaller?    GameInstaller    { get; set; }
    public override ILauncherApiMedia? LauncherApiMedia { get; set; }
    public override ILauncherApiNews?  LauncherApiNews  { get; set; }

    // other abstract overrides...
}

[GeneratedComClass]
public partial class MySeaPresetConfig : MyPresetConfig
{
    public override string? GameName                                           => "My Awesome Game";
    public override string  ProfileName                                        => "SEA";
    public override string  ZoneName                                           => "SEA";
    public override string  ZoneFullName                                       => "My Awesome Game - SEA";
    public override GameReleaseChannel ReleaseChannel                          => GameReleaseChannel.Public;
    public override System.Collections.Generic.List<string> SupportedLanguages => ["en-US", "id-ID", "th-TH"];

    // ... other required properties pointing to SEA CDN endpoints
    public override IGameManager?      GameManager      { get; set; }
    public override IGameInstaller?    GameInstaller    { get; set; }
    public override ILauncherApiMedia? LauncherApiMedia { get; set; }
    public override ILauncherApiNews?  LauncherApiNews  { get; set; }
}
```

### Tips

- **Shared `HttpClient`** — if both regions share the same CDN, create a single static `HttpClient` (via `PluginHttpClientBuilder`) and reuse it in both preset config `InitAsync` implementations. Coordinate disposal: `LauncherApiBase` disposes its own client by default.
- **`ProfileName` vs `ZoneName`** — `ZoneName` is the short display label in the launcher UI. `ProfileName` is used as an internal grouping key; it can be the same as `ZoneName`.
- **Region ordering** — the launcher displays regions in the order the plugin returns them (index 0 first). Put the most common region first.
- **Locale handling** — `SharedStatic.PluginLocaleCode` is set by the launcher via `IPlugin.SetPluginLocaleId`. Both preset configs read the same `PluginLocaleCode`, so use it when requesting localized content for either region.

---

## 5. Per-file install progress

The launcher can receive per-file download progress from the plugin via the `v0.1-update5` extension export `SetPerFileProgressCallback`. This lets the launcher display fine-grained progress for each individual file being downloaded, rather than just the aggregate bytes.

**No extra setup is required.** The export is automatically registered by `SharedStaticV1Ext<T>`. If the launcher supports it, it will call `SetPerFileProgressCallback` with a function pointer after loading the plugin. If the launcher does not support it, the callback is never set and calls to `InvokePerFileProgress` are no-ops.

### Reporting progress from your installer

Call `SharedStaticV1Ext.InvokePerFileProgress` each time you have a new byte count for the current file:

```csharp
using Hi3Helper.Plugin.Core;

// Inside your download loop, after each chunk written:
SharedStaticV1Ext.InvokePerFileProgress(perFileDownloadedBytes, perFileTotalBytes);
```

The helper is null-checked internally — it is always safe to call regardless of whether the launcher has registered a callback.

### `InstallPerFileProgress` struct layout

```
Offset  Field                   Type    Description
 00–08  PerFileDownloadedBytes  long    Bytes downloaded so far for this file
 08–16  PerFileTotalBytes       long    Total size of this file in bytes
```


---

## 6. Game settings pages

The `v0.1-update6` extension lets a plugin describe a native game settings page without taking a dependency on WinUI. Collapse renders the page using its own controls and styling. The supported entry kinds are toggle, text, number, slider, and choice.

Override the three game-settings methods on your `SharedStaticV1Ext<T>` implementation:

```csharp
using Hi3Helper.Plugin.Core;
using Hi3Helper.Plugin.Core.Management.PresetConfig;
using Hi3Helper.Plugin.Core.UI.Settings;
using System;
using System.Globalization;

public sealed class PluginExports : SharedStaticV1Ext<PluginExports>
{
    private bool _fullscreen = true;
    private double _volume = 80;
    private string _language = "en";

    protected override GameSettingsPage? GetGameSettingsPageCore(IPluginPresetConfig presetConfig) =>
        new([
            new GameSettingsSection("Display", [
                GameSettingEntry.Toggle("fullscreen", "Fullscreen", _fullscreen),
                GameSettingEntry.Slider("volume", "Volume", _volume, 0, 100, 1),
                GameSettingEntry.Choice("language", "Language", _language, [
                    new GameSettingChoice("en", "English"),
                    new GameSettingChoice("ja", "Japanese")
                ])
            ])
        ]) { Title = "Game settings" };

    protected override void SetGameSettingValueCore(IPluginPresetConfig presetConfig,
                                                      string key, string value)
    {
        switch (key)
        {
            case "fullscreen":
                _fullscreen = bool.Parse(value);
                break;
            case "volume":
                _volume = double.Parse(value, CultureInfo.InvariantCulture);
                break;
            case "language":
                _language = value;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(key));
        }
    }

    protected override void ApplyGameSettingsCore(IPluginPresetConfig presetConfig)
    {
        // Validate and persist the values received by SetGameSettingValueCore.
    }
}
```

Each entry must have a key unique within the page. Collapse sends booleans and numbers as invariant strings. `SetGameSettingValueCore` should update pending plugin state; persist that state in `ApplyGameSettingsCore`. Throwing from either callback returns the error to the launcher and displays it on the page.

> [!NOTE]
> The example above keeps state for a single preset. For multiple presets, keep separate pending values for each, as shown in [Update6](update6.md).

The page is optional per preset: return `null` from `GetGameSettingsPageCore` when the selected preset has no game settings. Older plugins do not export the update6 functions, so Collapse keeps their Game Settings navigation item hidden.

### Contract and validation

The types in `Hi3Helper.Plugin.Core.UI.Settings` describe a page (`GameSettingsPage`), its sections (`GameSettingsSection`), entries (`GameSettingEntry`), and choice values (`GameSettingChoice`). `GameSettingKind` selects the control. Text entries support a placeholder; number and slider entries support minimum, maximum, and step; choice entries provide stored values and display titles.

Plugins must validate keys, numeric bounds, and choice values before persisting them. The contract describes controls; it does not implement game-specific validation or configuration storage. Keep pending state specific to the selected preset.

### Export registration

`SharedStaticV1Ext<T>` registers the three update6 exports automatically and handles serialization and marshalling around your overrides. See the [Update6 guide](update6.md) for an example with pending state stored per preset.

These APIs require both a Core build containing update6 and a launcher implementation that renders the contract. Updating Core alone does not add a settings UI to an older launcher. The v0.1 core exports remain the minimum plugin requirement; update6 is optional.

---

## 7. Game launch and window hooks

Runtime hooks belong to your exports subclass, rather than `GameManagerBase`. The context type is `GameManagerExtension.RunGameFromGameManagerContext` in `Hi3Helper.Plugin.Core.Utility`; it supplies `GameManager` and `PresetConfig`.

| Hook | Result and responsibility |
|------|---------------------------|
| `LaunchGameFromGameManagerCoreAsync(context, startArgument, isRunBoosted, processPriority, token)` | `(bool IsSupported, Task<bool> Task)`; start the game and wait for exit. Respect requested priority/boost settings where supported. |
| `IsGameRunningCore(context, out isGameRunning, out gameStartTime)` | Return whether the mechanism is supported separately from the actual running state. |
| `WaitRunningGameCoreAsync(context, token)` | `(bool IsSupported, Task<bool> Task)`; wait for a previously started/discovered process. |
| `KillRunningGameCore(context, out wasGameRunning, out gameStartTime)` | Return support separately from whether a game was running; terminate the tracked game when requested. |
| `StartResizableWindowHookCoreAsync(context, executableName, height, width, executableDirectory, token)` | `(bool IsSupported, Task<bool> Task)`; implement the optional update3 window behavior and its lifetime. |

For the asynchronous hooks, return `(false, Task.FromResult(false))` when unsupported. Otherwise return `(true, operationTask)`. Preserve the Task contract at the ABI even if the internal implementation uses ValueTask. The caller awaits a Boolean result.

Use a process identity that belongs to the selected preset, and distinguish the support flag from success or current running state. Cancellation is intended to stop the wait without implicitly killing the game. The current runtime proxies have a GUID-registration limitation; see [Update1](update1.md#current-implementation-limits) and [Update3](update3.md#cancellation-and-lifetime) before relying on cancellation. Track process lifetime independently so `IsGameRunningCore`, `WaitRunningGameCoreAsync`, and `KillRunningGameCore` agree on the same process.

The default hooks report unsupported; implement the hooks your game requires. Test supported, unsupported, cancellation, normal exit, and already-running paths before enabling the feature.

The [API Extensions overview](extensions.md) links the dedicated guide for every update.
