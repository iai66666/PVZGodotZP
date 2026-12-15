using System;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r42 Walker RNG parity (local 1.0.0.1051 / Zombie::Initialize + LoadReanim ->
/// StartWalkAnim): an on-board normal zombie rolls PickRandomSpeed once in Initialize,
/// then LoadReanim calls StartWalkAnim(0) which rolls PickRandomSpeed again and only then
/// burns Rand(2) for anim_walk2/anim_walk. The kept speed is the second roll. Off-board
/// previews never enter StartWalkAnim: Initialize keeps its single speed roll and
/// LoadReanim consumes the idle variant/rate/start-time draws instead.
/// </summary>
public class WalkerR42Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    [Fact]
    public void OnBoardWalker_ConsumesTwoSpeedRollsBeforeWalkClip_AndKeepsTheSecondRoll()
    {
        var catalog = Catalog;
        var definition = catalog.Get("Z_01");
        var walk = definition.Walk!;
        Assert.Equal("anim_walk2", walk.AlternativeAnimation);
        var differingFirstAndSecondRolls = 0;

        for (uint seed = 1; seed <= 64; seed++)
        {
            var host = new NullActorHost(seed);
            var reference = new Mt19937(seed);
            // Board::AddZombieInRow variant roll, then Zombie::Initialize x=Rand(40)+780
            // (r44 / R43A-02: x is drawn AFTER the variant roll on the shared RNG), groan
            // Rand(101), then PickRandomSpeed #1. Real wave placements pass
            // rollInitializeSpawnX:true so the actor itself rolls x in this position.
            var expectedVariant = reference.NextBelow(5) == 0;
            var xRoll = reference.NextBelow(40);
            var expectedX = 780 + xRoll;
            // Zombie::Initialize 0x5225dd..0x52265b: mGroanCounter=Rand(101)+400 (r43 R42A2-02),
            // drawn from the shared board RNG before the first PickRandomSpeed.
            reference.NextBelow(101);
            var firstRoll = definition.SpeedMin + (float)reference.NextFloatRange(definition.SpeedMax - definition.SpeedMin);
            // LoadReanim -> StartWalkAnim(0): second PickRandomSpeed, then Rand(2).
            var secondRoll = definition.SpeedMin + (float)reference.NextFloatRange(definition.SpeedMax - definition.SpeedMin);
            var clipRoll = reference.NextBelow(2);
            var expectedClip = clipRoll == 0 ? walk.AlternativeAnimation : walk.Animation;

            var actor = ActorSimulation.Spawn(catalog, definition, seed, 0f, 280f, 2, 0, true, host,
                rollInitializeSpawnX: true);

            Assert.Equal(expectedVariant, actor.Variant);
            Assert.Equal(expectedX, actor.X);
            Assert.InRange(actor.X, 780f, 819f);
            Assert.False(actor.SpawnXIsPinned);
            Assert.Equal(secondRoll, actor.Speed, 5);
            Assert.Equal(expectedClip, actor.WalkAnimation);
            Assert.Equal(walk.AnimRateFps(secondRoll, expectedClip), actor.WalkRateFps, 4);
            // The very next shared-RNG draw proves exactly two speed draws + one Rand(2)
            // were consumed, in that order; nothing else leaked into the spawn stream.
            Assert.Equal(reference.NextUInt32(), host.Rng.NextUInt32());
            if (MathF.Abs(firstRoll - secondRoll) > 1e-6f)
                differingFirstAndSecondRolls++;
        }

        Assert.True(differingFirstAndSecondRolls > 32, $"first roll was not observably discarded for enough seeds: {differingFirstAndSecondRolls}/64");
    }

    [Fact]
    public void PreviewWalker_KeepsSingleSpeedRoll_ThenConsumesOriginalIdleDraws()
    {
        var catalog = Catalog;
        var definition = catalog.Get("Z_01");
        var idle = definition.Idle!;
        Assert.Equal("anim_idle2", idle.VariantAnimation);

        for (uint seed = 1; seed <= 64; seed++)
        {
            var host = new NullActorHost(seed);
            var reference = new Mt19937(seed);
            reference.NextBelow(5); // appearance variant
            reference.NextBelow(40); // Zombie::Initialize generic x roll (r44): discarded, preview pins slot X
            reference.NextBelow(101); // Zombie::Initialize mGroanCounter=Rand(101)+400 (r43)
            var speed = definition.SpeedMin + (float)reference.NextFloatRange(definition.SpeedMax - definition.SpeedMin);
            // LoadReanim off-board: Rand(4)>0 -> anim_idle2 rate 12..24, else anim_idle 12..18;
            // mAnimTime = RandRangeFloat(0, 0.99). StartWalkAnim (and its extra roll) is skipped.
            var useVariant = reference.NextBelow(4) > 0;
            var rateMin = useVariant ? idle.VariantRateMin : idle.AnimationRateMin;
            var rateMax = useVariant ? idle.VariantRateMax : idle.AnimationRateMax;
            var rate = rateMin + (float)reference.NextFloatRange(MathF.Max(0f, rateMax - rateMin));
            var start = (float)reference.NextFloatRange(idle.StartTimeMax);

            var actor = ActorSimulation.Spawn(catalog, definition, seed, 1000f, 280f, 2, 0,
                aiEnabled: false, host, isPreview: true, rollInitializeSpawnX: true);

            Assert.Equal(1000f, actor.X); // street-slot pin survives the consumed generic x roll
            Assert.Equal(speed, actor.Speed, 5);
            Assert.Equal(useVariant ? idle.VariantAnimation : idle.Animation, actor.IdleAnimation);
            Assert.Equal(rate, actor.IdleRateFps, 5);
            Assert.Equal(start, actor.IdleStartNormalized, 5);
            Assert.Equal(reference.NextUInt32(), host.Rng.NextUInt32());
        }
    }

    [Fact]
    public void SameSeedSequentialOnBoardSpawns_FollowOriginalDrawOrderForEveryZombie()
    {
        var catalog = Catalog;
        var definition = catalog.Get("Z_01");
        var walk = definition.Walk!;
        var host = new NullActorHost(20261216u);
        var reference = new Mt19937(20261216u);

        // An entire wave is created serially in one Board update. Every zombie consumes
        // variant Rand(5), Initialize x Rand(40), groan Rand(101), PickRandomSpeed #1,
        // StartWalkAnim PickRandomSpeed #2, then Rand(2) -- r44 restores the original order
        // (the old runtime drew x BEFORE variant, swapping those two tokens).
        for (var i = 0; i < 24; i++)
        {
            var expectedVariant = reference.NextBelow(5) == 0;
            var expectedX = 780 + reference.NextBelow(40);
            reference.NextBelow(101); // Zombie::Initialize mGroanCounter=Rand(101)+400 (r43)
            _ = reference.NextFloatRange(definition.SpeedMax - definition.SpeedMin); // overwritten Initialize roll
            var keptSpeed = definition.SpeedMin + (float)reference.NextFloatRange(definition.SpeedMax - definition.SpeedMin);
            var expectedClip = reference.NextBelow(2) == 0 ? walk.AlternativeAnimation : walk.Animation;

            var actor = ActorSimulation.Spawn(catalog, definition, 100 + i, 0f, 280f, 2, 0, true, host,
                rollInitializeSpawnX: true);

            Assert.Equal(expectedVariant, actor.Variant);
            Assert.Equal(expectedX, actor.X);
            Assert.Equal(keptSpeed, actor.Speed, 5);
            Assert.Equal(expectedClip, actor.WalkAnimation);
        }

        Assert.Equal(reference.NextUInt32(), host.Rng.NextUInt32());
    }
}
