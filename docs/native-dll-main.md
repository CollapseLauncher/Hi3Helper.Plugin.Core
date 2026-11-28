# Hot-Swappable Plugin — NativeDllMain Integration

Plugins can optionally use the **NativeDllMain** NuGet package for the **Hot-Swappable Plugin** feature. This integration provides the native entry point used for `LoadLibrary` / `FreeLibrary` handling, and is checked by the Core repository's test project.

The [Heaven Burns Red plugin (Seraphim)](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Seraphim) uses this package in its plugin project and exposes `DllProcessAttach` in `Exports.cs`. The steps below add the same integration to the plugin from [Getting Started](getting-started.md).

## Table of contents

1. [Add the NuGet package](#1-add-the-nuget-package)
2. [Expose DllProcessAttach](#2-expose-dllprocessattach)
3. [Publish the native plugin](#3-publish-the-native-plugin)
4. [Check the Hot-Swappable Plugin feature](#4-check-the-hot-swappable-plugin-feature)
5. [Plugin cleanup](#5-plugin-cleanup)

---

## 1. Add the NuGet package

Add the following reference to your plugin's `.csproj` file:

```xml
<ItemGroup>
  <PackageReference Include="NativeDllMain" Version="1.0.0" />
</ItemGroup>
```

This is the version used by [Seraphim's project](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Seraphim/blob/main/Hi3Helper.Plugin.HBR/Hi3Helper.Plugin.HBR.csproj). The reference belongs to the plugin project; Core does not require this package for plugins that do not implement the feature.

The package links a native `DllMain` implementation and defers the managed `DllProcessAttach` call until the Windows loader lock has been released. Its integration supports `win-x64` and `win-x86`; the Core guides use `win-x64`. See [NativeDllMain](https://github.com/Xpl0itR/NativeDllMain) for the package's implementation and platform requirements.

> [!NOTE]
> Keep the package's default `CreateThread` behavior for a plugin loaded through `LoadLibrary`. Do not enable `DllMainUseQueueUserApc` for this scenario: the managed entry point may never run. The package documents that option for DLLs loaded through the Import Address Table.

---

## 2. Expose DllProcessAttach

Add the following file alongside the `PluginEntryPoint` class from [Getting Started](getting-started.md#4-register-exports-and-expose-the-entry-point). Use the same namespace if your existing class has one:

```csharp
using System.Runtime.InteropServices;

public static partial class PluginEntryPoint
{
    [UnmanagedCallersOnly(EntryPoint = "DllProcessAttach")]
    private static void DllProcessAttach(nint hModule) { }
}
```

Keep the native export name `DllProcessAttach` and its `void(nint)` signature. The parameter receives the DLL's module handle. This is a direct native export, so it does not need to be registered with `SharedStatic.TryRegisterApiExport`.

[Seraphim's Exports.cs](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Seraphim/blob/main/Hi3Helper.Plugin.HBR/Exports.cs) places this method in the `Seraphim` exports class and leaves the body empty. Its existing static constructor still calls `Load<HBRPlugin>()`, and `TryGetApiExport` still resolves the Core API exports. When adding the method to the quick-start plugin, keep its existing module initializer and `TryGetApiExport` implementation too.

> [!TIP]
> Keep game configuration, network requests, and subsystem initialization in the existing `InitAsync` overrides. The attach callback runs on a separate thread; returning from `LoadLibrary` is not a signal that asynchronous plugin setup has finished.

Do not replace this method with a managed export named `DllMain`. NativeDllMain supplies the native `DllMain` implementation so that managed runtime initialization is deferred until after the loader lock is released.

---

## 3. Publish the native plugin

Use the existing [NativeAOT publish profile](getting-started.md#5-publish-with-nativeaot), including `PublishAot`, `NativeLib=Shared`, and `RuntimeIdentifier=win-x64`:

```sh
dotnet publish -p:PublishProfile=NativeAOT -c Release
```

From a Visual Studio Developer Command Prompt, check the published DLL:

```bat
dumpbin /exports bin\Release\net11.0\win-x64\publish\MyGamePlugin.dll
```

The output should contain both `TryGetApiExport` and `DllProcessAttach`. Test this published native DLL, rather than the managed build output.

---

## 4. Check the Hot-Swappable Plugin feature

The Core repository's `PluginTest` project includes a **Hot-Swappable Plugin** check in `TryPerformHotSwappablePlugin`. From the Core repository root, pass the absolute path to your published plugin:

```sh
dotnet run --project PluginTest/PluginTest.csproj -c Release -- NoWait "C:/Plugins/MyGamePlugin.dll"
```

The check looks for the direct `DllProcessAttach` export. When present, it prints `[HotSwappablePlugin]` diagnostics and attempts a `FreeLibrary` / `LoadLibrary` cycle before the normal Core API tests. Without the export, this check is skipped.

> [!NOTE]
> The current harness treats unload errors `40` and `80` as warnings and continues testing. Its `IsModuleLoaded` condition is also inverted in this checkout. Review `TryPerformHotSwappablePlugin` and the module-state check before relying on the output to confirm an unload. An overall successful test result alone does not confirm Hot-Swappable Plugin support.

This check runs before the normal plugin API calls. It does not exercise unloading after game initialization, downloads, or callbacks. See [Validation and Troubleshooting](testing.md#use-the-repository-harness) for the rest of the harness's behavior, including its network and update-file operations.

---

## 5. Plugin cleanup

The `FreePlugin` export calls the active plugin's `Free()` implementation. Plugin-owned resources still need to be released through the existing `Free()` / `Dispose()` path, including the installer and self-updater when the plugin owns them. See [Creating a Plugin](create-plugin.md#2-implementing-iplugin) and [preset disposal](create-plugin.md#3-implementing-ipluginpresetconfig).

Ensure that asynchronous operations, callbacks, and plugin threads have stopped before the DLL is unloaded. Cancellation requests alone do not mean that the work has finished. NativeDllMain supplies the attach integration; it does not stop these operations or release plugin-owned resources for you.

Release pins and unmanaged buffers only after the native operations using them have finished. See [Pinning unsafe pointers](utilities.md#7-pinning-unsafe-pointers) for pointer lifetime and ownership examples.

`FreePlugin` does not call `FreeLibrary`. Windows unloads a DLL when its module reference count reaches zero, so a successful `FreeLibrary` call alone does not prove that the module was removed. See the [Windows FreeLibrary documentation](https://learn.microsoft.com/en-us/windows/win32/api/libloaderapi/nf-libloaderapi-freelibrary) for the native lifetime rules.
