using PVZGodotZP.Actors;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>Round107 M3 regressions: ladder carrying speed, shield-break eating cursor, death butter clearing.</summary>
public class W5M3R107Tests
{
    private static ActorInstance Spawn(string id, NullActorHost host, long handle, bool preview = false, bool ai = true)
    {
        var catalog = ActorCatalog.LoadEmbedded();
        return ActorSimulation.Spawn(catalog, catalog.Get(id), handle, 330f, 100f, 0, 0, ai, host, isPreview: preview);
    }

    [Fact]
    public void Ladder_CarryingSpeed_IsSource079_081_WhilePreviewAndPostDetachAreOrdinary()
    {
        var host = new NullActorHost(0x10701u);
        var carrying = Spawn("Z_22", host, 0x10701);
        Assert.True(carrying.LadderCarrying);
        Assert.InRange(carrying.Speed, 0.79f, 0.81f);
        // Off-board previews keep only the single generic Initialize PickRandomSpeed roll.
        var preview = Spawn("Z_22", host, 0x10702, preview: true);
        Assert.InRange(preview.Speed, 0.23f, 0.37f);
        // DetachShield clears LadderCarrying before StartWalkAnim(0), returning to .23..37.
        carrying.LadderCarrying = false;
        carrying.GetComponent<WalkerComponent>()!.StartWalkAnim(carrying, host);
        Assert.InRange(carrying.Speed, 0.23f, 0.37f);
    }

    [Fact]
    public void ShieldDepleted_WhileEating_ResetsEatCursor_KeepsAttacking_NoSpeedRng()
    {
        var host = new NullActorHost(0x10703u);
        var z = Spawn("Z_22", host, 0x10703);
        z.ShieldHealth = 1;
        z.LadderCarrying = true;
        z.Phase = ActorPhase.Attacking;
        z.EatingActive = true; // R111 true mIsEating, not only the pre-beat Attacking pose
        z.EatAnimTime = 0.42f;
        z.EatAnimLastTime = 0.31f;
        var speedBefore = z.Speed;
        var rngBefore = host.Rng.StateHash();
        var healthBefore = z.Health;
        _ = ActorSimulation.ApplyDamage(z, 1, DamageKind.Normal, host);
        Assert.Equal(0, z.ShieldHealth);
        Assert.Equal(0, z.ShieldType);
        Assert.Equal(ActorPhase.Attacking, z.Phase);
        Assert.False(z.LadderCarrying);
        Assert.False(z.LadderPlacing);
        Assert.Null(z.WalkOverride);
        Assert.Equal(0f, z.EatAnimTime);
        Assert.Equal(-1f, z.EatAnimLastTime);
        Assert.Equal(healthBefore, z.Health);
        Assert.Equal(speedBefore, z.Speed);
        Assert.Equal(rngBefore, host.Rng.StateHash());
    }

    [Fact]
    public void MowDown_ApplyBurn_PlayDeathAnim_DieWithLoot_ClearButteredCounter()
    {
        var host = new NullActorHost(0x10704u);
        var mowed = Spawn("Z_01", host, 0x10704);
        Assert.True(ActorSimulation.ApplyButter(mowed, host));
        Assert.Equal(400, mowed.ButteredCounter);
        _ = ActorSimulation.ApplyDamage(mowed, 1800, DamageKind.Mower, host);
        Assert.True(mowed.MowerSquashStarted);
        Assert.Equal(0, mowed.ButteredCounter);

        var ash = Spawn("Z_01", host, 0x10705);
        Assert.True(ActorSimulation.ApplyButter(ash, host));
        Assert.True(ash.ApplyBurn());
        Assert.True(ash.AshDeathStarted);
        Assert.Equal(0, ash.ButteredCounter);

        var death = Spawn("Z_01", host, 0x10706);
        Assert.True(ActorSimulation.ApplyButter(death, host));
        _ = ActorSimulation.ApplyDamage(death, 10000, DamageKind.Normal, host);
        Assert.True(death.DeathStarted);
        Assert.Equal(0, death.ButteredCounter);

        var removed = Spawn("Z_01", host, 0x10707);
        Assert.True(ActorSimulation.ApplyButter(removed, host));
        Assert.True(ActorSimulation.DieWithLoot(removed, host));
        Assert.True(removed.RemoveRequested);
        Assert.Equal(0, removed.ButteredCounter);
    }

    [Fact]
    public void LadderDamageAssets_AndFixedShieldDropParticleOrigin_AreSourceBacked()
    {
        var z22 = ActorCatalog.LoadEmbedded().Get("Z_22");
        var damage = Assert.IsType<DamageStateDefinition>(z22.DamageStates);
        Assert.Equal("Zombie_ladder_outerarm_upper", damage.ArmUpperTrack);
        Assert.Equal("IMAGE_REANIM_ZOMBIE_LADDER_OUTERARM_UPPER2", damage.ArmUpperImage);
        Assert.Equal("Zombie_outerarm_hand", damage.ArmTrack);
        Assert.Equal("reanim/Zombie_outerarm_hand.png", damage.ArmParticle!.Image);
        Assert.Equal("particles/ZombieLadderHead.png", damage.HeadParticle!.Image);
        var depleted = z22.ArmorAppearance!.Shield!.Depleted!;
        Assert.Equal(31f, depleted.ParticleActorOffsetX);
        Assert.Equal(80f, depleted.ParticleActorOffsetY);
        Assert.Equal(31f, z22.ArmorAppearance.Shield.Depleted!.ParticleActorOffsetX);
    }
}
