using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;

namespace PVZGodotZP.Dev;

/// <summary>
/// source-r6 visual probe (800x600 logical viewport, project stretch canvas_items):
///  - r6_zombie_walk_variants.png : anim_walk vs anim_walk2 at four source frames
///  - r6_zombie_idle_variants.png : anim_idle vs anim_idle2 at four source frames
///  - r6_zombie_mower_squash.png  : LawnMoweredZombie overlay at ticks 0..99
/// Run: godot --path . res://src/Dev/ZombieR6Probe.tscn -- --out-dir=D:/...
/// </summary>
public partial class ZombieR6Probe : Node2D
{
    private ActorCatalog _catalog = null!;
    private Presentation.Reanim.ReanimAssetLibrary _library = null!;
    private readonly List<Node> _dispose = new();

    public override async void _Ready()
    {
        var outDir = ParseOutDir();
        Directory.CreateDirectory(outDir);
        var assets = new LevelAssets();
        _catalog = ActorCatalog.LoadEmbedded();
        _library = assets.ReanimLibrary!;
        if (_library is null)
        {
            GD.PrintErr("R6 PROBE FAIL: no reanim library");
            GetTree().Quit(1);
            return;
        }

        await Render(outDir, "r6_zombie_walk_variants.png", BuildWalkVariants);
        await Render(outDir, "r6_zombie_idle_variants.png", BuildIdleVariants);
        await Render(outDir, "r6_zombie_mower_squash.png", BuildMowerRow);
        await Render(outDir, "r6_zombie_mower_fps.png", BuildMowerFps);
        GD.Print("R6 PROBE done");
        GetTree().Quit();
    }

