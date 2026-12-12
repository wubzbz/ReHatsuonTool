using System.IO;
using System.Text.Json;

namespace ReHatsuonTool.Models;

public class AppConfig
{
    public string? Ymm4Directory { get; set; }
    public string? YmmpFilePath { get; set; }
    public string? DetectedVersion { get; set; }
    public string? CharacterSettingsPath { get; set; }

    /// <summary>Keep a .bak copy of the project before appending voice items (off by default).</summary>
    public bool BackupBeforeAppend { get; set; }

    /// <summary>
    /// Keep AquesTalk accent marks (音声记号) in the generated hatsuon. On by default, so config
    /// files written by older versions — which never stored the key — keep the previous output.
    /// </summary>
    public bool IncludeAccentMarks { get; set; } = true;

    // Update checking
    public string? LatestVersion { get; set; }
    public DateTime? LastUpdateCheck { get; set; }

    private static readonly string ConfigPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Re-HatsuonTool",
        "config.json");

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static AppConfig Load()
    {
        try
        {
            var dir = Path.GetDirectoryName(ConfigPath);
            if (dir != null && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            if (File.Exists(ConfigPath))
            {
                var json = File.ReadAllText(ConfigPath);
                return JsonSerializer.Deserialize<AppConfig>(json, JsonOptions) ?? new AppConfig();
            }
        }
        catch { }
        return new AppConfig();
    }

    public void Save()
    {
        try
        {
            var dir = Path.GetDirectoryName(ConfigPath);
            if (dir != null && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            var json = JsonSerializer.Serialize(this, JsonOptions);

            // Write to a sibling file and swap it in, so a crash while saving cannot leave a
            // truncated config behind (which would silently reset every setting on next start).
            var tempPath = ConfigPath + ".tmp";
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, ConfigPath, overwrite: true);
        }
        catch { }
    }

    /// <summary>
    /// Returns true if at least 24 hours have passed since the last update check.
    /// </summary>
    public bool ShouldCheckForUpdate()
    {
        if (LastUpdateCheck == null) return true;
        return (DateTime.UtcNow - LastUpdateCheck.Value).TotalHours >= 24;
    }

    /// <summary>
    /// On first run there is no cached LatestVersion — seed it with the current version
    /// so the user isn't prompted to update immediately.
    /// </summary>
    public void InitializeVersionInfo(Version currentVersion)
    {
        // Only seed what is missing: a cached newer version must not be overwritten just because
        // the timestamp is absent.
        var changed = false;
        if (string.IsNullOrEmpty(LatestVersion))
        {
            LatestVersion = currentVersion.ToString(3);
            changed = true;
        }
        if (LastUpdateCheck == null)
        {
            LastUpdateCheck = DateTime.UtcNow;
            changed = true;
        }
        if (changed) Save();
    }
}
