using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace easyDesktop;

public sealed class BindingViewModel : INotifyPropertyChanged
{
    private bool _enabled = true;
    private bool _ctrl;
    private bool _alt;
    private bool _shift;
    private bool _win;
    private int _targetDesktop = 1;
    private string _keyDisplay = "(none)";
    private uint _vk;
    private List<uint> _vkSequence = new();
    private bool _suppress = true;
    private int _hotkeyId;
    private bool _toggleStudy;

    public bool Enabled { get => _enabled; set { _enabled = value; OnPropertyChanged(); } }
    public bool Ctrl { get => _ctrl; set { _ctrl = value; OnPropertyChanged(); } }
    public bool Alt { get => _alt; set { _alt = value; OnPropertyChanged(); } }
    public bool Shift { get => _shift; set { _shift = value; OnPropertyChanged(); } }
    public bool Win { get => _win; set { _win = value; OnPropertyChanged(); } }
    public int TargetDesktop { get => _targetDesktop; set { _targetDesktop = value; OnPropertyChanged(); } }
    public string KeyDisplay { get => _keyDisplay; set { _keyDisplay = value; OnPropertyChanged(); } }
    public uint Vk { get => _vk; set { _vk = value; OnPropertyChanged(); } }
    public List<uint> VkSequence { get => _vkSequence; set { _vkSequence = value ?? new List<uint>(); OnPropertyChanged(); } }
    public bool Suppress { get => _suppress; set { _suppress = value; OnPropertyChanged(); } }
    public int HotkeyId { get => _hotkeyId; set { _hotkeyId = value; OnPropertyChanged(); } }
    public bool ToggleStudy { get => _toggleStudy; set { _toggleStudy = value; OnPropertyChanged(); } }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed class GlobalHotkey : IDisposable
{
    private readonly ObservableCollection<BindingViewModel> _bindings;
    private NativeMethods.LowLevelKeyboardProc? _proc;
    private IntPtr _hHook;
    private int _currentDesktop = 1;
    private int _maxDesktops = 2;
    private bool _enabled;
    private volatile bool _switchingEnabled = true;
    private volatile bool _captureActive;
    private readonly Dictionary<BindingViewModel, int> _seqProgress = new();
    private readonly Dictionary<BindingViewModel, DateTime> _seqLast = new();
    private Action<string>? _onStatus;
    private Action<int>? _onDesktopChanged;
    private readonly Dispatcher _dispatcher;

    public GlobalHotkey(ObservableCollection<BindingViewModel> bindings)
    {
        _bindings = bindings;
        _dispatcher = Dispatcher.CurrentDispatcher;
    }

    public int CurrentDesktop => _currentDesktop;
    public int MaxDesktops { get => _maxDesktops; set { _maxDesktops = Math.Max(1, value); } }
    public bool IsEnabled => _enabled;
    /// <summary>Gaming = true (hotkey cycles desktops). Study = false (keys pass through, no switching).</summary>
    public bool SwitchingEnabled { get => _switchingEnabled; set => _switchingEnabled = value; }
    /// <summary>True while a binding key box is capturing; hook matching is paused so capture keys don't trigger switches.</summary>
    public bool CaptureActive { get => _captureActive; set => _captureActive = value; }
    public Func<bool> IsWarnEnabled { get; set; } = () => false;
    public Func<string> GetWatchedText { get; set; } = () => "";
    public Func<string, List<string>> GetDetectedApps { get; set; } = _ => new List<string>();
    public Action<ToastKind, string, string, List<string>?>? ShowToastAction { get; set; }
    public Func<bool> IsSoundEnabled { get; set; } = () => false;
    public Action? OnToggleStudy { get; set; }

    public void Start(Action<string> onStatus, Action<int> onDesktopChanged)
    {
        _onStatus = onStatus;
        _onDesktopChanged = onDesktopChanged;
        if (_enabled) return;
        _proc = HookProc;
        IntPtr hMod = NativeMethods.GetModuleHandle("");
        _hHook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_KEYBOARD_LL, _proc, hMod, 0);
        if (_hHook == IntPtr.Zero)
        {
            uint err = NativeMethods.GetLastError();
            _onStatus?.Invoke("Hook install failed (error " + err + "). Run as administrator.");
            _proc = null;
            return;
        }
        _enabled = true;
        _onStatus?.Invoke("Global hook active — press your bound key.");
    }

    public void Stop()
    {
        if (!_enabled) return;
        if (_hHook != IntPtr.Zero) NativeMethods.UnhookWindowsHookEx(_hHook);
        _hHook = IntPtr.Zero;
        _proc = null;
        _enabled = false;
        _onStatus?.Invoke("Hook stopped.");
    }

    public void SetDesktop(int desktop)
    {
        _currentDesktop = Math.Max(1, Math.Min(_maxDesktops, desktop));
        _onDesktopChanged?.Invoke(_currentDesktop);
    }

    public void Reset()
    {
        _currentDesktop = 1;
        _onDesktopChanged?.Invoke(_currentDesktop);
    }

