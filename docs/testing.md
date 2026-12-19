# Validation and Troubleshooting

Validate the **published native DLL** as well as the managed build. The guides target this checkout's `net11.0` Core project. An older release can have a different framework or API surface.

The [0.1.7 NuGet package](https://www.nuget.org/packages/Hi3Helper.Plugin.Core/0.1.7) also includes `net10.0` assemblies. See [NuGet setup](getting-started.md#nuget-package) for installation, or [project references](getting-started.md#project-reference) for a source checkout. Validate the target framework and Core variant used by the plugin you publish.

## Build and publish

From your plugin project:

```sh
dotnet build -c Release
dotnet publish -p:PublishProfile=NativeAOT -c Release
```

Use the profile in [Getting Started](getting-started.md#5-publish-with-nativeaot), including `PublishAot`, `NativeLib=Shared`, and `win-x64`. Native publishing requires the Windows C++ toolchain. When distributing a reflection-free build, publish and test its matching configuration too; see [build configurations](create-plugin.md#11-build-configurations).

## Verify the entry point

The loader resolves **`TryGetApiExport`** with the Cdecl signature `int(char* name, void** address)`. Keep this name and signature on your plugin's exports class.

From a Visual Studio Developer Command Prompt, inspect the exported symbol:

```bat
dumpbin /exports bin\Release\net11.0\win-x64\publish\MyGamePlugin.dll
```

The output must include `TryGetApiExport`. Load from `publish`, not the ordinary managed build output.

## Use the repository harness

Core includes the `PluginTest` console project. From the Core repository root, the following runs its game settings contract checks without loading a plugin:

```sh
dotnet run --project PluginTest/PluginTest.csproj -c Release -- NoWait GameSettingsContract
```

The harness also accepts an absolute native DLL path:

```sh
dotnet run --project PluginTest/PluginTest.csproj -c Release -- NoWait "C:/Plugins/MyGamePlugin.dll"
```

Inspect `PluginTest/Program.cs` before using that mode. It exercises native load/reload, callbacks, metadata, launcher media, and plugin updates. It can contact configured CDNs and write update files. Its full test sequence expects more than a metadata-only plugin; use targeted checks for the quick-start example.

The harness calls its NativeDllMain check **Hot-Swappable Plugin** (`TryPerformHotSwappablePlugin`). It detects `DllProcessAttach` and attempts a free/load cycle before the normal API tests. See [NativeDllMain Integration](native-dll-main.md#4-check-the-hot-swappable-plugin-feature) for the optional plugin implementation and the current check's limitations. A successful run is not a guarantee that arbitrary background callbacks or plugin threads are safe to unload. Quiesce them explicitly in a host/plugin integration.

## Integration checks

| Area | What to exercise |
|------|------------------|
| Metadata and versions | Verify name, creation date pointer, preset count, repeated retrieval of the same presets, plugin assembly version, and Core standard version. |
| Initialization | Check that your overrides complete without the demonstration delay, and verify refresh/retry behavior in the launcher. |
| Manager and installer | Set a path, query versions/states, run supported operations, and check aggregate phase/file/byte progress. Unsupported operations should fail clearly. |
| Async ABI | Test completed and delayed Task/ValueTask operations, faults, and cancellation. Match both the task family and exact unmanaged result type. |
| Optional features | Check supported and unsupported hooks, and settings present/absent for each preset. |
| Throttling | Exercise the v2 service, two-callback v1 fallback, legacy registration, and unavailable-service paths. Balance context allocation/free calls and finish shared-context users before cleanup; see [Update8](update8.md#4-validation). |
| HTTP | Check redirects/cookies if enabled, actual resolver behavior, and system/custom proxy behavior for the shipped Core version. |
| Ownership | Keep transferred buffers valid, release plugin-owned arrays and nested entries, and free throttle contexts after all users finish. |
| Shutdown | Stop background work and release plugin-owned resources without leaving callbacks or operations running. |

## Common problems

| Symptom | Likely cause and correction |
|---------|-----------------------------|
| Loader cannot find the entry point | Export `TryGetApiExport` with Cdecl, include `NativeLib=Shared`, and load the NativeAOT publish output. |
| Compiler rejects an override | Match the current source: `InitAsync(CancellationToken)` returns `Task<int>`; installer methods end in `Inner`; media/news getters return unmanaged arrays. |
| Framework reference fails | The plugin must target a framework compatible with the referenced Core build. The current source uses .NET 11. |
| Initialization waits ten seconds | Replace the `InitializableTask` demonstration implementation. |
| `InvalidOperationException` mentions Task/ValueTask | An export changed its task family or result contract. Preserve the endpoint's documented contract; see [async interop](async-interop.md). |
| Game will not launch despite registered update1 exports | Override the runtime hooks; registration alone leaves the default unsupported implementations. |
| Discord presence is always unavailable | Do not check the producer context's `IsFeatureAvailable` before returning presence data; see [presence integration](advanced.md#3-discord-rich-presence). |
| Settings leak between regions | Store pending values by preset and persist to the selected region's game configuration. |
| Proxy settings are accepted but not used | The current builder keeps system proxy mode enabled and skips assigning the supplied custom proxy; see [proxy behavior](advanced.md#2-proxy-settings). |
| Update manifest is ignored | Check that its assets list is non-empty and its plugin version is newer than the loaded assembly version. |
| Crashes or leaks on cleanup | Check aliasing copies of unmanaged owners, nested entry buffers, self-updater/installer ownership, raw string pointer lifetime, and callbacks that outlive the module. |
