# Update7 Migration Guide

This guide describes the **0.1.7.0 / v0.1-update7** implementation present in this checkout and proposed in [PR #9](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Core/pull/9). The PR is still open at the time of this documentation update. Check the Core version used by your plugin; the examples do not assume these APIs are available in older Core releases.

---

## Task and ValueTask marshalling

`ComAsyncExtension.AsResult()` now accepts `ValueTask` and `ValueTask<T>` directly for custom asynchronous exports. Generic results still require `T : unmanaged`.

Core records the task family and whether a result value is present automatically. Use the marshalling helpers rather than setting `ComAsyncResult` flags yourself.

> [!WARNING]
> Keep the existing Task-based contracts on standard base-class methods and extension hooks. If your internal implementation returns ValueTask, convert it to Task before returning from a Task-based override. Changing the task family of an existing export can break compatibility.

See [async interop](async-interop.md#task-and-valuetask-contracts) for plugin-side examples, cancellation, and ownership rules.

---

## Automatic versioning

The implementation reads versions from assembly metadata:

| Reported version | Source |
|------------------|--------|
| `SharedStatic.LibraryStandardVersion` / `GetPluginStandardVersion` | Core's executing assembly version. This checkout's project declares `0.1.7.0`. |
| `GetPluginVersion` after `Load<TPlugin>()` | The assembly containing `TPlugin`, via `typeof(TPlugin).Assembly.GetName().Version`. |

Set the plugin's project version:

```xml
<PropertyGroup>
  <Version>1.2.3.4</Version>
</PropertyGroup>
```

Then initialize the exports class normally:

```csharp
// Static constructor member of the MyPluginExports class from Getting Started.
static MyPluginExports() => Load<MyPlugin>();
```

By default the SDK derives the numeric assembly version from `<Version>`. If `<AssemblyVersion>` is set explicitly, keep it in sync: this API reads the assembly version, not the package version, file version, or informational version string. Use four numeric components for a predictable `GameVersion`.

An explicit non-empty version still overrides detection:

```csharp
// Alternative static constructor; choose one versioning strategy.
static MyPluginExports()
    => Load<MyPlugin>(new Hi3Helper.Plugin.Core.Management.GameVersion("1.2.3.4"));
```

Automatic detection also applies to reflection-free builds. It does not enable general reflection or dynamic assembly loading. Update any release tooling that previously changed a hard-coded Core version or passed a plugin version manually, and keep manifests consistent with the compiled assembly.

---

## Plugin and loader paths

Use the public properties on the **non-generic** `SharedStaticV1Ext` class:

| Property | Location |
|----------|----------|
| `CurrentPluginPath` | Full path of the native module containing Core's plugin anchor. In a NativeAOT plugin this is the plugin DLL. |
| `CurrentPluginDirectory` | Directory containing that module. |
| `CurrentLoaderPath` | Full path of the host process executable. |
| `CurrentLoaderDirectory` | Directory containing that executable. |

These nullable string properties cache successful lookups. A module's directory is not the process's current working directory. In a managed test host, the module containing the anchor can differ from a separately loaded native plugin; validate paths using the published plugin.

```csharp
using Hi3Helper.Plugin.Core;
using System.IO;

string? directory = SharedStaticV1Ext.CurrentPluginDirectory;
if (directory is not null)
{
    string assetPath = Path.Combine(directory, "assets", "logo.png");
    // Read plugin assets relative to their DLL, without changing the working directory.
}
```

Use a writable application-data location for mutable settings/cache files; the DLL's directory is an asset location and need not be writable.

### Export registration

`SharedStaticV1Ext<T>` registers `GetCurrentPluginPath`, `GetCurrentPluginDirectory`, `GetCurrentLoaderPath`, and `GetCurrentLoaderDirectory` automatically. Use the managed properties above when accessing paths from your plugin; no custom export or string-buffer allocation is needed.

### Windows module lookup

`Hi3Helper.Plugin.Core.Utility.Windows.PInvoke` exposes:

| API | Purpose |
|-----|---------|
| `GetModulePathFromAddr(nint addr)` | Resolve the module owning an address; returns `null` if lookup fails. |
| `ModulePathThisPluginAddr` (`-1`) | Select Core's unmanaged anchor module. |
| `ModulePathLoaderAddr` (`0`) | Select the host executable. |
| `GetModuleHandleEx` | Low-level `GetModuleHandleExW` import. |
| `GetModuleFileName` | Low-level `GetModuleFileNameW` import. |

Use the properties for normal asset lookup. The low-level imports require Windows, correct flags, pointer lifetimes, and native error handling.

---

## Entry emptiness and debug state

`LauncherPathEntry`, `LauncherNewsEntry`, `LauncherCarouselEntry`, and `LauncherSocialMediaEntry` now expose `IsEmpty`. It tests whether that struct's relevant native pointers are absent. It does not validate data, verify that remote assets exist, or dispose anything. [Entry array ownership](utilities.md#entry-array-ownership) still applies.

`SharedStatic.IsDebug` is public. Its initial value follows Core's `DEBUG` compilation symbol. It is not a check for whether the host is being debugged.

`FreeableObject` provides shared disposal state for Core objects implementing `IFree`. The PR also addresses async exception cleanup, early completion, and COM wrapper lifetime. These changes do not make independent value-type copies of an unmanaged owner safe to dispose separately.

---

## Migration checklist

1. Match the SDK and framework to the Core source/binary you build against; this checkout targets `net11.0`.
2. Set the plugin's assembly version through the project and use `Load<TPlugin>()`, unless you deliberately need an override.
3. Keep the Task contracts and unmanaged result types of your existing exports. Use direct ValueTask marshalling only for a custom endpoint defined to support it.
4. Use the managed path properties for plugin-relative assets and handle `null` results.
5. Test completed and delayed operations, faults, cancellation, nested payload cleanup, and the native DLL in every distributed configuration. See [Validation and troubleshooting](testing.md).

[All extensions](extensions.md) · [Update6](update6.md)
