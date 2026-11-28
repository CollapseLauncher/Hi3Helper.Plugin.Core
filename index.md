---
_layout: landing
---

# Hi3Helper.Plugin.Core

`Hi3Helper.Plugin.Core` is the official plugin framework for **Collapse Launcher**. It provides a set of COM-based interfaces, abstract base classes, and utility helpers that let you build a game plugin as a native Windows DLL — no launcher source code changes required.

## Highlights

- **Full NativeAOT support** — designed to be compiled with .NET NativeAOT; reflection-free when targeting `MANUALCOM`/`USELIGHTWEIGHTJSONPARSER` configurations
- **COM interop via `System.Runtime.InteropServices.Marshalling`** — no custom COM registration; the launcher discovers everything through a single `TryGetApiExport` entry point
- **Batteries-included utilities** — pre-configured `HttpClient` builder with system proxy and DNS resolver integration, retry-able download streams, speed limiting, and unmanaged memory helpers
- **Versioned extension API** — optional feature sets (`v0.1-update1` through `v0.1-update7`) for game launch, Discord Rich Presence, resizable-window hook, download throttling, install progress, declarative game settings, and module path lookup are all opt-in

## Getting started

| | |
|--|--|
| [Introduction](docs/introduction.md) | Architecture overview, key concepts, and API standard versioning |
| [Getting Started](docs/getting-started.md) | Create and publish a minimal working plugin in 5 steps |
| [Creating a Plugin](docs/create-plugin.md) | Full guide — every interface, async patterns, self-update, and NativeAOT publishing |
| [Utilities](docs/utilities.md) | `PluginHttpClientBuilder`, retry-able downloads, speed limiting, and unmanaged memory |
| [Advanced Topics](docs/advanced.md) | DNS resolver callbacks, proxy settings, Discord Rich Presence, multi-region plugins |
| [API Extensions](docs/extensions.md) | Plugin implementation guides for update1 through update7 |
| [Async Interop](docs/async-interop.md) | Initialization, cancellation, and Task/ValueTask marshalling |
| [Wuthering Waves Example](docs/plugin-example-wuwa.md) | Plugin implementation walkthrough |
| [Heaven Burns Red Example](docs/plugin-example-hbr.md) | Seraphim implementation walkthrough |
| [Hot-Swappable Plugin](docs/native-dll-main.md) | Optional NativeDllMain integration and test project check |
| [Validation](docs/testing.md) | Publishing checks and troubleshooting |
| [API Reference](api/Hi3Helper.Plugin.Core.yml) | Auto-generated reference for every public type |

## Plugin examples

- [Hi3Helper.Plugin.Seraphim](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Seraphim) — Heaven Burns Red
- [Hi3Helper.Plugin.Wuwa](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Wuwa) — Wuthering Waves
- [Hi3Helper.Plugin.DNA](https://github.com/CollapseLauncher/Hi3Helper.Plugin.DNA) — Duet Night Abyss
