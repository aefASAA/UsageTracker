using System.Windows.Forms;

namespace UsageTracker;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        var silent = args.Any(a =>
            string.Equals(a, "--silent", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(a, "/silent", StringComparison.OrdinalIgnoreCase));

        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm(silent));
    }
}