using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Core;

namespace PVZGodotZP.Level;

/// <summary>v1.1.5 V115 rain: the shared DrawRain/UpdateRain rules used by Raining Seeds and
/// 4-10. Expected values come from the 1051 source and the 1.0.0.1051 DrawRain binary
/// (CN_V2 PlantsVsZombies.exe 0x426B90) disassembly; the windowed 1x probe covers pixels,
/// phases and end-of-level visibility.</summary>
public sealed partial class LevelScene
{
    private void RunRainV115SelfTests()
    {
        // V115 boardOffset: the decompiled source's `if (aBoardOffsetX > 0)` reads an
        // uninitialized local; the binary compares mBoard->mX (0x426BD1) and branches at
        // 0x426BDD..0x426BFC. C++ integer division truncates toward zero.
        Check("v115 V115-boardOffset: mX>0 uses (mX+100)/100*-100 (binary 0x426BD1), else mX/100*-100; C++ trunc",
            StormyNightRules.BoardOffsetX(0f) == 0 && StormyNightRules.BoardOffsetX(1f) == -100 &&
            StormyNightRules.BoardOffsetX(99f) == -100 && StormyNightRules.BoardOffsetX(100f) == -200 &&
            StormyNightRules.BoardOffsetX(220f) == -300 && StormyNightRules.BoardOffsetX(-1f) == 0 &&
            StormyNightRules.BoardOffsetX(-100f) == 100 && StormyNightRules.BoardOffsetX(-220f) == 200 &&
            StormyNightRules.BoardOffsetX(-380f) == 300);

        // 126 tiles = 63 far (hor 9..1, ver 7..1) then 63 near (hor 0..8, ver 0..6).
        var t0 = StormyNightRules.EnumerateRainTiles(0, 0);
        var t1 = StormyNightRules.EnumerateRainTiles(1, 0);
        var t50 = StormyNightRules.EnumerateRainTiles(50, 0);
        var t100 = StormyNightRules.EnumerateRainTiles(100, -100);
        var t161 = StormyNightRules.EnumerateRainTiles(161, 0);
        // v1.1.6 correction: far Y uses RainFarOffsetY (curve(0,20,EC%20,-100,0)), not farX.
        Check("v115 DrawRain 4:3 = 126 (63 far hor9..1/ver7..1, 63 near hor0..8/ver0..6); far Y uses farY (EC%20) [v116 correction]",
            t0.Length == 126 && t0[0].Scale == 1f && t0[62].Scale == 1f && t0[63].Scale == 1.5f &&
            t0[0].X == 900f && t0[0].Y == 600f && t0[1].Y == 500f && t0[6].Y == 0f &&
            t0[7].X == 800f && t0[7].Y == 600f && t0[62].X == 100f && t0[62].Y == 0f &&
            t50[0].X == 850f && t50[0].Y == 650f && StormyNightRules.RainFarOffsetY(50) == -50 &&
            t50[1].Y == 550f && t50[62].X == 50f && t50[62].Y == 50f);
        Check("v115 DrawRain near = (h*100+intX)*1.5+boardOffsetX, (v*100+intY)*1.5; int-rounded source curves (ec 0/1/50/100/161)",
            t0[63].X == 0f && t0[63].Y == -150f && t0[69].Y == 750f && t0[70].X == 150f &&
            t0[125].X == 1200f && t0[125].Y == 750f &&
            t50[63].X == -46.5f && t50[63].Y == -72f && t50[69].Y == 828f &&
            t50[125].X == 1153.5f && t50[125].Y == 828f &&
            t1[63].X == -1.5f && t1[63].Y == -145.5f &&
            t100[0].X == 800f && t100[0].Y == 600f &&
            t100[63].X == -193f && t100[63].Y == -145.5f &&
            t100[125].X == 1007f && t100[125].Y == 754.5f &&
            t161[0].X == 839f && t161[0].Y == 605f &&
            t161[63].X == 0f && t161[63].Y == -18f && t161[125].X == 1200f && t161[125].Y == 882f);

        // V115-03 (corrected by the original CN_V2 reference keyframes): 1051's D3D7 -0.5 is
        // pixel-centre compensation, not a visible half-pixel: the near pattern origin on the
        // original screen is 1.5*nearX (B won 59/61 fit frames, mean z 17.79 vs 12.94). Both
        // far 1:1 and near 1.5x draw at their source lattice positions in Godot; the storm
        // layer keeps explicit Linear sampling + CLAMP. Fitted far shift at integer seconds is 8.
        Check("v115 V115-03 near 1.5x draws at its source lattice pos (no D3D7 -0.5); far 1:1 unchanged; Linear + clamp",
            StormyNightRules.RainNearD3DOffset == 0f &&
            StormyNightRules.RainTileDrawPosition(t0[0]) == (900f, 600f) &&
            StormyNightRules.RainTileDrawPosition(t0[63]) == (0f, -150f) &&
            StormyNightRules.RainTileDrawPosition(t0[125]) == (1200f, 750f) &&
            _stormLayer != null &&
            _stormLayer.TextureFilter == CanvasItem.TextureFilterEnum.Linear &&
            _stormLayer.TextureRepeat == CanvasItem.TextureRepeatEnum.Disabled);

        // V115-05: UpdateRain 5193-5221 RNG order + the source aSplashReanim pointer overwrite.
        var rr = new Mt19937(777u);
        var x1 = StormyNightRules.RandRangeFloat(rr, 40f, 740f);
        var y1 = StormyNightRules.RandRangeFloat(rr, 90f, 240f);
        var a1 = StormyNightRules.RandRangeInclusive(rr, 100, 200);
        var s1 = StormyNightRules.RandRangeFloat(rr, 0.7f, 1.2f);
        var x2 = StormyNightRules.RandRangeFloat(rr, 40f, 740f);
        var y2 = StormyNightRules.RandRangeFloat(rr, 290f, 410f);
        var a2 = StormyNightRules.RandRangeInclusive(rr, 50, 150);
        var s2 = StormyNightRules.RandRangeFloat(rr, 0.7f, 1.1f);
        var x3 = StormyNightRules.RandRangeFloat(rr, 40f, 740f);
        var y3 = StormyNightRules.RandRangeFloat(rr, 450f, 580f);
        var a3 = StormyNightRules.RandRangeInclusive(rr, 100, 200);
        var s3 = StormyNightRules.RandRangeFloat(rr, 0.7f, 1.2f);
        var next = StormyNightRules.RandRangeInclusive(rr, 10, 20);
        var roll = StormyNightRules.RollRainSpawn(new Mt19937(777u));
        Check("v115 V115-05 UpdateRain 13 RNG draws; aSplashReanim overwrite => group1 alpha3/scale3, circle+3rd splash alpha255/scale1",
            roll.Reanims.Count == 3 && roll.NextCounter == next &&
            roll.Reanims[0].X == x1 && roll.Reanims[0].Y == y1 &&
            roll.Reanims[0].ColorAlpha == a3 && roll.Reanims[0].Scale == s3 &&
            roll.Reanims[1].IsCircle && roll.Reanims[1].X == x2 && roll.Reanims[1].Y == y2 &&
            roll.Reanims[1].ColorAlpha == 255 && roll.Reanims[1].Scale == 1f &&
            roll.Reanims[2].IsCircle == false && roll.Reanims[2].X == x3 && roll.Reanims[2].Y == y3 &&
            roll.Reanims[2].ColorAlpha == 255 && roll.Reanims[2].Scale == 1f &&
            a1 is >= 100 and <= 200 && s1 is >= 0.7f and <= 1.2f &&
            a2 is >= 50 and <= 150 && s2 is >= 0.7f and <= 1.1f &&
            a3 is >= 100 and <= 200 && s3 is >= 0.7f and <= 1.2f);

        // Reanim render order 200000 = RENDER_LAYER_GROUND row 0 offset 0 (not a row-band
        // MakeRenderOrder value); the port's row mapping puts it at local -12 (effective -7).
        Check("v115 rain reanim Z: source render order 200000 (GROUND row0/offset0) -> RowBandZ.Ground(0,0) = -12 local (eff -7); 8/19 frames @12fps",
            StormyNightRules.RainReanimRenderOrder == 200000 && RowBandZ.Ground(0, 0) == -12 &&
            StormyNightRules.RainReanimLocalZ == -12 && StormyNightRules.RainSplashFrames == 8 &&
            StormyNightRules.RainCircleFrames == 19 && StormyNightRules.RainFps == 12f);

        // Wide-screen extension (only when O>0; the 4:3 126-tile list above is untouched).
        var wide = StormyNightRules.EnumerateRainWideExtraTiles(0, 0);
        Check("v115 wide extras (O>0 only): far hor {0,-1,10} + near hor {-1,9} on the same lattice = 35 extra (161 total at 16:9)",
            wide.Length == 35 && wide[0].Scale == 1f && wide[20].Scale == 1f && wide[21].Scale == 1.5f &&
            wide[0].X == 0f && wide[0].Y == 600f && wide[6].X == 0f && wide[6].Y == 0f &&
            wide[7].X == -100f && wide[13].X == -100f && wide[14].X == 1000f && wide[20].X == 1000f &&
            wide[7].Y == 600f && wide[14].Y == 600f && wide[20].Y == 0f &&
            wide[21].X == -150f && wide[21].Y == -150f && wide[27].Y == 750f &&
            wide[28].X == 1350f && wide[28].Y == -150f && wide[34].X == 1350f && wide[34].Y == 750f);

        static bool Covers(float from, float to, List<(float A, float B)> segs)
        {
            if (segs.Count == 0) return false;
            segs.Sort((p, q) => p.A.CompareTo(q.A));
            var edge = from;
            foreach (var (a, b) in segs)
            {
                if (a > edge + 0.01f) return false;
                if (b > edge) edge = b;
                if (edge >= to - 0.01f) return true;
            }
            return edge >= to - 0.01f;
        }
        var wideCovered = true;
        foreach (var ec in new[] { 0, 1, 37, 50, 99, 100, 160 })
        foreach (var mx in new[] { 0f, 220f, -380f, 50f, -99f, 133f })
        {
            var off = StormyNightRules.BoardOffsetX(mx);
            var all = new List<RainTile>(StormyNightRules.EnumerateRainTiles(ec, off));
            all.AddRange(StormyNightRules.EnumerateRainWideExtraTiles(ec, off));
            var segs = new List<(float A, float B)>();
            foreach (var tile in all)
                if (tile.Scale > 1f)
                    segs.Add((mx + tile.X, mx + tile.X + 150f));
            wideCovered &= Covers(-133.3333f, 933.3333f, segs);
        }
        Check("v115 wide 16:9 O=133.33: near layer + hor -1..9 extras covers the full visible content span [-133.33,933.33] across phases/board offsets",
            wideCovered);

        // V115-01 gate policy and V115-04 effect clock.
        Check("v115 V115-01 DrawRain gate: 3D acceleration ON and not CutScene::IsBeforePreloading (1051 3061)",
            StormyNightRules.RainDrawEnabled(true, false) && !StormyNightRules.RainDrawEnabled(true, true) &&
            !StormyNightRules.RainDrawEnabled(false, false));
        var ecBefore = _runtime.EffectCounter;
        _runtime.Step();
        Check("v115 V115-04 EffectCounter is its own Board::Update clock (1051 mEffectCounter++ 5917), incremented once per non-paused Step, independent of Tick",
            _runtime.EffectCounter == ecBefore + 1);
    }
}
