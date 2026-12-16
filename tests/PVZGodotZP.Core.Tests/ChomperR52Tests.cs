using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r52 Chomper target selection: local 1.0.0.1051 Plant::UpdateChomper 0x461320 calls
/// Plant::FindTargetZombie 0x4675c0 with GetPlantAttackRect 0x467f90 seed6
/// Rect(mX+80,mY,40,mHeight) against Zombie::GetZombieRect 0x5320b0 [zX+36,zX+78].
/// aExtraRange is 60 while the zombie IsEating or plant state is 0xA, else 0.
/// </summary>
public class ChomperR52Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    [Fact]
    public void MeleeConsume_Data_UsesOriginalAttackRectAndExtraRanges()
    {
        var chomper = Catalog.Plants.Single(p => p.Id == "P_07");
        var c = chomper.FindComponent("meleeConsume")!;
        Assert.Equal(80f, c.GetFloat("attackOffsetX", -1f), 3);
        Assert.Equal(40f, c.GetFloat("attackWidth", -1f), 3);
        Assert.Equal(60f, c.GetFloat("bitingExtraRange", -1f), 3);
        Assert.Equal(60f, c.GetFloat("eatingExtraRange", -1f), 3);
        Assert.Equal(-21f, chomper.Shadow!.OffsetX, 3);
        Assert.Equal(57f, chomper.Shadow.OffsetY, 3); // r60: raw source parameter (-21,57) relative to original mY=rowY (height 0)
    }

    [Fact]
    public void AttackRectOverlap_MatchesOriginalReadyAndEatingBitingBoundaries()
    {
        // Chomper at mX=120 (col1): attack rect [200,240]. Zombie body = [zX+36,zX+78].
        const float left = 200f;
        const float right = 240f;
        // READY, non-eating zombie: overlap >= 0 -> zX in [122,204] = mX+2 .. mX+84.
        Assert.False(MeleeTargetRules.IsInRange(left, right, 121.99f, 0f));
        Assert.True(MeleeTargetRules.IsInRange(left, right, 122f, 0f));
        Assert.True(MeleeTargetRules.IsInRange(left, right, 204f, 0f));
        Assert.False(MeleeTargetRules.IsInRange(left, right, 204.01f, 0f));
        // Extra range 60 (zombie eating or Chomper state 0xA): overlap >= -60
        // -> zX in [62,264] = mX-58 .. mX+144.
        Assert.False(MeleeTargetRules.IsInRange(left, right, 61.99f, 60f));
        Assert.True(MeleeTargetRules.IsInRange(left, right, 62f, 60f));
        Assert.True(MeleeTargetRules.IsInRange(left, right, 264f, 60f));
        Assert.False(MeleeTargetRules.IsInRange(left, right, 264.01f, 60f));
        // A top-row zombie or a zombie in another row is rejected by row filtering in the host;
        // geometry alone is row-independent.
        Assert.Equal(-60f, MeleeTargetRules.HorizontalOverlap(left, right, 264f), 3);
    }

    [Fact]
    public void EatingZombieStoppedByAdjacentWallNut_IsReachableOnlyWithEatingExtraRange()
    {
        // Chomper col1 mX=120; Wall-nut col2 mX=200. A Z_01 that reaches its original eating
        // stop [nut.X-20 .. nut.X+60] sits near X=255 (mX+135): the old forward window
        // [mX, mX+100] can never see it. Original overlap is -51, valid only because
        // mIsEating widens aExtraRange to 60.
        const float chomperX = 120f;
        const float zombieX = 255f;
        Assert.True(zombieX - chomperX > 100f); // reproduces the old rangeX=100 blind spot
        const float left = chomperX + 80f;
        const float right = left + 40f;
        Assert.Equal(-51f, MeleeTargetRules.HorizontalOverlap(left, right, zombieX), 3);
        Assert.False(MeleeTargetRules.IsInRange(left, right, zombieX, 0f)); // walking/passive target outside
        Assert.True(MeleeTargetRules.IsInRange(left, right, zombieX, 60f)); // eating target inside aExtraRange=60
        // 9 px of original upper slack: zX max = attackRight + extra - 36 = 264 = mX+144.
        Assert.True(MeleeTargetRules.IsInRange(left, right, 260f, 60f)); // nut.X+60, latest possible stop
        Assert.False(MeleeTargetRules.IsInRange(left, right, 265f, 60f));
    }

    [Fact]
    public void Chomper_QueriesAttackRectAndBitingExtraRange_AcquiresZombieBeyondOld100Window()
    {
        var host = new RecordingHost { HasTarget = true, TargetHandle = 901, TargetX = 255f };
        var chomper = ActorSimulation.Spawn(Catalog, Catalog.Get("P_07"), 900, 120f, 277f, 2, 1, true, host);
        host.Tick = 1;
        ActorSimulation.Step(chomper, host);
        var acquire = Assert.Single(host.Queries);
        Assert.Equal(200f, acquire.Left, 3);
        Assert.Equal(240f, acquire.Right, 3);
        Assert.Equal(0f, acquire.ExtraRange, 3);
        Assert.Equal(60f, acquire.EatingExtraRange, 3);
        Assert.Equal(MeleeConsumeComponent.StateBiting, chomper.State);
        Assert.Equal(70, chomper.StateTimer);
        Assert.Equal(901, chomper.TargetHandle);
        for (var i = 0; i < 69; i++) { host.Tick++; ActorSimulation.Step(chomper, host); }
        Assert.Single(host.Queries);
        Assert.Empty(host.Chomps);
        host.Tick++;
        ActorSimulation.Step(chomper, host); // countdown 0: re-query in state 0xA
        Assert.Equal(2, host.Queries.Count);
        var commit = host.Queries[1];
        Assert.Equal(200f, commit.Left, 3);
        Assert.Equal(240f, commit.Right, 3);
        Assert.Equal(60f, commit.ExtraRange, 3); // mState == STATE_CHOMPER_BITING
        Assert.Equal(60f, commit.EatingExtraRange, 3);
        var chomp = Assert.Single(host.Chomps);
        Assert.Equal(901, chomp.TargetHandle);
        Assert.Equal(MeleeConsumeComponent.StateBiting, chomper.State);
        Assert.Equal(35, chomper.StateTimer);
    }

    private sealed class RecordingHost : IActorHost
    {
        public bool HasTarget { get; set; }
        public long TargetHandle { get; set; }
        public float TargetX { get; set; }
        public int Tick { get; set; }
        public bool IsNight => false;
        public Mt19937 Rng { get; } = new(52);
        public readonly record struct Query(float Left, float Right, float ExtraRange, float EatingExtraRange);
        public List<Query> Queries { get; } = new();
        public List<ChompRequest> Chomps { get; } = new();
        public List<string> Cues { get; } = new();
        public float GetRowY(int row) => 240f;
        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public bool TryGetZombieTargetInAttackRect(ActorInstance actor, float attackLeft, float attackRight,
            float extraRange, float eatingExtraRange, out ActorTarget target)
        {
            Queries.Add(new Query(attackLeft, attackRight, extraRange, eatingExtraRange));
            if (!HasTarget) { target = default; return false; }
            target = new ActorTarget(TargetHandle, new ActorId("Z_01"), TargetX, 240f, 2, 270, null);
            return true;
        }
        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction) { }
        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind) { }
        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }
        public void SunRequest(ActorInstance source, int value, float x, float y) { }
        public void ChompRequest(ActorInstance source, ActorTarget target) =>
            Chomps.Add(new ChompRequest(source.Handle, target.Handle, source.X, source.Y, source.Row));
        public void ReportActorEvent(in ActorEvent evt) { }
        public void PlayCue(string cue) => Cues.Add(cue);
    }
}
