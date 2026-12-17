using System;
using System.Collections.Generic;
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
    public bool SwitchingEnabled { get => _switchingEnabled; set => _switchingEnabled = value; }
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

    private bool AdvanceSequence(BindingViewModel binding, uint vk, bool ctrl, bool alt,
                                 bool shift, bool win, out int prog)
    {
        prog = _seqProgress.TryGetValue(binding, out var p) ? p : 0;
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

        var inputs = new List<NativeMethods.INPUT>();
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

public sealed partial class MainWindow : Window
{
    private sealed record DetectedApp(int Pid, string ProcessName, string Label, bool ProcessMatch, bool AutoCloseEligible);

    public static MainWindow Current { get; private set; } = null!;

    private readonly ObservableCollection<BindingViewModel> _bindings = new();
    private readonly GlobalHotkey _hotkey;

    public ObservableCollection<BindingViewModel> Bindings => _bindings;
    public GlobalHotkey Hotkey => _hotkey;

    private bool _isStudyMode;
    private bool _loadingSettings;
    private bool _isApplyingSettings;
    private BindingViewModel? _capturingVm;
    private TextBox? _capturingBox;
    private readonly List<uint> _captureSeq = new();
    private readonly List<string> _captureNames = new();
    private readonly List<uint> _captureOriginalSeq = new();
    private readonly List<string> _captureOriginalNames = new();
    private bool _studyScanRunning;
    private bool _studyDesktopEnforced;
    private bool _vdUnavailableWarned;
    private readonly HashSet<string> _studyPrevNames = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, DateTime> _studyToastAt = new(StringComparer.OrdinalIgnoreCase);
    private readonly DispatcherTimer _studyTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly DispatcherTimer _studyDesktopTimer = new() { Interval = TimeSpan.FromMilliseconds(750) };

    public bool IsStudyMode => _isStudyMode;

    public bool IsApplyingSettings => _isApplyingSettings;

    public bool WarnOnSwitch { get; set; } = true;
    public bool SoundOnNotify { get; set; } = true;
    public bool AutoCloseStudy { get; set; } = true;
    public bool ShowToasts { get; set; } = true;

    private DispatcherTimer? _gifAnimationTimer;
    private int _gifFrameIndex;
    private readonly List<(BitmapSource Frame, int DelayMs)> _gifFrames = new();
    private readonly List<ToastWindow> _toasts = new();

    public MainWindow()
    {
        Current = this;
        InitializeComponent();
        Loaded += MainWindow_Loaded;
        _hotkey = new GlobalHotkey(_bindings);
        _hotkey.OnToggleStudy = ToggleStudyMode;
        _hotkey.IsWarnEnabled = () => WarnOnSwitch;
        _hotkey.GetWatchedText = () => BlockedApps.KeywordsText;
        _hotkey.GetDetectedApps = GetDetectedSensitiveApps;
        _hotkey.ShowToastAction = (kind, title, body, details) => ShowToast(kind, title, body, details);
        _hotkey.IsSoundEnabled = () => SoundOnNotify;
        _studyTimer.Tick += async (_, _) => await RunStudyScanAsync();
        _studyDesktopTimer.Tick += (_, _) => EnforceStudyDesktop();
        DataContext = this;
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
        if (_isStudyMode)
            EnterStudyMode(announce: false);
        else
            EnterGamingMode(announce: false);

        // NOTE: MainFrame navigation happens in MainWindow_Loaded (after the
        // window is shown) so that Application.Current.MainWindow is set and
        // pages can safely access it during InitializeComponent.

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
                            hint: "Click 'Settings' to check for updates, or open Settings from the nav bar.");
                    });
                }
            }
            catch { }
        });

        string watchedText = BlockedApps.KeywordsText;
        Task.Run(async () =>
        {
            await Task.Delay(1500);
            if (_isStudyMode) return;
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

    public void SetStatus(string msg)
    {
        if (MainFrame.Content is HomePage home)
            home.SetStatus(msg);
    }

    public void OnDesktopChanged(int d)
    {
        if (MainFrame.Content is HomePage home)
            home.SetDesktopText("Desktop: " + d + " / " + _hotkey.MaxDesktops);
        if (Keyboard.FocusedElement is TextBox) Keyboard.ClearFocus();
    }

    public void ShowToast(ToastKind kind, string title, string body, List<string>? details = null, int? badgeCount = null, string? hint = null, bool forceShow = false)
    {
        if (!forceShow && (!ShowToasts)) return;
        try
        {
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

    public void ShowDetectedToast(List<string> detected, string? title = null, string? body = null, string? hint = null)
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

    public List<string> GetDetectedSensitiveApps(string watchedText) =>
        GetDetectedAppsDetailed(watchedText).Select(d => d.Label).ToList();

    public void SaveSettings()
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
                WarnOnSwitch = WarnOnSwitch,
                SoundOnNotify = SoundOnNotify,
                AutoCloseStudy = AutoCloseStudy,
                ShowToasts = ShowToasts,
                StudyMode = _isStudyMode,
                SettingsOpen = true,
            };
            SettingsStore.Save(s);
        }
        catch { }
    }

    public bool LoadSettingsApply()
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
            int maxDesktops = s.MaxDesktops == 3 ? 2 : s.MaxDesktops;
            if (maxDesktops >= 1)
            {
                _hotkey.MaxDesktops = maxDesktops;
            }
            WarnOnSwitch = s.WarnOnSwitch;
            SoundOnNotify = s.SoundOnNotify;
            AutoCloseStudy = s.AutoCloseStudy;
            ShowToasts = s.ShowToasts;
            if (s.StudyMode) _isStudyMode = true;
            else _isStudyMode = false;
        }
        catch { }
        finally
        {
            _loadingSettings = false;
            _isApplyingSettings = false;
        }
        return s.StudyMode;
    }

    private void ToggleStudyMode()
    {
        if (_isStudyMode) EnterGamingMode(announce: ShowToasts);
        else EnterStudyMode(announce: ShowToasts);
    }

    public void EnterStudyMode(bool announce = true)
    {
        _isStudyMode = true;
        _hotkey.SwitchingEnabled = false;
        SetStatus("Study mode — locked to Desktop 1. Watching for blocked apps…");
        if (announce)
        {
            bool autoClose = AutoCloseStudy;
            ShowToast(ToastKind.Info, "Study mode",
                autoClose ? "Locked to Desktop 1 (other desktops will be deleted). Blocked apps will be warned about and closed."
                          : "Locked to Desktop 1 (other desktops will be deleted). Blocked apps will be warned about (warn-only).",
                hint: autoClose ? "You stay on Desktop 1  ·  hover pauses" : "Warn-only in Study  ·  hover pauses");
        }
        EnsureBlankDesktops();
        _studyPrevNames.Clear();
        _studyDesktopEnforced = false;
        _studyTimer.Start();
        _studyDesktopTimer.Start();
        EnforceStudyDesktop();
        _ = RunStudyScanAsync();
        SaveSettings();
    }

    public void EnterGamingMode(bool announce = true)
    {
        _isStudyMode = false;
        _hotkey.SwitchingEnabled = true;
        SetStatus("Gaming mode — switching enabled, press your bound key.");
        if (announce)
            ShowToast(ToastKind.Ready, "Gaming mode",
                "Desktop switching re-enabled — press your key to cycle desktops.",
                hint: "Press your key anytime to cycle desktops  ·  hover pauses");
        SetupGamingDesktops();
        SaveSettings();
    }

    private void RenameBlankDesktop(VirtualDesktops.IVirtualDesktop desktop, string label)
    {
        string target = " ";
        VirtualDesktops.SetName(desktop, target);
        string? readback = VirtualDesktops.GetName(desktop);
        if (readback != target)
        {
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
            if (!VirtualDesktops.IsAvailable) return;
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
            foreach (var d in all) RenameBlankDesktop(d, "desktop");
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

    public void AddBinding(BindingViewModel vm)
    {
        vm.PropertyChanged += Binding_PropertyChanged;
        _bindings.Add(vm);
    }

    public void Binding_PropertyChanged(object? sender, PropertyChangedEventArgs e) => SaveSettings();

    private async Task RunStudyScanAsync()
    {
        if (_studyScanRunning || !_isStudyMode) return;
        _studyScanRunning = true;
        try
        {
            string watched = BlockedApps.KeywordsText + ", " + BlockedApps.WebsiteKeywordsText;
            bool autoClose = AutoCloseStudy;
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
                if (SoundOnNotify)
                    System.Media.SystemSounds.Exclamation.Play();
            }

            if (autoClose)
            {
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
                var pids = detected.Where(d => d.AutoCloseEligible && d.ProcessMatch && !IsBrowserProcess(d.ProcessName.ToLowerInvariant()))
                                   .Select(d => d.Pid).Distinct()
                                   .Where(pid => pid != Environment.ProcessId).ToList();
                if (pids.Count > 0) await Task.Run(() => CloseProcesses(pids));
            }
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

    private bool detectionsAllThrottled(List<DetectedApp> list, DateTime at) =>
        list.Select(d => d.ProcessName.ToLowerInvariant()).Where(n => n.Length > 0).All(n =>
            _studyToastAt.TryGetValue(n, out var t) && at - t < TimeSpan.FromSeconds(30));

    public void Reset() => _hotkey.Reset();

    public void Exit() => Application.Current.Shutdown();

    public void DismissAllToasts()
    {
        foreach (var t in _toasts.ToList())
        {
            _toasts.Remove(t);
            t.Dismiss();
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

    private static bool IsBrowserProcess(string nameLower) =>
        nameLower is "chrome" or "msedge" or "firefox" or "brave" or "opera" or "opera_gx"
            or "arc" or "vivaldi" or "safari" or "waterfox" or "librewolf"
        || nameLower.StartsWith("chrome") || nameLower.StartsWith("msedge")
        || nameLower.StartsWith("firefox") || nameLower.StartsWith("brave");

    private static void CloseMatchingBrowserTabs(int pid, string[] websiteKeywords)
    {
        var kws = websiteKeywords.Select(k => k.ToLowerInvariant()).Where(k => k.Length > 0).ToArray();
        if (kws.Length == 0) return;

        bool TitleMatches(string title)
        {
            if (string.IsNullOrWhiteSpace(title)) return false;
            string t = title.ToLowerInvariant();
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
            if (NativeMethods.IsIconic(h)) NativeMethods.ShowWindow(h, 9);
            NativeMethods.SetForegroundWindow(h);
            Thread.Sleep(120);
        }

        void CloseActiveTabSafely(bool isOnlyTab) {
            if (isOnlyTab) {
                SendKeys(NativeMethods.VK_LCONTROL, (byte)'T');
                Thread.Sleep(150);
                SendKeys(NativeMethods.VK_LCONTROL, (byte)'1');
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
                bool handledViaUia = false;
                try
                {
                    var root = System.Windows.Automation.AutomationElement.FromHandle(hWnd);
                    var tabItems = root.FindAll(System.Windows.Automation.TreeScope.Descendants,
                        new System.Windows.Automation.PropertyCondition(
                            System.Windows.Automation.AutomationElement.ControlTypeProperty,
                            System.Windows.Automation.ControlType.TabItem));
                    int totalTabs = tabItems.Count;
                    var tabs = new List<System.Windows.Automation.AutomationElement>();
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
                catch { }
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

    private static bool SendCloseTabKeys() => SendKeys(NativeMethods.VK_LCONTROL, (byte)'W');

    private static bool SendKeys(byte modifierVk, byte keyVk)
    {
        try
        {
            var inputs = new List<NativeMethods.INPUT>();
            inputs.Add(new NativeMethods.INPUT { type = NativeMethods.INPUT_KEYBOARD, u = new NativeMethods.INPUT_UNION { ki = new NativeMethods.KEYBDINPUT { wVk = modifierVk, dwFlags = 0 } } });
            inputs.Add(new NativeMethods.INPUT { type = NativeMethods.INPUT_KEYBOARD, u = new NativeMethods.INPUT_UNION { ki = new NativeMethods.KEYBDINPUT { wVk = keyVk, dwFlags = 0 } } });
            inputs.Add(new NativeMethods.INPUT { type = NativeMethods.INPUT_KEYBOARD, u = new NativeMethods.INPUT_UNION { ki = new NativeMethods.KEYBDINPUT { wVk = keyVk, dwFlags = NativeMethods.KEYEVENTF_KEYUP } } });
            inputs.Add(new NativeMethods.INPUT { type = NativeMethods.INPUT_KEYBOARD, u = new NativeMethods.INPUT_UNION { ki = new NativeMethods.KEYBDINPUT { wVk = modifierVk, dwFlags = NativeMethods.KEYEVENTF_KEYUP } } });
            return NativeMethods.SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf<NativeMethods.INPUT>()) > 0;
        }
        catch { return false; }
    }

    private static void CloseProcesses(List<int> pids)
    {
        foreach (int pid in pids)
        {
            try
            {
                using var p = Process.GetProcessById(pid);
                if (p.HasExited) continue;
                if (IsBrowserProcess(p.ProcessName.ToLowerInvariant())) continue;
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

    private static bool ProcessNameMatches(string nameLower, string kw)
    {
        if (nameLower == kw) return true;
        if (nameLower.StartsWith(kw, StringComparison.Ordinal) &&
            (kw.Length >= 4 || nameLower.Length == kw.Length || !char.IsLetter(nameLower[kw.Length])))
            return true;
        if (kw.Length >= 5 && nameLower.Contains(kw)) return true;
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
                if (seen.Add(label)) detected.Add(new DetectedApp((int)pid, pname, label, ProcessMatch: false, AutoCloseEligible: false));
            }
            catch { }
            return true;
        }, IntPtr.Zero);

        return detected;
    }

    // ---- Loading overlay (stays in MainWindow) ----

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Maximized;
        MainFrame.Navigate(new HomePage());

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
        var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(400)) { FillBehavior = FillBehavior.Stop };
        fade.Completed += (_, _) => LoadingOverlay.Visibility = Visibility.Collapsed;
        LoadingOverlay.BeginAnimation(UIElement.OpacityProperty, fade);
    }

    private void LoadGifFrames(string path)
    {
        _gifFrames.Clear();
        using var stream = File.OpenRead(path);
        var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        foreach (BitmapFrame frame in decoder.Frames)
        {
            _gifFrames.Add((frame, 30));
        }
    }

    // ---- Navigation ----

    private void SettingsBtn_Click(object sender, RoutedEventArgs e)
    {
        MainFrame.Navigate(new SettingsPage());
        PageTitle.Text = "Settings";
        BackBtn.Visibility = Visibility.Visible;
    }

    private void BackBtn_Click(object sender, RoutedEventArgs e)
    {
        if (MainFrame.CanGoBack)
            MainFrame.GoBack();
        else
            MainFrame.Navigate(new HomePage());
        PageTitle.Text = "easyDesktop v2.1.0";
        BackBtn.Visibility = MainFrame.CanGoBack ? Visibility.Visible : Visibility.Collapsed;
    }
}
