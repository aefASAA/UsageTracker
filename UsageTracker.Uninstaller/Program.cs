using Microsoft.Win32;
using System.Diagnostics;
using System.Text;
using System.Windows.Forms;

namespace UsageTracker.Uninstaller;

internal static class Program
{
    [STAThread]
    private static int Main()
    {
        ApplicationConfiguration.Initialize();

        var installDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var targetExe = Path.Combine(installDir, "UsageTracker.exe");
        var desktopShortcut = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            "UsageTracker.lnk");
        var startMenuDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Microsoft",
            "Windows",
            "Start Menu",
            "Programs",
            "UsageTracker");

        var confirm = MessageBox.Show(
            "确定要卸载 UsageTracker 吗？",
            "卸载 UsageTracker",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2);
        if (confirm != DialogResult.Yes)
        {
            return 0;
        }

        try
        {
            foreach (var process in Process.GetProcessesByName("UsageTracker"))
            {
                try
                {
                    process.Kill(entireProcessTree: true);
                    process.WaitForExit(3000);
                }
                catch
                {
                }
                finally
                {
                    process.Dispose();
                }
            }

            TryDeleteFile(desktopShortcut);
            TryDeleteDirectory(startMenuDir);
            RemoveUninstallRegistry();

            var cleanupCmdPath = Path.Combine(
                Path.GetTempPath(),
                $"UsageTracker-Uninstall-{Guid.NewGuid():N}.cmd");

            var script = new StringBuilder()
                .AppendLine("@echo off")
                .AppendLine("ping 127.0.0.1 -n 3 > nul")
                .AppendLine($"rmdir /S /Q \"{installDir}\"")
                .AppendLine("del /F /Q \"%~f0\"")
                .ToString();

            File.WriteAllText(cleanupCmdPath, script, Encoding.ASCII);
            _ = Process.Start(new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = $"/c \"{cleanupCmdPath}\"",
                CreateNoWindow = true,
                UseShellExecute = false,
                WindowStyle = ProcessWindowStyle.Hidden
            });

            MessageBox.Show(
                "UsageTracker 已卸载。",
                "卸载完成",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);

            return 0;
        }
        catch (Exception ex)
        {
            var detail = ex.Message;
            if (File.Exists(targetExe))
            {
                detail += "\n请先退出程序后重试。";
            }

            MessageBox.Show(
                $"卸载失败：{detail}",
                "卸载 UsageTracker",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return 1;
        }
    }

    private static void RemoveUninstallRegistry()
    {
        const string uninstallKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\UsageTracker";

        try
        {
            Registry.CurrentUser.DeleteSubKeyTree(uninstallKeyPath, throwOnMissingSubKey: false);
        }
        catch
        {
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
        }
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch
        {
        }
    }
}
