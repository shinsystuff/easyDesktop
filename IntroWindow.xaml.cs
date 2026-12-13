using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace easyDesktop;

public partial class IntroWindow : Window
{
    private bool _finished;
    private readonly DispatcherTimer _gifTimer = new();

    public IntroWindow()
    {
        InitializeComponent();
        _gifTimer.Tick += (_, _) => Finish();
    }

    private void IntroWindow_Loaded(object sender, RoutedEventArgs e)
    {
        Opacity = 0;

        var exeDir = AppDomain.CurrentDomain.BaseDirectory;
        var mp4 = new[]
        {
            Path.Combine(exeDir, "assets", "animatedintro.mp4"),
            Path.Combine(exeDir, "animatedintro.mp4"),
            @"E:\!easyDesktop\animatedintro.mp4",
        }.FirstOrDefault(File.Exists);

        if (mp4 != null)
        {
            IntroMedia.Source = new Uri(mp4, UriKind.Absolute);
            IntroMedia.Play();
            return;
        }

        var gif = new[]
        {
            Path.Combine(exeDir, "assets", "animatedintro.gif"),
            Path.Combine(exeDir, "animatedintro.gif"),
            @"E:\!easyDesktop\animatedintro.gif",
        }.FirstOrDefault(File.Exists);

        if (gif != null)
        {
            IntroImage.Visibility = Visibility.Visible;
            IntroImage.Source = new BitmapImage(new Uri(gif, UriKind.Absolute));

            // GIF has no native "ended" event in WPF; auto-finish after its
            // total duration (fallback 5s if we can't read the frames).
            var duration = GetGifDurationMs(gif);
            _gifTimer.Interval = TimeSpan.FromMilliseconds(duration);
            _gifTimer.Start();
            return;
        }

        Finish();
    }

    private static int GetGifDurationMs(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            var decoder = BitmapDecoder.Create(stream,
                BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            int frameCount = decoder.Frames.Count;
            if (frameCount > 0 && frameCount < 600)
            {
                // Assume ~100ms per frame (typical GIF), capped at 10s.
                return Math.Clamp(frameCount * 100, 500, 10000);
            }
        }
        catch { }
        return 5000;
    }

    private void IntroMedia_MediaEnded(object sender, RoutedEventArgs e)
    {
        Finish();
    }

    private void IntroMedia_MediaFailed(object sender, ExceptionRoutedEventArgs e)
    {
        Finish();
    }

    private void Finish()
    {
        if (_finished) return;
        _finished = true;

        _gifTimer.Stop();

        try { IntroMedia.Stop(); } catch { }

        var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(400))
        {
            FillBehavior = FillBehavior.Stop
        };
        fade.Completed += (_, _) => Close();

        BeginAnimation(UIElement.OpacityProperty, fade);
    }
}
