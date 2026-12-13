using System;
using System.Threading;
using System.Windows;

namespace easyDesktop;

public partial class App : Application
{
    private static Mutex? _singleInstanceMutex;
    private const string MutexName = "easyDesktop_SingleInstance";

    protected override void OnStartup(StartupEventArgs e)
    {
        // Single-instance guard: prevent multiple copies from running at once.
        // Multiple instances fight over the keyboard hook and temp extraction,
        // which is what makes the app look "bugged" after an update.
        bool createdNew;
        _singleInstanceMutex = new Mutex(true, MutexName, out createdNew);
        if (!createdNew)
        {
            // Another instance is already running — activate it instead of
            // starting a second copy.
            ActivateExistingInstance();
            Shutdown();
            return;
        }

        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnLastWindowClose;

        // Load theme from settings
        var settings = SettingsStore.Load();
        string themeName = settings?.Theme ?? "Dark";
        ThemeService.Current = ThemeService.Load(themeName);
        ThemeService.Apply(ThemeService.Current);

        // Animated intro -> then fade into the main app.
        var intro = new IntroWindow();
        intro.Closed += (_, _) =>
        {
            var main = new MainWindow();
            main.Show();
        };
        intro.Show();
    }

    private static void ActivateExistingInstance()
    {
        try
        {
            var processes = System.Diagnostics.Process.GetProcessesByName("easyDesktop");
            foreach (var p in processes)
            {
                if (p.Id == System.Diagnostics.Process.GetCurrentProcess().Id) continue;
                if (p.HasExited) continue;
                var hWnd = p.MainWindowHandle;
                if (hWnd != IntPtr.Zero && hWnd.ToInt64() > 0)
                {
                    NativeMethods.ShowWindow(hWnd, 9); // SW_RESTORE
                    NativeMethods.SetForegroundWindow(hWnd);
                }
                else
                {
                    // Stale windowless instance (e.g. earlier build that
                    // never shut down). Kill it so this launch can proceed.
                    try { p.Kill(); } catch { }
                }
                break;
            }
        }
        catch { }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _singleInstanceMutex?.ReleaseMutex();
        _singleInstanceMutex?.Dispose();
        base.OnExit(e);
    }
}
