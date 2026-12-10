using Core.Launcher.Hosting.Logging;

namespace Core.Launcher.Hosting.Processes;

/// <summary>
/// RiftWing's performance mode for PCs with integrated graphics (laptops especially): before the client starts,
/// merges a low-cost graphics profile into the game's own GameUserSettings.ini, the one loose .ini a cooked build
/// loads from Saved\Config. Epic's own performance mode only arrived in Chapter 2, so on Chapter 1 builds like
/// 8.51 this profile is how a modest laptop gets playable frame rates: everything low, shadows and effects off,
/// view distance kept at medium so matches stay readable, and 3D resolution at 65%, the single biggest lever on
/// an integrated GPU. Only the scalability keys are touched; resolution, fullscreen, keybinds and everything
/// else the player set stay as they are. The file as found is backed up once, next to itself, before the first
/// merge. Never fails the launch.
/// </summary>
public static class PerformanceProfile
{
    /// <summary>The scalability keys performance mode sets, in the game's [ScalabilityGroups] section.</summary>
    public static readonly IReadOnlyDictionary<string, string> ScalabilityKeys = new Dictionary<string, string>
    {
        ["sg.ResolutionQuality"] = "65.000000",
        ["sg.ViewDistanceQuality"] = "1",
        ["sg.AntiAliasingQuality"] = "0",
        ["sg.ShadowQuality"] = "0",
        ["sg.PostProcessQuality"] = "0",
        ["sg.TextureQuality"] = "0",
        ["sg.EffectsQuality"] = "0",
        ["sg.FoliageQuality"] = "0",
    };

    /// <summary>Where Fortnite keeps the settings this profile merges into.</summary>
    public static string SettingsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "FortniteGame", "Saved", "Config", "WindowsClient", "GameUserSettings.ini");

    /// <summary>Applies the profile to the game's settings file, creating it when the game hasn't yet.</summary>
    public static void Apply(LogChannel log) => Apply(SettingsPath, log);

    internal static void Apply(string path, LogChannel log)
    {
        try
        {
            var existing = File.Exists(path) ? File.ReadAllText(path) : "";
            var merged = Merge(existing);
            if (merged == existing)
            {
                return;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var backup = path + ".riftwing-backup";
            if (existing.Length > 0 && !File.Exists(backup))
            {
                File.WriteAllText(backup, existing);
            }

            File.WriteAllText(path, merged);
            log.Write("(launcher) Performance mode: low graphics profile applied for integrated graphics");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log.Write($"(launcher) Performance mode could not write {path}: {ex.Message}");
        }
    }

    /// <summary>
    /// The settings file with the profile's keys set in [ScalabilityGroups]: existing keys keep their place with
    /// new values, missing keys join the section, and a file without the section gains it at the end. Every
    /// other line is kept exactly as found.
    /// </summary>
    internal static string Merge(string existing)
    {
        var lines = existing.Replace("\r\n", "\n").Split('\n').ToList();
        var remaining = new Dictionary<string, string>(ScalabilityKeys);
        var inSection = false;
        var sectionEnd = -1;

        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i].Trim();
            if (line.StartsWith('['))
            {
                if (inSection)
                {
                    sectionEnd = i;
                    break;
                }

                inSection = line.Equals("[ScalabilityGroups]", StringComparison.OrdinalIgnoreCase);
                continue;
            }

            if (!inSection)
            {
                continue;
            }

            var equals = line.IndexOf('=');
            if (equals > 0 && remaining.Remove(line[..equals].Trim(), out var value))
            {
                lines[i] = $"{line[..equals].Trim()}={value}";
            }
        }

        if (remaining.Count == 0)
        {
            return string.Join("\r\n", lines);
        }

        var additions = remaining.Select(pair => $"{pair.Key}={pair.Value}").ToList();
        if (sectionEnd >= 0)
        {
            lines.InsertRange(sectionEnd, additions);
        }
        else if (inSection)
        {
            lines.AddRange(additions);
        }
        else
        {
            if (lines.Count > 0 && lines[^1].Length > 0)
            {
                lines.Add("");
            }

            lines.Add("[ScalabilityGroups]");
            lines.AddRange(additions);
        }

        return string.Join("\r\n", lines);
    }
}
