using System.Diagnostics;
using System.Runtime.InteropServices;

namespace UsageTracker;

public sealed class ActiveAppInfo
{
    public string ProcessName { get; init; } = string.Empty;
    public string? ExecutablePath { get; init; }
}

public static class ForegroundProcessReader
{
    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    public static ActiveAppInfo? GetActiveAppInfo()
    {
        var hwnd = GetForegroundWindow();
        if (hwnd == IntPtr.Zero)
        {
            return null;
        }

        _ = GetWindowThreadProcessId(hwnd, out var processId);
        if (processId == 0)
        {
            return null;
        }

        try
        {
            using var process = Process.GetProcessById((int)processId);
            return new ActiveAppInfo
            {
                ProcessName = process.ProcessName,
                ExecutablePath = TryGetProcessPath(process)
            };
        }
        catch
        {
            return null;
        }
    }

    public static string? GetActiveProcessName() => GetActiveAppInfo()?.ProcessName;

    private static string? TryGetProcessPath(Process process)
    {
        try
        {
            return process.MainModule?.FileName;
        }
        catch
        {
            return null;
        }
    }
}