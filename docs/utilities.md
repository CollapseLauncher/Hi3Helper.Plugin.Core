# Utilities

This page covers the helper classes provided by `Hi3Helper.Plugin.Core` that you will use most frequently when writing a plugin.

## Table of contents

1. [PluginHttpClientBuilder](#1-pluginhttpclientbuilder)
2. [RetryableCopyToStreamTask](#2-retryablecopytostreamtask)
3. [SpeedLimiterService](#3-speedlimiterservice)
4. [PluginDisposableMemory\<T\>](#4-plugindisposablememoryt)
5. [Logging and locale](#5-logging-and-locale)
6. [JSON helpers](#6-json-helpers)
7. [Pinning unsafe pointers](#7-pinning-unsafe-pointers)

---

## 1. PluginHttpClientBuilder

`PluginHttpClientBuilder` is a fluent builder for `System.Net.Http.HttpClient`. Every `HttpClient` you create in a plugin **should** be created through this builder, because it:

- Routes TCP connections through the launcher's **DNS resolver callback** (both synchronous and asynchronous) when one has been installed by the launcher via `SetDnsResolverCallback` / `SetDnsResolverCallbackAsync`.
- Uses the **system proxy** settings. See [Proxy settings](advanced.md#2-proxy-settings) for the current custom-proxy limitation.
- Sets a plugin-specific default `User-Agent` header.
- Uses HTTP/3 by default (falls back to HTTP/2 in `MANUALCOM` mode).

### Basic usage

```csharp
using Hi3Helper.Plugin.Core.Utility;
using System.Net.Http;

// Minimal — all defaults
using HttpClient defaultClient = new PluginHttpClientBuilder()
    .Create();

// Customised
using HttpClient client = new PluginHttpClientBuilder()
    .SetBaseUrl("https://api.example.com/")
    .SetTimeout(30) // seconds
    .SetMaxConnection(16)
    .AllowRedirections()
    .AddHeader("X-My-Header", "value")
    .Create();
```

### Fluent API reference

| Method | Default | Description |
|--------|---------|-------------|
| `SetBaseUrl(string\|Uri)` | — | Sets `HttpClient.BaseAddress` |
| `SetTimeout(double seconds)` | 90 s | Request timeout |
| `SetMaxConnection(int)` | 32 | `SocketsHttpHandler.MaxConnectionsPerServer` |
| `SetHttpVersion(Version?, HttpVersionPolicy)` | HTTP/3 (HTTP/2 in MANUALCOM) | Negotiated HTTP protocol version |
| `SetAllowedDecompression(DecompressionMethods)` | `All` | Response decompression |
| `AllowRedirections(bool)` | `false` | Follow 3xx responses |
| `AllowCookies(bool)` | `false` | Cookie store |
| `AllowUntrustedCert(bool)` | `false` | Skip TLS certificate validation |
| `SetUserAgent(string?)` | Auto-generated | `User-Agent` header |
| `SetAuthHeader(string?)` | `null` | `Authorization` header |
| `AddHeader(string, string?)` | — | Arbitrary request header |
| **`Create()`** | — | Builds and returns the configured `HttpClient` |

> [!NOTE]
> The DNS resolver callback is set up inside `Create()` automatically. You never need to configure them manually — just make sure the launcher has called `SetDnsResolverCallback` or `SetDnsResolverCallbackAsync` before the plugin starts making requests.

---

## 2. RetryableCopyToStreamTask

`RetryableCopyToStreamTask` runs a copy-to operation from a source `Stream` to a target `Stream` with automatic retry on network errors, per-read timeout, and optional speed throttling. It is ideal for all game download tasks.

### Creating a task

In this example, `_httpClient`, `_bytesDownloaded`, and `cancellationToken` are supplied by your download implementation.

```csharp
using Hi3Helper.Plugin.Core.Utility;
using System.IO;
using System.Net.Http;

// Source factory — called again on each retry with the current byte
// position so the download can be resumed.
RetryableCopyToStreamTask.SourceStreamFactory factory = (lastPosition, token) =>
    _httpClient.CreateHttpBridgedStream("https://cdn.example.com/game.zip", lastPosition, token: token);

await using FileStream output = File.Create("game.zip");
nint context = SpeedLimiterService.CreateServiceContext();
try
{
    await using RetryableCopyToStreamTask task = RetryableCopyToStreamTask.CreateTask(
        factory,
        output,
        new RetryableCopyToStreamTaskOptions
        {
            MaxBufferSize     = 65_536,  // 64 KiB read buffer
            MaxRetryCount     = 5,
            MaxTimeoutSeconds = 10,
            RetryDelaySeconds = 1,
            // Optionally wire in speed throttling (see section 3):
            SpeedLimiterServiceContext = context
        });

    await task.StartTaskAsync(
        readDelegate: bytesRead => _bytesDownloaded += bytesRead,
        token: cancellationToken);
}
finally
{
    SpeedLimiterService.FreeServiceContext(context);
}
```

> [!NOTE]
> The copy offset starts at zero for each operation. The source must honor range requests when resuming, and source-factory failures propagate without a copy-loop retry. `CreateHttpBridgedStream` keeps the request and response alive until the source stream is disposed.

### `RetryableCopyToStreamTaskOptions` reference

| Property | Default | Description |
|----------|---------|-------------|
| `MaxBufferSize` | 4 096 bytes | Read-write buffer size (clamped: 1 KiB – 1 MiB) |
| `MaxRetryCount` | 5 | Maximum copy attempts, including the first attempt (must be positive) |
| `MaxTimeoutSeconds` | 10 s | Per-read/write timeout (minimum 2 s) |
| `RetryDelaySeconds` | 1 s | Pause between retry attempts |
| `IsDisposeTargetStream` | `false` | Dispose the target stream when the task is disposed |
| `SpeedLimiterServiceContext` | `nint.Zero` | Handle from `SpeedLimiterService.CreateServiceContext()` |

---

## 3. SpeedLimiterService

`SpeedLimiterService` integrates with the launcher's `RegisterSpeedThrottlerService` or `RegisterSpeedThrottlerService2` export to enforce a per-session download speed cap. The launcher supplies the token-bucket parameters; the plugin calls `AddBytesOrWaitAsync` after each chunk to yield when the budget is exhausted.

With Update8, `CreateServiceContext` and `FreeServiceContext` use the registered v2 allocator/free callbacks when that pair is supplied. Registration without the pair falls back to v1 context handling. Treat the context as opaque, and keep it within the same service registration until all users have finished. See [Download Speed Throttling v2](update8.md).

### Usage

```csharp
using Hi3Helper.Plugin.Core.Utility;
using System;
using System.Buffers;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

async Task DownloadAsync(Stream source, Stream dest, CancellationToken token)
{
    const int bufferSize = 65_536;

    // Create one context per concurrent download stream.
    nint ctx = SpeedLimiterService.CreateServiceContext();

    try
    {
        byte[] buffer = ArrayPool<byte>.Shared.Rent(bufferSize);
        try
        {
            int read;
            while ((read = await source.ReadAsync(buffer.AsMemory(0, bufferSize), token)) > 0)
            {
                await dest.WriteAsync(buffer.AsMemory(0, read), token);

                // Throttle: waits until the launcher's token bucket replenishes.
                await SpeedLimiterService.AddBytesOrWaitAsync(ctx, read, token);
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }
    finally
    {
        SpeedLimiterService.FreeServiceContext(ctx);
    }
}
```

> [!NOTE]
> If the launcher has not registered a throttle service, `AddBytesOrWaitAsync` returns immediately without any delay, so the code works correctly in both throttled and unthrottled environments.
>
> `RetryableCopyToStreamTask` integrates `SpeedLimiterService` natively via `RetryableCopyToStreamTaskOptions.SpeedLimiterServiceContext`.

---

## 4. PluginDisposableMemory\<T\>

`PluginDisposableMemory<T>` is an unmanaged memory wrapper that can be passed across the COM boundary between the plugin and the launcher. It pairs a raw `T*` pointer with its length and a disposability flag, and exposes a managed `Span<T>` view.

### Allocating memory

```csharp
using Hi3Helper.Plugin.Core;
using Hi3Helper.Plugin.Core.Utility;
using System;
using System.IO;

// Allocate 128 ints in unmanaged memory
using PluginDisposableMemory<int> memory = PluginDisposableMemory<int>.Alloc(128);

// Write via Span<T>
Span<int> span = memory.AsSpan();
for (int i = 0; i < span.Length; i++)
    span[i] = i * 2;

// Index access
ref int first = ref memory[0]; // ref-based; ensure the index is in range

// Stream view
using UnmanagedMemoryStream stream = memory.AsStream();
```

### API reference

| Member | Description |
|--------|-------------|
| `PluginDisposableMemory<T>.Alloc(int count)` | Allocates `count` elements of `T` in unmanaged memory |
| `PluginDisposableMemory<T>.Empty` | A zero-length non-disposable sentinel value |
| `Length` | Number of elements |
| `IsEmpty` | `true` when `Length == 0` |
| `this[int]` | Ref access to an element; ensure `0 <= index < Length` |
| `AsSpan(int offset, int length)` | Managed `Span<T>` view over a range |
| `AsPointer()` | Raw `T*` pointer |
| `AsSafePointer()` | `nint` representation of the pointer |
| `AsStream()` | `UnmanagedMemoryStream` over the entire buffer |
| `Dispose()` | Frees the unmanaged memory (only if `IsDisposable == 1`) |
| `ForceDispose()` | Frees regardless of the disposability flag |

### Receiving memory from the launcher

The launcher may pass memory to the plugin via `PluginDisposableMemoryMarshal`. Use the extension method to convert it into a typed span:

```csharp
using Hi3Helper.Plugin.Core;

// 'marshal' comes from the launcher via COM
PluginDisposableMemory<byte> data = marshal.ToManagedSpan<byte>();
try
{
    // use data...
}
finally
{
    data.Dispose(); // frees the unmanaged pointer if the launcher marked it as disposable
}
```

### Marshal wrapper ownership

Converting a non-empty string to `PluginDisposableMemoryMarshal` allocates a UTF-8 data buffer and returns the wrapper by value. Dispose the buffer through `ToManagedSpan<byte>()` when ownership is transferred to you. Converting the wrapper back to a string implicitly also disposes its disposable data buffer; do not dispose that buffer again.

`ToUnmanagedMarshal<T>()` has a different ownership contract: it allocates a separate unmanaged wrapper and returns it by reference. Retain that original reference and call `FreeMarshal` on it when finished. Freeing the wrapper does not free its data buffer. Never call `FreeMarshal` on a by-value copy, such as the `out` wrapper returned by `GetGameSettingsPage`.

### Entry array ownership

Media and news getters return unmanaged arrays whose entries contain their own string and hash allocations. Build the array in your getter and transfer it by returning its handle, count, and ownership flags, as shown in the [launcher API examples](create-plugin.md#6-implementing-the-launcher-api).

- Set `isAllocated` to indicate whether the returned array contains data.
- Set `isDisposable` to `true` when transferring ownership of a newly allocated array.
- Do not dispose a transferred array or its entries before returning them.
- For an array retained by your plugin, return it as non-disposable and keep its backing storage valid while it is in use.

If construction fails before the array is returned, dispose each populated entry by reference and then dispose the outer array. If your plugin owns a cached array, follow the same cleanup order when releasing it. Copies of an entry share its underlying pointers, so avoid disposing multiple copies.

---

## 5. Logging and locale

Use `SharedStatic.InstanceLogger` with `Microsoft.Extensions.Logging` extension methods. The launcher installs its log sink through `SetLoggerCallback`; plugin code does not need direct access to the internal callback field.

```csharp
using Hi3Helper.Plugin.Core;
using Microsoft.Extensions.Logging;

SharedStatic.InstanceLogger.LogInformation("Loading content for {Locale}", SharedStatic.PluginLocaleCode);
```

Update7 exposes `SharedStatic.IsDebug`. It reflects how Core was compiled (`DEBUG`), not a debugger-attachment check or the launcher's configuration.

The launcher selects a locale with **`IPlugin.SetPluginLocaleId`**, which updates `SharedStatic.PluginLocaleCode`. Use that public property when requesting localized news/media and implement a fallback for unsupported languages. The locale is shared by all presets in the plugin. There is no registered `SetPluginCurrentLocale` export.

---

## 6. JSON helpers

Normal builds can use `System.Text.Json` with a source-generated context. In `USELIGHTWEIGHTJSONPARSER` builds, Core exposes manual parsing/serialization contracts in `Hi3Helper.Plugin.Core.Utility.Json`:

| Contract | Purpose |
|----------|---------|
| `IJsonElementParsable<T>` | Parse a `JsonElement`. |
| `IJsonStreamParsable<T>` | Parse a stream synchronously or asynchronously. |
| `IJsonStreamSerializable<T>` | Serialize to a stream. |
| `IJsonStringSerializable<T>` | Serialize to a string. |
| `IJsonWriterSerializable<T>` | Serialize with `Utf8JsonWriter`. |

These interfaces are conditionally compiled; do not reference them unconditionally from a plugin that also builds against normal Core. Mirror the relevant build symbol or keep a parser implemented directly with `JsonDocument`/`Utf8JsonReader`. [Build configurations](create-plugin.md#11-build-configurations) explains how source references and prebuilt packages differ.

> [!NOTE]
> Copies of `PluginDisposableMemory<T>` share the same allocation and have separate disposal state. Keep one owner, and do not dispose multiple copies of the same buffer.

---

## 7. Pinning unsafe pointers

When passing pointers to managed storage into unmanaged code, keep that storage **pinned for the entire time the pointer is used**. This applies to strings, arrays, spans over managed memory, and fields inside managed objects. An `unmanaged` struct can still be stored inside a movable object or array; its type alone does not pin its storage.

`unsafe`, a raw `T*`, and an address stored as `nint` do not pin an object or keep it alive. `GC.KeepAlive` keeps an object reachable, but does not prevent the GC from moving it. NativeAOT plugins still need to account for garbage collection.

### Strings and synchronous callbacks

Use `GetPinnableStringReference` from `Hi3Helper.Plugin.Core.Utility` inside a `fixed` statement when passing a string as `char*`. The extension returns a pinnable reference; the `fixed` statement performs the pinning.

For example, the Heaven Burns Red plugin uses this pattern when forwarding a game-log line:

```csharp
using Hi3Helper.Plugin.Core.Utility;

public static class PluginLog
{
    public static unsafe void PassStringLineToCallback(GameManagerExtension.PrintGameLog? callback, string line)
    {
        if (callback == null)
            return;

        fixed (char* lineP = &line.GetPinnableStringReference())
        {
            callback(lineP, line.Length, 0);
        }
    }
}
```

The pointer refers to the string's existing UTF-16 characters. Treat them as read-only. The length is the number of UTF-16 code units, and the final `0` tells the callback that it must not free the string. The callback must finish reading the pointer before returning, or copy the characters into storage it owns if it needs them later. See [Seraphim's log callback](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Seraphim/blob/main/Hi3Helper.Plugin.HBR/Exports.Ext1Update1.cs) for the implementation.

`GetStringPointer`, its output-parameter overload, and `GetStringPointerSafe` return the current address without establishing a pin. They do not allocate an unmanaged copy. Prefer the `fixed` pattern above unless the backing storage already has a valid pin covering every use of the pointer. Even a short unmanaged call can overlap with garbage collection.

### Arrays, spans, and struct fields

Use `fixed (T* pointer = array)` for an array of unmanaged elements. A `Span<T>` or `ReadOnlySpan<T>` over managed storage needs the same protection; creating a span does not pin its backing storage. You can pin a slice so that the native function only receives the intended range.

Prefer `ArrayPool<T>.Shared` for temporary managed buffers. `Rent` can return a larger array than requested, and its contents may not be zero-initialized. Pass only the requested range to the native API, and initialize that range first if the API reads its contents. Renting an array does not pin it. See [ArrayPool\<T\>.Rent](https://learn.microsoft.com/en-us/dotnet/api/system.buffers.arraypool-1.rent).

The following examples pass a buffer and a struct field to native functions. The function pointers stand for functions resolved by your plugin; match their calling conventions, lengths, and struct layouts to the native API:

```csharp
using System;
using System.Buffers;
using System.Runtime.InteropServices;

[StructLayout(LayoutKind.Sequential)]
public struct NativeProgress
{
    public long CompletedBytes;
    public long TotalBytes;
}

public sealed class ProgressState
{
    public NativeProgress Value;
}

public static class NativeBuffers
{
    public static unsafe void FillBuffer(int                                          length,
                                         delegate* unmanaged[Cdecl]<byte*, int, void> fill)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);

        byte[] buffer = ArrayPool<byte>.Shared.Rent(length);
        try
        {
            Span<byte> range = buffer.AsSpan(0, length);
            fixed (byte* bufferP = range)
            {
                fill(bufferP, range.Length);
            }

            // Consume the written range here, before returning the buffer.
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    public static unsafe void ReportProgress(ProgressState                                     state,
                                             delegate* unmanaged[Cdecl]<NativeProgress*, void> report)
    {
        fixed (NativeProgress* progressP = &state.Value)
        {
            report(progressP);
        }
    }
}
```

`fixed` on `state.Value` pins the containing `ProgressState` object. Both native functions must finish using the pointers before returning. The buffer is returned to the same pool after leaving the `fixed` block; do not access it after returning it. For an empty span, the pointer can be null; the native API must accept that with a zero length, or your wrapper must handle the empty case before calling it.

Stack locals of unmanaged types and `stackalloc` buffers do not need GC pinning, but their pointers must not outlive the stack storage. Allocations from `NativeMemory`, `Mem.Alloc<T>`, or `PluginDisposableMemory<T>` are already outside the managed heap; keep their owner alive and do not free them while native code is using them.

### Operations that retain a pointer

A long-running synchronous call is covered while it remains inside `fixed`. If a native operation keeps a pointer after returning, the pin must remain valid until that operation has finished. Do not return or cache a pointer obtained inside `fixed`, or assume that returning a Task means the native operation has stopped. See the [C# fixed statement documentation](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/statements/fixed) for the scope of the pin.

For example, a plugin-specific asynchronous adapter can rent a buffer and keep it pinned with a `GCHandle`:

```csharp
using System;
using System.Buffers;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

public static class NativeBufferLifetime
{
    public static async Task UsePinnedBufferAsync<T>(int                   length,
                                                     Func<nint, int, Task> useNativeAsync)
        where T : unmanaged
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        ArgumentNullException.ThrowIfNull(useNativeAsync);

        T[]      buffer = ArrayPool<T>.Shared.Rent(length);
        GCHandle pinned = default;
        try
        {
            // This example provides zero-initialized input to the native operation.
            buffer.AsSpan(0, length).Clear();
            pinned = GCHandle.Alloc(buffer, GCHandleType.Pinned);
            await useNativeAsync(pinned.AddrOfPinnedObject(), length);
        }
        finally
        {
            if (pinned.IsAllocated)
                pinned.Free();

            ArrayPool<T>.Shared.Return(buffer);
        }
    }
}
```

Here, `useNativeAsync` receives an address and the requested **element count**, rather than the rented array's capacity. Call the helper with an explicit element type, such as `UsePinnedBufferAsync<byte>(4096, useNativeAsync)`. Consume any output before the adapter's Task completes, since the helper then releases the pin and returns the array to the pool.

The Task must complete only after native code has stopped using that address. This requirement also applies when the operation fails or is cancelled. If cancellation only requests a stop, wait for the native completion or unregister acknowledgement before completing the Task and releasing the pin. Never return a rented array while native code is still using it. For sensitive contents, use `Return(buffer, clearArray: true)` when returning the array.

`GCHandleType.Pinned` keeps the array alive and prevents relocation until `Free()` is called. The same approach can pin a string when a read-only UTF-16 pointer must survive beyond one call. Keep one owner for each handle and release it exactly once after the last use. See [GCHandle.Alloc](https://learn.microsoft.com/en-us/dotnet/api/system.runtime.interopservices.gchandle.alloc).

For storage retained for a long time, consider an explicitly owned unmanaged buffer instead of a long-lived GC pin. Copy the input into that buffer, include any terminator required by the native API, and dispose it only after all native users have finished. An array created with `GC.AllocateArray<T>(..., pinned: true)` also needs a managed owner that keeps it reachable for its entire use; a raw pointer alone does not do that.
