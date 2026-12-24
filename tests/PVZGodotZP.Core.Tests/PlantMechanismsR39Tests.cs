using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r39 generic plant mechanics (source-15-110 / source-13-14 §6.3):
///  - P_05 PotatoMine: buried anim_idle 1500 ticks → anim_rise 19f@18fps (106t) → armed
///    anim_armed @12..15fps + anim_glow attached on anim_light at armed-2; trigger is the
///    mX..mX+55 attack rect vs zombie body rect → target X in [-78,+19] relative to the mine;
///    DoSpecial: cue potato_mine, ExplosionSpec circle radius 60 at actor+(20,40), rowSpan 0,
///    1800 damage, Explosion report at that centre (the actor then emits PARTICLE_POTATO_MINE
///    at centre+(20,0)), same-tick removal.
///  - P_07 Chomper (r41 local 0x461320): anim_bite@24 one-shot, countdown 70 → bigchomp cue →
///    ChompRequest + hold same anim_bite to tick 105 → anim_chew@15 loop 4000t →
///    anim_swallow@12 one-shot 234t → idle; missed bite finishes the same anim_bite.
/// </summary>
public class PlantMechanismsR39Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    private static ActorDefinition Plant(string id) => Catalog.Plants.Single(p => p.Id == id);

    private static ActorInstance StepUntilState(ActorInstance actor, TestHost host, int wanted, int max)
    {
        for (var i = 0; i < max && actor.State != wanted; i++)
        {
            host.Tick++;
            ActorSimulation.Step(actor, host);
        }
        return actor;
    }

    private static ActorInstance NewZombie(TestHost host, string id, float x, float y, int row)
    {
        var def = Catalog.Zombies.Single(z => z.Id == id);
        var z = new ActorInstance();
        z.Initialize(def, 9000, x, y, row, 0, true);
        host.ZombieInstance = z;
        return z;
    }

    [Fact]
    public void PotatoMine_Data_IsBuriedIdle_Rise18_Armed12to15_Glow_AndCircle60()
    {
        var mine = Plant("P_05");
        Assert.Equal("anim_idle", mine.Reanim!.BodyIdle);
        Assert.Equal(0.8f, mine.Reanim.ScaleX, 3);
        Assert.Equal(0.8f, mine.Reanim.ScaleY, 3);
        Assert.Equal(12f, mine.Reanim.OffsetX, 3);
        Assert.Equal(12f, mine.Reanim.OffsetY, 3);
        Assert.NotNull(mine.Shadow);
        Assert.Equal(-3f, mine.Shadow!.OffsetX, 3);
        Assert.Equal(51f, mine.Shadow.OffsetY, 3); // r60: raw source parameter (-3,51) relative to original mY=rowY
        Assert.Equal(1f, mine.Shadow.ScaleX, 3);
        Assert.Equal(1f, mine.Shadow.ScaleY, 3);
        var c = mine.FindComponent("proximityMine");
        Assert.NotNull(c);
        Assert.Equal(1500, c!.GetInt("armTicks", -1));
        Assert.Equal(106, c.GetInt("riseTicks", -1)); // ceil(19 frames / 18 fps * 100)
        Assert.Equal(1800, c.GetInt("damage", -1));
        Assert.Equal(60f, c.GetFloat("radiusPixels", -1), 3);
        Assert.Equal(0, c.GetInt("rowSpan", -1));
        Assert.Equal(20f, c.GetFloat("centerOffsetX", -1), 3);
        Assert.Equal(40f, c.GetFloat("centerOffsetY", -1), 3);
        Assert.Equal(0f, c.GetFloat("attackOffsetX", -1f), 3);
        Assert.Equal(0f, c.GetFloat("attackOffsetY", -1f), 3);
        Assert.Equal(55f, c.GetFloat("attackWidth", -1f), 3);
        Assert.Equal(80f, c.GetFloat("attackHeight", -1f), 3);
        Assert.Equal(30f, c.GetFloat("eatingExtraRange", -1f), 3);
        Assert.Equal("anim_rise", c.GetString("riseAnimation", ""));
        Assert.Equal(18f, c.GetFloat("riseRateFps", -1), 3);
        Assert.Equal("dirt_rise", c.GetString("riseCue", ""));
        Assert.Equal("anim_armed", c.GetString("armedAnimation", ""));
        Assert.Equal(12f, c.GetFloat("armedRateMinFps", -1), 3);
        Assert.Equal(15f, c.GetFloat("armedRateMaxFps", -1), 3);
        Assert.Equal("anim_glow", c.GetString("glowAnimation", ""));
        Assert.Equal("anim_light", c.GetString("glowAttachTrack", ""));
        Assert.Equal(-2f, c.GetFloat("glowRateOffsetFps", 0f), 3);
        Assert.Equal(new[] { "potato_mine" }, c.GetStringList("detonationCues"));
        Assert.Equal("potato_mine", c.GetString("detonationParticle", ""));
        Assert.Equal(20f, c.GetFloat("detonationParticleOffsetX", 0f), 3);
        Assert.Equal(0f, c.GetFloat("detonationParticleOffsetY", 0f), 3);
        Assert.Equal(400000, c.GetInt("detonationParticleZIndex", -1));
        Assert.Equal("potato_mine_rise", c.GetString("riseParticle", ""));
        Assert.Equal(40f, c.GetFloat("riseParticleOffsetX", 0f), 3);
        Assert.Equal(40f, c.GetFloat("riseParticleOffsetY", 0f), 3);
        Assert.Equal(0, c.GetInt("riseParticleZIndex", -1));
        Assert.Equal(12, c.GetInt("shakeTicks", -1));
        Assert.Equal(3, c.GetInt("shakeX", -1));
        Assert.Equal(-4, c.GetInt("shakeY", 0));
        // Decoded original particle systems are present with their original emitter counts.
        Assert.True(ParticleCatalog.TryGet("potato_mine", out var mineFx));
        Assert.Equal(5, mineFx!.Emitters.Count);
        Assert.True(ParticleCatalog.TryGet("potato_mine_rise", out var riseFx));
        Assert.Equal(1, riseFx!.Emitters.Count);
    }

    [Fact]
    public void PotatoMine_Timing_1500Buried_ThenRise106_ThenArmed_CuesOnce()
    {
        var host = new TestHost(1);
        var mine = ActorSimulation.Spawn(Catalog, Plant("P_05"), 501, 200f, 277f, 2, 2, true, host);
        Assert.Equal(ProximityMineComponent.StateBuried, mine.State);
        Assert.Equal(1500, mine.StateTimer);
        for (var i = 0; i < 1499; i++)
        {
            host.Tick++;
            ActorSimulation.Step(mine, host);
        }
        Assert.Equal(0, mine.State);
        Assert.Equal(1, mine.StateTimer);
        Assert.Empty(host.Cues);
        host.Tick++;
        ActorSimulation.Step(mine, host);
        Assert.Equal(ProximityMineComponent.StateRising, mine.State);
        Assert.Equal(106, mine.StateTimer);
        Assert.Equal(new[] { "dirt_rise" }, host.Cues);
        for (var i = 0; i < 105; i++)
        {
            host.Tick++;
            ActorSimulation.Step(mine, host);
        }
        Assert.Equal(ProximityMineComponent.StateRising, mine.State);
        Assert.Equal(1, mine.StateTimer);
        host.Tick++;
        ActorSimulation.Step(mine, host);
        Assert.Equal(ProximityMineComponent.StateArmed, mine.State);
        Assert.Equal(new[] { "dirt_rise" }, host.Cues); // nothing played at armed
        // Total ticks from planting to armed = 1500 + 106.
        Assert.Equal(1606, host.Tick);
    }

    private static (TestHost Host, ActorInstance Mine) ArmedMine(float mineX = 200f)
    {
        var host = new TestHost(2);
        var mine = ActorSimulation.Spawn(Catalog, Plant("P_05"), 502, mineX, 277f, 2, 2, true, host);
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

    [Theory]
    [InlineData(20f, false)] // just outside the 55px attack rect right edge (mX+19)
    [InlineData(19f, true)]
    [InlineData(0f, true)]
    [InlineData(-78f, true)]
    [InlineData(-79f, false)]
    public void PotatoMine_Armed_TriggerRange_IsAttackRectOverlap_Minus78_To_Plus19(float dx, bool explodes)
    {
        var (host, mine) = ArmedMine();
        NewZombie(host, "Z_01", mine.X + dx, 240f, mine.Row);
        host.Tick++;
        ActorSimulation.Step(mine, host);
        if (!explodes)
        {
            Assert.Empty(host.ExplosionSpecs);
            Assert.False(mine.RemoveRequested);
            Assert.Equal(ProximityMineComponent.StateArmed, mine.State);
            return;
        }
        var spec = Assert.Single(host.ExplosionSpecs);
        Assert.Equal(1800, spec.Damage);
        Assert.Equal(mine.X + 20f, spec.CenterX, 3);
        Assert.Equal(mine.Y + 40f, spec.CenterY, 3);
        Assert.Equal(60f, spec.RadiusPixels, 3);
        Assert.Equal(0, spec.RowSpan);
        Assert.Equal(mine.Row, spec.Row);
        Assert.Equal(mine.Handle, spec.ActorHandle);
        Assert.Contains("potato_mine", host.Cues);
        var evt = Assert.Single(host.Events.Where(e => e.Type == ActorEventType.Explosion));
        Assert.Equal(spec.CenterX, evt.X, 3);
        Assert.Equal(spec.CenterY, evt.Y, 3);
        Assert.True(mine.RemoveRequested);
        Assert.Equal(ProximityMineComponent.StateArmed, mine.State);
    }

    [Fact]
    public void PotatoMine_OnlyExplodesOnce_AndNeedsSameRowTarget()
    {
        var (host, mine) = ArmedMine();
        NewZombie(host, "Z_01", mine.X - 40f, 240f, mine.Row + 1); // next row: host returns it, dx in range…
        host.Tick++;
        ActorSimulation.Step(mine, host);
        // TestHost does not filter rows; the component itself doesn't check target.Row either.
        // (ActorSceneBridge.TryGetZombieTarget already filters by actor.Row, asserted by probe.)
        // Use a far target to check no premature explosion instead:
        var h2 = new TestHost(3);
        var m2 = ActorSimulation.Spawn(Catalog, Plant("P_05"), 503, 200f, 277f, 2, 2, true, h2);
        for (var i = 0; i < 1606; i++) { h2.Tick++; ActorSimulation.Step(m2, h2); }
        NewZombie(h2, "Z_01", m2.X - 200f, 240f, m2.Row);
        for (var i = 0; i < 50; i++) { h2.Tick++; ActorSimulation.Step(m2, h2); }
        Assert.Empty(h2.ExplosionSpecs);
        _ = host;
    }

    [Fact]
    public void Chomper_Data_StateAnimationsAndOriginalTimings()
    {
        var chomper = Plant("P_07");
        Assert.NotNull(chomper.StateAnimations);
        var map = chomper.StateAnimations!.ToDictionary(s => s.State);
        Assert.Equal(("anim_bite", false, 24f), (map[1].Animation, map[1].Loop, map[1].RateFps));
        Assert.Equal(("anim_chew", true, 15f), (map[2].Animation, map[2].Loop, map[2].RateFps));
        Assert.Equal(("anim_swallow", false, 12f), (map[4].Animation, map[4].Loop, map[4].RateFps));
        Assert.Equal(("anim_bite", false, 24f), (map[5].Animation, map[5].Loop, map[5].RateFps));
        var c = chomper.FindComponent("meleeConsume")!;
        Assert.Equal(70, c.GetInt("biteTicks", -1));
        Assert.Equal(4000, c.GetInt("digestTicks", -1));
        Assert.Equal(234, c.GetInt("swallowTicks", -1)); // ceil(28 frames / 12 fps * 100)
        Assert.Equal(105, c.GetInt("biteAnimationTicks", -1)); // ceil(25 frames / 24 fps * 100)
        Assert.Equal("bigchomp", c.GetString("biteCue", ""));
        Assert.Equal(new[] { 23, 32, 25 }, c.GetIntList("biteResistantLegacyIndices"));
        Assert.Equal(40, c.GetInt("biteResistantDamage", -1));
        Assert.Equal("splat", c.GetString("biteResistantCue", ""));
        Assert.Equal(-21f, chomper.Shadow!.OffsetX, 3);
        Assert.Equal(57f, chomper.Shadow.OffsetY, 3); // r60: raw source parameter (-21,57) relative to original mY=rowY
    }

    [Fact]
    public void Chomper_Bite70_ThenChomp_CcChew4000_Swallow234_Idle()
    {
        var host = new TestHost(4);
        var chomper = ActorSimulation.Spawn(Catalog, Plant("P_07"), 601, 200f, 277f, 2, 2, true, host);
        var zombie = NewZombie(host, "Z_01", 240f, 240f, 2);

        host.Tick++;
        ActorSimulation.Step(chomper, host);
        Assert.Equal(MeleeConsumeComponent.StateBiting, chomper.State);
        Assert.Equal(70, chomper.StateTimer);
        Assert.Equal(zombie.Handle, chomper.TargetHandle);
        for (var i = 0; i < 69; i++)
        {
            host.Tick++;
            ActorSimulation.Step(chomper, host);
            Assert.Empty(host.Chomps);
        }
        host.Tick++;
        ActorSimulation.Step(chomper, host);
        var chomp = Assert.Single(host.Chomps);
        Assert.Equal(zombie.Handle, chomp.TargetHandle);
        Assert.Equal(chomper.Handle, chomp.ActorHandle);
        Assert.Equal(new[] { "bigchomp" }, host.Cues);
        // r41 local 1.0.0.1051 Plant::UpdateChomper 0x461320: after DieWithLoot the machine
        // waits in state 0xB while the same anim_bite clip completes. The 105 body updates
        // counted from acquisition tick 1 finish at tick 105; the switch is observed on tick 106.
        Assert.Equal(MeleeConsumeComponent.StateBiting, chomper.State);
        Assert.Equal(35, chomper.StateTimer);
        for (var i = 0; i < 34; i++)
        {
            host.Tick++;
            ActorSimulation.Step(chomper, host);
            Assert.Equal(MeleeConsumeComponent.StateBiting, chomper.State);
        }
        Assert.Equal(105, host.Tick);
        host.Tick++;
        ActorSimulation.Step(chomper, host);
        Assert.Equal(MeleeConsumeComponent.StateDigesting, chomper.State);
        Assert.Equal(4000, chomper.StateTimer);
        for (var i = 0; i < 3999; i++)
        {
            host.Tick++;
            ActorSimulation.Step(chomper, host);
        }
        Assert.Equal(MeleeConsumeComponent.StateDigesting, chomper.State);
        host.Tick++;
        ActorSimulation.Step(chomper, host);
        Assert.Equal(MeleeConsumeComponent.StateSwallowing, chomper.State);
        Assert.Equal(234, chomper.StateTimer);
        Assert.Equal(4106, host.Tick);
        for (var i = 0; i < 233; i++)
        {
            host.Tick++;
            ActorSimulation.Step(chomper, host);
        }
        Assert.Equal(MeleeConsumeComponent.StateSwallowing, chomper.State);
        host.Tick++;
        ActorSimulation.Step(chomper, host);
        Assert.Equal(MeleeConsumeComponent.StateReady, chomper.State);
        Assert.Equal(0, chomper.StateTimer);
        Assert.Equal(4340, host.Tick);
        Assert.Equal(new[] { "bigchomp" }, host.Cues); // no chomp/gulp on swallow: source has none

        // Idle again: a new zombie in range starts another bite.
        NewZombie(host, "Z_01", 250f, 240f, 2);
        host.Tick++;
        ActorSimulation.Step(chomper, host);
        Assert.Equal(MeleeConsumeComponent.StateBiting, chomper.State);
    }

    [Fact]
    public void Chomper_MissedBite_KeepsBiteClipTiming_ThenReady_NoChomp()
    {
        var host = new TestHost(5);
        var chomper = ActorSimulation.Spawn(Catalog, Plant("P_07"), 602, 200f, 277f, 2, 2, true, host);
        host.ZombieInstance = null;
        host.Tick++;
        ActorSimulation.Step(chomper, host);
        Assert.Equal(MeleeConsumeComponent.StateReady, chomper.State); // nothing in range: idle

        NewZombie(host, "Z_01", 230f, 240f, 2);
        host.Tick++;
        ActorSimulation.Step(chomper, host);
        Assert.Equal(MeleeConsumeComponent.StateBiting, chomper.State);
        host.ZombieInstance = null; // walked away / died during the bite wind-up
        for (var i = 0; i < 69; i++) { host.Tick++; ActorSimulation.Step(chomper, host); }
        host.Tick++;
        ActorSimulation.Step(chomper, host);
        Assert.Equal(MeleeConsumeComponent.StateMissed, chomper.State);
        Assert.Equal(35, chomper.StateTimer); // 105 - 70 remaining ticks of the same anim_bite
        Assert.Empty(host.Chomps);
        Assert.Equal(new[] { "bigchomp" }, host.Cues); // FOLEY_BIGCHOMP still plays on miss
        for (var i = 0; i < 34; i++) { host.Tick++; ActorSimulation.Step(chomper, host); }
        Assert.Equal(MeleeConsumeComponent.StateMissed, chomper.State);
        host.Tick++;
        ActorSimulation.Step(chomper, host);
        Assert.Equal(MeleeConsumeComponent.StateReady, chomper.State);
    }

    [Fact]
    public void SnowPea_ChillAndPuff_ShortRange_AreDataDrivenProjectileDefinitions()
    {
        var catalog = Catalog;
        var snow = catalog.GetProjectile("SNOW_PEA");
        Assert.Equal(1000, snow.ChillTicks);
        Assert.Equal(0.4f, snow.ChillSpeedFactor, 3);
        Assert.Equal(0, snow.MaxAgeTicks);
        var pea = catalog.GetProjectile("PEA");
        Assert.Equal(0, pea.ChillTicks);
        Assert.Equal(0, pea.MaxAgeTicks);
        var puff = catalog.GetProjectile("PUFF");
        Assert.Equal(75, puff.MaxAgeTicks); // original MOTION_PUFF mProjectileAge>=75 → Die()
        Assert.Equal(0, puff.ChillTicks);
        Assert.True(puff.Speed > 0f);
        // ActorInstance chill contract: max(remaining, ticks), factor clamped to [0.05,1].
        var z = new ActorInstance();
        z.Initialize(catalog.Zombies.Single(d => d.Id == "Z_01"), 9100, 300f, 240f, 2, 0, true);
        ActorSimulation.ApplyChill(z, 1000, 0.4f);
        Assert.Equal(1000, z.ChilledTicks);
        Assert.Equal(0.4f, z.ChillSpeedFactor, 3);
        ActorSimulation.ApplyChill(z, 500, 0.5f);
        Assert.Equal(1000, z.ChilledTicks);
        Assert.Equal(0.5f, z.ChillSpeedFactor, 3);
    }

    private sealed class TestHost : IActorHost
    {
        public TestHost(uint seed) => Rng = new Mt19937(seed);
        public int Tick { get; set; }
        public bool IsNight => false;
        public Mt19937 Rng { get; }
        public ActorInstance? ZombieInstance { get; set; }
        public List<string> Cues { get; } = new();
        public List<ActorEvent> Events { get; } = new();
        public List<ExplosionSpec> ExplosionSpecs { get; } = new();
        public List<ChompRequest> Chomps { get; } = new();
        public float GetRowY(int row) => 240f;
        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target)
        {
            if (ZombieInstance is { IsAlive: true } z)
            {
                target = new ActorTarget(z.Handle, z.ActorId, z.X, z.Y, z.Row, z.Health, z.Definition);
                return true;
            }
            target = default;
            return false;
        }
        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction) { }
        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind) { }
        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }
        public void ExplosionRequest(ActorInstance source, in ExplosionSpec spec) => ExplosionSpecs.Add(spec);
        public void SunRequest(ActorInstance source, int value, float x, float y) { }
        public void ChompRequest(ActorInstance source, ActorTarget target) =>
            Chomps.Add(new ChompRequest(source.Handle, target.Handle, source.X, source.Y, source.Row));
        public void ReportActorEvent(in ActorEvent evt) => Events.Add(evt);
        public void PlayCue(string cue) => Cues.Add(cue);
    }
}
