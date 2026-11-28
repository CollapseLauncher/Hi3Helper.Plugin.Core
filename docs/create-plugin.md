# Creating a Plugin — Full Guide

This guide covers the complete lifecycle of a Collapse Launcher plugin: project setup, implementing every interface, async patterns, self-update, and NativeAOT publishing.

## Table of contents

1. [Project setup](#1-project-setup)
2. [Implementing IPlugin](#2-implementing-iplugin)
3. [Implementing IPluginPresetConfig](#3-implementing-ipluginpresetconfig)
4. [Implementing IGameManager](#4-implementing-igamemanager)
5. [Implementing IGameInstaller](#5-implementing-igameinstaller)
6. [Implementing launcher API (media and news)](#6-implementing-the-launcher-api)
7. [Implementing plugin self-update](#7-implementing-plugin-self-update)
8. [Registering exports](#8-registering-exports)
9. [Async patterns with ComAsyncResult](#9-async-patterns-with-comasyncresult)
10. [NativeAOT publishing](#10-nativeaot-publishing)
11. [Build configurations](#11-build-configurations)

---

## 1. Project setup

Choose either a NuGet package reference or a direct reference to `Hi3Helper.Plugin.Core.csproj`. The project below uses the NuGet package; the alternative project reference is shown after it.

### `.csproj`

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net11.0</TargetFramework>
    <Platforms>x64</Platforms>
    <AllowUnsafeBlocks>true</AllowUnsafeBlocks>
    <Nullable>enable</Nullable>
    <IsAotCompatible>true</IsAotCompatible>
    <InvariantGlobalization>true</InvariantGlobalization>
    <LangVersion>preview</LangVersion>
    <Version>1.0.0.0</Version>
    <!-- Embed debug symbols so stack traces work in Release -->
    <DebugType>embedded</DebugType>
    <Configurations>Debug;Release;DebugNoReflection;ReleaseNoReflection</Configurations>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="Hi3Helper.Plugin.Core" Version="0.1.7" />
  </ItemGroup>

  <!-- NoReflection build configurations used for full NativeAOT trim -->
  <PropertyGroup Condition="'$(Configuration)'=='DebugNoReflection'">
    <DefineConstants>$(DefineConstants);DEBUG;USELIGHTWEIGHTJSONPARSER;MANUALCOM</DefineConstants>
    <Optimize>false</Optimize>
  </PropertyGroup>

  <PropertyGroup Condition="'$(Configuration)'=='ReleaseNoReflection'">
    <DefineConstants>$(DefineConstants);USELIGHTWEIGHTJSONPARSER;MANUALCOM</DefineConstants>
    <Optimize>true</Optimize>
  </PropertyGroup>
</Project>
```

### NuGet package

This example uses [Hi3Helper.Plugin.Core 0.1.7 from NuGet](https://www.nuget.org/packages/Hi3Helper.Plugin.Core/0.1.7). You can also add this reference from your plugin project directory:

```sh
dotnet add package Hi3Helper.Plugin.Core --version 0.1.7 --source https://api.nuget.org/v3/index.json
```

The package supports both `net10.0` and `net11.0`. See [Getting Started](getting-started.md#nuget-package) for installation details.

### Project reference

If you prefer to build Core from source, replace the `PackageReference` item above with a `ProjectReference`. For a Core checkout next to your plugin project directory:

```xml
<ItemGroup>
  <ProjectReference Include="..\Hi3Helper.Plugin.Core\Hi3Helper.Plugin.Core.csproj" />
</ItemGroup>
```

Adjust the path to your checkout and use a compatible target framework. The development project currently targets `net11.0`. Choose one Core reference in the plugin project; the remaining implementation steps apply to either option.

> [!WARNING]
> **NativeAOT and reflection**: Plugin code must be reflection-free wherever possible. Avoid `Type.GetType`, `Activator.CreateInstance`, or `Assembly.Load` calls. For JSON, use [`System.Text.Json` source generation](https://learn.microsoft.com/en-us/dotnet/standard/serialization/system-text-json/source-generation) (`JsonSerializerContext`) or low-level `Utf8JsonReader`/`Utf8JsonWriter`.

---

## 2. Implementing `IPlugin`

`IPlugin` is the root interface. Inherit `PluginBase`, which handles `CancelAsync` and proxy settings for you, and implement the abstract members.

```csharp
using Hi3Helper.Plugin.Core;
using Hi3Helper.Plugin.Core.Management.PresetConfig;
using Hi3Helper.Plugin.Core.Update;
using System;
using System.Runtime.InteropServices.Marshalling;

[GeneratedComClass]
public partial class MyPlugin : PluginBase
{
    // Keep a pinned static field so we can return a stable pointer
    private static readonly DateTime[]     _creationDate = GC.AllocateArray<DateTime>(1, pinned: true);
    private        readonly MyPresetConfig _preset       = new();

    static MyPlugin() => _creationDate[0] = new DateTime(2025, 6, 1, 0, 0, 0, DateTimeKind.Utc);

    // --- Required abstract overrides ---

    public override void GetPluginName(out string? result) => result = "My Awesome Game";

    public override void GetPluginDescription(out string? result) => result = "A plugin for My Awesome Game";

    public override void GetPluginAuthor(out string? result) => result = "YourName";

    public override unsafe void GetPluginCreationDate(out DateTime* result)
    {
        // Return a pointer to a *pinned static* field. Never return a pointer to a local variable.
        fixed (DateTime* ptr = _creationDate)
            result = ptr;
    }

    public override void GetPresetConfigCount(out int count) => count = 1; // one region in this example

    public override void GetPresetConfig(int index, out IPluginPresetConfig result)
    {
        result = index switch
        {
            0 => _preset,
            _ => throw new ArgumentOutOfRangeException(nameof(index))
        };
    }

    // --- Optional overrides ---

    // Provide an icon URL shown in the launcher
    public override void GetPluginAppIconUrl(out string result) => result = "https://example.com/icon.png";

    public override void GetNotificationPosterUrl(out string result) => result = string.Empty;

    // Return a self-updater so the launcher can keep the plugin DLL up to date
    private readonly MyPluginSelfUpdater _selfUpdater = new();
    public override void GetPluginSelfUpdater(out IPluginSelfUpdate? selfUpdate) => selfUpdate = _selfUpdater;

    public override void Dispose()
    {
        using (ThisInstanceLock.EnterScope())
        {
            if (IsDisposed)
                return;

            _selfUpdater.Free();
            base.Dispose();
        }
    }
}
```

> [!NOTE]
> `GetPluginAppIconUrl`, `GetNotificationPosterUrl`, and `GetPluginSelfUpdater` have default no-op implementations in `PluginBase`. Override only what you need.

---

## 3. Implementing `IPluginPresetConfig`

Each game region maps to one `PluginPresetConfigBase` instance. The base class implements all the COM glue; you just override properties.

```csharp
using Hi3Helper.Plugin.Core.Management;
using Hi3Helper.Plugin.Core.Management.Api;
using Hi3Helper.Plugin.Core.Management.PresetConfig;
using System.Collections.Generic;
using System.Runtime.InteropServices.Marshalling;
using System.Threading;
using System.Threading.Tasks;

[GeneratedComClass]
public partial class MyPresetConfig : PluginPresetConfigBase
{
    // ---- Static metadata (all abstract — must be provided) ----

    public override string? GameName                  => "My Awesome Game";
    public override string  GameExecutableName        => "MyGame.exe";
    public override string  GameAppDataPath           => @"%AppData%\MyGame";
    public override string  GameLogFileName           => "output_log.txt";
    public override string  GameVendorName            => "MyStudio";
    public override string  GameRegistryKeyName       => @"SOFTWARE\MyStudio\MyGame";

    public override string ProfileName               => "Global";
    public override string ZoneName                  => "Global";
    public override string ZoneFullName              => "My Awesome Game - Global";
    public override string ZoneDescription           => "Official global server.";
    public override string ZoneLogoUrl               => "https://cdn.example.com/logo.png";
    public override string ZonePosterUrl             => "https://cdn.example.com/poster.jpg";
    public override string ZoneHomePageUrl           => "https://example.com/";
    public override string LauncherGameDirectoryName => "MyGame";

    public override string       GameMainLanguage   => "en-US";
    public override List<string> SupportedLanguages => ["en-US", "zh-CN", "ja-JP"];

    public override GameReleaseChannel ReleaseChannel => GameReleaseChannel.Public;

    // ---- Live sub-systems (set during InitAsync) ----

    public override IGameManager?      GameManager      { get; set; }
    public override IGameInstaller?    GameInstaller    { get; set; }
    public override ILauncherApiMedia? LauncherApiMedia { get; set; }
    public override ILauncherApiNews?  LauncherApiNews  { get; set; }

    // ---- Async initialization (called by the launcher before using the config) ----

    protected override Task<int> InitAsync(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        // Instantiate your sub-systems here; keep the instances for this preset.
        var manager = GameManager ?? new MyGameManager();
        GameManager      = manager;
        GameInstaller    ??= new MyGameInstaller(manager);
        LauncherApiMedia ??= new MyLauncherApiMedia();
        LauncherApiNews  ??= new MyLauncherApiNews();

        return Task.FromResult(0);
    }

    public override void Dispose()
    {
        using (ThisInstanceLock.EnterScope())
        {
            if (IsDisposed)
                return;

            GameInstaller?.Free();
            GameInstaller = null;
            base.Dispose();
        }
    }
}
```

> [!TIP]
> The `InitAsync` method is the correct place to perform async setup (HTTP calls, file reads, etc.), because `PluginPresetConfigBase` inherits `InitializableTask`. The base class does not enforce one-time initialization or initialize on property access; add caching or refresh rules when needed.

---

## 4. Implementing `IGameManager`

`GameManagerBase` (in `Management/GameManagerBase.cs`) provides the default implementation wiring. Override the required members below. Game launching uses the [update1 extension hooks](update1.md#game-runtime-hooks).

```csharp
using Hi3Helper.Plugin.Core.Management;
using Hi3Helper.Plugin.Core.Utility;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices.Marshalling;
using System.Threading;
using System.Threading.Tasks;

[GeneratedComClass]
public partial class MyGameManager : GameManagerBase
{
    protected override HttpClient ApiResponseHttpClient { get; set; } =
        new PluginHttpClientBuilder().Create();

    protected override bool IsInstalled => !string.IsNullOrEmpty(CurrentGameInstallPath) &&
                                           CurrentGameVersion != GameVersion.Empty &&
                                           File.Exists(Path.Combine(CurrentGameInstallPath, "MyGame.exe"));

    protected override bool HasUpdate => IsInstalled &&
                                         ApiGameVersion != GameVersion.Empty &&
                                         CurrentGameVersion != ApiGameVersion;

    protected override bool HasPreload => IsInstalled &&
                                          ApiPreloadGameVersion != GameVersion.Empty;

    protected override Task<int> InitAsync(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        LoadConfig();

        // Fetch ApiGameVersion and, when available, ApiPreloadGameVersion here.
        return Task.FromResult(0);
    }

    protected override void SetCurrentGameVersionInner(in GameVersion gameVersion) => SaveConfig();

    protected override void SetGamePathInner(string gamePath) => SaveConfig();

    public override void LoadConfig() { /* Read persisted path/version here. */ }

    public override void SaveConfig() { /* Persist CurrentGameInstallPath/CurrentGameVersion here. */ }

    protected override Task<string?> FindExistingInstallPathAsyncInner(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        return Task.FromResult<string?>(null); // Add registry/store discovery here.
    }
}
```

---

## 5. Implementing `IGameInstaller`

`GameInstallerBase` supplies the COM plumbing. Async methods use `ComAsyncResult` (see [section 9](#9-async-patterns-with-comasyncresult)). Pass the game manager to its constructor and override the `Inner` methods. The example below demonstrates progress reporting; replace it with your game's installation logic.

```csharp
using Hi3Helper.Plugin.Core.Management;
using System.IO;
using System.Runtime.InteropServices.Marshalling;
using System.Threading;
using System.Threading.Tasks;

[GeneratedComClass]
public partial class MyGameInstaller(IGameManager manager) : GameInstallerBase(manager)
{
    protected override Task<int> InitAsync(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        return Task.FromResult(0);
    }

    // ---- Size queries ----

    protected override Task<long> GetGameSizeAsyncInner(
        GameInstallerKind kind, CancellationToken token)
    {
        // Return the total size in bytes for the given installer kind.
        return Task.FromResult(kind switch
        {
            GameInstallerKind.Install => 30_000_000_000L,
            GameInstallerKind.Update  => 1_500_000_000L,
            _                        => 0L
        });
    }

    protected override Task<long> GetGameDownloadedSizeAsyncInner(
        GameInstallerKind kind, CancellationToken token)
        => Task.FromResult(0L); // Query local disk for already-downloaded bytes.

    // ---- Installation ----

    protected override async Task StartInstallAsyncInner(
        InstallProgressDelegate?      progressDelegate,
        InstallProgressStateDelegate? progressStateDelegate,
        CancellationToken             token)
    {
        string installDir = EnsureAndGetGamePath();

        // Example progress only — replace with your download/extraction routine.
        var progress = new InstallProgress
        {
            TotalBytesToDownload = 30_000_000_000L
        };

        progressStateDelegate?.Invoke(InstallProgressState.Download);
        while (progress.DownloadedBytes < progress.TotalBytesToDownload)
        {
            token.ThrowIfCancellationRequested();
            progress.DownloadedBytes = System.Math.Min(progress.DownloadedBytes + 1024 * 1024, progress.TotalBytesToDownload);
            progressDelegate?.Invoke(in progress);
            await Task.Delay(10, token);
        }

        progressStateDelegate?.Invoke(InstallProgressState.Completed);
    }

    // ---- Update / Preload ----

    protected override Task StartUpdateAsyncInner(
        InstallProgressDelegate?      progressDelegate,
        InstallProgressStateDelegate? progressStateDelegate,
        CancellationToken             token)
        => StartInstallAsyncInner(progressDelegate, progressStateDelegate, token); // Simplified.

    protected override Task StartPreloadAsyncInner(
        InstallProgressDelegate?      progressDelegate,
        InstallProgressStateDelegate? progressStateDelegate,
        CancellationToken             token)
        => StartInstallAsyncInner(progressDelegate, progressStateDelegate, token); // Simplified.

    // ---- Uninstall (from IGameUninstaller) ----

    protected override Task UninstallAsyncInner(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        string installDir = EnsureAndGetGamePath();
        // This example assumes the directory contains only files owned by the game.
        if (Directory.Exists(installDir))
            Directory.Delete(installDir, recursive: true);

        return Task.CompletedTask;
    }

    public override void Dispose() => IsDisposed = true;
}
```

---

## 6. Implementing the Launcher API

Fetch and cache content in `InitAsync`. The getters return unmanaged entry arrays populated through the entry types' write methods; see [entry ownership](utilities.md#entry-array-ownership).

### Media (`ILauncherApiMedia`)

Provides background images, icons, and other visual assets to the launcher.

```csharp
using Hi3Helper.Plugin.Core;
using Hi3Helper.Plugin.Core.Management;
using Hi3Helper.Plugin.Core.Management.Api;
using Hi3Helper.Plugin.Core.Utility;
using System;
using System.Net.Http;
using System.Runtime.InteropServices.Marshalling;
using System.Threading;
using System.Threading.Tasks;

[GeneratedComClass]
public partial class MyLauncherApiMedia : LauncherApiMediaBase
{
    protected override HttpClient ApiResponseHttpClient { get; set; } = new PluginHttpClientBuilder().Create();

    protected override Task<int> InitAsync(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        return Task.FromResult(0); // Fetch/cache real media here.
    }

    public override void GetBackgroundFlag(out LauncherBackgroundFlag result) => result = LauncherBackgroundFlag.IsSourceFile | LauncherBackgroundFlag.TypeIsImage;

    public override void GetLogoFlag(out LauncherBackgroundFlag result) => result = LauncherBackgroundFlag.None;

    public override void GetBackgroundEntries(out nint handle,
                                              out int  count,
                                              out bool isDisposable,
                                              out bool isAllocated)
    {
        var memory = PluginDisposableMemory<LauncherPathEntry>.Alloc(1);
        try
        {
            memory[0].Write("https://cdn.example.com/bg.jpg", Span<byte>.Empty);
            handle       = memory.AsSafePointer();
            count        = 1;
            isDisposable = true;
            isAllocated  = true;
            // Ownership transfers with the returned array; do not dispose it here.
        }
        catch
        {
            memory[0].Dispose();
            memory.Dispose();
            throw;
        }
    }

    public override void GetLogoOverlayEntries(out nint handle,
                                               out int  count,
                                               out bool isDisposable,
                                               out bool isAllocated)
    {
        handle       = 0;
        count        = 0;
        isDisposable = false;
        isAllocated  = false;
    }
}
```

### News (`ILauncherApiNews`)

Provides the news / events feed shown in the launcher.

```csharp
using Hi3Helper.Plugin.Core;
using Hi3Helper.Plugin.Core.Management;
using Hi3Helper.Plugin.Core.Management.Api;
using Hi3Helper.Plugin.Core.Utility;
using System.Net.Http;
using System.Runtime.InteropServices.Marshalling;
using System.Threading;
using System.Threading.Tasks;

[GeneratedComClass]
public partial class MyLauncherApiNews : LauncherApiNewsBase
{
    protected override HttpClient ApiResponseHttpClient { get; set; } = new PluginHttpClientBuilder().Create();

    protected override Task<int> InitAsync(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        return Task.FromResult(0); // Fetch/cache real news here.
    }

    public override void GetNewsEntries(out nint handle,
                                        out int  count,
                                        out bool isDisposable,
                                        out bool isAllocated)
    {
        var memory = PluginDisposableMemory<LauncherNewsEntry>.Alloc(1);
        try
        {
            memory[0].Write("Version 2.0 is here!",
                            "A brand new chapter begins.",
                            "https://example.com/news/v2",
                            "2025-06-01",
                            LauncherNewsEntryType.Notice);

            handle       = memory.AsSafePointer();
            count        = 1;
            isDisposable = true;
            isAllocated  = true;
        }
        catch
        {
            memory[0].Dispose();
            memory.Dispose();
            throw;
        }
    }

    public override void GetCarouselEntries(out nint handle, out int count,
        out bool isDisposable, out bool isAllocated)
    {
        var memory = PluginDisposableMemory<LauncherCarouselEntry>.Alloc(1);
        try
        {
            memory[0].Write(null, "https://cdn.example.com/banner1.jpg", "https://example.com/news/1");
            handle       = memory.AsSafePointer();
            count        = 1;
            isDisposable = true;
            isAllocated  = true;
        }
        catch
        {
            memory[0].Dispose();
            memory.Dispose();
            throw;
        }
    }

    public override void GetSocialMediaEntries(out nint handle, out int count,
        out bool isDisposable, out bool isAllocated)
    {
        var memory = PluginDisposableMemory<LauncherSocialMediaEntry>.Alloc(1);
        try
        {
            memory[0].WriteDescription("Twitter / X");
            memory[0].WriteClickUrl("https://twitter.com/example");
            memory[0].WriteIcon("https://cdn.example.com/twitter.png");

            handle       = memory.AsSafePointer();
            count        = 1;
            isDisposable = true;
            isAllocated  = true;
        }
        catch
        {
            memory[0].Dispose();
            memory.Dispose();
            throw;
        }
    }
}
```

---

## 7. Implementing plugin self-update

Inherit `PluginSelfUpdateBase` and supply the CDN base URLs and an `HttpClient`. The core library constructs the URL by appending `manifest.json` to each CDN entry and tries them in order.

```csharp
using Hi3Helper.Plugin.Core.Update;
using Hi3Helper.Plugin.Core.Utility;
using System;
using System.Net.Http;
using System.Runtime.InteropServices.Marshalling;

[GeneratedComClass]
public partial class MyPluginSelfUpdater : PluginSelfUpdateBase
{
    private static readonly string[] CdnRoots =
    [
        "https://cdn-primary.example.com/myplugin/",
        "https://cdn-mirror.example.com/myplugin/"
    ];

    protected override ReadOnlySpan<string> BaseCdnUrlSpan => CdnRoots;

    protected override HttpClient UpdateHttpClient { get; } = new PluginHttpClientBuilder().Create();
}
```

Wire it up in `MyPlugin`:

```csharp
private readonly MyPluginSelfUpdater _selfUpdater = new();

public override void GetPluginSelfUpdater(out IPluginSelfUpdate? selfUpdate)
    => selfUpdate = _selfUpdater;

// The complete MyPlugin example above also frees the updater in Dispose().
```

`PluginSelfUpdateBase.TryPerformUpdateAsync` uses `checkForUpdatesOnly: true` to detect updates and `false` to download the update files. Both cases are handled by `PluginSelfUpdateBase.TryPerformUpdateAsync` automatically. The launcher coordinates replacement of the loaded DLL.

---

## 8. Registering exports

Create a single class that inherits `SharedStaticV1Ext<T>` to auto-register all standard and optional exports. Then expose the `TryGetApiExport` entry point as an `UnmanagedCallersOnly` export.

```csharp
using Hi3Helper.Plugin.Core;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

// Inherit SharedStaticV1Ext<T> to include
// all optional v0.1 extension exports (game launch, Discord RP, etc.)
public partial class MyPluginExports : SharedStaticV1Ext<MyPluginExports>
{
    [ModuleInitializer]
    public static void Initialize()
    {
        // Load<T> creates one instance of MyPlugin and stores it as the active IPlugin.
        // It must be called before the launcher calls TryGetApiExport.
        Load<MyPlugin>();
    }
}

public static partial class PluginEntryPoint
{
    /// <summary>
    /// Called by the launcher to obtain a function pointer for any named plugin export.
    /// Returns 0 on success, int.MinValue if the name is unknown.
    /// </summary>
    [UnmanagedCallersOnly(EntryPoint = "TryGetApiExport", CallConvs = [typeof(CallConvCdecl)])]
    public static unsafe int TryGetApiExport(char* apiName, void** outPtr)
        => SharedStatic.TryGetApiExportPointer(apiName, outPtr);
}
```

### Registered exports (v0.1 core)

| Export name | Description |
|-------------|-------------|
| `GetPluginStandardVersion` | Returns a pointer to the API standard version the plugin targets |
| `GetPluginVersion` | Returns a pointer to the plugin's own `GameVersion` |
| `GetPlugin` | Returns the COM interface pointer for `IPlugin` |
| `FreePlugin` | Releases the active `IPlugin` instance |
| `SetLoggerCallback` | Installs the launcher's log-sink callback |
| `SetDnsResolverCallback` | Installs a synchronous DNS override callback |

### Additional exports (v0.1-update1)

| Export name | Description |
|-------------|-------------|
| `GetPluginUpdateCdnList` | Returns the CDN URL array from `PluginSelfUpdateBase.BaseCdnUrlSpan` |
| `SetDnsResolverCallbackAsync` | Installs an asynchronous DNS override callback |

> [!NOTE]
> All values above are registered automatically by `SharedStatic` (core) and `SharedStaticV1Ext<T>` (extensions). You never have to call `TryRegisterApiExport` manually unless you are adding a custom export.

---

## 9. Async patterns with `ComAsyncResult`

All async operations in the plugin system return a `nint` that points to a `ComAsyncResult`. The base classes handle marshalling for their protected Task-based overrides.

Inside your base class implementations the conversion is already handled — just write normal `async Task<T>` methods. If you ever need to marshal manually:

```csharp
using Hi3Helper.Plugin.Core.Utility;
using System.Threading.Tasks;

// For a custom Task<long>-based export:
public static class MyAsyncExports
{
    public static nint GetSizeAsync()
        => Task.FromResult(30_000_000_000L).AsResult();
}
```

---

## 10. NativeAOT publishing

### Publish profile (`Properties/PublishProfiles/NativeAOT.pubxml`)

```xml
<Project>
  <PropertyGroup>
    <PublishAot>true</PublishAot>
    <NativeLib>Shared</NativeLib>
    <RuntimeIdentifier>win-x64</RuntimeIdentifier>
    <!-- Set true only for DebugNoReflection / ReleaseNoReflection -->
    <IlcDisableReflection>false</IlcDisableReflection>
  </PropertyGroup>
</Project>
```

### Publish command

```sh
dotnet publish -p:PublishProfile=NativeAOT -c Release
```

The output directory contains the compiled plugin `.dll` ready for deployment.

For the optional **Hot-Swappable Plugin** feature, see [NativeDllMain Integration](native-dll-main.md). Our Heaven Burns Red plugin uses this package and a `DllProcessAttach` export for the test project's free/load check.

---

## 11. Build configurations

When using the NuGet package, the plugin's `Configuration` selects the corresponding compiled Core variant for its target framework. The package includes all four variants for both `net10.0` and `net11.0`:

| Configuration | `MANUALCOM` | `USELIGHTWEIGHTJSONPARSER` | Notes |
|---------------|:-----------:|:--------------------------:|-------|
| `Debug`               |             |             | Standard debug build with reflection |
| `Release`             |             |             | Standard release build with reflection |
| `DebugNoReflection`   | ✓           | ✓           | NativeAOT debug; manual COM wrappers, explicit JSON parsing |
| `ReleaseNoReflection` | ✓           | ✓           | NativeAOT release; full tree-shaking |

- `MANUALCOM` switches the COM interop layer from `ComInterfaceMarshaller<T>` to hand-rolled ABI wrappers in the `ABI/` folder.
- `USELIGHTWEIGHTJSONPARSER` selects explicit JSON parsing in the parts of the library that support it. Source-generated serializers, such as the game-settings serializer, remain available. Use `Utf8JsonReader`/`Utf8JsonWriter` or `JsonDocument` in your own code.

Custom configuration names use the package's `Release` variant by default. To choose a different variant, set `Hi3HelperPluginCoreConfiguration` in your plugin project. For example:

```xml
<PropertyGroup Condition="'$(Configuration)' == 'Production'">
  <Hi3HelperPluginCoreConfiguration>ReleaseNoReflection</Hi3HelperPluginCoreConfiguration>
  <DefineConstants>$(DefineConstants);USELIGHTWEIGHTJSONPARSER;MANUALCOM</DefineConstants>
</PropertyGroup>
```

The package selects a precompiled Core assembly; it does not set your plugin's compiler constants or NativeAOT publish options. Keep your plugin's conditional code consistent with the chosen Core variant and use the [publish profile](#10-nativeaot-publishing). With a `ProjectReference`, the Core project is built from source using its own configuration and compiler constants.

---

## Summary

1. Add `Hi3Helper.Plugin.Core` NuGet reference to a net11.0 class library.
2. Subclass `PluginBase` → override metadata and `GetPresetConfig`.
3. Subclass `PluginPresetConfigBase` → override all abstract properties; instantiate sub-systems in `InitAsync`.
4. Subclass `GameManagerBase`, `GameInstallerBase`, `LauncherApiMediaBase`, `LauncherApiNewsBase` as needed.
5. Subclass `PluginSelfUpdateBase` if the plugin should self-update.
6. Create a class that inherits `SharedStaticV1Ext<T>` and calls `Load<TPlugin>()` in a `[ModuleInitializer]`.
7. Expose `TryGetApiExport` as `[UnmanagedCallersOnly]`.
8. Publish with NativeAOT.

See [API Extensions](extensions.md), [Async Interop](async-interop.md), and the [Wuthering Waves](plugin-example-wuwa.md) and [Heaven Burns Red](plugin-example-hbr.md) walkthroughs for additional implementation examples.
