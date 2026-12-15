using System;
using System.Collections;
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
/// r10 real-time mower evidence probe. Unlike ZombieMowerBattleProbe (which freezes
/// Engine.TimeScale and calls runtime.Step by hand), this probe lets the real
/// LevelScene._Process/SimClock run at the requested MaxFps, and records every rendered
/// frame around the mower hit: actor validity/visibility, body overlay/cursor, limb
/// particles, mower phase/position, plus a real Space-style pause/resume at T+40 and
/// after the mower corpse removal. Evidence only; no gameplay code is changed here.
/// </summary>
public partial class MowerR10Probe : Node
{
    private int _fps = 60;
    private string _outDir = string.Empty;
    private bool _pauseDemo = true;
    private string _tag = "realtime";
    private string _shotMode = "all";
    private int _maxOffset = 322;
    private const int MowerRow = 2;

    private LevelScene? _level;
    private LevelRuntime? _runtime;
    private Node2D? _entityLayer;
    private System.Collections.IDictionary? _mowerNodes;
    private MethodInfo? _setPausedMethod;
    private Actor? _actor;
    private ActorInstance? _state;
    private ReanimPlayer? _mowerNode;
    private StreamWriter? _csv;
    private StreamWriter? _events;

    private int _frame;
    private double _elapsed;
    private bool _started;
    private bool _done;
    private int _killBattleTick = -1;
    private int _killHostTick = -1;
    private readonly HashSet<string> _shots = new();
    // source-r13: the mower overlay is updated twice per tick -> T+50 last live frame, T+51
    // UpdateMowered cleanup. Targets cover the new visible window and the limb particles after it.
    private static readonly int[] Targets = { 5, 10, 12, 20, 25, 30, 40, 49, 50, 51, 52, 54, 58, 64, 76, 100, 130, 180, 230, 300 };

    private bool _prePauseDone;
    private bool _postPauseDone;
    private bool _pausedByProbe;
    private string _pausePhase = string.Empty;
    private int _pauseFrames;
    private int _pauseHoldFrames;
    private string _pauseStartRow = string.Empty;
    private int _pauseStartTick;
    private int _pauseStartHost;
    private string _pauseStartSummary = string.Empty;

