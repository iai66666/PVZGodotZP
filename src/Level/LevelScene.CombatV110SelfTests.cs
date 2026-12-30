using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;

namespace PVZGodotZP.Level;

/// <summary>v1.1.0 V110-21/22/23/25 (task v130-combat) regression assertions. Pure 1051
/// rules: CombatConstants values, data-driven IsSpiky/Spikerock + Gargantuar smash decision,
/// Magnet/Digger source data, the full particle emitter set and cross-fade/onDuration model,
/// and the three shipped FadeOut systems. Live actor/runtime behaviour is verified by the
/// headless and true-1x probes under docs/evidence/v1.1.0/combat.</summary>
public partial class LevelScene
{
    private static ParticleTrackDefinition V110Track(params (float T, float Lo, float Hi)[] nodes)
    {
        var track = new ParticleTrackDefinition();
        foreach (var (t, lo, hi) in nodes)
            track.Nodes.Add(new EmitterTrackNode { T = t, Lo = lo, Hi = hi, Curve = "CURVE_LINEAR" });
        return track;
    }

    private static ParticleEmitterDefinition V110Emitter(string name, int type, string image, string onDuration = "")
        => new()
        {
            Name = name,
            EmitterTypeId = type,
            Image = image,
            OnDuration = onDuration,
            ImageFrames = 1,
            Animated = 0,
            ParticleFlags = 0,
        };

