using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Dev;

/// <summary>
/// r11 real-time mower evidence probe. It does not change Engine.TimeScale and never
/// calls LevelRuntime.Step by hand: LevelScene._Process advances the normal SimClock at
/// Engine.MaxFps = N. For each rendered frame it records the live MOWERED state exposed
/// by ActorSnapshot, mower Kills/ChompTicks/speed, squash ticks, RemoveRequested, actor
/// validity/visibility and the two independent limb particles. Also saves key frames.
/// </summary>
public partial class MowerR11Probe : Node
{
    private int _fps = 60;
    private int _maxOffset = 310;
    private string _outDir = string.Empty;
    private string _tag = "r11";
    private string _shotMode = "all";
    private const int MowerRow = 2;

    private LevelScene? _level;
    private LevelRuntime? _runtime;
    private Node2D? _entityLayer;
    private IActorCombatBridge? _combat;
    private Actor? _actor;
    private ActorInstance? _state;
    private StreamWriter? _csv;
    private StreamWriter? _events;

    private int _frame;
    private double _elapsed;
    private double _lastDelta;
    private bool _started;
    private bool _done;
    private bool _wasSquashed;
    private int _killHostTick = -1;
    private int _killBattleTick = -1;
    private int _firstObservedChomp = -1;
    private int _maxChompAfterHit = -1;
    private int _previousChomp = -1;
    private bool _chompIncreased;
    private int _maxKills;
    private int _removeFrame = -1;
    private int _removeObservedHost = -1;
    private int _removeObservedOffset = -1;
    private int _removeObservedSquashTicks = -1;
    private int _freedFrame = -1;
    private int _freedObservedOffset = -1;
    private int _firstLimbOffset = -1;
    private int _limbsGoneOffset = -1;
    private bool _sawLimbsAfterRemove;
    private int _lastLimbCount = -1;
    private int _lastSnapshotMowedFrame = -1;
    private bool _mowedSnapshotShot;
    private readonly HashSet<string> _shots = new();
    // source-r13: 2 overlay Reanimation::Update calls/tick -> last live frame T+50, cleanup T+51.
    private static readonly int[] Targets = { 12, 25, 40, 49, 50, 51, 52, 76, 100, 126, 180, 182, 281, 300 };

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        ProcessPriority = 1000;
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--probe-fps=", StringComparison.OrdinalIgnoreCase))
                int.TryParse(arg[12..], out _fps);
            else if (arg.StartsWith("--max-fps=", StringComparison.OrdinalIgnoreCase))
                int.TryParse(arg[10..], out _fps);
            else if (arg.StartsWith("--probe-dir=", StringComparison.OrdinalIgnoreCase))
                _outDir = arg[12..];
            else if (arg.StartsWith("--probe-tag=", StringComparison.OrdinalIgnoreCase))
                _tag = arg[12..];
            else if (arg.StartsWith("--probe-shots=", StringComparison.OrdinalIgnoreCase))
                _shotMode = arg["--probe-shots=".Length..];
            else if (arg.StartsWith("--max-offset=", StringComparison.OrdinalIgnoreCase))
                int.TryParse(arg[13..], out _maxOffset);
        }
        _fps = Math.Clamp(_fps, 10, 240);
        if (string.IsNullOrWhiteSpace(_outDir))
            _outDir = Path.Combine(ProjectSettings.GlobalizePath("res://"), "work", "r11", _tag);
        _outDir = Path.GetFullPath(_outDir);
        Directory.CreateDirectory(_outDir);

        Engine.MaxFps = _fps;
        Engine.TimeScale = 1.0;
        _csv = new StreamWriter(Path.Combine(_outDir, "frames.csv"), false, new UTF8Encoding(false)) { AutoFlush = true };
        _events = new StreamWriter(Path.Combine(_outDir, "events.log"), false, new UTF8Encoding(false)) { AutoFlush = true };
        _csv.WriteLine(string.Join(",", new[]
        {
            "frame", "deltaMs", "elapsed", "battleTick", "hostTick", "offset", "actorHandle",
            "zombieValid", "zombieVisible", "snapshotPresent", "snapshotMowed", "snapshotAlive",
            "squashStarted", "squashTicks", "animTime", "squashFrame", "removeRequested", "health",
            "actorValid", "actorQueued", "actorVisible", "actorInTree", "actorZ",
            "bodyValid", "bodyVisible", "bodyAnim", "bodyLastDrawn", "headValid", "headVisible", "headAnim",
            "mowerPhase", "mowerX", "mowerRun", "mowerSpeed", "mowerKills", "mowerChomp", "mowerVisible",
            "limbCount", "limbs"
        }));

        var scene = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn");
        _level = scene.Instantiate<LevelScene>();
        AddChild(_level);
        _runtime = PrivateField<LevelRuntime>(_level, "_runtime");
        _entityLayer = PrivateField<Node2D>(_level, "_entityLayer");
        _combat = _runtime?.Bridge as IActorCombatBridge;
        if (_runtime is null || _entityLayer is null || _combat is null)
        {
            GD.PrintErr("R11 PROBE INIT FAIL runtime/entityLayer/combat missing");
            Finish(1);
            return;
        }
        _started = true;
        Log($"R11 START fps={_fps} engineMaxFps={Engine.MaxFps} phase={_runtime.Phase} battle={_runtime.BattleTick} args=[{string.Join(' ', OS.GetCmdlineUserArgs())}]");
    }

    private static T? PrivateField<T>(object obj, string name) where T : class
    {
        var field = obj.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        return field?.GetValue(obj) as T;
    }

    private void Log(string message)
    {
        _events?.WriteLine(message);
        GD.Print(message);
    }

    private void TryFindZombie()
    {
        if (_state is not null || _entityLayer is null)
            return;
        foreach (var child in _entityLayer.GetChildren())
        {
            if (child is Actor { State: { IsZombie: true, AiEnabled: true, IsPreview: false } } candidate)
            {
                _actor = candidate;
                _state = candidate.State;
                Log($"R11 ZOMBIE_FOUND handle={_state.Handle} x={_state.X:F3} y={_state.Y:F3} row={_state.Row}");
                break;
            }
        }
    }

    private static string F(float v) => v.ToString("0.######", CultureInfo.InvariantCulture);

    private int CountLimbs(out bool anyFrozen)
    {
        var count = 0;
        anyFrozen = false;
        foreach (var n in GetTree().GetNodesInGroup("zombie_limb_particle"))
        {
            if (n is not LimbParticleNode p || !GodotObject.IsInstanceValid(p) || p.IsQueuedForDeletion())
                continue;
            count++;
            anyFrozen |= p.IsFrozen;
        }
        return count;
    }

    private string LimbText(out int count, out bool anyFrozen)
    {
        count = 0;
        anyFrozen = false;
        var parts = new List<string>();
        foreach (var n in GetTree().GetNodesInGroup("zombie_limb_particle"))
        {
            if (n is not LimbParticleNode p || !GodotObject.IsInstanceValid(p) || p.IsQueuedForDeletion())
                continue;
            count++;
            anyFrozen |= p.IsFrozen;
            var s = p.State;
            parts.Add(s is null
                ? $"null:{p.Name}"
                : $"{p.Name}:age{s.Age}:x{F(s.X)}:y{F(s.Y)}:vx{F(s.VX)}:vy{F(s.VY)}:spin{F(s.Spin)}:alpha{F(s.Alpha)}:expired{s.Expired}:z{p.ZIndex}:vis{p.Visible}:manual{p.ManualStep}:frozen{p.IsFrozen}");
        }
        parts.Sort(StringComparer.Ordinal);
        return string.Join("|", parts);
    }

    private void CaptureShotAsync(string name)
    {
        _ = CaptureShotCore(name);
    }

    private async System.Threading.Tasks.Task CaptureShotCore(string name)
    {
        try
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            var image = GetViewport().GetTexture().GetImage();
            if (image is null)
            {
                Log($"R11 SHOT_FAIL null name={name}");
                return;
            }
            if (image.GetWidth() != 800 || image.GetHeight() != 600)
                image.Resize(800, 600, Image.Interpolation.Bilinear);
            var path = Path.Combine(_outDir, name);
            var error = image.SavePng(path);
            Log($"R11 SHOT {name} error={error}");
        }
        catch (Exception ex)
        {
            Log($"R11 SHOT_EXCEPTION name={name}: {ex.Message}");
        }
    }

    private void Shot(string suffix)
    {
        if (_shotMode == "none")
            return;
        if (!_shots.Add(suffix))
            return;
        var name = $"r11_{_tag}_{suffix}.png";
        CaptureShotAsync(name);
    }

    public override void _Process(double delta)
    {
        if (!_started || _done)
            return;
        _lastDelta = delta;
        _frame++;
        _elapsed += delta;
        var rt = _runtime!;
        TryFindZombie();
        var state = _state;
        var actorValid = _actor is not null && GodotObject.IsInstanceValid(_actor);
        var offset = -1;

        if (!_wasSquashed && state is not null && state.MowerSquashStarted)
        {
            _wasSquashed = true;
            _killHostTick = rt.Tick - state.MowerSquashTicks;
            _killBattleTick = rt.BattleTick - state.MowerSquashTicks;
            _maxKills = Math.Max(_maxKills, rt.MowerKills(MowerRow));
            offset = rt.Tick - _killHostTick;
            Log($"R11 HIT fps={_fps} frame={_frame} host={rt.Tick} battle={rt.BattleTick} squashTicks={state.MowerSquashTicks} " +
                $"derivedHitHost={_killHostTick} derivedHitBattle={_killBattleTick} mowerPhase={rt.MowerPhaseFor(MowerRow)} " +
                $"mowerX={rt.MowerX(MowerRow):F3} mowerRun={rt.MowerRunTicks(MowerRow)} chomp={rt.MowerChompTicks(MowerRow)} kills={rt.MowerKills(MowerRow)}");
            if (_shotMode != "post")
                Shot($"hit_observed_offset{offset:D3}_f{_frame:D3}");
        }
        if (_killHostTick >= 0)
            offset = rt.Tick - _killHostTick;

        string limbs;
        bool anyFrozen;
        var limbCountNow = CountLimbs(out anyFrozen);
        var snapPresent = false;
        var snapMowed = false;
        var snapAlive = false;
        if (_state is not null)
        {
            foreach (var snapshot in _combat!.SnapshotActors())
            {
                if (snapshot.Handle != (int)_state.Handle)
                    continue;
                snapPresent = true;
                snapMowed = snapshot.MowerSquashStarted;
                snapAlive = snapshot.IsAlive;
                break;
            }
        }

        var chomp = rt.MowerChompTicks(MowerRow);
        var kills = rt.MowerKills(MowerRow);
        if (_wasSquashed)
        {
            if (_firstObservedChomp < 0)
                _firstObservedChomp = chomp;
            if (chomp > _maxChompAfterHit)
                _maxChompAfterHit = chomp;
            if (_previousChomp >= 0 && chomp > _previousChomp)
                _chompIncreased = true;
            _previousChomp = chomp;
            if (kills > _maxKills)
            {
                Log($"R11 KILLS_INCREASED fps={_fps} frame={_frame} host={rt.Tick} offset={offset} from={_maxKills} to={kills} chomp={chomp}");
                _maxKills = kills;
            }
            if (!_mowedSnapshotShot && snapPresent && snapMowed && !snapAlive)
            {
                _mowedSnapshotShot = true;
                Log($"R11 SNAPSHOT_MOWED fps={_fps} frame={_frame} host={rt.Tick} offset={offset} handle={_state!.Handle} " +
                    $"snapshotPresent={snapPresent} snapshotMowed={snapMowed} snapshotIsAlive={snapAlive} actorIsAlive={_state.IsAlive} actorSquashStarted={_state.MowerSquashStarted}");
                if (_shotMode != "post")
                    Shot($"mowed_snapshot_offset{offset:D3}_f{_frame:D3}");
            }
        }

        if (_wasSquashed && state is not null && state.RemoveRequested && _removeFrame < 0)
        {
            _removeFrame = _frame;
            _removeObservedHost = rt.Tick;
            _removeObservedOffset = offset;
            _removeObservedSquashTicks = state.MowerSquashTicks;
            Log($"R11 REMOVE_REQUESTED fps={_fps} frame={_frame} host={rt.Tick} offset={offset} squashTicks={state.MowerSquashTicks} " +
                $"derivedHitHost={_killHostTick} mowerX={rt.MowerX(MowerRow):F3} mowerRun={rt.MowerRunTicks(MowerRow)} " +
                $"chomp={chomp} kills={kills} actorValid={actorValid} actorQueued={(actorValid && _actor!.IsQueuedForDeletion())} " +
                $"actorVisible={(actorValid && _actor!.Visible)} limbCount={limbCountNow}");
            Shot($"remove_requested_offset{offset:D3}_f{_frame:D3}");
        }
        if (_wasSquashed && _removeFrame >= 0 && !actorValid && _freedFrame < 0)
        {
            _freedFrame = _frame;
            _freedObservedOffset = offset;
            Log($"R11 ACTOR_FREED fps={_fps} frame={_frame} host={rt.Tick} offset={offset} squashTicks={state?.MowerSquashTicks} " +
                $"mowerX={rt.MowerX(MowerRow):F3} mowerRun={rt.MowerRunTicks(MowerRow)} limbCount={limbCountNow}");
            Shot($"actor_freed_offset{offset:D3}_f{_frame:D3}");
        }
        if (limbCountNow > 0 && _removeFrame >= 0)
            _sawLimbsAfterRemove = true;
        if (limbCountNow > 0 && _firstLimbOffset < 0 && _wasSquashed)
        {
            _firstLimbOffset = offset;
            Log($"R11 LIMBS_FIRST fps={_fps} frame={_frame} host={rt.Tick} offset={offset} count={limbCountNow}");
        }
        if (limbCountNow == 0 && _firstLimbOffset >= 0 && _limbsGoneOffset < 0)
        {
            _limbsGoneOffset = offset;
            Log($"R11 LIMBS_GONE fps={_fps} frame={_frame} host={rt.Tick} offset={offset}");
        }
        if (limbCountNow != _lastLimbCount)
        {
            Log($"R11 LIMB_COUNT fps={_fps} frame={_frame} host={rt.Tick} offset={offset} count={limbCountNow} actorValid={actorValid}");
            _lastLimbCount = limbCountNow;
        }
        if (snapPresent && snapMowed)
            _lastSnapshotMowedFrame = _frame;

        limbs = LimbText(out _, out _);
        var inTree = actorValid && _actor!.IsInsideTree();
        var worldX = state?.X ?? float.NaN;
        var worldY = state?.Y ?? float.NaN;
        var squashStarted = state?.MowerSquashStarted ?? false;
        var squashTicks = state?.MowerSquashTicks ?? -1;
        var animTime = state?.MowerAnimTime ?? 0f;
        var squashFrame = state?.MowerSquashFrame ?? 0f;
        var deathStarted = state?.DeathStarted ?? false;
        var removeRequested = state?.RemoveRequested ?? false;
        var health = state?.Health ?? -1;
        var actorZ = "";
        var actorQueued = false;
        var actorVisible = false;
        var bodyValid = false;
        var bodyVisible = false;
        var bodyAnim = "";
        var bodyLastDrawn = "";
        var headValid = false;
        var headVisible = false;
        var headAnim = "";
        string mowerPhase = rt.MowerPhaseFor(MowerRow).ToString();
        float mowerX = rt.MowerX(MowerRow);
        int mowerRun = rt.MowerRunTicks(MowerRow);
        float mowerSpeed = rt.MowerLastSpeed(MowerRow);
        bool mowerVisible = rt.IsMowerVisible(MowerRow);

        if (actorValid)
        {
            try
            {
                actorZ = _actor!.ZIndex.ToString(CultureInfo.InvariantCulture);
                actorQueued = _actor.IsQueuedForDeletion();
                actorVisible = _actor.Visible;
                var sprite = _actor.Sprite;
                if (sprite is not null && GodotObject.IsInstanceValid(sprite))
                {
                    var body = sprite.Body;
                    if (body is not null && GodotObject.IsInstanceValid(body))
                    {
                        bodyValid = true;
                        bodyVisible = body.Visible;
                        bodyAnim = body.CurrentAnimation?.Name ?? "";
                        bodyLastDrawn = body.LastDrawnPartCount.ToString(CultureInfo.InvariantCulture);
                    }
                    var head = sprite.Head;
                    if (head is not null && GodotObject.IsInstanceValid(head))
                    {
                        headValid = true;
                        headVisible = head.Visible;
                        headAnim = head.CurrentAnimation?.Name ?? "";
                    }
                }
            }
            catch (ObjectDisposedException)
            {
                actorValid = false;
                inTree = false;
                actorVisible = false;
            }
        }

        var cols = new object[]
        {
            _frame, F((float)(_lastDelta * 1000d)), F((float)_elapsed), rt.BattleTick, rt.Tick, offset,
            state?.Handle ?? 0, actorValid && state is not null, actorVisible, snapPresent, snapMowed, snapAlive,
            squashStarted, squashTicks, F(animTime), F(squashFrame), removeRequested, health,
            actorValid, actorQueued, actorVisible, inTree, actorZ,
            bodyValid, bodyVisible, bodyAnim, bodyLastDrawn, headValid, headVisible, headAnim,
            mowerPhase, F(mowerX), mowerRun, F(mowerSpeed), kills, chomp, mowerVisible,
            limbCountNow, limbs
        };
        _csv!.WriteLine(string.Join(",", cols.Select(c => Convert.ToString(c, CultureInfo.InvariantCulture))));

        if (_wasSquashed && offset >= 0)
        {
            foreach (var target in Targets)
            {
                if (offset < target)
                    continue;
                var key = $"target{target:D3}";
                if (_shots.Contains(key))
                    continue;
                _shots.Add(key);
                if (_shotMode == "none")
                    continue;
                if (_shotMode == "post" && target < 51)
                    continue;
                if (_shotMode == "key" && target is not (25 or 40 or 50 or 51 or 76 or 126 or 180 or 300))
                    continue;
                Log($"R11 TARGET fps={_fps} frame={_frame} target={target} observedOffset={offset} host={rt.Tick} " +
                    $"squashTicks={state?.MowerSquashTicks} remove={removeRequested} actorValid={actorValid} " +
                    $"actorVisible={actorVisible} limbCount={limbCountNow} chomp={chomp} kills={kills} mowerX={mowerX:F3}");
                Shot($"target{target:D3}_observed{offset:D3}_f{_frame:D3}");
            }
        }

        if (_wasSquashed && offset >= _maxOffset && _removeFrame >= 0 && limbCountNow == 0)
            Finish(0);
    }

    private void Finish(int exitCode)
    {
        if (_done)
            return;
        _done = true;
        Log($"R11 SUMMARY fps={_fps} tag={_tag} exit={exitCode} frames={_frame} elapsed={_elapsed:F3} measuredFps={(_frame / Math.Max(0.001, _elapsed)):F2} " +
            $"hitHost={_killHostTick} hitBattle={_killBattleTick} maxKills={_maxKills} firstChompObserved={_firstObservedChomp} " +
            $"maxChompAfterHit={_maxChompAfterHit} finalChomp={(_runtime is null ? -1 : _runtime.MowerChompTicks(MowerRow))} chompIncreased={_chompIncreased} " +
            $"removeFrame={_removeFrame} removeObservedHost={_removeObservedHost} removeObservedOffset={_removeObservedOffset} removeSquashTicks={_removeObservedSquashTicks} " +
            $"freedFrame={_freedFrame} freedObservedOffset={_freedObservedOffset} firstLimbOffset={_firstLimbOffset} limbsGoneOffset={_limbsGoneOffset} " +
            $"sawLimbsAfterRemove={_sawLimbsAfterRemove} finalLimbs={(IsInsideTree() ? CountLimbs(out _) : 0)} lastSnapshotMowedFrame={_lastSnapshotMowedFrame} " +
            $"finalHost={_runtime?.Tick} finalBattle={_runtime?.BattleTick} finalMowerPhase={_runtime?.MowerPhaseFor(MowerRow)} finalMowerX={_runtime?.MowerX(MowerRow):F3} " +
            $"finalMowerRun={_runtime?.MowerRunTicks(MowerRow)} finalSpeed={_runtime?.MowerLastSpeed(MowerRow):F3}");
        _csv?.Flush();
        _csv?.Dispose();
        _events?.Flush();
        _events?.Dispose();
        if (IsInsideTree())
            GetTree().Quit(exitCode);
    }
}
