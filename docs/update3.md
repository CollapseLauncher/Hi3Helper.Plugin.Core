# Update3: Resizable Window Hooks

The `v0.1-update3` extension lets a plugin provide game-specific resizable window behavior. `SharedStaticV1Ext<T>` registers `StartResizableWindowHookAsync`; override its protected implementation in your exports class:

```csharp
using Hi3Helper.Plugin.Core.Utility;
using System.Threading;
using System.Threading.Tasks;

public partial class MyPluginExports
{
    protected override (bool IsSupported, Task<bool> Task) StartResizableWindowHookCoreAsync(
        GameManagerExtension.RunGameFromGameManagerContext context,
        string?                                            executableName,
        int?                                               height,
        int?                                               width,
        string?                                            executableDirectory,
        CancellationToken                                  token)
        => (false, Task.FromResult(false));
}
```

The example reports unsupported. Return `(true, operationTask)` when your plugin implements the requested window behavior. The operation returns a Boolean and normally runs while the game is active.

---

## Parameters

| Parameter | Description |
|-----------|-------------|
| `context` | Selected game manager and preset. |
| `executableName` | Optional executable name used to identify the game. |
| `height`, `width` | Optional host-screen dimensions. Handle null values. |
| `executableDirectory` | Optional executable directory. |
| `token` | Cancellation token for the operation. |

Core provides the dispatch contract; your plugin implements the actual window behavior. Keep native hook resources and callbacks alive until they are removed, and release them when the operation ends or the game exits.

> [!TIP]
> Return unsupported for game versions or window implementations that your plugin cannot handle. The presence of the export does not require every preset to support the feature.

---

## Cancellation and lifetime

Cancellation should stop the wait and release the window hook without implicitly killing the game. The current proxy does not register an ordinary GUID cancellation reference, so the override may receive `CancellationToken.None`; verify this behavior with the Core version you ship.

Keep the existing `Task<bool>` contract even if your internal window code uses ValueTask. See [async interop](async-interop.md#task-and-valuetask-contracts).

---

[All extensions](extensions.md) · [Update2](update2.md) · [Update4](update4.md)
