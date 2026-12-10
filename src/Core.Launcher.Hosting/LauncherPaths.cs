namespace Core.Launcher.Hosting;

public sealed class LauncherPaths
{
    public LauncherPaths(string root)
    {
        Root = root;
    }

    public static LauncherPaths Default { get; } = CreateDefault();

    private static LauncherPaths CreateDefault()
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var root = Path.Combine(local, "RiftWing");
        MigrateLegacyFolder(Path.Combine(local, "Core-Launcher"), root);
        return new LauncherPaths(root);
    }

    /// <summary>
    /// One-time copy of the pre-RiftWing data folder (%LOCALAPPDATA%\Core-Launcher) into the RiftWing one, so
    /// settings, downloads, backend data and logs carry over. Copies, never moves: the old folder stays as a
    /// rollback. Runs before anything reads settings (both the launcher and the CLI resolve paths through
    /// <see cref="Default"/> first) and never blocks startup: any failure just leaves a fresh folder.
    /// </summary>
    private static void MigrateLegacyFolder(string legacy, string root)
    {
        try
        {
            if (Directory.Exists(root) || !Directory.Exists(legacy))
            {
                return;
            }

            foreach (var file in Directory.EnumerateFiles(legacy, "*", SearchOption.AllDirectories))
            {
                try
                {
                    var target = Path.Combine(root, Path.GetRelativePath(legacy, file));
                    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                    File.Copy(file, target, overwrite: false);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    // One locked or unreadable file must not lose the rest of the migration.
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Migration is best-effort; startup continues with whatever is in the new folder.
        }
    }

    public string Root { get; }

    public string Settings => Path.Combine(Root, "settings.json");

    public string ReleaseDlls => Path.Combine(Root, "Dlls", "Release");

    public string LocalDlls => Path.Combine(Root, "Dlls", "Local");

    public string Runtime => Path.Combine(Root, "Runtime");

    public string Backend => Path.Combine(Root, "Backend");

    public string BackendVersions => Path.Combine(Backend, "versions");

    /// <summary>The managed backend's accounts and profiles; shared by every installed version.</summary>
    public string BackendData => Path.Combine(Backend, "data");

    /// <summary>Core-ServerAssets' last good manifest (<see cref="Components.ServerAssets"/>).</summary>
    public string ServerAssets => Path.Combine(Root, "ServerAssets");

    public string Logs => Path.Combine(Root, "Logs");

    public string CoreLogs => Path.Combine(Logs, "Core");

    /// <summary>Fortnite's own folder (FPaths::GameUserDir), whatever the launcher's is: its Saved folders are here.</summary>
    public string GameUserDir { get; init; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FortniteGame");

    /// <summary>The servers' saved folder (<see cref="Processes.ServerConfig"/>).</summary>
    public string ServerSaved => Path.Combine(GameUserDir, "Saved_" + Processes.ServerConfig.SavedDirSuffix);
}
