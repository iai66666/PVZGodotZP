using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using PVZGodotZP.Actors;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// Regression coverage for the r24 walk-slide feedback (conehead): the playing clip's own
/// _ground samples and a 1:1 board-pixel reanim scale drive world X. The old 100/47
/// placeholder (2.127659f) doubled travel, and anim_walk2 without alternativeGroundX
/// silently reused anim_walk's foot velocity.
/// </summary>
public class ZombieWalkSyncTests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    [Fact]
    public void AllWalkingZombies_UseConsistentPixelScale_AndEveryWalk2HasItsOwnGround()
    {
        var catalog = Catalog;
        var walking = catalog.Zombies.Where(z => z.Walk is not null).ToList();
        Assert.Equal(17, walking.Count); // r160: + Z_20 YETI (Zombie_yeti _ground 15..48, 34f); r155: + Z_19 POGO (Zombie_pogo _ground 29..75, 47f); r150: + Z_18 DIGGER; r147: + Z_17 BALLOON
        Assert.Contains(walking, z => z.Id == "Z_01");
        Assert.Contains(walking, z => z.Id == "Z_02");
        var withAlternative = 0;
        foreach (var zombie in walking)
        {
            var walk = zombie.Walk!;
            // UpdateWalking's data conversion must cancel the /scale already inside
            // AnimRateFps. Ordinary zombies scale=1; Dancer/Backup use mScaleZombie=.8
            // on both UpdateAnimSpeed and UpdateWalking, so ppu=scale=.8 for them.
            Assert.True(walk.Scale > 0f);
            Assert.Equal(walk.Scale, walk.PixelsPerUnit, 4);
            Assert.Contains(walk.Scale, new[] { 1f, 0.8f });
            Assert.InRange(walk.Distance, walk.GroundX[^1] - walk.GroundX[0] - 0.001f, walk.GroundX[^1] - walk.GroundX[0] + 0.001f);
            if (string.IsNullOrWhiteSpace(walk.AlternativeAnimation))
                continue;

            withAlternative++;
            Assert.Equal(walk.FrameCount, walk.AlternativeGroundX.Count);
            // GroundFor must pick the second clip's own track, not fall back to groundX.
            Assert.Equal(walk.AlternativeGroundX, walk.GroundFor(walk.AlternativeAnimation));
            Assert.NotEqual(walk.GroundX, walk.AlternativeGroundX);
            Assert.Equal(walk.Distance, walk.DistanceFor(walk.AlternativeAnimation), 3);
            Assert.Equal(walk.AnimRateFps(0.3f, walk.Animation), walk.AnimRateFps(0.3f, walk.AlternativeAnimation), 4);
        }
        Assert.Equal(5, withAlternative); // Z_01, Z_02, Z_03, Z_04, Z_07 share anim_walk2

        var z01 = catalog.Get("Z_01").Walk!;
        var z02 = catalog.Get("Z_02").Walk!;
        Assert.Equal(1f, z02.PixelsPerUnit, 4);
        Assert.Equal(1f, z02.Scale, 4);
        Assert.Equal(z01.GroundX, z02.GroundX);
        Assert.Equal(z01.AlternativeGroundX, z02.AlternativeGroundX);
        Assert.Equal(z01.GroundFor("anim_walk2"), z02.GroundFor("anim_walk2"));
        // The two clips really are different curves (so a fallback is observable).
        Assert.NotEqual(z02.GroundX[14], z02.AlternativeGroundX[14]);
        Assert.NotEqual(z02.GroundX[15] - z02.GroundX[14], z02.AlternativeGroundX[15] - z02.AlternativeGroundX[14], 3);
    }

    [Fact]
    public void Z02_MatchesZ01_ClipSpeedRateAndWorldDelta_ForBothWalkClips()
    {
        var catalog = Catalog;
        var z01Def = catalog.Get("Z_01");
        var z02Def = catalog.Get("Z_02");
        var walk = z02Def.Walk!;
        var seenClips = new HashSet<string>();
        var sawWalk2SpecificDelta = false;
        var seedCount = 0;

        for (uint seed = 1; seed <= 16; seed++)
        {
            var host01 = new NullActorHost(seed);
            var host02 = new NullActorHost(seed);
            var z01 = ActorSimulation.Spawn(catalog, z01Def, seed + 100, 700f, 280f, 2, 0, true, host01);
            var z02 = ActorSimulation.Spawn(catalog, z02Def, seed + 200, 700f, 280f, 2, 0, true, host02);
            seedCount++;

            // Same appearance/walk RNG draws: conehead must select the same speed and clip
            // as the ordinary zombie for this seed (the armor is data-only for locomotion).
            Assert.Equal(z01.Speed, z02.Speed, 5);
            Assert.Equal(z01.WalkAnimation, z02.WalkAnimation);
            Assert.Equal(z01.WalkRateFps, z02.WalkRateFps, 3);
            Assert.Equal(walk.AnimRateFps(z02.Speed, z02.WalkAnimation), z02.WalkRateFps, 3);
            var clip = z02.WalkAnimation;
            seenClips.Add(clip);
            var activeGround = walk.GroundFor(clip);
            Assert.Equal(walk.FrameCount, activeGround.Count);
            if (clip == walk.AlternativeAnimation)
                Assert.Equal(walk.AlternativeGroundX, activeGround);
            else
                Assert.Equal(walk.GroundX, activeGround);

            var startX = z02.X;
            var startX01 = z01.X;
            const int ticks = 1200;
            for (var i = 0; i < ticks; i++)
            {
                host01.Advance();
                host02.Advance();
                var frameBefore = z02.WalkFrame;
                var frameBefore01 = z01.WalkFrame;
                var xBefore = z02.X;
                var xBefore01 = z01.X;
                ActorSimulation.Step(z01, host01);
                ActorSimulation.Step(z02, host02);
                Assert.Equal(frameBefore01, frameBefore);
                Assert.Equal(z01.WalkFrame, z02.WalkFrame);
                Assert.Equal(z01.WalkLocalFrame, z02.WalkLocalFrame, 3);

                var at = Math.Min(walk.FrameCount - 2, frameBefore);
                var expected = -(activeGround[at + 1] - activeGround[at]) * walk.PixelsPerUnit * (z02.WalkRateFps / 100f);
                var actual = z02.X - xBefore;
                Assert.InRange(MathF.Abs(actual - expected), 0f, 0.0015f);
                // Z_02 and Z_01 walk identically for the same seed after the data correction.
                Assert.InRange(MathF.Abs(actual - (z01.X - xBefore01)), 0f, 0.0005f);

                if (clip == walk.AlternativeAnimation && frameBefore == 14 && !sawWalk2SpecificDelta)
                {
                    // Using anim_walk's groundX while anim_walk2 is on screen would move by
                    // this different delta; the old missing-array fallback hit this path.
                    var wrong = -(walk.GroundX[15] - walk.GroundX[14]) * walk.PixelsPerUnit * (z02.WalkRateFps / 100f);
                    Assert.InRange(MathF.Abs(wrong - expected), 0.0005f, 1f);
                    Assert.InRange(MathF.Abs(actual - wrong), 0.0005f, 1f);
                    sawWalk2SpecificDelta = true;
                }
            }

            var distance = startX - z02.X;
            var distance01 = startX01 - z01.X;
            var average = distance / ticks;
            var average01 = distance01 / ticks;
            // Original pace is about 0.47..0.48 * Speed; a partial final loop can lift the
            // sampled mean a few percent. The old ppu=100/47 placeholder produced about
            // 1.0 * Speed (2.127x), so this band still fails loudly on regression.
            Assert.InRange(average, z02.Speed * 0.45f, z02.Speed * 0.52f);
            Assert.InRange(average01, z01.Speed * 0.45f, z01.Speed * 0.52f);
            Assert.InRange(MathF.Abs(average - average01), 0f, 0.001f);
            Assert.InRange(MathF.Abs(distance - distance01), 0f, 0.2f);
            Assert.True(average < z02.Speed * 0.55f, $"Z_02 average {average} px/tick exceeds original pace (speed {z02.Speed})");
        }

        Assert.Equal(16, seedCount);
        Assert.Contains("anim_walk", seenClips);
        Assert.Contains("anim_walk2", seenClips);
        Assert.True(sawWalk2SpecificDelta, "no anim_walk2 seed reached the primary/alternative ground divergence at local frame 14");
    }

    [Fact]
    public void Catalog_RejectsStaleWalkScale_AndMissingAlternativeGround()
    {
        var raw = ReadEmbeddedActorsJson();

        var staleScale = JsonNode.Parse(raw)!.AsObject();
        FindWalk(staleScale, "Z_02")["pixelsPerUnit"] = 2.127659574468085;
        var scaleError = Assert.Throws<ActorDataException>(() => ActorCatalog.FromJson(staleScale.ToJsonString()));
        Assert.Contains("Z_02", scaleError.Message);
        Assert.Contains("pixelsPerUnit", scaleError.Message);
        Assert.Contains("walk.scale", scaleError.Message);

        var missingAlt = JsonNode.Parse(raw)!.AsObject();
        FindWalk(missingAlt, "Z_02")["alternativeGroundX"] = new JsonArray();
        var altError = Assert.Throws<ActorDataException>(() => ActorCatalog.FromJson(missingAlt.ToJsonString()));
        Assert.Contains("Z_02", altError.Message);
        Assert.Contains("anim_walk2", altError.Message);
        Assert.Contains("alternativeGroundX", altError.Message);

        var shortAlt = JsonNode.Parse(raw)!.AsObject();
        var fullAlt = FindWalk(shortAlt, "Z_02")["alternativeGroundX"]!.AsArray();
        FindWalk(shortAlt, "Z_02")["alternativeGroundX"] =
            new JsonArray(fullAlt.Take(46).Select(n => n!.DeepClone()).ToArray());
        var shortError = Assert.Throws<ActorDataException>(() => ActorCatalog.FromJson(shortAlt.ToJsonString()));
        Assert.Contains("Z_02", shortError.Message);
        Assert.Contains("alternativeGroundX", shortError.Message);
    }

    private static JsonObject FindWalk(JsonObject root, string actorId) =>
        root["zombies"]!.AsArray()
            .Single(z => (string?)z!["actorId"] == actorId)!
            ["walk"]!.AsObject();

    private static string ReadEmbeddedActorsJson()
    {
        using var stream = typeof(ActorCatalog).Assembly.GetManifestResourceStream(ActorCatalog.EmbeddedResource);
        Assert.NotNull(stream);
        using var reader = new StreamReader(stream!);
        return reader.ReadToEnd();
    }
}
