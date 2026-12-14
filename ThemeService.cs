using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;

namespace easyDesktop;

public enum ThemeName
{
    Light,
    Dark,
    Custom
}

public sealed class ThemeDefinition
{
    public string Name { get; set; } = "Dark";
    public Color WallTop { get; set; }
    public Color WallBottom { get; set; }
    public Color CardGradTop { get; set; }
    public Color CardGradBottom { get; set; }
    public Color TextPrimary { get; set; }
    public Color TextSecondary { get; set; }
    public Color TextSecondaryStrong { get; set; }
    public Color TextMuted { get; set; }
    public Color HintText { get; set; }
    public Color Accent { get; set; }
    public Color SelectionBrush { get; set; }
    public Color DisabledText { get; set; }
    public Color ErrorText { get; set; }
    public Color CheckText { get; set; }
    public Color CheckBoxCheckedBackground { get; set; }
    public Color CheckBoxHoverBorder { get; set; }
    public Color ButtonBackground { get; set; }
    public Color ButtonBorder { get; set; }
    public Color ButtonHover { get; set; }
    public Color ButtonBorderHover { get; set; }
    public Color ButtonPressed { get; set; }
    public Color TextBoxBackground { get; set; }
    public Color TextBoxBorder { get; set; }
    public Color TextBoxFocusedBackground { get; set; }
    public Color CheckBoxBoxBackground { get; set; }
    public Color CheckBoxBoxBorder { get; set; }
    public Color ModeToggleCheckedBackground { get; set; }
    public Color ModeToggleCheckedForeground { get; set; }
    public Color ModeToggleHoverBackground { get; set; }
    public Color PanelBackground { get; set; }
    public Color PanelBorder { get; set; }
    public Color BindingBackground { get; set; }
    public Color BindingBorder { get; set; }
    public Color SettingsPanelBackground { get; set; }
    public Color SettingsPanelBorder { get; set; }
    public Color ToastBodyText { get; set; }
    public Color DetailsBackground { get; set; }
    public Color ProgressTrack { get; set; }
    public Color CloseButtonForeground { get; set; }
    public Color CloseButtonHoverBackground { get; set; }
    public Color CloseButtonPressedBackground { get; set; }
    public Color CloseButtonHoverForeground { get; set; }
    public Color CardBorder { get; set; }
}

