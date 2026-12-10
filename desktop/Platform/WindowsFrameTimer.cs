using System.Runtime.InteropServices;
using Avalonia.Threading;
using Microsoft.Win32.SafeHandles;

namespace WirePulse;

/// <summary>One outstanding desktop update, independent of composition callbacks.</summary>
internal sealed class WindowsFrameTimer : IDisposable
{
    const uint HighResolution = 0x00000002;
    const uint SynchronizeAndModify = 0x00100002;

    sealed class TimerHandle : WaitHandle
    {
        public TimerHandle(SafeWaitHandle handle) => SafeWaitHandle = handle;
    }

    readonly WaitHandle? timer;
    readonly RegisteredWaitHandle? registration;
    bool disposed;

    internal WindowsFrameTimer(Action tick)
    {
        var handle = CreateWaitableTimerEx(IntPtr.Zero, null, HighResolution, SynchronizeAndModify);
        if (handle.IsInvalid)
        {
            handle.Dispose();
            return;
        }

        timer = new TimerHandle(handle);
        registration = ThreadPool.RegisterWaitForSingleObject(timer,
            (_, _) => Dispatcher.UIThread.Post(tick, DispatcherPriority.Render),
            null, Timeout.Infinite, executeOnlyOnce: false);
    }

    internal bool Arm(double seconds)
    {
        if (disposed || timer is null) return false;
        long due = -Math.Max(1L, (long)Math.Ceiling(seconds * TimeSpan.TicksPerSecond));
        return SetWaitableTimer(timer.SafeWaitHandle, in due, 0, IntPtr.Zero, IntPtr.Zero, false);
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        registration?.Unregister(null);
        timer?.Dispose();
    }

    [DllImport("kernel32.dll", EntryPoint = "CreateWaitableTimerExW", CharSet = CharSet.Unicode)]
    static extern SafeWaitHandle CreateWaitableTimerEx(IntPtr attributes, string? name, uint flags, uint access);

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool SetWaitableTimer(SafeWaitHandle timer, in long dueTime, int period,
        IntPtr completion, IntPtr state, [MarshalAs(UnmanagedType.Bool)] bool resume);
}
