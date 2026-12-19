using Hi3Helper.Plugin.Core.Management;
using Hi3Helper.Plugin.Core.Utility;
using Microsoft.Extensions.Logging;
// ReSharper disable GrammarMistakeInComment

namespace Hi3Helper.Plugin.Core;

public partial class SharedStaticV1Ext
{
    // Update8
    /// <summary>
    /// Registers the function of the Speed Throttler Service v2 from the Main Application.
    /// To disable the speed throttler service, set all parameters to <see cref="nint.Zero"/>.
    /// </summary>
    /// <param name="addBytesOrWaitAsyncCallback">The address of the adder wait callback</param>
    /// <param name="getSharedThrottleBytesCallback">The address of the current speed getter callback</param>
    /// <param name="allocContextCallback">
    /// The address of the context allocator.
    /// If this pointer is <see cref="nint.Zero"/> while both <paramref name="addBytesOrWaitAsyncCallback"/> and <paramref name="getSharedThrottleBytesCallback"/>
    /// are set, the context creation will fall back to v1 implementation.<br/><br/>
    /// 
    /// However, both pointers for <paramref name="allocContextCallback"/> and <paramref name="freeContextCallback"/> must be set at the same time and cannot be
    /// different between both (either the <paramref name="allocContextCallback"/> is set while <paramref name="freeContextCallback"/> is <see cref="nint.Zero"/>
    /// or vice-versa).
    /// </param>
    /// <param name="freeContextCallback">
    /// The address of the context free-er.
    /// If this pointer is <see cref="nint.Zero"/> while both <paramref name="addBytesOrWaitAsyncCallback"/> and <paramref name="getSharedThrottleBytesCallback"/>
    /// are set, the context creation will fall back to v1 implementation.<br/><br/>
    /// 
    /// However, both pointers for <paramref name="allocContextCallback"/> and <paramref name="freeContextCallback"/> MUST BE SET AT THE SAME TIME and cannot be
    /// different between both (either the <paramref name="allocContextCallback"/> is set while <paramref name="freeContextCallback"/> is <see cref="nint.Zero"/>
    /// or vice-versa).
    /// </param>
    /// <param name="libVersion">
    /// Sets the version of the library used by the Loader/Launcher (Consumer). While setting the pointer of the callbacks, the value MUST BE SET TO >= "2.0.0".<br/><br/>
    ///
    /// However, while setting all the callback pointers to <see cref="nint.Zero"/>, this argument wouldn't matter and the plugin (Producer) will set it back to "1.0.0" as its default value anyways.
    /// </param>
    internal delegate HResult RegisterSpeedThrottlerService2Delegate(
        nint        addBytesOrWaitAsyncCallback,
        nint        getSharedThrottleBytesCallback,
        nint        allocContextCallback,
        nint        freeContextCallback,
        GameVersion libVersion);
}

public partial class SharedStaticV1Ext<T>
{
    private static void InitExtension_Update8Exports()
    {
        /* ----------------------------------------------------------------------
         * Update 8 Feature Sets
         * ----------------------------------------------------------------------
         * This feature sets includes the following feature:
         *  - Download Speed Limiter Service v2
         *    - RegisterSpeedThrottlerService2
         */

        // -> Plugin Speed Throttler Service Installer
        TryRegisterApiExport<RegisterSpeedThrottlerService2Delegate>("RegisterSpeedThrottlerService2", RegisterSpeedThrottlerService2);
    }

    #region ABI Proxies
    /// <summary>
    /// This method is an ABI proxy and installer for the Speed Throttler Service v2 functionality. To use Speed Throttler Service functionalities, Use <see cref="SpeedLimiterService"/> instead.
    /// </summary>
    private static unsafe HResult RegisterSpeedThrottlerService2(nint        addBytesOrWaitAsyncCallback,
                                                                 nint        getSharedThrottleBytesCallback,
                                                                 nint        allocContextCallback,
                                                                 nint        freeContextCallback,
                                                                 GameVersion libVersion)
    {
        // ReSharper disable once InconsistentNaming
        const int ERROR_INVALID_PARAMETER = unchecked((int)0x80070057);

        // Set as V1 callbacks
        if (addBytesOrWaitAsyncCallback != nint.Zero &&
            getSharedThrottleBytesCallback != nint.Zero &&
            allocContextCallback == nint.Zero &&
            freeContextCallback == nint.Zero)
        {
            return RegisterSpeedThrottlerService(addBytesOrWaitAsyncCallback, getSharedThrottleBytesCallback);
        }

        if (addBytesOrWaitAsyncCallback == nint.Zero &&
            getSharedThrottleBytesCallback == nint.Zero &&
            allocContextCallback == nint.Zero &&
            freeContextCallback == nint.Zero)
        {
            SpeedLimiterService.AddBytesOrWaitAsyncCallback    = null;
            SpeedLimiterService.GetSharedThrottleBytesCallback = null;
            SpeedLimiterService.AllocContextCallback           = null;
            SpeedLimiterService.FreeContextCallback            = null;
            SpeedLimiterService.LibVersion                     = "1.0.0";
            InstanceLogger.LogTrace("[RegisterSpeedThrottlerService2] Speed Throttler Service has been uninstalled");

            return HResult.Ok;
        }

        if (addBytesOrWaitAsyncCallback != nint.Zero &&
            getSharedThrottleBytesCallback != nint.Zero &&
            allocContextCallback != nint.Zero &&
            freeContextCallback != nint.Zero &&
            libVersion >= "2.0.0")
        {
            SpeedLimiterService.AddBytesOrWaitAsyncCallback    = (delegate* unmanaged[Cdecl]<nint, long, nint, out nint, int>)addBytesOrWaitAsyncCallback;
            SpeedLimiterService.GetSharedThrottleBytesCallback = (delegate* unmanaged[Cdecl]<ref long, ref long, void>)getSharedThrottleBytesCallback;
            SpeedLimiterService.AllocContextCallback           = (delegate* unmanaged[Cdecl]<nint>)allocContextCallback;
            SpeedLimiterService.FreeContextCallback            = (delegate* unmanaged[Cdecl]<nint, void>)freeContextCallback;
            SpeedLimiterService.LibVersion                     = libVersion;
            InstanceLogger.LogTrace("[RegisterSpeedThrottlerService2] Speed Throttler Service v2 (LibVersion: {LibVersion}) has been installed. Service's callback is located at address: (AddBytesOrWaitAsync) 0x{Ptr1:x8} (GetSharedThrottleBytes) 0x{Ptr2:x8} (AllocContext) 0x{Ptr3:x8} (FreeContext) 0x{Ptr4:x8}",
                                    libVersion,
                                    addBytesOrWaitAsyncCallback,
                                    getSharedThrottleBytesCallback,
                                    allocContextCallback,
                                    freeContextCallback);
            return HResult.Ok;
        }

        InstanceLogger.LogError("[RegisterSpeedThrottlerService2] Failed to install/uninstall Speed Throttler Service v2. You must provide both arguments either all null or not-null!");
        return ERROR_INVALID_PARAMETER;
    }
    #endregion
}
