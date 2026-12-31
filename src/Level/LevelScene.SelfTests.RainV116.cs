using System;
using PVZGodotZP.Core;

namespace PVZGodotZP.Level;

/// <summary>v1.1.6 V116 rain motion (r165-minigame). CN_V2 1.0.0.1051 PlantsVsZombies.exe
/// DrawRain 0x426B90: far X = curve_int(0,100,EC%100,0,-100) (0x426C07-0x426C24), far Y =
/// curve_int(0,20,EC%20,-100,0) (0x426C26-0x426C42; EC%20 via idiv 0x14, stored [esp+0x1c],
/// loaded to esi as Y at 0x426C53); near X/Y = curve_int(0,161,EC%161,0,-100) /
/// curve_int(0,33,EC%33,-100,0) scaled 1.5 (0x426C93/0x426D24). Original 60fps frames show
/// far and near both moving left+down. v1.1.5 wrongly used farX for far Y.</summary>
public sealed partial class LevelScene
{
    private void RunRainV116SelfTests()
    {
        // far Y: period 20 ticks, -100 + 5*(EC%20), +5 px/tick downward, wrap -100 (invisible mod 100 lattice).
        var yOk = true;
        foreach (var (ec, expected) in new (int Ec, int Off)[] { (0, -100), (1, -95), (19, -5), (20, -100), (39, -5), (50, -50), (70, -50), (99, -5), (100, -100), (161, -95) })
            yOk &= StormyNightRules.RainFarOffsetY(ec) == expected;
        yOk &= StormyNightRules.RainFarOffsetY(531300 + 1) == -95 && StormyNightRules.RainFarOffsetX(531300 + 1) == -1;
        Check("v116 far Y = curve(0,20,EC%20,-100,0): period 20, +5px/tick down (binary 0x426C26-0x426C42, 0x426C53)", yOk);

        // Motion per tick (mod tile lattice 100): far X -1 (left 100px/s), far Y +5 (down 500px/s).
        // 200ms = 20 ticks: far Y unchanged (v1.1.5 61-keyframe blind spot), far X -20px.
        var dirOk = true; var aliasOk = true;
        for (var ec = 0; ec < 200; ec++)
        {
            dirOk &= ((StormyNightRules.RainFarOffsetX(ec + 1) - StormyNightRules.RainFarOffsetX(ec)) % 100 + 100) % 100 == 99
                  && ((StormyNightRules.RainFarOffsetY(ec + 1) - StormyNightRules.RainFarOffsetY(ec)) % 100 + 100) % 100 == 5;
            aliasOk &= StormyNightRules.RainFarOffsetY(ec + 20) == StormyNightRules.RainFarOffsetY(ec);
        }
        Check("v116 far motion per tick: dx=-1 (left 100px/s), dy=+5 (down 500px/s) mod 100 lattice; 20tick (200ms) step keeps farY and moves farX -20px", dirOk && aliasOk);

        // Tile-level far Y uses farY, not farX (all far tiles, including boardOffset).
        var t0 = StormyNightRules.EnumerateRainTiles(0, 0);
        var t1 = StormyNightRules.EnumerateRainTiles(1, 0);
        var t19 = StormyNightRules.EnumerateRainTiles(19, 0);
        var t20 = StormyNightRules.EnumerateRainTiles(20, 0);
        var t50 = StormyNightRules.EnumerateRainTiles(50, 0);
        var t100 = StormyNightRules.EnumerateRainTiles(100, -100);
        var t161 = StormyNightRules.EnumerateRainTiles(161, 0);
        Check("v116 far tiles: Y = farY + 100*ver (not farX); EC0 (900,600), EC1 (899,605), EC19 (881,695), EC20 (880,600), EC50 (850,650), EC100+off-100 (800,600), EC161 (839,605)",
            t0[0].X == 900f && t0[0].Y == 600f && t0[1].Y == 500f && t0[6].Y == 0f && t0[7].X == 800f && t0[7].Y == 600f && t0[62].X == 100f && t0[62].Y == 0f &&
            t1[0].X == 899f && t1[0].Y == 605f && t1[62].Y == 5f && t19[0].X == 881f && t19[0].Y == 695f &&
            t20[0].X == 880f && t20[0].Y == 600f && t50[0].X == 850f && t50[0].Y == 650f &&
            t100[0].X == 800f && t100[0].Y == 600f && t161[0].X == 839f && t161[0].Y == 605f &&
            t0.Length == 126 && t0[63].X == 0f && t0[63].Y == -150f);
        Check("v116 far 200ms keyframe step EC0->EC20: farY unchanged (dy=0), farX -20px; old v1.1.5 farY=farX is rejected (EC1 farY=-95 vs farX=-1; EC50 farY=-50 vs old clamp 0)",
            t0[0].Y == t20[0].Y && t0[0].X == t20[0].X + 20f &&
            StormyNightRules.RainFarOffsetY(1) == -95 && StormyNightRules.RainFarOffsetX(1) == -1 &&
            StormyNightRules.RainFarOffsetY(50) == -50 && t1[0].Y == 605f);

        // Near layer unchanged: moves left+down as well (X -100/161*1.5 px/tick, Y +100/33*1.5 px/tick, int curves).
        var t6 = StormyNightRules.EnumerateRainTiles(6, 0);
        var t12 = StormyNightRules.EnumerateRainTiles(12, 0);
        var nearOk = t6[63].X == -6f && t6[63].Y == -123f && t12[63].X == -10.5f && t12[63].Y == -96f;
        for (var ec = 0; ec <= 24; ec += 2)
        {
            var a = StormyNightRules.EnumerateRainTiles(ec, 0)[63]; var b = StormyNightRules.EnumerateRainTiles(ec + 6, 0)[63];
            nearOk &= b.X < a.X && b.Y > a.Y;
        }
        Check("v116 near unchanged: (+6 tick step, EC0..30) near layer moves left+down; EC0->6 tile63 (0,-150)->(-6,-123), EC6->12 (-6,-123)->(-10.5,-96)", nearOk);

        // Wide-screen extras use the same farY (4:3 list/count untouched).
        var w0 = StormyNightRules.EnumerateRainWideExtraTiles(0, 0);
        Check("v116 wide extras far Y = farY + 100*ver too: EC0 far extras Y 600..0; near extras unchanged; total 35",
            w0.Length == 35 && w0[0].X == 0f && w0[0].Y == 600f && w0[6].Y == 0f && w0[7].X == -100f && w0[7].Y == 600f &&
            w0[13].Y == 0f && w0[14].X == 1000f && w0[14].Y == 600f && w0[20].Y == 0f &&
            w0[21].X == -150f && w0[21].Y == -150f && w0[27].Y == 750f && w0[28].X == 1350f && w0[34].X == 1350f && w0[34].Y == 750f);
    }
}
