# Update1: Game Runtime, CDN Discovery, and Async DNS

The `v0.1-update1` extension adds game launch and process management, plugin update CDN discovery, and asynchronous DNS integration.

## Table of contents

1. [Game runtime hooks](#game-runtime-hooks)
2. [Plugin update CDN discovery](#plugin-update-cdn-discovery)
3. [Asynchronous DNS](#asynchronous-dns)

---

## Game runtime hooks

`SharedStaticV1Ext<T>` registers these exports automatically:

| Export | Override |
|--------|----------|
| `LaunchGameFromGameManagerAsync` | `LaunchGameFromGameManagerCoreAsync` |
| `IsGameRunning` | `IsGameRunningCore` |
| `WaitRunningGameAsync` | `WaitRunningGameCoreAsync` |
| `KillRunningGame` | `KillRunningGameCore` |

Add the overrides to your exports class. The following example shows their signatures; replace the unsupported bodies with your game's process implementation:

```csharp
using Hi3Helper.Plugin.Core.Utility;
using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

public partial class MyPluginExports
{
    protected override (bool IsSupported, Task<bool> Task) LaunchGameFromGameManagerCoreAsync(
        GameManagerExtension.RunGameFromGameManagerContext context,
        string?                                            startArgument,
        bool                                               isRunBoosted,
        ProcessPriorityClass                               processPriority,
        CancellationToken                                  token)
        => (false, Task.FromResult(false));

    protected override bool IsGameRunningCore(
        GameManagerExtension.RunGameFromGameManagerContext context,
        out bool                                           isGameRunning,
        out DateTime                                       gameStartTime)
    {
        isGameRunning = false;
        gameStartTime = default;
        return false;
    }

    protected override (bool IsSupported, Task<bool> Task) WaitRunningGameCoreAsync(
        GameManagerExtension.RunGameFromGameManagerContext context,
        CancellationToken                                  token)
        => (false, Task.FromResult(false));

    protected override bool KillRunningGameCore(
        GameManagerExtension.RunGameFromGameManagerContext context,
        out bool                                           wasGameRunning,
        out DateTime                                       gameStartTime)
    {
        wasGameRunning = false;
        gameStartTime  = default;
        return false;
    }
}
```

`IsSupported` describes whether your plugin implements the operation. The Task's Boolean describes the operation result. For the synchronous hooks, return support separately from the running state in the `out` parameters.

Use `context.GameManager` and `context.PresetConfig` to identify the selected game's installation and executable. Track the same process across launch, query, wait, and kill. A supported game with no running process should report support with `isGameRunning = false`.

The launch hook also receives the requested arguments, priority, boost setting, and an optional game-log callback through its context. Keep process and log-reader resources alive while they are needed, and release them when the operation finishes.

When passing a log line to `PrintGameLogCallback`, pin the string for the callback's entire invocation. See the [pinned log callback example](utilities.md#strings-and-synchronous-callbacks).

> [!NOTE]
> The default hooks report unsupported. Registering the exports alone does not implement game launch.

### Current implementation limits

The current launch/wait proxies do not register an ordinary GUID cancellation reference, so your hook may receive `CancellationToken.None`. Verify cancellation with the Core version you ship. Intended cancellation stops waiting; explicit termination belongs in `KillRunningGameCore`.

For a complete implementation, see the Wuthering Waves plugin's [game launch hooks](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Wuwa/blob/main/Hi3Helper.Plugin.Wuwa/Exports.GameLaunch.cs) and the [plugin example walkthrough](plugin-example-wuwa.md#4-game-launch-and-process-tracking).

---

## Plugin update CDN discovery

Override `PluginSelfUpdateBase.BaseCdnUrlSpan` and return your updater from `GetPluginSelfUpdater`. `SharedStatic` exposes those roots through `GetPluginUpdateCdnList` automatically.

Use CDN roots that contain your plugin's `manifest.json` and update assets. An empty list means that no update CDN is available. You do not need to allocate a native URL array or register a separate export.

See [plugin self-update](create-plugin.md#7-implementing-plugin-self-update) for the updater class and manifest requirements.

---

## Asynchronous DNS

`SharedStatic` also registers `SetDnsResolverCallbackAsync`. Create your HTTP clients with `PluginHttpClientBuilder` to use the DNS service configured by the launcher; there is no additional plugin override.

Core prefers the asynchronous resolver and attempts the synchronous path if it fails. With neither callback installed, connections use normal DNS resolution. Resolver failures can still propagate to your request, so keep your normal error handling and cancellation.

See [DNS resolver callbacks](advanced.md#1-dns-resolver-callbacks) and [HTTP utilities](utilities.md#1-pluginhttpclientbuilder).

---

[All extensions](extensions.md) · [Update2](update2.md)
