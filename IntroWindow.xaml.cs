using System;
using System.IO;
using System.Windows;
using System.Windows.Media.Animation;

namespace easyDesktop;

public partial class IntroWindow : Window
{
    private bool _finished;

    public IntroWindow()
    {
        InitializeComponent();
    }

    private void IntroWindow_Loaded(object sender, RoutedEventArgs e)
    {
        Opacity = 0;

        var exeDir = AppDomain.CurrentDomain.BaseDirectory;
        var candidates = new[]
        {
            Path.Combine(exeDir, "assets", "animatedintro.mp4"),
            Path.Combine(exeDir, "animatedintro.mp4"),
            @"E:\!easyDesktop\animatedintro.mp4",
        };

        Uri? source = null;
        foreach (var path in candidates)
        {
            if (File.Exists(path))
            {
                source = new Uri(path, UriKind.Absolute);
                break;
            }
        }

        if (source == null)
        {
            Finish();
            return;
        }

        IntroMedia.Source = source;
        IntroMedia.Play();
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

        try { IntroMedia.Stop(); } catch { }

        var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(400))
        {
            FillBehavior = FillBehavior.Stop
        };
        fade.Completed += (_, _) => Close();

        BeginAnimation(UIElement.OpacityProperty, fade);
    }
}
