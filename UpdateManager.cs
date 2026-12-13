using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Principal;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;

namespace easyDesktop;

public sealed record UpdateInfo(string Version, string ReleaseUrl, string AssetUrl);

public static class UpdateManager
{
    private static readonly HttpClient _http = new HttpClient();
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    // Hard kill-switch. On every startup the app fetches
    //   https://raw.githubusercontent.com/shinsystuff/easyDesktop/main/killswitch.json
    // Format: { "minVersion": "2.0.0", "message": "Please update..." }
    // If the running version is below minVersion, the app shows the message
    // and exits. Edit this file on GitHub (no rebuild needed) to force updates.
    private const string KillSwitchUrl =
        "https://raw.githubusercontent.com/shinsystuff/easyDesktop/main/killswitch.json";

    public static async Task<(bool Blocked, string Message)> CheckKillSwitchAsync()
    {
        try
        {
            string json = await _http.GetStringAsync(KillSwitchUrl);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (!root.TryGetProperty("minVersion", out var mv)) return (false, "");
            string min = mv.GetString() ?? "";
            if (string.IsNullOrEmpty(min)) return (false, "");
            if (IsNewer(min, CurrentVersion)) // running version < minimum
            {
                string msg = root.TryGetProperty("message", out var m)
                    ? m.GetString() ?? "This version is no longer supported. Please update."
                    : "This version is no longer supported. Please update.";
                return (true, msg);
            }
        }
        catch { /* offline / 404 / parse error -> never block */ }
        return (false, "");
    }

    static UpdateManager()
    {
        _http.Timeout = Timeout;
        // GitHub API rejects requests without a User-Agent header (403).
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("easyDesktop/2.0.0");
        _http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
    }

    public static string CurrentVersion
    {
        get
        {
            try
            {
                var v = typeof(UpdateManager).Assembly.GetName().Version;
                if (v == null) return "2.0.0";
                // AssemblyVersion is Major.Minor.Build.Revision — trim trailing .0 parts beyond 3 segments
                var parts = new[] { v.Major, v.Minor, v.Build, v.Revision };
                return string.Join(".", parts.TakeWhile((p, i) => i < 3 || p != 0));
            }
            catch { return "2.0.0"; }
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
            string? installerUrl = null;
            if (root.TryGetProperty("assets", out var assets))
            {
                foreach (var asset in assets.EnumerateArray())
                {
                    var name = asset.GetProperty("name").GetString();
                    if (name == null) continue;
                    var downloadUrl = asset.GetProperty("browser_download_url").GetString() ?? "";
                    if (name.Contains("Install", StringComparison.OrdinalIgnoreCase))
                    {
                        installerUrl = downloadUrl;
                        break;
                    }
                    if (name?.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) == true && assetUrl == "")
                    {
                        assetUrl = downloadUrl;
                    }
                }
            }

            // Prefer installer asset; fall back to first exe
            if (installerUrl != null && installerUrl.Length > 0)
                assetUrl = installerUrl;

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

            // If the app is installed in Program Files, swapping the exe
            // requires elevation. Instead of silently self-elevating a
            // PowerShell helper (which fails UAC-cancel, blocks on the
            // unsafe-verb dialog, or races the running process), download
            // the *installer* so the user gets the standard Inno Setup flow.
            bool isInProgramFiles = currentExe.Contains(@"Program Files", StringComparison.OrdinalIgnoreCase);
            if (isInProgramFiles)
            {
                return await DownloadAndOpenInstallerAsync(assetUrl);
            }

            // Per-user install (e.g. AppData) — safe to swap in place.
            string tempExe = Path.Combine(Path.GetTempPath(), "easyDesktop.update.exe");

            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
            var bytes = await client.GetByteArrayAsync(assetUrl);
            await File.WriteAllBytesAsync(tempExe, bytes);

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

            ProcessStartInfo psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-ExecutionPolicy Bypass -WindowStyle Hidden -File \"{psFile}\"",
                UseShellExecute = true,
                CreateNoWindow = true,
            };

            Process.Start(psi);
            Application.Current.Shutdown();
            return true;
        }
        catch (Exception ex)
        {
            try { System.IO.File.AppendAllText(@"C:\tmp\vds.log", $"UPDATE FAILED: {ex}\n"); } catch { }
            return false;
        }
    }

    private static async Task<bool> DownloadAndOpenInstallerAsync(string assetUrl)
    {
        try
        {
            // assetUrl may be the raw exe (GitHub release asset) — for
            // Program Files installs we need the Inno Setup installer.
            // Detect: if the URL points to *_Install.exe we can use it
            // directly; otherwise try to find the installer asset from
            // the latest-release JSON. Fall back to opening the release
            // page so the user isn't stranded.
            string installerUrl = assetUrl;

            if (!assetUrl.Contains("Install", StringComparison.OrdinalIgnoreCase))
            {
                var info = await CheckAsync();
                if (info?.AssetUrl != null && info.AssetUrl.Length > 0)
                {
                    installerUrl = info.AssetUrl;
                }
                else
                {
                    // Couldn't locate an installer asset — open the release
                    // page so the user isn't stranded.
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = "https://github.com/shinsystuff/easyDesktop/releases/latest",
                        UseShellExecute = true
                    });
                    Application.Current.Shutdown();
                    return true;
                }
            }

            string tempDir = Path.Combine(Path.GetTempPath(), "easyDesktop_update");
            Directory.CreateDirectory(tempDir);
            string tempInstaller = Path.Combine(tempDir, "easyDesktop_Install.exe");

            // Remove any stale partial download from a previous attempt.
            if (File.Exists(tempInstaller))
            {
                try { File.Delete(tempInstaller); } catch { }
            }

            using var client = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
            var bytes = await client.GetByteArrayAsync(installerUrl);
            await File.WriteAllBytesAsync(tempInstaller, bytes);

            // Launch installer elevated (Inno Setup will prompt UAC itself).
            Process.Start(new ProcessStartInfo
            {
                FileName = tempInstaller,
                UseShellExecute = true,
                Verb = "runas"
            });
            Application.Current.Shutdown();
            return true;
        }
        catch (Exception ex)
        {
            try { System.IO.File.AppendAllText(@"C:\tmp\vds.log", $"INSTALLER DOWNLOAD FAILED: {ex}\n"); } catch { }
            return false;
        }
    }
}
