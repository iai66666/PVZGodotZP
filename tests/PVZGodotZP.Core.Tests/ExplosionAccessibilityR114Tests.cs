using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r114 explosion accessibility: pure deterministic screen-shake envelope (original Board::ShakeBoard /
/// CURVE_BOUNCE) and the Doom purple / Ice blue full-screen explosion flash tracks. Also pins the
/// data-driven params (only CherryBomb/PotatoMine/DoomShroom shake; only Doom/Ice flash) and that
/// the regular particle renderer no longer draws PARTICLE_FULLSCREEN emitters as world quads.
/// </summary>
public class ExplosionAccessibilityR114Tests
{
    [Fact]
    public void Shake_Curve_MatchesOriginalBounceIntegerTable_ForAmount3()
    {
        // PvzpAnimateCurve(12,0,counter,0,3,CURVE_BOUNCE) over counters 12..0 (original mShakeCounter).
        var expected = new[] { 0, 1, 1, 2, 2, 3, 3, 3, 2, 2, 1, 1, 0 };
        for (var i = 0; i < expected.Length; i++)
            Assert.Equal(expected[i], ScreenShakeRules.CurveOffset(3, 12 - i));
    }

    [Fact]
    public void Shake_Curve_MatchesOriginalBounceIntegerTable_ForAmount4()
    {
        // Doom/Cherry/Potato ShakeBoard(3,-4): the Y amount magnitude 4 table.
        var expected = new[] { 0, 1, 1, 2, 3, 3, 4, 3, 3, 2, 1, 1, 0 };
        for (var i = 0; i < expected.Length; i++)
            Assert.Equal(expected[i], ScreenShakeRules.CurveOffset(4, 12 - i));
        // Y never flips in the original: every Y offset is <= 0 for amount -4.
        for (var counter = 12; counter >= 0; counter--)
            Assert.InRange(ScreenShakeRules.CurveOffset(-4, counter), -4, 0);
    }

    [Fact]
    public void Shake_Curve_IsOddSymmetricAndRestsAtBothEnds()
    {
        for (var amount = -8; amount <= 8; amount++)
        for (var counter = -2; counter <= 16; counter++)
        {
            Assert.Equal(-ScreenShakeRules.CurveOffset(amount, counter), ScreenShakeRules.CurveOffset(-amount, counter));
            Assert.Equal(0, ScreenShakeRules.CurveOffset(amount, counter, 0));
        }
        for (var amount = -8; amount <= 8; amount++)
        {
            Assert.Equal(0, ScreenShakeRules.CurveOffset(amount, 12));
            Assert.Equal(0, ScreenShakeRules.CurveOffset(amount, 11, 0));
            Assert.Equal(0, ScreenShakeRules.CurveOffset(amount, 1, 1));
            Assert.Equal(amount, ScreenShakeRules.CurveOffset(amount, 6)); // peak at half the duration
        }
    }

    [Fact]
    public void Shake_FlipX_IsAPureDeterministicOneInThreePattern()
    {
        // Same (serial, step) always gives the same decision: no RNG, identical every replay.
        var flips = 0;
        const int serials = 40;
        const int steps = 11;
        for (var serial = 1; serial <= serials; serial++)
        for (var step = 1; step <= steps; step++)
        {
            var first = ScreenShakeRules.FlipX(serial, step);
            Assert.Equal(first, ScreenShakeRules.FlipX(serial, step));
            if (first) flips++;
        }
        var total = serials * steps;
        var ratio = flips / (double)total;
        Assert.InRange(ratio, 0.26, 0.40); // about 1/3, the original !Rand(3) chance
        Assert.True(flips > 0 && flips < total);
    }

    [Fact]
    public void Flash_Durations_AreOriginalParticleDurations_OnlyDoomAndIce()
    {
        Assert.Equal(50, ExplosionFlashRules.DurationTicks(ExplosionFlashKind.Doom));
        Assert.Equal(30, ExplosionFlashRules.DurationTicks(ExplosionFlashKind.Ice));
        Assert.Equal(0, ExplosionFlashRules.DurationTicks(ExplosionFlashKind.None));
        Assert.Equal(100, ExplosionFlashRules.TickRateHz);
        Assert.Equal(0.50, ExplosionFlashRules.DoomDurationTicks / (double)ExplosionFlashRules.TickRateHz, 6);
        Assert.Equal(0.30, ExplosionFlashRules.IceDurationTicks / (double)ExplosionFlashRules.TickRateHz, 6);
        Assert.True(ExplosionFlashRules.IsActive(ExplosionFlashKind.Doom, 0));
        Assert.True(ExplosionFlashRules.IsActive(ExplosionFlashKind.Doom, 49));
        Assert.False(ExplosionFlashRules.IsActive(ExplosionFlashKind.Doom, 50));
        Assert.True(ExplosionFlashRules.IsActive(ExplosionFlashKind.Ice, 29));
        Assert.False(ExplosionFlashRules.IsActive(ExplosionFlashKind.Ice, 30));
        Assert.False(ExplosionFlashRules.IsActive(ExplosionFlashKind.None, 0));
    }

    [Fact]
    public void Flash_Doom_IsPurple_AndFadesLinearlyToTransparent()
    {
        var first = ExplosionFlashRules.Sample(ExplosionFlashKind.Doom, 0);
        var last = ExplosionFlashRules.Sample(ExplosionFlashKind.Doom, 49);
        Assert.Equal(1f, first.Alpha, 5);
        Assert.Equal(0f, last.Alpha, 5);
        Assert.True(first.Red > first.Green && first.Blue > first.Green, "Doom flash must be purple (R,B > G)");
        Assert.True(first.Red > 0.5f && first.Blue > 0.5f);
        // Purple-only ramp: never returns to white (all three channels 1) at any age.
        var previousAlpha = 1.01f;
        for (var age = 0; age < 50; age++)
        {
            var s = ExplosionFlashRules.Sample(ExplosionFlashKind.Doom, age);
            Assert.InRange(s.Red, 0.60f, 0.78f);
            Assert.InRange(s.Green, 0.00f, 0.30f);
            Assert.InRange(s.Blue, 0.40f, 0.95f);
            Assert.True(s.Green < s.Red && s.Green < s.Blue);
            Assert.True(s.Alpha < previousAlpha);
            previousAlpha = s.Alpha;
        }
        Assert.Equal(0, ExplosionFlashRules.Sample(ExplosionFlashKind.Doom, 50).Alpha);
        Assert.Equal(0, ExplosionFlashRules.Sample(ExplosionFlashKind.Doom, -1).Alpha);
    }

    [Fact]
    public void Flash_Ice_IsOriginalCyanBlue_WithHalfAlphaFade()
    {
        var first = ExplosionFlashRules.Sample(ExplosionFlashKind.Ice, 0);
        var last = ExplosionFlashRules.Sample(ExplosionFlashKind.Ice, 29);
        Assert.Equal(0.5f, first.Red, 5);
        Assert.Equal(1.0f, first.Green, 5);
        Assert.Equal(1.0f, first.Blue, 5);
        Assert.Equal(0.5f, first.Alpha, 5);
        Assert.Equal(0f, last.Alpha, 5);
        for (var age = 0; age < 30; age++)
        {
            var s = ExplosionFlashRules.Sample(ExplosionFlashKind.Ice, age);
            Assert.Equal(0.5f, s.Red, 5);
            Assert.Equal(1.0f, s.Green, 5);
            Assert.Equal(1.0f, s.Blue, 5);
            Assert.Equal(0.5f * (1f - age / 29f), s.Alpha, 5);
            Assert.True(s.Blue > s.Red);
        }
        Assert.Equal(0, ExplosionFlashRules.Sample(ExplosionFlashKind.Ice, 30).Alpha);
        Assert.Equal(0, ExplosionFlashRules.Sample(ExplosionFlashKind.None, 0).Alpha);
    }

    [Fact]
    public void Flash_Parse_AcceptsOnlyTheTwoExplosionKinds()
    {
        Assert.Equal(ExplosionFlashKind.Doom, ExplosionFlashRules.Parse("doom"));
        Assert.Equal(ExplosionFlashKind.Doom, ExplosionFlashRules.Parse(" Purple "));
        Assert.Equal(ExplosionFlashKind.Ice, ExplosionFlashRules.Parse("ice"));
        Assert.Equal(ExplosionFlashKind.Ice, ExplosionFlashRules.Parse("blue"));
        Assert.Equal(ExplosionFlashKind.None, ExplosionFlashRules.Parse(null));
        Assert.Equal(ExplosionFlashKind.None, ExplosionFlashRules.Parse(string.Empty));
        Assert.Equal(ExplosionFlashKind.None, ExplosionFlashRules.Parse("cherry"));
        Assert.Equal(ExplosionFlashKind.None, ExplosionFlashRules.Parse("jalapeno"));
    }

    [Fact]
    public void Data_OnlyDoomAndIceRequestFlash_AndShakeParamsMatchOriginalCallSites()
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var flash = new List<string>();
        var shake = new Dictionary<string, (int X, int Y, int Ticks)>();
        foreach (var actor in catalog.All)
        foreach (var component in actor.Components)
        {
            var kind = component.GetString("flashKind", string.Empty);
            if (kind.Length > 0) flash.Add(actor.Id + ":" + kind);
            if (component.Parameters.ContainsKey("shakeTicks"))
                shake[actor.Id] = (component.GetInt("shakeX", 0), component.GetInt("shakeY", 0),
                    component.GetInt("shakeTicks", 0));
        }
        Assert.Equal(new[] { "P_15:ice", "P_16:doom" }, flash.OrderBy(x => x, StringComparer.Ordinal).ToArray());
        Assert.Equal(5, shake.Count);
        Assert.Equal((3, -4, 12), shake["P_03"]); // CherryBomb fuseExplosion
        // r116 3-6: Plant::DoSpecial JALAPENO 4337-4350 calls ShakeBoard(3,-4) like CherryBomb;
        // it never requests the full-screen explosion flash (Doom purple / Ice blue only).
        Assert.Equal((3, -4, 12), shake["P_21"]); // Jalapeno fuseExplosion rowWideBurn
        Assert.False(flash.Contains("P_21:doom") || flash.Contains("P_21:ice"));
        Assert.Equal((3, -4, 12), shake["P_05"]); // PotatoMine proximityMine
        Assert.Equal((3, -4, 12), shake["P_16"]); // DoomShroom doomBlast
        // r116 3-2: Plant::UpdateSquash land ShakeBoard(1,4); the host request ticks=12.
        Assert.Equal((1, 4, 12), shake["P_18"]); // Squash component
        Assert.False(shake.ContainsKey("P_15")); // Ice-shroom has no Board::ShakeBoard call in source
    }

    [Fact]
    public void ParticleRenderer_SkipsFullscreenEmitters_SoNoWorldQuadWhiteFlashRemains()
    {
        // Shipped data: only doom.DoomFlash and ice_trap.IceFlash carry bit 9 (512).
        var fullscreen = ParticleCatalog.Default.Systems.Values
            .SelectMany(s => s.Emitters.Select(e => (System: s.Name, Name: e.Name, ParticleFlags: e.ParticleFlags, Image: e.Image)))
            .Where(e => (e.ParticleFlags & 512) != 0).ToList();
        // r141: original ScreenFlash (Challenge::SpawnLevelAward/PuzzleNextStageClear) joins
        // the two original full-screen emitters; all three must be skipped by the world renderer.
        Assert.Equal(3, fullscreen.Count);
        Assert.Contains(fullscreen, e => e.Name == "DoomFlash" && e.Image == "IMAGE_WHITEPIXEL");
        Assert.Contains(fullscreen, e => e.Name == "IceFlash" && e.Image == "IMAGE_WHITEPIXEL");
        Assert.Contains(fullscreen, e => e.System == "screen_flash" && e.Image == "IMAGE_WHITEPIXEL");
        foreach (var name in new[] { "doom", "ice_trap", "screen_flash" })
        {
            Assert.True(ParticleCatalog.TryGet(name, out var definition));
            var state = new ParticleEffectState(definition, 400f, 300f, 1234u);
            var items = new List<ParticleRenderItem>();
            for (var tick = 0; tick < 60; tick++)
            {
                state.FillRenderItems(items);
                Assert.DoesNotContain(items, it => it.ImageSymbol == "IMAGE_WHITEPIXEL");
                state.Step();
            }
        }
    }
}
