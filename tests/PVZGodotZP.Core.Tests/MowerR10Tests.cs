using System;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>r10: original MOWERED arm particleSpinAngle and Godot rotation convention.</summary>
public class MowerR10Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    [Fact]
    public void MoweredArm_SpinAngle90AppliedOnFirstUpdateOnly_GodotRotationIsOppositeAndClockwise()
    {
        var mower = Catalog.GetZombie(0).MowerSquash!;
        var arm = mower.ArmParticle!;
        var head = mower.HeadParticle!;
        // Decoded MoweredZombieArm.xml.compiled particleSpinAngle is constant -90;
        // head's track is default 0, and ordinary damage particles keep default 0 too.
        Assert.Equal(-90f, arm.SpinAngleDegrees, 4);
        Assert.Equal(0f, head.SpinAngleDegrees, 4);
        Assert.Equal(0f, Catalog.GetZombie(0).DamageStates!.ArmParticle!.SpinAngleDegrees, 4);

        var state = LimbParticleState.Spawn(arm, 100f, 200f, new Mt19937(7));
        Assert.Equal(0f, state.Spin, 5);
        state.Step(); // original SpawnParticle's immediate UpdateParticle
        var deg1 = state.Spin * 180f / MathF.PI;
        // -90 from particleSpinAngle + spinSpeed -1.8..-3.6 deg/tick at t=0.
        Assert.InRange(deg1, -93.7f, -91.8f);
        // Godot Node2D.Rotation is clockwise-positive, original mSpinPosition is opposite.
        Assert.Equal(-state.Spin, state.GodotRotation, 6);
        Assert.True(state.GodotRotation > MathF.PI * 0.5f, "arm lies sideways on its first rendered tick");

        state.Step();
        var deg2 = state.Spin * 180f / MathF.PI;
        Assert.InRange(deg2, -97.8f, -93.4f);
        Assert.True(deg2 > deg1 - 4.1f, "constant spinAngle contributes no second -90 delta");
    }

    [Fact]
    public void Head_NoSpinAngle_SpinAccumulatesOriginalSignAndGodotRotationIsNegated()
    {
        var head = Catalog.GetZombie(0).MowerSquash!.HeadParticle!;
        var state = LimbParticleState.Spawn(head, 50f, 80f, new Mt19937(9));
        state.Step();
        Assert.InRange(MathF.Abs(state.Spin) * 180f / MathF.PI, 0f, 7.21f);
        Assert.Equal(-state.Spin, state.GodotRotation, 6);
        var spinBefore = state.Spin;
        state.Step();
        Assert.NotEqual(spinBefore, state.Spin);
        Assert.Equal(-state.Spin, state.GodotRotation, 6);
    }
}