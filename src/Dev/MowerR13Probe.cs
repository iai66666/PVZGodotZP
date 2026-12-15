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
/// r13 real-time mower evidence probe. Runs LevelScene on the normal SimClock (no manual
/// Step, no TimeScale), at real Engine.MaxFps=30/60. Records per rendered frame the mower
/// X/speed/chomp/tick count, the runtime mAnimTime + GetFrameTime cursor, the actual
/// ReanimPlayer cursor/frame, the source-model cursor, the pre-fix cursor formula, and the
/// squashed zombie overlay T+0..T+51 state (2 Reanimation::Update calls/tick). Shots are saved at chosen offsets.
/// </summary>
public partial class MowerR13Probe : Node
{
    private int _fps = 60;
    private int _maxOffset = 310;
    private string _outDir = string.Empty;
    private string _tag = "r13";
    private string _shotMode = "none";
    private const int MowerRow = 2;
    private const int AnimFrameCount = 17;

    private LevelScene? _level;
    private LevelRuntime? _runtime;
    private Node2D? _entityLayer;
    private IActorCombatBridge? _combat;
    private Dictionary<int, ReanimPlayer>? _mowerNodes;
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
    private int _hitHostTick = -1;
    private int _hitBattleTick = -1;
    private int _removeFrame = -1;
    private int _removeOffset = -1;
    private int _removeRequestedHost = -1;
    private int _removeRequestedSquashTicks = -1;

    private float _prevCursor = -1f;
    private int _wrapCount;
    private string _wraps = string.Empty;
    private float _maxOldDelta;
    private int _maxOldDeltaRun;
    private float _maxSourceModelError;
    private float _maxViewMismatch;
    private bool _sawViewMismatch;
    private bool _sawCursorWentBackwards;
    private float _firstRunCursor;
    private int _firstRunTicks = -1;
    private int _lastRunTicks = -1;

