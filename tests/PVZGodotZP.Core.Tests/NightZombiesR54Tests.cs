using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r54 generic night zombie mechanisms: newspaper shield → gasp → mad, dancer moonwalk →
/// four backups → dance rhythm, backup rise/leader coupling, football speed and armor data.
/// No custom host spawns actors by id; all behaviour comes from actors.json parameters.
/// </summary>
public class NightZombiesR54Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    [Fact]
    public void NightZombieData_IsImplementedAndCarriesOriginalStats()
    {
        var c = Catalog;
        var newspaper = c.Get("Z_06");
        Assert.Equal(ActorImplementationStatus.Implemented, newspaper.Status);
        Assert.Equal("Zombie_paper", newspaper.Reanim!.Body);
        Assert.Equal(0.23f, newspaper.SpeedMin, 3);
        Assert.Equal(0.37f, newspaper.SpeedMax, 3);
        Assert.Equal(0.89f, newspaper.Newspaper!.MadSpeedMin, 3);
        Assert.Equal(0.91f, newspaper.Newspaper.MadSpeedMax, 3);
        Assert.Equal(163, newspaper.Newspaper.GaspTicks);
        Assert.Equal("anim_gasp", newspaper.Newspaper.GaspAnimation);
        Assert.Equal("anim_head1", newspaper.Newspaper.MadHeadTrack);
        Assert.Equal("IMAGE_REANIM_ZOMBIE_PAPER_MADHEAD", newspaper.Newspaper.MadHeadImageSymbol);
        Assert.NotNull(newspaper.FindComponent("newspaper"));
        Assert.Equal(new[] { "Zombie_paper_paper" }, newspaper.ArmorAppearance!.Shield!.Depleted!.HideTracks);
        Assert.Equal(2, newspaper.ArmorAppearance.Shield.Stages.Count);
        Assert.Equal(1, newspaper.ArmorAppearance.Shield.DamageIndexFor(99, 150));
        Assert.Equal(2, newspaper.ArmorAppearance.Shield.DamageIndexFor(49, 150));

        var door = c.Get("Z_07");
        Assert.Equal(1100, door.FindComponent("armor")!.GetInt("shieldHealth", 0));
        Assert.Equal(1, door.FindComponent("armor")!.GetInt("shieldType", 0));
        Assert.Equal("anim_screendoor", door.ArmorAppearance!.Shield!.Track);
        Assert.Equal("reanim/Zombie_screendoor2.png", door.ArmorAppearance.Shield.Stages[0].ImageFile);
        Assert.Equal("reanim/Zombie_screendoor3.png", door.ArmorAppearance.Shield.Stages[1].ImageFile);
        Assert.Contains("anim_innerarm1", door.Reanim!.HiddenTracks);
        Assert.Contains("Zombie_outerarm_lower", door.Reanim.HiddenTracks);
        Assert.Equal(1, door.ArmorAppearance.Shield.DamageIndexFor(732, 1100));
        Assert.Equal(2, door.ArmorAppearance.Shield.DamageIndexFor(365, 1100));
        Assert.Equal(40, door.ArmorAppearance.Shield.Depleted!.Particle!.DurationTicks);
        Assert.Equal(30f, door.ArmorAppearance.Shield.Depleted.Particle.GroundOffsetY, 3);

        var football = c.Get("Z_08");
        Assert.Equal(ActorImplementationStatus.Implemented, football.Status);
        Assert.Equal("Zombie_football", football.Reanim!.Body);
        Assert.Equal(0.67f, football.Speed, 3);
        Assert.Equal(0.66f, football.SpeedMin, 3);
        Assert.Equal(0.68f, football.SpeedMax, 3);
        var walker = football.FindComponent("walker")!;
        Assert.Equal(0.66f, walker.GetFloat("speedMin", 0), 3);
        Assert.Equal(0.68f, walker.GetFloat("speedMax", 0), 3);
        Assert.Equal(1400, football.FindComponent("armor")!.GetInt("helmetHealth", 0));
        Assert.Equal(3, football.FindComponent("armor")!.GetInt("helmetType", 0));
        Assert.Equal("zombie_football_helmet", football.ArmorAppearance!.Helmet!.Track);
        Assert.Equal(1, football.ArmorAppearance.Helmet.DamageIndexFor(932, 1400));
        Assert.Equal(2, football.ArmorAppearance.Helmet.DamageIndexFor(465, 1400));
        Assert.Equal("reanim/Zombie_football_helmet2.png", football.ArmorAppearance.Helmet.Stages[0].ImageFile);
        Assert.Equal("reanim/Zombie_football_helmet3.png", football.ArmorAppearance.Helmet.Stages[1].ImageFile);
        Assert.Equal("Zombie_football_helmet3.png", football.ArmorAppearance.Helmet.Depleted!.Particle!.Image.Split('/').Last());

        var dancer = c.Get("Z_09");
        Assert.Equal(ActorImplementationStatus.Implemented, dancer.Status);
        Assert.Equal("Zombie_Jackson", dancer.Reanim!.Body); // EN naming: lead has moonwalk/point
        Assert.Equal(500, dancer.Health);
        Assert.Equal(0.45f, dancer.SpeedMin, 3);
        Assert.Equal(0.45f, dancer.SpeedMax, 3);
        Assert.Equal(0.9f, dancer.Reanim.ScaleX, 3); // r94 product override; original mScaleZombie=.8 retained in evidence/report
        Assert.Equal(21, dancer.Walk!.FrameCount);
        Assert.Equal(0.8f, dancer.Walk.PixelsPerUnit, 3); // movement scale remains original .8 (not visual override)
        var ds = dancer.Dancer!;
        Assert.Equal(300, ds.DelayMinTicks);
        Assert.Equal(12, ds.DelayJitterTicks);
        Assert.Equal("anim_moonwalk", ds.IntroWalk!.Animation);
        Assert.Equal(27, ds.IntroWalk.FrameCount);
        Assert.Equal(24f, ds.IntroWalk.FixedRateFps, 3);
        Assert.Equal("anim_point", ds.SnapAnimation);
        Assert.Equal(42, ds.SnapTicks);
        Assert.Equal(200, ds.HoldTicks);
        Assert.Equal("Z_10", ds.SummonActorId);
        Assert.Equal(4, ds.FollowerSlots.Count);
        Assert.Equal(new[] { -1, 1, 0, 0 }, ds.FollowerSlots.Select(s => s.RowOffset).ToArray());
        Assert.Equal(new[] { 0f, 0f, -100f, 100f }, ds.FollowerSlots.Select(s => s.XOffset).ToArray());
        Assert.Equal(20, ds.DanceFrameTicks);
        Assert.Equal(23, ds.DanceFrameCount);
        Assert.Equal(11, ds.DanceWalkLastFrame);

        var backup = c.Get("Z_10");
        Assert.Equal(ActorImplementationStatus.Implemented, backup.Status);
        Assert.Equal("Zombie_dancer", backup.Reanim!.Body); // EN backup uses Zombie_dancer.reanim
        Assert.Equal(270, backup.Health);
        Assert.Equal(0.45f, backup.SpeedMin, 3);
        Assert.Equal(0.45f, backup.SpeedMax, 3);
        Assert.Equal(21, backup.Walk!.FrameCount);
        Assert.Equal(150, backup.BackupDancer!.RiseTicks);
        Assert.Equal(-200f, backup.BackupDancer.RiseStartAltitude, 3);
        Assert.Equal(0.45f, backup.BackupDancer.MoveSpeed, 3);
    }

    [Fact]
    public void Football_SpeedRollsInOriginalRange_AndMovesAtThatRate()
    {
        var c = Catalog;
        var def = c.Get("Z_08");
        for (uint seed = 1; seed <= 24; seed++)
        {
            var host = new NullActorHost(seed);
            var actor = ActorSimulation.Spawn(c, def, seed, 600f, 280f, 2, 0, true, host);
            Assert.InRange(actor.Speed, 0.66f, 0.68f);
            var x0 = actor.X;
            for (var i = 0; i < 120; i++) { host.Advance(); ActorSimulation.Step(actor, host); }
            Assert.True(actor.X < x0 - 20f, $"seed {seed}: x {x0}->{actor.X}");
        }
    }

    [Fact]
    public void Newspaper_ShieldBreak_Gasp163Ticks_ThenMadSpeedAndCue()
    {
        var c = Catalog;
        var def = c.Get("Z_06");
        var host = new NullActorHost(77u);
        var actor = ActorSimulation.Spawn(c, def, 9001, 620f, 280f, 2, 0, true, host);
        Assert.Equal(NightZombieRulesTest.NewspaperReading(), actor.State);
        Assert.Equal((150, 270, 2), (actor.ShieldHealth, actor.Health, actor.ShieldType));
        // Partial hits play no shield cue for newspaper (silent shield class 2).
        Assert.False(ActorSimulation.ApplyDamage(actor, 20, DamageKind.Normal, host));
        Assert.Empty(host.Cues);
        // The breaking hit plays FOLEY_NEWSPAPER_RIP in DropShield.
        Assert.False(ActorSimulation.ApplyDamage(actor, 130, DamageKind.Normal, host));
        Assert.Equal((0, 270, 0), (actor.ShieldHealth, actor.Health, actor.ShieldType));
        Assert.Equal(new[] { "newspaper_rip" }, host.Cues.ToArray());
        Assert.Equal(NightZombieRulesTest.NewspaperReading(), actor.State);

        host.Advance();
        ActorSimulation.Step(actor, host);
        Assert.Equal(NightZombieRulesTest.NewspaperMaddending(), actor.State);
        Assert.Equal(163, actor.StateTimer);
        Assert.True(actor.WalkBlocked);
        var xGasp = actor.X;
        var ticksInGasp = 0;
        while (actor.State == NightZombieRulesTest.NewspaperMaddending() && ticksInGasp < 500)
        {
            host.Advance();
            ActorSimulation.Step(actor, host);
            ticksInGasp++;
            if (actor.State == NightZombieRulesTest.NewspaperMaddending())
                Assert.Equal(xGasp, actor.X, 3); // held still during the entire gasp
        }
        Assert.Equal(163, ticksInGasp); // first entry tick already set the countdown; then 162 decrements + transition
        Assert.Equal(NightZombieRulesTest.NewspaperMad(), actor.State);
        // On the MAD transition tick StartWalkAnim has already run before UpdateZombiePosition,
        // so the mad walker moves in that same tick.
        Assert.True(actor.X < xGasp, $"mad transition tick should move: {xGasp}->{actor.X}");

        Assert.InRange(actor.Speed, 0.89f, 0.91f);
        Assert.Equal(0.89f, actor.WalkSpeedMinOverride!.Value, 3);
        Assert.Equal(0.91f, actor.WalkSpeedMaxOverride!.Value, 3);
        Assert.False(actor.WalkBlocked);
        Assert.True(actor.WalkVariantRollDisabled);
        Assert.Equal("anim_walk", actor.WalkAnimation);
        Assert.Contains("newspaper_rarrgh", host.Cues); // CountZombiesOnScreen=1 <= 10
        var xMad = actor.X;
        for (var i = 0; i < 30; i++) { host.Advance(); ActorSimulation.Step(actor, host); }
        Assert.True(actor.X < xMad - 15f, $"mad move: {xMad}->{actor.X}");
        Assert.InRange(actor.Speed, 0.89f, 0.91f);
    }

    [Fact]
    public void Newspaper_RipCue_RespectsDoesntLeaveBodyFlag()
    {
        var c = Catalog;
        var def = c.Get("Z_06");
        var host = new NullActorHost(78u);
        var actor = ActorSimulation.Spawn(c, def, 9002, 620f, 280f, 2, 0, true, host);
        ActorSimulation.ApplyDamage(actor, 150, DamageKind.Normal, host, DamageFlags.DoesntLeaveBody);
        Assert.Equal((0, 270), (actor.ShieldHealth, actor.Health));
        Assert.Empty(host.Cues);
    }

    [Fact]
    public void Dancer_Moonwalks300PlusRand12_ThenSnaps_SummonsFour_CorrectSlots_ThenDances()
    {
        var c = Catalog;
        var host = new NightTestHost(c, seed: 0x54A11CEu);
        var def = c.Get("Z_09");
        var dancer = host.SpawnMain(def, 1, 600f, 2);
        Assert.Equal(500, dancer.Health);
        Assert.Equal(DancerComponent.StateDancingIn, dancer.State);
        Assert.InRange(dancer.StateTimer, 300, 311); // 300 + Rand(12)
        Assert.Equal(0.5f, dancer.Speed, 3);
        Assert.Equal(4, dancer.FollowerHandles.Length);
        Assert.Equal("anim_moonwalk", dancer.WalkOverride!.Animation);
        Assert.Equal("anim_moonwalk", dancer.WalkAnimation);
        Assert.Equal(24f, dancer.WalkRateFps, 3);
        Assert.False(dancer.Variant);
        Assert.Equal(0, host.Actors.Count(a => a.Value != dancer)); // no backup before summon

        var x0 = dancer.X;
        var ticksToSnap = 0;
        while (dancer.State == DancerComponent.StateDancingIn && ticksToSnap < 1000)
        {
            host.Step();
            ticksToSnap++;
            if (ticksToSnap == 40)
            {
                Assert.True(dancer.X < x0 - 10f, $"moonwalk should move left at its fixed 24fps ground rate: {x0}->{dancer.X}");
                Assert.Equal(0.5f, dancer.Speed, 3); // mVelX preserved; gait rate comes from fixedRateFps
            }
        }
        Assert.InRange(ticksToSnap, 300, 311);
        Assert.Equal(DancerComponent.StateSnapping, dancer.State);
        Assert.Equal(dancer.Definition.Dancer!.SnapTicks, dancer.StateTimer);
        Assert.Equal(0.45f, dancer.Speed, 3);
        Assert.Null(dancer.WalkOverride);
        Assert.True(dancer.WalkBlocked);
        var xSnap = dancer.X;

        var snapTicks = 0;
        while (dancer.State == DancerComponent.StateSnapping && snapTicks < 100)
        {
            host.Step();
            snapTicks++;
        }
        Assert.Equal(42, snapTicks);
        Assert.Equal(dancer.Definition.Dancer.SnapTicks, snapTicks);
        Assert.Equal(DancerComponent.StateHold, dancer.State);
        Assert.Equal(200, dancer.StateTimer);
        Assert.Equal(xSnap, dancer.X, 3); // no walking while snapping
        Assert.Equal(5, host.Actors.Count); // dancer + 4 backups

        var backups = dancer.FollowerHandles.Select(h => Assert.IsType<ActorInstance>(host.FindActor(h))).ToList();
        Assert.Equal(4, backups.Count);
        Assert.All(backups, b =>
        {
            Assert.Equal("Z_10", b.ActorId.Value);
            Assert.Equal(dancer.Handle, b.RelatedLeaderHandle);
            Assert.Equal(BackupDancerComponent.StateRising, b.State);
            Assert.Equal(150, b.StateTimer);
            Assert.Equal(-200f, b.Altitude, 3);
            Assert.Equal(0.45f, b.Speed, 3);
            Assert.False(b.Variant);
            Assert.False(b.Definition.BackupDancer is null);
        });
        var xs = (float)MathF.Truncate(dancer.X);
        var expectedRows = new[] { dancer.Row - 1, dancer.Row + 1, dancer.Row, dancer.Row };
        var expectedX = new[] { xs, xs, xs - 100f, xs + 100f };
        for (var i = 0; i < 4; i++)
        {
            Assert.Equal(expectedRows[i], backups[i].Row);
            Assert.Equal(expectedX[i], backups[i].X, 3);
            Assert.Equal(i, backups[i].SummonSlot);
            Assert.Equal((int)expectedRows[i], host.SummonLog[i].Row);
            Assert.Equal(expectedX[i], host.SummonLog[i].X, 3);
            Assert.Equal(dancer.Handle, host.SummonLog[i].LeaderHandle);
        }

        // Backup rising: altitude interpolates -200→0 over 150 phase ticks, held still.
        var backup = backups[0];
        host.Step();
        Assert.Equal(149, backup.StateTimer);
        Assert.Equal(-200f * 149f / 150f, backup.Altitude, 3);
        Assert.Equal(BackupDancerComponent.StateRising, backup.State);
        Assert.Equal(dancer.X, dancer.X, 3);

        // Run 149 more steps: backup reaches altitude 0 and enters dancing-left.
        for (var i = 0; i < 149; i++) host.Step();
        Assert.Equal(BackupDancerComponent.StateDancingLeft, backup.State);
        Assert.Equal(0f, backup.Altitude, 4);
        // Dancer is holding (200 ticks from its snap); backups have finished rising 150 ticks later.
        Assert.Equal(DancerComponent.StateHold, dancer.State);
        Assert.Equal(50, dancer.StateTimer);
        // Host tick at this point should be in the global walk phase (tick % 460 < 240).
        Assert.True(NightTestHost.Frame(host.Tick) <= 11);

        // Next 60 steps: the backup walks during global frames <=11; dancer's 200-tick hold ends
        // after 50 of these steps and he joins the same global rhythm.
        var bx = backup.X;
        for (var i = 0; i < 60; i++) host.Step();
        Assert.Equal(DancerComponent.StateDancingLeft, dancer.State);
        Assert.True(backup.X < bx - 10f, $"backup should walk after rising at global walk phase: {bx}->{backup.X}");
        Assert.False(backup.WalkBlocked);

        // Advance to global frame 12 (raise): both stand still.
        while (NightTestHost.Frame(host.Tick) != 12) host.Step();
        host.Step(); // frame 12 tick already processed? step once inside frame 12: PreTick sets blocked
        var dx = dancer.X;
        var bx2 = backup.X;
        for (var i = 0; i < 30; i++) host.Step();
        Assert.True(dancer.WalkBlocked);
        Assert.True(backup.WalkBlocked);
        Assert.Equal(dx, dancer.X, 3);
        Assert.Equal(bx2, backup.X, 3);
        Assert.True(NightTestHost.Frame(host.Tick) >= 12);
    }

    [Fact]
    public void Dancer_OnTopRow_SkipsOutOfBoundsNeighbour_StillSummonsThree()
    {
        var c = Catalog;
        var host = new NightTestHost(c, seed: 123u);
        var dancer = host.SpawnMain(c.Get("Z_09"), 1, 500f, 0);
        for (var i = 0; i < 400 && host.Actors.Count < 4; i++) host.Step();
        Assert.Equal(4, host.Actors.Count); // dancer + 3
        Assert.Equal(0, dancer.FollowerHandles[0]);
        Assert.NotEqual(0, dancer.FollowerHandles[1]);
        Assert.NotEqual(0, dancer.FollowerHandles[2]);
        Assert.NotEqual(0, dancer.FollowerHandles[3]);
        Assert.DoesNotContain(host.SummonLog, s => s.Row < 0 || s.Row >= host.RowCount);
        var backups = dancer.FollowerHandles.Skip(1).Select(h => host.FindActor(h)!).ToList();
        Assert.Equal(3, backups.Count);
        Assert.All(backups, b => Assert.Equal(0.45f, b.Speed, 3));
    }

    [Fact]
    public void Backup_WalkDirectionAndSpeedFollowGlobalDanceFrames()
    {
        var c = Catalog;
        // Ready-made backup rise uses relation fields passed before component OnSpawn.
        var host = new NightTestHost(c, seed: 99u);
        var leader = host.SpawnMain(c.Get("Z_01"), 1, 500f, 2);
        var backup = ActorSimulation.Spawn(c, c.Get("Z_10"), 77, 420f, host.GetRowY(2), 2, 0, true, host,
            isPreview: false, rollInitializeSpawnX: false, isFlagWave: false, previewPosition: null,
            relatedLeaderHandle: leader.Handle, summonSlot: 3);
        host.Add(backup);
        Assert.Equal(BackupDancerComponent.StateRising, backup.State);
        Assert.Equal(150, backup.StateTimer);
        Assert.Equal(-200f, backup.Altitude, 3);
        Assert.Equal(0.45f, backup.Speed, 3);
        for (var i = 0; i < 150; i++) host.Step();
        Assert.Equal(BackupDancerComponent.StateDancingLeft, backup.State);
        Assert.Equal(0f, backup.Altitude, 4);
        // host tick currently 150: global frame 7 (walk). Next 30 ticks should move left by ~.45*30.
        var x = backup.X;
        for (var i = 0; i < 30; i++) host.Step();
        Assert.True(backup.X < x - 5f, $"{x}->{backup.X}");
        // host tick 180 → 180%460/20=9 walk. Advance to frame12 (240).
        while (host.Tick < 240) host.Step();
        Assert.True(backup.WalkBlocked);
        var held = backup.X;
        for (var i = 0; i < 100; i++) host.Step();
        Assert.Equal(held, backup.X, 3);
    }

    [Fact]
    public void Dancer_TroupeStopsWhileAnyFollowerIsImmobilized()
    {
        var c = Catalog;
        var host = new NightTestHost(c, seed: 333u);
        var dancer = host.SpawnMain(c.Get("Z_09"), 1, 600f, 2);
        for (var i = 0; i < 560 && host.Actors.Count < 5; i++) host.Step();
        var backups = dancer.FollowerHandles.Select(h => host.FindActor(h)!).ToList();
        Assert.Equal(4, backups.Count);
        // Leave the 200-tick HOLD, then wait for a global walk frame (frames 0..11) of the 460-tick cycle.
        var guard = 0;
        while (dancer.State != DancerComponent.StateDancingLeft && guard++ < 500) host.Step();
        while (NightTestHost.Frame(host.Tick) > 11 && guard++ < 1000) host.Step();
        Assert.Equal(DancerComponent.StateDancingLeft, dancer.State);
        Assert.False(dancer.WalkBlocked);
        // Freeze one follower with Ice-shroom's shared countdown: whole troupe must stop walking.
        backups[1].IceTrapTicks = 20;
        host.Step();
        Assert.True(dancer.WalkBlocked);
        Assert.True(backups[1].Frozen); // the frozen follower itself is stopped by the shared IceTrap gate
        Assert.All(backups.Where((b, i) => i != 1), b => Assert.True(b.WalkBlocked));
        var heldX = backups[0].X;
        for (var i = 0; i < 10; i++) host.Step();
        Assert.Equal(heldX, backups[0].X, 3);
        // Thaw the follower: the others walk again on the next global walk frame.
        backups[1].IceTrapTicks = 0;
        host.Step();
        if (NightTestHost.Frame(host.Tick) <= 11)
            Assert.False(dancer.WalkBlocked);
    }

    [Fact]
    public void Dancer_MindControlled_ReleasesFollowers_AndBackupDetachesOnCharm()
    {
        var c = Catalog;
        var host = new NightTestHost(c, seed: 222u);
        var dancer = host.SpawnMain(c.Get("Z_09"), 1, 500f, 2);
        for (var i = 0; i < 400 && host.Actors.Count < 5; i++) host.Step();
        var backups = dancer.FollowerHandles.Select(h => host.FindActor(h)!).ToList();
        Assert.Equal(4, backups.Count);
        // Charm via the shared runtime method (night-plants-b) releases all backup leader refs.
        ActorSimulation.StartMindControlled(dancer, host);
        Assert.True(dancer.MindControlled);
        host.Step(); // PreTick releases the followers on the next board tick (no static registry).
        Assert.All(backups, b => Assert.Equal(0, b.RelatedLeaderHandle));
        Assert.All(backups, b => Assert.Equal(-1, b.SummonSlot));
        // Backup charmed separately detaches itself too.
        var backup = backups[0];
        ActorSimulation.StartMindControlled(backup, host);
        Assert.True(backup.MindControlled);
        Assert.Equal(0, backup.RelatedLeaderHandle);
        host.Step();
        Assert.False(backup.WalkBlocked);
    }
}

