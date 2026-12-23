using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r153 W4 P_31 PUMPKIN source-contract, pure stacking rules and the real plant/zombie chew
/// pipeline. Source: PvZ-Portable Board.cpp 2139-2275 (GetPumpkinAt/GetPlantsOnLawn/GetTopPlantAt),
/// 4054-4134 (SpecialPlantHitTest/MouseHitTestPlant), 2839-2856 (CanPlantAt stacking);
/// Zombie.cpp 6350-6448 (CanTargetPlant/FindPlantTarget), 6866-6891 (CheckIfPreyCaught),
/// 7033-7132 (EatPlant), 4863-4866/4904-4932 (chew sound/effect); Plant.cpp 401-409, 517-520,
/// 3184-3203 (AnimatePumpkin), 3896-3900, 5145-5154 (GetPlantRect). Evidence card:
/// work/w4-research/cards/PUMPKIN.md + docs/PUMPKIN_R141.md.
/// </summary>
public class W4PumpkinR153Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();
    private static GameData Data => GameDataLoader.LoadEmbedded();

    private sealed class PumpkinHost : NullActorHost, IActorHost
    {
        public PumpkinHost(uint seed = 0x153u) : base(seed) { }
        public List<(int Tick, long Handle, int Damage, DamageKind Kind)> DamageCalls { get; } = new();

        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target) =>
            TryGetPlantTarget(actor, ZombiePlantAttackType.Chew, out target);

        public bool TryGetPlantTarget(ActorInstance actor, ZombiePlantAttackType attackType, out ActorTarget target)
        {
            var found = PlantStackRules.FindPlantTarget(actor, attackType, Plants, this);
            if (found is null)
            {
                target = default;
                return false;
            }
            target = new ActorTarget(found.Handle, found.ActorId, found.X, found.Y, found.Row, found.Health,
                found.Definition, found.CanBeEaten, found.Sleeping);
            return true;
        }

        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind)
        {
            DamageCalls.Add((Tick, target.Handle, damage, kind));
            var victim = Plants.FirstOrDefault(p => p.Handle == target.Handle);
            if (victim is not null)
                ActorSimulation.ApplyDamage(victim, damage, kind, this);
        }
    }

    private static ActorInstance Plant(PumpkinHost host, string actorId, int col, int row, long handle, float? x = null)
    {
        var def = Catalog.Get(actorId);
        var px = x ?? BoardGeometry.GridToPixelX(col);
        var py = BoardGeometry.GridToPixelY(col, row, host.Terrain);
        var actor = ActorSimulation.Spawn(Catalog, def, handle, px, py, row, col, true, host);
        host.Plants.Add(actor);
        return actor;
    }

    private static ActorInstance Zombie(PumpkinHost host, string actorId, float x, int row, long handle)
    {
        var actor = ActorSimulation.Spawn(Catalog, Catalog.Get(actorId), handle, x, 0f, row, 0, true, host);
        host.Zombies.Add(actor);
        return actor;
    }

    private static void Kill(PumpkinHost host, ActorInstance actor) =>
        ActorSimulation.ApplyDamage(actor, Math.Max(actor.Health, 1), DamageKind.Normal, host);

    private static void TickActors(PumpkinHost host, params ActorInstance[] actors)
    {
        host.Advance();
        for (var i = 0; i < actors.Length; i++)
            ActorSimulation.Step(actors[i], host);
    }

    // ------------------------------------------------------------------ data contract

    [Fact]
    public void Data_Pumpkin_IsImplementedWithOriginalStatsReanimShadowAndHealthStages()
    {
        var c = Catalog.Get("P_31");
        Assert.Equal(ActorImplementationStatus.Implemented, c.Status);
        Assert.Equal("PUMPKIN", c.LegacyId);
        Assert.Equal(30, c.LegacyIndex);
        Assert.Equal(4000, c.Health);
        Assert.Equal(0, c.Damage);
        Assert.Equal(0, c.AttackInterval);
        Assert.Equal("NONE", c.Projectile);
        Assert.Null(c.Shoot);
        Assert.False(c.Nocturnal);
        Assert.Equal(new[] { "health", "pumpkin" }, c.Components.Select(x => x.Type).ToArray());
        var plant = Data.GetPlant("PUMPKIN");
        Assert.Equal(125, plant.Cost);
        Assert.Equal(3000, plant.RechargeTicks);
        Assert.Equal(30, plant.SeedIndex);

        Assert.Equal("Pumpkin", c.Reanim!.Body);
        Assert.Equal("anim_idle", c.Reanim.BodyIdle);
        Assert.Equal("", c.Reanim.Head);
        Assert.Empty(c.Reanim.HiddenTracks);
        Assert.Equal(10f, c.BodyRate!.InitialMinFps);
        Assert.Equal(15f, c.BodyRate.InitialMaxFps);
        Assert.NotNull(c.Blink);
        Assert.Empty(c.Blink!.Clips); // Pumpkin.json has no anim_blink: DoBlink's 400+Rand(400) still runs
        Assert.Equal(0, c.Blink.ClipRoll);
        Assert.Equal(15f, c.PlantDrawHeightOffset);
        Assert.Equal(-3f, c.Shadow!.OffsetX);
        Assert.Equal(61f, c.Shadow.OffsetY); // raw 46 + PlantDrawHeightOffset 15
        Assert.Equal(1.4f, c.Shadow.ScaleX);
        Assert.Equal(1.4f, c.Shadow.ScaleY);
        Assert.Equal("chomp_soft", c.ChewFeedback!.SoundCue);
        Assert.Equal("", c.ChewFeedback.Particle); // AnimateChewEffect 4904: only WALLNUT/TALLNUT emit particles

        var spec = c.Pumpkin!;
        Assert.Equal("Pumpkin_back", spec.BackTrack);
        Assert.Equal("Pumpkin_front", spec.FrontTrack);
        Assert.Equal(1, spec.BackRenderGroup);
        Assert.Equal(2, spec.RenderOrder);
        Assert.Equal(0f, c.PlantRect!.Left);
        Assert.Equal(100f, c.PlantRect.Width); // mWidth 120 (Plant.cpp 404) - 20
        // Plant::IsFlying is only SEED_INSTANT_COFFEE (Plant.cpp 5120-5123): the flying slot flag.
        Assert.Equal(PlantStackSlot.Flying, PlantStackRules.SlotOf(Catalog.Get("P_36")));
        Assert.False(Catalog.Get("P_01").PlantFlying);
        Assert.Equal(80f, c.PlantRect.Height);

        var stages = c.HealthStages!;
        Assert.Equal(2, stages.Stages.Count);
        Assert.Equal(0, stages.EatenAnimationRateFps); // AnimatePumpkin has no eaten slowdown
        var damage3 = stages.Stages[0];
        Assert.Equal("damage3", damage3.Id);
        Assert.Equal(1, damage3.HealthBelowNumerator);
        Assert.Equal(3, damage3.HealthBelowDenominator);
        Assert.Equal("Pumpkin_front", damage3.Track);
        Assert.Equal("IMAGE_REANIM_PUMPKIN_DAMAGE3", damage3.ImageSymbol);
        Assert.Equal("reanim/Pumpkin_damage3.png", damage3.ImageFile);
        Assert.Equal("", damage3.Particle);
        var damage1 = stages.Stages[1];
        Assert.Equal("damage1", damage1.Id);
        Assert.Equal(2, damage1.HealthBelowNumerator);
        Assert.Equal(3, damage1.HealthBelowDenominator);
        Assert.Equal("IMAGE_REANIM_PUMPKIN_DAMAGE1", damage1.ImageSymbol);
        Assert.Equal("reanim/Pumpkin_damage1.png", damage1.ImageFile);
        Assert.Same(damage3, stages.StageFor(1332, 4000));
        Assert.Same(damage1, stages.StageFor(1333, 4000));
        Assert.Same(damage1, stages.StageFor(2665, 4000));
        Assert.Null(stages.StageFor(2666, 4000));

        // Source data keeps TALLNUT's wider GetPlantRect and the two data-only stacking flags.
        Assert.Equal(80f, Catalog.Get("P_24").PlantRect!.Width);
        Assert.Equal(10f, Catalog.Get("P_24").PlantRect!.Left);
        Assert.True(Catalog.Get("P_48").Placement!.BlocksPumpkin);
        Assert.True(Catalog.Get("P_44").Placement!.HostsPumpkinWithoutLilypad);
    }

    [Fact]
    public void PlantRectAndRenderOrder_UseSourceBranches()
    {
        Assert.Equal((10f, 80f), PlantStackRules.RectSpan(Catalog.Get("P_24")));
        Assert.Equal((0f, 100f), PlantStackRules.RectSpan(Catalog.Get("P_31")));
        Assert.Equal((10f, 60f), PlantStackRules.RectSpan(Catalog.Get("P_01")));
        Assert.Equal(0, PlantStackRules.PlantOrder(Catalog.Get("P_17"))); // LILYPAD
        Assert.Equal(1, PlantStackRules.PlantOrder(Catalog.Get("P_01")));
        Assert.Equal(2, PlantStackRules.PlantOrder(Catalog.Get("P_31"))); // PUMPKIN
        Assert.Equal(2 * 5 - 200 + 800, PlantStackRules.RenderOrderOffset(Catalog.Get("P_31"), 200f));
        Assert.True(PlantStackRules.RenderOrderOffset(Catalog.Get("P_01"), 200f) <
                    PlantStackRules.RenderOrderOffset(Catalog.Get("P_31"), 200f));
        Assert.True(PlantStackRules.RenderOrderOffset(Catalog.Get("P_17"), 200f) <
                    PlantStackRules.RenderOrderOffset(Catalog.Get("P_01"), 200f));
        // Same-row sibling order is anOrder*5 - mX + 800: a left plant is drawn above a right one.
        Assert.True(PlantStackRules.RenderOrderOffset(Catalog.Get("P_01"), 120f) >
                    PlantStackRules.RenderOrderOffset(Catalog.Get("P_01"), 200f));
    }

    // ------------------------------------------------------------- four-slot top plant

    [Fact]
    public void GetPlantsOnLawn_FourSlots_AndTopPlantAtPriorities()
    {
        var host = new PumpkinHost { Terrain = TerrainKind.Pool };
        var lily = Plant(host, "P_17", 3, 2, 1);
        var pea = Plant(host, "P_01", 3, 2, 2);
        var pump = Plant(host, "P_31", 3, 2, 3);
        PlantStackRules.GetPlantsOnLawn(host.Plants, 3, 2, out var flying, out var under, out var pumpkin, out var normal);
        Assert.Null(flying);
        Assert.Same(lily, under);
        Assert.Same(pump, pumpkin);
        Assert.Same(pea, normal);
        Assert.Same(pump, PlantStackRules.GetTopPlantAt(host.Plants, 3, 2, PlantPriority.EatingOrder));
        Assert.Same(pea, PlantStackRules.GetTopPlantAt(host.Plants, 3, 2, PlantPriority.DiggingOrder));
        Assert.Same(pea, PlantStackRules.GetTopPlantAt(host.Plants, 3, 2, PlantPriority.Any));
        Assert.Same(pea, PlantStackRules.GetTopPlantAt(host.Plants, 3, 2, PlantPriority.OnlyNormalPosition));
        Assert.Same(pump, PlantStackRules.GetTopPlantAt(host.Plants, 3, 2, PlantPriority.OnlyPumpkin));
        Assert.Same(lily, PlantStackRules.GetTopPlantAt(host.Plants, 3, 2, PlantPriority.OnlyUnderPlant));

        // After the shell dies: eating order falls through to normal then under.
        Kill(host, pump);
        Assert.Same(pea, PlantStackRules.GetTopPlantAt(host.Plants, 3, 2, PlantPriority.EatingOrder));
        Assert.Same(pea, PlantStackRules.GetTopPlantAt(host.Plants, 3, 2, PlantPriority.DiggingOrder));
        Kill(host, pea);
        Assert.Same(lily, PlantStackRules.GetTopPlantAt(host.Plants, 3, 2, PlantPriority.EatingOrder));
        Assert.Same(lily, PlantStackRules.GetTopPlantAt(host.Plants, 3, 2, PlantPriority.DiggingOrder));

        // Squished pumpkin is NotOnGround (Plant.cpp 2880-2889): excluded from every slot.
        var host2 = new PumpkinHost();
        var shell = Plant(host2, "P_31", 2, 0, 4);
        shell.Squished = true;
        Assert.Null(PlantStackRules.GetTopPlantAt(host2.Plants, 2, 0, PlantPriority.OnlyPumpkin));
        Assert.Null(PlantStackRules.GetTopPlantAt(host2.Plants, 2, 0, PlantPriority.EatingOrder));
    }

    [Fact]
    public void EatingOrder_AttacksPumpkinFirst_InEitherPlantSpawnOrder()
    {
        foreach (var pumpkinFirst in new[] { false, true })
        {
            var host = new PumpkinHost();
            ActorInstance normal, pump;
            long h = 1;
            if (pumpkinFirst) { pump = Plant(host, "P_31", 2, 0, h++); normal = Plant(host, "P_01", 2, 0, h++); }
            else { normal = Plant(host, "P_01", 2, 0, h++); pump = Plant(host, "P_31", 2, 0, h++); }
            var z = Zombie(host, "Z_01", 230f, 0, h); // attack [250,300]: 20 overlap with the default [210,270] plant rect
            var chew = PlantStackRules.FindPlantTarget(z, ZombiePlantAttackType.Chew, host.Plants, host);
            Assert.Same(pump, chew);
            Assert.False(PlantStackRules.CanTargetPlant(z, normal, ZombiePlantAttackType.Chew, host.Plants, host));
            Assert.True(PlantStackRules.CanTargetPlant(z, pump, ZombiePlantAttackType.Chew, host.Plants, host));
            Kill(host, pump);
            Assert.Same(normal, PlantStackRules.FindPlantTarget(z, ZombiePlantAttackType.Chew, host.Plants, host));
            Assert.True(PlantStackRules.CanTargetPlant(z, normal, ZombiePlantAttackType.Chew, host.Plants, host));
        }
    }

    [Fact]
    public void VaultOrder_SeesOnlyNormalPlant_TallNutInsidePumpkinStillBlocks()
    {
        var host = new PumpkinHost();
        var tall = Plant(host, "P_24", 2, 0, 1);
        var pump = Plant(host, "P_31", 2, 0, 2);
        var z = Zombie(host, "Z_05", 240f, 0, 3);
        Assert.Same(tall, PlantStackRules.FindPlantTarget(z, ZombiePlantAttackType.Vault, host.Plants, host));
        Assert.Same(pump, PlantStackRules.FindPlantTarget(z, ZombiePlantAttackType.Chew, host.Plants, host));
        Assert.False(PlantStackRules.CanTargetPlant(z, pump, ZombiePlantAttackType.Vault, host.Plants, host));
        Assert.True(PlantStackRules.CanTargetPlant(z, tall, ZombiePlantAttackType.Vault, host.Plants, host));

        // A pumpkin-only cell has no VAULT target; the walker then eats the shell via CHEW.
        Kill(host, pump);
        pump = Plant(host, "P_31", 3, 0, 4);
        var z2 = Zombie(host, "Z_05", 340f, 0, 5);
        // Source 6417-6424: the VAULT filter only excludes a non-normal plant when a normal
        // top target exists and is vault-targetable. With ONLY_NORMAL_POSITION null the shell
        // itself is a VAULT target (so an empty pumpkin is vaulted over, not eaten).
        Assert.Same(pump, PlantStackRules.FindPlantTarget(z2, ZombiePlantAttackType.Vault, host.Plants, host));
        Assert.Same(pump, PlantStackRules.FindPlantTarget(z2, ZombiePlantAttackType.Chew, host.Plants, host));
    }

    [Fact]
    public void TargetRect_UsesTallNut80AndPumpkin100Spans_Overlap20Inclusive()
    {
        var host = new PumpkinHost();
        var pea = Plant(host, "P_01", 2, 0, 1); // X=200, default [210,270]
        var z = Zombie(host, "Z_01", 239f, 0, 2); // attack [259,309]
        Assert.Equal(11f, PlantStackRules.TargetOverlap(z, pea));
        Assert.Null(PlantStackRules.FindPlantTarget(z, ZombiePlantAttackType.Chew, host.Plants, host));
        z.X = 231f; // attack [251,301] → overlap 19: still below the inclusive 20 threshold
        Assert.Equal(19f, PlantStackRules.TargetOverlap(z, pea));
        Assert.Null(PlantStackRules.FindPlantTarget(z, ZombiePlantAttackType.Chew, host.Plants, host));
        z.X = 230f; // attack [250,300] → overlap 20 (inclusive)
        Assert.Equal(20f, PlantStackRules.TargetOverlap(z, pea));
        Assert.Same(pea, PlantStackRules.FindPlantTarget(z, ZombiePlantAttackType.Chew, host.Plants, host));

        // Tall-nut span is [mX+10, mX+90]: at the same overlap-10 zombie X it is still hit (30).
        Kill(host, pea);
        var tall = Plant(host, "P_24", 2, 0, 3);
        z.X = 239f;
        Assert.Equal(31f, PlantStackRules.TargetOverlap(z, tall));
        Assert.Same(tall, PlantStackRules.FindPlantTarget(z, ZombiePlantAttackType.Chew, host.Plants, host));

        // Pumpkin span is [mX, mX+100]: 20px wider on both sides than the default plant.
        Kill(host, tall);
        var pump = Plant(host, "P_31", 2, 0, 4);
        Assert.Equal(100f, PlantStackRules.RectRight(pump.Definition, pump.X) - PlantStackRules.RectLeft(pump.Definition, pump.X));
        z.X = 211f; // attack [231,281] → overlap 50 with [200,300], default would be 40
        Assert.Equal(50f, PlantStackRules.TargetOverlap(z, pump));
        z.X = 181f; // attack [201,251] → overlap 50 with pumpkin [200,300]
        Assert.Equal(50f, PlantStackRules.TargetOverlap(z, pump));
        z.X = 160f; // attack [180,230] → overlap 30 with pumpkin (default: 20)
        Assert.Equal(30f, PlantStackRules.TargetOverlap(z, pump));
    }

    // ------------------------------------------------------------------ CanTargetPlant

    [Fact]
    public void TangleKelp_IsNeverAChewTarget_ButPumpkinOnLilyPadShellIs()
    {
        var host = new PumpkinHost { Terrain = TerrainKind.Pool };
        var lily = Plant(host, "P_17", 4, 2, 1);
        var kelp = Plant(host, "P_20", 4, 2, 2);
        var z = Zombie(host, "Z_01", 380f, 2, 3); // attack [400,450] overlaps the cell rects by 30
        z.InPool = true;
        Assert.False(PlantStackRules.CanTargetPlant(z, kelp, ZombiePlantAttackType.Chew, host.Plants, host));
        // CanTargetPlant 6408-6415 only rejects the non-top plant when the eating-order top is
        // itself targetable. TangleKelp is never a target (6355), so the Lily Pad underneath it
        // remains the first qualifying plant (original quirk, unchanged by the pumpkin work).
        Assert.Same(lily, PlantStackRules.FindPlantTarget(z, ZombiePlantAttackType.Chew, host.Plants, host));
        Assert.Same(lily, PlantStackRules.FindPlantTarget(z, ZombiePlantAttackType.Vault, host.Plants, host));
        var pump = Plant(host, "P_31", 4, 2, 4);
        // With the shell the eating-order top is targetable, so the Lily Pad is filtered and
        // the shell is the only chew target. The kelp still grabs the zombie independently.
        Assert.Same(pump, PlantStackRules.FindPlantTarget(z, ZombiePlantAttackType.Chew, host.Plants, host));
        Assert.False(PlantStackRules.CanTargetPlant(z, lily, ZombiePlantAttackType.Chew, host.Plants, host));
        Assert.True(PlantStackRules.CanTargetPlant(z, pump, ZombiePlantAttackType.Chew, host.Plants, host));
        Kill(host, pump);
        Assert.Same(lily, PlantStackRules.FindPlantTarget(z, ZombiePlantAttackType.Chew, host.Plants, host));
    }

    [Fact]
    public void Spikeweed_IsNotEdibleOnLand_SoPumpkinShellAloneIsChewed()
    {
        var host = new PumpkinHost();
        var spike = Plant(host, "P_22", 2, 0, 1);
        var z = Zombie(host, "Z_01", 240f, 0, 2);
        Assert.False(PlantStackRules.CanTargetPlant(z, spike, ZombiePlantAttackType.Chew, host.Plants, host));
        Assert.Null(PlantStackRules.FindPlantTarget(z, ZombiePlantAttackType.Chew, host.Plants, host));
        var pump = Plant(host, "P_31", 2, 0, 3);
        Assert.Same(pump, PlantStackRules.FindPlantTarget(z, ZombiePlantAttackType.Chew, host.Plants, host));
        Kill(host, pump);
        Assert.Null(PlantStackRules.FindPlantTarget(z, ZombiePlantAttackType.Chew, host.Plants, host));
        // CanTargetPlant 6366-6374: a Zamboni may target an on-land spiky plant.
        var zamboni = Zombie(host, "Z_13", 240f, 0, 4);
        Assert.True(PlantStackRules.CanTargetPlant(zamboni, spike, ZombiePlantAttackType.Chew, host.Plants, host));
    }

    [Fact]
    public void PoolSquare_NeedsInPool_AndDiggerTunneling_OnlyTargetsBuriedPotatoMine()
    {
        var poolHost = new PumpkinHost { Terrain = TerrainKind.Pool };
        Plant(poolHost, "P_17", 4, 2, 1);
        var pea = Plant(poolHost, "P_01", 4, 2, 2);
        var z = Zombie(poolHost, "Z_01", 385f, 2, 3); // attack [405,455] overlaps the pool cell's rects by 25
        Assert.Null(PlantStackRules.FindPlantTarget(z, ZombiePlantAttackType.Chew, poolHost.Plants, poolHost));
        z.InPool = true;
        Assert.Same(pea, PlantStackRules.FindPlantTarget(z, ZombiePlantAttackType.Chew, poolHost.Plants, poolHost));

        var host = new PumpkinHost();
        // Digger attack rect starts at z+50 (Z_18 melee): x=200 → [250,300] overlaps the mine rect by 20.
        var digger = Zombie(host, "Z_18", 200f, 0, 10);
        Assert.Equal(DiggerComponent.StateTunneling, digger.State);
        var pump = Plant(host, "P_31", 2, 0, 11);
        Assert.Null(PlantStackRules.FindPlantTarget(digger, ZombiePlantAttackType.Chew, host.Plants, host));
        var mine = Plant(host, "P_05", 2, 0, 12);
        Assert.Equal(ProximityMineComponent.StateBuried, mine.State);
        Assert.Same(mine, PlantStackRules.FindPlantTarget(digger, ZombiePlantAttackType.Chew, host.Plants, host));
        mine.State = ProximityMineComponent.StateArmed;
        Assert.Null(PlantStackRules.FindPlantTarget(digger, ZombiePlantAttackType.Chew, host.Plants, host));
        // A second pumpkin without a mine does not help the tunneling digger either.
        Kill(host, mine);
        Assert.Null(PlantStackRules.FindPlantTarget(digger, ZombiePlantAttackType.Chew, host.Plants, host));
    }

    // ------------------------------------------------------------------ planting

    [Fact]
    public void PlantPlacementRules_StackingMatrix_MatchesBoardCanPlantAt()
    {
        // land empty
        Assert.True(PlantPlacementRules.CanPlant(false, false, false, false, false, false, false, false));
        Assert.True(PlantPlacementRules.CanPlant(false, false, false, false, true, false, false, false));
        // land with a normal plant: pumpkin stacks, normal/other normal is NOT_HERE
        Assert.True(PlantPlacementRules.CanPlant(false, false, false, false, true, false, false, true));
        Assert.False(PlantPlacementRules.CanPlant(false, false, false, false, false, false, false, true));
        Assert.True(PlantPlacementRules.CanPlant(false, false, false, false, false, false, true, false)); // empty shell accepts an inner normal
        // second pumpkin rejected (even with a normal plant present)
        Assert.False(PlantPlacementRules.CanPlant(false, false, false, false, true, false, true, true));
        Assert.False(PlantPlacementRules.CanPlant(false, false, false, false, true, false, true, false));
        // empty shell accepts an inner normal plant / a ground-only plant
        Assert.True(PlantPlacementRules.CanPlant(false, false, false, false, false, false, true, false));
        Assert.True(PlantPlacementRules.CanPlant(false, false, false, true, false, false, true, false));
        // land onlyOnGround: false when an under-plant exists
        Assert.False(PlantPlacementRules.CanPlant(false, false, false, true, false, true, false, false));
        // water without a Lily Pad: non-aquatic seed and pumpkin rejected
        Assert.False(PlantPlacementRules.CanPlant(true, false, false, false, false, false, false, false));
        Assert.False(PlantPlacementRules.CanPlant(true, false, false, false, true, false, false, false));
        Assert.False(PlantPlacementRules.CanPlant(true, false, false, false, true, false, false, true));
        // water-only seeds: pool square, no normal and no under; a pumpkin alone does not block
        Assert.True(PlantPlacementRules.CanPlant(true, true, false, false, false, false, false, false));
        Assert.True(PlantPlacementRules.CanPlant(true, true, false, false, false, false, true, false));
        Assert.False(PlantPlacementRules.CanPlant(true, true, false, false, false, false, false, true));
        Assert.False(PlantPlacementRules.CanPlant(true, true, false, false, false, true, false, false));
        Assert.False(PlantPlacementRules.CanPlant(false, true, false, false, false, false, false, false));
        Assert.True(PlantPlacementRules.CanPlant(true, false, true, false, false, false, false, false));
        // 2808: the pool-seed check is (aNormalPlant || aUnderPlant) - a pumpkin alone does not block a Lily Pad.
        Assert.True(PlantPlacementRules.CanPlant(true, false, true, false, false, false, true, false));
        // water with Lily Pad: normal plant and pumpkin shell allowed in the empty top slot
        Assert.True(PlantPlacementRules.CanPlant(true, false, false, false, true, true, false, false));
        Assert.True(PlantPlacementRules.CanPlant(true, false, false, false, true, true, false, true));
        Assert.False(PlantPlacementRules.CanPlant(true, false, false, false, true, true, true, true));
        // TangleKelp on water needs a Lily Pad before the shell can be placed (2823-2829)
        Assert.False(PlantPlacementRules.CanPlant(true, false, false, false, true, false, false, true));
        Assert.True(PlantPlacementRules.CanPlant(true, false, false, false, true, true, false, true));
        // Cattail data exception: pumpkin on cattail without a Lily Pad is allowed (source 2825)
        Assert.True(PlantPlacementRules.CanPlant(true, false, false, false, true, false, false, true, false, true));
        Assert.False(PlantPlacementRules.CanPlant(true, false, false, false, false, false, false, true, false, true));
        // Cob Cannon blocks pumpkin (2841-2844)
        Assert.False(PlantPlacementRules.CanPlant(false, false, false, false, true, false, false, true, true));
        // onlyOnGround on water always rejected
        Assert.False(PlantPlacementRules.CanPlant(true, false, false, true, false, true, false, false));
    }

    // ------------------------------------------------------------------ shovel

    [Fact]
    public void SpecialPlantHitTest_CenterVsEdge_AndDiggingOrderNeverContainsPumpkin()
    {
        // normal exists: centre click (dist 0 < 25) is NOT the pumpkin; rim click is
        Assert.False(PlantStackRules.PumpkinSpecialHit(240f, 120f, 200f, 80f, hasNormalPlant: true));
        Assert.True(PlantStackRules.PumpkinSpecialHit(275f, 145f, 200f, 80f, hasNormalPlant: true));
        // exactly at the 25 boundary / 50 boundary and the y > mY+25 guard
        Assert.True(PlantStackRules.PumpkinSpecialHit(265f, 120f, 200f, 80f, hasNormalPlant: true));
        Assert.False(PlantStackRules.PumpkinSpecialHit(250f, 120f, 200f, 80f, hasNormalPlant: true));
        Assert.False(PlantStackRules.PumpkinSpecialHit(240f, 105f, 200f, 80f, hasNormalPlant: false));
        Assert.True(PlantStackRules.PumpkinSpecialHit(290f, 120f, 200f, 80f, hasNormalPlant: false));
        Assert.False(PlantStackRules.PumpkinSpecialHit(291f, 120f, 200f, 80f, hasNormalPlant: false));
        // empty shell: centre click hits the shell (minDist 0)
        Assert.True(PlantStackRules.PumpkinSpecialHit(240f, 120f, 200f, 80f, hasNormalPlant: false));

        var host = new PumpkinHost();
        var pumpkin = Plant(host, "P_31", 2, 0, 1);
        var normal = Plant(host, "P_01", 2, 0, 2);
        Assert.Same(normal, PlantStackRules.GetTopPlantAt(host.Plants, 2, 0, PlantPriority.DiggingOrder));
        Kill(host, normal);
        // Board.cpp 2253-2255: DIGGING_ORDER = normal then under, never the pumpkin.
        Assert.Null(PlantStackRules.GetTopPlantAt(host.Plants, 2, 0, PlantPriority.DiggingOrder));
        Assert.Same(pumpkin, PlantStackRules.GetTopPlantAt(host.Plants, 2, 0, PlantPriority.EatingOrder));
    }

    // ------------------------------------------------------------------ explosion radius

    [Fact]
    public void KillAllPlantsInRadius_UsesPerPlantRect_AndDamagesShellAndInnerSeparately()
    {
        var host = new PumpkinHost();
        var pea = Plant(host, "P_01", 2, 0, 1);
        var pump = Plant(host, "P_31", 2, 0, 2);
        var shellOnly = PlantStackRules.CircleOverlapsPlant(pump, 295f, 120f, 10f);
        var innerThere = PlantStackRules.CircleOverlapsPlant(pea, 295f, 120f, 10f);
        Assert.True(shellOnly);  // pumpkin right edge = mX+100
        Assert.False(innerThere); // default right edge = mX+70
        var hits = ((IActorHost)host).KillAllPlantsInRadiusRequest(null!, 295f, 120f, 10f);
        Assert.Equal(1, hits);
        Assert.False(pump.IsAlive);
        Assert.True(pea.IsAlive);

        var host2 = new PumpkinHost();
        var pea2 = Plant(host2, "P_01", 2, 0, 3);
        var pump2 = Plant(host2, "P_31", 2, 0, 4);
        // centre of the cell overlaps both rectangles → both are damaged (no chewing transfer).
        var hits2 = ((IActorHost)host2).KillAllPlantsInRadiusRequest(null!, 240f, 120f, 20f);
        Assert.Equal(2, hits2);
        Assert.False(pea2.IsAlive);
        Assert.False(pump2.IsAlive);
    }

    // ------------------------------------------------------------ real chew pipeline

    [Fact]
    public void RealChewPipeline_ShellTakes1000BitesEvery4Ticks_ThenWallNutIsEaten()
    {
        var host = new PumpkinHost();
        var wall = Plant(host, "P_04", 2, 0, 1); // 4000 HP normal plant
        var pump = Plant(host, "P_31", 2, 0, 2); // 4000 HP shell
        var z = Zombie(host, "Z_01", 235f, 0, 3);
        Assert.Equal(4000, wall.Health);
        Assert.Equal(4000, pump.Health);

        var bites = new List<(int Tick, int Health)>();
        var lastBiteTick = -1;
        var innerUntouchedWhileShellAlive = true;
        var guard = 0;
        while (pump.IsAlive && guard++ < 6000)
        {
            TickActors(host, wall, pump, z);
            if (pump.Health != (bites.Count == 0 ? 4000 : bites[^1].Health))
            {
                Assert.Equal(4000 - 4 * (bites.Count + 1), pump.Health);
                if (lastBiteTick >= 0)
                    Assert.Equal(4, host.Tick - lastBiteTick);
                lastBiteTick = host.Tick;
                bites.Add((host.Tick, pump.Health));
            }
            if (pump.IsAlive && wall.Health != 4000)
                innerUntouchedWhileShellAlive = false;
        }
        Assert.True(innerUntouchedWhileShellAlive);
        Assert.Equal(1000, bites.Count);
        Assert.Equal(0, pump.Health);
        Assert.Equal(3996, bites[^1].Tick - bites[0].Tick); // 999 gaps x 4 ticks
        Assert.All(host.DamageCalls.Where(d => d.Handle == pump.Handle), d => Assert.Equal(4, d.Damage));
        Assert.All(host.DamageCalls.Where(d => d.Handle == pump.Handle), d => Assert.Equal(DamageKind.Eaten, d.Kind));
        Assert.True(host.DamageCalls.Where(d => d.Handle == pump.Handle).All(d => d.Tick <= bites[^1].Tick));
        var shellBiteCount = host.DamageCalls.Count(d => d.Handle == pump.Handle);
        Assert.Equal(1000, shellBiteCount);

        // The next tick after shell death the eating-order top is the Wall-nut: real bites
        // then go to the inner plant (and never back to the removed shell).
        Assert.Contains(host.DamageCalls, d => d.Handle == pump.Handle && d.Tick == bites[^1].Tick);
        var after = 0;
        while (wall.Health == 4000 && after++ < 80)
            TickActors(host, wall, pump, z);
        Assert.True(wall.Health < 4000, $"wall health={wall.Health} ticks={after}");
        Assert.Equal(4000 - 4, wall.Health);
        Assert.False(pump.IsAlive);
        Assert.True(z.Phase == ActorPhase.Attacking);
    }

    [Fact]
    public void RealChewPipeline_TallNutInsidePumpkin_ShellEatenFirst_ThenTallNut()
    {
        var host = new PumpkinHost();
        var tall = Plant(host, "P_24", 2, 0, 1); // 8000 HP, normal slot
        var pump = Plant(host, "P_31", 2, 0, 2);
        var z = Zombie(host, "Z_01", 235f, 0, 3);
        ActorSimulation.ApplyDamage(pump, pump.Health - 8, DamageKind.Normal, host); // schedule covered by Wall-nut test
        var guard = 0;
        while (pump.IsAlive && guard++ < 100)
        {
            TickActors(host, tall, pump, z);
            Assert.Equal(8000, tall.Health); // the shell absorbs every bite
        }
        Assert.False(pump.IsAlive);
        Assert.Equal(8000, tall.Health);
        Assert.Equal(2, host.DamageCalls.Count(d => d.Handle == pump.Handle));
        var guard2 = 0;
        while (tall.Health == 8000 && guard2++ < 80)
            TickActors(host, tall, pump, z);
        Assert.Equal(7996, tall.Health);
        Assert.All(host.DamageCalls.Where(d => d.Handle == tall.Handle), d => Assert.Equal(4, d.Damage));
        Assert.Contains(host.DamageCalls, d => d.Handle == tall.Handle && d.Tick > host.DamageCalls.Last(x => x.Handle == pump.Handle).Tick);
    }

    [Fact]
    public void RealWalker_PoleVaulter_BonksTallNutInsidePumpkin_AndStillVaultsEmptyShell()
    {
        // Pole-vaulter with a Tall-nut inside a pumpkin: the VAULT query still returns the
        // Tall-nut, so the pole-vaulter jumps (does not stop to chew the shell).
        var host = new PumpkinHost();
        var tall = Plant(host, "P_24", 2, 0, 1);
        var pump = Plant(host, "P_31", 2, 0, 2);
        var pole = Zombie(host, "Z_05", 235f, 0, 3);
        var guard = 0;
        while (pole.Phase == ActorPhase.Walking && guard++ < 80)
            TickActors(host, tall, pump, pole);
        Assert.Equal(ActorPhase.Vaulting, pole.Phase);
        Assert.Equal(8000, tall.Health);
        Assert.Equal(4000, pump.Health);

        // The real walker uses the VAULT query through the 0.6..0.7 Tall-nut recheck: with a
        // Tall-nut inside the pumpkin it must still bonk (pumpkin does not hide the normal top).
        var bonkSeen = false;
        var guard2 = 0;
        while (pole.Phase == ActorPhase.Vaulting && guard2++ < 300)
        {
            TickActors(host, tall, pump, pole);
            if (pole.VaultBonkFalling) bonkSeen = true;
        }
        Assert.True(bonkSeen, "Tall-nut inside the pumpkin still blocks the pole vault (FOLEY_BONK)");
        Assert.Equal(8000, tall.Health);
        Assert.Equal(4000, pump.Health);
        Assert.DoesNotContain(host.DamageCalls, d => d.Kind == DamageKind.Eaten);

        // Empty pumpkin: ONLY_NORMAL_POSITION is null, so the VAULT filter does not reject the
        // shell itself (CanTargetPlant VAULT falls through). The pole-vaulter vaults it, not eats it.
        var host2 = new PumpkinHost();
        var shell = Plant(host2, "P_31", 2, 0, 4);
        var pole2 = Zombie(host2, "Z_05", 235f, 0, 5);
        var guard3 = 0;
        while (pole2.Phase == ActorPhase.Walking && guard3++ < 80)
            TickActors(host2, shell, pole2);
        Assert.Equal(ActorPhase.Vaulting, pole2.Phase);
        Assert.Equal(4000, shell.Health);
    }
}
