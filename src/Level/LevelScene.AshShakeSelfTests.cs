using System;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;

namespace PVZGodotZP.Level;

public partial class LevelScene
{
    /// <summary>Minimal simulated host for pure ActorSimulation rule assertions (no scene/RNG
    /// mutation). Only the members IActorHost requires without defaults are implemented.</summary>
    private sealed class AshShakeSelfTestHost : IActorHost
    {
        public int Tick { get; private set; }
        public bool IsNight => true;
        public Mt19937 Rng { get; }
        public AshShakeSelfTestHost(uint seed) { Rng = new Mt19937(seed); }
        public float GetRowY(int row) => 50f + row * 100f;
        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction) { }
        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind) { }
        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }
        public void SunRequest(ActorInstance source, int value, float x, float y) { }
        public void ChompRequest(ActorInstance source, ActorTarget target) { }
        public void ReportActorEvent(in ActorEvent evt) { }
        public void PlayCue(string cue) { }
    }

    /// <summary>v1.0.27 ash-plant shake regression assertions. Runs at the end of the clean
    /// 1-1 selftest; adds only pure data / rule checks, never mutates the live runtime.</summary>
    private void RunAshShakeSelfTests()
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var p03 = catalog.Get("P_03");
        var p21 = catalog.Get("P_21");
        var p16 = catalog.Get("P_16");
        var p05 = catalog.Get("P_05");
        var p18 = catalog.Get("P_18");

        var s03 = p03?.PlantAnimateShake;
        var s21 = p21?.PlantAnimateShake;
        Check("v1.0.27 A01 P_03/P_21 plantAnimateShake both declare the source -1..1 X/Y body shake",
            s03 is { MinX: -1f, MaxX: 1f, MinY: -1f, MaxY: 1f } &&
            s21 is { MinX: -1f, MaxX: 1f, MinY: -1f, MaxY: 1f });
        var jFuse = p21?.FindComponent("fuseExplosion");
        Check("v1.0.27 A01 Jalapeno still has the 100-tick row-wide fuse with ShakeBoard(3,-4) and no Powie",
            jFuse is not null && jFuse.GetInt("fuseTicks", 0) == 100 && jFuse.GetBool("rowWideBurn", false) &&
            jFuse.GetInt("shakeX", 0) == 3 && jFuse.GetInt("shakeY", 0) == -4 &&
            jFuse.GetString("detonationParticle", string.Empty) == string.Empty && jFuse.GetStringList("detonationCues").Contains("jalapeno"));

        var doom = p16?.StateAnimations?.FirstOrDefault(entry => entry.State == 1);
        Check("v1.0.27 A06 DoomShroom anim_explode @23fps declares head1=1/head2=2/head3=2 shake overrides",
            doom is { Animation: "anim_explode", Loop: false, RateFps: 23f } && doom.ShakeOverrides is { Count: 3 } ov &&
            ov[0].Track == "DoomShroom_head1" && ov[0].Amount == 1f &&
            ov[1].Track == "DoomShroom_head2" && ov[1].Amount == 2f &&
            ov[2].Track == "DoomShroom_head3" && ov[2].Amount == 2f);

        // Pure simulation checks with a fresh host/actor: no live scene/RNG is touched.
        if (p21 is not null)
        {
            var host = new AshShakeSelfTestHost(20261230u);
            var jalapeno = ActorSimulation.Spawn(catalog, p21, 0x7A01, 280f, 250f, 2, 3, aiEnabled: true, host: host);
            var expectedRng = host.Rng.Clone();
            var ex = -1f + (float)expectedRng.NextFloatRange(2f);
            var ey = -1f + (float)expectedRng.NextFloatRange(2f);
            PlantAnimateRng.TickAnimate(jalapeno, host.Rng);
            Check("v1.0.27 A01 Jalapeno TickAnimate consumes exactly two RNG draws (X then Y) and stores -1..1",
                host.Rng.StateHash() == expectedRng.StateHash() &&
                MathF.Abs(jalapeno.PlantShakeOffsetX - ex) < 1e-6f &&
                MathF.Abs(jalapeno.PlantShakeOffsetY - ey) < 1e-6f);
        }
        else
        {
            Check("v1.0.27 A01 Jalapeno definition exists", false);
        }

        if (p16 is not null)
        {
            var host = new AshShakeSelfTestHost(20261231u);
            var doomActor = ActorSimulation.Spawn(catalog, p16, 0x7A06, 280f, 250f, 2, 3, aiEnabled: true, host: host);
            doomActor.State = 1;
            doomActor.Squished = false;
            var expected = host.Rng.Clone();
            var v0x = -1f + (float)expected.NextFloatRange(2f); var v0y = -1f + (float)expected.NextFloatRange(2f);
            var v1x = -2f + (float)expected.NextFloatRange(4f); var v1y = -2f + (float)expected.NextFloatRange(4f);
            var v2x = -2f + (float)expected.NextFloatRange(4f); var v2y = -2f + (float)expected.NextFloatRange(4f);
            ReanimShakeRules.Tick(doomActor, host.Rng);
            Check("v1.0.27 A06 live DoomShroom anim_explode consumes exactly 6 track-shake draws in head1/2/3 order",
                host.Rng.StateHash() == expected.StateHash() &&
                MathF.Abs(doomActor.ReanimShake0X - v0x) < 1e-6f && MathF.Abs(doomActor.ReanimShake0Y - v0y) < 1e-6f &&
                MathF.Abs(doomActor.ReanimShake1X - v1x) < 1e-6f && MathF.Abs(doomActor.ReanimShake1Y - v1y) < 1e-6f &&
                MathF.Abs(doomActor.ReanimShake2X - v2x) < 1e-6f && MathF.Abs(doomActor.ReanimShake2Y - v2y) < 1e-6f);
            doomActor.Squished = true;
            var beforeSquished = host.Rng.StateHash();
            ReanimShakeRules.Tick(doomActor, host.Rng);
            Check("v1.0.27 A06 squished DoomShroom consumes ZERO track-shake draws and clears offsets",
                host.Rng.StateHash() == beforeSquished &&
                doomActor.ReanimShake0X == 0f && doomActor.ReanimShake0Y == 0f &&
                doomActor.ReanimShake1X == 0f && doomActor.ReanimShake1Y == 0f &&
                doomActor.ReanimShake2X == 0f && doomActor.ReanimShake2Y == 0f);
        }
        else
        {
            Check("v1.0.27 A06 DoomShroom definition exists", false);
        }

        var mine = p05?.FindComponent("proximityMine");
        Check("v1.0.27 A07 PotatoMine detonation particle is row-banded PARTICLE (not TOP) and keeps 3 particles",
            mine is not null && mine.GetBool("detonationParticleRowBand", false) &&
            mine.GetString("detonationParticle", string.Empty) == "potato_mine" &&
            !mine.GetInt("detonationParticleZIndex", 0).Equals(400000) &&
            mine.GetInt("shakeX", 0) == 3 && mine.GetInt("shakeY", 0) == -4);

        var squash = p18?.FindComponent("squash");
        Check("v1.0.27 control: Squash data keeps the ground-only land ShakeBoard(1,4), 12 ticks",
            squash is not null && squash.GetInt("shakeX", 0) == 1 && squash.GetInt("shakeY", 0) == 4 &&
            squash.GetInt("shakeTicks", 0) == 12);

        var expectedCurve = new[] { 1, 1, 2, 2, 3, 3, 3, 2, 2, 1, 1 };
        Check("v1.0.27 Board ShakeBoard curve (CURVE_BOUNCE, 12 ticks) amount 3 matches source rounding and ends at 0",
            Enumerable.Range(1, 11).Select(counter => ScreenShakeRules.CurveOffset(3, counter)).SequenceEqual(expectedCurve) &&
            ScreenShakeRules.CurveOffset(3, 12) == 0 && ScreenShakeRules.CurveOffset(3, 0) == 0 &&
            ScreenShakeRules.CurveOffset(-4, 11) == -1 && ScreenShakeRules.CurveOffset(-4, 6) == -4);

        Check("v1.0.27 A04/A05 Gargantuar timed death shakes: .89 -> (0,3), .98 -> (0,1), none outside the intervals",
            GargantuarDeathShakeRules.Triggered(0.889828f, 0.892201f) is (0, 3) &&
            GargantuarDeathShakeRules.Triggered(0.979997f, 0.982370f) is (0, 1) &&
            GargantuarDeathShakeRules.Triggered(0.86f, 0.87f) is null &&
            GargantuarDeathShakeRules.Triggered(-1f, 0f) is null);

        Check("v1.0.27 A04/A05 Gargantuar Z_24/Z_33 death data remains normal 59f @14fps while rules keep the two timed shakes",
            catalog.Get("Z_24")?.HasComponent("gargantuar") == true &&
            catalog.Get("Z_33")?.HasComponent("gargantuar") == true &&
            catalog.Get("Z_24")?.Death?.FramesFor("anim_death") == 59 &&
            catalog.Get("Z_33")?.Death?.FramesFor("anim_death") == 59);

        Check("v1.0.27 A08 Squash water splash layer is source PARTICLE+1 (RowBandZ.Particle(row)+1)",
            RowBandZ.Particle(2) + 1 == 271 && RowBandZ.Particle(5) + 1 == 571);
    }
}
