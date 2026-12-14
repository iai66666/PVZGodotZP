using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;

namespace PVZGodotZP.Dev;

/// <summary>
/// End-to-end mower squash probe: loads the real LevelScene, spawns a Z_01 at x=70 row 2 (the
/// --demo=mower hook), steps the 100 Hz runtime manually along an ActorFrameClock for the given
/// render FPS, and screenshots the real battle view at fixed squash cursor ticks.
/// Run: godot --path . res://src/Dev/ZombieMowerBattleProbe.tscn -- --level=1-1 --start-phase=battle
///      --seed=12345 --mute --probe-fps=60 --probe-dir=work/r6/battle
/// </summary>
public partial class ZombieMowerBattleProbe : Node
{
    private LevelScene? _level;
    private LevelRuntime? _runtime;
    private readonly List<Control> _labels = new();

    public override async void _Ready()
    {
        var fps = 60;
        var outDir = System.IO.Path.GetFullPath(System.IO.Path.Combine(ProjectSettings.GlobalizePath("res://"), "work", "r6", "battle"));
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--probe-fps=", StringComparison.OrdinalIgnoreCase))
                int.TryParse(arg[12..], out fps);
            if (arg.StartsWith("--probe-dir=", StringComparison.OrdinalIgnoreCase))
                outDir = System.IO.Path.GetFullPath(arg[12..]);
        }
        Directory.CreateDirectory(outDir);
        var scene = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn");
        _level = scene.Instantiate<LevelScene>();
        Engine.TimeScale = 0.0;
        AddChild(_level);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        _runtime = typeof(LevelScene).GetField("_runtime", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(_level) as LevelRuntime;
        if (_runtime is null)
        {
            GD.PrintErr("R6 BATTLE PROBE FAIL: no runtime");
            GetTree().Quit(1);
            return;
        }

        var guard = 0;
        while (_runtime.Phase != LevelPhase.Battle && guard++ < 4000)
        {
            _runtime.Step();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        GD.Print($"R6 BATTLE PROBE fps={fps} battle={_runtime.BattleTick} phase={_runtime.Phase}");
        if (_runtime.Phase != LevelPhase.Battle)
        {
            GetTree().Quit(2);
            return;
        }

        // Reproduce HandleDemoHooks' "mower" case: Z_01 at x=70 row 2.
        _runtime.SpawnZombieAtForTest("Z_01", 70f, 2);
        var actor = FindZombie(row: 2);
        if (actor is null)
        {
            GD.PrintErr("R6 BATTLE PROBE FAIL: spawned zombie not found");
            GetTree().Quit(3);
            return;
        }
        GD.Print($"R6 BATTLE PROBE spawned handle={actor.State.Handle} x={actor.State.X:F1} y={actor.State.Y:F1} walk={actor.State.WalkAnimation}");

        var clock = new ActorFrameClock();
        var killBattleTick = -1;
        guard = 0;
        while (!actor.State.MowerSquashStarted && guard++ < 3000 && _runtime.Phase == LevelPhase.Battle)
        {
            var due = clock.Advance(1d / fps);
            for (var i = 0; i < due; i++)
            {
                _runtime.Step();
                if (actor.State.MowerSquashStarted)
                    break;
            }
        }
        if (!actor.State.MowerSquashStarted)
        {
            GD.PrintErr($"R6 BATTLE PROBE FAIL: no mower squash at battle={_runtime.BattleTick} x={actor.State.X:F1} phase={actor.State.Phase}");
            GetTree().Quit(4);
            return;
        }
        killBattleTick = _runtime.BattleTick;
        GD.Print($"R6 BATTLE PROBE killTick={killBattleTick} x={actor.State.X:F1} y={actor.State.Y:F1} squashTicks={actor.State.MowerSquashTicks} deathStarted={actor.State.DeathStarted}");

        // The mower hit is applied inside LevelRuntime.Step before the bridge ticks actors, so the
        // first observable squash cursor is already tick 1 (tick 0 is the hit itself in that Step).
        int[] samples = { 1, 12, 25, 37, 50, 75, 99 };
        GD.Print($"R6 BATTLE PROBE firstObservedSquashTick={actor.State.MowerSquashTicks}");
        foreach (var target in samples)
        {
            var frames = 0;
            while (actor.State.MowerSquashTicks < target && frames++ < 2000 && _runtime.Phase == LevelPhase.Battle)
            {
                var due = clock.Advance(1d / fps);
                for (var i = 0; i < due; i++)
                {
                    _runtime.Step();
                    if (actor.State.MowerSquashTicks >= target)
                        break;
                }
            }
            if (actor.State.MowerSquashTicks != target)
            {
                GD.PrintErr($"R6 BATTLE PROBE FAIL: wanted tick {target}, got {actor.State.MowerSquashTicks}");
                break;
            }
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            var ok = Save(outDir, fps, target);
            var ov = actor.Sprite?.Body?.OverlayTransform ?? Transform2D.Identity;
            GD.Print($"R6 BATTLE PROBE shot fps={fps} squashTick={target} battle={_runtime.BattleTick} x={actor.State.X:F2} " +
                     $"overlayX={ov.X.X:F4} overlayY={ov.Y.X:F4} origin=({ov.Origin.X:F2},{ov.Origin.Y:F2}) ok={ok}");
        }

        // Advance to the removal tick (100) and confirm the actor leaves the battle snapshots.
        guard = 0;
        while (!actor.State.RemoveRequested && guard++ < 3000 && _runtime.Phase == LevelPhase.Battle)
        {
            var due = clock.Advance(1d / fps);
            for (var i = 0; i < due; i++)
                _runtime.Step();
        }
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        var aliveSnapshots = 0;
        if (_runtime.Bridge is IActorCombatBridge combat)
        {
            foreach (var s in combat.SnapshotActors())
                if (s.IsZombie && s.Handle == (int)actor.State.Handle)
                    aliveSnapshots++;
        }
        GD.Print($"R6 BATTLE PROBE removed={actor.State.RemoveRequested} squashTicks={actor.State.MowerSquashTicks} " +
                 $"phase={actor.State.Phase} snapshotsLeft={aliveSnapshots} battleTick={_runtime.BattleTick}");
        GetTree().Quit();
    }

    private int CountMowerKills() => 0;

    private Actor? FindZombie(int row)
    {
        if (_runtime?.Bridge is not { } bridge)
            return null;
        var field = bridge.GetType().GetField("_actors", BindingFlags.Instance | BindingFlags.NonPublic);
        if (field?.GetValue(bridge) is not IDictionary actors)
            return null;
        foreach (DictionaryEntry entry in actors)
        {
            if (entry.Value is Actor actor && actor.State.IsZombie && actor.State.Row == row)
                return actor;
        }
        return null;
    }

    private bool Save(string directory, int fps, int target)
    {
        var image = GetViewport().GetTexture().GetImage();
        if (image is null)
            return false;
        if (image.GetWidth() != 800 || image.GetHeight() != 600)
            image.Resize(800, 600, Image.Interpolation.Bilinear);
        var path = System.IO.Path.Combine(directory, $"r6_mower_battle_{fps}_t{target:D2}.png");
        var error = image.SavePng(path);
        GD.Print($"R6 BATTLE PROBE png {path} error={error}");
        return error == Error.Ok;
    }
}
