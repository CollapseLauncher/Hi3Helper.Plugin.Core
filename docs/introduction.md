# Introduction

`Hi3Helper.Plugin.Core` is a NativeAOT-compatible plugin framework for **Collapse Launcher**. It provides a set of COM-based interfaces and base classes that allow third-party developers to write game plugins — extending the launcher with support for additional games without modifying the launcher itself.

## Architecture overview

Plugins are compiled as native shared libraries (`.dll` on Windows) and loaded dynamically by the launcher at runtime. Communication between the launcher and the plugin uses [COM (Component Object Model)](https://learn.microsoft.com/en-us/windows/win32/com/the-component-object-model) interop via `System.Runtime.InteropServices.Marshalling`, which is fully compatible with .NET NativeAOT.

```text
Collapse Launcher
│
▼
Plugin.dll (NativeAOT)
├── TryGetApiExport(name) ──► SharedStatic / SharedStaticV1Ext<T>               (export registry)
│   ├── GetPlugin ──► IPlugin / PluginBase                                      (plugin metadata)
│   │   ├── GetPresetConfig(n) ──► IPluginPresetConfig / PluginPresetConfigBase
│   │   │   ├── IGameManager / GameManagerBase                                  (runtime management)
│   │   │   ├── IGameInstaller / GameInstallerBase                              (install / uninstall / update)
│   │   │   ├── ILauncherApiMedia / LauncherApiMediaBase                        (launcher backgrounds)
│   │   │   └── ILauncherApiNews / LauncherApiNewsBase                          (launcher news feed)
│   │   └── GetPluginSelfUpdater ──► IPluginSelfUpdate / PluginSelfUpdateBase
│   ├── Core exports                                                            (versions, cleanup, callbacks)
│   └── Extension exports                                                       (v0.1-update1 through update8)
└── DllProcessAttach                                                            (optional NativeDllMain integration)
```

> [!NOTE]
> - `TryGetApiExport` resolves a registered function pointer by name. Calling the `GetPlugin` export returns the root `IPlugin` interface, which exposes the per-region presets and the plugin self-updater. Each interface is paired with its corresponding base class in the diagram above.
> - `DllProcessAttach` is a separate native export used by the optional [Hot-Swappable Plugin](native-dll-main.md) integration. It is not part of the Core export registry or an API update package.

### Key concepts

| Concept | Description |
|---------|-------------|
| **`IPlugin` / `PluginBase`** | Root interface. Provides plugin metadata (name, author, version) and exposes one or more `IPluginPresetConfig` regions. |
| **`IPluginPresetConfig` / `PluginPresetConfigBase`** | Describes a single game region/zone (e.g. "Global", "SEA"). Holds all static metadata and references to the live management objects. |
| **`IGameManager` / `GameManagerBase`** | Handles game paths, versions, and installed/update/preload state. Game launching uses the update1 extension hooks. |
| **`IGameInstaller` / `GameInstallerBase`** | Handles installation, preload, uninstall, and game updates. |
| **`ILauncherApiMedia` / `LauncherApiMediaBase`** | Supplies launcher background images, icons, and other media. |
| **`ILauncherApiNews` / `LauncherApiNewsBase`** | Supplies the launcher news carousel and social media links. |
| **`IPluginSelfUpdate` / `PluginSelfUpdateBase`** | Allows the plugin DLL itself to be updated from a CDN. |
| **`SharedStatic`** | Static registry that maps export names to function pointers. The launcher calls `TryGetApiExport` to obtain any of these pointers at runtime. |

## API standard versioning

The current API standard version is **v0.1.8**. All plugins must implement at minimum the **v0.1 core** exports. Optional feature sets are versioned as update packages (`v0.1-update1`, `v0.1-update2`, etc.) and are handled automatically by `SharedStaticV1Ext<T>`.

| Update | Export(s) added | Description |
|--------|----------------|-------------|
| v0.1-update1 | `LaunchGameFromGameManagerAsync`, `IsGameRunning`, `WaitRunningGameAsync`, `KillRunningGame`, `GetPluginUpdateCdnList`, `SetDnsResolverCallbackAsync` | Game launch/runtime management, async DNS resolver, CDN self-update |
| v0.1-update2 | `GetCurrentDiscordPresenceInfo` | Discord Rich Presence |
| v0.1-update3 | `StartResizableWindowHookAsync` | Resizable window hook |
| v0.1-update4 | `RegisterSpeedThrottlerService` | Download speed throttling |
| v0.1-update5 | `SetPerFileProgressCallback` | Per-file install/download progress reporting |
| v0.1-update6 | `GetGameSettingsPage`, `SetGameSettingValue`, `ApplyGameSettings` | Declarative, launcher-rendered game settings pages |
| v0.1-update7 | `GetCurrentPluginPath`, `GetCurrentPluginDirectory`, `GetCurrentLoaderPath`, `GetCurrentLoaderDirectory` | Plugin and loader locations |
| v0.1-update8 | `RegisterSpeedThrottlerService2` | Download speed throttling v2 with service-owned contexts |

## Next steps

Follow the [Getting Started](getting-started.md) guide to create your first plugin.

For complete plugin examples, see the [Wuthering Waves](plugin-example-wuwa.md) and [Heaven Burns Red](plugin-example-hbr.md) walkthroughs.