    private readonly HashSet<int> _shotTargets = new();
    private readonly HashSet<int> _shotTaken = new();

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        ProcessPriority = 1000;
        var targets = "5,12,25,40,49,50,51,52,76,126";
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
            else if (arg.StartsWith("--shot-targets=", StringComparison.OrdinalIgnoreCase))
                targets = arg["--shot-targets=".Length..];
        }
        foreach (var part in targets.Split(',', StringSplitOptions.RemoveEmptyEntries))
            if (int.TryParse(part.Trim(), out var t))
                _shotTargets.Add(t);

        _fps = Math.Clamp(_fps, 10, 240);
        if (string.IsNullOrWhiteSpace(_outDir))
            _outDir = Path.Combine(ProjectSettings.GlobalizePath("res://"), "work", "r13", _tag);
        _outDir = Path.GetFullPath(_outDir);
        Directory.CreateDirectory(_outDir);

        Engine.MaxFps = _fps;
        Engine.TimeScale = 1.0;
        _csv = new StreamWriter(Path.Combine(_outDir, "frames.csv"), false, new UTF8Encoding(false)) { AutoFlush = true };
        _events = new StreamWriter(Path.Combine(_outDir, "events.log"), false, new UTF8Encoding(false)) { AutoFlush = true };
        _csv.WriteLine(string.Join(",", new[]
        {
            "frame", "deltaMs", "elapsed", "hostTick", "battleTick", "offset",
            "mowerPhase", "mowerX", "mowerRun", "mowerSpeed", "mowerChomp", "mowerKills",
            "animTime", "cursorRuntime", "playerCursor", "playerGlobalFrame", "playerAnim", "playerVisible",
            "expectedCursor", "oldCursor", "oldDelta", "sourceModelError",
            "squashStarted", "squashTicks", "squashAnimTime", "squashFrame", "removeRequested",
            "actorValid", "actorVisible", "actorQueued", "limbCount"
        }));

        var scene = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn");
        _level = scene.Instantiate<LevelScene>();
        AddChild(_level);
        _runtime = PrivateField<LevelRuntime>(_level, "_runtime");
        _entityLayer = PrivateField<Node2D>(_level, "_entityLayer");
        _mowerNodes = PrivateField<Dictionary<int, ReanimPlayer>>(_level, "_mowerNodes");
        _combat = _runtime?.Bridge as IActorCombatBridge;
        if (_runtime is null || _entityLayer is null || _combat is null)
        {
            GD.PrintErr("R13 PROBE INIT FAIL runtime/entityLayer/combat missing");
            Finish(1);
            return;
        }
        _started = true;
        Log($"R13 START fps={_fps} tag={_tag} engineMaxFps={Engine.MaxFps} phase={_runtime.Phase} battle={_runtime.BattleTick} args=[{string.Join(' ', OS.GetCmdlineUserArgs())}]");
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

    private static string F(float v) => v.ToString("0.######", CultureInfo.InvariantCulture);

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
                Log($"R13 ZOMBIE_FOUND handle={_state.Handle} x={_state.X:F3} y={_state.Y:F3} row={_state.Row}");
                break;
            }
        }
    }

    private int CountLimbs()
    {
        var count = 0;
        foreach (var n in GetTree().GetNodesInGroup("zombie_limb_particle"))
        {
            if (n is LimbParticleNode p && GodotObject.IsInstanceValid(p) && !p.IsQueuedForDeletion())
                count++;
        }
        return count;
    }

    private async System.Threading.Tasks.Task CaptureShotCore(string name)
    {
        try
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            var image = GetViewport().GetTexture().GetImage();
            if (image is null)
            {
                Log($"R13 SHOT_FAIL null name={name}");
                return;
            }
            if (image.GetWidth() != 800 || image.GetHeight() != 600)
                image.Resize(800, 600, Image.Interpolation.Bilinear);
            var path = Path.Combine(_outDir, name);
            var error = image.SavePng(path);
            Log($"R13 SHOT {name} error={error}");
        }
        catch (Exception ex)
        {
            Log($"R13 SHOT_EXCEPTION name={name}: {ex.Message}");
        }
    }

    private void Shot(int target, int offset)
    {
        if (_shotMode == "none" || !_shotTaken.Add(target))
            return;
        var name = $"r13_{_tag}_t{target:D3}_obs{offset:D3}_f{_frame:D3}.png";
        _ = CaptureShotCore(name);
    }

    private static float SourceModelCursor(int runTicks, out float animTime)
    {
        var u = 0f;
        for (var i = 0; i < runTicks; i++)
        {
            u += 70f * 0.01f / AnimFrameCount;
            while (u >= 1f)
                u -= 1f;
        }
        animTime = u;
        return u * (AnimFrameCount - 1);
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
            _hitHostTick = rt.Tick - state.MowerSquashTicks;
            _hitBattleTick = rt.BattleTick - state.MowerSquashTicks;
            Log($"R13 HIT fps={_fps} frame={_frame} host={rt.Tick} battle={rt.BattleTick} squashTicks={state.MowerSquashTicks} " +
                $"derivedHitHost={_hitHostTick} derivedHitBattle={_hitBattleTick} mowerPhase={rt.MowerPhaseFor(MowerRow)} " +
                $"mowerX={rt.MowerX(MowerRow):F3} mowerRun={rt.MowerRunTicks(MowerRow)} chomp={rt.MowerChompTicks(MowerRow)} kills={rt.MowerKills(MowerRow)}");
        }
        if (_hitHostTick >= 0)
            offset = rt.Tick - _hitHostTick;

        string mowerPhase = rt.MowerPhaseFor(MowerRow).ToString();
        var mowerX = rt.MowerX(MowerRow);
        var mowerRun = rt.MowerRunTicks(MowerRow);
        var mowerSpeed = rt.MowerLastSpeed(MowerRow);
        var mowerChomp = rt.MowerChompTicks(MowerRow);
        var mowerKills = rt.MowerKills(MowerRow);
        var mowerVisible = rt.IsMowerVisible(MowerRow);
        var animTime = rt.MowerAnimTime(MowerRow);
        var cursorRuntime = rt.MowerAnimFrame(MowerRow);
        var expectedCursor = SourceModelCursor(mowerRun, out var expectedTime);
        var oldCursor = mowerRun <= 0 ? 0f : (mowerRun * 0.7f) % 17f;
        var oldDelta = oldCursor - cursorRuntime;
        var sourceModelError = MathF.Abs(expectedCursor - cursorRuntime);
        var oldAbs = MathF.Abs(oldDelta);
        if (mowerRun > 0 && mowerPhase == "Running")
        {
            if (oldAbs > _maxOldDelta)
            {
                _maxOldDelta = oldAbs;
                _maxOldDeltaRun = mowerRun;
            }
            if (sourceModelError > _maxSourceModelError)
                _maxSourceModelError = sourceModelError;
            if (_firstRunTicks < 0)
            {
                _firstRunTicks = mowerRun;
                _firstRunCursor = cursorRuntime;
            }
            _lastRunTicks = mowerRun;
        }

        var playerCursor = float.NaN;
        var playerGlobalFrame = -1;
        var playerAnim = string.Empty;
        var playerVisible = false;
        if (_mowerNodes is not null && _mowerNodes.TryGetValue(MowerRow, out var player) && GodotObject.IsInstanceValid(player))
        {
            playerCursor = player.Cursor;
            playerGlobalFrame = player.CurrentGlobalFrame;
            playerAnim = player.CurrentAnimation?.Name ?? string.Empty;
            playerVisible = player.Visible;
            if (mowerPhase == "Running" && mowerRun > 0)
            {
                var mismatch = MathF.Abs(playerCursor - cursorRuntime);
                if (mismatch > _maxViewMismatch)
                    _maxViewMismatch = mismatch;
                if (mismatch > 0.01f)
                {
                    _sawViewMismatch = true;
                    if (_sawViewMismatch && _maxViewMismatch == mismatch)
                        Log($"R13 VIEW_MISMATCH frame={_frame} host={rt.Tick} run={mowerRun} playerCursor={playerCursor:F5} runtimeCursor={cursorRuntime:F5} mismatch={mismatch:F5}");
                }
            }
        }

        if (mowerPhase == "Running" && mowerRun > 0)
        {
            if (_prevCursor >= 0f && cursorRuntime < _prevCursor - 0.5f)
            {
                _wrapCount++;
                _sawCursorWentBackwards = true;
                _wraps += $"[run={mowerRun} {_prevCursor:F3}->{cursorRuntime:F3} host={rt.Tick}]";
                Log($"R13 WRAP frame={_frame} host={rt.Tick} run={mowerRun} cursor {_prevCursor:F4}->{cursorRuntime:F4}");
            }
            _prevCursor = cursorRuntime;
        }
        else
        {
            _prevCursor = -1f;
        }

        var squashStarted = state?.MowerSquashStarted ?? false;
        var squashTicks = state?.MowerSquashTicks ?? -1;
        var squashAnimTime = state?.MowerAnimTime ?? 0f;
        var squashFrame = state?.MowerSquashFrame ?? 0f;
        var removeRequested = state?.RemoveRequested ?? false;
        var actorVisible = actorValid && _actor!.Visible;
        var actorQueued = actorValid && _actor!.IsQueuedForDeletion();
        var limbCount = CountLimbs();
        // state is a managed reference into the actor; once the node is freed, keep reading the
        // last state only while the actor is valid; after that just report -1 for actor fields.
        if (!actorValid)
        {
            squashStarted = false; squashTicks = -1; squashAnimTime = 0f; squashFrame = 0f;
            removeRequested = false; actorVisible = false; actorQueued = false;
        }

        var cols = new object[]
        {
            _frame, F((float)(_lastDelta * 1000d)), F((float)_elapsed), rt.Tick, rt.BattleTick, offset,
            mowerPhase, F(mowerX), mowerRun, F(mowerSpeed), mowerChomp, mowerKills,
            F(animTime), F(cursorRuntime), F(playerCursor), playerGlobalFrame, playerAnim, playerVisible,
            F(expectedCursor), F(oldCursor), F(oldDelta), F(sourceModelError),
            squashStarted, squashTicks, F(squashAnimTime), F(squashFrame), removeRequested,
            actorValid, actorVisible, actorQueued, limbCount
        };
        _csv!.WriteLine(string.Join(",", cols.Select(c => Convert.ToString(c, CultureInfo.InvariantCulture))));

        if (_wasSquashed && offset >= 0)
        {
            if (removeRequested && _removeFrame < 0)
            {
                _removeFrame = _frame;
                _removeOffset = offset;
                _removeRequestedHost = rt.Tick;
                _removeRequestedSquashTicks = squashTicks;
                Log($"R13 REMOVE_REQUESTED fps={_fps} frame={_frame} host={rt.Tick} offset={offset} squashTicks={squashTicks} " +
                    $"mowerX={mowerX:F3} mowerRun={mowerRun} chomp={mowerChomp} actorValid={actorValid} limbCount={limbCount}");
            }
            foreach (var target in _shotTargets)
            {
                if (offset >= target && !_shotTaken.Contains(target))
                {
                    if (_shotMode == "none")
                    {
                        _shotTaken.Add(target);
                        continue;
                    }
                    if (_shotMode == "post" && target < 51)
                        continue;
                    Log($"R13 TARGET fps={_fps} frame={_frame} target={target} observedOffset={offset} host={rt.Tick} " +
                        $"squashTicks={squashTicks} squashFrame={squashFrame:F4} remove={removeRequested} actorValid={actorValid} " +
                        $"mowerX={mowerX:F3} mowerRun={mowerRun} cursor={cursorRuntime:F4} playerCursor={playerCursor:F4} limbCount={limbCount}");
                    Shot(target, offset);
                }
            }
        }

        if (_wasSquashed && offset >= _maxOffset && _removeFrame >= 0)
            Finish(0);
    }

    private void Finish(int exitCode)
    {
        if (_done)
            return;
        _done = true;
        var finalX = _runtime?.MowerX(MowerRow) ?? 0f;
        var finalPhase = _runtime?.MowerPhaseFor(MowerRow).ToString() ?? "";
        Log($"R13 SUMMARY fps={_fps} tag={_tag} exit={exitCode} frames={_frame} elapsed={_elapsed:F3} measuredFps={(_frame / Math.Max(0.001, _elapsed)):F2} " +
            $"hitHost={_hitHostTick} hitBattle={_hitBattleTick} removeFrame={_removeFrame} removeObservedOffset={_removeOffset} " +
            $"removeRequestedHost={_removeRequestedHost} removeSquashTicks={_removeRequestedSquashTicks} " +
            $"firstRunTicks={_firstRunTicks} firstRunCursor={_firstRunCursor:F5} lastRunTicks={_lastRunTicks} " +
            $"wrapCount={_wrapCount} wraps={_wraps} maxOldDelta={_maxOldDelta:F5} maxOldDeltaRun={_maxOldDeltaRun} " +
            $"maxSourceModelError={_maxSourceModelError:F7} maxViewMismatch={_maxViewMismatch:F7} sawViewMismatch={_sawViewMismatch} " +
            $"sawCursorWentBackwards={_sawCursorWentBackwards} finalMowerPhase={finalPhase} finalMowerX={finalX:F3} " +
            $"finalMowerRun={_runtime?.MowerRunTicks(MowerRow)} finalSpeed={_runtime?.MowerLastSpeed(MowerRow):F4}");
        _csv?.Flush();
        _csv?.Dispose();
        _events?.Flush();
        _events?.Dispose();
        if (IsInsideTree())
            GetTree().Quit(exitCode);
    }
}
