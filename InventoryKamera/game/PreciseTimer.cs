using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace InventoryKamera.game
{
    internal static class PreciseTimer
    {
        private const uint HighResolution = 0x2;
        private const uint AllAccess = 0x1F0003;

        [ThreadStatic] private static SafeTimer threadTimer;

        public static void Wait(int ms)
        {
            if (!ScanTiming.Current.PreciseWaits || !WaitPrecisely(ms)) Thread.Sleep(ms);
        }

        internal static bool WaitPrecisely(int ms)
        {
            if (ms <= 0) return true;

            threadTimer ??= new SafeTimer(CreateWaitableTimerExW(IntPtr.Zero, null, HighResolution, AllAccess));
            if (threadTimer.IsInvalid) return false;

            long dueTime = -ms * 10_000L;
            return SetWaitableTimer(threadTimer, ref dueTime, 0, IntPtr.Zero, IntPtr.Zero, false)
                && WaitForSingleObject(threadTimer, (uint)ms + 1000) == 0;
        }

        private sealed class SafeTimer : Microsoft.Win32.SafeHandles.SafeHandleZeroOrMinusOneIsInvalid
        {
            public SafeTimer(IntPtr timer) : base(true) => SetHandle(timer);

            protected override bool ReleaseHandle() => CloseHandle(handle);
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateWaitableTimerExW(IntPtr attributes, string name, uint flags, uint access);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetWaitableTimer(SafeTimer timer, ref long dueTime, int period, IntPtr routine, IntPtr argument, bool resume);

        [DllImport("kernel32.dll")]
        private static extern uint WaitForSingleObject(SafeTimer handle, uint ms);

        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr handle);
    }
}
