# Getting Started

This guide walks you through creating a minimal Collapse Launcher plugin from scratch. At the end you will have a NativeAOT-compiled `.dll` that the launcher can load.

For a deeper look at each piece, see the [full plugin creation guide](create-plugin.md).

## Prerequisites

- [.NET 11 SDK](https://dotnet.microsoft.com/download) or later
- A C++ build toolchain (required by NativeAOT linker): [Visual Studio Build Tools](https://visualstudio.microsoft.com/downloads/#build-tools-for-visual-studio-2022) with the **Desktop development with C++** workload
- x64 Windows target (current supported runtime)

## 1. Create the project

```sh
dotnet new classlib -n MyGamePlugin -f net11.0
cd MyGamePlugin
```

Choose one of the following ways to reference the Core library: use the published NuGet package, or reference `Hi3Helper.Plugin.Core.csproj` from a local checkout.

### NuGet package

The Core library is available as [Hi3Helper.Plugin.Core 0.1.7 on NuGet](https://www.nuget.org/packages/Hi3Helper.Plugin.Core/0.1.7). The package includes assemblies for .NET 10 and .NET 11; the example below uses .NET 11.

From your plugin project directory, add the package:

```sh
dotnet add package Hi3Helper.Plugin.Core --version 0.1.7 --source https://api.nuget.org/v3/index.json
```

Edit the `.csproj` so it looks like this:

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
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="Hi3Helper.Plugin.Core" Version="0.1.7" />
  </ItemGroup>
</Project>
```

> [!NOTE]

The package selects the Core variant matching `Debug`, `Release`, `DebugNoReflection`, or `ReleaseNoReflection`. See [build configurations](create-plugin.md#11-build-configurations) for custom configuration names and plugin compiler constants.

### Project reference

To develop against a local Core checkout, replace the package reference with a `ProjectReference`. For example, if the Core repository is next to your `MyGamePlugin` directory:

```xml
<ItemGroup>
  <ProjectReference Include="..\Hi3Helper.Plugin.Core\Hi3Helper.Plugin.Core.csproj" />
</ItemGroup>
```

Use one of these Core references in your plugin project. The development project currently targets `net11.0`; use a compatible plugin target framework when referencing it directly.

`Load<MyPlugin>()` reads the plugin assembly version; see [automatic versioning](update7.md#automatic-versioning).

## 2. Create your `IPlugin` implementation

Create `MyPlugin.cs`:

```csharp
using Hi3Helper.Plugin.Core;
using Hi3Helper.Plugin.Core.Management.PresetConfig;
using Hi3Helper.Plugin.Core.Update;
using System;
using System.Runtime.InteropServices.Marshalling;

[GeneratedComClass]
public partial class MyPlugin : PluginBase
{
    private static readonly DateTime[]     _creationDate = GC.AllocateArray<DateTime>(1, pinned: true);
    private        readonly MyPresetConfig  _preset      = new();

    static MyPlugin() => _creationDate[0] = new DateTime(2025, 6, 1, 0, 0, 0, DateTimeKind.Utc);

    public override void GetPluginName(out string? result)        => result = "My Game Plugin";
    public override void GetPluginDescription(out string? result) => result = "Plugin for My Awesome Game";
    public override void GetPluginAuthor(out string? result)      => result = "YourName";

    public override unsafe void GetPluginCreationDate(out DateTime* result)
    {
        fixed (DateTime* ptr = _creationDate)
            result = ptr;
    }

    public override void GetPresetConfigCount(out int count)  => count = 1;

    public override void GetPresetConfig(int index, out IPluginPresetConfig result)
    {
        result = index switch
        {
            0 => _preset,
            _ => throw new ArgumentOutOfRangeException(nameof(index))
        };
    }
}
```

## 3. Create your `IPluginPresetConfig` implementation

Create `MyPresetConfig.cs`:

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
    public override string? GameName                  => "My Awesome Game";
    public override string  GameExecutableName        => "MyGame.exe";
    public override string  GameAppDataPath           => @"%AppData%\MyGame";
    public override string  GameLogFileName           => "output_log.txt";
    public override string  GameVendorName            => "MyStudio";
    public override string  GameRegistryKeyName       => @"SOFTWARE\MyStudio\MyGame";
    public override string  ProfileName               => "Global";
    public override string  ZoneName                  => "Global";
    public override string  ZoneFullName              => "My Awesome Game - Global";
    public override string  ZoneDescription           => "Global server.";
    public override string  ZoneLogoUrl               => "https://example.com/logo.png";
    public override string  ZonePosterUrl             => "https://example.com/poster.jpg";
    public override string  ZoneHomePageUrl           => "https://example.com/";
    public override string  GameMainLanguage          => "en-US";
    public override string  LauncherGameDirectoryName => "MyGame";

    public override GameReleaseChannel  ReleaseChannel     => GameReleaseChannel.Public;
    public override List<string>        SupportedLanguages => ["en-US", "zh-CN", "ja-JP"];

    // Wire up optional sub-systems after they are instantiated in InitAsync
    public override IGameManager?      GameManager      { get; set; }
    public override IGameInstaller?    GameInstaller    { get; set; }
    public override ILauncherApiMedia? LauncherApiMedia { get; set; }
    public override ILauncherApiNews?  LauncherApiNews  { get; set; }

    protected override Task<int> InitAsync(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        return Task.FromResult(0);
    }
}
```

> [!NOTE]
> This minimal preset has no game subsystems yet. Override `InitAsync` to replace the base demonstration and add the implementations from the full guide.

## 4. Register exports and expose the entry point

Create `PluginExports.cs`. This wires up all required function-pointer exports and exposes the single `TryGetApiExport` entry point that the launcher calls:

```csharp
using Hi3Helper.Plugin.Core;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

// Inheriting SharedStaticV1Ext<T> registers all standard + optional v0.1 exports.
public partial class MyPluginExports : SharedStaticV1Ext<MyPluginExports>
{
    [ModuleInitializer]
    public static void Initialize() => Load<MyPlugin>();
}

public static partial class PluginEntryPoint
{
    /// <summary>
    /// Single entry point used by the launcher to resolve any plugin function by name.
    /// </summary>
    [UnmanagedCallersOnly(EntryPoint = "TryGetApiExport", CallConvs = [typeof(CallConvCdecl)])]
    public static unsafe int TryGetApiExport(char* apiName, void** outPtr)
        => SharedStatic.TryGetApiExportPointer(apiName, outPtr);
}
```

> [!NOTE]
> `SharedStaticV1Ext<T>` is a subclass of `SharedStatic` that also registers the optional v0.1 extension exports (game launch, Discord Rich Presence, etc.). Use plain `SharedStatic` only if you need the absolute minimum export surface.

## 5. Publish with NativeAOT

Add a publish profile at `Properties/PublishProfiles/NativeAOT.pubxml`:

```xml
<Project>
  <PropertyGroup>
    <PublishAot>true</PublishAot>
    <NativeLib>Shared</NativeLib>
    <RuntimeIdentifier>win-x64</RuntimeIdentifier>
    <!-- Keep false unless you are targeting DebugNoReflection / ReleaseNoReflection -->
    <IlcDisableReflection>false</IlcDisableReflection>
  </PropertyGroup>
</Project>
```

Publish:

```sh
dotnet publish -p:PublishProfile=NativeAOT -c Release
```

The resulting `.dll` in the publish output directory is ready to be loaded by Collapse Launcher.

---

## What's next?

| Topic | Guide |
|-------|-------|
| Full walkthrough with game management and self-update | [Creating a Plugin — full guide](create-plugin.md) |
| Optional extension implementations | [API Extensions](extensions.md) |
| Complete plugin examples | [Wuthering Waves](plugin-example-wuwa.md) · [Heaven Burns Red](plugin-example-hbr.md) |
| API reference | [API docs](../api/Hi3Helper.Plugin.Core.yml) |
