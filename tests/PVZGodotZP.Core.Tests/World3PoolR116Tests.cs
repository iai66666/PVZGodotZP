using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>r116 world-3 step 1 (3-1): pool water rows, two-layer LilyPad occupancy data and
/// the v3 data template. Pure data/rule tests; the real-window + LevelRuntime probe is
/// R116World3PoolProbe (src/Dev).</summary>
public class World3PoolR116Tests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    [Fact]
    public void WaterRows_FollowStageHasPool_PoolAndFog_Rows2And3()
    {
        // r141: original Board::StageHasPool (Board.cpp 8734-8737) = BACKGROUND_3_POOL OR
        // BACKGROUND_4_FOG; PickBackground gives rows 2/3 PLANTROW_POOL for both (1054-1062),
        // and Board::DrawBackdrop guards PoolEffectDraw with StageHasPool() (5935-5937).
        // The old r116 expectation that Fog has no water row was the legacy-fog shortcut and is
        // wrong for the original; fog rows 2/3 are water exactly like pool rows 2/3.
        foreach (var terrain in new[] { TerrainKind.Pool, TerrainKind.Fog })
        {
            Assert.True(BoardGeometry.HasPool(terrain));
            Assert.True(BoardGeometry.IsWaterRow(terrain, 2));
            Assert.True(BoardGeometry.IsWaterRow(terrain, 3));
            foreach (var row in new[] { 0, 1, 4, 5, -1, 6 })
                Assert.False(BoardGeometry.IsWaterRow(terrain, row));
        }
        foreach (var terrain in new[] { TerrainKind.Day, TerrainKind.Night, TerrainKind.Roof })
            for (var row = 0; row < 6; row++)
                Assert.False(BoardGeometry.IsWaterRow(terrain, row));
        Assert.True(new BoardLayout(TerrainKind.Pool).IsWaterRow(3));
        Assert.True(new BoardLayout(TerrainKind.Fog).IsWaterRow(2));
        Assert.False(new BoardLayout(TerrainKind.Fog).IsWaterRow(0));
        Assert.False(new BoardLayout(TerrainKind.Night).IsWaterRow(2));
    }

    [Fact]
    public void PlacementFlags_AreData_ForLilyPad_AndP18AwardReanimExists()
    {
        var lily = Catalog.Get("P_17");
        Assert.Equal("LILY_PAD", lily.LegacyId);
        Assert.Equal(ActorImplementationStatus.Implemented, lily.Status);
        Assert.True(lily.Placement?.RequiresWater == true);
        Assert.True(lily.Placement?.IsAquaticBase == true);
        Assert.Equal("Lilypad", lily.Reanim?.Body);
        Assert.Equal(25f, lily.PlantDrawHeightOffset);
        // Source Plant::DrawShadow returns early for SEED_LILYPAD: never add a shadow to data.
        Assert.Null(lily.Shadow);

        // r116 3-2: SQUASH is now implemented with its data-driven squash component.
        var squash = Catalog.Get("P_18");
        Assert.Equal(ActorImplementationStatus.Implemented, squash.Status);
        Assert.Equal("Squash", squash.Reanim?.Body);
        Assert.Equal("anim_idle", squash.Reanim?.BodyIdle);
        Assert.NotNull(squash.BodyRate);
        Assert.NotNull(squash.Blink);
        Assert.Equal("anim_face", squash.Blink!.AttachTrack);
        Assert.NotNull(squash.Shadow);
        Assert.Equal(56f, squash.Shadow!.OffsetY);
        Assert.Single(squash.Components, c => c.Type == "health");
        var squashComponent = Assert.Single(squash.Components, c => c.Type == "squash");
        Assert.Equal(80, squashComponent.GetInt("lookTicks", 0));
        Assert.Equal(1800, squashComponent.GetInt("damage", 0));
        Assert.Equal(18, squashComponent.GetInt("damageFlagsRaw", 0));

        // r116 3-4: TANGLE_KELP joins the water-only placement set but is NOT a base layer:
        // source CanPlantAt returns NOT_HERE on any cell that already has a normal or under plant.
        // W4 4-1: P_25 SEA_SHROOM joins the water-only placement set (Plant.cpp IsAquatic/CanPlantAt).
        Assert.Equal(new[] { "P_17", "P_20", "P_25" },
            Catalog.Plants.Where(p => p.Placement?.RequiresWater == true).Select(p => p.Id).OrderBy(id => id));
        Assert.Single(Catalog.Plants.Where(p => p.Placement?.IsAquaticBase == true));
        Assert.True(Catalog.Get("P_20").Placement?.RequiresWater == true);
        Assert.False(Catalog.Get("P_20").Placement?.IsAquaticBase == true);
        // r116 source-faithful extra placements: Potato Mine only on the ground (never on a LilyPad);
        // Grave Buster already had requiresGrave and stays unplantable in the graveless pool.
        Assert.True(Catalog.Get("P_05").Placement?.OnlyOnGround == true);
        Assert.True(Catalog.Get("P_12").Placement?.RequiresGrave == true);
        Assert.False(Catalog.Get("P_12").Placement?.OnlyOnGround == true);
    }

    [Fact]
    public void AquaticPlantingRules_TwoLayerMatrix()
    {
        // ordinary plant on land: empty -> ok; occupied top -> no (old 20 levels unchanged).
        Assert.True(AquaticPlantingRules.CanOccupy(false, false, false, false, false));
        Assert.False(AquaticPlantingRules.CanOccupy(false, false, false, false, true));
        // ordinary plant on water: needs the live LilyPad base; never occupies the base slot.
        Assert.False(AquaticPlantingRules.CanOccupy(true, false, false, false, false));
        Assert.True(AquaticPlantingRules.CanOccupy(true, false, false, true, false));
        Assert.False(AquaticPlantingRules.CanOccupy(true, false, false, true, true));
        Assert.False(AquaticPlantingRules.CanOccupy(true, false, false, false, true));
        // LilyPad (aquatic base): water only, completely empty cell only.
        Assert.True(AquaticPlantingRules.CanOccupy(true, true, true, false, false));
        Assert.False(AquaticPlantingRules.CanOccupy(false, true, true, false, false));
        Assert.False(AquaticPlantingRules.CanOccupy(true, true, true, true, false));
        Assert.False(AquaticPlantingRules.CanOccupy(true, true, true, false, true));
        // Future water-only top plants (TangleKelp/SeaShroom) follow the same empty-water rule.
        Assert.True(AquaticPlantingRules.CanOccupy(true, true, false, false, false));
        Assert.False(AquaticPlantingRules.CanOccupy(false, true, false, false, false));
        Assert.False(AquaticPlantingRules.CanOccupy(true, true, false, true, false));
        // original Board::CanPlantAt: aHasLilypad && SEED_POTATOMINE -> PLANTING_ONLY_ON_GROUND.
        Assert.True(AquaticPlantingRules.CanOccupy(false, false, false, false, false, onlyOnGround: true));
        Assert.False(AquaticPlantingRules.CanOccupy(true, false, false, true, false, onlyOnGround: true));
    }

    [Fact]
    public void Level31_V3Template_KeepsOriginalWaveAndRewardValues()
    {
        var data = Data;
        var def = data.GetLevel(21).Definition;
        Assert.Equal("3-1", def.Id);
        Assert.Equal(3, def.SchemaVersion);
        Assert.True(def.Capabilities?.LevelScene == true);
        Assert.Equal("pool", def.Terrain.Kind);
        Assert.Equal(6, def.Terrain.Rows);
        Assert.Equal(new[] { 0, 1, 2, 3, 4, 5 }, def.Terrain.PlayableRows.ToArray());
        Assert.Equal(50, def.StartingSun);
        Assert.Equal(1800, def.FirstCountdownReplay);
        Assert.True(def.CoinDropEnabled);
        Assert.Equal("chooser", def.SeedBank.Mode);
        Assert.Equal(10, def.SeedBank.Capacity);
        Assert.Equal(6, def.SeedBank.Chooser!.Required);
        Assert.Equal(17, def.SeedBank.Chooser.Pool.Count);
        Assert.Equal("LILY_PAD", def.SeedBank.Chooser.Pool[^1]);
        Assert.Equal(new[] { "ZOMBIE", "CONEHEAD_ZOMBIE" }, def.AllowedZombies.ToArray());
        Assert.Equal("background3.jpg", def.Background!.Texture);
        Assert.Equal(-220, def.Background.OffsetX);
        Assert.Equal(0, def.Background.OffsetY);
        Assert.Equal(0, def.Background.CameraX);
        Assert.Equal("background3.jpg", def.Presentation.Background);
        Assert.Equal(-220, def.Presentation.BackgroundOffsetX);
        Assert.Equal(6, def.Presentation.SeedBankSlots);
        Assert.True(def.Presentation.ShowShovel);
        Assert.Equal("gameover_1_2.png", def.Presentation.GameOverArt);
        Assert.Equal(8380, def.Intro!.DurationTicks);
        Assert.Equal(5, def.Intro.Camera.Keyframes.Count);
        Assert.Equal(new[] { 0, 1500, 3500, 4500, 6000 }, def.Intro.Camera.Keyframes.Select(k => k.Tick).ToArray());
        Assert.Equal(new[] { -220f, -220f, 380f, 380f, 0f }, def.Intro.Camera.Keyframes.Select(k => k.X).ToArray());
        Assert.Equal("easeInOut", def.Intro.Camera.Easing);
        var ztypes = def.Intro.StreetZombies!.Types.Count > 0 ? def.Intro.StreetZombies.Types : new() { def.Intro.StreetZombies.Type };
        Assert.All(ztypes, id => Assert.Equal(ActorImplementationStatus.Implemented, Catalog.Get(id).Status));
        Assert.Equal(new[] { "Z_01", "Z_02" }, ztypes.ToArray());
        Assert.Equal(550, def.Lawn!.MowerEntryTicks);
        Assert.Empty(def.Lawn.SodRows);
        Assert.Empty(def.Lawn.UnsoddedRows);
        Assert.True(def.ReadySetPlant!.Enabled);
        Assert.Equal(1830, def.ReadySetPlant.DurationTicks);
        Assert.Equal("readysetplant.ogg", def.ReadySetPlant.Cue);
        Assert.Equal("3-2", def.NextLevel);
        Assert.Equal(new[] { "SQUASH" }, def.Reward!.Seeds.ToArray());
        Assert.Equal(0, def.Reward.Money);
        Assert.Equal("You got a new plant!", def.Reward.Text);
        // No cemetery / coin-rule / night overrides were copied from the 2-1 template.
        Assert.Null(def.Graves);
        Assert.Null(def.CoinDropRule);

        var plan = LevelInterpreter.Interpret(def, data);
        Assert.Equal(TerrainKind.Pool, plan.Terrain);
        Assert.Equal(6, plan.Rows);
        Assert.Equal(new[] { 0, 1, 2, 3, 4, 5 }, plan.PlayableRows.ToArray());
        Assert.Equal(17, plan.ChooserPoolSeedIndices.Count);
        Assert.Equal(data.GetPlant("LILY_PAD").SeedIndex, plan.ChooserPoolSeedIndices[^1]);
        Assert.Equal(6, plan.ChooserRequired);
        Assert.Equal(10, plan.Waves.WaveCount);
        Assert.Equal(1800, plan.Waves.FirstCountdownTicks);
        Assert.Equal(1800, plan.Waves.FirstCountdownReplayTicks);
        var points = plan.Waves.Points!;
        Assert.Equal(10, points.Budgets.Count);
        Assert.Equal(new[] { 1, 1, 1, 2, 2, 2, 3, 3, 3, 3 }, points.Budgets.Select(b => b.SpendBudget).ToArray());
        Assert.Equal(new[] { 1, 1, 1, 2, 2, 2, 3, 3, 3, 4 }, points.Budgets.Select(b => b.BasePoints).ToArray());
        Assert.Equal(new[] { 9 }, points.FlagWaveIndices.ToArray());
        Assert.True(points.Budgets[9].IsFlag);
        Assert.Equal(5, points.Budgets[9].ForcedZombieTypeIndices.Count);
        Assert.Equal(new[] { data.GetZombie("CONEHEAD_ZOMBIE").TypeIndex }, points.Budgets[9].MissingZombieTypeIndices.ToArray());
        Assert.Equal(1, points.PointMultiplier);
        Assert.True(plan.RollsInitialSkySun);
        Assert.False(BoardGeometry.StageIsNight(plan.Terrain));
    }

    [Fact]
    public void Only31Through37_AreNewlyRouted_38Through310_StayPending()
    {
        var data = Data;
        Assert.True(LevelSceneRoute.IsImplemented("3-1", data));
        Assert.Null(LevelSceneRoute.GetUnsupportedReason(data.GetLevel(21).Definition, data));
        Assert.True(LevelSceneRoute.IsImplemented("3-2", data));
        Assert.Null(LevelSceneRoute.GetUnsupportedReason(data.GetLevel(22).Definition, data));
        Assert.True(LevelSceneRoute.IsImplemented("3-3", data));
        Assert.Null(LevelSceneRoute.GetUnsupportedReason(data.GetLevel(23).Definition, data));
        Assert.True(LevelSceneRoute.IsImplemented("3-4", data));
        Assert.Null(LevelSceneRoute.GetUnsupportedReason(data.GetLevel(24).Definition, data));
        Assert.True(LevelSceneRoute.IsImplemented("3-5", data));
        Assert.Null(LevelSceneRoute.GetUnsupportedReason(data.GetLevel(25).Definition, data));
        Assert.True(LevelSceneRoute.IsImplemented("3-6", data));
        Assert.Null(LevelSceneRoute.GetUnsupportedReason(data.GetLevel(26).Definition, data));
        Assert.True(LevelSceneRoute.IsImplemented("3-7", data));
        Assert.Null(LevelSceneRoute.GetUnsupportedReason(data.GetLevel(27).Definition, data));
        Assert.True(LevelSceneRoute.IsImplemented("3-8", data));
        Assert.Null(LevelSceneRoute.GetUnsupportedReason(data.GetLevel(28).Definition, data));
        Assert.True(LevelSceneRoute.IsImplemented("3-9", data));
        Assert.Null(LevelSceneRoute.GetUnsupportedReason(data.GetLevel(29).Definition, data));
        Assert.True(LevelSceneRoute.IsImplemented("3-10", data));
        Assert.Null(LevelSceneRoute.GetUnsupportedReason(data.GetLevel(30).Definition, data));
        for (var index = 47; index <= 49; index++) // W5 M6: 5-6 now routed; v2 pending starts 5-7
        {
            var level = data.GetLevel(index);
            Assert.Equal(2, level.Definition.SchemaVersion);
            Assert.False(level.Definition.Capabilities?.LevelScene == true);
            Assert.False(LevelSceneRoute.IsImplemented(level.Definition, data), level.Id);
            Assert.Contains("schemaVersion 2", LevelSceneRoute.GetUnsupportedReason(level.Definition, data));
        }
        Assert.Equal(46, data.Levels.Count(l => LevelSceneRoute.IsImplemented(l.Definition, data)));
    }
}
