using System;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace easyDesktop;

public sealed partial class SettingsPage : Page
{
    private MainWindow Main => (MainWindow)Application.Current.MainWindow!;
    private bool _loadingSettings;

    public SettingsPage()
    {
        InitializeComponent();
        LoadSettings();
    }

    private void LoadSettings()
    {
        var s = SettingsStore.Load();
        if (s == null) return;
        _loadingSettings = true;
        try
        {
            WarnOnSwitchBox.IsChecked = s.WarnOnSwitch;
            SoundOnNotifyBox.IsChecked = s.SoundOnNotify;
            AutoCloseStudyBox.IsChecked = s.AutoCloseStudy;
            Main.ShowToasts = s.ShowToasts;
            ShowToastsBox.IsChecked = s.ShowToasts;
            int maxDesktops = s.MaxDesktops == 3 ? 2 : s.MaxDesktops;
            if (maxDesktops >= 1)
            {
                MaxDesktopsBox.Text = maxDesktops.ToString();
                Main.Hotkey.MaxDesktops = maxDesktops;
            }
        }
        catch { }
        finally
        {
            _loadingSettings = false;
        }
    }

    private void SaveSettings()
    {
        if (_loadingSettings || Main.Hotkey == null) return;
        try
        {
            var s = new AppSettings
            {
                Bindings = Main.Bindings.Select(b => new BindingSettings
                {
                    Enabled = b.Enabled,
                    Ctrl = b.Ctrl,
                    Alt = b.Alt,
                    Shift = b.Shift,
                    Win = b.Win,
                    Suppress = b.Suppress,
                    KeyDisplay = b.KeyDisplay,
                    Vk = b.Vk,
                    VkSequence = b.VkSequence != null ? new List<uint>(b.VkSequence) : new List<uint>(),
                    ToggleStudy = b.ToggleStudy,
                }).ToList(),
                MaxDesktops = Main.Hotkey.MaxDesktops,
                WarnOnSwitch = WarnOnSwitchBox.IsChecked == true,
                SoundOnNotify = SoundOnNotifyBox.IsChecked == true,
                AutoCloseStudy = AutoCloseStudyBox.IsChecked == true,
                ShowToasts = ShowToastsBox.IsChecked == true,
                StudyMode = Main.IsStudyMode,
                SettingsOpen = true,
            };
            SettingsStore.Save(s);
        }
        catch { }
    }

    private void SettingsChanged(object sender, RoutedEventArgs e) => SaveSettings();

    private void ShowToastsBox_Changed(object sender, RoutedEventArgs e)
    {
        Main.ShowToasts = ShowToastsBox.IsChecked == true;
        if (!Main.ShowToasts)
        {
            Main.DismissAllToasts();
        }
        SaveSettings();
    }

    private void MaxDesktopsBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (Main.Hotkey == null) return;
        if (int.TryParse(MaxDesktopsBox.Text, out int n) && n >= 1)
        {
            Main.Hotkey.MaxDesktops = n;
            SaveSettings();
        }
    }

    private async void ScanNowBtn_Click(object sender, RoutedEventArgs e)
    {
        var d = Main.GetDetectedSensitiveApps(BlockedApps.KeywordsText);
        if (d.Count == 0)
        {
            ScanResultText.Text = "None detected.";
            Main.ShowToast(ToastKind.Ready, "Nothing detected",
                "No watched apps are open right now — safe to hide.",
                hint: Main.IsStudyMode ? "Nothing blocked right now  ·  hover pauses"
                                      : "Safe to hide  ·  press your key anytime");
        }
        else
        {
            ScanResultText.Text = d.Count + " detected";
            if (Main.IsStudyMode)
                Main.ShowDetectedToast(d, title: "Sensitive app in Study mode",
                    body: $"{d.Count} watched app{(d.Count == 1 ? "" : "s")} detected — Study mode blocks {(d.Count == 1 ? "it" : "them")} on the next scan (or close manually now).",
                    hint: "Study mode blocks them on the next scan  ·  hover pauses");
            else
                Main.ShowDetectedToast(d);
        }
    }

    private async void CheckUpdateBtn_Click(object sender, RoutedEventArgs e)
    {
        var info = await UpdateManager.CheckAsync();
        if (info != null && UpdateManager.IsNewer(UpdateManager.CurrentVersion, info.Version))
        {
            Main.ShowToast(ToastKind.Info, "Update available",
                $"Version {info.Version} is available.\nReleased: {DateTime.UtcNow:yyyy-MM-dd}",
                hint: "Click 'Update' to download, or 'Later' to ignore.");
            UpdateStatusText.Text = $"Update available: {info.Version}";
        }
        else if (info != null)
        {
            UpdateStatusText.Text = $"Already on latest version {info.Version}";
        }
        else
        {
            UpdateStatusText.Text = "Could not check for updates.";
        }
    }

    private async void UpdateNowBtn_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(UpdatePopupText?.Text)) { UpdatePopupPanel.Visibility = Visibility.Collapsed; return; }

        var info = await UpdateManager.CheckAsync();
        if (info != null && !string.IsNullOrEmpty(info.AssetUrl) && UpdateManager.IsNewer(UpdateManager.CurrentVersion, info.Version))
        {
            bool ok = await UpdateManager.DownloadAndInstallAsync(info.AssetUrl);
            if (!ok)
            {
                UpdateStatusText.Text = "Update failed — check C:\\tmp\\vds.log";
            }
            return;
        }
        UpdatePopupPanel.Visibility = Visibility.Collapsed;
    }

    private void UpdateLaterBtn_Click(object sender, RoutedEventArgs e)
    {
        UpdatePopupPanel.Visibility = Visibility.Collapsed;
    }

    private void ThemesBtn_Click(object sender, RoutedEventArgs e)
    {
        MainWindow.Current.MainFrame.Navigate(new ThemePage());
        MainWindow.Current.PageTitle.Text = "Themes";
        MainWindow.Current.BackBtn.Visibility = Visibility.Visible;
    }

    private void BackBtn_Click(object sender, RoutedEventArgs e)
    {
        if (MainWindow.Current.MainFrame.CanGoBack)
            MainWindow.Current.MainFrame.GoBack();
        else
            MainWindow.Current.MainFrame.Navigate(new HomePage());
    }
}