    private async System.Threading.Tasks.Task Render(string outDir, string fileName, Action build)
    {
        Clear();
        var bg = new ColorRect
        {
            Color = new Color(0.12f, 0.19f, 0.12f, 1f),
            Position = Vector2.Zero,
            Size = new Vector2(800, 600),
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ZIndex = -100,
        };
        AddChild(bg);
        _dispose.Add(bg);
        build();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture().GetImage();
        if (image is null)
        {
            GD.PrintErr($"R6 PROBE FAIL: no viewport image for {fileName}");
            return;
        }
        var path = Path.Combine(outDir, fileName);
        var error = image.SavePng(path);
        GD.Print($"R6 PROBE saved {path} {image.GetWidth()}x{image.GetHeight()} error={error}");
        Clear();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private void Clear()
    {
        foreach (var node in _dispose)
        {
            if (GodotObject.IsInstanceValid(node))
                node.QueueFree();
        }
        _dispose.Clear();
    }

    private void BuildWalkVariants() => BuildClipGrid(new[]
    {
        ("anim_walk", "anim_walk  frames 44..90  normal walk (head swings down/forward)", new[] { 0, 12, 24, 36 }),
        ("anim_walk2", "anim_walk2 frames 91..137  head-up walk (upright, hands forward)", new[] { 0, 12, 24, 36 }),
    }, new Color(0.95f, 0.9f, 0.6f));

    private void BuildIdleVariants() => BuildClipGrid(new[]
    {
        ("anim_idle", "anim_idle  frames 0..28  sway idle", new[] { 0, 7, 14, 21 }),
        ("anim_idle2", "anim_idle2 frames 29..43  foot-twitch idle", new[] { 0, 4, 8, 11 }),
    }, new Color(0.95f, 0.9f, 0.6f));

    private void BuildClipGrid((string Name, string Caption, int[] LocalFrames)[] clips, Color captionColor)
    {
        var host = new PreviewHost();
        for (var row = 0; row < clips.Length; row++)
        {
            var clip = clips[row];
            AddLabel(clip.Caption, new Vector2(18, 16 + row * 300), 18, captionColor);
            for (var c = 0; c < 4; c++)
            {
                var x = 150 + c * 180;
                var y = 148 + row * 300;
                AddLabel($"local frame {clip.LocalFrames[c]}", new Vector2(x - 38, y + 92), 15, new Color(0.8f, 0.86f, 0.7f));
                var actor = Actor.Spawn(ActorId.Parse("Z_01"), _catalog, _library, x, y, 2,
                    aiEnabled: false, isPreview: true, host: host, handle: 100 + row * 10 + c, parent: this);
                actor.SetProcess(false);
                actor.ZIndex = 10;
                actor.Scale = new Vector2(0.72f, 0.72f);
                actor.Sprite?.SetProcess(false);
                var body = actor.Sprite?.Body;
                if (body is null)
                    continue;
                if (clip.Name.StartsWith("anim_walk", StringComparison.Ordinal))
                {
                    actor.Sprite!.SeekWalkFrame(clip.Name, clip.LocalFrames[c]);
                }
                else
                {
                    actor.Sprite!.PlayBody(clip.Name, true, 1f, force: true);
                    body.AutoAdvance = false;
                    body.SeekNormalized(clip.LocalFrames[c] / (float)Math.Max(1, body.CurrentAnimation?.FrameCount ?? 1));
                }
                _dispose.Add(actor);
            }
        }
    }

    private void BuildMowerRow()
    {
        AddLabel("Z_01 x LawnMoweredZombie locator overlay: rotation kx -> 97.8deg, sx 1.001 -> 0.263, sy -> 1.042",
            new Vector2(16, 12), 16, new Color(0.95f, 0.9f, 0.6f));
        AddLabel("raw locator frames at 8 fps = 100 ticks; then UpdateMowered drops limbs and removes the zombie",
            new Vector2(16, 34), 14, new Color(0.80f, 0.85f, 0.70f));
        int[] sampleTicks = { 0, 12, 25, 37, 50, 62, 75, 99 };
        for (var i = 0; i < sampleTicks.Length; i++)
        {
            var col = i % 4;
            var row = i / 4;
            var x = 150 + col * 180;
            var y = 195f + row * 205f;
            var host = new PreviewHost { RowY = y };
            var actor = (ZombieActor)Actor.Spawn(ActorId.Parse("Z_01"), _catalog, _library, x, y, 2,
                aiEnabled: true, isPreview: false, host: host, handle: 500 + i, parent: this);
            actor.SetProcess(false);
            actor.ZIndex = 10;
            actor.Scale = new Vector2(0.55f, 0.55f);
            actor.Sprite?.SetProcess(false);
            for (var t = 0; t < 3; t++)
            {
                host.Tick++;
                actor.Tick(host);
            }
            ActorSimulation.ApplyDamage(actor.State, 1800, DamageKind.Mower, host);
            actor.SyncVisualFrame();
            for (var t = 0; t < sampleTicks[i]; t++)
            {
                host.Tick++;
                actor.Tick(host);
            }
            var body = actor.Sprite?.Body;
            AddLabel($"{sampleTicks[i]}t  f={actor.State.MowerSquashFrame:0.00}\n{DescribeOverlay(body)}",
                new Vector2(x - 72, y - 46), 12, new Color(0.82f, 0.86f, 0.75f));
            _dispose.Add(actor);
        }
        AddLabel("tick 100: actor removed (AdvanceMowerSquash); no anim_death, no fade, no DropArm/DropHead thresholds",
            new Vector2(16, 574), 13, new Color(0.75f, 0.82f, 0.68f));
    }

    private static string DescribeOverlay(Presentation.Reanim.ReanimPlayer? body)
    {
        if (body is null)
            return "-";
        var t = body.OverlayTransform;
        return $"kx={Mathf.RadToDeg(Mathf.Atan2(t.X.Y, t.X.X)):0} sx={t.X.Length():0.00} x={t.Origin.X:0}";
    }

    /// <summary>Same mower hit advanced by ActorFrameClock at 30/60/144 FPS; screenshot at tick 50 and 99.</summary>
    private void BuildMowerFps()
    {
        AddLabel("Z_01 mower squash at equal 100 Hz ticks: 30 / 60 / 144 render FPS consume the same tick cursor",
            new Vector2(16, 12), 16, new Color(0.95f, 0.9f, 0.6f));
        int[] rates = { 30, 60, 144 };
        int[] targetTicks = { 50, 99 };
        for (var row = 0; row < targetTicks.Length; row++)
        {
            for (var col = 0; col < rates.Length; col++)
            {
                var fps = rates[col];
                var targetTick = targetTicks[row];
                var x = 150f + col * 250f;
                var y = 190f + row * 220f;
                var host = new PreviewHost { RowY = y };
                var actor = (ZombieActor)Actor.Spawn(ActorId.Parse("Z_01"), _catalog, _library, x, y, 2,
                    aiEnabled: true, isPreview: false, host: host, handle: 800 + row * 10 + col, parent: this);
                actor.SetProcess(false);
                actor.ZIndex = 10;
                actor.Scale = new Vector2(0.55f, 0.55f);
                actor.Sprite?.SetProcess(false);
                for (var t = 0; t < 3; t++)
                    actor.Tick(host);
                ActorSimulation.ApplyDamage(actor.State, 1800, DamageKind.Mower, host);
                actor.SyncVisualFrame();
                var clock = new ActorFrameClock();
                var guard = 0;
                while (actor.State.MowerSquashTicks < targetTick && guard++ < 5000)
                {
                    var due = clock.Advance(1d / fps);
                    for (var i = 0; i < due; i++)
                    {
                        host.Tick++;
                        actor.Tick(host);
                        if (actor.State.MowerSquashTicks >= targetTick)
                            break;
                    }
                }
                AddLabel($"{fps} fps  tick {actor.State.MowerSquashTicks}  f={actor.State.MowerSquashFrame:0.00}\n{DescribeOverlay(actor.Sprite?.Body)}",
                    new Vector2(x - 76, y - 48), 13, new Color(0.82f, 0.86f, 0.75f));
                _dispose.Add(actor);
            }
        }
        AddLabel("same tick => same overlay matrix and sprite pixels at every render rate",
            new Vector2(16, 574), 14, new Color(0.75f, 0.82f, 0.68f));
    }

    private void AddLabel(string text, Vector2 position, int size, Color color)
    {
        var label = new Label
        {
            Text = text,
            Position = position,
            ZIndex = 50,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        AddChild(label);
        _dispose.Add(label);
    }

    private static string ParseOutDir()
    {
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (!raw.StartsWith("--out-dir=", StringComparison.OrdinalIgnoreCase))
                continue;
            return Path.GetFullPath(raw[10..]);
        }
        return Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "work", "r6"));
    }

    private sealed class PreviewHost : IActorHost
    {
        public int Tick { get; set; }
        public bool IsNight { get; set; }
        public Mt19937 Rng { get; } = new(7);
        public float RowY { get; set; } = 600f;
        public float GetRowY(int row) => RowY;
        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction) { }
        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind) { }
        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }
        public void SunRequest(ActorInstance source, int value, float x, float y) { }
        public void ChompRequest(ActorInstance source, ActorTarget target) { }
        public void ReportActorEvent(in ActorEvent evt) { }
        public void PlayCue(string cue) { }
    }
}
