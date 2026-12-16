using PVZGodotZP.Core;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

public class GameDataTests
{
    [Fact]
    public void EmbeddedBaseline_HasExpectedTableSizes()
    {
        var data = GameDataLoader.LoadEmbedded();

        Assert.Equal("1.0.0.1051", data.VersionProfile);
        Assert.Equal(49, data.Plants.Count);
        Assert.Equal(33, data.Zombies.Count);
        Assert.Equal(50, data.Waves.Count);
        Assert.Equal(50, data.Levels.Count);
    }

    [Fact]
    public void Peashooter_MatchesBaselineNumbers()
    {
        var plant = GameDataLoader.LoadEmbedded().GetPlant(0);

        Assert.Equal("PEASHOOTER", plant.Id);
        Assert.Equal(100, plant.Cost);
        Assert.Equal(750, plant.RechargeTicks);
        Assert.Equal(150, plant.LaunchRateTicks);
        Assert.Equal(20, plant.Damage);
        Assert.Equal(300, plant.Health);
        Assert.True(plant.IsShooter);
    }

    [Fact]
    public void KeyPlantValues_AreStable()
    {
        var data = GameDataLoader.LoadEmbedded();

        Assert.Equal(4000, data.GetPlant("WALL_NUT").Health);
        Assert.Equal(3000, data.GetPlant("WALL_NUT").RechargeTicks);
        Assert.Equal(8000, data.GetPlant("TALL_NUT").Health);
        Assert.Equal(5000, data.GetPlant("CHERRY_BOMB").RechargeTicks);
        Assert.Equal(5000, data.GetPlant("COB_CANNON").RechargeTicks);
        Assert.Equal(0, data.GetPlant("PUFF_SHROOM").Cost);
        Assert.Equal(49, data.Plants.Count);
    }

    [Fact]
    public void CooldownTiers_ArePresent()
    {
        var data = GameDataLoader.LoadEmbedded();
        var recharges = data.Plants.Select(p => p.RechargeTicks).ToHashSet();

        Assert.Contains(750, recharges);
        Assert.Contains(3000, recharges);
        Assert.Contains(5000, recharges);
    }

    [Fact]
    public void KeyZombieHealth_MatchesBaseline()
    {
        var data = GameDataLoader.LoadEmbedded();

        Assert.Equal(270, data.GetZombie("ZOMBIE").BodyHealth);
        Assert.Equal(370, data.GetZombie("CONEHEAD_ZOMBIE").HelmetHealth);
        Assert.Equal(1100, data.GetZombie("BUCKETHEAD_ZOMBIE").HelmetHealth);
        Assert.Equal(500, data.GetZombie("POLE_VAULTING_ZOMBIE").BodyHealth);
        Assert.Equal(3000, data.GetZombie("GARGANTUAR").BodyHealth);
    }

    [Fact]
    public void WaveTable_MatchesBaselineEndpoints()
    {
        var data = GameDataLoader.LoadEmbedded();

        Assert.Equal(4, data.Waves[0]); // Ghidra 0x6A34E8: 1-1 has 4 waves, not the old placeholder 5.
        Assert.Equal(20, data.Waves[9]);
        Assert.Equal(30, data.Waves[49]);
    }

    [Fact]
    public void Level1_UsesSpecialStartingSun()
    {
        var data = GameDataLoader.LoadEmbedded();

        Assert.Equal(150, data.GetLevel(1).StartingSun);
        Assert.Equal(1, data.GetLevel(1).AvailableSeedCount);
        Assert.Equal(4, data.GetLevel(1).WaveCount); // Ghidra: 1-1 is 4 waves (1/1/1/2 zombies).
        Assert.Equal(TerrainKind.Day, data.GetLevel(1).Background);
        Assert.Equal(50, data.GetLevel(2).StartingSun);
        // Product r52: no tutorial; compensated for 1-2's 2s longer sod prelude so the
        // first wave still enters at the ordinary 26.38s overall time (1038 + 1600 ticks).
        Assert.Equal(1600, data.GetLevel(2).FirstWaveCountdownTicks);
        Assert.Equal(2, data.GetLevel(2).AvailableSeedCount);
    }

    [Fact]
    public void Validation_DerivesCountsFromCatalogAndAllowsGrowth()
    {
        var data = GameDataLoader.LoadEmbedded();
        var plants = data.Plants.Append(new PlantDef
        {
            SeedIndex = data.Plants.Count,
            Id = "SYNTHETIC_TEST_PLANT",
            RechargeTicks = 750,
            Health = 300,
            Subclass = 1,
            LaunchRateTicks = 150,
            Damage = 20,
            Projectile = "PEA",
        }).ToList();
        var zombies = data.Zombies.Append(new ZombieDef
        {
            TypeIndex = data.Zombies.Count,
            Id = "SYNTHETIC_TEST_ZOMBIE",
            Value = 1,
            StartingLevel = 1,
            FirstAllowedWave = 1,
            PickWeight = 1,
            BodyHealth = 270,
        }).ToList();
        var waves = data.Waves.Append(5).ToList();
        var extended = new GameData(data.VersionProfile, plants, zombies, data.Levels, waves);

        GameDataLoader.Validate(extended);
        Assert.Equal(50, extended.Plants.Count);
        Assert.Equal(34, extended.Zombies.Count);
        Assert.Equal(51, extended.Waves.Count);
    }

