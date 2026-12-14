using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;

namespace PVZGodotZP.Dev;

/// <summary>
/// r8b real LevelScene probe: plants P_01 at (2,2) via the normal battle card path, spawns
/// a Z_01 right next to it, and drives the real 100 Hz runtime along ActorFrameClock at
/// 30/60/144 FPS. Captures the pre-bite baseline, the first-chew additive flash, the last
/// alive flash frame, the lethal chew tick (plant already gone) and the zombie walking on.
/// Also asserts the bridge snapshot drops the plant on the death tick and LevelAudioBridge
/// logged gulp exactly once.
/// Run: godot --path . res://src/Dev/ActorGapBattleProbe.tscn -- --level=1-1
///      --start-phase=battle --seed=12345 --mute --probe-fps=60 --probe-dir=work/r8b-actor-gaps/battle
/// </summary>
public partial class ActorGapBattleProbe : Node
{
    private LevelScene? _level;
    private LevelRuntime? _runtime;
    private readonly ActorFrameClock _clock = new();
    private int _pendingSteps;
    private int _fps = 60;
    private int _failures;
    private int _checks;

    public override async void _Ready()
    {
        var outDir = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "work", "r8b-actor-gaps", "battle"));
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--probe-fps=", StringComparison.OrdinalIgnoreCase))
                int.TryParse(arg[12..], out _fps);
            if (arg.StartsWith("--probe-dir=", StringComparison.OrdinalIgnoreCase))
                outDir = Path.GetFullPath(arg[12..]);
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
            GD.PrintErr("R8B BATTLE FAIL: no runtime");
            GetTree().Quit(1);
            return;
        }
        var guard = 0;
        while (_runtime.Phase != LevelPhase.Battle && guard++ < 4000)
        {
            _runtime.Step();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        if (_runtime.Phase != LevelPhase.Battle)
        {
            GD.PrintErr($"R8B BATTLE FAIL: phase {_runtime.Phase} never reached Battle");
            GetTree().Quit(2);
            return;
        }
        GD.Print($"R8B BATTLE start fps={_fps} battleTick={_runtime.BattleTick} phase={_runtime.Phase} sun={SunLeft()}");

        // Normal battle path: select card 0 (P_01 Peashooter, cost 100) and plant at (2,2).
        var selected = _runtime.SelectBattleCard(0);
        var planted = selected && _runtime.TryPlant(0, 2, 2);
        Check(planted, $"TryPlant(0,2,2) failed (selected={selected})");
        var plant = AllActors().FirstOrDefault(a => a.State.IsPlant);
        if (plant is null)
        {
            GD.PrintErr("R8B BATTLE FAIL: planted actor not found");
            GetTree().Quit(3);
            return;
        }
        // Keep the plant idle for pixel-stable capture across 30/60/144: the chewing flash and
        // death do not depend on its ShooterComponent (separately covered by ActorGapR8BProbe).
        plant.AiEnabled = false;
        var plantState = plant.State;
        var plantHandle = plantState.Handle;
        var plantX = plantState.X;
        GD.Print($"R8B BATTLE planted handle={plantHandle} x={plantX:F1} y={plantState.Y:F1} row={plantState.Row} sun={SunLeft()}");

        _clock.Reset();
        _pendingSteps = 0;
        // Let the 30-tick planting dirt finish before the baseline screenshot.
        var baseBattleTick = _runtime.BattleTick;
        await DriveUntil(() => _runtime!.BattleTick >= baseBattleTick + 45, 200);
        await Capture(outDir, "baseline");
        Check(plant.Sprite is { Visible: true }, "baseline plant sprite should be visible");
        GD.Print($"R8B BATTLE baseline fps={_fps} battleTick={_runtime.BattleTick} visible={plant.Sprite?.Visible} add={plant.Sprite?.Body?.ExtraAdditiveStrength:F4} plantHealth={plantState.Health}");

        var spawned = _runtime.SpawnZombieAtForTest("Z_01", plantX + 32f, 2);
        Check(spawned, "SpawnZombieAtForTest failed");
        var zombie = AllActors().FirstOrDefault(a => a.State.IsZombie && a.State.Row == 2);
        Check(zombie is not null, "zombie actor not found after spawn");
        if (zombie is null)
        {
            GetTree().Quit(4);
            return;
        }
        GD.Print($"R8B BATTLE zombie handle={zombie.State.Handle} x={zombie.State.X:F1} y={zombie.State.Y:F1} phase={zombie.State.Phase}");

        var cueStart = _runtime.Audio.CueLog.Count;
        var reached = await DriveUntil(() => plantState.Health == 296, 600);
        Check(reached, $"first chew never landed (health={plantState.Health})");
        var firstBiteTick = _runtime.BattleTick;
        Check(plantState.Health == 296, $"first bite health {plantState.Health} != 296");
        // r9: the 4-tick EatPlant bite sets only mRecentlyEatenCountdown=50. White flash
        // is refreshed later at the anim_eat timed event (AnimateChewEffect / ChewEffect).
        var flashAtBite = plantState.EatenFlashCountdown;
        Check(flashAtBite == 0, $"first bite must not refresh EatenFlashCountdown (got {flashAtBite})");
        Check(plantState.RecentlyEatenCountdown is >= 46 and <= 50, $"first bite RecentlyEatenCountdown {plantState.RecentlyEatenCountdown} outside 46..50");
        Check(plant.Sprite is { Visible: true }, "plant should still be visible after first chew");
        Check((plant.Sprite?.Body?.ExtraAdditiveStrength ?? 0f) == 0f,
            $"first bite additive strength {plant.Sprite?.Body?.ExtraAdditiveStrength:F4} != 0");
        Check(_runtime.Audio.CueLog.Skip(cueStart).Count(c => c == "gulp") == 0, "gulp should not play on a non-lethal chew");
        GD.Print($"R8B BATTLE firstBite fps={_fps} battleTick={firstBiteTick} health={plantState.Health} flash={plantState.EatenFlashCountdown} recent={plantState.RecentlyEatenCountdown} add={plant.Sprite?.Body?.ExtraAdditiveStrength:F4} visible={plant.Sprite?.Visible} gulp={_runtime.Audio.CueLog.Skip(cueStart).Count(c => c == "gulp")}");
        // First chomp + white flash occur on the same eat-reanim timed event.
        reached = await DriveUntil(() => _runtime!.Audio.CueLog.Skip(cueStart).Count(c => c == "chomp") >= 1, 80);
        Check(reached, "first chomp timed event never fired while eating");
        var firstChompTick = _runtime.BattleTick;
        var flashAtChomp = plantState.EatenFlashCountdown;
        Check(flashAtChomp is >= 22 and <= 25, $"first chomp EatenFlashCountdown {flashAtChomp} outside 22..25");
        Check(_runtime.Audio.CueLog.Skip(cueStart).Count(c => c == "chomp") == 1, "first chew beat should emit exactly one chomp");
        var expectedStrength = Mathf.Clamp(flashAtChomp * 3f, 0f, 255f) / 255f;
        Check(Math.Abs((plant.Sprite?.Body?.ExtraAdditiveStrength ?? 0f) - expectedStrength) < 0.002f,
            $"chomp additive strength {plant.Sprite?.Body?.ExtraAdditiveStrength:F4} != {expectedStrength:F4} (flash={flashAtChomp})");
        Check(plant.Sprite?.Body?.HasExtraAdditivePass == true && plant.Sprite?.Head?.HasExtraAdditivePass == true,
            "chomp additive pass not active on body+head");
        Check(_runtime.Audio.CueLog.Skip(cueStart).Count(c => c == "gulp") == 0, "gulp should still be silent on the first chomp");
        await Capture(outDir, "bite1_flash");
        GD.Print($"R8B BATTLE firstChomp fps={_fps} battleTick={firstChompTick} health={plantState.Health} flash={flashAtChomp} recent={plantState.RecentlyEatenCountdown} add={plant.Sprite?.Body?.ExtraAdditiveStrength:F4}");

        reached = await DriveUntil(() => plantState.Health == 4, 700);
        Check(reached, $"plant never reached last-alive 4 HP (health={plantState.Health})");
        var lastAliveFlash = plantState.EatenFlashCountdown;
        Check(lastAliveFlash is >= 0 and <= 25, $"last-alive flash countdown {lastAliveFlash} outside 0..25");
        var lastAliveStrength = Mathf.Clamp(lastAliveFlash * 3f, 0f, 255f) / 255f;
        Check(Math.Abs((plant.Sprite?.Body?.ExtraAdditiveStrength ?? 0f) - lastAliveStrength) < 0.002f,
            $"last-alive additive strength {plant.Sprite?.Body?.ExtraAdditiveStrength:F4} != {lastAliveStrength:F4} (flash={lastAliveFlash})");
        Check(lastAliveFlash > 0
            ? plant.Sprite?.Body?.HasExtraAdditivePass == true && plant.Sprite?.Head?.HasExtraAdditivePass == true
            : plant.Sprite?.Body?.HasExtraAdditivePass != true && plant.Sprite?.Head?.HasExtraAdditivePass != true,
            "last-alive additive pass visibility does not match the countdown");
        Check(plant.Sprite is { Visible: true }, "plant should still be visible at 4 HP");
        Check(_runtime.Audio.CueLog.Skip(cueStart).Count(c => c == "gulp") == 0, "gulp should still be silent at 4 HP");
        var lastAliveTick = _runtime.BattleTick;
        await Capture(outDir, "last_alive_flash");
        GD.Print($"R8B BATTLE lastAlive fps={_fps} battleTick={lastAliveTick} health={plantState.Health} flash={plantState.EatenFlashCountdown} add={plant.Sprite?.Body?.ExtraAdditiveStrength:F4} visible={plant.Sprite?.Visible} zombiePhase={zombie.State.Phase}");

        reached = await DriveUntil(() => plantState.RemoveRequested, 20);
        Check(reached, "lethal chew never set RemoveRequested");
        var deathTick = _runtime.BattleTick;
        var spriteHiddenAtDeath = true;
        var shadowHiddenAtDeath = true;
        try
        {
            if (GodotObject.IsInstanceValid(plant) && plant.Sprite is { } spriteStillRef)
            {
                spriteHiddenAtDeath = !spriteStillRef.Visible;
                shadowHiddenAtDeath = spriteStillRef.GetNodeOrNull<CanvasItem>("Shadow") is not { Visible: true };
            }
        }
        catch (ObjectDisposedException)
        {
            // Already freed by the same-tick removal also proves the plant is gone.
            spriteHiddenAtDeath = true;
            shadowHiddenAtDeath = true;
        }
        var deadPhase = plantState.Phase;
        var deadHealth = plantState.Health;
        var deathStarted = plantState.DeathStarted;
        var snapshotsNow = (_runtime.Bridge as IActorCombatBridge)?.SnapshotActors() ?? Array.Empty<ActorSnapshot>();
        var plantSnapshotsLeft = snapshotsNow.Count(s => s.IsPlant && s.Handle == plantHandle);
        var gulpAtDeath = _runtime.Audio.CueLog.Skip(cueStart).Count(c => c == "gulp");
        Check(deadPhase == ActorPhase.Dead && deadHealth == 0 && !deathStarted,
            $"lethal chew state wrong: phase={deadPhase} hp={deadHealth} deathStarted={deathStarted}");
        Check(spriteHiddenAtDeath, "plant sprite was still visible right after the lethal chew tick");
        Check(shadowHiddenAtDeath, "plant shadow was still visible right after the lethal chew tick");
        // This is the P0 contract: same-step removal by the actor bridge, no 200-tick idle corpse.
        Check(plantSnapshotsLeft == 0, $"plant snapshot still present on the lethal chew tick ({plantSnapshotsLeft})");
        Check(gulpAtDeath == 1, $"gulp cue count at death tick {gulpAtDeath} != 1");
        await Capture(outDir, "death_tick");
        GD.Print($"R8B BATTLE death fps={_fps} battleTick={deathTick} health={deadHealth} phase={deadPhase} remove={plantState.RemoveRequested} spriteVisibleAtDeath={!spriteHiddenAtDeath} shadowVisibleAtDeath={!shadowHiddenAtDeath} snapshotsLeft={plantSnapshotsLeft} gulp={gulpAtDeath} deathStarted={deathStarted}");

        // Confirm the freed actor and the zombie walking on with the plant handle gone.
        reached = await DriveUntil(() => zombie.State.Phase == ActorPhase.Walking, 20);
        Check(reached, $"zombie did not resume walking after the plant died (phase={zombie.State.Phase})");
        await DriveUntil(() => _runtime!.BattleTick >= deathTick + 10, 20);
        var gulpLater = _runtime.Audio.CueLog.Skip(cueStart).Count(c => c == "gulp");
        var plantAliveInBridge = AllActors().Any(a => a.State.Handle == plantHandle);
        Check(!plantAliveInBridge, "plant actor still registered in bridge after death tick");
        Check(gulpLater == 1, $"gulp cue count after 10 more ticks {gulpLater} != 1");
        Check(zombie.State.Phase == ActorPhase.Walking, $"zombie phase after death {zombie.State.Phase} != Walking");
        await Capture(outDir, "after10_walking");
        GD.Print($"R8B BATTLE after10 fps={_fps} battleTick={_runtime.BattleTick} zombiePhase={zombie.State.Phase} zombieX={zombie.State.X:F2} plantInBridge={plantAliveInBridge} gulp={gulpLater}");

        GD.Print($"R8B BATTLE RESULT fps={_fps} firstBiteTick={firstBiteTick} lastAliveTick={lastAliveTick} deathTick={deathTick} checks={_checks} failures={_failures} outDir={outDir}");
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    private int SunLeft()
    {
        var field = typeof(LevelRuntime).GetField("_battleSun", BindingFlags.Instance | BindingFlags.NonPublic);
        return field?.GetValue(_runtime) is int sun ? sun : -1;
    }

    private async Task<bool> DriveUntil(Func<bool> condition, int maxTicks)
    {
        var consumed = 0;
        var started = false;
        while (!condition() && consumed < maxTicks)
        {
            if (_pendingSteps == 0)
                _pendingSteps = _clock.Advance(1d / _fps);
            started = true;
            while (_pendingSteps > 0 && !condition() && consumed < maxTicks)
            {
                _runtime!.Step();
                _pendingSteps--;
                consumed++;
            }
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if (!started)
                started = true;
        }
        return condition();
    }

    private async Task Capture(string directory, string label)
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture().GetImage();
        if (image is null)
        {
            Check(false, $"no viewport image for {label}");
            return;
        }
        if (image.GetWidth() != 800 || image.GetHeight() != 600)
            image.Resize(800, 600, Image.Interpolation.Bilinear);
        var path = Path.Combine(directory, $"r8b_actor_{_fps}_{label}.png");
        var error = image.SavePng(path);
        Check(error == Error.Ok, $"save png failed {path}: {error}");
        GD.Print($"R8B BATTLE PNG fps={_fps} label={label} battleTick={_runtime?.BattleTick} path={path} error={error}");
    }

    private IEnumerable<Actor> AllActors()
    {
        if (_runtime?.Bridge is not { } bridge)
            yield break;
        var field = bridge.GetType().GetField("_actors", BindingFlags.Instance | BindingFlags.NonPublic);
        if (field?.GetValue(bridge) is not IDictionary actors)
            yield break;
        foreach (DictionaryEntry entry in actors)
            if (entry.Value is Actor actor && GodotObject.IsInstanceValid(actor) && !actor.IsQueuedForDeletion())
                yield return actor;
    }

    private void Check(bool condition, string message)
    {
        _checks++;
        if (condition)
            return;
        _failures++;
        GD.PrintErr("R8B BATTLE FAIL: " + message);
    }
}
