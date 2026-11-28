using Microsoft.Extensions.Logging;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace PluginTest;

internal class Program
{
    private static async Task<int> Main(string[] args)
    {
        if (args.Length == 0)
        {
            PrintHelp();
        }

        if (!args.Contains("NoWait", StringComparer.OrdinalIgnoreCase))
        {
            Console.WriteLine("Press Enter to start testing...");
            Console.ReadLine();
        }

        args = [..args.Where(x => !x.Equals("NoWait", StringComparison.OrdinalIgnoreCase))];

        if (args.Contains("GameSettingsContract", StringComparer.OrdinalIgnoreCase))
        {
            Test.TestGameSettingsContract();
            Console.WriteLine("Game settings contract passed!");
            return 0;
        }

        foreach (var arg in args)
        {
            var result = await TryPerformLibraryTest(arg);

            if (result.IsSuccess)
                continue;

            Console.WriteLine($"An error has occurred with exit code: {result.ErrorCode}");
            return result.ErrorCode;
        }

        Console.WriteLine("All passed!");
        return 0;
    }

    private static async ValueTask<(bool IsSuccess, int ErrorCode)> TryPerformLibraryTest(string libraryPath)
    {
        Console.WriteLine($"Performing test for library: {libraryPath}");

        nint libraryHandle = nint.Zero;
        try
        {
            if (!PInvoke.TryLoadLibrary(libraryPath, out int errorCode, out libraryHandle))
            {
                return (false, errorCode);
            }

            (bool isHotSwappablePluginSuccess, errorCode) = TryPerformHotSwappablePlugin(libraryPath, ref libraryHandle);
            if (!isHotSwappablePluginSuccess)
            {
                return (false, errorCode);
            }

            _ = LogInvokeTest<PluginGetStringCallback>(libraryHandle, "GetCurrentPluginPath", out errorCode, Test.TestGetWorkingPathCallback);
            _ = LogInvokeTest<PluginGetStringCallback>(libraryHandle, "GetCurrentPluginDirectory", out errorCode, Test.TestGetWorkingPathCallback);
            _ = LogInvokeTest<PluginGetStringCallback>(libraryHandle, "GetCurrentLoaderPath", out errorCode, Test.TestGetWorkingPathCallback);
            _ = LogInvokeTest<PluginGetStringCallback>(libraryHandle, "GetCurrentLoaderDirectory", out errorCode, Test.TestGetWorkingPathCallback);

            bool isSetLoggerCallback = LogInvokeTest<PluginSetLoggerCallback>(libraryHandle, "SetLoggerCallback", out errorCode, Test.TestSetLoggerCallback);
            if (errorCode != 0) return (false, errorCode);
            bool isSetDnsResolverCallback = LogInvokeTest<PluginSetDnsResolverCallback>(libraryHandle, "SetDnsResolverCallback", out errorCode, Test.TestSetDnsResolverCallback);
            if (errorCode != 0) return (false, errorCode);
            bool isResetDnsResolverCallback = LogInvokeTest<PluginSetDnsResolverCallback>(libraryHandle, "SetDnsResolverCallback", out errorCode, Test.TestResetSetDnsResolverCallback);
            if (errorCode != 0) return (false, errorCode);
            bool isGetPluginStandardVersion = LogInvokeTest<PluginGetPluginVersion>(libraryHandle, "GetPluginStandardVersion", out errorCode, Test.TestGetPluginStandardVersion);
            if (errorCode != 0) return (false, errorCode);
            bool isGetPluginVersion = LogInvokeTest<PluginGetPluginVersion>(libraryHandle, "GetPluginVersion", out errorCode, Test.TestGetPluginVersion);
            if (errorCode != 0) return (false, errorCode);

            (bool isGetPlugin, _) = await LogInvokeTestAsync<PluginGetPlugin>(libraryHandle, "GetPlugin", Test.TestGetPlugin);
            (bool isTestApiMedia, errorCode) = await LogInvokeTestAsync<PluginGetPlugin>(libraryHandle, "GetPlugin", Test.TestApiMedia);
            if (errorCode != 0) return (false, errorCode);
            (bool isTestManagedUpdate, errorCode) = await LogInvokeTestAsync<PluginGetUpdateCdnListDelegate>(libraryHandle, "GetPluginUpdateCdnList", Test.TestManagedUpdate, true);
            if (errorCode != 0) return (false, errorCode);
            (bool isTestSelfUpdate, errorCode) = await LogInvokeTestAsync<PluginGetPlugin>(libraryHandle, "GetPlugin", Test.TestSelfUpdate);

            return (isSetLoggerCallback &&
                isSetDnsResolverCallback &&
                isResetDnsResolverCallback &&
                isGetPluginStandardVersion &&
                isGetPluginVersion &&
                isGetPlugin &&
                isTestApiMedia &&
                isTestManagedUpdate &&
                isTestSelfUpdate,
                errorCode);
        }
        finally
        {
            if (nint.Zero != libraryHandle)
            {
                FreePlugin(libraryHandle);
                PInvoke.FreeLibrary(libraryHandle);
            }
        }
    }

