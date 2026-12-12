using System.Windows;

namespace easyDesktop;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        // Load theme from settings
        var settings = SettingsStore.Load();
        string themeName = settings?.Theme ?? "Dark";
        ThemeService.Current = ThemeService.Load(themeName);
        ThemeService.Apply(ThemeService.Current);
    }
}