    private IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && _enabled)
        {
            uint msg = (uint)wParam;
            if (msg == NativeMethods.WM_KEYDOWN || msg == NativeMethods.WM_SYSKEYDOWN)
            {
                var kb = Marshal.PtrToStructure<NativeMethods.KBDLLHOOKSTRUCT>(lParam);
                uint vk = kb.vkCode;

                bool ctrl = IsKeyDown(NativeMethods.VK_LCONTROL) || IsKeyDown(NativeMethods.VK_RCONTROL);
                bool alt = IsKeyDown(NativeMethods.VK_LMENU) || IsKeyDown(NativeMethods.VK_RMENU);
                bool shift = IsKeyDown(NativeMethods.VK_LSHIFT) || IsKeyDown(NativeMethods.VK_RSHIFT);
                bool win = IsKeyDown(NativeMethods.VK_LWIN) || IsKeyDown(NativeMethods.VK_RWIN);

                if (_captureActive)
                    return NativeMethods.CallNextHookEx(IntPtr.Zero, nCode, wParam, lParam);

                if (vk == NativeMethods.VK_LCONTROL || vk == NativeMethods.VK_RCONTROL ||
                    vk == NativeMethods.VK_LMENU || vk == NativeMethods.VK_RMENU ||
                    vk == NativeMethods.VK_LSHIFT || vk == NativeMethods.VK_RSHIFT ||
                    vk == NativeMethods.VK_LWIN || vk == NativeMethods.VK_RWIN)
                    return NativeMethods.CallNextHookEx(IntPtr.Zero, nCode, wParam, lParam);

                // Toggle-study bindings are always active, even in Study mode.
                foreach (var binding in _bindings.Where(b => b.ToggleStudy))
                {
                    if (AdvanceSequence(binding, vk, ctrl, alt, shift, win, out int prog))
                    {
                        if (prog < binding.VkSequence!.Count)
                        {
                            if (binding.Suppress)
                                return (IntPtr)1;
                            continue;
                        }
                        _dispatcher.BeginInvoke(() => OnToggleStudy?.Invoke());
                        if (binding.Suppress)
                            return (IntPtr)1;
                        return NativeMethods.CallNextHookEx(IntPtr.Zero, nCode, wParam, lParam);
                    }
                }

                if (!_switchingEnabled)
                {
                    // Study mode: swallow desktop-switch chords so the user stays put.
                    // (Win+Tab, Win+Ctrl+Left/Right, Win+Ctrl+1..9 jump keys)
                    bool winDown0 = IsKeyDown(NativeMethods.VK_LWIN) || IsKeyDown(NativeMethods.VK_RWIN);
                    bool ctrlDown0 = IsKeyDown(NativeMethods.VK_LCONTROL) || IsKeyDown(NativeMethods.VK_RCONTROL);
                    if (winDown0 && vk == NativeMethods.VK_TAB)
                        return (IntPtr)1;
                    if (winDown0 && ctrlDown0 &&
                        (vk == NativeMethods.VK_LEFT || vk == NativeMethods.VK_RIGHT ||
                         (vk >= NativeMethods.VK_1 && vk <= NativeMethods.VK_9)))
                        return (IntPtr)1;
                    return NativeMethods.CallNextHookEx(IntPtr.Zero, nCode, wParam, lParam);
                }

                foreach (var binding in _bindings.Where(b => !b.ToggleStudy))
                {
                    if (!binding.Enabled) continue;
                    if (!AdvanceSequence(binding, vk, ctrl, alt, shift, win, out int prog))
                        continue;

                    if (prog < binding.VkSequence!.Count)
                    {
                        if (binding.Suppress)
                            return (IntPtr)1;
                        continue;
                    }

                    int from = _currentDesktop;
                    int to = _currentDesktop + 1;
                    if (to > _maxDesktops) to = 1;
                    _currentDesktop = to;
                    _dispatcher.BeginInvoke(() => _onDesktopChanged?.Invoke(_currentDesktop));

                    bool warn = IsWarnEnabled();
                    string watchedText = GetWatchedText();

                    Task.Run(() =>
                    {
                        try
                        {
                            if (warn)
                            {
                                var detected = GetDetectedApps(watchedText);
                                // Detection only - no toast on switch (toast is on launch only)
                            }
                            SwitchDesktops(from, to);
                        }
                        catch (Exception ex)
                        {
                            try { System.IO.File.AppendAllText("C:\\tmp\\vds.log", "SWITCH EX: " + ex + "\n"); } catch { }
                        }
                    });

                    if (binding.Suppress)
                        return (IntPtr)1;
                    break;
                }
            }
        }
        return NativeMethods.CallNextHookEx(IntPtr.Zero, nCode, wParam, lParam);
    }

    // Advances a binding's multi-key sequence. Returns true when this keypress is part of
    // the sequence (start or continuation); prog is the new 1-based progress. When prog ==
    // sequence length the full sequence just completed.
    private bool AdvanceSequence(BindingViewModel binding, uint vk, bool ctrl, bool alt,
                                 bool shift, bool win, out int prog)
    {
        prog = _seqProgress.TryGetValue(binding, out var p) ? p : 0;
        // Small window on purpose: the first key of a sequence is swallowed
        // (when Suppress is on), so a long window makes it feel unusable —
        // e.g. "Y" in Y→H only reaches apps on a second press. 300ms is
        // enough to tap a two-key sequence deliberately.
        if (prog > 0 && _seqLast.TryGetValue(binding, out var lt) &&
            DateTime.UtcNow - lt > TimeSpan.FromMilliseconds(300))
            prog = 0;

        var seq = binding.VkSequence is { Count: > 0 } ? binding.VkSequence
            : binding.Vk != 0 ? new List<uint> { binding.Vk } : null;
        if (seq == null || seq.Count == 0) { prog = 0; return false; }

        bool continuation = prog > 0 && prog < seq.Count && vk == seq[prog];
        bool modsOk = binding.Ctrl == ctrl && binding.Alt == alt &&
                      binding.Shift == shift && binding.Win == win;
        bool start = prog == 0 && modsOk && vk == seq[0];

        if (!continuation && !start)
        {
            if (prog > 0) _seqProgress[binding] = 0;
            return false;
        }

        prog = continuation ? prog + 1 : 1;
        _seqProgress[binding] = prog;
        _seqLast[binding] = DateTime.UtcNow;
        return true;
    }

    private void SwitchDesktops(int from, int to)
    {
        if (from == to) return;
        if (to > from)
        {
            for (int i = 0; i < (to - from); i++)
                SendArrow(NativeMethods.VK_RIGHT);
        }
        else
        {
            for (int i = 0; i < (from - to); i++)
                SendArrow(NativeMethods.VK_LEFT);
        }
    }

    private void SendArrow(byte arrowVk)
    {
        bool winDown = IsKeyDown(NativeMethods.VK_LWIN) || IsKeyDown(NativeMethods.VK_RWIN);
        bool ctrlDown = IsKeyDown(NativeMethods.VK_LCONTROL) || IsKeyDown(NativeMethods.VK_RCONTROL);

        var inputs = new System.Collections.Generic.List<NativeMethods.INPUT>();
        if (!winDown) inputs.Add(MakeInput(NativeMethods.VK_LWIN, false));
        if (!ctrlDown) inputs.Add(MakeInput(NativeMethods.VK_LCONTROL, false));
        inputs.Add(MakeInput(arrowVk, false));
        inputs.Add(MakeInput(arrowVk, true));
        if (!ctrlDown) inputs.Add(MakeInput(NativeMethods.VK_LCONTROL, true));
        if (!winDown) inputs.Add(MakeInput(NativeMethods.VK_LWIN, true));

        NativeMethods.SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf<NativeMethods.INPUT>());
    }

    private static bool IsKeyDown(byte vk)
    {
        return (NativeMethods.GetAsyncKeyState(vk) & 0x8000) != 0;
    }

    private static NativeMethods.INPUT MakeInput(byte vk, bool keyUp)
    {
        return new NativeMethods.INPUT
        {
            type = NativeMethods.INPUT_KEYBOARD,
            u = new NativeMethods.INPUT_UNION
            {
                ki = new NativeMethods.KEYBDINPUT
                {
                    wVk = vk,
                    wScan = 0,
                    dwFlags = keyUp ? NativeMethods.KEYEVENTF_KEYUP : 0u,
                    time = 0,
                    dwExtraInfo = UIntPtr.Zero
                }
            }
        };
    }

    public void Dispose() => Stop();
}

public partial class MainWindow : Window
{
    private sealed record DetectedApp(int Pid, string ProcessName, string Label, bool ProcessMatch, bool AutoCloseEligible);

    private readonly ObservableCollection<BindingViewModel> _bindings = new();
    private readonly GlobalHotkey _hotkey = null!;

    private bool _isStudyMode;
    private bool _settingsOpen;
    private bool _showToasts = true;
    private BindingViewModel? _capturingVm;
    private TextBox? _capturingBox;
    private readonly List<uint> _captureSeq = new();
    private readonly List<string> _captureNames = new();
    private readonly List<uint> _captureOriginalSeq = new();
    private readonly List<string> _captureOriginalNames = new();
    private bool _studyScanRunning;
    private bool _loadingSettings;
    private bool _isApplyingSettings;
    private bool _studyDesktopEnforced;
    private bool _vdUnavailableWarned;
    private readonly HashSet<string> _studyPrevNames = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, DateTime> _studyToastAt = new(StringComparer.OrdinalIgnoreCase);
    private readonly DispatcherTimer _studyTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly DispatcherTimer _studyDesktopTimer = new() { Interval = TimeSpan.FromMilliseconds(750) };
    private bool _themesOpen;

    public bool IsStudyMode => StudyModeRadio.IsChecked == true;

    public MainWindow()
    {
        InitializeComponent();
        Loaded += MainWindow_Loaded;
        _hotkey = new GlobalHotkey(_bindings);
        _hotkey.OnToggleStudy = ToggleStudyMode;
        BindingsList.ItemsSource = _bindings;
        _hotkey.IsWarnEnabled = () => WarnOnSwitchBox.IsChecked == true;
        _hotkey.GetWatchedText = () => BlockedApps.KeywordsText;
        _hotkey.GetDetectedApps = GetDetectedSensitiveApps;
        _hotkey.ShowToastAction = (kind, title, body, details) => ShowToast(kind, title, body, details);
        _hotkey.IsSoundEnabled = () => SoundOnNotifyBox.IsChecked == true;
        _studyTimer.Tick += async (_, _) => await RunStudyScanAsync();
        _studyDesktopTimer.Tick += (_, _) => EnforceStudyDesktop();
        DataContext = this;
        // Switching away (hotkey or OS chord) deactivates this window while a
        // capture may be running; commit it here so CaptureActive can't stay
        // stuck on after returning to Desktop 1.
        Deactivated += (_, _) =>
        {
            if (_capturingVm != null && _capturingBox != null)
                FinishCapture(_capturingBox, _capturingVm);
        };

        Closed += (_, _) =>
        {
            SaveSettings();
            _studyTimer.Stop();
            _studyDesktopTimer.Stop();
            _hotkey.Dispose();
        };

        LoadSettingsApply();
        _hotkey.Start(SetStatus, OnDesktopChanged);
        if (StudyModeRadio.IsChecked == true)
            EnterStudyMode(announce: false);
        else
            EnterGamingMode(announce: false);

        // Theme combo box setup
        ThemeComboBox.ItemsSource = new[] { "Light", "Dark", "Custom Dark", "Custom Light" };
        string selectedName = ThemeService.Current.Name;
        if (selectedName == "Custom") selectedName = "Custom Dark";
        ThemeComboBox.SelectedItem = selectedName;
        ThemeComboBox.SelectionChanged += ThemeComboBox_SelectionChanged;
        RefreshCustomSwatches();

        // Startup update check (non-blocking)
        Task.Run(async () =>
        {
            try
            {
                var info = await UpdateManager.CheckAsync();
                if (info != null && UpdateManager.IsNewer(UpdateManager.CurrentVersion, info.Version))
                {
                    Dispatcher.Invoke(() =>
                    {
                        ShowToast(ToastKind.Info, "Update available",
                            $"Version {info.Version} is available.",
                            hint: "Click 'Update' to download, or 'Later' to ignore.");
                        UpdatePopupPanel.Visibility = Visibility.Visible;
                        UpdatePopupText.Text = $"Update available: {info.Version}";
                    });
                }
            }
            catch { }
        });

        string watchedText = BlockedApps.KeywordsText;
        Task.Run(async () =>
        {
            await Task.Delay(1500);
            if (_isStudyMode) return; // Study watcher already warned/closed apps on entry
            var detected = GetDetectedSensitiveApps(watchedText);
            var hasAudio = NativeMethods.IsAudioPlaying();
            Dispatcher.Invoke(() =>
            {
                try
                {
                    if (detected.Count > 0)
                        ShowDetectedToast(detected);
                    else if (hasAudio)
                        ShowToast(ToastKind.Audio, "Audio is playing",
                            "Something is making sound — switch to Desktop 2 to hide it.",
                            hint: "Press your key to jump to Desktop 2  ·  hover pauses");
                    else
                        ShowToast(ToastKind.Ready, "easyDesktop ready",
                            "Hook is active. Sensitive apps will be flagged here on launch.",
                            hint: "Press your key anytime to cycle desktops  ·  hover pauses");
                }
                catch (Exception ex)
                {
                    try { System.IO.File.AppendAllText("C:\\tmp\\vds.log", "TOAST EX: " + ex + "\n"); } catch { }
                }
            });
        });
    }

