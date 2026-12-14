using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;

namespace PVZGodotZP.Dev;

/// <summary>
/// Renders Z_01 arm/head drop + death at 30/60/144 FPS. Each pass advances the same
/// 100 Hz actor state via ActorFrameClock; screenshots are taken only on ticks that are
/// exact at all three rates (40/80/.../240). This is the visual counterpart of
/// ZombieDeathAcceptance, which compares the tick snapshots. Not production art.
/// </summary>
public partial class ZombieDeathCapture : Node2D
{
    private static readonly long[] CaptureTicks = { 20, 40, 60, 80, 120, 160, 200, 230, 240 };
    private static readonly int[] FpsRates = { 30, 60, 144 };
    private string _directory = string.Empty;

    public override async void _Ready()
    {
        DisplayServer.WindowSetSize(new Vector2I(800, 600));
        _directory = ParseDirectory();
        Directory.CreateDirectory(_directory);
        GD.Print($"ZOMBIE CAPTURE dir={_directory}");

        var assets = new LevelAssets();
        var catalog = ActorCatalog.LoadEmbedded();
        var library = assets.ReanimLibrary;
        if (library is null)
        {
            GD.PrintErr("ZOMBIE CAPTURE FAIL: no reanim library");
            GetTree().Quit(1);
            return;
        }

        foreach (var fps in FpsRates)
            await CapturePass(catalog, library, fps);

        GD.Print("ZOMBIE CAPTURE done");
        GetTree().Quit();
    }

    private async Task CapturePass(ActorCatalog catalog, Presentation.Reanim.ReanimAssetLibrary library, int fps)
    {
        Engine.MaxFps = fps;
        var world = new Node2D { Name = $"World_{fps}" };
        AddChild(world);

        var background = new ColorRect
        {
            Name = "Background",
            Position = Vector2.Zero,
            Size = new Vector2(800, 600),
            Color = new Color(0.18f, 0.24f, 0.18f, 1f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        AddChild(background);
        MoveChild(background, 0);

        var ground = new Line2D
        {
            Name = "RowBaseline",
            Width = 2f,
            DefaultColor = new Color(0.45f, 0.55f, 0.35f, 1f),
            Points = new[] { new Vector2(0, 280), new Vector2(800, 280) },
        };
        world.AddChild(ground);

        var host = new Host(20261214);
        var actor = (ZombieActor)Actor.Spawn(ActorId.Parse("Z_01"), catalog, library, 700f, 280f, 2,
            aiEnabled: true, isPreview: false, host: host, handle: 1, parent: world);
        actor.SetProcess(false);
        actor.Sprite?.SetProcess(false);
        actor.Sprite?.Body?.SetProcess(false);
        actor.Sprite?.Head?.SetProcess(false);

        var clock = new ActorFrameClock();
        var targetIndex = 0;
        long step = 0;
        var guard = 0;

        while (targetIndex < CaptureTicks.Length && guard++ < 3000)
        {
            var ticks = clock.Advance(1d / fps);
            for (var i = 0; i < ticks; i++)
            {
                step++;
                host.Tick = (int)step;
                if (step == 5)
                    actor.ApplyDamage(91);
                else if (step == 6)
                    actor.ApplyDamage(90);
                else if (step == 7)
                    actor.ApplyDamage(89);
                actor.Tick(host);
            }

            if (targetIndex < CaptureTicks.Length && clock.Tick == CaptureTicks[targetIndex])
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                Capture(fps, CaptureTicks[targetIndex]);
                targetIndex++;
                continue;
            }

            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        if (targetIndex != CaptureTicks.Length)
            GD.PrintErr($"ZOMBIE CAPTURE FAIL fps={fps} stopped at target {targetIndex} tick={clock.Tick}");

        world.QueueFree();
        background.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private void Capture(int fps, long tick)
    {
        var image = GetViewport().GetTexture().GetImage();
        if (image == null)
        {
            GD.PrintErr($"ZOMBIE CAPTURE FAIL: no viewport image fps={fps} tick={tick}");
            return;
        }
        if (image.GetWidth() != 800 || image.GetHeight() != 600)
            image.Resize(800, 600, Image.Interpolation.Bilinear);
        var path = Path.Combine(_directory, $"fps{fps}_t{tick:D3}.png");
        var error = image.SavePng(path);
        GD.Print($"ZOMBIE CAPTURE fps={fps} tick={tick} -> {path} error={error}");
    }

    private static string ParseDirectory()
    {
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (!raw.StartsWith("--capture-dir=", StringComparison.OrdinalIgnoreCase))
                continue;
            var value = raw[14..];
            return Path.IsPathRooted(value)
                ? Path.GetFullPath(value)
                : Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), value));
        }
        return Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "shots", "zombie-death"));
    }

    private sealed class Host : IActorHost
    {
        public Host(uint seed) => Rng = new Mt19937(seed);
        public int Tick { get; set; }
        public bool IsNight { get; set; } = true;
        public Mt19937 Rng { get; }
        public float GetRowY(int row) => 80f + row * 100f - 40f;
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
