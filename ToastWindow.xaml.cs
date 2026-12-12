using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace easyDesktop;

public enum ToastKind
{
    Ready,
    Warning,
    Audio,
    Info
}

/// <summary>
/// Borderless, non-activating toast (never steals focus from a game/full-screen app).
/// Slide/fade in, auto-dismiss countdown bar (pauses on hover), stacked by the owner.
/// </summary>
public partial class ToastWindow : Window
{
    private readonly TimeSpan _duration;
    private TimeSpan _remaining;
    private readonly DispatcherTimer _ticker;
    private bool _closing;
    private bool _hovered;

    public ToastKind Kind { get; }
    public event Action<ToastWindow>? Dismissed;

    public ToastWindow(ToastKind kind, string title, string body,
                       IReadOnlyList<string>? details = null, string? hint = null, int? badgeCount = null)
    {
        Kind = kind;
        InitializeComponent();

        var (accent, icon) = kind switch
        {
            ToastKind.Warning => (Color.FromRgb(0xFF, 0xB8, 0x4D), "!"),
            ToastKind.Audio   => (Color.FromRgb(0x5C, 0xC8, 0xFF), "♪"),
            ToastKind.Info    => (Color.FromRgb(0x5C, 0xC8, 0xFF), "i"),
            _                 => (Color.FromRgb(0x3D, 0xD6, 0x8C), "✓"),
        };
        var accentBrush = new SolidColorBrush(accent);

        IconBadge.Background = new SolidColorBrush(Color.FromArgb(0x2B, accent.R, accent.G, accent.B));
        IconText.Text = icon;
        IconText.Foreground = accentBrush;
        ProgressFill.Background = accentBrush;

        TitleText.Text = title;
        BodyText.Text = body;
        HintText.Text = hint ?? kind switch
        {
            ToastKind.Warning => "Hover pauses  ·  click × to dismiss",
            ToastKind.Audio   => "Press your key to jump to Desktop 2  ·  hover pauses",
            ToastKind.Info    => "Hover pauses  ·  click × to dismiss",
            _                 => "Press your key anytime to cycle desktops  ·  hover pauses",
        };

        if (kind == ToastKind.Warning && details is { Count: > 0 })
        {
            Badge.Visibility = Visibility.Visible;
            Badge.Background = new SolidColorBrush(Color.FromArgb(0x38, accent.R, accent.G, accent.B));
            BadgeText.Text = (badgeCount ?? details.Count).ToString();
        }
        else
        {
            Badge.Visibility = Visibility.Collapsed;
        }

        if (details is { Count: > 0 })
        {
            DetailsPanel.Visibility = Visibility.Visible;
            foreach (var d in details)
            {
                var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 1.5, 0, 1.5) };
                row.Children.Add(new Ellipse
                {
                    Width = 5, Height = 5, Fill = accentBrush,
                    VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0),
                });
                row.Children.Add(new TextBlock
                {
                    Text = d,
                    FontSize = 11,
                    Foreground = (SolidColorBrush)Application.Current.Resources["TextSecondaryStrong"],
                    TextWrapping = TextWrapping.Wrap,
                    MaxWidth = 285,
                });
                DetailsList.Children.Add(row);
            }
        }
        else
        {
            DetailsPanel.Visibility = Visibility.Collapsed;
        }

        _duration = kind == ToastKind.Warning ? TimeSpan.FromSeconds(10) : TimeSpan.FromSeconds(6);
        _remaining = _duration;
        _ticker = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(50) };
        _ticker.Tick += (_, _) =>
        {
            try
            {
                if (_closing || _hovered) return;
                _remaining -= _ticker.Interval;
                double frac = Math.Max(0, _remaining.TotalSeconds / _duration.TotalSeconds);
                ((ScaleTransform)ProgressFill.RenderTransform).ScaleX = frac;
                if (_remaining <= TimeSpan.Zero) Dismiss();
            }
            catch { }
        };

        Loaded += (_, _) => AnimateIn();
        SourceInitialized += (_, _) =>
        {
            // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW: show without taking focus / Alt-Tab entry.
            var hwnd = new WindowInteropHelper(this).Handle;
            long ex = NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE);
            NativeMethods.SetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE,
                (IntPtr)(ex | NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TOOLWINDOW));
        };
        Closed += (_, _) => { _ticker.Stop(); Dismissed?.Invoke(this); };
    }

    private void AnimateIn()
    {
        // Slide/fade in from the XAML initial state (Opacity 0, X=48).
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        Card.BeginAnimation(UIElement.OpacityProperty,
            new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)) { EasingFunction = ease });
        ((TranslateTransform)Card.RenderTransform).BeginAnimation(TranslateTransform.XProperty,
            new DoubleAnimation(48, 0, TimeSpan.FromMilliseconds(280)) { EasingFunction = ease });
        _ticker.Start();
    }

    public void Dismiss()
    {
        if (_closing) return;
        _closing = true;
        _ticker.Stop();
        if (!IsLoaded)
        {
            try { Close(); } catch { }
            return;
        }
        try
        {
            var ease = new CubicEase { EasingMode = EasingMode.EaseIn };
            var fadeOut = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(180)) { EasingFunction = ease };
            fadeOut.Completed += (_, _) => { try { Close(); } catch { } };
            Card.BeginAnimation(UIElement.OpacityProperty, fadeOut);
            ((TranslateTransform)Card.RenderTransform).BeginAnimation(TranslateTransform.XProperty,
                new DoubleAnimation(0, 48, TimeSpan.FromMilliseconds(180)) { EasingFunction = ease });
        }
        catch { try { Close(); } catch { } }
    }

    private void Card_MouseEnter(object sender, MouseEventArgs e)
    {
        _hovered = true;
        Card.Cursor = Cursors.Hand;
    }

    private void Card_MouseLeave(object sender, MouseEventArgs e)
    {
        _hovered = false;
        Card.Cursor = Cursors.Arrow;
    }

    private void Card_MouseLeftButtonUp(object sender, MouseButtonEventArgs e) => Dismiss();

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Dismiss();
}