    private bool _wasSquashed;
    private bool _actorWasAlive;
    private int _removeSeenOffset = -1;
    private int _freedSeenOffset = -1;
    private int _firstParticlesOffset = -1;
    private int _particlesGoneOffset = -1;
    private int _postRemovalValidFrames;
    private bool _sawParticlesAfterRemove;
    private double _lastMowerX = double.NaN;
    private int _lastMowerMoveOffset = -1;
    private int _pauseChecks;
    private int _pauseChecksPassed;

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
            else if (arg.StartsWith("--no-pause=", StringComparison.OrdinalIgnoreCase))
                _pauseDemo = arg["--no-pause=".Length..] != "1";
            else if (arg.StartsWith("--probe-shots=", StringComparison.OrdinalIgnoreCase))
                _shotMode = arg["--probe-shots=".Length..];
            else if (arg.StartsWith("--max-offset=", StringComparison.OrdinalIgnoreCase))
                int.TryParse(arg[13..], out _maxOffset);
        }
        _fps = Math.Clamp(_fps, 10, 240);
        if (string.IsNullOrWhiteSpace(_outDir))
            _outDir = Path.Combine(ProjectSettings.GlobalizePath("res://"), "work", "r10", _tag + _fps);
        _outDir = Path.GetFullPath(_outDir);
        Directory.CreateDirectory(_outDir);

        Engine.MaxFps = _fps;
        Engine.TimeScale = 1.0;
        _csv = new StreamWriter(Path.Combine(_outDir, "frames.csv"), false, new UTF8Encoding(false)) { AutoFlush = true };
        _events = new StreamWriter(Path.Combine(_outDir, "events.log"), false, new UTF8Encoding(false)) { AutoFlush = true };
        _csv.WriteLine("frame,deltaMs,elapsed,battleTick,hostTick,offset,phase,zombieValid,zombieQueued,zombieInTree,zombieVisible,worldX,worldY,squashStarted,squashTicks,animTime,squashFrame,deathStarted,removeRequested,health,actorValid,actorQueued,actorVisible,actorZ,spriteValid,spriteVisible,bodyValid,bodyVisible,bodyAnim,bodyCursor,bodyAuto,bodyLastDrawn,bodyOverlay,headValid,headVisible,headAnim,headLastDrawn,mowerPhase,mowerX,mowerRun,mowerSpeed,mowerAnim,mowerVisible,mowerNodeVisible,mowerNodePos,mowerZ,mowerLastDrawn,limbCount,limbs,treePaused,probePaused,pauseTag,event");

        var scene = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn");
        _level = scene.Instantiate<LevelScene>();
        AddChild(_level);
        _runtime = PrivateField<LevelRuntime>(_level, "_runtime");
        _entityLayer = PrivateField<Node2D>(_level, "_entityLayer");
        _mowerNodes = PrivateField<System.Collections.IDictionary>(_level, "_mowerNodes");
        _setPausedMethod = typeof(LevelScene).GetMethod("SetPaused", BindingFlags.Instance | BindingFlags.NonPublic);
        if (_runtime is null || _entityLayer is null || _setPausedMethod is null)
        {
            GD.PrintErr("R10 PROBE INIT FAIL runtime/entityLayer/SetPaused missing");
            Finish(1);
            return;
        }
        _started = true;
        Log($"R10 START fps={_fps} engineMaxFps={Engine.MaxFps} phase={_runtime.Phase} battle={_runtime.BattleTick} args=[{string.Join(' ', OS.GetCmdlineUserArgs())}]");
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
                Log($"R10 ZOMBIE FOUND handle={_state.Handle} x={_state.X:F3} y={_state.Y:F3} row={_state.Row}");
                break;
            }
        }
    }

    private string F(float v) => v.ToString("0.######", CultureInfo.InvariantCulture);

    private static string Tx(in Transform2D t) =>
        string.Join(";", new[] { t.X.X, t.X.Y, t.Y.X, t.Y.Y, t.Origin.X, t.Origin.Y }
            .Select(v => v.ToString("0.######", CultureInfo.InvariantCulture)));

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

    private string BuildRow(out int limbCount, out string limbs, out string eventText)
    {
        var rt = _runtime!;
        var inv = CultureInfo.InvariantCulture;
        var offset = _killHostTick >= 0 ? rt.Tick - _killHostTick : -1;
        var state = _state;
        var actorValid = _actor is not null && GodotObject.IsInstanceValid(_actor);
        var zombieValid = actorValid && _actor!.IsInsideTree();
        var zombieQueued = actorValid && _actor!.IsQueuedForDeletion();
        var zombieVisible = actorValid && _actor!.Visible;
        var worldX = state?.X ?? float.NaN;
        var worldY = state?.Y ?? float.NaN;
        var squashTicks = state?.MowerSquashTicks ?? -1;
        var animTime = state?.MowerAnimTime ?? 0f;
        var squashFrame = state?.MowerSquashFrame ?? 0f;
        var deathStarted = state?.DeathStarted ?? false;
        var removeRequested = state?.RemoveRequested ?? false;
        var health = state?.Health ?? -1;
        string actorZ = "", spriteValid = "False", spriteVisible = "", bodyValid = "False", bodyVisible = "",
            bodyAnim = "", bodyCursor = "", bodyAuto = "", bodyLastDrawn = "", bodyOverlay = "",
            headValid = "False", headVisible = "", headAnim = "", headLastDrawn = "";
        if (actorValid)
        {
            try
            {
                actorZ = _actor!.ZIndex.ToString(inv);
                var sprite = _actor.Sprite;
                if (sprite is not null && GodotObject.IsInstanceValid(sprite))
                {
                    spriteValid = "True";
                    spriteVisible = sprite.Visible.ToString();
                    var body = sprite.Body;
                    if (body is not null && GodotObject.IsInstanceValid(body))
                    {
                        bodyValid = "True";
                        bodyVisible = body.Visible.ToString();
                        bodyAnim = body.CurrentAnimation?.Name ?? "";
                        bodyCursor = F(body.Cursor);
                        bodyAuto = body.AutoAdvance.ToString();
                        bodyLastDrawn = body.LastDrawnPartCount.ToString(inv);
                        bodyOverlay = Tx(body.OverlayTransform);
                    }
                    var head = sprite.Head;
                    if (head is not null && GodotObject.IsInstanceValid(head))
                    {
                        headValid = "True";
                        headVisible = head.Visible.ToString();
                        headAnim = head.CurrentAnimation?.Name ?? "";
                        headLastDrawn = head.LastDrawnPartCount.ToString(inv);
                    }
                }
            }
            catch (ObjectDisposedException)
            {
                actorValid = false;
                zombieValid = false;
                spriteValid = "False";
            }
        }

        var mowerPhase = rt.MowerPhaseFor(MowerRow).ToString();
        var mowerX = rt.MowerX(MowerRow);
        var mowerRun = rt.MowerRunTicks(MowerRow);
        var mowerSpeed = rt.MowerLastSpeed(MowerRow);
        var mowerAnim = rt.MowerAnimFrame(MowerRow);
        var mowerVisible = rt.IsMowerVisible(MowerRow);
        var mowerNode = GetMowerNode();
        var mowerNodeVisible = mowerNode is not null && GodotObject.IsInstanceValid(mowerNode) && mowerNode.Visible;
        var mowerNodePos = mowerNode is not null && GodotObject.IsInstanceValid(mowerNode) ? mowerNode.Position : Vector2.Zero;
        var mowerZ = mowerNode is not null && GodotObject.IsInstanceValid(mowerNode) ? mowerNode.ZIndex : -999;
        string mowerLastDrawn = mowerNode is not null && GodotObject.IsInstanceValid(mowerNode) ? mowerNode.LastDrawnPartCount.ToString(inv) : "";
        limbs = LimbText(out limbCount, out var anyFrozen);
        _ = anyFrozen;

        var treePaused = GetTree().Paused;
        var pauseTag = _pausedByProbe ? _pausePhase : "";

        // event column is filled after logging transitions; default empty.
        eventText = string.Empty;
        var cols = new List<string>
        {
            _frame.ToString(inv), F((float)(_lastDelta * 1000d)), F((float)_elapsed), rt.BattleTick.ToString(inv), rt.Tick.ToString(inv),
            offset.ToString(inv), rt.Phase.ToString(), zombieValid.ToString(), zombieQueued.ToString(), zombieValid ? _actor!.IsInsideTree().ToString() : "False",
            zombieVisible.ToString(), F(worldX), F(worldY), (state?.MowerSquashStarted ?? false).ToString(), squashTicks.ToString(inv),
            F(animTime), F(squashFrame), deathStarted.ToString(), removeRequested.ToString(), health.ToString(inv),
            actorValid.ToString(), zombieQueued.ToString(), actorValid && _actor!.Visible ? "True" : "False", actorZ,
            spriteValid, spriteVisible, bodyValid, bodyVisible, bodyAnim, bodyCursor, bodyAuto, bodyLastDrawn, bodyOverlay,
            headValid, headVisible, headAnim, headLastDrawn,
            mowerPhase, F(mowerX), mowerRun.ToString(inv), F(mowerSpeed), F(mowerAnim), mowerVisible.ToString(),
            mowerNodeVisible.ToString(), F(mowerNodePos.X) + " " + F(mowerNodePos.Y), mowerZ.ToString(inv), mowerLastDrawn,
            limbCount.ToString(inv), limbs, treePaused.ToString(), _pausedByProbe.ToString(), pauseTag, eventText
        };
        return string.Join(",", cols);
    }

    private double _lastDelta;

    private ReanimPlayer? GetMowerNode()
    {
        if (_mowerNodes is null)
            return null;
        if (_mowerNodes.Contains(MowerRow))
            return _mowerNodes[MowerRow] as ReanimPlayer;
        return null;
    }

    private void InvokeSetPaused(bool paused, bool dialog)
    {
        _setPausedMethod!.Invoke(_level, new object[] { paused, dialog });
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
                Log($"R10 SHOT FAIL null name={name}");
                return;
            }
            if (image.GetWidth() != 800 || image.GetHeight() != 600)
                image.Resize(800, 600, Image.Interpolation.Bilinear);
            var path = Path.Combine(_outDir, name);
            var error = image.SavePng(path);
            Log($"R10 SHOT {name} error={error}");
        }
        catch (Exception ex)
        {
            Log($"R10 SHOT EXCEPTION name={name}: {ex.Message}");
        }
    }

    private static string FirstCell(string row, int index)
    {
        var parts = row.Split(',');
        return index >= 0 && index < parts.Length ? parts[index] : string.Empty;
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

        // Pause handling: while paused only this Always probe and LevelScene's Always UI
        // layers process; the Pausable entity/mower nodes and runtime.Advance must not.
        if (_pausedByProbe && _pauseFrames > 0)
        {
            _pauseFrames++;
            var holdRow = BuildRow(out _, out _, out _);
            _csv!.WriteLine(holdRow);
            if (_pauseFrames == _pauseHoldFrames - 1)
                CaptureShotAsync($"r10_pause_{_pausePhase}_hold_f{_frame:D3}.png");
            if (_pauseFrames >= _pauseHoldFrames)
            {
                var now = BuildRow(out _, out _, out _);
                var nowSummary = Summary(now);
                var same = string.Equals(_pauseStartSummary, nowSummary, StringComparison.Ordinal);
                _pauseChecks++;
                if (same) _pauseChecksPassed++;
                Log($"R10 PAUSE_CHECK phase={_pausePhase} fps={_fps} openedFrame={_pauseStartFrame} closedFrame={_frame} heldFrames={_pauseFrames} " +
                    $"startBattle={FirstCell(_pauseStartRow, 3)} endBattle={FirstCell(now, 3)} startHost={FirstCell(_pauseStartRow, 4)} endHost={FirstCell(now, 4)} " +
                    $"startSquashTicks={FirstCell(_pauseStartRow, 14)} endSquashTicks={FirstCell(now, 14)} startLimbCount={FirstCell(_pauseStartRow, 47)} endLimbCount={FirstCell(now, 47)} " +
                    $"treePaused={GetTree().Paused} stateUnchanged={same} " +
                    $"start=[{_pauseStartSummary}] end=[{nowSummary}]");
                InvokeSetPaused(false, false);
                Log($"R10 PAUSE RESUME phase={_pausePhase} frame={_frame} battle={rt.BattleTick} host={rt.Tick} treePaused={GetTree().Paused}");
                _pausedByProbe = false;
                _pausePhase = string.Empty;
                _pauseFrames = 0;
            }
            return;
        }

        if (!_wasSquashed && state is not null && state.MowerSquashStarted)
        {
            _wasSquashed = true;
            // Recover the actual hit tick: this real-time probe may first observe the hit a
            // tick or two later because one rendered frame consumes several 100 Hz ticks.
            _killBattleTick = rt.BattleTick - state.MowerSquashTicks;
            _killHostTick = rt.Tick - state.MowerSquashTicks;
            Log($"R10 KILL fps={_fps} observedFrame={_frame} observedBattle={rt.BattleTick} observedTicks={state.MowerSquashTicks} " +
                $"killBattleTick={_killBattleTick} killHostTick={_killHostTick} mowerX={rt.MowerX(MowerRow):F3} phase={rt.MowerPhaseFor(MowerRow)}");
            if (_shotMode != "none")
                CaptureShotAsync($"r10_{_tag}_{_fps}_observed_kill_f{_frame:D3}.png");
        }

        var offset = _killHostTick >= 0 ? rt.Tick - _killHostTick : -1;
        if (_wasSquashed)
        {
            if (state is not null && state.RemoveRequested && _removeSeenOffset < 0)
            {
                _removeSeenOffset = offset;
                Log($"R10 REMOVE_REQUESTED fps={_fps} frame={_frame} offset={offset} battle={rt.BattleTick} host={rt.Tick} " +
                    $"squashTicks={state.MowerSquashTicks} actorValid={actorValid} queued={(actorValid && _actor!.IsQueuedForDeletion())} " +
                    $"visible={(actorValid && _actor!.Visible)} mowerX={rt.MowerX(MowerRow):F3} mowerPhase={rt.MowerPhaseFor(MowerRow)}");
            }
            if (_state is not null && _removeSeenOffset >= 0 && !actorValid && _freedSeenOffset < 0)
            {
                _freedSeenOffset = offset;
                Log($"R10 ACTOR_FREED fps={_fps} frame={_frame} offset={offset} battle={rt.BattleTick} host={rt.Tick} " +
                    $"mowerX={rt.MowerX(MowerRow):F3} mowerRun={rt.MowerRunTicks(MowerRow)}");
            }
            if (!actorValid && _removeSeenOffset >= 0)
                _postRemovalValidFrames++;
        }

        var limbCountNow = CountLimbs(out _);
        if (limbCountNow > 0 && _firstParticlesOffset < 0 && _wasSquashed)
        {
            _firstParticlesOffset = offset;
            Log($"R10 LIMBS_FIRST fps={_fps} frame={_frame} offset={offset} count={limbCountNow}");
        }
        if (limbCountNow > 0 && _removeSeenOffset >= 0)
            _sawParticlesAfterRemove = true;
        if (limbCountNow == 0 && _firstParticlesOffset >= 0 && _particlesGoneOffset < 0)
        {
            _particlesGoneOffset = offset;
            Log($"R10 LIMBS_GONE fps={_fps} frame={_frame} offset={offset} battle={rt.BattleTick} host={rt.Tick}");
        }

        var mowerXNow = rt.MowerX(MowerRow);
        if (!double.IsNaN(_lastMowerX) && Math.Abs(mowerXNow - _lastMowerX) > 1e-5 && _wasSquashed)
            _lastMowerMoveOffset = offset;
        _lastMowerX = mowerXNow;

        // Start pre-removal pause once squash reaches T+40 (draw frame may jump past 40).
        if (_pauseDemo && !_prePauseDone && state is not null && state.MowerSquashStarted && state.MowerSquashTicks >= 40 && !state.RemoveRequested)
        {
            _prePauseDone = true;
            BeginPause("preRemove", offset);
        }
        else if (_pauseDemo && _prePauseDone && !_postPauseDone && !_pausedByProbe && _postRemovalValidFrames >= 2 && limbCountNow > 0)
        {
            _postPauseDone = true;
            BeginPause("postRemove", offset);
        }

        var row = BuildRow(out var limbCount, out var limbs, out _);
        _csv!.WriteLine(row);

        if (!_pausedByProbe && _wasSquashed && offset >= 0)
        {
            foreach (var target in Targets)
            {
                if (offset < target)
                    continue;
                var key = $"t{target}";
                if (!_shots.Add(key))
                    continue;
                if (target > _maxOffset)
                    continue;
                if (_shotMode == "none")
                    continue;
                if (_shotMode == "key" && target is not (25 or 40 or 50 or 51 or 76 or 180 or 300))
                    continue;
                var name = $"r10_{_tag}_{_fps}_target{target:D3}_observed{offset:D3}_f{_frame:D3}.png";
                Log($"R10 TARGET fps={_fps} frame={_frame} target={target} observedOffset={offset} battle={rt.BattleTick} host={rt.Tick} " +
                    $"squashTicks={state?.MowerSquashTicks} remove={state?.RemoveRequested} actorValid={actorValid} actorQueued={(actorValid && _actor!.IsQueuedForDeletion())} " +
                    $"actorVisible={(actorValid && _actor!.Visible)} limbCount={limbCount} mowerX={rt.MowerX(MowerRow):F3} mowerRun={rt.MowerRunTicks(MowerRow)} mowerVisible={rt.IsMowerVisible(MowerRow)} shot={name}");
                CaptureShotAsync(name);
            }
        }

        if (_wasSquashed && offset >= _maxOffset && !_pausedByProbe && limbCountNow == 0)
            Finish(0);
    }

    private int _pauseStartFrame;

    private void BeginPause(string phase, int offset)
    {
        _pausedByProbe = true;
        _pausePhase = phase;
        _pauseFrames = 1;
        _pauseHoldFrames = Math.Max(12, (int)Math.Round(_fps * 0.5));
        _pauseStartFrame = _frame;
        InvokeSetPaused(true, true);
        _pauseStartRow = BuildRow(out _, out _, out _);
        _pauseStartSummary = Summary(_pauseStartRow);
        Log($"R10 PAUSE OPEN phase={phase} fps={_fps} frame={_frame} offset={offset} battle={_runtime!.BattleTick} host={_runtime.Tick} " +
            $"treePaused={GetTree().Paused} holdFrames={_pauseHoldFrames} start=[{_pauseStartSummary}]");
        CaptureShotAsync($"r10_pause_{phase}_open_f{_frame:D3}.png");
    }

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

    // Fields that must be identical for a true pause: simulation clock, squash cursor,
    // body overlay/cursor, actor visibility, limb particle age/position/spin, mower.
    private static string Summary(string row)
    {
        var p = row.Split(',');
        // columns (0-based): see header in _Ready
        // 7..48 = zombieValid .. limbs (all gameplay-visible state, excluding volatile
        // frame/time/treePaused/probePaused/pauseTag and the trailing event column).
        return string.Join("|", Enumerable.Range(7, 42).Select(i => i < p.Length ? p[i] : ""));
    }

    private void Finish(int exitCode)
    {
        if (_done)
            return;
        _done = true;
        if (_runtime is not null)
        {
            Log($"R10 SUMMARY fps={_fps} tag={_tag} exit={exitCode} frame={_frame} elapsed={_elapsed:F3}s measuredFps={(_frame / Math.Max(0.001, _elapsed)):F2} " +
                $"killBattleTick={_killBattleTick} killHostTick={_killHostTick} removeSeenOffset={_removeSeenOffset} actorFreedOffset={_freedSeenOffset} " +
                $"firstLimbsOffset={_firstParticlesOffset} limbsGoneOffset={_particlesGoneOffset} pauseChecks={_pauseChecks} pausePassed={_pauseChecksPassed} " +
                $"finalBattle={_runtime.BattleTick} finalPhase={_runtime.Phase} mowerFinalPhase={_runtime.MowerPhaseFor(MowerRow)} mowerX={_runtime.MowerX(MowerRow):F3} " +
                $"mowerRun={_runtime.MowerRunTicks(MowerRow)} mowerLastMoveOffset={_lastMowerMoveOffset} finalLimbs={CountLimbs(out _)}");
        }
        _csv?.Flush();
        _csv?.Dispose();
        _events?.Flush();
        _events?.Dispose();
        if (IsInsideTree())
            GetTree().Quit(exitCode);
    }
}
