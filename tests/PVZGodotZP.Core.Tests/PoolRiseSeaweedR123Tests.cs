using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r123 pool-rise seaweed decoration (original PARTICLE_ZOMBIE_SEAWEED, particles/Zombie_seaweed.xml).
/// Source: PvZ-Portable Zombie.cpp RiseFromGrave pool branch 8204-8249 (AttachParticleToTrack +
/// OverrideParticleScale), Reanimation draw rules and PvzpParticleSystem/UpdateParticle.
/// </summary>
public class PoolRiseSeaweedR123Tests
{
    private static readonly string[] Candidates = { "Z_01", "Z_02", "Z_03" };
    private static readonly string[] HeadTracks = { "anim_head1", "anim_cone", "anim_bucket" };
    private static readonly float[] HeadOffsetX = { 30f, 37f, 37f };

    [Fact]
    public void PoolRiseAppearance_IsPerZombieData_WithSourceTracksAndOffsets()
    {
        var catalog = ActorCatalog.LoadEmbedded();
        foreach (var id in Candidates)
        {
            var def = catalog.Zombies.First(z => z.Id == id);
            var app = def.Reanim?.PoolRiseAppearance;
            Assert.NotNull(app);
            Assert.Equal("zombie_seaweed", app!.Particle);
            Assert.Equal(1f, app.ParticleScale, 4);
            Assert.Equal(3, app.Attachments.Count);
            var i = Array.IndexOf(Candidates, id);
            Assert.Equal(HeadTracks[i], app.Attachments[0].Track);
            Assert.Equal(HeadOffsetX[i], app.Attachments[0].X, 3);
            Assert.Equal(20f, app.Attachments[0].Y, 3);
            Assert.Equal("Zombie_outerarm_upper", app.Attachments[1].Track);
            Assert.Equal(5f, app.Attachments[1].X, 3);
            Assert.Equal(5f, app.Attachments[1].Y, 3);
            Assert.Equal("Zombie_duckytube", app.Attachments[2].Track);
            Assert.Equal(77f, app.Attachments[2].X, 3);
            Assert.Equal(20f, app.Attachments[2].Y, 3);
            Assert.False(string.IsNullOrWhiteSpace(app.Evidence));
        }
        // Only NORMAL / TRAFFIC_CONE / PAIL are PickGraveRisingZombieType candidates: no other actor
        // (not even the other plain-reanim zombies Z_04 / Z_07) may carry the rise decoration.
        foreach (var z in catalog.Zombies.Where(z => !Candidates.Contains(z.Id)))
            Assert.Null(z.Reanim?.PoolRiseAppearance);
        // r144: Z_11 now carries the same-Zombie preview visual (idle/reanim always-on ducky
        // type arm) but no pool-rise decoration and no gameplay capability (status dataOnly).
        var z11 = catalog.Zombies.First(z => z.Id == "Z_11");
        Assert.Null(z11.Reanim?.PoolRiseAppearance);
        Assert.Equal(ActorImplementationStatus.DataOnly, z11.Status);
        Assert.Equal(33, catalog.Zombies.Count);
    }

    [Fact]
    public void SeaweedParticleCatalog_IsTheOriginalCompiledDefinition()
    {
        Assert.True(ParticleCatalog.TryGet("zombie_seaweed", out var def));
        Assert.Equal("Zombie_seaweed", def.SourceName);
        Assert.Equal(95, def.EffectId);
        Assert.Equal("compiled/particles/Zombie_seaweed.xml.compiled", def.SourceEntry);
        Assert.Equal("bce2114e3722726c0c62404ca5352665092ddb3ba2f77f88ea5051aea436b0a8", def.SourceEntrySha256);
        Assert.Single(def.Emitters);
        var e = def.Emitters[0];
        Assert.Equal("SeaweedHead", e.Name);
        Assert.Equal("IMAGE_ZOMBIE_SEAWEED", e.Image);
        Assert.Equal(4, e.ImageFrames);
        Assert.Equal(0, e.Animated);
        // RANDOM_LAUNCH_SPIN(1) | SYSTEM_LOOPS(8) | PARTICLE_LOOPS(16)
        Assert.Equal(25, e.ParticleFlags);
        Assert.Equal(0, e.EmitterTypeId); // EMITTER_CIRCLE
        Assert.True(e.SpawnMinActive.IsSet);
        Assert.True(e.SpawnMaxLaunched.IsSet);
        Assert.Equal(1f, e.SpawnMinActive.Evaluate(0f, 0.5f), 3);
        Assert.Equal(1f, e.SpawnMaxLaunched.Evaluate(0f, 0.5f), 3);
        Assert.Equal(60f, e.ParticleDuration.Evaluate(0f, 0.5f), 3);
        Assert.Equal(0f, e.EmitterRadius.Evaluate(0f, 0f));
        Assert.Equal(5f, e.EmitterRadius.Evaluate(0f, 1f), 3);
        Assert.Equal(0.6f, e.ParticleScale.Evaluate(0f, 0f), 3);
        Assert.Equal(0.8f, e.ParticleScale.Evaluate(0f, 1f), 3);
        Assert.True(e.LaunchAngle.IsConstantZero()); // launch angle is the random 0..2pi branch
        Assert.Equal(0f, e.LaunchSpeed.Evaluate(0f, 0.5f), 3);
        Assert.Empty(e.ParticleFields);
        Assert.Empty(e.SystemFields);

        Assert.True(ParticleCatalog.Default.Images.TryGetValue("IMAGE_ZOMBIE_SEAWEED", out var image));
        Assert.Equal("particles/Zombie_seaweed.png", image.File);
        Assert.Equal(4, image.Columns);
        Assert.Equal(1, image.Rows);
    }

