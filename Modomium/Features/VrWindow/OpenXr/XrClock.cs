using System;
using System.Runtime.InteropServices;

namespace Modomium.Features.VrWindow.OpenXr
{
    /// <summary>
    /// Current time in OpenXR time (<c>XrTime</c>, ns), through <c>XR_KHR_win32_convert_performance_counter_time</c>:
    /// the Windows performance counter converted by the runtime. Used only for the measurements (margin before the
    /// predicted display time at <c>xrEndFrame</c>); the extension is enabled only if the runtime announces it.
    /// </summary>
    internal sealed class XrClock
    {
        public const string Extension = "XR_KHR_win32_convert_performance_counter_time";

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        public delegate int ConvertFn(ulong instance, ref long performanceCounter, out long time);

        [DllImport("kernel32.dll")]
        private static extern bool QueryPerformanceCounter(out long count);

        private readonly ConvertFn m_convert;
        private readonly ulong m_instance;

        private XrClock(ConvertFn convert, ulong instance)
        {
            m_convert = convert;
            m_instance = instance;
        }

        /// <summary>Clock of the instance, or null if the conversion function is not found.</summary>
        public static XrClock TryCreate(XrApi api, ulong instance)
        {
            var convert = api.TryGet<ConvertFn>(instance, "xrConvertWin32PerformanceCounterToTimeKHR");
            return convert == null ? null : new XrClock(convert, instance);
        }

        /// <summary>Current time as <c>XrTime</c>; false if the conversion fails.</summary>
        public bool TryNow(out long time)
        {
            time = 0;
            return QueryPerformanceCounter(out long counter) && m_convert(m_instance, ref counter, out time) >= 0;
        }
    }
}
