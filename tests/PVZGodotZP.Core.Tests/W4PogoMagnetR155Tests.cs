using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r155 W4 Z_19 POGO_ZOMBIE and P_32 MAGNET_SHROOM core contract. Source: PvZ-Portable
/// Zombie.cpp 602-611/1199-1203/1402-1428/1430-1525/4111-4154/6832/8025-8028/9538-9551/
/// 8951-8954/3566-3570/3786-3792/8082/8640-8643; Plant.cpp 1840-2159, Plant.h 85-86,
/// 130-155, 3015-3027, 3693-3802. Evidence card docs/POGO_MAGNET_R141.md.
/// </summary>
public class W4PogoMagnetR155Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();
    private static GameData Data => GameDataLoader.LoadEmbedded();

    private sealed class R155Host : NullActorHost, IActorHost
    {
        public R155Host(uint seed = 0x155u) : base(seed) { Terrain = TerrainKind.Fog; IsNight = true; }
        public bool TrackCenterAvailable { get; set; }
        public int TrackCenterCalls { get; private set; }
        public List<MagnetLadderItem> Ladders { get; } = new();
        public List<MagnetLadderItem> LadderRequests { get; } = new();
        public bool TryGetActorTrackCenter(ActorInstance actor, string track, out ActorPoint point)
        {
            TrackCenterCalls++;
            if (!TrackCenterAvailable) { point = default; return false; }
            point = new ActorPoint(actor.X + 20f, actor.Y + 30f);
            return true;
        }
        public IReadOnlyList<MagnetLadderItem> MagnetLadders => Ladders;
        public void MagnetLadderRequest(ActorInstance plant, in MagnetLadderItem ladder) => LadderRequests.Add(ladder);
        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target) =>
            TryGetPlantTarget(actor, ZombiePlantAttackType.Chew, out target);
        public bool TryGetPlantTarget(ActorInstance actor, ZombiePlantAttackType attackType, out ActorTarget target)
        {
            target = default;
            var plant = Plants.FirstOrDefault();
            if (plant is null) return false;
            target = new ActorTarget(plant.Handle, plant.ActorId, plant.X, plant.Y, plant.Row, plant.Health,
                plant.Definition, plant.CanBeEaten, plant.Sleeping);
            return true;
        }
    }

    private static ActorInstance SpawnZombie(R155Host host, string id, float x, int row, long handle)
    {
        var a = ActorSimulation.Spawn(Catalog, Catalog.Get(id), handle, x, 0f, row, 0, true, host);
        host.Zombies.Add(a);
        return a;
    }

    private static ActorInstance SpawnPlant(R155Host host, string id, int col, int row, long handle)
    {
        var a = ActorSimulation.Spawn(Catalog, Catalog.Get(id), handle, BoardGeometry.GridToPixelX(col),
            BoardGeometry.GridToPixelY(col, row, host.Terrain), row, col, true, host);
        host.Plants.Add(a);
        return a;
    }

    private static void Tick(R155Host host, params ActorInstance[] actors)
    {
        host.Advance();
        for (var i = 0; i < actors.Length; i++) ActorSimulation.Step(actors[i], host);
    }

    // ------------------------------------------------------------------ data

    [Fact]
    public void Data_Pogo_IsImplementedWithSourceStatsReanimWalkDeathShadowAndComponents()
    {
        var c = Catalog.Get("Z_19");
        Assert.Equal(ActorImplementationStatus.Implemented, c.Status);
        Assert.Equal("POGO_ZOMBIE", c.LegacyId);
        Assert.Equal(18, c.LegacyIndex);
        Assert.Equal(500, c.Health);
        Assert.Equal(20, Catalog.Zombies.Count(z => z.Status == ActorImplementationStatus.Implemented)); // W5 M1 R49: + Z_21 BUNGEE (r160 19: + Z_20 YETI)
        Assert.Contains("pogo", c.Components.Select(x => x.Type));
        var walker = c.FindComponent("walker")!;
        Assert.Equal(0.45f, walker.GetFloat("speedMin", 0f)); // PickRandomSpeed ZOMBIE_POGO .45
        Assert.Equal(0.45f, walker.GetFloat("speedMax", 0f));
        Assert.Equal("Zombie_pogo", c.Reanim!.Body);
        Assert.Equal("anim_walk", c.Reanim.Walk);
        Assert.Equal(40, c.Reanim.EatFrameCount);
        Assert.Equal("anim_death", c.Reanim.Death);
        var walk = c.Walk!;
        Assert.Equal("anim_walk", walk.Animation);
        Assert.Equal("", walk.AlternativeAnimation);
        Assert.Equal(29, walk.StartFrame);
        Assert.Equal(75, walk.EndFrame);
        Assert.Equal(47, walk.FrameCount);
        Assert.Equal(47, walk.GroundX.Count);
        Assert.Equal(-9.800000190734863f, walk.GroundX[0], 4);
        Assert.Equal(40f, walk.GroundX[^1], 4);
        Assert.Equal(49.8f, walk.Distance, 3);
        Assert.Equal(walk.Scale, walk.PixelsPerUnit, 4);
        var death = c.Death!;
        Assert.Equal(39, death.AnimationFrames);
        Assert.Equal(24f, death.RateMin);
        Assert.Equal(30f, death.RateMax);
        Assert.Equal(0.84f, death.FallingSoundTime);
        Assert.Equal("", death.AlternativeAnimation);
        Assert.Equal("", death.WaterAnimation);
        var ds = c.DamageStates!;
        Assert.Equal("particles/ZombiePogoHead.png", ds.HeadParticle!.Image);
        Assert.Equal("reanim/Zombie_outerarm_hand.png", ds.ArmParticle!.Image);
        Assert.Equal("IMAGE_REANIM_ZOMBIE_POGO_OUTERARM_UPPER2", ds.ArmUpperImage);
        Assert.Equal(3, ds.ArmExtraImageOverrides.Count);
        Assert.Equal("Zombie_pogo_stick", ds.ArmExtraImageOverrides[1].Track);
        Assert.Equal(1, ds.HeadParticleExtras.Count);
        Assert.Equal("reanim/Zombie_paper_glasses.png", ds.HeadParticleExtras[0].Image);
        Assert.Equal(15f, c.VisualRootOffset!.X);
        Assert.Equal(8f, c.VisualRootOffset.Y); // -8 + GetDrawPos POGO +16
        Assert.Equal(8f, c.Shadow!.OffsetX);
        Assert.Equal(100f, c.Shadow.OffsetY);
        Assert.NotNull(c.MowerSquash);
        Assert.Equal("particles/ZombiePogoHead.png", c.MowerSquash!.HeadParticle!.Image);
        var pogo = c.Pogo!;
        Assert.Equal(80, pogo.BounceTime);
        Assert.Equal(-16f, pogo.RowYOffset);
        Assert.Equal(0.45f, pogo.BounceSpeed);
        Assert.Equal(40f, pogo.BounceAnimationRateFps);
        Assert.Equal(20, pogo.BouncingState);
        Assert.Equal(27, pogo.ForwardBounce2State);
        Assert.Equal(70, pogo.TallNutCheckPhaseCounter);
        Assert.Equal(7, pogo.AnimationResetPhaseCounter);
        Assert.Equal(5, pogo.FoleyPhaseCounter);
        Assert.Equal(0.2f, c.Appearance!.VariantChance); // POGO clears mVariant after the shared roll
        Assert.Equal(120f, c.Melee!.Width);
        Assert.Equal(36f, c.Melee.BodyLeft);
        Assert.Equal(10f, c.Melee.AttackLeft);
        Assert.Equal(30f, c.Melee.AttackWidth);
    }

    [Fact]
    public void Data_Magnet_IsImplementedWithSourceStatsReanimBlinkShadowAndMagnetBlock()
    {
        var c = Catalog.Get("P_32");
        Assert.Equal(ActorImplementationStatus.Implemented, c.Status);
        Assert.Equal("MAGNET_SHROOM", c.LegacyId);
        Assert.Equal(31, c.LegacyIndex);
        Assert.Equal(300, c.Health);
        Assert.Equal(0, c.Damage);
        Assert.Equal(0, c.AttackInterval);
        Assert.True(c.Nocturnal);
        Assert.Equal(new[] { "health", "magnetShroom" }, c.Components.Select(x => x.Type).ToArray());
        var plant = Data.GetPlant("MAGNET_SHROOM");
        Assert.Equal(100, plant.Cost);
        Assert.Equal(750, plant.RechargeTicks);
        Assert.Equal(31, plant.SeedIndex);
        Assert.Equal("Magnetshroom", c.Reanim!.Body);
        Assert.Equal("anim_idle", c.Reanim.BodyIdle);
        Assert.Empty(c.Reanim.HiddenTracks);
        Assert.Equal(10f, c.BodyRate!.InitialMinFps);
        Assert.Equal(15f, c.BodyRate.InitialMaxFps);
        var clip = Assert.Single(c.Blink!.Clips);
        Assert.Equal("anim_blink", clip.Animation);
        Assert.Equal(3, clip.Frames);
        Assert.Equal(0, c.Blink.ClipRoll);
        Assert.Equal("body", c.Blink.AttachTo);
        Assert.Equal("anim_face", c.Blink.AttachTrack);
        Assert.Equal("anim_eye", c.Blink.HideTrackPrefix);
        Assert.Equal("actor", c.Shadow!.Layer);
        Assert.Equal(-3f, c.Shadow.OffsetX);
        Assert.Equal(51f, c.Shadow.OffsetY);
        Assert.Equal(1f, c.Shadow.ScaleX);
        var m = c.MagnetShroom!;
        Assert.Equal(26, m.SuckingState);
        Assert.Equal(27, m.ChargingState);
        Assert.Equal(1500, m.SuckCountdownTicks);
        Assert.Equal(12f, m.SuckRateFps);
        Assert.Equal(26, m.SuckAnimationFrames);
        Assert.Equal(20, m.SuckBlendTicks);
        Assert.Equal("anim_nonactive_idle2", m.ChargeAnimation);
        Assert.Equal(2f, m.ChargeRateFps);
        Assert.Equal(20, m.ChargeBlendTicks);
        Assert.Equal(30, m.IdleBlendTicks);
        Assert.Equal(270f, m.Radius);
        Assert.Equal(320f, m.EatingRadius);
        Assert.Equal(20f, m.CenterOffsetY);
        Assert.Equal(2, m.RowSpan);
        Assert.Equal(80f, m.RowDistancePenalty);
        Assert.Equal(5, m.MaxItems);
        Assert.Equal("magnetshroom", m.Cue);
        Assert.Equal(62f, m.PailImageWidth);
        Assert.Equal(67f, m.PailImageHeight);
        Assert.Equal(77f, m.LadderImageWidth); // ladder + pogo share IMAGE_REANIM_ZOMBIE_LADDER_5
        Assert.Equal(121f, m.LadderImageHeight);
        Assert.Equal(26, FoleyCueTable.Get("pogo_zombie").FoleyType);
        Assert.Equal(4f, FoleyCueTable.Get("pogo_zombie").PitchRange);
        Assert.Equal(42, FoleyCueTable.Get("magnetshroom").FoleyType);
        Assert.Equal(2f, FoleyCueTable.Get("magnetshroom").PitchRange);
        Assert.True(ParticleCatalog.TryGet("zombie_pogo", out var stick));
        Assert.Equal(1, stick.Emitters.Count);
        Assert.Equal(40f, stick.Emitters[0].SystemDuration.Nodes[0].Lo, 3);
        Assert.Equal(40f, stick.Emitters[0].SystemDuration.Nodes[0].Hi, 3);
        Assert.True(ParticleCatalog.TryGet("zombie_pogo_head", out var pogoHead));
        Assert.Equal(2, pogoHead.Emitters.Count);
        Assert.Equal("IMAGE_REANIM_ZOMBIE_PAPER_GLASSES", pogoHead.Emitters[1].Image);
    }

    // ------------------------------------------------------------------ Pogo state machine

    [Fact]
    public void Pogo_Spawn_SetsBouncingPhaseCounterHasObjectRectSpeedRowOffsetAndPreviewVariant()
    {
        var host = new R155Host(0x15501u);
        var p = SpawnZombie(host, "Z_19", 500f, 2, 1);
        Assert.Equal(PogoComponent.StateBouncing, p.State);
        Assert.InRange(p.StateTimer, 1, 80);
        Assert.True(p.HasObject);
        Assert.Equal(0f, p.Altitude);
        Assert.Equal(0.45f, p.Speed);
        Assert.True(p.ComponentOwnsWalk);
        Assert.True(p.HasAttackRectOverride);
        Assert.Equal(10f, p.AttackLeftOverride);
        Assert.Equal(30f, p.AttackWidthOverride);
        Assert.Equal(0f, p.BodyTopOffset);
        Assert.Equal(-16f, p.RowYOffset);
        Assert.Equal(host.GetZombieRowY(500f, 2) - 16f, p.Y, 3);
        Assert.True(p.ShadowAddsAltitude);
        Assert.False(p.Variant);
        Assert.Equal(PogoComponent.StateBouncing, p.State); // preview branch also enters 20
        var preview = ActorSimulation.Spawn(Catalog, Catalog.Get("Z_19"), 2, 500f, 100f, 2, 0, false, host, isPreview: true);
        Assert.Equal(PogoComponent.StateBouncing, preview.State);
        Assert.True(preview.HasObject);
        Assert.False(preview.Variant);
        // Rand(80)+1 must be the next board token after Initialize's generic draws.
        var reference = new Mt19937(0x15501u);
        _ = reference.NextBelow(5);      // variant roll (!Rand(5)) in Spawn (x roll skipped: pinned)
        _ = reference.NextBelow(101);    // groan counter mGroanCounter=Rand(101)+400
        // Walker OnSpawn: PickRandomSpeed .45 consumes no RNG; RollWalkAnimation burns one Rand(2).
        _ = reference.NextBelow(2);
        var expectedCounter = reference.NextBelow(80) + 1;
        var host2 = new R155Host(0x15501u);
        var p2 = SpawnZombie(host2, "Z_19", 500f, 2, 1);
        Assert.Equal(expectedCounter, p2.StateTimer);
    }

    [Fact]
    public void Pogo_BounceAltitude_FollowsSourceBounceSlowMiddleCurve()
    {
        var spec = Catalog.Get("Z_19").Pogo!;
        Assert.Equal(9f, PogoComponent.BounceAltitude(80, 40f, spec), 4);
        Assert.Equal(49f, PogoComponent.BounceAltitude(40, 40f, spec), 3); // 40 + 9 at the peak
        Assert.Equal(9f, PogoComponent.BounceAltitude(0, 40f, spec), 4);
        Assert.Equal(59f, PogoComponent.BounceAltitude(40, 50f, spec), 3); // HIGH_BOUNCE_1 height 50 + 9
        Assert.Equal(99f, PogoComponent.BounceAltitude(40, 90f, spec), 3); // FORWARD_BOUNCE_2 90 + 9
        Assert.Equal(179f, PogoComponent.BounceAltitude(40, 170f, spec), 3); // FORWARD_BOUNCE_7 170 + 9
        var host = new R155Host(0x15502u);
        var p = SpawnZombie(host, "Z_19", 500f, 2, 1);
        p.State = 21; // HIGH_BOUNCE_1 = 50
        p.StateTimer = 40;
        Tick(host, p); // counter -> 39
        var warp = (39 - 80f) / -80f;
        var b = 1f - MathF.Abs(2f * warp - 1f);
        var expected = (50f + 9f) * (2f * b - b * b) - (50f + 9f) + (50f + 9f);
        _ = expected;
        Assert.Equal(PogoComponent.BounceAltitude(39, 50f, spec), p.Altitude, 4);
        Assert.True(p.Altitude > 50f);
    }

    [Fact]
    public void Pogo_Tick_MovesAtVelXWithChilledFactor_AndFreezesDoNotDecrement()
    {
        var host = new R155Host(0x15503u);
        var p = SpawnZombie(host, "Z_19", 500f, 2, 1);
        p.StateTimer = 40;
        var x = p.X;
        Tick(host, p);
        Assert.Equal(x - 0.45f, p.X, 4);
        Assert.Equal(39, p.StateTimer);
        p.ChilledTicks = 2000;
        x = p.X;
        Tick(host, p);
        Assert.Equal(x - 0.45f * 0.4f, p.X, 4);
        Assert.Equal(38, p.StateTimer);
        p.IceTrapTicks = 2;
        x = p.X;
        var alt = p.Altitude;
        Tick(host, p);
        Assert.Equal(x, p.X, 5); // IsImmobilizied skips walking and UpdateZombiePogo
        Assert.Equal(38, p.StateTimer);
        Assert.Equal(alt, p.Altitude);
        Assert.False(IceTrapRules.CanBeFrozen(p)); // 8082 IsBouncingPogo
        Assert.True(IceTrapRules.CanBeChilled(p));  // CanBeChilled has no Pogo exclusion
        Assert.True(CombatEligibility.EffectedByDamage(p, DamageRangeFlags.Ground)); // not flying; altitude is not in the flags
        Assert.True(p.Altitude > 0f);
    }

    [Fact]
    public void Pogo_CounterZero_NoTarget_ReturnsToBouncing80_WithPresentTarget_RotatesHighAndForward()
    {
        var host = new R155Host(0x15504u);
        var p = SpawnZombie(host, "Z_19", 500f, 2, 1);
        p.StateTimer = 1;
        Tick(host, p);
        Assert.Equal(20, p.State);
        Assert.Equal(80, p.StateTimer);
        Assert.Equal(0.45f, p.Speed);
        // Put a Vault target in the host.
        var plant = SpawnPlant(host, "P_01", 4, 2, 900);
        p.StateTimer = 1;
        Tick(host, p);
        Assert.Equal(21, p.State); // BOUNCING -> HIGH_BOUNCE_1
        Assert.Equal(80, p.StateTimer);
        Assert.Equal(0f, p.Speed);
        // HIGH_BOUNCE_1 counter 0 -> FORWARD_BOUNCE_2 with mVelX=(mX-plantX+60)/80
        var expectedX = p.X;
        p.StateTimer = 1;
        Tick(host, p);
        Assert.Equal(27, p.State);
        Assert.Equal(80, p.StateTimer);
        Assert.Equal((expectedX - plant.X + 60f) / 80f, p.Speed, 4);
        // FORWARD_BOUNCE_2 -> HIGH_BOUNCE_1 (mVelX=0) on the next pc==0 when no Tall-nut is there.
        p.StateTimer = 1;
        Tick(host, p);
        Assert.Equal(21, p.State);
        Assert.Equal(0f, p.Speed);
        Assert.True(plant.IsAlive);
        _ = host;
    }

    [Fact]
    public void Pogo_ForwardBounce2Counter70_TallNut_BonksBreaksAndDropsTheStickWithoutParticle()
    {
        var host = new R155Host(0x15505u);
        var p = SpawnZombie(host, "Z_19", 420f, 2, 1);
        var tall = SpawnPlant(host, "P_24", 4, 2, 900);
        p.State = 27;
        p.StateTimer = 71;
        p.Speed = 3.25f;
        p.Altitude = 88f;
        var cuesBefore = host.Cues.Count;
        var eventsBefore = host.Events.Count;
        Tick(host, p);
        Assert.Equal(0, p.State);
        Assert.False(p.HasObject);
        Assert.True(p.Falling);
        Assert.Equal(20f, p.AttackLeftOverride);
        Assert.Equal(50f, p.AttackWidthOverride);
        Assert.Equal(17f, p.BodyTopOffset);
        Assert.Equal(0.45f, p.Speed);
        Assert.Equal("anim_walk", p.WalkAnimation);
        Assert.Equal(PogoComponent.BounceAltitude(70, 90f, Catalog.Get("Z_19").Pogo!), p.Altitude, 3); // UpdateZombiePogo set the curve altitude before the bonk
        Assert.Contains(host.Cues.Skip(cuesBefore), c => c == "bonk");
        var block = host.Events.Skip(eventsBefore).FirstOrDefault(e => e.Type == ActorEventType.Particle && e.Text == "tall_nut_block");
        Assert.Equal("tall_nut_block", block.Text);
        Assert.Equal(tall.X + 60f, block.X, 2);
        Assert.Equal(tall.Y - 20f, block.Y, 2);
        Assert.Equal(ActorRenderOrderRules.ZombieEffectZ(p), block.A);
        // PogoBreak(0) drops the stick: PARTICLE_ZOMBIE_POGO at the stick track (fallback: actor origin)
        var stick = host.Events.Skip(eventsBefore).FirstOrDefault(e => e.Type == ActorEventType.Particle && e.Text == "zombie_pogo");
        Assert.Equal("zombie_pogo", stick.Text);
        Assert.Equal(ActorRenderOrderRules.ZombieEffectZ(p), stick.A);
        // Altitude now falls by 1 per tick (HEIGHT_FALLING), and the walker moves normally.
        var x = p.X;
        var bonkAlt = p.Altitude;
        Tick(host, p);
        Assert.Equal(bonkAlt - 1f, p.Altitude, 3);
        Assert.Equal(x + p.WalkDeltaX, p.X, 4); // normal walker _ground gait displacement (not one px/tick)
        Assert.True(p.WalkDeltaX < 0f);
        Assert.True(IceTrapRules.CanBeFrozen(p)); // after PogoBreak normal => freeze allowed (CanBeChilled true)
        for (var i = 0; i < 80; i++) Tick(host, p);
        Assert.False(p.Falling);
        Assert.Equal(0f, p.Altitude);
    }

    [Fact]
    public void Pogo_ForwardBounce2Counter70_NonTallPlant_DoesNotBonk()
    {
        var host = new R155Host(0x15506u);
        var p = SpawnZombie(host, "Z_19", 420f, 2, 1);
        _ = SpawnPlant(host, "P_01", 4, 2, 900);
        p.State = 27;
        p.StateTimer = 71;
        p.Speed = 2f;
        Tick(host, p);
        Assert.Equal(27, p.State);
        Assert.Equal(70, p.StateTimer);
        Assert.True(p.HasObject);
        Assert.False(p.Falling);
        Assert.DoesNotContain(host.Cues, c => c == "bonk");
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.Particle && e.Text == "tall_nut_block");
    }

    [Fact]
    public void Pogo_Break_IsIdempotent_AndFlagsChooseTheStickParticle()
    {
        var host = new R155Host(0x15507u);
        var p = SpawnZombie(host, "Z_19", 500f, 2, 1);
        var comp = p.GetComponent<PogoComponent>()!;
        p.State = 20; p.StateTimer = 30; p.Altitude = 45f;
        var ctx = new ActorContext(p, host);
        Assert.True(comp.PogoBreak(p, ctx, doesNotLeaveBody: false));
        var evt = host.Events.Last(e => e.Type == ActorEventType.Particle && e.Text == "zombie_pogo");
        Assert.Equal(p.X + 15f, evt.X, 5); // fallback: actor origin (no track host)
        Assert.Equal(p.Y + 40f + 30f, evt.Y, 5); // fallback anchor (15,40) + source +30
        Assert.Equal(1, host.Events.Count(e => e.Type == ActorEventType.Particle && e.Text == "zombie_pogo"));
        Assert.False(comp.PogoBreak(p, ctx, doesNotLeaveBody: false)); // mHasObject now false
        var p2 = SpawnZombie(host, "Z_19", 500f, 2, 2);
        var before = host.Events.Count(e => e.Type == ActorEventType.Particle && e.Text == "zombie_pogo");
        var c2 = p2.GetComponent<PogoComponent>()!;
        Assert.True(c2.PogoBreak(p2, new ActorContext(p2, host), doesNotLeaveBody: true));
        Assert.Equal(before, host.Events.Count(e => e.Type == ActorEventType.Particle && e.Text == "zombie_pogo"));
        Assert.False(p2.HasObject);
        Assert.True(p2.Falling);
        // With track-centre support the source GetTrackPosition origin is used.
        var h3 = new R155Host(0x15508u) { TrackCenterAvailable = true };
        var p3 = SpawnZombie(h3, "Z_19", 500f, 2, 3);
        var c3 = p3.GetComponent<PogoComponent>()!;
        Assert.True(c3.PogoBreak(p3, new ActorContext(p3, h3), false));
        var e3 = h3.Events.Last(e => e.Type == ActorEventType.Particle && e.Text == "zombie_pogo");
        Assert.Equal(p3.X + 20f, e3.X, 3);
        Assert.Equal(p3.Y + 30f + 30f, e3.Y, 3);
        Assert.True(h3.TrackCenterCalls > 0);
    }

    [Fact]
    public void Pogo_HeadDropAndLethalDamage_RunPogoBreakAndClearAltitude()
    {
        var host = new R155Host(0x15509u);
        var p = SpawnZombie(host, "Z_19", 500f, 2, 1);
        p.Altitude = 100f;
        Assert.False(ActorSimulation.ApplyDamage(p, 200, DamageKind.Normal, host)); // 300 hp
        Assert.True(p.ArmDropped);
        Assert.False(p.HeadDropped);
        Assert.True(p.HasObject); // PogoBreak not called yet (head still on)
        Assert.False(ActorSimulation.ApplyDamage(p, 140, DamageKind.Normal, host)); // 160 hp < 500/3, still alive
        Assert.True(p.HeadDropped);
        Assert.False(p.HasObject);
        Assert.Equal(0, p.State);
        Assert.True(p.Falling);
        Assert.Equal(100f, p.Altitude); // PogoBreak keeps the altitude: only PlayDeathAnim clears it
        Assert.True(ActorSimulation.ApplyDamage(p, 160, DamageKind.Normal, host)); // lethal
        Assert.Equal(0f, p.Altitude); // PlayDeathAnim 8951-8954 on the lethal hit
        // A damaged-but-alive pogo keeps altitude until death.
        var h2 = new R155Host(0x1550Au);
        var q = SpawnZombie(h2, "Z_19", 500f, 2, 2);
        q.Altitude = 55f;
        Assert.False(ActorSimulation.ApplyDamage(q, 350, DamageKind.Normal, h2)); // 150 hp, head drop only
        Assert.True(q.HeadDropped);
        Assert.False(q.HasObject);
        Assert.Equal(55f, q.Altitude);
        Assert.True(q.IsAlive);
    }

    [Fact]
    public void Pogo_PogoHeadDrop_DoesNotDoubleEmitStickParticle_WhenFlags16()
    {
        var host = new R155Host(0x1550Bu);
        var p = SpawnZombie(host, "Z_19", 500f, 2, 1);
        var before = host.Events.Count(e => e.Type == ActorEventType.Particle && e.Text == "zombie_pogo");
        ActorSimulation.ApplyDamage(p, 380, DamageKind.Normal, host, DamageFlags.DoesntLeaveBody);
        Assert.Equal(before, host.Events.Count(e => e.Type == ActorEventType.Particle && e.Text == "zombie_pogo"));
    }

    [Fact]
    public void Pogo_ChomperSkipsOnlyBouncing_PotatoMineSkipsHasObject()
    {
        var host = new R155Host(0x1550Cu);
        var chomper = SpawnPlant(host, "P_07", 1, 1, 900);
        var mine = SpawnPlant(host, "P_05", 2, 1, 901);
        var p = SpawnZombie(host, "Z_19", 300f, 1, 1);
        Assert.True(PogoComponent.ChomperSkipsTarget(chomper, p));
        Assert.False(PogoComponent.ChomperSkipsTarget(mine, p));
        Assert.True(PogoComponent.PotatoMineSkipsTarget(mine, p));
        Assert.False(PogoComponent.PotatoMineSkipsTarget(chomper, p));
        p.State = 21; // HIGH_BOUNCE_1: Chomper may target again (source only skips 20)
        Assert.False(PogoComponent.ChomperSkipsTarget(chomper, p));
        Assert.True(PogoComponent.PotatoMineSkipsTarget(mine, p));
        p.HasObject = false; // after PogoBreak: the mine can target
        Assert.False(PogoComponent.PotatoMineSkipsTarget(mine, p));
        p.State = 20;
        Assert.True(PogoComponent.ChomperSkipsTarget(chomper, p));
        // A non-pogo target is never skipped by these Pogo rules.
        var z = SpawnZombie(host, "Z_01", 300f, 1, 2);
        Assert.False(PogoComponent.ChomperSkipsTarget(chomper, z));
        Assert.False(PogoComponent.PotatoMineSkipsTarget(mine, z));
    }

    [Fact]
    public void Pogo_TallNutBonk_WithPumpkinShell_StillSeesTallNutByVaultQuery()
    {
        // PlantStackRules is shared by the bridge; a tall-nut inside a pumpkin is still the
        // TOPPLANT_ONLY_NORMAL_POSITION VAULT target (Zombie.cpp 6417-6424).
        var host = new R155Host(0x1550Du);
        var tall = SpawnPlant(host, "P_24", 4, 1, 900); // row 1 (dry): fog rows 2/3 are water for CanTargetPlant
        var pumpkin = SpawnPlant(host, "P_31", 4, 1, 901);
        var p = SpawnZombie(host, "Z_19", 420f, 1, 1);
        var found = PlantStackRules.FindPlantTarget(p, ZombiePlantAttackType.Vault, host.Plants, host);
        Assert.Same(tall, found);
        Assert.NotSame(pumpkin, found);
    }

    // ------------------------------------------------------------------ Magnet state machine

    private static (R155Host Host, ActorInstance Magnet) NewMagnet(uint seed = 0x15520u, int col = 3, int row = 2)
    {
        var host = new R155Host(seed);
        var m = SpawnPlant(host, "P_32", col, row, 100);
        return (host, m);
    }

    [Fact]
    public void Magnet_Spawn_StateZeroItemsNoneAndNoRngBeyondPlantInitialize()
    {
        var (host, m) = NewMagnet();
        var comp = m.GetComponent<MagnetShroomComponent>()!;
        Assert.Equal(0, m.State);
        Assert.Equal(0, m.StateTimer);
        Assert.Equal(5, comp.Items.Count);
        Assert.All(comp.Items, it => Assert.Equal(MagnetItemType.None, it.ItemType));
        var seed = host.Rng.StateHash();
        m.StateTimer = 0;
        var before = seed;
        Tick(host, m);
        Assert.Equal(0, m.State); // nothing in range
        Assert.Equal(before, host.Rng.StateHash());
        // Preview is inert: no state countdown, no RNG.
        var h2 = new R155Host(0x15521u);
        var pv = ActorSimulation.Spawn(Catalog, Catalog.Get("P_32"), 5, 200f, 300f, 2, 1, false, h2, isPreview: true);
        Assert.Equal(0, pv.State);
        Assert.Equal(0, pv.StateTimer);
        var snap = h2.Rng.StateHash();
        Tick(h2, pv);
        Assert.Equal(snap, h2.Rng.StateHash());
    }

    [Fact]
    public void Magnet_TargetRules_Radius270VsEating320_RowSpanAndSkipConditions()
    {
        var (host, m) = NewMagnet(0x15522u);
        var spec = Catalog.Get("P_32").MagnetShroom!;
        var z = SpawnZombie(host, "Z_03", 544f, 2, 1); // rect.X 580; center (280, 270): dx 300
        Assert.Equal(300f, MagnetShroomRules.GetZombieRect(z).X - m.X, 2);
        Assert.False(MagnetShroomRules.CircleOverlapsZombie(m.X, m.Y + spec.CenterOffsetY, spec.Radius, z));
        Assert.True(MagnetShroomRules.CircleOverlapsZombie(m.X, m.Y + spec.CenterOffsetY, spec.EatingRadius, z));
        Assert.Null(MagnetShroomRules.FindClosestTarget(m, host.ZombieInstances, spec));
        z.Phase = ActorPhase.Attacking; // IsEating -> radius 320
        Assert.Same(z, MagnetShroomRules.FindClosestTarget(m, host.ZombieInstances, spec));
        z.Phase = ActorPhase.Idle;
        z.State = 0;
        // row diff 3: skipped even though the circle reaches
        z.Row = 5; z.Y = host.GetZombieRowY(z.X, 5);
        Assert.Null(MagnetShroomRules.FindClosestTarget(m, host.ZombieInstances, spec));
        z.Row = 2; z.Y = host.GetZombieRowY(z.X, 2);
        // mind controlled / headless / dying / rect.mX > 800 all skip
        typeof(ActorInstance).GetProperty("MindControlled")!.SetValue(z, true);
        Assert.True(z.MindControlled);
        Assert.Null(MagnetShroomRules.FindClosestTarget(m, host.ZombieInstances, spec));
        typeof(ActorInstance).GetProperty("MindControlled")!.SetValue(z, false);
        Assert.False(z.MindControlled);
        typeof(ActorInstance).GetProperty("HeadDropped")!.SetValue(z, true);
        Assert.True(z.HeadDropped);
        Assert.False(MagnetShroomRules.IsEligibleTarget(z));
        typeof(ActorInstance).GetProperty("HeadDropped")!.SetValue(z, false);
        Assert.False(z.HeadDropped);
        Assert.True(MagnetShroomRules.IsEligibleTarget(z));
        // rect.mX > 800
        z.X = 800f - 36f + 1f;
        Assert.True(MagnetShroomRules.GetZombieRect(z).X > 800f);
        Assert.Null(MagnetShroomRules.FindClosestTarget(m, host.ZombieInstances, spec));
        z.X = 544f;
        // Falling (height != NORMAL) is skipped
        z.Falling = true;
        Assert.False(MagnetShroomRules.IsEligibleTarget(z));
        z.Falling = false;
        Assert.True(MagnetShroomRules.IsEligibleTarget(z));
    }

    [Fact]
    public void Magnet_TargetRules_OnlyIron_PailFootballDoorLadderJackDiggerPogo_HasObject()
    {
        var (host, m) = NewMagnet(0x15523u);
        var spec = Catalog.Get("P_32").MagnetShroom!;
        // cone: not iron
        var cone = SpawnZombie(host, "Z_02", 330f, 2, 1);
        Assert.False(MagnetShroomRules.IsEligibleTarget(cone));
        Assert.Null(MagnetShroomRules.FindClosestTarget(m, host.ZombieInstances, spec));
        // bucket: iron
        var pail = SpawnZombie(host, "Z_03", 330f, 2, 2);
        Assert.True(MagnetShroomRules.IsEligibleTarget(pail));
        Assert.Same(pail, MagnetShroomRules.FindClosestTarget(m, host.ZombieInstances, spec));
        // newspaper shield is NOT iron
        var paper = SpawnZombie(host, "Z_06", 330f, 2, 3);
        Assert.False(MagnetShroomRules.IsEligibleTarget(paper));
        // football helmet iron
        var foot = SpawnZombie(host, "Z_08", 330f, 2, 4);
        Assert.True(MagnetShroomRules.IsEligibleTarget(foot));
        // screen door iron shield
        var door = SpawnZombie(host, "Z_07", 330f, 2, 5);
        Assert.True(MagnetShroomRules.IsEligibleTarget(door));
        // Jack running is iron only while running
        var jack = SpawnZombie(host, "Z_16", 330f, 2, 6);
        Assert.True(MagnetShroomRules.IsEligibleTarget(jack));
        jack.State = JackInTheBoxComponent.StatePopping;
        Assert.False(MagnetShroomRules.IsEligibleTarget(jack));
        // Digger carries the pickaxe while tunneling (HasObject)
        var dig = SpawnZombie(host, "Z_18", 330f, 2, 7);
        Assert.True(MagnetShroomRules.IsEligibleTarget(dig));
        dig.HasObject = false;
        Assert.False(MagnetShroomRules.IsEligibleTarget(dig));
        dig.HasObject = true;
        dig.State = DiggerComponent.StateRising;
        Assert.False(MagnetShroomRules.IsEligibleTarget(dig)); // rising is not in the three Digger phases
        // Pogo needs the stick; after PogoBreak HasObject false -> no target
        var pogo = SpawnZombie(host, "Z_19", 330f, 2, 8);
        Assert.True(MagnetShroomRules.IsEligibleTarget(pogo));
        pogo.HasObject = false;
        Assert.False(MagnetShroomRules.IsEligibleTarget(pogo));
        // ladder shield/any zombie with shield type 3 is iron
        var ladderShield = SpawnZombie(host, "Z_01", 330f, 2, 9);
        ladderShield.ShieldType = 3; ladderShield.ShieldHealth = 500; ladderShield.ShieldMaxHealth = 500;
        Assert.True(MagnetShroomRules.IsEligibleTarget(ladderShield));
    }

    [Fact]
    public void Magnet_NearestTarget_ByDistancePlusRowPenalty_AndBoardOrderTieBreak()
    {
        var (host, m) = NewMagnet(0x15524u);
        var spec = Catalog.Get("P_32").MagnetShroom!;
        var far = SpawnZombie(host, "Z_03", 470f, 2, 1);
        var near = SpawnZombie(host, "Z_03", 330f, 2, 2);
        Assert.Same(near, MagnetShroomRules.FindClosestTarget(m, host.ZombieInstances, spec));
        // Same X in another row: row penalty 80 * diff; the rect Y also differs by 85.
        var row1 = SpawnZombie(host, "Z_03", 330f, 1, 3);
        var d0 = MagnetShroomRules.TargetDistance(m, near, spec);
        var d1 = MagnetShroomRules.TargetDistance(m, row1, spec);
        Assert.True(d1 > d0 + 80f); // row penalty 80 plus the 85px row-Y difference in Distance2D
        Assert.Same(near, MagnetShroomRules.FindClosestTarget(m, host.ZombieInstances, spec));
        // Ties keep board order (strict <).
        var tie = SpawnZombie(host, "Z_03", near.X, 2, 4);
        Assert.True(tie.X == near.X);
        Assert.Same(near, MagnetShroomRules.FindClosestTarget(m, new[] { near, tie }, spec));
    }

    [Fact]
    public void Magnet_SuckWithPail_UsesState1500_217TickClip_ChargingReadyAndSourceSequence()
    {
        var host = new R155Host(0x15525u);
        var m = SpawnPlant(host, "P_32", 3, 2, 100);
        var z = SpawnZombie(host, "Z_03", 330f, 2, 1);
        var comp = m.GetComponent<MagnetShroomComponent>()!;
        var rng = host.Rng.Clone();
        var d0x = rng.NextFloatRange(20f); var d0y = rng.NextFloatRange(20f);
        Tick(host, m);
        Assert.Equal(MagnetShroomComponent.StateSucking, m.State);
        Assert.Equal(1500, m.StateTimer);
        Assert.Equal(0, z.HelmetHealth);
        Assert.Equal(ArmorFoley.HelmetNone, z.HelmetType);
        Assert.Equal(MagnetItemType.Pail1, comp.Items[0].ItemType);
        Assert.Equal(330f - 31f, comp.Items[0].PosX, 3); // fallback origin = zombie.X, half bucket 62
        Assert.Equal(z.Y - 33.5f, comp.Items[0].PosY, 3);
        Assert.Equal(d0x - 10f + 25f, comp.Items[0].DestOffsetX, 3); // RandRangeFloat(-10,10)+25
        Assert.Equal(d0y - 10f + 20f, comp.Items[0].DestOffsetY, 3);
        Assert.Equal(217, comp.SuckAnimationTicksRemaining);
        Assert.Equal(1, host.Cues.Count(c => c == "magnetshroom"));
        // Step 216 ticks: still SUCKING, countdown 1500-216 = 1284; the 217th leaves the clip.
        for (var i = 0; i < 216; i++) Tick(host, m);
        Assert.Equal(MagnetShroomComponent.StateSucking, m.State);
        Assert.Equal(1, comp.SuckAnimationTicksRemaining);
        Assert.Equal(1500 - 216, m.StateTimer);
        Tick(host, m);
        Assert.Equal(MagnetShroomComponent.StateCharging, m.State);
        Assert.Equal(1500 - 217, m.StateTimer);
        for (var i = 0; i < 1500 - 217 - 1; i++) Tick(host, m);
        Assert.Equal(MagnetShroomComponent.StateCharging, m.State);
        Assert.Equal(1, m.StateTimer);
        Tick(host, m);
        Assert.Equal(MagnetShroomComponent.StateReady, m.State);
        Assert.Equal(0, m.StateTimer);
        Assert.Equal(MagnetItemType.None, comp.Items[0].ItemType);
        Assert.InRange(m.BodyAnimationRateFps, 10f, 15f);
        // The idle rate is the source RandRangeFloat(10,15) roll (the blink pre-rolls between
        // the suction start and this tick also consume board RNG, so only the range is pinned).
        Assert.InRange(m.BodyAnimationRateFps, 10f, 15f);
    }

    [Fact]
    public void Magnet_Item_Moves5PercentTowardDestination_OnlyWhileBeyond20()
    {
        var host = new R155Host(0x15526u);
        var m = SpawnPlant(host, "P_32", 3, 2, 100);
        var z = SpawnZombie(host, "Z_03", 330f, 2, 1);
        var comp = m.GetComponent<MagnetShroomComponent>()!;
        Tick(host, m);
        var item = comp.Items[0];
        var vx = m.X + item.DestOffsetX - item.PosX;
        var vy = m.Y + item.DestOffsetY - item.PosY;
        var px = item.PosX; var py = item.PosY;
        Tick(host, m);
        Assert.Equal(px + vx * 0.05f, item.PosX, 3);
        Assert.Equal(py + vy * 0.05f, item.PosY, 3);
        // Put the item within 20px of its target: it must stay put.
        item.PosX = m.X + item.DestOffsetX - 19.5f;
        item.PosY = m.Y + item.DestOffsetY;
        Tick(host, m);
        Assert.Equal(m.X + item.DestOffsetX - 19.5f, item.PosX, 4);
    }

    [Fact]
    public void Magnet_Branch_Football_Door_Ladder_Jack_Digger_Pogo_Effects()
    {
        // Football helmet
        var h1 = new R155Host(0x15527u); var m1 = SpawnPlant(h1, "P_32", 3, 2, 100);
        var foot = SpawnZombie(h1, "Z_08", 330f, 2, 1);
        Tick(h1, m1);
        Assert.Equal(0, foot.HelmetHealth); Assert.Equal(0, foot.HelmetType);
        Assert.Equal(MagnetItemType.FootballHelmet1, m1.GetComponent<MagnetShroomComponent>()!.Items[0].ItemType);
        // Screen door shield (with the post-detach walking animation reroll)
        var h2 = new R155Host(0x15528u); var m2 = SpawnPlant(h2, "P_32", 3, 2, 100);
        var door = SpawnZombie(h2, "Z_07", 330f, 2, 1);
        var dBefore = door.X;
        Tick(h2, m2);
        Assert.Equal(0, door.ShieldHealth); Assert.Equal(0, door.ShieldType);
        Assert.Equal(MagnetItemType.Door1, m2.GetComponent<MagnetShroomComponent>()!.Items[0].ItemType);
        Assert.Equal(0, door.State);
        Tick(h2, door);
        Assert.True(door.X < dBefore);
        // Ladder shield (dataOnly actor but shield state is in the shared armor model)
        var h3 = new R155Host(0x15529u); var m3 = SpawnPlant(h3, "P_32", 3, 2, 100);
        var ladder = SpawnZombie(h3, "Z_01", 330f, 2, 1);
        ladder.ShieldType = ArmorFoley.ShieldLadder; ladder.ShieldHealth = 500; ladder.ShieldMaxHealth = 500;
        Tick(h3, m3);
        Assert.Equal(0, ladder.ShieldHealth);
        Assert.Equal(MagnetItemType.Ladder1, m3.GetComponent<MagnetShroomComponent>()!.Items[0].ItemType);
        Assert.Equal(ladder.X + 31f - 38.5f, m3.GetComponent<MagnetShroomComponent>()!.Items[0].PosX, 3);
        // Jack box: running -> normal; StopZombieSound; pick random speed; hide box handled by visuals
        var h4 = new R155Host(0x1552Au); var m4 = SpawnPlant(h4, "P_32", 3, 2, 100);
        var jack = SpawnZombie(h4, "Z_16", 330f, 2, 1);
        Tick(h4, m4);
        Assert.Equal(JackInTheBoxComponent.StateDisarmed, jack.State);
        Assert.Equal(MagnetItemType.JackInTheBox, m4.GetComponent<MagnetShroomComponent>()!.Items[0].ItemType);
        Assert.Contains(h4.StopCues, c => c == "jackinthebox");
        // Digger: pickaxe removed; TUNNELING -> pause without axe state 34
        var h5 = new R155Host(0x1552Bu); var m5 = SpawnPlant(h5, "P_32", 3, 2, 100);
        var dig = SpawnZombie(h5, "Z_18", 330f, 2, 1);
        Tick(h5, m5);
        Assert.False(dig.HasPickaxe);
        Assert.Equal(DiggerComponent.StatePauseWithoutAxe, dig.State);
        Assert.Equal(MagnetItemType.PickAxe, m5.GetComponent<MagnetShroomComponent>()!.Items[0].ItemType);
        // Pogo: stick pulled -> PogoBreak(16) no stick particle, HasObject false, normal state
        var h6 = new R155Host(0x1552Cu); var m6 = SpawnPlant(h6, "P_32", 3, 2, 100);
        var pogo = SpawnZombie(h6, "Z_19", 330f, 2, 1);
        var pBefore = h6.Events.Count(e => e.Type == ActorEventType.Particle && e.Text == "zombie_pogo");
        Tick(h6, m6);
        Assert.False(pogo.HasObject);
        Assert.Equal(0, pogo.State);
        Assert.True(pogo.Falling);
        Assert.Equal(20f, pogo.AttackLeftOverride);
        Assert.Equal(50f, pogo.AttackWidthOverride);
        Assert.Equal(17f, pogo.BodyTopOffset);
        Assert.Equal(MagnetItemType.Pogo1, m6.GetComponent<MagnetShroomComponent>()!.Items[0].ItemType);
        Assert.Equal(pBefore, h6.Events.Count(e => e.Type == ActorEventType.Particle && e.Text == "zombie_pogo"));
        Assert.False(MagnetShroomRules.IsEligibleTarget(pogo));
    }

    [Fact]
    public void Magnet_DamageIndex_SelectsPail2Pail3_FromHelmHealth()
    {
        var host = new R155Host(0x1552Du);
        var m = SpawnPlant(host, "P_32", 3, 2, 100);
        var z = SpawnZombie(host, "Z_03", 330f, 2, 1);
        z.HelmetHealth = 700; // <2/3 of 1100 -> damage index 1
        Tick(host, m);
        Assert.Equal(MagnetItemType.Pail2, m.GetComponent<MagnetShroomComponent>()!.Items[0].ItemType);
        var host2 = new R155Host(0x1552Eu);
        var m2 = SpawnPlant(host2, "P_32", 3, 2, 100);
        var z2 = SpawnZombie(host2, "Z_03", 330f, 2, 1);
        z2.HelmetHealth = 300; // <1/3 -> damage index 2
        Tick(host2, m2);
        Assert.Equal(MagnetItemType.Pail3, m2.GetComponent<MagnetShroomComponent>()!.Items[0].ItemType);
    }

    [Fact]
    public void Magnet_PlacedLadderRule_ChebyshevAtMost2_RowBias_AndHostHook()
    {
        var ladders = new[]
        {
            new MagnetLadderItem(10, 5, 5), // max norm 3 -> out
            new MagnetLadderItem(11, 4, 4), // diff (1,2) norm 2, distance 2.10
            new MagnetLadderItem(12, 0, 2), // diff (3,0) -> out
            new MagnetLadderItem(13, 4, 3), // diff (1,1) norm 1, distance 1.05 -> best
        };
        Assert.True(MagnetShroomRules.TryFindClosestLadder(3, 2, ladders, out var picked));
        Assert.Equal(13, picked.Handle);
        var (host, m) = NewMagnet(0x1552Fu);
        host.Ladders.Add(new MagnetLadderItem(21, 3, 2));
        var comp = m.GetComponent<MagnetShroomComponent>()!;
        Tick(host, m);
        Assert.Equal(MagnetShroomComponent.StateSucking, m.State);
        Assert.Equal(MagnetItemType.LadderPlaced, comp.Items[0].ItemType);
        Assert.Single(host.LadderRequests);
        Assert.Equal(21, host.LadderRequests[0].Handle);
        Assert.Equal(BoardGeometry.GridToPixelX(3) + 40f, comp.Items[0].PosX, 3);
        Assert.Equal(BoardGeometry.GridToPixelY(3, 2, host.Terrain), comp.Items[0].PosY, 3);
    }

    [Fact]
    public void Magnet_BlinkBlockedDuringSuckCharge_AndNotDuringIdle()
    {
        Assert.True(MagnetShroomComponent.IsBlinkBlockedState(26));
        Assert.True(MagnetShroomComponent.IsBlinkBlockedState(27));
        Assert.False(MagnetShroomComponent.IsBlinkBlockedState(0));
        Assert.False(MagnetShroomComponent.IsBlinkBlockedState(1));
        var (host, m) = NewMagnet(0x15530u);
        m.State = 26;
        m.StateTimer = 100;
        var blink = m.PlantBlink!;
        blink.Countdown = 1;
        var rngBefore = host.Rng.Clone();
        var preRoll = 400 + rngBefore.NextBelow(400);
        Tick(host, m);
        Assert.False(blink.Active);
        Assert.Equal(preRoll, blink.Countdown);
        Assert.Equal(rngBefore.StateHash(), host.Rng.StateHash());
        m.State = 1;
        m.StateTimer = 0;
        blink.Countdown = 1;
        Tick(host, m);
        Assert.True(blink.Active);
    }
}