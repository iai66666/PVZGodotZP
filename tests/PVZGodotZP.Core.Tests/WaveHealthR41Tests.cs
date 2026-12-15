using System.Linq;
using PVZGodotZP.Actors;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r41 wave-health data contract: Board::TotalZombiesHealthInWave skips ZOMBIE_BUNGEE.
/// The exclusion lives on actor data (Z_21) and is transported by ActorSnapshot for the
/// real LevelRuntime sum; formula tests live in ArmorR41Tests, integration ones in
/// src/Dev/WaveHealthR41Probe.cs.
/// </summary>
public sealed class WaveHealthR41Tests
{
    [Fact]
    public void ExcludeFromWaveHealth_IsDeclaredOnlyByBungeeActorData()
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var flagged = catalog.Zombies.Where(zombie => zombie.ExcludeFromWaveHealth).ToArray();

        var bungee = Assert.Single(flagged);
        Assert.Equal("Z_21", bungee.Id);
        Assert.Equal("BUNGEE_ZOMBIE", bungee.LegacyId);
        Assert.Equal(20, bungee.LegacyIndex);
        Assert.True(bungee.ExcludeFromWaveHealth);
    }

    [Fact]
    public void OrdinaryZombies_DoNotDeclareWaveHealthExclusion()
    {
        var catalog = ActorCatalog.LoadEmbedded();

        Assert.False(catalog.Get("Z_01").ExcludeFromWaveHealth);
        Assert.False(catalog.Get("Z_02").ExcludeFromWaveHealth); // cone: body + helmet count
        Assert.False(catalog.Get("Z_03").ExcludeFromWaveHealth); // bucket: body + helmet count
        Assert.False(catalog.Get("Z_06").ExcludeFromWaveHealth); // newspaper: 20% shield counts
        Assert.False(catalog.Get("Z_07").ExcludeFromWaveHealth); // screen door: 20% shield counts
    }
}
