# Update5: Per-File Install Progress

Update5 adds `SetPerFileProgressCallback`, registered by `SharedStaticV1Ext<T>`. It lets your installer report cumulative bytes for the current file alongside aggregate progress.

---

## Plugin reporting

No override is required. Call the public helper after updating your current-file byte count:

```csharp
using Hi3Helper.Plugin.Core;

public static class PerFileReporter
{
    public static void Report(long downloadedForFile, long totalForFile)
        => SharedStaticV1Ext.InvokePerFileProgress(downloadedForFile, totalForFile);
}
```

With no callback installed, it is a no-op. Pass **cumulative bytes**, not the latest chunk size. Start the next file at its own progress value and report the final completed count when available. The contract does not define an explicit unknown-size flag, so report a known total when available.

The payload carries no filename, operation ID, or stream ID. Concurrent downloads must agree which file is represented, or a UI can combine unrelated files into a misleading progress bar. Aggregate progress is a separate channel.

---

## Aggregate progress and installer phases

Continue invoking the callbacks passed to `GameInstallerBase` operations:

| Channel | Purpose |
|---------|---------|
| `InstallProgressDelegate(in InstallProgress)` | Aggregate bytes, file counts, and state counts. |
| `InstallProgressStateDelegate(InstallProgressState)` | Current phase such as download, verification, installation, or completion. |
| `SharedStaticV1Ext.InvokePerFileProgress` | Current file's downloaded/total byte values. |

`InstallProgress` uses `TotalBytesToDownload` and `TotalCountToDownload`; it has no `TotalBytes` property. The [installer guide](create-plugin.md#5-implementing-igameinstaller) lists all fields and the actual override signatures.

If retries roll progress back or restart a file, update cumulative values consistently. A byte-progress callback is not an integrity check: verify the output before reporting installation completion.

---

## Cleanup

Stop progress reporting when the installation operation finishes or is cancelled. Keep aggregate and per-file progress consistent when retrying or restarting downloads.

---

[All extensions](extensions.md) · [Update4](update4.md) · [Update6](update6.md)
