using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;

namespace easyDesktop;

public sealed partial class HomePage : Page
{
    private MainWindow Main => (MainWindow)Application.Current.MainWindow!;
    private BindingViewModel? _capturingVm;
    private TextBox? _capturingBox;
    private readonly List<uint> _captureSeq = new();
    private readonly List<string> _captureNames = new();
    private readonly List<uint> _captureOriginalSeq = new();
    private readonly List<string> _captureOriginalNames = new();

    public HomePage()
    {
        InitializeComponent();
        BindingsList.ItemsSource = Main.Bindings;
        Main.Hotkey.Start(Main.SetStatus, Main.OnDesktopChanged);
    }

    public void SetStatus(string msg) => StatusText.Text = msg;

    public void SetDesktopText(string text) => DesktopText.Text = text;

    private void Mode_Checked(object sender, RoutedEventArgs e)
    {
        // During InitializeComponent (GamingModeRadio has IsChecked="True") the
        // window may not be shown yet and StudyModeRadio may not be instantiated.
        if (Main is null || StudyModeRadio is null || GamingModeRadio is null) return;
        if (Main.Hotkey == null || Main.IsApplyingSettings) return;
        if (StudyModeRadio.IsChecked == true) Main.EnterStudyMode();
        else if (GamingModeRadio.IsChecked == true) Main.EnterGamingMode();
    }

    private void AddBtn_Click(object sender, RoutedEventArgs e)
    {
        Main.AddBinding(new BindingViewModel());
        Main.SaveSettings();
        UpdateButtons();
    }

    private void RemoveBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is BindingViewModel vm)
        {
            vm.PropertyChanged -= Main.Binding_PropertyChanged;
            Main.Bindings.Remove(vm);
            Main.SaveSettings();
            UpdateButtons();
        }
    }

    private void ResetBtn_Click(object sender, RoutedEventArgs e) => Main.Reset();

    private void ExitBtn_Click(object sender, RoutedEventArgs e) => Main.Exit();

    private void UpdateButtons()
    {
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
        Main.Hotkey.CaptureActive = false;
        Main.SaveSettings();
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
        Main.Hotkey.CaptureActive = true;
        tb.Text = _captureNames.Count > 0
            ? string.Join(" → ", _captureNames) + " …"
            : "(press keys… Enter/Esc when done)";
    }

    private void RowKeyBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is not TextBox tb || tb.Tag is not BindingViewModel vm) return;
        if (_capturingVm == vm)
        {
            if (_captureSeq.Count == 0)
                ApplySequence(vm, _captureOriginalSeq, _captureOriginalNames);
            else
                ApplySequence(vm, _captureSeq, _captureNames);
            tb.Text = vm.KeyDisplay;
            _capturingVm = null;
            _capturingBox = null;
            Main.Hotkey.CaptureActive = false;
            Main.SaveSettings();
        }
        else if (string.IsNullOrWhiteSpace(tb.Text) || tb.Text.Contains("…"))
        {
            tb.Text = vm.KeyDisplay;
        }
    }

    private void ScanNowBtn_Click(object sender, RoutedEventArgs e)
    {
        // Moved to SettingsPage.
    }
}
