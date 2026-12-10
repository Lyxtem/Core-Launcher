using Core.Launcher.Hosting.Processes;

namespace Core.Launcher.Tests;

// RiftWing's performance mode: the low graphics profile merges into GameUserSettings.ini without touching the
// player's other settings.
public sealed class PerformanceProfileTests
{
    [Fact]
    public void An_empty_file_gains_the_whole_section()
    {
        var merged = PerformanceProfile.Merge("");

        Assert.Contains("[ScalabilityGroups]", merged);
        Assert.Contains("sg.ResolutionQuality=65.000000", merged);
        Assert.Contains("sg.ShadowQuality=0", merged);
        Assert.Contains("sg.ViewDistanceQuality=1", merged);
    }

    [Fact]
    public void Existing_keys_are_replaced_and_other_settings_kept()
    {
        var existing = "[/Script/FortniteGame.FortGameUserSettings]\r\nResolutionSizeX=1920\r\n" +
            "[ScalabilityGroups]\r\nsg.ResolutionQuality=100.000000\r\nsg.ShadowQuality=3\r\n" +
            "[Other]\r\nKeep=Me\r\n";

        var merged = PerformanceProfile.Merge(existing);

        Assert.Contains("ResolutionSizeX=1920", merged);
        Assert.Contains("sg.ResolutionQuality=65.000000", merged);
        Assert.DoesNotContain("sg.ResolutionQuality=100.000000", merged);
        Assert.Contains("sg.ShadowQuality=0", merged);
        Assert.Contains("sg.EffectsQuality=0", merged);
        Assert.Contains("Keep=Me", merged);
        // The added keys land inside [ScalabilityGroups], before the next section.
        Assert.True(merged.IndexOf("sg.EffectsQuality=0", StringComparison.Ordinal) <
            merged.IndexOf("[Other]", StringComparison.Ordinal));
    }

    [Fact]
    public void Merging_twice_changes_nothing_the_second_time()
    {
        var once = PerformanceProfile.Merge("[ScalabilityGroups]\r\nsg.ShadowQuality=3\r\n");

        Assert.Equal(once, PerformanceProfile.Merge(once));
    }
}
