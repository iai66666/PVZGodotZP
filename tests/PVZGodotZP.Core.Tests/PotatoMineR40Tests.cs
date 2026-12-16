using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r40 Potato Mine fixes against local 1.0.0.1051:
///  - FUN_00463920 Plant::UpdateReanim seed4: body scale 0.8, offset +12,+12; DrawShadow stays raw.
///  - FindTargetZombie: attack rect 55px, horizontal overlap >=0 normally and >=-30 while the
///    zombie is in its eating phase (so a walker that stopped at +20 still triggers the mine).
///  - Once rising starts (state != STATE_NOTREADY) Eaten damage and chew feedback are ignored.
///  - IMAGE_DIRTSMALL is the original 8x2 resource grid (40x40 cels), not 8x1 (40x80).
/// </summary>
public class PotatoMineR40Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();
    private static ActorDefinition MineDef => Catalog.Get("P_05");

    private static (MineHost Host, ActorInstance Mine) ArmedMine()
    {
        var host = new MineHost(41);
        var mine = ActorSimulation.Spawn(Catalog, MineDef, 7401, 200f, 277f, 2, 2, true, host);
        for (var i = 0; i < 1606; i++)
        {
            host.Tick++;
            ActorSimulation.Step(mine, host);
        }
        Assert.Equal(ProximityMineComponent.StateArmed, mine.State);
        host.Cues.Clear();
        host.Events.Clear();
        return (host, mine);
    }

    [Fact]
    public void Dirtsmall_GridIsEightColumnsByTwoRows_SoCelsAre40x40()
    {
        Assert.True(ParticleCatalog.Default.Images.TryGetValue("IMAGE_DIRTSMALL", out var grid));
        Assert.Equal(8, grid!.Columns);
        Assert.Equal(2, grid.Rows);
        Assert.EndsWith("dirtsmall.png", grid.File, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void CardIdentity_PotatoMine_Uses1xPacketPlantsCel0_AndArmedCachedFrameForLargerPackets()
    {
        Assert.True(CardCatalog.Default.TryGet("POTATO_MINE", out var card));
        Assert.Equal("anim_armed", card.ActorArtAnimation);
        Assert.NotNull(card.ActorArtAnimTime);
        Assert.Equal(0f, card.ActorArtAnimTime!.Value, 3);
        Assert.Equal(0.8f, card.ActorArtCacheScaleX, 3);
        Assert.Equal(0.8f, card.ActorArtCacheScaleY, 3);
        Assert.Equal(32f, card.ActorArtCacheOriginX, 3);
        Assert.Equal(32f, card.ActorArtCacheOriginY, 3);
        Assert.Equal(0.8f, card.ActorArtScaleX, 3);
        Assert.Equal(0.8f, card.ActorArtScaleY, 3);
        Assert.Equal(3f, card.ActorArtOffsetX, 3);
        Assert.Equal(4f, card.ActorArtOffsetY, 3);
        Assert.True(card.HasSheetArt);
        Assert.True(card.HasActorArtOverride);
        Assert.Equal("packet_plants.png", card.SheetTexture);
        Assert.Equal(0, card.SheetColumn);
        Assert.Equal(0, card.SheetRow);
        Assert.Equal(1f, card.SheetMaxScale, 3);
    }

    [Fact]
    public void BuriedMineIsEdible_RisingAndArmedRejectEatenDamageAndReports()
    {
        var host = new MineHost(42);
        var mine = ActorSimulation.Spawn(Catalog, MineDef, 7402, 200f, 277f, 2, 2, true, host);
        Assert.True(mine.CanBeEaten);
        Assert.False(ActorSimulation.ApplyDamage(mine, 4, DamageKind.Eaten, host));
        Assert.Equal(296, mine.Health);
        var reportsAfterBuriedBite = host.Events.Count(e => e.Type == ActorEventType.Damaged);
        Assert.Equal(1, reportsAfterBuriedBite);

        // Finish the buried countdown; this tick enters RISING and immediately blocks chewing.
        for (var i = 0; i < 1499; i++) { host.Tick++; ActorSimulation.Step(mine, host); }
        host.Tick++;
        ActorSimulation.Step(mine, host);
        Assert.Equal(ProximityMineComponent.StateRising, mine.State);
        Assert.False(mine.CanBeEaten);
        Assert.False(ActorSimulation.ApplyDamage(mine, 4, DamageKind.Eaten, host));
        Assert.Equal(296, mine.Health);
        Assert.Equal(reportsAfterBuriedBite, host.Events.Count(e => e.Type == ActorEventType.Damaged));

        for (var i = 0; i < 106; i++) { host.Tick++; ActorSimulation.Step(mine, host); }
        Assert.Equal(ProximityMineComponent.StateArmed, mine.State);
        Assert.False(mine.CanBeEaten);
        Assert.False(ActorSimulation.ApplyDamage(mine, 4, DamageKind.Eaten, host));
        Assert.False(mine.ApplyDamage(4, DamageKind.Eaten));
        Assert.Equal(296, mine.Health);
        Assert.Equal(reportsAfterBuriedBite, host.Events.Count(e => e.Type == ActorEventType.Damaged));
    }

    [Fact]
    public void Timing_SingleBodyUpdatePerTick_ArmedAt1606_EarliestExplosionAt1607()
    {
        // Local 0x445890 EffectSystem skips reanims whose +0x64 attachment flag is 1;
        // 0x45db60 PlantInitialize sets that flag on the body, so 0x463920 UpdateReanim runs
        // its one 0x471bc0 update per tick. anim_rise has 19 frames, step=18*0.01/19; the
        // strict >1.0 test reaches loopCount=1 on the 106th update and UpdatePotato observes
        // it on tick 1606 (1500 + 106), switching ARMED; the first ARMED check is tick 1607.
        var host = new MineHost(43);
        var mine = ActorSimulation.Spawn(Catalog, MineDef, 7405, 200f, 277f, 2, 2, true, host);
        for (var i = 0; i < 1500; i++) { host.Tick++; ActorSimulation.Step(mine, host); }
        Assert.Equal(ProximityMineComponent.StateRising, mine.State);
        Assert.Equal(106, mine.StateTimer);
        Assert.Equal(1500, host.Tick);
        var zombie = new ActorInstance();
        zombie.Initialize(Catalog.Get("Z_01"), 7406, mine.X + 19f, 240f, 2, 0, true);
        host.Zombie = zombie;
        for (var i = 0; i < 105; i++) { host.Tick++; ActorSimulation.Step(mine, host); }
        Assert.Equal(ProximityMineComponent.StateRising, mine.State);
        Assert.Equal(1, mine.StateTimer);
        Assert.Equal(1605, host.Tick);
        Assert.Empty(host.ExplosionSpecs);
        host.Tick++;
        ActorSimulation.Step(mine, host);
        Assert.Equal(ProximityMineComponent.StateArmed, mine.State);
        Assert.Equal(1606, host.Tick);
        Assert.Empty(host.ExplosionSpecs); // transition tick does not also run the ARMED check
        Assert.False(mine.RemoveRequested);
        host.Tick++;
        ActorSimulation.Step(mine, host);
        Assert.Equal(1607, host.Tick);
        Assert.Single(host.ExplosionSpecs);
        Assert.True(mine.RemoveRequested);
    }

    [Fact]
    public void ArmedMine_ZombieInEatPhaseCannotBiteButPlus49StillDetonates()
    {
        var (host, mine) = ArmedMine();
        var zombie = ActorSimulation.Spawn(Catalog, Catalog.Get("Z_01"), 7403, mine.X + 60f, 240f, 2, 0, true, host);
        zombie.Phase = ActorPhase.Attacking; // already stopped at the plant boundary
        zombie.AttackCooldown = 1;
        host.Plant = mine;
        host.Zombie = zombie;
        for (var i = 0; i < 24; i++)
        {
            host.Tick++;
            ActorSimulation.Step(zombie, host);
            ActorSimulation.Step(mine, host);
        }
        Assert.Equal(300, mine.Health);
        Assert.True(mine.IsAlive);
        Assert.Equal(ProximityMineComponent.StateArmed, mine.State);
        Assert.Empty(host.ExplosionSpecs);
        Assert.Empty(host.DamageRequests);
        Assert.DoesNotContain("chomp", host.Cues);
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.Damaged && e.ActorHandle == mine.Handle);
        Assert.Equal(ActorPhase.Attacking, zombie.Phase);

        // The same stationary eater enters the aExtraRange=30 band at dx=+49: overlap is -30.
        zombie.X = mine.X + 49f;
        host.Tick++;
        ActorSimulation.Step(mine, host);
        var spec = Assert.Single(host.ExplosionSpecs);
        Assert.Equal(1800, spec.Damage);
        Assert.Equal(60f, spec.RadiusPixels, 3);
        Assert.Equal(mine.Row, spec.Row);
        Assert.Equal(DamageFlags.HitsShieldAndBody | DamageFlags.DoesntLeaveBody, spec.Flags);
        Assert.True(mine.RemoveRequested);
    }

    [Theory]
    [InlineData(49f, true)]
    [InlineData(50f, false)]
    [InlineData(-108f, true)]
    [InlineData(-109f, false)]
    public void EatingExtraRange_ExpandsOverlapToMinus30_WithoutChangingNonEatingCase(float dx, bool explodes)
    {
        var (host, mine) = ArmedMine();
        var zombie = ActorSimulation.Spawn(Catalog, Catalog.Get("Z_01"), 7404, mine.X + dx, 240f, 2, 0, true, host);
        zombie.Phase = ActorPhase.Attacking;
        host.Plant = mine;
        host.Zombie = zombie;
        host.Tick++;
        ActorSimulation.Step(mine, host);
        Assert.Equal(explodes, host.ExplosionSpecs.Count == 1);
    }

    private sealed class MineHost : IActorHost
    {
        public MineHost(uint seed) => Rng = new Mt19937(seed);
        public int Tick { get; set; }
        public bool IsNight => false;
        public Mt19937 Rng { get; }
        public ActorInstance? Plant { get; set; }
        public ActorInstance? Zombie { get; set; }
        public List<string> Cues { get; } = new();
        public List<ActorEvent> Events { get; } = new();
        public List<ExplosionSpec> ExplosionSpecs { get; } = new();
        public List<(long Target, int Damage)> DamageRequests { get; } = new();
        public float GetRowY(int row) => 80f + row * 100f - 40f;
        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target) =>
            TryMakeTarget(Zombie, out target);
        public bool TryGetZombieTargetInRange(ActorInstance actor, float attackLeft, float attackRight,
            float eatingExtraRange, out ActorTarget target)
        {
            if (!TryMakeTarget(Zombie, out target)) return false;
            var body = ZombieBodySpan.From(Zombie!.Definition);
            var left = target.X + body.Left;
            var overlap = MathF.Min(attackRight, left + body.Width) - MathF.Max(attackLeft, left);
            var extra = Zombie!.Phase == ActorPhase.Attacking ? MathF.Max(0f, eatingExtraRange) : 0f;
            return overlap >= -extra;
        }
        private static bool TryMakeTarget(ActorInstance? actor, out ActorTarget target)
        {
            if (actor is { IsAlive: true })
            {
                target = new ActorTarget(actor.Handle, actor.ActorId, actor.X, actor.Y, actor.Row, actor.Health,
                    actor.Definition, actor.CanBeEaten);
                return true;
            }
            target = default;
            return false;
        }
        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target) =>
            TryMakeTarget(Plant, out target);
        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction) { }
        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind)
        {
            DamageRequests.Add((target.Handle, damage));
            if (target.Definition is not null && Plant is not null && target.Handle == Plant.Handle)
                ActorSimulation.ApplyDamage(Plant, damage, kind, this);
        }
        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }
        public void ExplosionRequest(ActorInstance source, in ExplosionSpec spec) => ExplosionSpecs.Add(spec);
        public void SunRequest(ActorInstance source, int value, float x, float y) { }
        public void ChompRequest(ActorInstance source, ActorTarget target) { }
        public void ReportActorEvent(in ActorEvent evt) => Events.Add(evt);
        public void PlayCue(string cue) => Cues.Add(cue);
    }
}
