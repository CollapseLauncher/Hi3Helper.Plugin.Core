# Hi3Helper.Plugin.Core

API contracts, COM interop and utilities for Collapse Launcher plugins targeting .NET 10 or .NET 11.

This package contains all four Core build variants for each target framework. With SDK-style `PackageReference`, the consuming project's `Configuration` selects the assembly:

| Configuration | Core variant | Optimization | Conditional compilation |
| --- | --- | --- | --- |
| `Debug` | `Debug` | Disabled | `DEBUG` |
| `Release` | `Release` | Enabled | Standard COM and JSON |
| `DebugNoReflection` | `DebugNoReflection` | Disabled | `DEBUG`, `MANUALCOM`, `USELIGHTWEIGHTJSONPARSER` |
| `ReleaseNoReflection` | `ReleaseNoReflection` | Enabled | `MANUALCOM`, `USELIGHTWEIGHTJSONPARSER` |
| Any other name | `Release` | Enabled | Standard COM and JSON |

For a custom configuration, select a variant explicitly in your project:

```xml
<PropertyGroup Condition="'$(Configuration)' == 'Production'">
    <Hi3HelperPluginCoreConfiguration>ReleaseNoReflection</Hi3HelperPluginCoreConfiguration>
</PropertyGroup>
```

The package selects the compiled Core assembly; it does not set compiler constants or NativeAOT publish options in your project. Keep your own `MANUALCOM` and `USELIGHTWEIGHTJSONPARSER` settings consistent with the chosen variant wherever your code uses those conditional APIs. All four variants share an assembly identity; use a consistent variant across projects that run in the same process.

See the [plugin documentation](https://plugin-docs.collapselauncher.com/) for API contracts, plugin development and NativeAOT publishing.
