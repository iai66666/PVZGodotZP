using System;
using System.Linq;
using PVZGodotZP.Actors;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r92 mushrooms — data contracts for the Scaredy-shroom hide/shoot presentation repair.
/// GOTY Plant.cpp:
///   PlayBodyReanim 1132-1142: if (theAnimRate &gt; 0.0f) mAnimRate = theAnimRate; StartBlend(theBlendTime);
///   UpdateScaredyShroom 1314-1376: anim_scared (10fps, once) → anim_scaredidle REANIM_LOOP
///     at retained 10fps → anim_grow (7..12) → PlayIdleAnim(10..15, blend 20).
///   FindTargetAndFire 786-794: body anim_shooting PLAY_ONCE_AND_HOLD @35fps, counter 25.
/// The CN V2 1.0.0.1051 main.pak ScaredyShroom.reanim.compiled bytes are identical to EN
/// (sha256 d6be40c7728d38c5…, 7114 B), so the same 11-frame anim_scaredidle data applies.
/// </summary>
public class MushroomR92Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    [Fact]
    public void Scaredy_ScaredIdle_IsLoopingAt10Fps_NotFreeze()
    {
        var scaredy = Catalog.Get("P_14");
        var state2 = scaredy.StateAnimations!.Single(s => s.State == 2);
        Assert.Equal("anim_scaredidle", state2.Animation);
        Assert.True(state2.Loop);
        Assert.False(state2.Freeze);
        Assert.Equal(10f, state2.RateFps);
        Assert.Equal(0f, state2.RateMinFps);
        Assert.Equal(0f, state2.RateMaxFps);
    }

    [Fact]
    public void Scaredy_StateAnimationBlendTicks_MatchPlayBodyReanimArguments()
    {
        var scaredy = Catalog.Get("P_14");
        Assert.Equal(20, scaredy.StateAnimations!.Single(s => s.State == 0).BlendTicks); // PlayIdleAnim → StartBlend(20)
        Assert.Equal(10, scaredy.StateAnimations!.Single(s => s.State == 1).BlendTicks); // anim_scared
        Assert.Equal(10, scaredy.StateAnimations!.Single(s => s.State == 2).BlendTicks); // anim_scaredidle
        Assert.Equal(10, scaredy.StateAnimations!.Single(s => s.State == 3).BlendTicks); // anim_grow
        // No accidental edits to the other stateAnimations plants: the new field defaults to 0.
        Assert.All(Catalog.Plants.Where(p => p.Id != "P_14" && p.StateAnimations is not null),
            p => Assert.All(p.StateAnimations!, s => Assert.Equal(0, s.BlendTicks)));
    }

    [Fact]
    public void Scaredy_BodyShooting_RemainsDataDriven()
    {
        var scaredy = Catalog.Get("P_14");
        Assert.NotNull(scaredy.Shoot);
        Assert.Equal("body", scaredy.Shoot!.Layer);
        Assert.Equal("anim_shooting", scaredy.Shoot.Animation);
        Assert.Equal(35f, scaredy.Shoot.Rate);
        Assert.Equal(25f, scaredy.Shoot.Counter);
        // Scaredy is the only StateAnimations plant whose shoot clip lives on the body: this is
        // what the generic PlantActor "ShotActive owns the body" guard keys on (Shoot.Layer).
        var bodyShootStatePlants = Catalog.Plants
            .Where(p => p.StateAnimations is { Count: > 0 } && p.Shoot is { Layer: "body" })
            .Select(p => p.Id).ToArray();
        Assert.Equal(new[] { "P_14" }, bodyShootStatePlants);
    }
}
