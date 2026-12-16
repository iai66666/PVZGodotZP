using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;

namespace PVZGodotZP.Dev;

/// <summary>
/// r21-sunflower end-to-end probe on the real 1-2 LevelScene/runtime. It freezes real-time
/// stepping (Engine.TimeScale=0), plants a real P_02 through TryPlant, then manually
/// advances the 100 Hz runtime to verify the produced-sun coin against Coin::UpdateFall /
/// UpdateCollected / UpdateFade and captures real game frames at 30/60 render FPS.
/// Args after --: --level=1-2 --start-phase=battle --seed=20261215 --mute
///   --r21-live=numeric | shots --r21-fps=30|60 --r21-out=&lt;dir&gt;
/// </summary>
public partial class SunflowerR21LiveProbe : Node
{
    private LevelScene? _level;
    private LevelRuntime? _runtime;
    private Node2D? _entityLayer;
    private Actor? _plant;
    private string _mode = "numeric";
    private string _outDir = string.Empty;
    private int _fps = 60;
    private int _checks;
    private int _failures;

    public override void _Ready()
    {
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--r21-live=", StringComparison.Ordinal)) _mode = arg[("--r21-live=".Length)..].ToLowerInvariant();
            else if (arg.StartsWith("--r21-out=", StringComparison.Ordinal)) _outDir = arg[("--r21-out=".Length)..];
            else if (arg.StartsWith("--r21-fps=", StringComparison.Ordinal)) int.TryParse(arg[("--r21-fps=".Length)..], out _fps);
        }
        Engine.MaxFps = Math.Clamp(_fps, 10, 240);
        Engine.TimeScale = 0.0;
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn");
        if (packed is null) { GD.PrintErr("R21 LIVE missing LevelScene.tscn"); GetTree().Quit(2); return; }
        _level = packed.Instantiate<LevelScene>();
        AddChild(_level);
        // LevelScene.ParseArguments applies its own default --max-fps after this probe's _Ready began.
        Engine.MaxFps = Math.Clamp(_fps, 10, 240);
        _runtime = typeof(LevelScene).GetField("_runtime", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(_level) as LevelRuntime;
        _entityLayer = typeof(LevelScene).GetField("_entityLayer", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(_level) as Node2D;
        if (_runtime is null || _entityLayer is null) { GD.PrintErr("R21 LIVE reflection failed"); GetTree().Quit(3); return; }
        CallDeferred(nameof(Begin));
    }

    private void Begin()
    {
        try
        {
            StartLive();
            if (_mode == "shots") { _ = RunShotsAsync(); return; }
            RunNumeric();
        }
        catch (Exception ex)
        {
            GD.PrintErr("R21 LIVE EXCEPTION " + ex);
            _failures++;
        }
        GD.Print($"R21 LIVE done mode={_mode} fps={_fps} checks={_checks} failures={_failures}");
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    private void StartLive()
    {
        var runtime = _runtime!;
        GD.Print($"R21 LIVE start phase={runtime.Phase} battleTick={runtime.BattleTick} timeline={runtime.TimelineTick} seed={runtime.Seed} fps={_fps} timeScale={Engine.TimeScale}");
        if (runtime.Phase != LevelPhase.Battle)
            runtime.SkipToBattle();
        runtime.AutoDemo = false;
        var slot = runtime.BattleCards.ToList().FindIndex(c => string.Equals(c.SeedId, "SUNFLOWER", StringComparison.Ordinal));
        Check("r21 live: SUNFLOWER card exists for 1-2", slot >= 0 && runtime.BattleCards[slot].ActorId == "P_02");
        var planted = runtime.TryPlant(slot, 1, 1);
        Check("r21 live: real TryPlant(SUNFLOWER, col=1,row=1) succeeds", planted);
        _plant = _entityLayer!.GetChildren().OfType<Actor>().LastOrDefault(a => GodotObject.IsInstanceValid(a) && a.State.IsPlant && a.State.IsAlive);
        Check("r21 live: real P_02 actor is bound", _plant is not null && _plant.ActorId.Value == "P_02");
        var actor = _plant!;
        var body = actor.Sprite?.Body;
        Check("r21 live: P_02 sprite has loaded Sun shadow", actor.Sprite?.GetNodeOrNull<ActorShadow>("Shadow") is { Visible: true, Texture: not null });
        Check($"r21 live: initial launch counter {actor.State.StateTimer} in original 300..1250", actor.State.StateTimer is >= 300 and <= 1250);
        GD.Print($"R21 LIVE plant tick={runtime.BattleTick} actorX={actor.State.X:F1} actorY={actor.State.Y:F1} stateTimer={actor.State.StateTimer} bodyFps={(body?.Definition?.Fps ?? 0f):F1}");
    }

    private void RunNumeric()
    {
        var runtime = _runtime!;
        var actor = _plant!;
        var body = actor.Sprite!.Body!;
        var startTick = runtime.BattleTick;
        var initial = actor.State.StateTimer;
        var glowStart = -1;
        var firstGlowField = -1;
        for (var i = 1; i <= initial + 50; i++)
        {
            runtime.Step();
            if (glowStart < 0 && actor.State.EatenFlashCountdown > 0)
            {
                glowStart = runtime.BattleTick;
                firstGlowField = actor.State.EatenFlashCountdown;
                Check("r21 live: production glow starts at counter 99, flash=1, strength=3/255",
                    actor.State.StateTimer == 99 && firstGlowField == 1 && Math.Abs(body.ExtraAdditiveStrength - 3f / 255f) < 0.0005f && body.HasExtraAdditivePass);
            }
            if (FindProduced(runtime, out var produced))
                break;
        }
        Check("r21 live: first produced sun arrives at planted timer",
            FindProduced(runtime, out var first) && first.Id > 0 && runtime.BattleTick - startTick == initial);
        Check("r21 live: glow starts exactly 99 ticks before production", glowStart > 0 && runtime.BattleTick - glowStart == 99);
        Check("r21 live: production tick peak flash/strength white and layers active",
            actor.State.EatenFlashCountdown == 100 && Math.Abs(body.ExtraAdditiveStrength - 1f) < 0.0005f && body.HasExtraAdditivePass);
        var id = first.Id;
        var startX = actor.State.X + 30f;
        var startY = actor.State.Y + 30f;
        GD.Print($"R21 LIVE produced tick={runtime.BattleTick} id={id} x={first.X:F3} y={first.Y:F3} vx={first.VelocityX:F4} vy={first.VelocityY:F4} targetY={first.TargetY:F3} scale={first.Scale:F3} age={first.Age} grounded={first.Grounded}");
        Check("r21 live: produced SunToken is FROM_PLANT with original velocity/ground ranges",
            first.FromPlant && !first.Falling && !first.Grounded && !first.Collected && first.Id == id &&
            first.Value == 25 && MathF.Abs(first.Scale - 0.42f) < 0.00001f &&
            first.VelocityX is >= -0.4f and <= 0.4f &&
            first.VelocityY is >= -3.31f and <= -1.61f &&
            first.TargetY == MathF.Round(first.TargetY) && first.TargetY - startY is >= 15f and <= 34f &&
            Math.Abs(first.X - (startX + first.VelocityX)) < 0.0002f &&
            Math.Abs(first.Y - (startY + (first.VelocityY - 0.09f))) < 0.0002f);
        // Drive the real LevelScene SyncSunViews once so the SunSprite assertion sees the token.
        typeof(LevelScene).GetMethod("SyncSunViews", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(_level, null);
        var views = typeof(LevelScene).GetField("_sunViews", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(_level) as System.Collections.IDictionary;
        var sunView = views?[id] as SunSprite;
        Check("r21 live: real SunSprite uses Sun/anim_all at 6fps, scale 0.42, token centre position",
            sunView is not null && sunView.Player is { } sp && sp.CurrentAnimation?.Name == "anim_all" &&
            Math.Abs(sp.Speed - 0.5f) < 0.0001f && Math.Abs(sp.Scale.X - 0.42f) < 0.0001f &&
            sunView.Position.DistanceTo(new Vector2(first.X, first.Y)) < 0.001f);

        var flightTicks = 0;
        var mismatches = 0;
        var maxGoldError = 0f;
        var landed = false;
        for (var k = 0; k < 240; k++)
        {
            var before = FindProduced(runtime, out var b, id) ? b : default;
            if (before.Id == 0) { mismatches++; break; }
            if (before.Grounded) { landed = true; break; }
            runtime.Step();
            flightTicks++;
            var after = FindProduced(runtime, out var a, id) ? a : default;
            if (after.Id == 0) { mismatches++; break; }
            // Coin::UpdateFall COIN_MOTION_FROM_PLANT golden (x is playable col=1 so no wall bounce).
            float ex, ey, evy, escale;
            bool eg;
            if (before.Y + before.VelocityY < before.TargetY)
            {
                ex = before.X + before.VelocityX; ey = before.Y + before.VelocityY; eg = false;
                evy = before.VelocityY + SunCoinRules.PlantGravity;
            }
            else
            {
                ex = MathF.Round(before.X); ey = MathF.Round(before.TargetY); eg = true;
                evy = before.VelocityY; // Coin::UpdateFall does not integrate gravity on the landing tick.
            }
            escale = MathF.Min(1f, before.Scale + SunCoinRules.PlantScaleStep);
            var err = MathF.Max(MathF.Abs(after.X - ex), MathF.Max(MathF.Abs(after.Y - ey),
                MathF.Max(MathF.Abs(after.VelocityY - evy), MathF.Abs(after.Scale - escale))));
            maxGoldError = MathF.Max(maxGoldError, err);
            if (err > 0.0005f || after.Grounded != eg || after.VelocityX != before.VelocityX || after.Age != 0)
                mismatches++;
            if (eg && !after.Grounded) mismatches++;
            landed |= after.Grounded;
            if (landed) break;
        }
        Check("r21 live: produced sun pop/flight matches Coin::UpdateFall golden each tick", mismatches == 0 && landed);
        var landedToken = FindProduced(runtime, out var ld, id) ? ld : default;
        Check("r21 live: produced sun lands on random targetY and reaches scale 1.0",
            landed && landedToken.Grounded && landedToken.Y == MathF.Round(landedToken.TargetY) && landedToken.Scale == 1f);
        GD.Print($"R21 LIVE flight ticks={flightTicks} maxGoldenError={maxGoldError:F6} land=({landedToken.X:F1},{landedToken.Y:F1}) peakDelta={startY - landedToken.Y:F1} targetDelta={landedToken.TargetY - startY:F1}");

        // Collection: click the real token, then verify per-axis /21 movement and payout on <8 px.
        var target = runtime.SunCollectTarget;
        var sunBeforeCollect = runtime.Sun;
        var clicked = runtime.CollectSunAt(new Vector2(landedToken.X, landedToken.Y));
        var oursCollected = FindProduced(runtime, out var col, id) && col.Collected;
        Check("r21 live: clicking landed sun starts collection flight without immediate money",
            clicked && oursCollected && runtime.Sun == sunBeforeCollect);
        var collectMismatch = 0;
        var collectTicks = 0;
        var payoutOk = false;
        for (var k = 0; k < 160; k++)
        {
            if (!FindProduced(runtime, out var beforeCollect, id))
            {
                payoutOk = runtime.Sun == sunBeforeCollect + 25;
                break;
            }
            var dx = target.X - beforeCollect.X;
            var dy = target.Y - beforeCollect.Y;
            var dist = MathF.Sqrt(dx * dx + dy * dy);
            runtime.Step();
            collectTicks++;
            var alive = FindProduced(runtime, out var afterCollect, id);
            if (dist < 8f)
            {
                if (alive || runtime.Sun != sunBeforeCollect + 25) { collectMismatch++; break; }
            }
            else if (!alive ||
                     MathF.Abs(afterCollect.X - (beforeCollect.X + dx / 21f)) > 0.0005f ||
                     MathF.Abs(afterCollect.Y - (beforeCollect.Y + dy / 21f)) > 0.0005f)
            {
                collectMismatch++; break;
            }
        }
        Check("r21 live: collection flight moves both axes delta/21 toward seed-bank target (45,30)",
            target == new Vector2(45f, 30f) && collectMismatch == 0);
        Check("r21 live: money +25 credited only after collection distance <8, sun removed",
            payoutOk && runtime.Sun == sunBeforeCollect + 25 && !FindProduced(runtime, out _, id));
        GD.Print($"R21 LIVE collect ticks={collectTicks} target=({target.X:F1},{target.Y:F1}) payout={runtime.Sun - sunBeforeCollect}");

        // Shadow check in real battle: ActorShadow node visible after planting; r60 source
        // parameter (-3,51) relative to original mY=rowY (actor root is rowY; height offset 0).
        var shadowNode = actor.Sprite?.GetNodeOrNull<ActorShadow>("Shadow");
        Check("r21 live: P_02 shadow node visible/positioned by generic actor data at source parameter (-3,51)",
            shadowNode is { Visible: true, Texture: not null } && shadowNode.Position == new Vector2(-3f, 51f) && shadowNode.ZIndex == 0);

        // Second production: verify 2350..2500 repeat interval and the 750+15 tick lifetime fade.
        var sawFirstAt = runtime.BattleTick;
        var guard = 0;
        while (guard++ < 5000)
        {
            runtime.Step();
            if (FindProducedNewest(runtime, out var second) && second.Id != id && !_fadeTracked)
            {
                _fadeId = second.Id;
                var interval = runtime.BattleTick - startTick - initial;
                Check($"r21 live: second production interval {interval} is original 2350..2500", interval is >= 2350 and <= 2500);
                _fadeTracked = true;
                break;
            }
        }
        Check("r21 live: second sun produced", _fadeTracked);
        var fadeId = _fadeId;
        var landed2 = false;
        for (var k = 0; k < 260 && !landed2; k++)
        {
            runtime.Step();
            landed2 = FindProduced(runtime, out var t2, fadeId) && t2.Grounded;
        }
        Check("r21 live: second sun landed for fade check", landed2);
        var disappearsAt = -1;
        var fadeSet = false;
        var fadeOk = true;
        for (var k = 1; k <= 782; k++)
        {
            runtime.Step();
            var present = FindProduced(runtime, out var t3, fadeId);
            if (present)
            {
                if (k < 750) fadeOk &= t3.Age == k && t3.FadeTicks == 0;
                else if (k <= 764)
                {
                    fadeOk &= t3.Age == 750 && t3.FadeTicks == 765 - k;
                    if (k == 750) fadeSet = t3.FadeTicks == 15;
                }
                else fadeOk = false;
            }
            if (!present) { disappearsAt = k; break; }
        }
        Check("r21 live: sun lives 750 grounded ticks, fades 15 ticks, then removed (765)",
            fadeOk && fadeSet && disappearsAt == 765);
        GD.Print($"R21 LIVE fade disappearsAfterLandedTicks={disappearsAt} fadeSet={fadeSet}");
        Check("r21 live: after fade flash has fully decayed back to zero and inline layers hidden",
            actor.State.EatenFlashCountdown == 0 && !body.HasExtraAdditivePass && body.ExtraAdditiveStrength == 0f);
    }

    private int _fadeId = -1;
    private bool _fadeTracked;

    private static bool FindProduced(LevelRuntime runtime, out SunToken token) => FindProduced(runtime, out token, -1);
    private static bool FindProduced(LevelRuntime runtime, out SunToken token, int id)
    {
        token = default;
        foreach (var s in runtime.Suns)
        {
            if (!s.FromPlant) continue;
            if (id >= 0 && s.Id != id) continue;
            token = s; return true;
        }
        return false;
    }
    private static bool FindProducedNewest(LevelRuntime runtime, out SunToken token)
    {
        token = default; var found = false;
        foreach (var s in runtime.Suns)
        {
            if (!s.FromPlant) continue;
            if (!found || s.Id > token.Id) { token = s; found = true; }
        }
        return found;
    }

    private void StepTo(int absoluteTick)
    {
        var runtime = _runtime!;
        var guard = 0;
        while (runtime.BattleTick < absoluteTick && runtime.Phase == LevelPhase.Battle && guard++ < 20000)
            runtime.Step();
    }

    private static string AbsPath(string path)
    {
        if (path.StartsWith("res://", StringComparison.OrdinalIgnoreCase))
            return ProjectSettings.GlobalizePath(path);
        return System.IO.Path.IsPathRooted(path) ? path : System.IO.Path.GetFullPath(System.IO.Path.Combine(ProjectSettings.GlobalizePath("res://"), path));
    }

    private async Task CaptureFrame(string name)
    {
        // Let the real LevelScene _Process run its view sync (timeScale=0 keeps runtime frozen).
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture().GetImage();
        if (image is null) { Check("capture " + name + " non-null", false); return; }
        if (image.GetWidth() != 800 || image.GetHeight() != 600)
            image.Resize(800, 600, Image.Interpolation.Bilinear);
        var dir = AbsPath(_outDir);
        System.IO.Directory.CreateDirectory(dir);
        var path = System.IO.Path.Combine(dir, name + ".png");
        var error = image.SavePng(path);
        Check($"shot {name} saved at tick {_runtime!.BattleTick} (error={error})", error == Error.Ok);
        GD.Print($"R21 SHOT fps={_fps} maxFps={Engine.MaxFps} tick={_runtime.BattleTick} sun={_runtime.Sun} suns={_runtime.Suns.Count} name={name} path={path} error={error}");
    }

    private async Task RunShotsAsync()
    {
        try
        {
            var runtime = _runtime!;
            var actor = _plant!;
            var baseTick = runtime.BattleTick;
            var initial = actor.State.StateTimer;
            var productionTick = baseTick + initial;
            GD.Print($"R21 LIVE shots fps={_fps} startTick={baseTick} initial={initial} productionTick={productionTick} out={AbsPath(_outDir)}");
            StepTo(productionTick - 115);
            await CaptureFrame("00_idle");
            StepTo(productionTick - 55);
            await CaptureFrame("01_glow_half");
            StepTo(productionTick - 10);
            await CaptureFrame("02_glow_full");
            StepTo(productionTick);
            await CaptureFrame("03_produced_pop");
            var found = FindProduced(runtime, out var token);
            Check("r21 shots: produced sun token exists", found);
            var id = found ? token.Id : -1;
            StepTo(productionTick + 35);
            await CaptureFrame("04_flight_apex");
            StepTo(productionTick + 60);
            await CaptureFrame("05_flight_fall");
            for (var i = 0; i < 80; i++)
            {
                if (FindProduced(runtime, out var t0, id) && t0.Grounded) break;
                runtime.Step();
            }
            FindProduced(runtime, out token, id);
            Check("r21 shots: sun grounded with scale 1", token.Grounded && token.Scale == 1f);
            await CaptureFrame("06_landed");
            var collectStart = runtime.BattleTick;
            var clicked = runtime.CollectSunAt(new Vector2(token.X, token.Y));
            Check("r21 shots: clicked real sun", clicked);
            StepTo(collectStart + 5);
            await CaptureFrame("07_collect_05");
            StepTo(collectStart + 25);
            await CaptureFrame("08_collect_25");
            StepTo(collectStart + 50);
            await CaptureFrame("09_collect_50");
            for (var i = 0; i < 60 && FindProduced(runtime, out _, id); i++) runtime.Step();
            await CaptureFrame("10_collected");
            Check("r21 shots: payout completed at end", !FindProduced(runtime, out _, id) && runtime.Sun >= 25);
            GD.Print($"R21 LIVE shots done fps={_fps} checks={_checks} failures={_failures} finalTick={runtime.BattleTick} sun={runtime.Sun}");
        }
        catch (Exception ex)
        {
            GD.PrintErr("R21 LIVE shots EXCEPTION " + ex);
            _failures++;
        }
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    private void Check(string label, bool condition)
    {
        _checks++;
        if (!condition) { _failures++; GD.PrintErr("R21 LIVE CHECK FAIL " + label); }
        else GD.Print("R21 LIVE CHECK PASS " + label);
    }
}
