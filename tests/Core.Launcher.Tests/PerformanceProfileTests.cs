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

    [Fact]
    public void The_engine_cvars_are_unique_and_none_touches_view_distance()
    {
        var keys = PerformanceProfile.EngineCvars.Select(cvar => cvar.Key).ToList();

        Assert.Equal(keys.Count, keys.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        // The internal layer only removes cosmetic cost: nothing that decides who sees whom.
        Assert.DoesNotContain("r.ViewDistanceScale", keys);
        Assert.DoesNotContain("foliage.DensityScale", keys);
        Assert.Contains("grass.DensityScale", keys);
        Assert.All(PerformanceProfile.EngineCvars, cvar =>
            Assert.True(double.TryParse(cvar.Value, System.Globalization.CultureInfo.InvariantCulture, out _)));
    }

    [Fact]
    public void The_engine_profile_merges_beside_the_identity_section_and_comes_back_out()
    {
        var existing = "[OnlineSubsystemMcp.OnlineIdentityMcp]\r\nRedirectUrl=127.0.0.1:5595\r\n";

        var on = PurchaseFlowConfig.Merge(existing, PerformanceProfile.EngineSection, PerformanceProfile.EngineCvars);

        Assert.Contains("RedirectUrl=127.0.0.1:5595", on);
        Assert.Contains("[SystemSettings]", on);
        Assert.Contains("r.BloomQuality=0", on);
        Assert.Contains("grass.DensityScale=0", on);
        // Merging again changes nothing.
        Assert.Equal(on, PurchaseFlowConfig.Merge(on, PerformanceProfile.EngineSection, PerformanceProfile.EngineCvars));

        var off = PurchaseFlowConfig.Merge(on, PerformanceProfile.EngineSection, [],
            [.. PerformanceProfile.EngineCvars.Select(cvar => cvar.Key)]);

        Assert.Contains("RedirectUrl=127.0.0.1:5595", off);
        Assert.DoesNotContain("r.BloomQuality", off);
        Assert.DoesNotContain("grass.DensityScale", off);
    }

    [Theory]
    [InlineData("GpuPreference=2;", true)]
    [InlineData("gpupreference=2;", true)]
    [InlineData("GpuPreference=1;", false)]
    [InlineData("GpuPreference=2;AppStatus=0;", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Only_the_gpu_preference_this_launcher_wrote_is_removed(string? stored, bool ours)
    {
        Assert.Equal(ours, PerformanceProfile.IsOursToRemove(stored));
    }
}
