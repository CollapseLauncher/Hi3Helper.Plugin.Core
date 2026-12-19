# API Extensions

The v0.1 core exports provide plugin loading, metadata, logging, and synchronous DNS. Extensions add optional game features to your plugin through `SharedStaticV1Ext<T>`.

Use the exports class from [Getting Started](getting-started.md#4-register-exports-and-expose-the-entry-point): `SharedStaticV1Ext<T>` registers updates 1–8 present in this checkout. `SharedStatic` itself registers the core exports plus update1 CDN discovery and async DNS. The remaining feature implementations belong to the generic extension class, plugin subsystems, or callbacks supplied by the host.

| Feature set | Exports | Guide |
|-------------|---------|-------|
| v0.1-update1 | `LaunchGameFromGameManagerAsync`, `IsGameRunning`, `WaitRunningGameAsync`, `KillRunningGame`, `GetPluginUpdateCdnList`, `SetDnsResolverCallbackAsync` | [Game runtime, CDN discovery, and async DNS](update1.md) |
| v0.1-update2 | `GetCurrentDiscordPresenceInfo` | [Discord Rich Presence](update2.md) |
| v0.1-update3 | `StartResizableWindowHookAsync` | [Resizable window hooks](update3.md) |
| v0.1-update4 | `RegisterSpeedThrottlerService` | [Download speed throttling](update4.md) |
| v0.1-update5 | `SetPerFileProgressCallback` | [Per-file progress](update5.md) |
| v0.1-update6 | `GetGameSettingsPage`, `SetGameSettingValue`, `ApplyGameSettings` | [Game settings pages](update6.md) |
| v0.1-update7 | `GetCurrentPluginPath`, `GetCurrentPluginDirectory`, `GetCurrentLoaderPath`, `GetCurrentLoaderDirectory` | [Module paths, async changes, and versioning](update7.md) |
| v0.1-update8 | `RegisterSpeedThrottlerService2` | [Download speed throttling v2 and context ownership](update8.md) |

These guides describe the current source, including implementation limits; they do not imply that every published package or launcher supports every feature.

---

## Implementing optional features

Override the protected hooks for features your plugin supports. Runtime and presence hooks default to unsupported, while game settings default to no page. For throttling, DNS, and progress reporting, use the public helpers described in each guide.

> [!NOTE]
> Registering an export does not implement its behavior. Return the appropriate support flag or `null` page for presets that do not provide a feature.

---

## Async operations and cleanup

Keep the existing Task contracts on standard extension hooks. Core handles native marshalling around those overrides; see [async interop](async-interop.md).

Keep plugin-owned objects, buffers, and callbacks alive while they are in use. Stop background work and release owned resources from your subsystem's cleanup path.

For a complete plugin using these patterns, see the [Wuthering Waves implementation walkthrough](plugin-example-wuwa.md). [Validation and troubleshooting](testing.md) covers publishing and testing your plugin.
