# Update4: Download Speed Throttling

The `v0.1-update4` extension lets your downloader respect the launcher's download speed setting. `SharedStaticV1Ext<T>` registers `RegisterSpeedThrottlerService` automatically; plugin code uses `SpeedLimiterService`.

Update8 adds `RegisterSpeedThrottlerService2` for service-owned context allocation and cleanup. The plugin-facing helper methods remain the same; see [Download Speed Throttling v2](update8.md) for context ownership and compatibility.

No override is required. Create a throttle context, pass the byte count after reading each chunk, and free the context when the operation ends:

```csharp
using Hi3Helper.Plugin.Core.Utility;
using System;
using System.Buffers;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

public static class Update4Downloader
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

`AddBytesOrWaitAsync` returns a ValueTask; await it once. If no service is available, it completes immediately, so the same download code works with or without throttling.

> [!NOTE]
> `CreateServiceContext()` still allocates memory when the service is unavailable. Always free the context in `finally`, after every operation using it has finished.

---

## Retrying downloads

Pass a context through `RetryableCopyToStreamTaskOptions.SpeedLimiterServiceContext` when using the retrying copy helper. It accounts for bytes before each write and uses the copy operation's cancellation token. The context remains owned by your downloader.

Do not also account for those same bytes in an outer throttle loop. If several downloads share a context, ensure the context outlives all of them.

See the [retrying download example](utilities.md#2-retryablecopytostreamtask) and the Wuthering Waves plugin's [download implementation](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Wuwa/blob/main/Hi3Helper.Plugin.Wuwa/Management/WuwaGameInstaller.Download.cs), which pairs each context with `FreeServiceContext` in a `finally` block.

---

[All extensions](extensions.md) · [Update3](update3.md) · [Update5](update5.md)
