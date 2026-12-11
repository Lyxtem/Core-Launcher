using Core.Launcher.Hosting.Logging;
using Microsoft.Win32;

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
/// <para>
/// The internal layer, for what the game's menu never exposes: engine console variables in the build's
/// NoRedist\DefaultEngine.ini [SystemSettings] (<see cref="EngineCvars"/>, written through
/// <see cref="PurchaseFlowConfig.Write(string, string, IReadOnlyList{ValueTuple{string, string}}, IReadOnlyList{string})"/>
/// and carried into the config pak by LauncherHost, the same route as the purchase page), plus Windows' own
/// high-performance GPU preference for the game exe (<see cref="ApplyGpuPreference"/>). Turning the switch off
/// removes both on the next launch: the cvar lines are deleted from DefaultEngine.ini (and so from the pak built
/// from it) and the GPU preference value is deleted when it is exactly the one written here. The
/// [ScalabilityGroups] profile above stays as the player last had it, with its one-time backup beside the file.
/// </para>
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

    /// <summary>The DefaultEngine.ini section engine console variables are set in.</summary>
    public const string EngineSection = "SystemSettings";

    /// <summary>
    /// The internal layer's engine console variables, set in [SystemSettings] of the build's
    /// NoRedist\DefaultEngine.ini. Every one is a stock UE4 cvar of the 8.51 era (UE 4.22/4.23) that only removes
    /// cosmetic rendering cost: none touches view distance, player models or anything that decides who sees whom,
    /// so nobody gains an advantage beyond the frame rate the switch exists for. A few (bloom, motion blur) are
    /// also driven by the post-process scalability group, already at its floor through
    /// <see cref="ScalabilityKeys"/>; pinning them here keeps them off even if the player raises that group in the
    /// menu mid-session. Deliberately left out: foliage.DensityScale (instanced foliage can be cover, removing it
    /// would change what a player can hide behind), r.ViewDistanceScale (it shortens how far players render),
    /// r.TonemapperQuality (it changes the whole image's colour, not just its cost) and the Niagara/particle-light
    /// quality cvars, whose presence in 8.51 is not verified.
    /// </summary>
    public static readonly IReadOnlyList<(string Key, string Value)> EngineCvars =
    [
        // Bloom: the glow pass around bright objects. Pure post-process cost on an integrated GPU.
        ("r.BloomQuality", "0"),
        // Motion blur: the per-object blur pass. Off also keeps fast camera turns readable.
        ("r.MotionBlurQuality", "0"),
        // Depth of field: the focus blur pass, mostly seen in menus and emotes.
        ("r.DepthOfFieldQuality", "0"),
        // Screen-space reflections: one of the dearest passes on integrated graphics; water and floors
        // fall back to the cheaper reflection capture the game already ships.
        ("r.SSR.Quality", "0"),
        // Lens flare: the sun glare sprites. Cosmetic only.
        ("r.LensFlareQuality", "0"),
        // Chromatic aberration: the colour fringing at the screen edges. Cosmetic only.
        ("r.SceneColorFringeQuality", "0"),
        // Refraction: the see-through distortion pass (water edges, some cosmetics).
        ("r.RefractionQuality", "0"),
        // Landscape grass density. The grass blades are thousands of instanced quads an integrated GPU
        // shades every frame; the foliage scalability group is already at its floor, this finishes it.
        // Trees and props are static meshes, not grass, and stay.
        ("grass.DensityScale", "0"),
        // Static-mesh LOD distance: below 1, buildings and props swap to their simpler models sooner.
        // Player characters are skeletal meshes and are not affected.
        ("r.StaticMeshLODDistanceScale", "0.5"),
        // Texture streaming pool, in MB: a smaller pool stops a low-RAM laptop thrashing as textures
        // stream in, at the price of blurrier textures for a moment longer.
        ("r.Streaming.PoolSize", "512"),
    ];

    /// <summary>
    /// Writes the internal layer's cvars into the build's NoRedist\DefaultEngine.ini, or removes them when
    /// <paramref name="enabled"/> is false, so turning the switch off leaves nothing behind on the next launch.
    /// LauncherHost calls this before building the config pak from that file, so the pak carries the same state.
    /// Never fails the launch.
    /// </summary>
    public static void ApplyEngineConfig(string engineIniPath, bool enabled, LogChannel log)
    {
        try
        {
            var wrote = enabled
                ? PurchaseFlowConfig.Write(engineIniPath, EngineSection, EngineCvars)
                : PurchaseFlowConfig.Write(engineIniPath, EngineSection, [], [.. EngineCvars.Select(cvar => cvar.Key)]);
            if (wrote)
            {
                log.Write(enabled
                    ? "(launcher) Performance mode: internal engine profile written to DefaultEngine.ini"
                    : "(launcher) Performance mode off: internal engine profile removed from DefaultEngine.ini");
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log.Write($"(launcher) Performance mode could not write {engineIniPath}: {ex.Message}");
        }
    }

    /// <summary>Where Windows keeps each program's GPU preference; per-user, so no admin is needed.</summary>
    public const string GpuPreferencesKey = @"Software\Microsoft\DirectX\UserGpuPreferences";

    /// <summary>The value Windows reads as "high performance GPU" for a program.</summary>
    public const string HighPerformanceGpu = "GpuPreference=2;";

    /// <summary>
    /// Whether a stored GPU preference is exactly the one <see cref="ApplyGpuPreference"/> writes, and so is
    /// this launcher's to remove when the switch goes off. A value the player set themselves in Windows'
    /// Graphics settings (a different preference, or extra flags beside it) is theirs and stays.
    /// </summary>
    internal static bool IsOursToRemove(string? stored) =>
        string.Equals(stored?.Trim(), HighPerformanceGpu, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Points Windows at the high-performance GPU for the game exe (HKCU, no admin): on a laptop with two
    /// graphics chips the game can otherwise start on the weak one without the player ever knowing. Idempotent,
    /// and reversible: with <paramref name="enabled"/> false the value is deleted, but only when it is exactly
    /// the one written here (<see cref="IsOursToRemove"/>). Never fails the launch.
    /// </summary>
    public static void ApplyGpuPreference(string executable, bool enabled, LogChannel log)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(GpuPreferencesKey, writable: true);
            if (key is null)
            {
                return;
            }

            if (enabled)
            {
                if (!IsOursToRemove(key.GetValue(executable) as string))
                {
                    key.SetValue(executable, HighPerformanceGpu, RegistryValueKind.String);
                    log.Write("(launcher) Performance mode: Windows GPU preference set to high performance for the game");
                }
            }
            else if (IsOursToRemove(key.GetValue(executable) as string))
            {
                key.DeleteValue(executable, throwOnMissingValue: false);
                log.Write("(launcher) Performance mode off: Windows GPU preference for the game removed");
            }
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            log.Write($"(launcher) Performance mode could not set the Windows GPU preference: {ex.Message}");
        }
    }
}
