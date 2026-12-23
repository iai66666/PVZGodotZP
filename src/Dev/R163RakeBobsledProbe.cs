using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;

namespace PVZGodotZP.Dev;

/// <summary>
/// r163 Round9 R4-D1 reflection harness: calls the REAL private
/// LevelRuntime.FindRakeZombie(snapshots, rake) on a booted LevelScene runtime with:
///   * the Bobsled LEADER fields from BobsledComponent.OnSpawn (BobsledSlot=0, Sliding,
///     Phase=Walking, Body -50..275 — EffectedByDamage(Ground)=true): must be excluded;
///   * follower snapshot (SledRiding + flag): excluded;
///   * a normal zombie overlapping the same rake rect: still returned;
///   * a legacy snapshot lacking the new flag with the leader shape: would have been hit —
///     proves the harness catches the old bug.
/// It also writes real ActorInstance bobsled fields on a live actor and verifies that the
/// bridge's cached SnapshotActors carries IsBobsledTeamWithSled (and invalidates its cache
/// when only that state changes).
/// </summary>
public partial class R163RakeBobsledProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/r163-rake-bobsled";
    private uint _seed = 20261213u;
    private int _passed, _failed;

    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R163 PASS " : "R163 FAIL ") + name + (detail.Length > 0 ? " detail=" + detail : ""));
    }

    private async Task Frames(int n)
    {
        for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    public override void _Ready()
    {
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--out=", StringComparison.Ordinal)) _outDir = arg[6..];
            else if (arg.StartsWith("--seed=", StringComparison.Ordinal)) _seed = uint.Parse(arg[7..], CultureInfo.InvariantCulture);
        }
        _outDir = Path.GetFullPath(_outDir);
        _ = RunAsync();
    }

    private string WriteProfile(string name)
    {
        Directory.CreateDirectory(Path.Combine(_outDir, "profiles"));
        var path = Path.Combine(_outDir, "profiles", name + ".json");
        var data = GameDataLoader.LoadEmbedded();
        var list = data.Plants.Select(p => p.Id).Distinct().ToList();
        if (!list.Contains("SHOVEL")) list.Add("SHOVEL");
        File.WriteAllText(path, JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["Name"] = name, ["Language"] = "en", ["Level"] = 1, ["Unlocks"] = list,
            ["AdventureFinished"] = false, ["Purchases"] = 0,
        }));
        return path;
    }

    private async Task RunAsync()
    {
        LevelScene? scene = null;
        try
        {
            Directory.CreateDirectory(_outDir);
            Engine.TimeScale = 0.0; GetTree().Paused = false;
            OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r163_harness"));
            var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene missing");
            scene = packed.Instantiate<LevelScene>();
            typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(scene, "1-1");
            typeof(LevelScene).GetField("_seed", Flags)!.SetValue(scene, _seed);
            AddChild(scene); await Frames(3);
            var rt = (LevelRuntime)typeof(LevelScene).GetField("_runtime", Flags)!.GetValue(scene)!;
            var finder = typeof(LevelRuntime).GetMethod("FindRakeZombie", Flags)
                ?? throw new Exception("FindRakeZombie reflection missing");
            var rake = new ScaryPotterRakeState { Column = 7, Row = 2, Phase = ScaryPotterRakePhase.Attracting };

            // Leader shape from BobsledComponent.OnSpawn 47-84 / reviewer's harness.
            const float leaderX = 650f; // GridToPixelX(7)=600 + 50
            ActorSnapshot Leader(bool withSledFlag) => new(
                Handle: 7, ActorId: "Z_14", IsZombie: true, IsPlant: false, X: leaderX, Y: 280f,
                Row: 2, Health: 500, IsAlive: true, Phase: ActorPhase.Walking,
                BodyLeft: -50f, BodyWidth: 275f, IsBobsledTeamWithSled: withSledFlag);
            ActorSnapshot? Find(params ActorSnapshot[] snaps) =>
                (ActorSnapshot?)finder.Invoke(rt, new object[] { snaps, rake });

            var leader = Leader(true);
            Check("precondition: leader Phase=Walking, EffectedByDamage(Ground)=true, body -50..275 overlaps rake (the old bug shape)",
                leader.Phase == ActorPhase.Walking && leader.EffectedByDamage(DamageRangeFlags.Ground) &&
                ScaryPotterRakeRules.RakeRectOverlapsZombie(BoardGeometry.GridToPixelX(7), leader.X, leader.Body.Left, leader.Body.Width),
                $"flag={leader.IsBobsledTeamWithSled} phase={leader.Phase} body={leader.Body.Left}..{leader.Body.Left + leader.Body.Width}");
            var hitLeader = Find(leader);
            Check("real FindRakeZombie reflection: Bobsled leader with IsBobsledTeamWithSled=true is EXCLUDED (returns null)",
                hitLeader is null, $"result={hitLeader?.Handle.ToString() ?? "null"}");
            Check("harness sensitivity: same leader snapshot with flag missing/false WOULD be returned (old bug reproduced)",
                Find(Leader(false)) is { Handle: 7 }, "legacy shape without flag -> hit");
            var follower = new ActorSnapshot(
                Handle: 8, ActorId: "Z_14", IsZombie: true, IsPlant: false, X: leaderX + 30f, Y: 280f,
                Row: 2, Health: 500, IsAlive: true, Phase: ActorPhase.SledRiding,
                BodyLeft: -50f, BodyWidth: 275f, IsBobsledTeamWithSled: true);
            Check("follower with sled (SledRiding + flag) excluded", Find(follower) is null, $"result={Find(follower)?.Handle.ToString() ?? "null"}");
            var normal = new ActorSnapshot(
                Handle: 9, ActorId: "Z_01", IsZombie: true, IsPlant: false, X: 570f, Y: 280f,
                Row: 2, Health: 270, IsAlive: true, Phase: ActorPhase.Walking,
                BodyLeft: 36f, BodyWidth: 42f);
            var mixed = Find(leader, follower, normal);
            Check("mixed snapshot list: leader/follower skipped, following normal walking zombie still returned (handle9)",
                mixed is { Handle: 9 }, $"result={mixed?.Handle.ToString() ?? "null"}");
            // Sled gone: IsBobsledTeamWithSled false and normal walking body becomes eligible.
            var afterSled = new ActorSnapshot(
                Handle: 7, ActorId: "Z_14", IsZombie: true, IsPlant: false, X: 570f, Y: 280f,
                Row: 2, Health: 500, IsAlive: true, Phase: ActorPhase.Walking,
                BodyLeft: 36f, BodyWidth: 42f, IsBobsledTeamWithSled: false);
            Check("after sled gone (flag=false, normal walking body 36..42): eligible again", Find(afterSled) is { Handle: 7 },
                $"result={Find(afterSled)?.Handle.ToString() ?? "null"}");

            // Wiring of the snapshot field to the REAL live ActorInstance.IsBobsledTeamWithSled.
            var bridge = (ActorSceneBridge)rt.Bridge;
            var anySnap = bridge.SnapshotActors().FirstOrDefault(s => s.IsZombie && s.IsAlive);
            var state = anySnap.Handle != 0 ? bridge.TryGetActorState(anySnap.Handle) : null;
            Check("found a real live zombie actor state for snapshot wiring", state != null, $"handle={anySnap.Handle}");
            if (state != null)
            {
                var before = bridge.SnapshotActors().First(s => s.Handle == anySnap.Handle).IsBobsledTeamWithSled;
                state.BobsledSlot = 0;
                state.BobsledState = (int)BobsledPhase.Sliding;
                state.Phase = ActorPhase.Walking;
                state.SetBodySpanOverride(-50f, 275f);
                var afterSnap = bridge.SnapshotActors().First(s => s.Handle == anySnap.Handle);
                Check("bridge SnapshotActors fills ActorSnapshot.IsBobsledTeamWithSled from live state & invalidates cache on flag-only change",
                    !before && state.IsBobsledTeamWithSled && afterSnap.IsBobsledTeamWithSled &&
                    afterSnap.Phase == ActorPhase.Walking && afterSnap.BodyLeft == -50f && afterSnap.BodyWidth == 275f,
                    $"before={before} stateFlag={state.IsBobsledTeamWithSled} snapFlag={afterSnap.IsBobsledTeamWithSled} body={afterSnap.BodyLeft}/{afterSnap.BodyWidth}");
                var realRakeHit = Find(afterSnap);
                Check("real state snapshot (leader shape via SetBodySpanOverride/Sliding) is excluded by FindRakeZombie",
                    realRakeHit is null, $"result={realRakeHit?.Handle.ToString() ?? "null"}");
            }
        }
        catch (Exception ex)
        {
            Check("probe no exception", false, ex.ToString());
        }
        finally
        {
            try { scene?.QueueFree(); } catch { }
            GD.Print($"R163 RAKE BOBSLED SUMMARY pass={_passed} fail={_failed} seed={_seed}");
            await Frames(2);
            GetTree().Quit(_failed == 0 ? 0 : 1);
        }
    }
}