    // Window opens instantly; the GIF loading overlay loops briefly while the
    // app finishes starting up, then fades into the actual contents.
    private DispatcherTimer? _gifAnimationTimer;
    private int _gifFrameIndex;
    private readonly List<(BitmapSource Frame, int DelayMs)> _gifFrames = new();

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        // Fill the screen so the loading GIF always fits edge-to-edge.
        WindowState = WindowState.Maximized;

        var gif = new[]
        {
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "animatedintro.gif"),
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "animatedintro.gif"),
            @"E:\!easyDesktop\animatedintro.gif",
        }.FirstOrDefault(File.Exists);

        if (gif == null)
        {
            LoadingOverlay.Visibility = Visibility.Collapsed;
            return;
        }

        try
        {
            LoadGifFrames(gif);
        }
        catch
        {
            LoadingOverlay.Visibility = Visibility.Collapsed;
            return;
        }

        if (_gifFrames.Count == 0)
        {
            LoadingOverlay.Visibility = Visibility.Collapsed;
            return;
        }

        // Show first frame immediately, then cycle frames at their true encoded
        // delays (WPF Image alone won't animate GIFs) and loop around and around.
        _gifFrameIndex = 0;
        LoadingGif.Source = _gifFrames[0].Frame;
        _gifAnimationTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(_gifFrames[0].DelayMs)
        };
        _gifAnimationTimer.Tick += (_, _) =>
        {
            _gifFrameIndex = (_gifFrameIndex + 1) % _gifFrames.Count;
            LoadingGif.Source = _gifFrames[_gifFrameIndex].Frame;
            _gifAnimationTimer!.Interval = TimeSpan.FromMilliseconds(_gifFrames[_gifFrameIndex].DelayMs);
        };
        _gifAnimationTimer.Start();

        // Loop roughly one full cycle of the GIF, then fade into the app.
        var loopMs = _gifFrames.Sum(f => f.DelayMs);
        var finishMs = Math.Clamp(loopMs, 1000, 8000);
        var finishTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(finishMs) };
        finishTimer.Tick += (_, _) =>
        {
            finishTimer.Stop();
            _gifAnimationTimer?.Stop();
            FadeOutLoading();
        };
        finishTimer.Start();
    }

    private void FadeOutLoading()
    {
        _gifAnimationTimer?.Stop();
        _gifFrames.Clear();

        var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(400))
        {
            FillBehavior = FillBehavior.Stop
        };
        fade.Completed += (_, _) => LoadingOverlay.Visibility = Visibility.Collapsed;
        LoadingOverlay.BeginAnimation(UIElement.OpacityProperty, fade);
    }

    private void LoadGifFrames(string path)
    {
        _gifFrames.Clear();
        using var stream = File.OpenRead(path);
        var decoder = BitmapDecoder.Create(stream,
            BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        foreach (BitmapFrame frame in decoder.Frames)
        {
            // All frames in animatedintro.gif are 30 ms; fall back to 30 if we
            // can't read the encoded delay per frame.
            _gifFrames.Add((frame, 30));
        }
    }

    private void SetStatus(string msg) => StatusText.Text = msg;
    private void OnDesktopChanged(int d)
    {
        DesktopText.Text = "Desktop: " + d + " / " + _hotkey.MaxDesktops;
        // A focused TextBox (e.g. a binding KeyBox) keeps logical focus across
        // desktop switches and used to restart key capture on return, pausing
        // the hook. Drop textbox focus on every switch.
        if (Keyboard.FocusedElement is TextBox) Keyboard.ClearFocus();
    }

    private void ToggleStudyMode()
    {
        if (_isStudyMode) EnterGamingMode(announce: _showToasts);
        else EnterStudyMode(announce: _showToasts);
    }

    private void Mode_Checked(object sender, RoutedEventArgs e)
    {
        if (_hotkey == null || _isApplyingSettings) return; // init / settings-restore fires this too
        if (StudyModeRadio.IsChecked == true) EnterStudyMode();
        else if (GamingModeRadio.IsChecked == true) EnterGamingMode();
    }

    private void EnterGamingMode(bool announce = true)
    {
        _isStudyMode = false;
        GamingModeRadio.IsChecked = true;
        _studyTimer.Stop();
        _studyDesktopTimer.Stop();
        _hotkey.SwitchingEnabled = true;
        BindingsPanel.Visibility = Visibility.Visible;
        ModeDescriptionText.Text = "Gaming — press your key to cycle desktops; games stay hidden on Desktop 2.";
        SetStatus("Gaming mode — switching enabled, press your bound key.");
        if (announce)
            ShowToast(ToastKind.Ready, "Gaming mode",
                "Desktop switching re-enabled — press your key to cycle desktops.",
                hint: "Press your key anytime to cycle desktops  ·  hover pauses");
        SetupGamingDesktops();
        SaveSettings();
    }

    private void EnterStudyMode(bool announce = true)
    {
        _isStudyMode = true;
        StudyModeRadio.IsChecked = true;
        _hotkey.SwitchingEnabled = false;
        BindingsPanel.Visibility = Visibility.Collapsed;
        ModeDescriptionText.Text = "Study — switching locked to Desktop 1; other desktops are deleted, blocked apps are warned about and closed on open.";
        SetStatus("Study mode — locked to Desktop 1. Watching for blocked apps…");
        bool autoClose = AutoCloseStudyBox.IsChecked == true;
        if (announce)
            ShowToast(ToastKind.Info, "Study mode",
                autoClose ? "Locked to Desktop 1 (other desktops will be deleted). Blocked apps will be warned about and closed."
                          : "Locked to Desktop 1 (other desktops will be deleted). Blocked apps will be warned about (warn-only).",
                hint: autoClose ? "You stay on Desktop 1  ·  hover pauses" : "Warn-only in Study  ·  hover pauses");
        EnsureBlankDesktops();
        _studyPrevNames.Clear();
        _studyDesktopEnforced = false;
        _studyTimer.Start();
        _studyDesktopTimer.Start();
        EnforceStudyDesktop();
        _ = RunStudyScanAsync();
        SaveSettings();
    }

    private void RenameBlankDesktop(VirtualDesktops.IVirtualDesktop desktop, string label)
    {
        string target = " ";
        VirtualDesktops.SetName(desktop, target);
        string? readback = VirtualDesktops.GetName(desktop);
        if (readback != target)
        {
            // Windows trims a lone space back to "unnamed"; a zero-width space
            // is stored and renders as blank in the switch popup / Task View.
            target = "\u200B";
            VirtualDesktops.SetName(desktop, target);
            readback = VirtualDesktops.GetName(desktop);
        }
        VirtualDesktops.Log($"rename {label} -> len={target.Length} readbackLen={readback?.Length ?? -1} readback='{(readback ?? "").Replace("\u200B", "[ZWSP]")}'");
    }

    private void SetupGamingDesktops()
    {
        try
        {
            if (!VirtualDesktops.IsAvailable)
            {
                if (!_vdUnavailableWarned) { _vdUnavailableWarned = true; }
                return;
            }
            int count = VirtualDesktops.Count;
            if (count < 1) return;
            if (count < 2)
            {
                VirtualDesktops.CreateDesktop();
                count = VirtualDesktops.Count;
                VirtualDesktops.Log($"gaming setup created desktop, count now={count}");
            }
            var all = VirtualDesktops.GetAll();
            if (all.Count == 0) return;
            // Always blank-name every desktop so the switch popup shows nothing.
            foreach (var d in all) RenameBlankDesktop(d, "desktop");

            // Never switch desktops from the toggle: the user switches with their own key.
            int cur = VirtualDesktops.CurrentIndex();
            if (cur >= 0) _hotkey.SetDesktop(cur + 1);
        }
        catch (Exception ex)
        {
            VirtualDesktops.Log($"SetupGamingDesktops failed: {ex.Message}");
        }
    }

    private void EnsureBlankDesktops()
    {
        try
        {
            if (!VirtualDesktops.IsAvailable) return;
            var all = VirtualDesktops.GetAll();
            if (all.Count == 0) return;
            // No matter what, every desktop is named a single space so the switch popup shows nothing.
            foreach (var d in all) RenameBlankDesktop(d, "desktop");
            VirtualDesktops.Log($"blank names set for {all.Count} desktop(s)");
        }
        catch (Exception ex)
        {
            VirtualDesktops.Log($"EnsureBlankDesktops failed: {ex.Message}");
        }
    }

    private void EnforceStudyDesktop()
    {
        if (!_isStudyMode) return;
        try
        {
            if (!VirtualDesktops.IsAvailable)
            {
                if (!_vdUnavailableWarned)
                {
                    _vdUnavailableWarned = true;
                    VirtualDesktops.Log("study enforcement unavailable (COM not present)");
                    ShowToast(ToastKind.Warning, "Desktop lock unavailable",
                        "This Windows build doesn't expose desktop management, so other desktops can't be auto-deleted. Stay on Desktop 1 manually.",
                        hint: "Stay on Desktop 1 manually  ·  hover pauses");
                }
                _studyDesktopTimer.Stop();
                return;
            }

            var all = VirtualDesktops.GetAll();
            if (all.Count == 0) return;
            EnsureBlankDesktops();
            var first = all[0];
            Guid? curId = VirtualDesktops.CurrentId();
            bool forced = false, removed = false;

            if (curId != null && curId.Value != first.GetId())
            {
                VirtualDesktops.SwitchTo(first);
                forced = true;
                VirtualDesktops.Log("study enforcement: forced back to desktop 1");
            }

            all = VirtualDesktops.GetAll();
            for (int i = all.Count - 1; i >= 1; i--)
            {
                VirtualDesktops.Remove(all[i], all[0]);
                removed = true;
            }

            int afterCount = VirtualDesktops.Count;
            int afterCur = VirtualDesktops.CurrentIndex();
            if (afterCur >= 0) _hotkey.SetDesktop(afterCur + 1);

            if ((forced || removed) && !_studyDesktopEnforced)
            {
                _studyDesktopEnforced = true;
                VirtualDesktops.Log($"study enforcement done forced={forced} removed={removed} countNow={afterCount}");
                ShowToast(ToastKind.Warning, "Study mode",
                    "Back on Desktop 1 — other desktops deleted.",
                    hint: "You stay on Desktop 1 in Study mode  ·  hover pauses");
            }
            if (afterCount == 1 && afterCur == 0)
                _studyDesktopEnforced = false;
        }
        catch (Exception ex)
        {
            VirtualDesktops.Log($"EnforceStudyDesktop failed: {ex.Message}");
        }
    }

    private bool LoadSettingsApply()
    {
        var s = SettingsStore.Load();
        if (s == null) return false;
        _loadingSettings = true;
        _isApplyingSettings = true;
        try
        {
            foreach (var b in s.Bindings)
            {
                AddBinding(new BindingViewModel
                {
                    Enabled = b.Enabled,
                    Ctrl = b.Ctrl,
                    Alt = b.Alt,
                    Shift = b.Shift,
                    Win = b.Win,
                    Suppress = b.Suppress,
                    KeyDisplay = b.KeyDisplay,
                    Vk = b.Vk,
                    VkSequence = b.VkSequence is { Count: > 0 } ? b.VkSequence
                        : b.Vk != 0 ? new List<uint> { b.Vk } : new List<uint>(),
                    ToggleStudy = b.ToggleStudy,
                });
            }
            // Legacy default was 3; the default is now 2, so migrate a saved 3.
            int maxDesktops = s.MaxDesktops == 3 ? 2 : s.MaxDesktops;
            if (maxDesktops >= 1)
            {
                MaxDesktopsBox.Text = maxDesktops.ToString();
                _hotkey.MaxDesktops = maxDesktops;
            }
            WarnOnSwitchBox.IsChecked = s.WarnOnSwitch;
            SoundOnNotifyBox.IsChecked = s.SoundOnNotify;
            AutoCloseStudyBox.IsChecked = s.AutoCloseStudy;
            _showToasts = s.ShowToasts;
            ShowToastsBox.IsChecked = s.ShowToasts;
            _settingsOpen = s.SettingsOpen;
            SettingsPanel.Visibility = _settingsOpen ? Visibility.Visible : Visibility.Collapsed;
            SettingsToggleBtn.Content = _settingsOpen ? "⚙ Settings ▾" : "⚙ Settings ▸";
            _themesOpen = s.ThemesOpen;
            ThemesPanel.Visibility = _themesOpen ? Visibility.Visible : Visibility.Collapsed;
            ThemesToggleBtn.Content = _themesOpen ? "🎨 Themes ▾" : "🎨 Themes ▸";
            if (_themesOpen) PopulateColourList();
            if (s.StudyMode) StudyModeRadio.IsChecked = true;
            else GamingModeRadio.IsChecked = true;
        }
        catch { }
        finally
        {
            _loadingSettings = false;
            _isApplyingSettings = false;
        }
        return s.StudyMode;
    }

    private void SaveSettings()
    {
        if (_loadingSettings || _hotkey == null) return;
        try
        {
            var s = new AppSettings
            {
                Bindings = _bindings.Select(b => new BindingSettings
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
                MaxDesktops = _hotkey.MaxDesktops,
                WarnOnSwitch = WarnOnSwitchBox.IsChecked == true,
                SoundOnNotify = SoundOnNotifyBox.IsChecked == true,
                AutoCloseStudy = AutoCloseStudyBox.IsChecked == true,
                ShowToasts = ShowToastsBox.IsChecked == true,
                StudyMode = _isStudyMode,
                SettingsOpen = _settingsOpen,
                ThemesOpen = _themesOpen,
            };
            SettingsStore.Save(s);
        }
        catch { }
    }

    private void SettingsChanged(object sender, RoutedEventArgs e) => SaveSettings();

    // ShowToastsBox needs its own handler: SaveSettings() only persisted the
    // checkbox to settings.json but never updated the _showToasts field that
    // ShowToast() gates on, so unchecking had no effect until the next launch.
    // Sync the field immediately, and dismiss any already-visible toasts.
    private void ShowToastsBox_Changed(object sender, RoutedEventArgs e)
    {
        _showToasts = ShowToastsBox.IsChecked == true;
        if (!_showToasts)
        {
            foreach (var t in _toasts.ToList())
            {
                _toasts.Remove(t);
                t.Dismiss();
            }
        }
        SaveSettings();
    }

    private void SettingsToggleBtn_Click(object sender, RoutedEventArgs e)
    {
        _settingsOpen = !_settingsOpen;
        SettingsPanel.Visibility = _settingsOpen ? Visibility.Visible : Visibility.Collapsed;
        SettingsToggleBtn.Content = _settingsOpen ? "⚙ Settings ▾" : "⚙ Settings ▸";
        SaveSettings();
    }

    private void ThemesToggleBtn_Click(object sender, RoutedEventArgs e)
    {
        _themesOpen = !_themesOpen;
        ThemesPanel.Visibility = _themesOpen ? Visibility.Visible : Visibility.Collapsed;
        ThemesToggleBtn.Content = _themesOpen ? "🎨 Themes ▾" : "🎨 Themes ▸";
        if (_themesOpen) PopulateColourList();
    }

    private void Binding_PropertyChanged(object? sender, PropertyChangedEventArgs e) => SaveSettings();

    private void AddBinding(BindingViewModel vm)
    {
        vm.PropertyChanged += Binding_PropertyChanged;
        _bindings.Add(vm);
    }

    private async Task RunStudyScanAsync()
    {
        if (_studyScanRunning || !_isStudyMode) return;
        _studyScanRunning = true;
        try
        {
            string watched = BlockedApps.KeywordsText + ", " + BlockedApps.WebsiteKeywordsText;
            bool autoClose = AutoCloseStudyBox.IsChecked == true;
            var detected = await Task.Run(() => GetDetectedAppsDetailed(watched));

            var currentNames = detected.Select(d => d.ProcessName.ToLowerInvariant())
                                       .Where(n => n.Length > 0).ToHashSet(StringComparer.OrdinalIgnoreCase);
            bool isNewOpen = currentNames.Any(n => !_studyPrevNames.Contains(n));
            bool cleared = detected.Count == 0;
            _studyPrevNames.Clear();
            _studyPrevNames.UnionWith(currentNames);
            if (cleared) return;

            var now = DateTime.UtcNow;
            bool throttled = detectionsAllThrottled(detected, now);
            if (isNewOpen && !throttled)
            {
                foreach (var n in currentNames) _studyToastAt[n] = now;
                string apps = $"{detected.Count} watched app{(detected.Count == 1 ? "" : "s")}";
                string body = autoClose
                    ? $"{apps} detected in Study mode — closing {(detected.Count == 1 ? "it" : "them")} so you can focus."
                    : $"{apps} detected in Study mode — close {(detected.Count == 1 ? "it" : "them")} to stay focused.";
                ShowDetectedToast(detected.Select(d => d.Label).ToList(),
                    title: autoClose ? "Blocked app in Study mode" : "Sensitive app in Study mode",
                    body: body,
                    hint: autoClose ? "Closing them to keep you focused  ·  hover pauses"
                                    : "Close them to stay focused on Desktop 1  ·  hover pauses");
                if (SoundOnNotifyBox.IsChecked == true)
                    System.Media.SystemSounds.Exclamation.Play();
            }

            if (autoClose)
            {
                // Browser *website* matches (title-based, not process-based):
                // close ONLY the matching tab, never the browser process.
                var siteHits = detected.Where(d => !d.ProcessMatch && IsBrowserProcess(d.ProcessName.ToLowerInvariant()))
                                       .Select(d => d.Pid).Distinct()
                                       .Where(pid => pid != Environment.ProcessId).ToList();
                if (siteHits.Count > 0)
                {
                    await Task.Run(() =>
                    {
                        foreach (int pid in siteHits)
                        {
                            try { CloseMatchingBrowserTabs(pid, BlockedApps.WebsiteKeywords); }
                            catch (Exception ex)
                            {
                                try { System.IO.File.AppendAllText("C:\\tmp\\vds.log", $"STUDY TAB CLOSE pid={pid}: {ex.Message}\n"); } catch { }
                            }
                        }
                    });
                }

                // Real blocked *apps* (non-browser): close the process as before.
                // Browsers are excluded here too -- a browser is never process-closed
                // from Study mode, even if its window title matched a keyword.
                var pids = detected.Where(d => d.AutoCloseEligible && d.ProcessMatch && !IsBrowserProcess(d.ProcessName.ToLowerInvariant()))
                                   .Select(d => d.Pid).Distinct()
                                   .Where(pid => pid != Environment.ProcessId).ToList();
                if (pids.Count > 0) await Task.Run(() => CloseProcesses(pids));
            }

            bool detectionsAllThrottled(List<DetectedApp> list, DateTime at) =>
                list.Select(d => d.ProcessName.ToLowerInvariant()).Where(n => n.Length > 0).All(n =>
                    _studyToastAt.TryGetValue(n, out var t) && at - t < TimeSpan.FromSeconds(30));
        }
        catch (Exception ex)
        {
            try { System.IO.File.AppendAllText("C:\\tmp\\vds.log", "STUDY EX: " + ex + "\n"); } catch { }
        }
        finally
        {
            _studyScanRunning = false;
        }
    }

    private void AddBtn_Click(object sender, RoutedEventArgs e)
    {
        AddBinding(new BindingViewModel());
        SaveSettings();
        UpdateButtons();
    }

    private void RemoveBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is BindingViewModel vm)
        {
            vm.PropertyChanged -= Binding_PropertyChanged;
            _bindings.Remove(vm);
            SaveSettings();
            UpdateButtons();
        }
    }

    private void ResetBtn_Click(object sender, RoutedEventArgs e)
    {
        _hotkey.Reset();
    }

    private void ExitBtn_Click(object sender, RoutedEventArgs e)
    {
        _hotkey.Dispose();
        Application.Current.Shutdown();
    }

    private void MaxDesktopsBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_hotkey == null) return;
        if (int.TryParse(MaxDesktopsBox.Text, out int n) && n >= 1)
        {
            _hotkey.MaxDesktops = n;
            DesktopText.Text = "Desktop: " + _hotkey.CurrentDesktop + " / " + n;
            SaveSettings();
        }
    }
    private static string FormatVkName(uint vk) =>
        KeyInterop.KeyFromVirtualKey((int)vk).ToString();

    private static void ApplySequence(BindingViewModel vm, List<uint> seq, List<string> names)
    {
        vm.VkSequence = new List<uint>(seq);
        vm.Vk = seq.Count > 0 ? seq[0] : 0;
        vm.KeyDisplay = names.Count > 0 ? string.Join(" → ", names) : "(none)";
    }

    private void FinishCapture(TextBox tb, BindingViewModel vm)
    {
        if (_captureSeq.Count == 0)
            ApplySequence(vm, _captureOriginalSeq, _captureOriginalNames);
        else
            ApplySequence(vm, _captureSeq, _captureNames);
        tb.Text = vm.KeyDisplay;
        _capturingVm = null;
        _capturingBox = null;
        _hotkey.CaptureActive = false;
        SaveSettings();
        Keyboard.ClearFocus();
    }

    private void RowKeyBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        e.Handled = true;
        if (sender is not TextBox tb || tb.Tag is not BindingViewModel vm) return;
        if (_capturingVm != vm) InitCapture(tb, vm);

        if (e.Key == Key.Enter || e.Key == Key.Escape)
        {
            FinishCapture(tb, vm);
            return;
        }
        if (e.Key == Key.System) return;
        if (_capturingVm != vm) return;

        if (e.Key == Key.Back)
        {
            if (_captureSeq.Count > 0)
            {
                _captureSeq.RemoveAt(_captureSeq.Count - 1);
                _captureNames.RemoveAt(_captureNames.Count - 1);
                ApplySequence(vm, _captureSeq, _captureNames);
                tb.Text = _captureNames.Count > 0
                    ? string.Join(" → ", _captureNames) + " …"
                    : "(press keys… Enter/Esc when done)";
            }
            return;
        }

        uint vk = (uint)KeyInterop.VirtualKeyFromKey(e.Key);
        if (vk == 0) return;
        if (vk == NativeMethods.VK_LCONTROL || vk == NativeMethods.VK_RCONTROL ||
            vk == NativeMethods.VK_LMENU || vk == NativeMethods.VK_RMENU ||
            vk == NativeMethods.VK_LSHIFT || vk == NativeMethods.VK_RSHIFT ||
            vk == NativeMethods.VK_LWIN || vk == NativeMethods.VK_RWIN)
            return;

        _captureSeq.Add(vk);
        _captureNames.Add(FormatVkName(vk));
        ApplySequence(vm, _captureSeq, _captureNames);
        tb.Text = string.Join(" → ", _captureNames) + " …";
    }

    private void RowKeyBox_GotFocus(object sender, RoutedEventArgs e)
    {
        // Do NOT start capture on focus alone: this box keeps logical focus
        // while the window is on another virtual desktop, so GotFocus fires
        // again on return to Desktop 1 — that left CaptureActive stuck on
        // and made switching impossible. Capture starts only on an actual
        // mouse click (PreviewMouseDown) or keypress (PreviewKeyDown).
        if (sender is not TextBox tb || tb.Tag is not BindingViewModel vm) return;
        if (_capturingVm != vm && (string.IsNullOrWhiteSpace(tb.Text) || tb.Text.Contains("…")))
            tb.Text = vm.KeyDisplay;
    }

    private void RowKeyBox_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not TextBox tb || tb.Tag is not BindingViewModel vm) return;
        if (_capturingVm != vm) InitCapture(tb, vm);
    }

    private void InitCapture(TextBox tb, BindingViewModel vm)
    {
        _capturingVm = vm;
        _capturingBox = tb;
        _captureOriginalSeq.Clear();
        _captureOriginalNames.Clear();
        var seq = vm.VkSequence is { Count: > 0 } ? vm.VkSequence
            : vm.Vk != 0 ? new List<uint> { vm.Vk } : new List<uint>();
        _captureOriginalSeq.AddRange(seq);
        foreach (uint v in seq) _captureOriginalNames.Add(FormatVkName(v));
        _captureSeq.Clear(); _captureSeq.AddRange(seq);
        _captureNames.Clear(); _captureNames.AddRange(_captureOriginalNames);
        _hotkey.CaptureActive = true;
        tb.Text = _captureNames.Count > 0
            ? string.Join(" → ", _captureNames) + " …"
            : "(press keys… Enter/Esc when done)";
    }

    private void RowKeyBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is not TextBox tb || tb.Tag is not BindingViewModel vm) return;
        if (_capturingVm == vm)
        {
            // Clicked/tabbed away mid-capture: same commit rules as Enter/Esc.
            if (_captureSeq.Count == 0)
                ApplySequence(vm, _captureOriginalSeq, _captureOriginalNames);
            else
                ApplySequence(vm, _captureSeq, _captureNames);
            tb.Text = vm.KeyDisplay;
            _capturingVm = null;
            _capturingBox = null;
            _hotkey.CaptureActive = false;
            SaveSettings();
        }
        else if (string.IsNullOrWhiteSpace(tb.Text) || tb.Text.Contains("…"))
        {
            tb.Text = vm.KeyDisplay;
        }
    }

    // Browsers are closed on a window-title (e.g. blocked site) match in Study mode:
    // the site only exists inside the browser, so closing the browser tab is preferred over closing the entire browser.
    private static bool IsBrowserProcess(string nameLower) =>
        nameLower is "chrome" or "msedge" or "firefox" or "brave" or "opera" or "opera_gx"
            or "arc" or "vivaldi" or "safari" or "waterfox" or "librewolf"
        || nameLower.StartsWith("chrome") || nameLower.StartsWith("msedge")
        || nameLower.StartsWith("firefox") || nameLower.StartsWith("brave");

    // Close ONLY the tabs whose title matches a blocked website keyword.
    // The browser process itself is NEVER closed (other tabs may be study material).
    // Strategy: for every top-level window of the browser PID, walk its UI
    // Automation tab strip; for each tab whose title matches, select it
    // (bring that exact tab to the front), then send Ctrl+W. If that tab is
    // the window's ONLY tab, Ctrl+W would close the window too -- so first
    // open a blank tab (Ctrl+T, about:blank) and switch back, guaranteeing
    // the window/browser survives. If UIA cannot find the tab (e.g. window
    // on another desktop), fall back to the window title: if the *active*
    // tab title matches, Ctrl+W there is safe (same only-tab guard applies).
    // If neither matches, do nothing this tick -- the 2s scan retries.
    private static void CloseMatchingBrowserTabs(int pid, string[] websiteKeywords)
    {
        var kws = websiteKeywords.Select(k => k.ToLowerInvariant()).Where(k => k.Length > 0).ToArray();
        if (kws.Length == 0) return;

        bool TitleMatches(string title)
        {
            if (string.IsNullOrWhiteSpace(title)) return false;
            string t = title.ToLowerInvariant();
            // Strip punctuation/spaces so "watchdocumentaries.com", "WatchDocumentaries"
            // and "Watch Documentaries" all match the same keyword.
            string squashed = new string(t.Where(char.IsLetterOrDigit).ToArray());
            return kws.Any(kw =>
            {
                string k = kw.ToLowerInvariant();
                if (t.Contains(k)) return true;
                string kSquashed = new string(k.Where(char.IsLetterOrDigit).ToArray());
                return kSquashed.Length > 0 && squashed.Contains(kSquashed);
            });
        }

        void Foreground(IntPtr h) {
            if (NativeMethods.IsIconic(h)) NativeMethods.ShowWindow(h, 9 /*SW_RESTORE*/);
            NativeMethods.SetForegroundWindow(h);
            Thread.Sleep(120);
        }

        // Close the ACTIVE tab of an already-foregrounded window, protecting
        // the window: if it's the only tab, spawn a blank one first.
        void CloseActiveTabSafely(bool isOnlyTab) {
            if (isOnlyTab) {
                SendKeys(NativeMethods.VK_LCONTROL, (byte)'T'); // new tab
                Thread.Sleep(150);
                SendKeys(NativeMethods.VK_LCONTROL, (byte)'1'); // back to first (blocked) tab
                Thread.Sleep(120);
            }
            SendCloseTabKeys();
            Thread.Sleep(120);
        }

        NativeMethods.EnumWindows((hWnd, _) =>
        {
            try
            {
                if (!NativeMethods.IsWindowVisible(hWnd)) return true;
                NativeMethods.GetWindowThreadProcessId(hWnd, out uint wpid);
                if ((int)wpid != pid) return true;

                // 1) UIA: enumerate the tab strip of this window.
                bool handledViaUia = false;
                try
                {
                    var root = System.Windows.Automation.AutomationElement.FromHandle(hWnd);
                    var tabItems = root.FindAll(System.Windows.Automation.TreeScope.Descendants,
                        new System.Windows.Automation.PropertyCondition(
                            System.Windows.Automation.AutomationElement.ControlTypeProperty,
                            System.Windows.Automation.ControlType.TabItem));
                    int totalTabs = tabItems.Count;
                    // Snapshot names first -- closing a tab invalidates the collection.
                    var tabs = new System.Collections.Generic.List<System.Windows.Automation.AutomationElement>();
                    foreach (System.Windows.Automation.AutomationElement t in tabItems) tabs.Add(t);
                    int matched = tabs.Count(t => TitleMatches(t.Current.Name ?? ""));
                    if (matched > 0) handledViaUia = true;
                    int remaining = totalTabs;
                    foreach (var tab in tabs)
                    {
                        string name = tab.Current.Name ?? "";
                        if (!TitleMatches(name)) continue;
                        try { tab.SetFocus(); } catch { }
                        Foreground(hWnd);
                        CloseActiveTabSafely(remaining <= 1);
                        remaining--;
                    }
                }
                catch { /* UIA unavailable for this browser/window -- fall through */ }

                // 2) Fallback: window title shows the ACTIVE tab. Only close if it matches.
                //    Tab count unknown here, so always protect the window with a spare tab.
                if (!handledViaUia)
                {
                    var sb = new System.Text.StringBuilder(512);
                    NativeMethods.GetWindowText(hWnd, sb, 512);
                    if (TitleMatches(sb.ToString()))
                    {
                        Foreground(hWnd);
                        CloseActiveTabSafely(isOnlyTab: true);
                    }
                }
            }
            catch { }
            return true;
        }, IntPtr.Zero);
    }

    // Ctrl+W -- closes the active tab in Chrome/Edge/Firefox/Brave/Opera etc.
    private static bool SendCloseTabKeys() => SendKeys(NativeMethods.VK_LCONTROL, (byte)'W');

    // Send a Ctrl+<key> chord via SendInput.
    private static bool SendKeys(byte modifierVk, byte keyVk)
    {
        try
        {
            var inputs = new System.Collections.Generic.List<NativeMethods.INPUT>();

            inputs.Add(new NativeMethods.INPUT
            {
                type = NativeMethods.INPUT_KEYBOARD,
                u = new NativeMethods.INPUT_UNION
                {
                    ki = new NativeMethods.KEYBDINPUT { wVk = modifierVk, dwFlags = 0 }
                }
            });
            inputs.Add(new NativeMethods.INPUT
            {
                type = NativeMethods.INPUT_KEYBOARD,
                u = new NativeMethods.INPUT_UNION
                {
                    ki = new NativeMethods.KEYBDINPUT { wVk = keyVk, dwFlags = 0 }
                }
            });
            inputs.Add(new NativeMethods.INPUT
            {
                type = NativeMethods.INPUT_KEYBOARD,
                u = new NativeMethods.INPUT_UNION
                {
                    ki = new NativeMethods.KEYBDINPUT { wVk = keyVk, dwFlags = NativeMethods.KEYEVENTF_KEYUP }
                }
            });
            inputs.Add(new NativeMethods.INPUT
            {
                type = NativeMethods.INPUT_KEYBOARD,
                u = new NativeMethods.INPUT_UNION
                {
                    ki = new NativeMethods.KEYBDINPUT { wVk = modifierVk, dwFlags = NativeMethods.KEYEVENTF_KEYUP }
                }
            });

            return NativeMethods.SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf<NativeMethods.INPUT>()) > 0;
        }
        catch
        {
            return false;
        }
    }

    // Non-browser processes only. Browsers must never reach this (see CloseMatchingBrowserTabs).
    private static void CloseProcesses(List<int> pids)
    {
        foreach (int pid in pids)
        {
            try
            {
                using var p = Process.GetProcessById(pid);
                if (p.HasExited) continue;
                if (IsBrowserProcess(p.ProcessName.ToLowerInvariant())) continue; // hard guard: never kill a browser
                bool asked = false;
                try { asked = p.CloseMainWindow(); } catch { }
                if (asked)
                {
                    try { p.WaitForExit(1500); } catch { }
                }
                if (!p.HasExited)
                {
                    p.Kill();
                    try { p.WaitForExit(1500); } catch { }
                }
            }
            catch (ArgumentException) { }
            catch (Exception ex)
            {
                try { System.IO.File.AppendAllText("C:\\tmp\\vds.log", $"STUDY CLOSE pid={pid}: {ex.Message}\n"); } catch { }
            }
        }
    }

    // Keyword match for process names. Exact / prefix / (long keywords only) substring, so
    // short keywords like "cod" or "gta" don't match unrelated names (e.g. MedalEn**cod**er, Code).
    private static bool ProcessNameMatches(string nameLower, string kw)
    {
        if (nameLower == kw) return true;
        if (nameLower.StartsWith(kw, StringComparison.Ordinal) &&
            (kw.Length >= 4 || nameLower.Length == kw.Length || !char.IsLetter(nameLower[kw.Length])))
            return true; // steamwebhelper, VALORANT-Win64-Shipping, GTA5
        if (kw.Length >= 5 && nameLower.Contains(kw)) return true; // ms-teams ~= teams
        return false;
    }

    private List<DetectedApp> GetDetectedAppsDetailed(string watchedText)
    {
        var keywords = watchedText
            .Split(new[] { ',', ';', ' ', '\t', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(s => s.Trim().ToLowerInvariant())
            .Where(s => s.Length > 0)
            .Distinct()
            .ToList();

        var detected = new List<DetectedApp>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int selfPid = Environment.ProcessId;

        foreach (var p in Process.GetProcesses())
        {
            try
            {
                int pid = p.Id;
                if (pid == selfPid) { p.Dispose(); continue; }
                var nameLower = p.ProcessName.ToLowerInvariant();
                if (keywords.Any(kw => ProcessNameMatches(nameLower, kw)))
                {
                    var label = "Process: " + p.ProcessName;
                    if (seen.Add(label)) detected.Add(new DetectedApp(pid, p.ProcessName, label, ProcessMatch: true, AutoCloseEligible: true));
                }
                p.Dispose();
            }
            catch { }
        }

        var titlePatterns = keywords
            .Select(kw => new Regex(@"\b" + Regex.Escape(kw) + @"\b", RegexOptions.IgnoreCase))
            .ToList();

        NativeMethods.EnumWindows((hWnd, _) =>
        {
            try
            {
                if (!NativeMethods.IsWindowVisible(hWnd)) return true;
                var sb = new System.Text.StringBuilder(512);
                NativeMethods.GetWindowText(hWnd, sb, 512);
                var title = sb.ToString();
                if (string.IsNullOrWhiteSpace(title)) return true;
                if (!titlePatterns.Any(rx => rx.IsMatch(title))) return true;

                uint pid;
                NativeMethods.GetWindowThreadProcessId(hWnd, out pid);
                if ((int)pid == selfPid) return true;
                string pname = "";
                try { pname = Process.GetProcessById((int)pid).ProcessName; } catch { }
                var label = "Window: " + pname + " — " + title;
                // Browsers: title matches are handled tab-only (see CloseMatchingBrowserTabs),
                // so they are deliberately NOT AutoCloseEligible -- nothing may process-close them.
                if (seen.Add(label)) detected.Add(new DetectedApp((int)pid, pname, label, ProcessMatch: false, AutoCloseEligible: false));
            }
            catch { }
            return true;
        }, IntPtr.Zero);

        return detected;
    }

    private List<string> GetDetectedSensitiveApps(string watchedText) =>
        GetDetectedAppsDetailed(watchedText).Select(d => d.Label).ToList();

    private readonly List<ToastWindow> _toasts = new List<ToastWindow>();

    private void ShowDetectedToast(List<string> detected, string? title = null, string? body = null, string? hint = null)
    {
        static string Clean(string s) =>
            s.StartsWith("Process: ", StringComparison.Ordinal) ? s["Process: ".Length..]
            : s.StartsWith("Window: ", StringComparison.Ordinal) ? s["Window: ".Length..]
            : s;

        var items = detected.Take(5).Select(Clean).ToList();
        if (detected.Count > 5) items.Add($"+{detected.Count - 5} more");
        ShowToast(ToastKind.Warning,
            title ?? "Sensitive apps open",
            body ?? $"{detected.Count} watched app{(detected.Count == 1 ? "" : "s")} detected — move them to Desktop 2 before hiding.",
            items, badgeCount: detected.Count,
            hint: hint ?? (body == null ? "Move these to Desktop 2 before you hide  ·  hover pauses" : "Hover pauses  ·  click × to dismiss"));
    }

    private void ShowToast(ToastKind kind, string title, string body, List<string>? details = null, int? badgeCount = null, string? hint = null, bool forceShow = false)
    {
        // Gate on the checkbox itself as the source of truth (the synced field
        // alone was stale for the whole session after an in-session toggle).
        if (!forceShow && (!_showToasts || ShowToastsBox.IsChecked != true)) return;
        try
        {
            // Replace same-kind toasts. Remove from the list BEFORE dismissing:
            // Dismiss() only starts the fade-out (~190ms); the toast leaves the
            // list on Closed, so counting on that removal spins forever (the
            // old 4th-toast freeze).
            foreach (var old in _toasts.Where(t => t.Kind == kind).ToList())
            {
                _toasts.Remove(old);
                old.Dismiss();
            }

            var toast = new ToastWindow(kind, title, body, details, hint: hint, badgeCount: badgeCount);
            toast.Dismissed += t =>
            {
                try { _toasts.Remove(t); RepositionToasts(); } catch { }
            };
            _toasts.Add(toast);
            toast.Show();
            toast.UpdateLayout();
            RepositionToasts();

            // Evict oldest beyond the cap of 3, again removing synchronously first.
            var victims = _toasts.Take(Math.Max(0, _toasts.Count - 3)).ToList();
            foreach (var v in victims)
            {
                _toastsRemove(v);
                v.Dismiss();
            }
            if (victims.Count > 0) RepositionToasts();
        }
        catch (Exception ex)
        {
            try { System.IO.File.AppendAllText("C:\\tmp\\vds.log", "SHOWTOAST EX: " + ex + "\n"); } catch { }
        }
    }

    private void _toastsRemove(ToastWindow v)
    {
        _toasts.Remove(v);
        v.Dismiss();
    }

    private void RepositionToasts()
    {
        try
        {
            var area = SystemParameters.WorkArea;
            double bottom = area.Bottom - 12;
            // Newest toast sits at the bottom-right corner; older ones stack above it.
            var snapshot = _toasts.ToList();
            for (int i = snapshot.Count - 1; i >= 0; i--)
            {
                var t = snapshot[i];
                t.Left = area.Right - t.Width - 12;
                t.Top = bottom - t.ActualHeight;
                bottom -= t.ActualHeight + 10;
            }
        }
        catch (Exception ex)
        {
            try { System.IO.File.AppendAllText("C:\\tmp\\vds.log", "REPOSITION EX: " + ex + "\n"); } catch { }
        }
    }

    private void ScanNowBtn_Click(object sender, RoutedEventArgs e)
    {
        var d = GetDetectedSensitiveApps(BlockedApps.KeywordsText);
        if (d.Count == 0)
        {
            ScanResultText.Text = "None detected.";
            ShowToast(ToastKind.Ready, "Nothing detected",
                "No watched apps are open right now — safe to hide.",
                hint: _isStudyMode ? "Nothing blocked right now  ·  hover pauses"
                                  : "Safe to hide  ·  press your key anytime");
        }
        else
        {
            ScanResultText.Text = d.Count + " detected";
            if (_isStudyMode)
                ShowDetectedToast(d, title: "Sensitive app in Study mode",
                    body: $"{d.Count} watched app{(d.Count == 1 ? "" : "s")} detected — Study mode blocks {(d.Count == 1 ? "it" : "them")} on the next scan (or close manually now).",
                    hint: "Study mode blocks them on the next scan  ·  hover pauses");
            else
                ShowDetectedToast(d);
        }
    }

    private void UpdateButtons()
    {
    }

    private void ThemeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ThemeComboBox?.SelectedItem is string selected && ThemeService.Current.Name != selected)
        {
            ThemeService.Current = ThemeService.Load(selected);
            ThemeService.Apply(ThemeService.Current);
            var s = SettingsStore.Load() ?? new AppSettings();
            s.Theme = selected;
            SettingsStore.Save(s);
            RefreshCustomSwatches();
        }
    }
    private async void CheckUpdateBtn_Click(object sender, RoutedEventArgs e)
    {
        var info = await UpdateManager.CheckAsync();
        if (info != null && UpdateManager.IsNewer(UpdateManager.CurrentVersion, info.Version))
        {
            ShowToast(ToastKind.Info, "Update available",
                $"Version {info.Version} is available.\nReleased: {DateTime.UtcNow:yyyy-MM-dd}",
                hint: "Click 'Update' to download, or 'Later' to ignore.");
            UpdateStatusText.Text = $"Update available: {info.Version}";
            UpdatePopupPanel.Visibility = Visibility.Visible;
            UpdatePopupText.Text = $"Update available: {info.Version}";
        }
        else if (info != null)
        {
            UpdateStatusText.Text = $"Already on latest version {info.Version}";
            UpdatePopupPanel.Visibility = Visibility.Collapsed;
        }
        else
        {
            UpdateStatusText.Text = "Could not check for updates.";
            UpdatePopupPanel.Visibility = Visibility.Collapsed;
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

    private void RefreshCustomSwatches()
    {
        var t = ThemeService.Current;
        CustomAccentSwatch.Background = new System.Windows.Media.SolidColorBrush(t.Accent);
        CustomAccentHex.Text = $"#{t.Accent.R:X2}{t.Accent.G:X2}{t.Accent.B:X2}";
        CustomPanelSwatch.Background = new System.Windows.Media.SolidColorBrush(t.PanelBackground);
        CustomPanelHex.Text = $"#{t.PanelBackground.R:X2}{t.PanelBackground.G:X2}{t.PanelBackground.B:X2}";
        CustomToastSwatch.Background = new System.Windows.Media.SolidColorBrush(t.CardGradTop);
        CustomToastHex.Text = $"#{t.CardGradTop.R:X2}{t.CardGradTop.G:X2}{t.CardGradTop.B:X2}";
        CustomModeToggleCheckedSwatch.Background = new System.Windows.Media.SolidColorBrush(t.ModeToggleCheckedBackground);
        CustomModeToggleCheckedHex.Text = $"#{t.ModeToggleCheckedBackground.R:X2}{t.ModeToggleCheckedBackground.G:X2}{t.ModeToggleCheckedBackground.B:X2}";
        CustomModeToggleHoverSwatch.Background = new System.Windows.Media.SolidColorBrush(t.ModeToggleHoverBackground);
        CustomModeToggleHoverHex.Text = $"#{t.ModeToggleHoverBackground.R:X2}{t.ModeToggleHoverBackground.G:X2}{t.ModeToggleHoverBackground.B:X2}";
    }

    private ThemeDefinition GetOrCreateCustom()
    {
        // Clone the current theme (whatever it is: Dark, Light, CustomDark, CustomLight)
        return ThemeService.Clone(ThemeService.Current);
    }

    private void ApplyCustomPart(Action<ThemeDefinition> mutate, bool persist = true)
    {
        // Clone the current theme as Custom, mutate, apply live, and save.
        var custom = GetOrCreateCustom();
        mutate(custom);
        custom.Name = ResolveCustomName();
        ThemeService.Current = custom;
        ThemeService.Apply(custom);
        if (persist)
        {
            ThemeService.SaveCustom(custom);
            var s = SettingsStore.Load() ?? new AppSettings();
            s.Theme = custom.Name;
            SettingsStore.Save(s);
        }
        RefreshCustomSwatches();
        // Sync the combo to show the custom variant currently in use
        ThemeComboBox.SelectedItem = custom.Name switch
        {
            "Custom Dark" => "Custom Dark",
            "Custom Light" => "Custom Light",
            _ => "Custom Dark",
        };
    }

    private string ResolveCustomName()
    {
        // If a custom variant is already selected in the combo, reuse that name.
        if (ThemeComboBox?.SelectedItem is string s)
        {
            if (s == "Custom Dark") return "Custom Dark";
            if (s == "Custom Light") return "Custom Light";
        }
        // Otherwise derive the name from the current theme's base (Dark vs Light).
        return ThemeService.Current.Name == "Light" ? "Custom Light" : "Custom Dark";
    }

    private void PickAndApplySwatch(Func<System.Windows.Media.Color> getCurrent, Action<ThemeDefinition, System.Windows.Media.Color> set)
    {
        var cur = getCurrent();
        using var dlg = new System.Windows.Forms.ColorDialog { Color = System.Drawing.Color.FromArgb(cur.A, cur.R, cur.G, cur.B), FullOpen = true };
        if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
        {
            var c = dlg.Color;
            var m = System.Windows.Media.Color.FromArgb(c.A, c.R, c.G, c.B);
            ApplyCustomPart(t => set(t, m));
        }
    }

    private void CustomAccentSwatch_MouseLeftButtonUp(object sender, MouseButtonEventArgs e) =>
        PickAndApplySwatch(() => ThemeService.Current.Accent, (t, c) => { t.Accent = c; t.TextBoxBorder = t.TextBoxBorder; });

    private void CustomPanelSwatch_MouseLeftButtonUp(object sender, MouseButtonEventArgs e) =>
        PickAndApplySwatch(() => ThemeService.Current.PanelBackground, (t, c) => t.PanelBackground = c);

    private void CustomToastSwatch_MouseLeftButtonUp(object sender, MouseButtonEventArgs e) =>
        PickAndApplySwatch(() => ThemeService.Current.CardGradTop, (t, c) => { t.CardGradTop = System.Windows.Media.Color.FromArgb(0xF2, c.R, c.G, c.B); t.CardGradBottom = System.Windows.Media.Color.FromArgb(0xF2, c.R, c.G, c.B); });

    private void CustomModeToggleCheckedSwatch_MouseLeftButtonUp(object sender, MouseButtonEventArgs e) =>
        PickAndApplySwatch(() => ThemeService.Current.ModeToggleCheckedBackground, (t, c) => t.ModeToggleCheckedBackground = c);

    private void CustomModeToggleHoverSwatch_MouseLeftButtonUp(object sender, MouseButtonEventArgs e) =>
        PickAndApplySwatch(() => ThemeService.Current.ModeToggleHoverBackground, (t, c) => t.ModeToggleHoverBackground = c);

    private void PreviewToastBtn_Click(object sender, RoutedEventArgs e)
    {
        // forceShow:true bypasses the "Show toasts" setting so the preview
        // always appears, even when toasts are hidden in Settings.
        ShowToast(ToastKind.Info, "Toast preview",
            "This is what your toasts look like with the current theme. This preview always shows, even when toasts are hidden in Settings.",
            hint: "Hover pauses  ·  click × to dismiss (preview bypasses Show toasts)",
            forceShow: true);
    }

    // Colour item for the Themes panel listing (reflection over ThemeDefinition).
    private sealed class ColourItem
    {
        public string Name { get; set; } = "";
        public string Hex { get; set; } = "";
        public System.Windows.Media.Color Color { get; set; } = default;
        public System.Windows.Media.Brush Brush { get; set; } = null!;
        public System.Reflection.PropertyInfo Property { get; set; } = null!;
    }

    private void PopulateColourList()
    {
        var items = new List<ColourItem>();
        foreach (var prop in typeof(ThemeDefinition).GetProperties())
        {
            if (prop.PropertyType != typeof(System.Windows.Media.Color)) continue;
            var cur = (System.Windows.Media.Color)prop.GetValue(ThemeService.Current)!;
            items.Add(new ColourItem
            {
                Name = prop.Name,
                Hex = $"#{cur.R:X2}{cur.G:X2}{cur.B:X2}",
                Color = cur,
                Brush = new System.Windows.Media.SolidColorBrush(cur),
                Property = prop
            });
        }
        ColourList.ItemsSource = items;
    }

    private void ColourSwatch_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is Border b && b.Tag is ColourItem ci)
            PickAndApplyColour(ci);
    }

    private void PickColour_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is ColourItem ci)
            PickAndApplyColour(ci);
    }

    private void PickAndApplyColour(ColourItem ci)
    {
        var cur = ci.Color;
        using var dlg = new System.Windows.Forms.ColorDialog { Color = System.Drawing.Color.FromArgb(cur.A, cur.R, cur.G, cur.B), FullOpen = true };
        if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
        {
            var c = dlg.Color;
            var m = System.Windows.Media.Color.FromArgb(c.A, c.R, c.G, c.B);
            ApplyCustomPart(t => ci.Property.SetValue(t, m));
            PopulateColourList();
        }
    }
}