    [Fact]
    public void SeaweedParticle_LoopsAsOneForeverParticle_WithStableFrameScaleSpinAndOrbit()
    {
        Assert.True(ParticleCatalog.TryGet("zombie_seaweed", out var def));
        var state = new ParticleEffectState(def, 100f, 200f, 0x12345678u);
        var list = new List<ParticleRenderItem>();
        var first = true;
        int firstFrame = 0; float firstScale = 0f, firstSpin = 0f, firstOx = 0f, firstOy = 0f;
        int minAge = int.MaxValue, maxAge = int.MinValue;
        for (var tick = 0; tick < 260; tick++)
        {
            if (tick > 0) state.Step();
            Assert.False(state.Finished);
            Assert.Equal(1, state.LiveParticleCount);
            Assert.Equal(1, state.TotalSpawned);
            state.FillRenderItems(list);
            var it = Assert.Single(list);
            Assert.Equal("IMAGE_ZOMBIE_SEAWEED", it.ImageSymbol);
            Assert.InRange(it.Frame, 0, 3);
            Assert.InRange(it.ScaleX, 0.599f, 0.801f);
            Assert.Equal(it.ScaleX, it.ScaleY, 4);
            Assert.InRange(it.SpinRadians, 0f, MathF.PI * 2f + 0.001f);
            Assert.Equal(1f, it.Alpha, 4);
            Assert.Equal(1f, it.Red, 4);
            Assert.Equal(1f, it.Green, 4);
            Assert.Equal(1f, it.Blue, 4);
            var ox = it.X - state.CenterX;
            var oy = it.Y - state.CenterY;
            Assert.True(MathF.Sqrt(ox * ox + oy * oy) <= 5.001f, "random emitter-radius orbit must stay <= 5px");
            var age = state.ParticleAgeInEmitter(0);
            minAge = Math.Min(minAge, age);
            maxAge = Math.Max(maxAge, age);
            if (first)
            {
                first = false; firstFrame = it.Frame; firstScale = it.ScaleX; firstSpin = it.SpinRadians; firstOx = ox; firstOy = oy;
            }
            else
            {
                // PARTICLE_PARTICLE_LOOPS restarts the same particle age; frame/scale/spin/orbit never re-roll.
                Assert.Equal(firstFrame, it.Frame);
                Assert.Equal(firstScale, it.ScaleX, 4);
                Assert.Equal(firstSpin, it.SpinRadians, 4);
                Assert.Equal(firstOx, ox, 3);
                Assert.Equal(firstOy, oy, 3);
            }
        }
        // age runs 1..60: the age-60 UpdateParticle resets to 0 and continues (then Age++ => 1).
        Assert.Equal(1, minAge);
        Assert.Equal(60, maxAge);
    }

    [Fact]
    public void SeaweedParticle_ScaleOverride_MultipliesRenderScaleOnly()
    {
        Assert.True(ParticleCatalog.TryGet("zombie_seaweed", out var def));
        var plain = new ParticleEffectState(def, 10f, 20f, 0xABCDEF01u);
        var half = new ParticleEffectState(def, 10f, 20f, 0xABCDEF01u) { ScaleOverride = 0.5f };
        var over = new ParticleEffectState(def, 10f, 20f, 0xABCDEF01u);
        over.OverrideScale(2f);
        var a = new List<ParticleRenderItem>(); var b = new List<ParticleRenderItem>(); var c = new List<ParticleRenderItem>();
        plain.Step(); half.Step(); over.Step();
        plain.FillRenderItems(a); half.FillRenderItems(b); over.FillRenderItems(c);
        // same seed => same random draws / frame / orbit; scale override only scales the cel.
        Assert.Equal(a[0].Frame, b[0].Frame);
        Assert.Equal(a[0].ScaleX * 0.5f, b[0].ScaleX, 4);
        Assert.Equal(a[0].ScaleX * 2f, c[0].ScaleX, 4);
        Assert.Equal(a[0].X, b[0].X, 4);
        Assert.Equal(a[0].Y, c[0].Y, 4);
        Assert.Equal(2f, over.ScaleOverride, 4);
    }
}
