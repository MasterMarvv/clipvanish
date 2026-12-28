using System.Windows;
using System.Windows.Threading;
using ClipVanish.Platform;
using WinForms = System.Windows.Forms;

namespace ClipVanish;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        if (args is [UpdateInstaller.InstallArgument, string program, string process])
        {
            UpdateInstaller.Install(program, int.Parse(process));
            return;
        }

        using var mutex = new Mutex(true, @"Local\ClipVanish.Instance", out bool first);
        using var showSettings = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\ClipVanish.ShowSettings");
        if (!first)
        {
            // Already running: let that instance open its settings.
            showSettings.Set();
            return;
        }

        WinForms.Application.EnableVisualStyles();
        WinForms.Application.SetColorMode(WinForms.SystemColorMode.System);
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown, ThemeMode = ThemeMode.System };

        using var controller = new AppController(app);
        // Whatever goes wrong, do not leave a screenshot behind.
        AppDomain.CurrentDomain.UnhandledException += (_, _) => controller.ClearBeforeExit();
        app.SessionEnding += (_, _) => controller.ClearBeforeExit();
        app.Exit += (_, _) => controller.ClearBeforeExit();

        RegisteredWaitHandle wait = ThreadPool.RegisterWaitForSingleObject(showSettings,
            (_, _) => app.Dispatcher.BeginInvoke(DispatcherPriority.Normal, controller.OpenSettings),
            null, Timeout.Infinite, executeOnlyOnce: false);

        controller.Start(openSettings: !args.Contains(Autostart.BackgroundArgument, StringComparer.OrdinalIgnoreCase),
            updated: args.Contains(UpdateInstaller.DoneArgument) ? true
                : args.Contains(UpdateInstaller.FailedArgument) ? false : null);
        app.Run();
        wait.Unregister(null);
    }
}
