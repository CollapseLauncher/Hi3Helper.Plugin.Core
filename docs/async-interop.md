# Async Interop and Cancellation

This page covers asynchronous operations in a plugin: initialization, cancellation, and marshalling results with `ComAsyncResult`.

When using the base classes, you can write normal `Task` and `Task<T>` methods. Core handles the COM entry points and cancellation registration for you.

## Table of contents

1. [Implementing initialization](#1-implementing-initialization)
2. [Cancellation and exceptions](#2-cancellation-and-exceptions)
3. [Task and ValueTask contracts](#task-and-valuetask-contracts)
4. [Result ownership](#result-ownership)

---

## 1. Implementing initialization

Override `protected Task<int> InitAsync(CancellationToken token)` in your preset, manager, installer, media, or news implementation. Perform asynchronous setup here and return your initialization result.

For example, this override can replace the initialization method in `MyPresetConfig` from [Getting Started](getting-started.md):

```csharp
protected override Task<int> InitAsync(CancellationToken token)
{
    token.ThrowIfCancellationRequested();

    GameManager      ??= new MyGameManager();
    GameInstaller    ??= new MyGameInstaller(GameManager);
    LauncherApiMedia ??= new MyLauncherApiMedia();
    LauncherApiNews  ??= new MyLauncherApiNews();

    return Task.FromResult(0);
}
```

The subsystem classes are defined in the [full plugin creation guide](create-plugin.md). Keep their instances for the lifetime of the preset and release owned resources in `Dispose()`.

> [!NOTE]
> `InitializableTask` does not cache initialization or run it on property access. If your implementation can be initialized more than once, add the appropriate synchronization, caching, or refresh rules.
>
> Override the default implementation: it is a ten-second interop demonstration.

---

## 2. Cancellation and exceptions

Use the `CancellationToken` received by your override for HTTP requests, file operations, and delays. Let cancellation and exceptions propagate through the returned task so Core can marshal the operation's status.

For example, a manager that reads a local configuration can use this pattern:

```csharp
// Members of a GameManagerBase implementation.
private string? _configurationText;

protected override async Task<int> InitAsync(CancellationToken token)
{
    _configurationText = await System.IO.File.ReadAllTextAsync("game-config.json", token);
    return 0;
}
```

`PluginBase.CancelAsync` and the base-class COM entry points connect cancellation requests to the token. `ComCancellationTokenVault` is internal to Core; you do not need to register GUIDs yourself when overriding the base classes.

> [!TIP]
> Avoid catching `OperationCanceledException` and returning a success result. If you catch an error to log it or release resources, rethrow it unless your plugin has a defined recovery path.

For game launch and window hooks, cancellation is intended to stop waiting without implicitly killing the game. See the implementation notes in [Update1](update1.md#current-implementation-limits) and [Update3](update3.md#cancellation-and-lifetime).

---

## Task and ValueTask contracts

Update7 adds direct `ValueTask` and `ValueTask<T>` marshalling. Use `AsResult()` when implementing a custom asynchronous export:

| Plugin operation | Marshalling | Result value |
|------------------|-------------|--------------|
| `Task` | `task.AsResult()` | No value |
| `Task<T>` | `task.AsResult<T>()` | An unmanaged `T` |
| `ValueTask` | `task.AsResult()` | No value |
| `ValueTask<T>` | `task.AsResult<T>()` | An unmanaged `T` |

Generic marshalling requires **`T : unmanaged`**. Strings, arrays, and managed objects need an appropriate unmanaged payload or memory wrapper.

```csharp
using Hi3Helper.Plugin.Core.Utility;
using System.Threading.Tasks;

public static class CustomAsyncExports
{
    public static nint GetSizeAsync()
        => Task.FromResult(1_024L).AsResult();

    // Use a ValueTask contract only for a custom endpoint defined to support it.
    public static nint GetCachedSizeAsync()
        => new ValueTask<long>(1_024L).AsResult();
}
```

### Existing Task-based APIs

Core's initialization, installer, manager, download, self-update, and runtime extension methods retain their existing Task contracts. Keep the override's declared return type even when its implementation uses ValueTask internally:

```csharp
// Members of a GameManagerBase implementation; replace its InitAsync override.
protected override Task<int> InitAsync(CancellationToken token)
    => InitializeCoreAsync(token).AsTask();

private static ValueTask<int> InitializeCoreAsync(CancellationToken token)
{
    token.ThrowIfCancellationRequested();
    return ValueTask.FromResult(0);
}
```

> [!WARNING]
> Task and ValueTask are different ABI contracts. Changing an existing export from one to the other can break compatibility. Update7 records the task family and whether a value is returned, but it does not verify the exact type or size of `T`. Keep the documented result type and layout.

See [Update7](update7.md#task-and-valuetask-marshalling) for the migration details.

---

## Result ownership

`AsResult()` creates an asynchronous result for transfer across the plugin boundary. Return that pointer once, and leave its completion bookkeeping to Core. Do not free it immediately after returning it or reuse it for another operation.

The asynchronous wrapper and any allocations referenced by its payload have separate lifetimes. When returning a memory wrapper, decide whether the payload is transferred or borrowed, and keep borrowed storage valid for the entire operation. See [unmanaged memory](utilities.md#4-plugindisposablememoryt).

When an operation retains pointers into managed storage, keep that storage pinned until native work has finished, including cancellation and failure paths. See [Pinning unsafe pointers](utilities.md#7-pinning-unsafe-pointers) for strings, arrays, struct fields, and asynchronous operations.

Dispose plugin-owned resources and stop background work before the plugin finishes shutting down. In particular, a background operation must not continue using a disposed HTTP client or invoking callbacks after its owning subsystem is freed.
