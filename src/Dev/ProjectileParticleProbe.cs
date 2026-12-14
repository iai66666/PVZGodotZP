using System;
using System.Collections.Generic;
using System.Reflection;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Combat;

namespace PVZGodotZP.Dev;

/// <summary>
/// r3-combat dev harness. Loads the real LevelScene, then performs the two LevelScene
/// wirings from the hand-off without editing LevelScene:
///   1) ProjectileParticleLayer under EntityRoot (Z=45);
///   2) optional --probe-debug rect overlay to measure the original hit boxes.
/// Run:
///   godot --path . --resolution 800x600 -- --scene=res://src/Dev/ProjectileParticleProbe.tscn
///         --level=1-1 --start-phase=battle --auto-demo --max-fps=60 --capture-dir=shots/r3_hit60 ...
/// </summary>
public partial class ProjectileParticleProbe : Node
{
    private LevelRuntime? _runtime;
    private ProjectileParticleLayer? _particles;
    private ProjectileProbeDebugLayer? _debug;
    private int _loggedHits;
    private bool _preview;
    private int _previewTick;
    private bool _topLeft;
    private int _shotTick = -1;
    private string _shotPath = string.Empty;
    private bool _shotRequested;
    private int _shotWaitFrames = -1;

    public override void _Ready()
    {
        var debug = false;
        var preview = false;
        var topLeft = false;
        var shotTick = -1;
        var shotPath = string.Empty;
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (string.Equals(arg, "--probe-debug", StringComparison.Ordinal))
                debug = true;
            if (string.Equals(arg, "--probe-preview", StringComparison.Ordinal))
                preview = true;
            if (string.Equals(arg, "--probe-top-left", StringComparison.Ordinal))
                topLeft = true;
            if (arg.StartsWith("--probe-shot-tick=", StringComparison.Ordinal))
                int.TryParse(arg["--probe-shot-tick=".Length..], out shotTick);
            if (arg.StartsWith("--probe-shot=", StringComparison.Ordinal))
                shotPath = arg["--probe-shot=".Length..];
        }

        var scene = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn");
        if (scene == null)
        {
            GD.PrintErr("PROBE missing LevelScene.tscn");
            GetTree().Quit(2);
            return;
        }

        var level = scene.Instantiate<LevelScene>();
        AddChild(level);

