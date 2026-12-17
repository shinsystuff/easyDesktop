using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace easyDesktop;

public sealed partial class ThemePage : Page
{
    private sealed class ColourEntry
    {
        public string Name { get; set; } = "";
        public Color Value { get; set; }
        public Action<ThemeDefinition, Color> Setter { get; set; } = (_, _) => {};
    }

    private readonly ObservableCollection<ColourEntry> _colours = new();

    public ThemePage()
    {
        InitializeComponent();
        ColourList.ItemsSource = _colours;

        ThemeComboBox.ItemsSource = new[] { "Light", "Dark", "Custom Dark", "Custom Light" };
        string selectedName = ThemeService.Current.Name;
        if (selectedName == "Custom") selectedName = "Custom Dark";
        ThemeComboBox.SelectedItem = selectedName;

        BuildColourList();
        RefreshSwatches();
    }

    private void BuildColourList()
    {
        _colours.Clear();
        foreach (var prop in typeof(ThemeDefinition).GetProperties(BindingFlags.Public | BindingFlags.Instance)
                                                 .Where(p => p.PropertyType == typeof(Color)))
        {
            var name = prop.Name;
            var setter = (Action<ThemeDefinition, Color>)prop.GetSetMethod()!.CreateDelegate(typeof(Action<ThemeDefinition, Color>));
            _colours.Add(new ColourEntry
            {
                Name = name,
                Setter = setter,
            });
        }
        RefreshSwatches();
    }

    private void RefreshSwatches()
    {
        var t = ThemeService.Current;
        foreach (var c in _colours)
        {
            var prop = typeof(ThemeDefinition).GetProperty(c.Name)!;
            c.Value = (Color)prop.GetValue(t)!;
        }
    }

    private void BackBtn_Click(object sender, RoutedEventArgs e)
    {
        if (MainWindow.Current.MainFrame.CanGoBack)
            MainWindow.Current.MainFrame.GoBack();
        else
            MainWindow.Current.MainFrame.Navigate(new SettingsPage());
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
            RefreshSwatches();
        }
    }

    private void ColourSwatch_MouseLeftButtonUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (sender is not Border b || b.DataContext is not ColourEntry entry) return;
        PickAndApply(entry);
    }

    private void PickColour_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.DataContext is not ColourEntry entry) return;
        PickAndApply(entry);
    }

    private void PickAndApply(ColourEntry entry)
    {
        var cur = entry.Value;
        using var dlg = new System.Windows.Forms.ColorDialog
        {
            Color = System.Drawing.Color.FromArgb(cur.A, cur.R, cur.G, cur.B),
            FullOpen = true
        };
        if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
        {
            var c = dlg.Color;
            var m = Color.FromArgb(c.A, c.R, c.G, c.B);
            ApplyCustomPart(t => entry.Setter(t, m));
        }
    }

    private void WallTopSwatch_MouseLeftButtonUp(object sender, System.Windows.Input.MouseButtonEventArgs e) => PickByName("WallTop", (t, c) => t.WallTop = c);
    private void WallBottomSwatch_MouseLeftButtonUp(object sender, System.Windows.Input.MouseButtonEventArgs e) => PickByName("WallBottom", (t, c) => t.WallBottom = c);
    private void TextPrimarySwatch_MouseLeftButtonUp(object sender, System.Windows.Input.MouseButtonEventArgs e) => PickByName("TextPrimary", (t, c) => t.TextPrimary = c);

    private void PickByName(string name, Action<ThemeDefinition, Color> set)
    {
        var prop = typeof(ThemeDefinition).GetProperty(name)!;
        var cur = (Color)prop.GetValue(ThemeService.Current)!;
        using var dlg = new System.Windows.Forms.ColorDialog
        {
            Color = System.Drawing.Color.FromArgb(cur.A, cur.R, cur.G, cur.B),
            FullOpen = true
        };
        if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
        {
            var c = dlg.Color;
            var m = Color.FromArgb(c.A, c.R, c.G, c.B);
            ApplyCustomPart(t => set(t, m));
        }
    }

    private string ResolveCustomName()
    {
        if (ThemeComboBox?.SelectedItem is string s)
        {
            if (s == "Custom Dark") return "Custom Dark";
            if (s == "Custom Light") return "Custom Light";
        }
        return ThemeService.Current.Name == "Light" ? "Custom Light" : "Custom Dark";
    }

    private void ApplyCustomPart(Action<ThemeDefinition> mutate, bool persist = true)
    {
        var custom = ThemeService.Clone(ThemeService.Current);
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
        RefreshSwatches();
        ThemeComboBox.SelectedItem = custom.Name switch
        {
            "Custom Dark" => "Custom Dark",
            "Custom Light" => "Custom Light",
            _ => "Custom Dark",
        };
    }
}