public static class ThemeService
{
    private static readonly ThemeDefinition Dark = new()
    {
        Name = "Dark",
        WallTop = Color.FromRgb(0x1D, 0x1F, 0x26),
        WallBottom = Color.FromRgb(0x14, 0x15, 0x1A),
        CardGradTop = Color.FromArgb(0xF2, 0x34, 0x27, 0x31),
        CardGradBottom = Color.FromArgb(0xF2, 0x16, 0x17, 0x1C),
        TextPrimary = Color.FromRgb(0xE8, 0xEA, 0xF0),
        TextSecondary = Color.FromRgb(0xC9, 0xCD, 0xD6),
        TextSecondaryStrong = Color.FromRgb(0xAE, 0xB4, 0xC2),
        TextMuted = Color.FromRgb(0x8A, 0x8F, 0x9C),
        HintText = Color.FromRgb(0x7E, 0x85, 0x93),
        Accent = Color.FromRgb(0x5C, 0xC8, 0xFF),
        SelectionBrush = Color.FromRgb(0x3D, 0x5A, 0x80),
        DisabledText = Color.FromRgb(0x6B, 0x70, 0x80),
        ErrorText = Color.FromRgb(0xFF, 0x6B, 0x6B),
        CheckText = Color.FromRgb(0x10, 0x12, 0x16),
        CheckBoxCheckedBackground = Color.FromRgb(0x3D, 0xD6, 0x8C),
        CheckBoxHoverBorder = Color.FromRgb(0x7A, 0x81, 0x94),
        ButtonBackground = Color.FromRgb(0x2A, 0x2D, 0x36),
        ButtonBorder = Color.FromRgb(0x3A, 0x3E, 0x4A),
        ButtonHover = Color.FromRgb(0x34, 0x38, 0x45),
        ButtonBorderHover = Color.FromRgb(0x4D, 0x52, 0x66),
        ButtonPressed = Color.FromRgb(0x1F, 0x21, 0x29),
        TextBoxBackground = Color.FromRgb(0x15, 0x16, 0x1B),
        TextBoxBorder = Color.FromRgb(0x33, 0x37, 0x47),
        TextBoxFocusedBackground = Color.FromRgb(0x1B, 0x1D, 0x24),
        CheckBoxBoxBackground = Color.FromRgb(0x15, 0x16, 0x1B),
        CheckBoxBoxBorder = Color.FromRgb(0x4A, 0x4F, 0x61),
        ModeToggleCheckedBackground = Color.FromRgb(0x2A, 0x2D, 0x36),
        ModeToggleCheckedForeground = Color.FromRgb(0xE8, 0xEA, 0xF0),
        ModeToggleHoverBackground = Color.FromArgb(0xFF, 0x3A, 0x3E, 0x4A),
        PanelBackground = Color.FromRgb(0x1E, 0x20, 0x27),
        PanelBorder = Color.FromRgb(0x2E, 0x31, 0x38),
        BindingBackground = Color.FromRgb(0x26, 0x28, 0x2F),
        BindingBorder = Color.FromRgb(0x34, 0x38, 0x42),
        SettingsPanelBackground = Color.FromRgb(0x21, 0x1E, 0x17),
        SettingsPanelBorder = Color.FromRgb(0x3A, 0x35, 0x24),
        ToastBodyText = Color.FromRgb(0xB9, 0xBE, 0xC9),
        DetailsBackground = Color.FromArgb(0x14, 0xFF, 0xFF, 0xFF),
        ProgressTrack = Color.FromArgb(0x1F, 0xFF, 0xFF, 0xFF),
        CloseButtonForeground = Color.FromRgb(0x9B, 0xA1, 0xAF),
        CloseButtonHoverBackground = Color.FromArgb(0xFF, 0x26, 0xFF, 0xFF),
        CloseButtonPressedBackground = Color.FromArgb(0xFF, 0x3D, 0xFF, 0xFF),
        CloseButtonHoverForeground = Color.FromArgb(0xFF, 0xFF, 0xFF, 0xFF),
        CardBorder = Color.FromRgb(0x2B, 0x2F, 0x3A),
    };

