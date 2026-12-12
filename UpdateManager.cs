using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;

namespace easyDesktop;

public sealed record UpdateInfo(string Version, string ReleaseUrl, string AssetUrl);

public static class UpdateManager
{
    private static readonly HttpClient _http = new HttpClient();
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    static UpdateManager()
    {
        _http.Timeout = Timeout;
    }

    public static string CurrentVersion
    {
        get
        {
            try
            {
                var v = typeof(UpdateManager).Assembly.GetName().Version;
                return v?.ToString() ?? "0.0.0";
            }
            catch { return "0.0.0"; }
        }
    }

    public static async Task<UpdateInfo?> CheckAsync()
    {
        try
        {
            string json = await _http.GetStringAsync("https://api.github.com/repos/shinsystuff/easyDesktop/releases/latest");
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var tag = root.GetProperty("tag_name").GetString();
            var url = root.GetProperty("html_url").GetString();
            if (string.IsNullOrEmpty(tag)) return null;

            string assetUrl = "";
            if (root.TryGetProperty("assets", out var assets))
            {
                foreach (var asset in assets.EnumerateArray())
                {
                    var name = asset.GetProperty("name").GetString();
                    if (name?.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) == true)
                    {
                        assetUrl = asset.GetProperty("browser_download_url").GetString() ?? "";
                        break;
                    }
                }
            }

            return new UpdateInfo(tag.TrimStart('v'), url ?? "", assetUrl);
        }
        catch
        {
            return null;
        }
    }

    public static bool IsNewer(string current, string latest)
    {
        if (string.IsNullOrEmpty(current) || string.IsNullOrEmpty(latest)) return false;
        var c = Version.Parse(current).ToString().Split('.').Select(int.Parse).ToArray();
        var l = Version.Parse(latest).ToString().Split('.').Select(int.Parse).ToArray();
        int n = Math.Max(c.Length, l.Length);
        for (int i = 0; i < n; i++)
        {
            int cv = i < c.Length ? c[i] : 0;
            int lv = i < l.Length ? l[i] : 0;
            if (lv != cv) return lv > cv;
        }
        return false;
    }

    public static async Task<bool> DownloadAndInstallAsync(string assetUrl)
    {
        try
        {
            string currentExe = Environment.ProcessPath ?? "";
            if (string.IsNullOrEmpty(currentExe) || !File.Exists(currentExe)) return false;

            string tempExe = Path.Combine(Path.GetTempPath(), "easyDesktop.update.exe");

            // Download new exe to temp
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
            var bytes = await client.GetByteArrayAsync(assetUrl);
            await File.WriteAllBytesAsync(tempExe, bytes);

            // PowerShell: wait for THIS process to exit, replace exe, restart
            int pid = Environment.ProcessId;
            string psScript = $@"
# Wait for the current app process ({pid}) to exit
do {{
    Start-Sleep -Milliseconds 500
}} while (Get-Process -Id {pid} -ErrorAction SilentlyContinue)

# Replace the running exe with the new one
Move-Item -Force -Path '{tempExe.Replace("'", "''")}' -Destination '{currentExe.Replace("'", "''")}'

# Restart easyDesktop
Start-Process -FilePath '{currentExe.Replace("'", "''")}' -WindowStyle Normal
";

            string psFile = Path.Combine(Path.GetTempPath(), $"easyDesktop_update_{Guid.NewGuid():N}.ps1");
            await File.WriteAllTextAsync(psFile, psScript);

            // Launch the updater and exit this app
            Process.Start(new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-ExecutionPolicy Bypass -WindowStyle Hidden -File \"{psFile}\"",
                UseShellExecute = true,
                CreateNoWindow = true,
            });

            Application.Current.Shutdown();
            return true;
        }
        catch (Exception ex)
        {
            try { System.IO.File.AppendAllText(@"C:\tmp\vds.log", $"UPDATE FAILED: {ex}\n"); } catch { }
            return false;
        }
    }
}