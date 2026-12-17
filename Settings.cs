using System.IO;
using System.Text.Json;

namespace easyDesktop;

public sealed class BindingSettings
{
    public bool Enabled { get; set; } = true;
    public bool Ctrl { get; set; }
    public bool Alt { get; set; }
    public bool Shift { get; set; }
    public bool Win { get; set; }
    public bool Suppress { get; set; } = true;
    public string KeyDisplay { get; set; } = "(none)";
    public uint Vk { get; set; }
    public List<uint> VkSequence { get; set; } = new();
    public bool ToggleStudy { get; set; }
}

    public sealed class AppSettings
    {
        public List<BindingSettings> Bindings { get; set; } = new();
        public int MaxDesktops { get; set; } = 2;
        public bool WarnOnSwitch { get; set; } = true;
        public bool SoundOnNotify { get; set; } = true;
        public bool AutoCloseStudy { get; set; } = true;
        public bool StudyMode { get; set; }
        public bool ShowToasts { get; set; } = true;
        public bool SettingsOpen { get; set; }
        public string Theme { get; set; } = "Dark";
        public bool ThemesOpen { get; set; }
    }

public static class SettingsStore
{
    public static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "easyDesktop", "settings.json");

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static AppSettings? Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return null;
            return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), Options);
        }
        catch (Exception ex)
        {
            VirtualDesktops.Log($"Load settings failed: {ex.Message}");
            return null;
        }
    }

    public static void Save(AppSettings settings)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(settings, Options));
        }
        catch (Exception ex)
        {
            VirtualDesktops.Log($"Save settings failed: {ex.Message}");
        }
    }
}