    private static readonly ThemeDefinition Light = new()
    {
        Name = "Light",
        WallTop = Color.FromRgb(0xFF, 0xFF, 0xFF),
        WallBottom = Color.FromRgb(0xF3, 0xF4, 0xF8),
        CardGradTop = Color.FromArgb(0xF2, 0xFF, 0xFF, 0xFF),
        CardGradBottom = Color.FromArgb(0xF2, 0xF6, 0xF8, 0xFF),
        TextPrimary = Color.FromRgb(0x1A, 0x1B, 0x20),
        TextSecondary = Color.FromRgb(0x4A, 0x4E, 0x57),
        TextSecondaryStrong = Color.FromRgb(0x3A, 0x3F, 0x4B),
        TextMuted = Color.FromRgb(0x6B, 0x72, 0x80),
        HintText = Color.FromRgb(0x7A, 0x82, 0x91),
        Accent = Color.FromRgb(0x0B, 0x7A, 0xC9),
        SelectionBrush = Color.FromRgb(0xB0, 0xC4, 0xD8),
        DisabledText = Color.FromRgb(0x9A, 0xA0, 0xAA),
        ErrorText = Color.FromRgb(0xD3, 0x2F, 0x2F),
        CheckText = Color.FromRgb(0xFF, 0xFF, 0xFF),
        CheckBoxCheckedBackground = Color.FromRgb(0x2E, 0xCC, 0x71),
        CheckBoxHoverBorder = Color.FromRgb(0xB0, 0xB7, 0xC3),
        ButtonBackground = Color.FromRgb(0xFF, 0xFF, 0xFF),
        ButtonBorder = Color.FromRgb(0xD8, 0xDA, 0xE0),
        ButtonHover = Color.FromRgb(0xF0, 0xF1, 0xF5),
        ButtonBorderHover = Color.FromRgb(0xC5, 0xC8, 0xD0),
        ButtonPressed = Color.FromRgb(0xE4, 0xE6, 0xEC),
        TextBoxBackground = Color.FromRgb(0xFF, 0xFF, 0xFF),
        TextBoxBorder = Color.FromRgb(0xD0, 0xD3, 0xDA),
        TextBoxFocusedBackground = Color.FromRgb(0xFF, 0xFF, 0xFF),
        CheckBoxBoxBackground = Color.FromRgb(0xFF, 0xFF, 0xFF),
        CheckBoxBoxBorder = Color.FromRgb(0xC5, 0xC8, 0xD0),
        ModeToggleCheckedBackground = Color.FromRgb(0x1A, 0x1B, 0x20),
        ModeToggleCheckedForeground = Color.FromRgb(0xFF, 0xFF, 0xFF),
        ModeToggleHoverBackground = Color.FromArgb(0xFF, 0xE8, 0xEA, 0xF0),
        PanelBackground = Color.FromRgb(0xFF, 0xFF, 0xFF),
        PanelBorder = Color.FromRgb(0xE0, 0xE2, 0xE8),
        BindingBackground = Color.FromRgb(0xF5, 0xF6, 0xF8),
        BindingBorder = Color.FromRgb(0xE0, 0xE2, 0xE8),
        SettingsPanelBackground = Color.FromRgb(0xFF, 0xFD, 0xF5),
        SettingsPanelBorder = Color.FromRgb(0xE8, 0xDC, 0xC0),
        ToastBodyText = Color.FromRgb(0x4A, 0x4E, 0x57),
        DetailsBackground = Color.FromArgb(0x14, 0xFF, 0xFF, 0xFF),
        ProgressTrack = Color.FromArgb(0x1F, 0xFF, 0xFF, 0xFF),
        CloseButtonForeground = Color.FromRgb(0x4A, 0x4E, 0x57),
        CloseButtonHoverBackground = Color.FromArgb(0xFF, 0x26, 0xFF, 0xFF),
        CloseButtonPressedBackground = Color.FromArgb(0xFF, 0x3D, 0xFF, 0xFF),
        CloseButtonHoverForeground = Color.FromArgb(0xFF, 0x1A, 0x1B, 0x20),
        CardBorder = Color.FromRgb(0xD0, 0xD3, 0xDA),
    };

    public static ThemeDefinition Current { get; set; } = Dark;

    public static ThemeDefinition Load(string name)
    {
        // Normalize: strip spaces so "Custom Dark" / "Custom Light" map to "CustomDark"/"CustomLight"
        var normalized = name?.Replace(" ", "") ?? "";
        switch (normalized)
        {
            case "Light": return Light;
            case "Dark": return Dark;
            case "Custom": return LoadCustom();
            case "CustomDark":
            case "CustomLight":
                return LoadCustomVariant(normalized);
            default: return Dark;
        }
    }

    private static ThemeDefinition LoadCustom()
    {
        var custom = TryLoadCustom();
        if (custom != null) return custom;
        return Dark;
    }

    private static ThemeDefinition LoadCustomVariant(string name)
    {
        // "Custom Dark" / "Custom Light" load the custom theme.json, or fall back
        // to the matching base (Dark for Custom Dark, Light for Custom Light).
        var custom = TryLoadCustom();
        if (custom != null)
        {
            custom.Name = name;
            return custom;
        }
        var baseDef = name == "Custom Light" ? Light : Dark;
        var clone = Clone(baseDef);
        clone.Name = name;
        return clone;
    }