        _runtime = typeof(LevelScene)
            .GetField("_runtime", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(level) as LevelRuntime;
        var assets = typeof(LevelScene)
            .GetField("_assets", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(level) as LevelAssets;
        var entityRoot = typeof(LevelScene)
            .GetField("_entityRoot", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(level) as Node2D;
        if (_runtime == null || assets == null || entityRoot == null)
        {
            GD.PrintErr($"PROBE reflection failed runtime={_runtime != null} assets={assets != null} root={entityRoot != null}");
            GetTree().Quit(3);
            return;
        }

        _particles = ProjectileParticleLayerInstaller.Install(entityRoot, assets.Texture,
            () => _runtime.ProjectileParticles.RenderItems);
        _topLeft = topLeft;
        if (_topLeft)
        {
            // Mirrors the pending LevelScene one-line diff: mPosX/mPosY is the top-left of the
            // 28x28 ProjectilePea image (current LevelScene draws it centered, 14 px too far left).
            var original = typeof(LevelScene)
                .GetField("_projectileLayer", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(level) as CanvasItem;
            if (original is not null)
                original.Visible = false;
            entityRoot.AddChild(new ProjectileProbePeaLayer
            {
                Name = "ProjectilePeaTopLeft",
                ZIndex = 44,
                Source = () => _runtime.Projectiles,
                Texture = assets.Texture("ProjectilePea.png"),
            });
        }
        if (debug)
        {
            _debug = new ProjectileProbeDebugLayer { Name = "ProjectileProbeDebug", ZIndex = 49, Runtime = _runtime };
            entityRoot.AddChild(_debug);
        }
        _preview = preview;
        _shotTick = shotTick;
        _shotPath = shotPath;
        if (_shotTick >= 0 && !string.IsNullOrWhiteSpace(_shotPath))
        {
            // Freeze the real-time clock (no pause overlay); the probe steps the fixed 100 Hz
            // simulation manually so 30/60/144 runs reach the exact same battle tick.
            Engine.TimeScale = 0.0;
            GD.Print($"PROBE deterministic shot targetTick={_shotTick} path={_shotPath} timeScale=0");
        }
        GD.Print($"PROBE installed particleLayer=z{_particles.ZIndex} debug={debug} preview={preview} topLeft={_topLeft} " +
                 $"battleTick={_runtime.BattleTick} phase={_runtime.Phase}");
    }

    public override void _Process(double delta)
    {
        _ = delta;
        if (_runtime is null)
            return;
        if (_debug != null)
            _debug.QueueRedraw();
        if (_shotTick >= 0 && !_shotRequested && _runtime.Phase == LevelPhase.Battle)
        {
            var guard = 0;
            while (_runtime.BattleTick < _shotTick && _runtime.Phase == LevelPhase.Battle && guard++ < 10_000)
                _runtime.Step();
            if (_runtime.BattleTick >= _shotTick)
            {
                _shotRequested = true;
                _shotWaitFrames = 2;
            }
        }
        if (_shotWaitFrames > 0 && --_shotWaitFrames == 0)
            SaveShotNow();
        if (_preview && _previewTick++ % 10 == 0)
        {
            _runtime.ProjectileParticles.Spawn(ProjectileSplatKind.Pea, 200f, 320f, 2);
            _runtime.ProjectileParticles.Spawn(ProjectileSplatKind.SnowPea, 400f, 320f, 2);
            _runtime.ProjectileParticles.Spawn(ProjectileSplatKind.Puff, 600f, 320f, 2);
        }
        if (_runtime.ProjectileHitCount == _loggedHits)
            return;
        _loggedHits = _runtime.ProjectileHitCount;
        if (_runtime.LastProjectileHit is { } hit)
        {
            GD.Print($"PROBE hit count={_loggedHits} tick={_runtime.BattleTick} type={hit.ProjectileId} " +
                     $"pX={hit.ProjectileX:F1} zX={hit.ZombieX:F1} splat=({hit.SplatX:F1},{hit.SplatY:F1}) " +
                     $"particles={_runtime.ProjectileParticles.ActiveParticles}");
        }
    }

    private void SaveShotNow()
    {
        var image = GetViewport().GetTexture().GetImage();
        if (image is null)
        {
            GD.PrintErr("PROBE shot: no viewport image");
            GetTree().Quit(4);
            return;
        }

        if (image.GetWidth() != 800 || image.GetHeight() != 600)
            image.Resize(800, 600, Image.Interpolation.Bilinear);
        var absolute = _shotPath.StartsWith("res://", StringComparison.Ordinal)
            ? ProjectSettings.GlobalizePath(_shotPath)
            : System.IO.Path.GetFullPath(System.IO.Path.Combine(ProjectSettings.GlobalizePath("res://"), _shotPath));
        var directory = System.IO.Path.GetDirectoryName(absolute);
        if (!string.IsNullOrEmpty(directory))
            System.IO.Directory.CreateDirectory(directory);
        var error = image.SavePng(absolute);
        GD.Print($"PROBE shot tick={_runtime?.BattleTick} path={absolute} error={error} " +
                 $"particles={_runtime?.ProjectileParticles.ActiveParticles}");
        GetTree().Quit(error == Error.Ok ? 0 : 5);
    }
}

/// <summary>Dev-only copy of the intended LevelProjectileLayer draw: mPosX/mPosY is top-left.</summary>
public partial class ProjectileProbePeaLayer : Node2D
{
    public Func<IReadOnlyList<BattleProjectile>>? Source { get; set; }
    public Texture2D? Texture { get; set; }

    public override void _Process(double delta)
    {
        _ = delta;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (Source is null || Texture is null)
            return;
        foreach (var projectile in Source())
            DrawTextureRect(Texture, new Rect2(projectile.X, projectile.Y, 28f, 28f), false);
    }
}

/// <summary>Debug-only hitbox overlay: yellow projectile collider, red zombie body rect, green splat marker.</summary>
public partial class ProjectileProbeDebugLayer : Node2D
{
    public LevelRuntime? Runtime { get; set; }

    public override void _Draw()
    {
        if (Runtime is null)
            return;
        if (Runtime.Bridge is IActorCombatBridge combat)
        {
            foreach (var actor in combat.SnapshotActors())
            {
                if (!actor.IsZombie || !actor.IsAlive)
                    continue;
                // Original Zombie::mZombieRect = Rect(36, bodyY, 42, 115), bodyY=0 for a normal zombie.
                var bodyTop = BoardGeometry.GetPosYBasedOnRow(actor.X, actor.Row,
                    Runtime.Plan.Terrain);
                DrawRect(new Rect2(actor.X + ProjectileCollision.ZombieBodyLeft, bodyTop,
                    ProjectileCollision.ZombieBodyWidth, ProjectileCollision.ZombieBodyHeight),
                    new Color(1f, 0.2f, 0.2f, 0.9f), false, 1.5f);
            }
        }

        foreach (var projectile in Runtime.Projectiles)
        {
            var pea = ProjectileCollision.IsPeaFamily(projectile.ProjectileId);
            var left = projectile.X - (pea ? ProjectileCollision.PeaLeftExtend : 0f);
            DrawRect(new Rect2(left, projectile.Y, ProjectileCollision.BodySize, ProjectileCollision.BodySize),
                new Color(1f, 0.95f, 0.1f, 0.9f), false, 1.5f);
        }

        if (Runtime.LastProjectileHit is { } hit)
        {
            var color = new Color(0.1f, 1f, 0.3f, 1f);
            DrawLine(new Vector2(hit.SplatX - 9f, hit.SplatY), new Vector2(hit.SplatX + 9f, hit.SplatY), color, 2f);
            DrawLine(new Vector2(hit.SplatX, hit.SplatY - 9f), new Vector2(hit.SplatX, hit.SplatY + 9f), color, 2f);
            DrawLine(new Vector2(hit.ZombieX + ProjectileCollision.ZombieBodyLeft, hit.SplatY),
                new Vector2(hit.SplatX, hit.SplatY), color, 1f);
        }
    }
}
