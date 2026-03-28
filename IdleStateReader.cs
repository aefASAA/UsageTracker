using System.Runtime.InteropServices;

namespace UsageTracker;

public static class IdleStateReader
{
    [StructLayout(LayoutKind.Sequential)]
    private struct LastInputInfo
    {
        public uint cbSize;
        public uint dwTime;
    }

    [DllImport("user32.dll")]
    private static extern bool GetLastInputInfo(ref LastInputInfo plii);

    public static TimeSpan GetIdleDuration()
    {
        var info = new LastInputInfo
        {
            cbSize = (uint)Marshal.SizeOf<LastInputInfo>()
        };

        if (!GetLastInputInfo(ref info))
        {
            return TimeSpan.Zero;
        }

        var now = Environment.TickCount64;
        var lastInputTick = info.dwTime;
        var elapsed = now - lastInputTick;
        if (elapsed < 0)
        {
            return TimeSpan.Zero;
        }

        return TimeSpan.FromMilliseconds(elapsed);
    }
}