    [Fact]
    public void Validation_AllowsCatalogsSmallerThanTheBaseline_AndRejectsOutOfRangeIndices()
    {
        var data = GameDataLoader.LoadEmbedded();
        var level = data.GetLevel(1);
        level.Definition.NextLevel = string.Empty;
        var tiny = new GameData(
            data.VersionProfile,
            data.Plants.Take(2).ToList(),
            data.Zombies.Take(2).ToList(),
            new[] { level },
            new[] { data.Waves[0] });

        GameDataLoader.Validate(tiny);
        Assert.Equal(2, tiny.Plants.Count);
        Assert.Equal(2, tiny.Zombies.Count);
        Assert.Single(tiny.Waves);

        var badPlants = data.Plants.Take(48)
            .Append(new PlantDef { SeedIndex = 49, Id = "OUT_OF_RANGE_PLANT", RechargeTicks = 750, Health = 300 })
            .ToList();
        var badPlantData = new GameData(data.VersionProfile, badPlants, data.Zombies, data.Levels, data.Waves);
        var plantError = Assert.Throws<GameDataValidationException>(() => GameDataLoader.Validate(badPlantData));
        Assert.Contains(plantError.Errors, error => error.Contains("seedIndex", StringComparison.Ordinal) &&
                                                    error.Contains("OUT_OF_RANGE_PLANT", StringComparison.Ordinal));

        var badZombies = data.Zombies.Take(32)
            .Append(new ZombieDef { TypeIndex = 33, Id = "OUT_OF_RANGE_ZOMBIE", Value = 1, StartingLevel = 1, PickWeight = 1, BodyHealth = 270 })
            .ToList();
        var badZombieData = new GameData(data.VersionProfile, data.Plants, badZombies, data.Levels, data.Waves);
        var zombieError = Assert.Throws<GameDataValidationException>(() => GameDataLoader.Validate(badZombieData));
        Assert.Contains(zombieError.Errors, error => error.Contains("typeIndex", StringComparison.Ordinal) &&
                                                    error.Contains("OUT_OF_RANGE_ZOMBIE", StringComparison.Ordinal));
    }

    [Fact]
    public void Validation_RejectsWaveMismatch()
    {
        var data = GameDataLoader.LoadEmbedded();
        var levels = data.Levels.Select(l => l.Index == 1
            ? new LevelDef { Index = l.Index, Id = l.Id, Area = l.Area, Sub = l.Sub, Background = l.Background, Rows = l.Rows, WaveCount = 99, StartingSun = l.StartingSun, FirstWaveCountdownTicks = l.FirstWaveCountdownTicks, AvailableSeedCount = l.AvailableSeedCount }
            : l).ToList();
        var broken = new GameData(data.VersionProfile, data.Plants, data.Zombies, levels, data.Waves);

        var ex = Assert.Throws<GameDataValidationException>(() => GameDataLoader.Validate(broken));
        Assert.Contains(ex.Errors, e => e.Contains("waveCount", StringComparison.Ordinal));
    }

    [Fact]
    public void Merge_OverlayWinsByStableId()
    {
        var data = GameDataLoader.LoadEmbedded();
        var peashooter = data.GetPlant(0);
        var overlayPlants = data.Plants.Select(p => p.SeedIndex == 0
            ? new PlantDef
            {
                SeedIndex = p.SeedIndex,
                Id = p.Id,
                Cost = 999,
                RechargeTicks = p.RechargeTicks,
                Subclass = p.Subclass,
                LaunchRateTicks = p.LaunchRateTicks,
                Health = p.Health,
                Damage = p.Damage,
                Projectile = p.Projectile,
            }
            : p).ToList();
        var overlay = new GameData(data.VersionProfile, overlayPlants, data.Zombies, data.Levels, data.Waves);

        var merged = GameDataLoader.Merge(data, overlay);

        Assert.Equal(999, merged.GetPlant(0).Cost);
        Assert.Equal(peashooter.RechargeTicks, merged.GetPlant(0).RechargeTicks);
        Assert.Equal(49, merged.Plants.Count);
    }

    [Fact]
    public void LoadFromDirectory_ThrowsWhenFilesMissing()
    {
        var empty = Path.Combine(Path.GetTempPath(), "pvz-empty-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(empty);
        try
        {
            Assert.Throws<FileNotFoundException>(() => GameDataLoader.LoadFromDirectory(empty));
        }
        finally
        {
            Directory.Delete(empty, true);
        }
    }
}