internal static class NightZombieRulesTest
{
    public static int NewspaperReading() => NewspaperComponent.StateReading;
    public static int NewspaperMaddending() => NewspaperComponent.StateMaddending;
    public static int NewspaperMad() => NewspaperComponent.StateMad;
}

internal sealed class NightTestHost : IActorHost
{
    private readonly ActorCatalog _catalog;
    private int _nextHandle = 1000;
    public NightTestHost(ActorCatalog catalog, uint seed) { _catalog = catalog; Rng = new Mt19937(seed); }
    public int Tick { get; private set; }
    public bool IsNight => true;
    public Mt19937 Rng { get; }
    public int RowCount => 5;
    public Dictionary<long, ActorInstance> Actors { get; } = new();
    public List<(long LeaderHandle, int Row, float X, int Slot)> SummonLog { get; } = new();
    public List<(long LeaderHandle, long BackupHandle, int Row, float X)> BackupSummonCallbacks { get; } = new();
    public Func<long, int, bool>? RejectSummon { get; set; }
    public List<string> Cues { get; } = new();
    public List<ActorEvent> Events { get; } = new();
    public float GetRowY(int row) => 80f + row * 100f;
    public static int Frame(int tick) => ((tick % 460) + 460) % 460 / 20;
    public ActorInstance SpawnMain(ActorDefinition def, long handle, float x, int row)
    {
        var a = ActorSimulation.Spawn(_catalog, def, handle, x, GetRowY(row), row, 0, true, this);
        Actors[handle] = a;
        return a;
    }
    public void Add(ActorInstance a) => Actors[a.Handle] = a;
    public void Step()
    {
        Tick++;
        foreach (var a in Actors.Values.ToArray())
        {
            if (!a.RemoveRequested)
                ActorSimulation.Step(a, this);
        }
    }
    public int ZombiesOnScreenCount => Actors.Values.Count(a => a.IsZombie && a.IsAlive && !a.HeadDropped && !a.MindControlled);
    public IReadOnlyList<ActorInstance> ZombieInstances => Actors.Values.Where(a => a.IsZombie && !a.IsPreview).ToList();
    public ActorInstance? FindActor(long handle) => Actors.TryGetValue(handle, out var a) && a.IsAlive ? a : null;
    public long SpawnSummonedZombie(ActorInstance leader, string actorId, int row, float x, int slot)
    {
        if (row < 0 || row >= RowCount) return 0;
        if (RejectSummon?.Invoke(leader.Handle, slot) == true) return 0;
        if (!_catalog.TryGetByLegacyId(actorId.Replace("Z_10", "BACKUP_DANCER"), out var def)) return 0;
        var handle = _nextHandle++;
        var a = ActorSimulation.Spawn(_catalog, def, handle, x, GetRowY(row), row, 0, true, this,
            isPreview: false, rollInitializeSpawnX: true, isFlagWave: false, previewPosition: null,
            relatedLeaderHandle: leader.Handle, summonSlot: slot);
        a.X = x;
        a.Y = GetRowY(row);
        Actors[handle] = a;
        SummonLog.Add((leader.Handle, row, x, slot));
        return handle;
    }
    public void BackupDancerSummoned(ActorInstance leader, ActorInstance backup) =>
        BackupSummonCallbacks.Add((leader.Handle, backup.Handle, backup.Row, backup.X));
    public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
    public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
    public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction) { }
    public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind)
    {
        if (Actors.TryGetValue(target.Handle, out var victim))
            ActorSimulation.ApplyDamage(victim, damage, kind, this);
    }
    public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }
    public void SunRequest(ActorInstance source, int value, float x, float y) { }
    public void ChompRequest(ActorInstance source, ActorTarget target) { }
    public void ReportActorEvent(in ActorEvent evt) => Events.Add(evt);
    public void PlayCue(string cue) => Cues.Add(cue);
}
