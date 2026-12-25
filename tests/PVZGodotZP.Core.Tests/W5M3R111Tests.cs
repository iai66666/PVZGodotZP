using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>Round111 W5-M3: climb gait clock, pre-beat shield/death true EatingActive predicates, global eat-beat ladder.</summary>
public class W5M3R111Tests
{
    private sealed class Host : NullActorHost, IActorHost
    {
        public bool LadderExists { get; set; }
        public Host(uint seed) : base(seed) { Terrain = TerrainKind.Roof; }
        public bool HasLadderAt(int column, int row) => LadderExists && column == 2 && row == 0;
        public new bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target)
        {
            target = default;
            var found = PlantStackRules.FindPlantTarget(actor, ZombiePlantAttackType.Chew, Plants, this);
            if (found is null) return false;
            target = new ActorTarget(found.Handle, found.ActorId, found.X, found.Y, found.Row, found.Health,
                found.Definition, found.CanBeEaten, found.Sleeping);
            return true;
        }
    }

    private static (Host Host, ActorInstance Plant, ActorInstance Zombie) Setup(uint seed, bool ladder, string zombieId, string plantId)
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var host = new Host(seed) { LadderExists = ladder };
        var plant = ActorSimulation.Spawn(catalog, catalog.Get(plantId), 0x111001, 200f, host.GetRowY(0), 0, 2, true, host);
        host.Plants.Add(plant);
        var z = ActorSimulation.Spawn(catalog, catalog.Get(zombieId), 0x111002, 330f, host.GetRowY(0), 0, 0, true, host);
        host.Zombies.Add(z);
        z.GroanCounter = 1_000_000;
        return (host, plant, z);
    }

    private static int DrawsSince(Mt19937 before, Mt19937 live)
    {
        var clone = before;
        for (var n = 0; n <= 16; n++)
        {
            if (clone.StateHash() == live.StateHash()) return n;
            clone.NextUInt32();
        }
        return -1;
    }

    [Fact]
    public void ClimbingLadder_AdvancesWalkGaitClock_AndAppliesSourceGroundDisplacementOnTopOfSlowLadderStep()
    {
        var (host, _, z) = Setup(0x5A21u, ladder: true, "Z_01", "P_04");
        var guard = 0;
        while (!z.LadderClimbActive && guard++ < 1000) { host.Advance(); ActorSimulation.Step(z, host); }
        Assert.True(z.LadderClimbActive);
        var local0 = z.WalkLocalFrame;
        var x0 = z.X;
        var alt0 = z.Altitude;
        var rate = z.WalkRateFps;
        var spec = z.Definition.Ladder ?? new LadderDefinition();
        var expectedX = z.X;
        var expectedGaitTotal = 0f;
        for (var i = 0; i < 4; i++)
        {
            // R112 source oracle: UpdateClimbingLadder slow X-=.5 (if speed<.5) PLUS the same
            // _ground deltaX formula as AdvanceGait for the pre-tick frame/rate; no double clock.
            var walk = z.ActiveWalk!;
            var ground = walk.GroundFor(z.WalkAnimation);
            var frame = Math.Clamp(z.WalkFrame, 0, walk.FrameCount - 2);
            var gait = -(ground[frame + 1] - ground[frame]) * walk.PixelsPerUnit * (z.WalkRateFps / 100f) * z.ZombieScale;
            var direction = ZombieAttackRules.IsWalkingBackwards(z) ? -1f : 1f;
            gait *= direction;
            var slow = z.Speed < spec.ClimbSlowSpeedThreshold ? spec.ClimbSlowStepX : 0f;
            expectedX += gait - slow;
            expectedGaitTotal += gait;
            host.Advance(); ActorSimulation.Step(z, host);
            Assert.Equal(expectedX, z.X, 3);
            Assert.Equal(gait, z.WalkDeltaX, 4); // the applied _ground gait delta, not zero
        }
        Assert.True(z.LadderClimbActive);
        Assert.True(rate > 0f);
        Assert.NotEqual(local0, z.WalkLocalFrame); // walk reanim clock advances while climbing
        Assert.True(expectedGaitTotal < -0.1f); // seed5A21 ground contribution is genuinely applied
        Assert.Equal(alt0 + 3.2f, z.Altitude, 3); // Ladder altitude only +0.8/tick
        Assert.True(z.X < x0 - 2.0f); // strictly more negative than the old wrong Ladder-only -0.5*4 pin
    }

    [Fact]
    public void PreBeatAttacking_Z22ShieldDepleted_TwoDraws_RestartsWalk_Blend0_ThenEatsNormally()
    {
        var (host, _, z) = Setup(0x6E210001u, ladder: false, "Z_22", "P_02");
        var guard = 0;
        while (!(z.Phase == ActorPhase.Attacking && !z.EatingActive) && guard++ < 1600)
        { host.Advance(); ActorSimulation.Step(z, host); }
        Assert.Equal(ActorPhase.Attacking, z.Phase);
        Assert.False(z.EatingActive);
        Assert.True(z.LadderCarrying);
        Assert.InRange(z.Speed, 0.79f, 0.81f);
        var speed0 = z.Speed;
        var anim0 = z.WalkAnimation;
        var rngBefore = host.Rng.Clone();
        _ = ActorSimulation.ApplyDamage(z, 500, DamageKind.Normal, host); // clear ladder shield before first eat beat
        var draws = DrawsSince(rngBefore, host.Rng);
        Assert.Equal(2, draws); // StartWalkAnim(0): PickRandomSpeed(.23..37) + Rand(2)
        Assert.Equal(0, z.ShieldHealth);
        Assert.Equal(0, z.ShieldType);
        Assert.False(z.LadderCarrying);
        Assert.False(z.EatingActive);
        Assert.Equal(ActorPhase.Walking, z.Phase);
        Assert.InRange(z.Speed, 0.23f, 0.37f);
        Assert.NotEqual(speed0, z.Speed);
        Assert.True(z.WalkAnimation is "anim_walk" or "anim_walk2");
        Assert.True(z.WalkHardCutPending); // blend0 StartWalkAnim(0) after DetachShield
        guard = 0;
        while (!z.EatingActive && guard++ < 80) { host.Advance(); ActorSimulation.Step(z, host); }
        Assert.True(z.EatingActive);
        Assert.Equal(ActorPhase.Attacking, z.Phase);
    }

    [Fact]
    public void PreBeatAttacking_Z01Lethal_OnlyTwoDeathDraws_NoStopEating_TrueEatingControlFour()
    {
        const uint seed = 0x6E220001u;
        var (host, _, z) = Setup(seed, ladder: false, "Z_01", "P_04");
        var guard = 0;
        while (!(z.Phase == ActorPhase.Attacking && !z.EatingActive) && guard++ < 1600)
        { host.Advance(); ActorSimulation.Step(z, host); }
        Assert.Equal(ActorPhase.Attacking, z.Phase);
        Assert.False(z.EatingActive);
        var preAge = z.AgeTicks;
        var speed0 = z.Speed;
        var anim0 = z.WalkAnimation;
        var rngPre = host.Rng.Clone();
        _ = ActorSimulation.ApplyDamage(z, 1000, DamageKind.Normal, host);
        Assert.True(z.DeathStarted);
        Assert.Equal(2, DrawsSince(rngPre, host.Rng)); // death rate + Rand(100), no StopEating
        Assert.Equal(speed0, z.Speed);
        Assert.Equal(anim0, z.WalkAnimation);

        // Same seed, one tick earlier (age preAge-1): phase still Walking; lethal control also 2 draws.
        var (hostW, _, zw) = Setup(seed, ladder: false, "Z_01", "P_04");
        while (zw.AgeTicks < preAge - 1) { hostW.Advance(); ActorSimulation.Step(zw, hostW); }
        Assert.Equal(ActorPhase.Walking, zw.Phase);
        var speedW = zw.Speed; var animW = zw.WalkAnimation;
        var rngW = hostW.Rng.Clone();
        _ = ActorSimulation.ApplyDamage(zw, 1000, DamageKind.Normal, hostW);
        Assert.Equal(2, DrawsSince(rngW, hostW.Rng));
        Assert.Equal(speedW, zw.Speed);
        Assert.Equal(animW, zw.WalkAnimation);

        // True eating control (EatingActive=true): StopEating RNG reroll (2) + death(2) = 4 draws.
        var (hostE, _, ze) = Setup(seed, ladder: false, "Z_01", "P_04");
        guard = 0;
        while (!ze.EatingActive && guard++ < 1600) { hostE.Advance(); ActorSimulation.Step(ze, hostE); }
        Assert.True(ze.EatingActive);
        Assert.Equal(ActorPhase.Attacking, ze.Phase);
        var speedE = ze.Speed; var animE = ze.WalkAnimation;
        var rngE = hostE.Rng.Clone();
        _ = ActorSimulation.ApplyDamage(ze, 1000, DamageKind.Normal, hostE);
        Assert.Equal(4, DrawsSince(rngE, hostE.Rng));
        Assert.NotEqual(speedE, ze.Speed);
        Assert.True(ze.WalkAnimation is "anim_walk" or "anim_walk2");
    }
}
