using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>Round109 W5-M3: normal zombie interrupted while eating by a newly placed ladder; StopEating blend20 vs default hard cut.</summary>
public class W5M3R109Tests
{
    private sealed class LadderHost : NullActorHost, IActorHost
    {
        public LadderHost(uint seed) : base(seed) { }
        public bool HasLadderAt(int column, int row) => true;
    }

    private static ActorInstance Spawn(string id, NullActorHost host, long handle)
    {
        var catalog = ActorCatalog.LoadEmbedded();
        return ActorSimulation.Spawn(catalog, catalog.Get(id), handle, 330f, 100f, 0, 0, true, host);
    }

    [Fact]
    public void TryStopForLadder_WhileEating_NormalZombie_RollsSpeedAndWalkVariant_TwoDraws_Blend20()
    {
        const uint seed = 0x10901u;
        var host = new LadderHost(seed);
        var reference = new LadderHost(seed);
        var z = Spawn("Z_01", host, 0x10901);
        _ = Spawn("Z_01", reference, 0x10901);
        Assert.Equal(reference.Rng.StateHash(), host.Rng.StateHash());
        z.Phase = ActorPhase.Attacking;
        z.EatingActive = true; // true mIsEating: already passed an eat beat, ladder appears later
        z.EatAnimTime = 0.42f;
        z.EatAnimLastTime = 0.31f;
        z.WalkHardCutPending = true; // StopEating must explicitly request blend20
        var speedBefore = z.Speed;
        var food = new ActorTarget(42, ActorId.Plant(2), 200f, 100f, 0, 300);
        Assert.True(LadderClimbRules.TryStopForLadder(z, food, host));
        // Normal zombie StartWalkAnim(20): PickRandomSpeed(.23..37) then Rand(2) walk variant.
        var expectedSpeed = 0.23f + (float)reference.Rng.NextFloatRange(0.37f - 0.23f);
        var variant = reference.Rng.NextBelow(2);
        var alt = z.Definition.Walk?.AlternativeAnimation ?? string.Empty;
        var expectedWalk = variant == 1 || string.IsNullOrEmpty(alt) ? z.Definition.Walk!.Animation : alt;
        Assert.Equal(expectedSpeed, z.Speed);
        Assert.NotEqual(speedBefore, z.Speed);
        Assert.Equal(reference.Rng.StateHash(), host.Rng.StateHash()); // exactly two raw draws
        Assert.Equal(expectedWalk, z.WalkAnimation);
        Assert.True(z.LadderClimbActive);
        Assert.Equal(2, z.LadderUseCol);
        Assert.Equal(ActorPhase.Walking, z.Phase);
        Assert.Equal(0f, z.EatAnimTime);
        Assert.Equal(-1f, z.EatAnimLastTime);
        Assert.False(z.WalkHardCutPending); // blend20 from eating pose
    }

    [Fact]
    public void CarryingStartWalkAnim_DefaultCallsStayHardCut_OnlyBlend20ClearsHardCut()
    {
        var host = new NullActorHost(0x10902u);
        var z = Spawn("Z_22", host, 0x10902);
        Assert.True(z.WalkHardCutPending); // spawn StartWalkAnim(0) hard cut
        var walker = z.GetComponent<WalkerComponent>()!;
        walker.StartWalkAnim(z, host); // explicit default0 = spawn/fallback/DetachShield branch
        Assert.True(z.WalkHardCutPending);
        walker.StartWalkAnim(z, host, blendTicks: 20); // StopEating carrying branch
        Assert.False(z.WalkHardCutPending);
        Assert.Equal("anim_ladderwalk", z.WalkAnimation);
    }
}