    private static (bool IsSuccess, int ErrorCode) TryPerformHotSwappablePlugin(string libraryPath, ref nint libraryHandle)
    {
        int errorCode = 0;

        nint dllProcessAttachProc = PInvoke.GetProcAddress(libraryHandle, "DllProcessAttach");
        if (dllProcessAttachProc != nint.Zero)
        {
            Console.WriteLine("  [HotSwappablePlugin] This plugin has custom .NET's DllMain export exposed. Trying to perform Free-Load test.");
            Console.Write($"    +-> Freeing dll handle at: 0x{libraryHandle}...");
            if (!PInvoke.FreeLibrary(libraryHandle))
            {
                Console.WriteLine(" Failed! handle is immutable :(");
                errorCode = 40;
                goto ContinueReturn;
            }
            Console.WriteLine(" Unloading success! Checking if module has really been freed...");
            if (!PInvoke.IsModuleLoaded(libraryPath, libraryHandle))
            {
                errorCode = 80;
                goto ContinueReturn;
            }

            Console.WriteLine("    +-> Unloading successful! The module fully implemented custom DllMain. The plugin can be Freed and Loaded.");
            Console.WriteLine("    +-> Trying to reload the plugin...");
            if (!PInvoke.TryLoadLibrary(libraryPath, out errorCode, out libraryHandle))
            {
                Console.WriteLine("    !-> The plugin cannot be reloaded. Test cannot be continued! :(");
                return (false, errorCode);
            }
            Console.WriteLine("    +-> Plugin has been successfully reloaded. Continue performing test :)");
        }

    ContinueReturn:
        if (errorCode is 40 or 80)
        {
            Console.WriteLine("    !-> [WARNING] Module is still loaded and the handle is immutable. Although, the test can still be continued. In the mean-time, you need to fix the implementation later.");
            Console.WriteLine("                  Consider checking the author's repo: https://github.com/Xpl0itR/NativeDllMain to see how to implement it.");
        }
        return (errorCode is 0 or 40 or 80, errorCode);
    }

    private delegate void FreeLibraryDelegate();

    private static void FreePlugin(nint handle)
    {
        if (!PInvoke.TryGetProcAddress(handle, "FreePlugin", out _, out FreeLibraryDelegate exportFreePlugin))
            throw new InvalidOperationException("Cannot find \"FreePlugin\" export API from the plugin.");

        exportFreePlugin();
    }

    internal static readonly InvokeLogger InvokeLogger = new();

    private static bool LogInvokeTest<T>(nint libraryHandle, string entryPointName, out int errorCode, Action<T, ILogger> resultDelegate)
    {
        errorCode = int.MinValue;
        Console.WriteLine($"  [InvokeTest] {entryPointName}()");
        try
        {
            if (!PInvoke.TryGetProcAddress(libraryHandle, entryPointName, out errorCode, out T delegateOut))
            {
                return false;
            }
            resultDelegate(delegateOut, InvokeLogger);
            Console.WriteLine("    Result OK!");

            return true;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"    Result Failed! (Exception: {ex})");
            return false;
        }
    }

    private static async ValueTask<(bool IsSuccess, int ErrorCode)> LogInvokeTestAsync<T>(nint libraryHandle, string entryPointName, Func<T, ILogger, Task> resultDelegate, bool ignoreIfNoExportFound = false)
    {
        Console.WriteLine($"  [InvokeTest] {entryPointName}()");
        try
        {
            if (!PInvoke.TryGetProcAddress(libraryHandle, entryPointName, out int errorCode, out T delegateOut))
            {
                if (ignoreIfNoExportFound)
                {
                    Console.WriteLine($"    Export for: {entryPointName} is not found. Ignoring!");
                    return (true, 0);
                }
                return (false, errorCode);
            }
            await resultDelegate(delegateOut, InvokeLogger);
            Console.WriteLine("    Result OK!");

            return (true, 0);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"    Result Failed! (Exception: {ex})");
            return (false, int.MinValue);
        }
    }

    private static void PrintHelp()
        => Console.WriteLine($"Usage:\r\n{Path.GetFileName(Environment.ProcessPath)} Path_to_dll_1 Path_to_dll_2 ...\r\n{Path.GetFileName(Environment.ProcessPath)} GameSettingsContract");
}

public class InvokeLogger : ILogger
{
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        string logString = formatter(state, exception);
        string messages = logString.AsSpan().TrimStart(" \t").ToString();

        int spaceLen = logString.Length - messages.Length;
        string spaces = spaceLen > 0 ? logString.AsSpan(0, spaceLen).ToString() : string.Empty;
        Console.WriteLine($"    {spaces}Evaluate: {messages}");
    }

    public bool IsEnabled(LogLevel logLevel) => true;

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
}
