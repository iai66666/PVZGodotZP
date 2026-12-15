using System;
using System.Globalization;
using System.Reflection;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Combat;

namespace PVZGodotZP.Dev;

/// <summary>
/// r13-shadow dev probe. Loads the real LevelScene, freezes real time (Engine.TimeScale=0)
/// and manually steps the fixed 100 Hz LevelRuntime to --probe-shot-tick, so 30/60 runs
/// capture the exact same battle tick. Logs the live projectile and GroundShadowLayer
/// items at capture time. Run:
///   godot --path . --resolution 800x600 -- --scene=res://src/Dev/ShadowR13Probe.tscn
///        --level=1-1 --start-phase=battle --auto-demo --mute --max-fps=60
///        --probe-shot-tick=2736 --probe-shot=work/r13-shadow/after60.png
/// </summary>
public partial class ShadowR13Probe : Node
{
    private LevelScene? _level;
    private LevelRuntime? _runtime;
    private Node2D? _entityRoot;
    private int _shotTick = -1;
    private string _shotPath = string.Empty;
    private int _fps = 60;
    private bool _shotRequested;
    private bool _done;
    private int _shotWaitFrames = -1;
    private int _maxFrameTicks = 10000;

    public override void _Ready()
    {
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--probe-shot-tick=", StringComparison.Ordinal))
                int.TryParse(arg["--probe-shot-tick=".Length..], out _shotTick);
            else if (arg.StartsWith("--probe-shot=", StringComparison.Ordinal))
                _shotPath = arg["--probe-shot=".Length..];
            else if (arg.StartsWith("--probe-fps=", StringComparison.OrdinalIgnoreCase))
                int.TryParse(arg["--probe-fps=".Length..], out _fps);
            else if (arg.StartsWith("--max-fps=", StringComparison.OrdinalIgnoreCase))
                int.TryParse(arg["--max-fps=".Length..], out _fps);
        }
        _fps = Math.Clamp(_fps, 10, 240);
        Engine.MaxFps = _fps;
        var scene = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn");
        if (scene == null) { GD.PrintErr("SHADOWR13 missing LevelScene.tscn"); GetTree().Quit(2); return; }
        _level = scene.Instantiate<LevelScene>();
        AddChild(_level);
        _runtime = typeof(LevelScene).GetField("_runtime", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(_level) as LevelRuntime;
        _entityRoot = typeof(LevelScene).GetField("_entityRoot", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(_level) as Node2D;
        if (_runtime == null || _entityRoot == null) { GD.PrintErr("SHADOWR13 reflection failed"); GetTree().Quit(3); return; }
        if (_shotTick >= 0 && !string.IsNullOrWhiteSpace(_shotPath))
        {
            // Real-time Advance() sees delta=0, so only this probe steps the runtime.
            Engine.TimeScale = 0.0;
            _shotTick = Math.Min(_shotTick, _runtime.BattleStartTick + _maxFrameTicks);
            GD.Print($"SHADOWR13 READY fps={_fps} engineMaxFps={Engine.MaxFps} targetTick={_shotTick} phase={_runtime.Phase} battleStart={_runtime.BattleStartTick} timeScale={Engine.TimeScale}");
        }
        else
        {
            GD.Print($"SHADOWR13 READY fps={_fps} no shot requested phase={_runtime.Phase}");
        }
    }

    public override void _Process(double delta)
    {
        _ = delta;
        if (_runtime == null || _done)
            return;
        if (_shotTick >= 0 && !_shotRequested && _runtime.Phase == LevelPhase.Battle)
        {
            var guard = 0;
            while (_runtime.BattleTick < _shotTick && _runtime.Phase == LevelPhase.Battle && guard++ < 20000)
                _runtime.Step();
            if (_runtime.BattleTick >= _shotTick)
            {
                _shotRequested = true;
                LogState("at-step");
                _shotWaitFrames = 2;
            }
        }
        if (_shotWaitFrames > 0 && --_shotWaitFrames == 0)
            SaveShotNow();
    }

    private static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    private void LogState(string when)
    {
        if (_runtime == null)
            return;
        GD.Print($"SHADOWR13 STATE {when} fps={_fps} tick={_runtime.Tick} battleTick={_runtime.BattleTick} phase={_runtime.Phase} terrain={_runtime.Plan.Terrain} projectiles={_runtime.Projectiles.Count}");
        foreach (var p in _runtime.Projectiles)
        {
            GD.Print($"SHADOWR13 PROJECTILE tick={_runtime.BattleTick} id={p.Id} type={p.ProjectileId} x={F(p.X)} y={F(p.Y)} row={p.Row} vx={F(p.VelocityX)} dmg={p.Damage} shadowY={F(p.ShadowY)} onHigh={p.ShadowOnHighGround} rowY={BoardGeometry.GridToPixelY(0, p.Row, _runtime.Plan.Terrain)}");
        }
        var layer = _entityRoot?.GetNodeOrNull<GroundShadowLayer>("GroundShadowLayer");
        if (layer?.Source != null)
        {
            foreach (var item in layer.Source())
            {
                if (item.Kind is GroundShadowKind.Pea or GroundShadowKind.SnowPea)
                    GD.Print($"SHADOWR13 SHADOWITEM tick={_runtime.BattleTick} kind={item.Kind} x={F(item.X)} y={F(item.Y)} sx={F(item.ScaleX)} sy={F(item.ScaleY)} cel={item.CelCol}");
            }
        }
        else
        {
            GD.Print("SHADOWR13 SHADOWITEM layer/source missing");
        }
    }

    private void SaveShotNow()
    {
        if (_done)
            return;
        _done = true;
        LogState("shot");
        var image = GetViewport().GetTexture().GetImage();
        if (image == null) { GD.PrintErr("SHADOWR13 no viewport image"); GetTree().Quit(4); return; }
        if (image.GetWidth() != 800 || image.GetHeight() != 600)
            image.Resize(800, 600, Image.Interpolation.Bilinear);
        var absolute = _shotPath.StartsWith("res://", StringComparison.Ordinal)
            ? ProjectSettings.GlobalizePath(_shotPath)
            : System.IO.Path.GetFullPath(System.IO.Path.Combine(ProjectSettings.GlobalizePath("res://"), _shotPath));
        var directory = System.IO.Path.GetDirectoryName(absolute);
        if (!string.IsNullOrEmpty(directory))
            System.IO.Directory.CreateDirectory(directory);
        var error = image.SavePng(absolute);
        GD.Print($"SHADOWR13 SHOT tick={_runtime?.BattleTick} fps={_fps} path={absolute} error={error}");
        GetTree().Quit(error == Error.Ok ? 0 : 5);
    }
}
