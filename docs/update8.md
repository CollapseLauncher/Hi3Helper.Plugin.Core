# Update8: Download Speed Throttling v2

The `v0.1-update8` extension adds `RegisterSpeedThrottlerService2`. It lets the registered throttle service allocate and free its own contexts, while plugins continue using `SpeedLimiterService` for download throttling.

Update8 requires **Core 0.1.8.0 or newer**. The `0.1.7` NuGet reference in [Getting Started](getting-started.md#nuget-package) does not include this update. Use the [project-reference option](getting-started.md#project-reference) with this checkout, or a package containing Update8.

## Table of contents

1. [Plugin implementation](#1-plugin-implementation)
2. [Context allocation and ownership](#2-context-allocation-and-ownership)
3. [Registration and compatibility](#3-registration-and-compatibility)
4. [Validation](#4-validation)

---

## 1. Plugin implementation

`SharedStaticV1Ext<T>` registers both `RegisterSpeedThrottlerService` from Update4 and `RegisterSpeedThrottlerService2` from Update8 automatically. No additional plugin override is required.

Keep using the same helper methods:

| Method | Purpose |
|--------|---------|
| `CreateServiceContext()` | Create a context using the active service's allocator. |
| `AddBytesOrWaitAsync(context, readBytes, token)` | Account for consumed bytes and wait when throttling is required. Returns a ValueTask; await it once. |
| `FreeServiceContext(context)` | Release the context through the matching service path. |

For example, a downloader can rent its buffer from `ArrayPool<byte>.Shared` and keep the context until the copy finishes:

```csharp
using Hi3Helper.Plugin.Core.Utility;
using System;
using System.Buffers;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

public static class Update8Downloader
{
    public static async Task CopyAsync(Stream input, Stream output, CancellationToken token)
    {
        const int bufferSize = 65_536;

        nint context = SpeedLimiterService.CreateServiceContext();
        try
        {
            byte[] buffer = ArrayPool<byte>.Shared.Rent(bufferSize);
            try
            {
                int read;
                while ((read = await input.ReadAsync(buffer.AsMemory(0, bufferSize), token)) > 0)
                {
                    await SpeedLimiterService.AddBytesOrWaitAsync(context, read, token);
                    await output.WriteAsync(buffer.AsMemory(0, read), token);
                }
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buffer);
            }
        }
        finally
        {
            SpeedLimiterService.FreeServiceContext(context);
        }
    }
}
```

The requested read range remains `bufferSize`, even if the pool returns a larger array. Keep the rented buffer until every read and write using it has finished.

`RetryableCopyToStreamTask` uses the same service helpers. Continue passing the context through `RetryableCopyToStreamTaskOptions.SpeedLimiterServiceContext`; see the [retrying download example](utilities.md#2-retryablecopytostreamtask). Account for each byte once, using either the copy helper's throttling or your own loop.

---

## 2. Context allocation and ownership

Core chooses the context allocation path from the registered service:

| Active service | Allocation | Cleanup |
|----------------|------------|---------|
| v2 service, with library version `2.0.0` or newer | Calls the registered context allocator. | Calls the registered context free callback. |
| Legacy Update4 service, or Update8 registration without the allocator/free pair | Allocates Core's local throttle context. | Frees Core's local allocation. |
| No registered service | Still allocates a local context; byte accounting completes immediately. | Still requires `FreeServiceContext`. |

Treat the returned `nint` as an **opaque context handle**. Do not cast it to the legacy context layout or release it through `Mem.Free`, `NativeMemory.Free`, or a pinned-object handle. Always pair `CreateServiceContext` with `FreeServiceContext`.

A context can be shared by concurrent download operations, but it must outlive all of them. Await every user before freeing it. Keep allocation and cleanup within the same service registration: do not carry contexts across service replacement, unregistration, or plugin reload. The helper chooses the free callback from the service registered when cleanup runs.

---

## 3. Registration and compatibility

The launcher supplies the service callbacks. Plugin implementations use the helpers above; they do not need to call the registration export themselves.

The v2 registration contains the byte-accounting callback, throttle-parameter getter, context allocator, context free callback, and a `GameVersion` describing the throttle library. This library version is separate from Core's `0.1.8.0` API version.

The current registration accepts:

- All four callback addresses set, with a throttle library version of at least `2.0.0`.
- The byte-accounting and throttle-parameter callbacks set, with both allocator/free addresses cleared. This uses the legacy v1 context path and records library version `1.0.0`.
- All four callback addresses cleared, which disables the service and resets its library version to `1.0.0`.

Other partial callback sets, including an allocator without its matching free callback, return `E_INVALIDARG` (`0x80070057`). A full v2 registration also returns this error when its library version is below `2.0.0`. The two-callback fallback uses v1 regardless of the supplied library version. The legacy `RegisterSpeedThrottlerService` export remains available for Update4 registration.

An older launcher can continue using the legacy export. Without a registered service, `AddBytesOrWaitAsync` completes immediately. Check that both the Core version and the launcher's service support the v2 integration when validating it.

---

## 4. Validation

Exercise the published native plugin with the v2 service, the two-callback v1 fallback, the legacy registration export, and no service registered. Check byte accounting, waits, cancellation, and cleanup after successful and failed downloads.

For v2, verify that context creation and cleanup use the registered allocator/free callbacks exactly once per context. For parallel downloads, finish all operations before freeing their shared context. Test service replacement only after the previous contexts have been released.

See [Validation and Troubleshooting](testing.md) for the general plugin checks.

---

[All extensions](extensions.md) · [Update4](update4.md) · [Update7](update7.md)