    private void RunCombatV110SelfTests()
    {
        // ---------------- C01 V110-21 CombatConstants (1051 anchors) ----------------
        Check("v1.1.0 C01 CombatConstants: projectile ids follow 1051 ProjectileType (PEA0/SNOWPEA1/PUFF4)",
            SimCombat.ProjectilePea == 0 && SimCombat.ProjectileSnowPea == 1 && SimCombat.ProjectilePuff == 4);
        Check("v1.1.0 C01 seed/zombie id vocabulary matches 1051 enum order",
            SimCombat.SeedPeashooter == 0 && SimCombat.SeedPuffShroom == 8 &&
            SimCombat.ZombieNormal == 0 && SimCombat.ZombieFlag == 1 && SimCombat.ZombieCone == 2 &&
            SimCombat.ZombiePoleVaulter == 3 && SimCombat.ZombieBucket == 4 && SimCombat.ZombieNewspaper == 5);
        Check("v1.1.0 C01 cherry fuse 100 / chomper bite 70 / chomper digest 4000 (1051 Plant.cpp 305,1772,1833)",
            SimCombat.CherryFuseTicks == 100 && SimCombat.ChomperBiteTicks == 70 && SimCombat.ChomperDigestTicks == 4000);
        Check("v1.1.0 C01 potato 1500 / explosion 1800 / repeater 26+25 / eat 4+4 (1051 Plant.cpp, Zombie.h)",
            SimCombat.PotatoArmTicks == 1500 && SimCombat.ExplosionDamage == 1800 &&
            SimCombat.RepeaterShootingCounter == 26 && SimCombat.RepeaterSecondaryLaunchCounter == 25 &&
            SimCombat.TicksBetweenEats == 4 && SimCombat.DamagePerEat == 4);
        Check("v1.1.0 C01 chilled 1000 ticks x0.4, sun 25/750, sky sun 425..700/425+10/950/275/0.67",
            SimCombat.ChilledTicks == 1000 && MathF.Abs(SimCombat.ChilledSpeedFactor - 0.4f) < 1e-6f &&
            SimCombat.ChilledTintR == 75 && SimCombat.ChilledTintG == 75 && SimCombat.ChilledTintB == 255 &&
            SimCombat.SunValue == 25 && SimCombat.SunLifeTicks == 750 &&
            SimCombat.SkySunFirstMin == 425 && SimCombat.SkySunFirstMax == 700 &&
            SimCombat.SkySunBase == 425 && SimCombat.SkySunMax == 950 && SimCombat.SkySunGrowth == 10 &&
            SimCombat.SkySunRange == 275 && MathF.Abs(SimCombat.SkySunVelocity - 0.67f) < 1e-6f &&
            SimCombat.SunflowerMin == 2350 && SimCombat.SunflowerMax == 2500);
        Check("v1.1.0 C01 house edge is BOARD_EDGE -100 with -150/-175/-130 type classes (1051 Zombie.cpp 4434-4466)",
            SimCombat.HouseX == -100 && SimCombat.HouseEdgeXGargantuar == -150 &&
            SimCombat.HouseEdgeXCatapult == -175 && SimCombat.HouseEdgeXSupport == -130);
        Check("v1.1.0 C01 mower rectangle 50x80 / start -160 / ready -21 / speed 3.33, no fixed trigger X",
            SimCombat.MowerAttackRectWidth == 50 && SimCombat.MowerAttackRectHeight == 80 &&
            SimCombat.MowerInitialX == -160 && MathF.Abs(SimCombat.MowerReadyX + 21f) < 1e-6f &&
            MathF.Abs(SimCombat.MowerSpeed - 3.33f) < 1e-5f);
        Check("v1.1.0 C01 pole vault source constants: jump bias 80 / loop-end shift 150 / Tall-nut 0.6..0.7 drop 30",
            SimCombat.PoleVaultJumpDistanceBiasX == 80 && SimCombat.PoleVaultJumpEndShiftX == 150 &&
            MathF.Abs(SimCombat.PoleVaultTallNutBlockTimeMin - 0.6f) < 1e-6f &&
            MathF.Abs(SimCombat.PoleVaultTallNutBlockTimeMax - 0.7f) < 1e-6f &&
            MathF.Abs(SimCombat.PoleVaultTallNutBonkDropY - 30f) < 1e-6f);
        Check("v1.1.0 C01 wave countdowns 1800/2500/600/4500/750 (1051 GameConstants 39-43, Board.cpp 5481)",
            SimCombat.WaveCountdownFirst == 1800 && SimCombat.WaveCountdownNormal == 2500 &&
            SimCombat.WaveCountdownRange == 600 && SimCombat.WaveCountdownAfterFlag == 4500 &&
            SimCombat.HugeWaveCountdown == 750);
        var catalog = ActorCatalog.LoadEmbedded();
        var puffProjectileFound = catalog.TryGetProjectile("PUFF", out var puffProjectile);
        Check("v1.1.0 C01 projectile PUFF is still resolved by data id (not by the legacy integer)",
            puffProjectileFound && puffProjectile is not null && SimCombat.ProjectilePuff == 4);

        // ---------------- C02 V110-22 IsSpiky (1051 Plant.cpp 649-652 / Zombie.cpp 6272-6280) ----------------
        var hasSpikeweed = catalog.TryGetByLegacyId("SPIKEWEED", out var spikeweedDef);
        var hasSpikerock = catalog.TryGetByLegacyId("SPIKEROCK", out var spikerockDef);
        var hasPeashooter = catalog.TryGetByLegacyId("PEASHOOTER", out var peashooterDef);
        Check("v1.1.0 C02 data identity: Spikeweed+Spikerock are spiky, Peashooter is not; only Spikerock has vehicleSelfDamage",
            hasSpikeweed && hasSpikerock && hasPeashooter &&
            PlantStackRules.IsSpiky(spikeweedDef) && PlantStackRules.IsSpiky(spikerockDef) &&
            !PlantStackRules.IsSpiky(peashooterDef) &&
            !PlantStackRules.IsSpikerock(spikeweedDef) && PlantStackRules.IsSpikerock(spikerockDef));
        var hasGarg = catalog.TryGetByLegacyId("GARGANTUAR", out var gargDef);
        var hasRedeye = catalog.TryGetByLegacyId("REDEYE_GARGANTUAR", out var redeyeDef);
        Check("v1.1.0 C02 Gargantuar and Redeye Gargantuar carry the gargantuar component that IsSpiky CanTargetPlant requires",
            hasGarg && hasRedeye && gargDef.HasComponent("gargantuar") && redeyeDef.HasComponent("gargantuar") &&
            !peashooterDef.HasComponent("gargantuar"));
        Check("v1.1.0 C02 SquishAllInSquare matrix: Spikerock never Squish()'d; DRIVE_OVER skips all IsSpiky; CHEW squishes plain Spikeweed",
            PlantStackRules.SquishAllInSquareSkips(spikerockDef, false) &&
            PlantStackRules.SquishAllInSquareSkips(spikerockDef, true) &&
            PlantStackRules.SquishAllInSquareSkips(spikeweedDef, true) &&
            !PlantStackRules.SquishAllInSquareSkips(spikeweedDef, false) &&
            !PlantStackRules.SquishAllInSquareSkips(peashooterDef, true) &&
            !PlantStackRules.SquishAllInSquareSkips(peashooterDef, false));
        Check("v1.1.0 C02 Gargantuar SMASH Spikerock: rest of cell squished only after the rock dies (1051 Zombie.cpp 2089-2097)",
            !PlantStackRules.GargantuarSmashSquishesRestOfCell(false, false) == false &&
            PlantStackRules.GargantuarSmashSquishesRestOfCell(false, false) &&
            !PlantStackRules.GargantuarSmashSquishesRestOfCell(true, false) &&
            PlantStackRules.GargantuarSmashSquishesRestOfCell(true, true));

        // ---------------- C03 V110-23 Magnet-shroom + Digger source data ----------------
        var hasDigger = catalog.TryGetByLegacyId("DIGGER_ZOMBIE", out var diggerDef);
        var hasMagnet = catalog.TryGetByLegacyId("MAGNET_SHROOM", out var magnetDef);
        Check("v1.1.0 C03 Digger/magnet data: DiggerLoseAxe pause 200 ticks, pickaxe + dirt tracks, PickAxe magnet item",
            hasDigger && hasMagnet && diggerDef.Digger is { } diggerSpec &&
            diggerSpec.PauseWithoutAxeTicks == 200 &&
            diggerSpec.PickaxeTrack == "Zombie_digger_pickaxe" && diggerSpec.DirtTrack == "Zombie_digger_dirt" &&
            magnetDef.MagnetShroom is { } magnetSpec &&
            magnetSpec.DiggerTrack == "Zombie_digger_pickaxe" &&
            MagnetItemType.PickAxe == 21 && MagnetItemType.None == 0);

        // ---------------- C04 V110-25 ParticleEffects emitter set ----------------
        ParticleEffectState BuildEmitterSystem(int emitterType, Action<ParticleEmitterDefinition> configure, uint seed = 7u)
        {
            var def = V110Emitter("E", emitterType, "IMG");
            def.SpawnRate = V110Track((0f, 400f, 400f));
            def.SystemDuration = V110Track((0f, 20f, 20f));
            def.ParticleDuration = V110Track((0f, 10f, 10f));
            def.ImageFrames = 1;
            configure(def);
            var system = new ParticleSystemDefinition { Name = "t" };
            system.Emitters.Add(def);
            return new ParticleEffectState(system, 10f, 20f, seed);
        }
        var render = new List<ParticleRenderItem>();
        // circle (0)
        var circle = BuildEmitterSystem(0, d => d.EmitterRadius = V110Track((0f, 10f, 10f)));
        circle.FillRenderItems(render);
        var circleOk = render.Count == 4;
        foreach (var it in render)
            circleOk &= MathF.Abs(MathF.Sqrt((it.X - 10f) * (it.X - 10f) + (it.Y - 20f) * (it.Y - 20f)) - 10f) < 0.01f;
        Check("v1.1.0 C04 emitter 0 EMITTER_CIRCLE: four particles on radius 10", circleOk);
        // box (1)
        var box = BuildEmitterSystem(1, d =>
        {
            d.EmitterBoxX = V110Track((0f, 10f, 10f));
            d.EmitterBoxY = V110Track((0f, 20f, 20f));
        });
        box.FillRenderItems(render);
        Check("v1.1.0 C04 emitter 1 EMITTER_BOX: boxX/boxY offsets (20,40)",
            render.Count == 4 && render.TrueForAll(it => MathF.Abs(it.X - 20f) < 0.01f && MathF.Abs(it.Y - 40f) < 0.01f));
        // box path (2): path 0 -> top-left corner (0,0) regardless of the unused radius track
        var boxPath = BuildEmitterSystem(2, d =>
        {
            d.EmitterRadius = V110Track((0f, 5f, 5f));
            d.EmitterBoxX = V110Track((0f, 0f, 40f));
            d.EmitterBoxY = V110Track((0f, 0f, 20f));
            d.EmitterPath = V110Track((0f, 0f, 0f)); // constant 0 path position
        });
        boxPath.FillRenderItems(render);
        Check("v1.1.0 C04 emitter 2 EMITTER_BOX_PATH: path position 0 is box top-left (10,20), not a circle",
            render.Count == 4 && render.TrueForAll(it => MathF.Abs(it.X - 10f) < 0.01f && MathF.Abs(it.Y - 20f) < 0.01f));
        var boxPathQuarter = BuildEmitterSystem(2, d =>
        {
            d.EmitterRadius = V110Track((0f, 5f, 5f));
            d.EmitterBoxX = V110Track((0f, 0f, 40f));
            d.EmitterBoxY = V110Track((0f, 0f, 20f));
            d.EmitterPath = V110Track((0f, 0.25f, 0.25f)); // 25% of the perimeter: edge X=0..40 after the Y edge
        });
        boxPathQuarter.FillRenderItems(render);
        Check("v1.1.0 C04 emitter 2 EMITTER_BOX_PATH: path position 0.25 is on the bottom edge at (20,40)",
            render.Count == 4 && render.TrueForAll(it => MathF.Abs(it.X - 20f) < 0.01f && MathF.Abs(it.Y - 40f) < 0.01f));
        // circle path (3): path 0.25 -> angle 2pi*0.25 -> straight right of centre
        var circlePath = BuildEmitterSystem(3, d =>
        {
            d.EmitterRadius = V110Track((0f, 10f, 10f));
            d.EmitterPath = V110Track((0f, 0.25f, 0.25f));
        });
        circlePath.FillRenderItems(render);
        Check("v1.1.0 C04 emitter 3 EMITTER_CIRCLE_PATH: path angle pi/2 puts the particle at (20,20)",
            render.Count == 4 && render.TrueForAll(it => MathF.Abs(it.X - 20f) < 0.01f && MathF.Abs(it.Y - 20f) < 0.05f));
        // circle even spacing (4): four spawns evenly around the circle
        var even = BuildEmitterSystem(4, d => d.EmitterRadius = V110Track((0f, 10f, 10f)));
        even.FillRenderItems(render);
        var evenOk = render.Count == 4;
        var evenDirs = new (float X, float Y)[] { (0f, 10f), (10f, 0f), (0f, -10f), (-10f, 0f) };
        for (var i = 0; i < render.Count && i < 4; i++)
            evenOk &= MathF.Abs(render[i].X - (10f + evenDirs[i].X)) < 0.01f &&
                      MathF.Abs(render[i].Y - (20f + evenDirs[i].Y)) < 0.01f;
        Check("v1.1.0 C04 emitter 4 EMITTER_CIRCLE_EVEN_SPACING: 4 directions 90 degrees apart from angle 0",
            evenOk);

        // ---------------- C04 onDuration CrossFadeParticleToName ----------------
        ParticleEffectState BuildOnDuration(Action<ParticleEmitterDefinition> configureA,
            string targetName, string onDuration, bool includeTarget)
        {
            var a = V110Emitter("A", 0, "A_IMG", onDuration);
            a.SpawnRate = V110Track((0f, 100f, 100f), (0.01f, 0f, 0f));
            a.SystemDuration = V110Track((0f, 10f, 10f));
            a.ParticleDuration = V110Track((0f, 5f, 5f));
            a.ParticleAlpha = V110Track((0f, 1f, 1f));
            a.ParticleRed = V110Track((0f, 1f, 1f));
            configureA(a);
            var system = new ParticleSystemDefinition { Name = "onDuration" };
            system.Emitters.Add(a);
            if (includeTarget)
            {
                var b = V110Emitter(targetName, 0, "B_IMG");
                b.CrossFadeDuration = V110Track((0f, 4f, 4f));
                b.ParticleAlpha = V110Track((0f, 1f, 1f), (1f, 0f, 0f));
                system.Emitters.Add(b);
            }
            return new ParticleEffectState(system, 100f, 100f, 99u);
        }
        var onDuration = BuildOnDuration(_ => { }, "B", "B", includeTarget: true);
        for (var i = 0; i < 5; i++) onDuration.Step();
        onDuration.FillRenderItems(render);
        var alphaAtTransition = render.Count == 1 ? render[0].Alpha : -1f;
        Check("v1.1.0 C04 onDuration: particle lifetime end initializes target emitter B + target particle (duration inherits crossfade 4)",
            onDuration.LiveEmitterCount == 2 && onDuration.LiveParticlesInEmitter(0) == 1 &&
            onDuration.LiveParticlesInEmitter(1) == 1 && onDuration.ParticleAgeInEmitter(1) == 2 &&
            MathF.Abs(alphaAtTransition - 7f / 9f) < 0.002f);
        Check("v1.1.0 C04 onDuration: source particle is not drawn; target draws B_IMG with lerped alpha (source alpha 1, target 2/3, fraction 2/3 => 7/9)",
            render.Count == 1 && render[0].ImageSymbol == "B_IMG" &&
            MathF.Abs(render[0].Alpha - 7f / 9f) < 0.002f);
        onDuration.Step();
        onDuration.FillRenderItems(render);
        var alphaNext = render.Count == 1 ? render[0].Alpha : -1f;
        Check("v1.1.0 C04 onDuration: alpha continuously lerps toward the target track (decreases)", alphaNext < alphaAtTransition - 0.01f);
        for (var i = 0; i < 3; i++) onDuration.Step();
        Check("v1.1.0 C04 onDuration: target particle dies after the inherited 4-tick duration and cascades the source",
            onDuration.LiveParticlesInEmitter(1) == 0 && onDuration.LiveParticlesInEmitter(0) == 0);
        // PARTICLE_PARTICLE_LOOPS (bit 4) wins over onDuration
        var looped = BuildOnDuration(a => a.ParticleFlags = 1 << 4, "B", "B", includeTarget: true);
        for (var i = 0; i < 8; i++) looped.Step();
        Check("v1.1.0 C04 onDuration: PARTICLE_PARTICLE_LOOPS wins (particle restarts, no target emitter created)",
            looped.LiveEmitterCount == 1 && looped.LiveParticlesInEmitter(0) == 1);
        // missing OnDuration name: particle deleted, no target emitter created
        var missing = BuildOnDuration(_ => { }, "B", "MISSING", includeTarget: false);
        for (var i = 0; i < 5; i++) missing.Step();
        Check("v1.1.0 C04 onDuration: missing emitter name deletes the particle without creating an emitter",
            missing.LiveEmitterCount == 1 && missing.LiveParticlesInEmitter(0) == 0 && missing.LiveParticleCount == 0);

        // ---------------- C04 shipped FadeOut systems (PuffShroomTrail / SnowPeaTrail / ZamboniSmoke) ----------------
        var fadeSystems = new[] { "puff_shroom_trail", "snowpea_trail", "zamboni_smoke" };
        var allFadeOk = true;
        var fadeDetail = new List<string>();
        foreach (var name in fadeSystems)
        {
            if (!ParticleCatalog.TryGet(name, out var def))
            {
                allFadeOk = false;
                fadeDetail.Add(name + ":missing");
                continue;
            }
            var state = new ParticleEffectState(def, 200f, 300f, 4242u);
            for (var i = 0; i < 8; i++) state.Step();
            state.FillRenderItems(render);
            var beforeRender = render.Count;
            var beforeSource = state.LiveParticlesInEmitter(0);
            var beforeEmitters = state.LiveEmitterCount;
            var armed = state.TriggerCrossFade("FadeOut");
            var rearmed = state.TriggerCrossFade("FadeOut"); // no-op: source already fading
            state.FillRenderItems(render);
            var targetParticles = state.LiveParticlesInEmitter(1);
            var alpha0 = render.Count > 0 ? render[0].Alpha : -1f;
            var ok = armed && rearmed && beforeSource > 0 && beforeRender == beforeSource &&
                     state.LiveEmitterCount == beforeEmitters + 1 &&
                     state.LiveParticlesInEmitter(0) == beforeSource &&
                     targetParticles == beforeSource && render.Count == targetParticles &&
                     alpha0 >= 0f && alpha0 <= 1f;
            state.Step();
            state.FillRenderItems(render);
            var alpha1 = render.Count > 0 ? render[0].Alpha : -1f;
            ok &= alpha1 < alpha0 + 1e-5f;
            for (var i = 1; i < 50; i++) state.Step();
            ok &= state.Finished && state.LiveParticleCount == 0;
            state.FillRenderItems(render);
            ok &= render.Count == 0;
            allFadeOk &= ok;
            fadeDetail.Add(name + ":" + (ok ? "ok" : "bad") + " src=" + beforeSource + " tgt=" + targetParticles);
        }
        Check("v1.1.0 C04 FadeOut regression: puff_shroom_trail/snowpea_trail/zamboni_smoke create target emitters, skip sources, blend alpha, finish at hit+50 (" + string.Join(",", fadeDetail) + ")",
            allFadeOk);
        var fresh = new ParticleEffectState(ParticleCatalog.TryGet("puff_shroom_trail", out var puffDef) ? puffDef : new ParticleSystemDefinition(), 0f, 0f, 1u);
        Check("v1.1.0 C04 TriggerCrossFade rejects an unknown emitter name", !fresh.TriggerCrossFade("NoSuchEmitter"));
    }
}