    private static ThemeDefinition? TryLoadCustom()
    {
        try
        {
            string path = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "easyDesktop", "theme.json");
            if (!File.Exists(path)) return null;
            string json = File.ReadAllText(path);
            var t = JsonSerializer.Deserialize<ThemeDefinition>(json);
            return t ?? null;
        }
        catch { return null; }
    }

    public static ThemeDefinition Clone(ThemeDefinition src)
    {
        var copy = new ThemeDefinition();
        copy.Name = src.Name;
        copy.WallTop = src.WallTop;
        copy.WallBottom = src.WallBottom;
        copy.CardGradTop = src.CardGradTop;
        copy.CardGradBottom = src.CardGradBottom;
        copy.TextPrimary = src.TextPrimary;
        copy.TextSecondary = src.TextSecondary;
        copy.TextSecondaryStrong = src.TextSecondaryStrong;
        copy.TextMuted = src.TextMuted;
        copy.HintText = src.HintText;
        copy.Accent = src.Accent;
        copy.SelectionBrush = src.SelectionBrush;
        copy.DisabledText = src.DisabledText;
        copy.ErrorText = src.ErrorText;
        copy.CheckText = src.CheckText;
        copy.CheckBoxCheckedBackground = src.CheckBoxCheckedBackground;
        copy.CheckBoxHoverBorder = src.CheckBoxHoverBorder;
        copy.ButtonBackground = src.ButtonBackground;
        copy.ButtonBorder = src.ButtonBorder;
        copy.ButtonHover = src.ButtonHover;
        copy.ButtonBorderHover = src.ButtonBorderHover;
        copy.ButtonPressed = src.ButtonPressed;
        copy.TextBoxBackground = src.TextBoxBackground;
        copy.TextBoxBorder = src.TextBoxBorder;
        copy.TextBoxFocusedBackground = src.TextBoxFocusedBackground;
        copy.CheckBoxBoxBackground = src.CheckBoxBoxBackground;
        copy.CheckBoxBoxBorder = src.CheckBoxBoxBorder;
        copy.ModeToggleCheckedBackground = src.ModeToggleCheckedBackground;
        copy.ModeToggleCheckedForeground = src.ModeToggleCheckedForeground;
        copy.ModeToggleHoverBackground = src.ModeToggleHoverBackground;
        copy.PanelBackground = src.PanelBackground;
        copy.PanelBorder = src.PanelBorder;
        copy.BindingBackground = src.BindingBackground;
        copy.BindingBorder = src.BindingBorder;
        copy.SettingsPanelBackground = src.SettingsPanelBackground;
        copy.SettingsPanelBorder = src.SettingsPanelBorder;
        copy.ToastBodyText = src.ToastBodyText;
        copy.DetailsBackground = src.DetailsBackground;
        copy.ProgressTrack = src.ProgressTrack;
        copy.CloseButtonForeground = src.CloseButtonForeground;
        copy.CloseButtonHoverBackground = src.CloseButtonHoverBackground;
        copy.CloseButtonPressedBackground = src.CloseButtonPressedBackground;
        copy.CloseButtonHoverForeground = src.CloseButtonHoverForeground;
        copy.CardBorder = src.CardBorder;
        return copy;
    }

    public static void SaveCustom(ThemeDefinition def)
    {
        try
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "easyDesktop");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, "theme.json");
            File.WriteAllText(path, JsonSerializer.Serialize(def, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }

    public static void Apply(ThemeDefinition def)
    {
        var r = Application.Current.Resources;
        r["WallTop"] = def.WallTop;
        r["WallBottom"] = def.WallBottom;
        r["WallTopBrush"] = new SolidColorBrush(def.WallTop);
        r["WallBottomBrush"] = new SolidColorBrush(def.WallBottom);
        r["CardGradTop"] = def.CardGradTop;
        r["CardGradBottom"] = def.CardGradBottom;
        r["CardGradTopBrush"] = new SolidColorBrush(def.CardGradTop);
        r["CardGradBottomBrush"] = new SolidColorBrush(def.CardGradBottom);
        r["TextPrimary"] = new SolidColorBrush(def.TextPrimary);
        r["TextSecondary"] = new SolidColorBrush(def.TextSecondary);
        r["TextSecondaryStrong"] = new SolidColorBrush(def.TextSecondaryStrong);
        r["TextMuted"] = new SolidColorBrush(def.TextMuted);
        r["HintText"] = new SolidColorBrush(def.HintText);
        r["Accent"] = new SolidColorBrush(def.Accent);
        r["SelectionBrush"] = new SolidColorBrush(def.SelectionBrush);
        r["DisabledText"] = new SolidColorBrush(def.DisabledText);
        r["ErrorText"] = new SolidColorBrush(def.ErrorText);
        r["CheckText"] = new SolidColorBrush(def.CheckText);
        r["CheckBoxCheckedBackground"] = new SolidColorBrush(def.CheckBoxCheckedBackground);
        r["CheckBoxHoverBorder"] = new SolidColorBrush(def.CheckBoxHoverBorder);
        r["ButtonBackground"] = new SolidColorBrush(def.ButtonBackground);
        r["ButtonBorder"] = new SolidColorBrush(def.ButtonBorder);
        r["ButtonHover"] = new SolidColorBrush(def.ButtonHover);
        r["ButtonBorderHover"] = new SolidColorBrush(def.ButtonBorderHover);
        r["ButtonPressed"] = new SolidColorBrush(def.ButtonPressed);
        r["TextBoxBackground"] = new SolidColorBrush(def.TextBoxBackground);
        r["TextBoxBorder"] = new SolidColorBrush(def.TextBoxBorder);
        r["TextBoxFocusedBackground"] = new SolidColorBrush(def.TextBoxFocusedBackground);
        r["CheckBoxBoxBackground"] = new SolidColorBrush(def.CheckBoxBoxBackground);
        r["CheckBoxBoxBorder"] = new SolidColorBrush(def.CheckBoxBoxBorder);
        r["ModeToggleCheckedBackground"] = new SolidColorBrush(def.ModeToggleCheckedBackground);
        r["ModeToggleCheckedForeground"] = new SolidColorBrush(def.ModeToggleCheckedForeground);
        r["ModeToggleHoverBackground"] = new SolidColorBrush(def.ModeToggleHoverBackground);
        r["PanelBackground"] = new SolidColorBrush(def.PanelBackground);
        r["PanelBorder"] = new SolidColorBrush(def.PanelBorder);
        r["BindingBackground"] = new SolidColorBrush(def.BindingBackground);
        r["BindingBorder"] = new SolidColorBrush(def.BindingBorder);
        r["SettingsPanelBackground"] = new SolidColorBrush(def.SettingsPanelBackground);
        r["SettingsPanelBorder"] = new SolidColorBrush(def.SettingsPanelBorder);
        r["ToastBodyText"] = new SolidColorBrush(def.ToastBodyText);
        r["DetailsBackground"] = new SolidColorBrush(def.DetailsBackground);
        r["ProgressTrack"] = new SolidColorBrush(def.ProgressTrack);
        r["CloseButtonForeground"] = new SolidColorBrush(def.CloseButtonForeground);
        r["CloseButtonHoverBackground"] = new SolidColorBrush(def.CloseButtonHoverBackground);
        r["CloseButtonPressedBackground"] = new SolidColorBrush(def.CloseButtonPressedBackground);
        r["CloseButtonHoverForeground"] = new SolidColorBrush(def.CloseButtonHoverForeground);
        r["CardBorder"] = new SolidColorBrush(def.CardBorder);
    }
}
