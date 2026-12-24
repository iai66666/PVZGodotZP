using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Combat;
using PVZGodotZP.UI;

namespace PVZGodotZP.Dev;

/// <summary>
/// r60 Puff/Fume REAL runtime probe: boots the actual LevelScene for 2-7 (real ActorSceneBridge,
/// LevelRuntime, LevelAudioBridge, render tree) and verifies with an independent geometry oracle:
///  * Puff-shroom never starts a shot outside [mX+60, mX+290] (zX=+254.01, 300 ticks: 0 shots,
///    0 projectiles, no muzzle/particles/cues); at zX=+254 exactly the shot starts, anim_shooting
///    plays, PuffProjectile (not Pea) appears at mX+40,mY+40, centered puff1 draw, trail+audio;
///  * in real flight the Puff spore becomes purple puff1 in the real window (baseline-vs-shot
///    pixel diff inside the expected 32x27 draw rect; mean B/R > G), then expires at age 75
///    (last seen age 74), trail FadeOut ends after ~50 ticks, boundary zombie gets 20 damage +
///    PuffSplat particles on the second shot;
///  * Fume-shroom never fires for zX=mX+364.01; at exactly mX+364 it starts anim_shooting,
///    spawns the real fume_cloud ParticleEffectNode at (mX+85,mY+31) on ShotTick 35 (z 45),
///    a second zombie at +150 takes 20 (boundary zombie untouched: >=0 target vs >0 damage),
///    cues are splat then fume, Fume hits at ShotTick 49, and the cloud state launches exactly
///    40 puff1 particles over its 100-tick lifetime.
/// Run (headless): Godot_console.exe --headless --path . res://src/Dev/PuffFumeR60Probe.tscn -- --out=...
/// Run (window):   Godot_console.exe --path . --resolution 800x600 --fixed-fps 60 --mute res://src/Dev/PuffFumeR60Probe.tscn -- --out=...
/// </summary>
public partial class PuffFumeR60Probe : Node
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static readonly FieldInfo ActorsField =
        typeof(ActorSceneBridge).GetField("_actors", Flags) ?? throw new InvalidOperationException("_actors missing");
    private string _outDir = "work/puff-fume-r60";
    private int _checks;
    private int _failures;
    private LevelScene? _level;
    private LevelRuntime _runtime = null!;
    private ActorSceneBridge _bridge = null!;
    private IActorCombatBridge _combat = null!;

    public override void _Ready()
    {
        foreach (var raw in OS.GetCmdlineUserArgs())
            if (raw.StartsWith("--out=", StringComparison.Ordinal))
                _outDir = raw["--out=".Length..];
        Directory.CreateDirectory(AbsolutePath(_outDir));
        GD.Print($"PUFFFUME R60 READY out={AbsolutePath(_outDir)} display={DisplayServer.GetName()}");
        _ = RunAsync();
    }

    private static string AbsolutePath(string path) => Path.IsPathRooted(path)
        ? Path.GetFullPath(path)
        : Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), path));

    private bool CanCapture => !string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase);

    private async Task NextFrames(int count = 1)
    {
        for (var i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private void Check(string name, bool condition, string detail = "")
    {
        _checks++;
        if (!condition) _failures++;
        var line = $"PUFFFUME R60 {(condition ? "PASS" : "FAIL")} {name}" + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!condition) GD.PrintErr(line);
    }

    private static bool Near(float a, float b, float eps = 0.01f) => MathF.Abs(a - b) <= eps;

    private static T? Field<T>(object target, string name) where T : class =>
        target.GetType().GetField(name, Flags)?.GetValue(target) as T;

    private static void SetField(object target, string name, object? value)
    {
        var field = target.GetType().GetField(name, Flags) ?? throw new InvalidOperationException($"field {name} missing");
        field.SetValue(target, value);
    }

    private static Actor? ActorNodeFor(ActorSceneBridge bridge, long handle) =>
        ActorsField.GetValue(bridge) is System.Collections.IDictionary dict && dict[handle] is Actor actor ? actor : null;

    private static int SlotOf(LevelRuntime runtime, string seedId)
    {
        for (var i = 0; i < runtime.BattleCards.Count; i++)
            if (string.Equals(runtime.BattleCards[i].SeedId, seedId, StringComparison.OrdinalIgnoreCase))
                return i;
        return -1;
    }

    private List<ParticleEffectNode> ParticleNodes(string name)
    {
        var result = new List<ParticleEffectNode>();
        foreach (var node in GetTree().GetNodesInGroup("pvz_particle_effect"))
        {
            if (node is ParticleEffectNode effect && GodotObject.IsInstanceValid(effect) &&
                effect.State is { } state && string.Equals(state.Name, name, StringComparison.OrdinalIgnoreCase))
                result.Add(effect);
        }
        return result;
    }

    private string WriteProfile(string fileName)
    {
        var data = GameDataLoader.LoadEmbedded();
        var unlocks = data.Plants.Select(plant => plant.Id).Append("SHOVEL").Distinct().ToList();
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = "PuffFumeR60Probe",
            ["Language"] = "en",
            ["Level"] = 17,
            ["Unlocks"] = unlocks,
            ["AdventureFinished"] = false,
            ["Purchases"] = 0,
        };
        var dir = Path.Combine(AbsolutePath(_outDir), "profiles");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, fileName + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
        return path;
    }

    private async Task<Image?> CaptureAsync(string fileName, string label)
    {
        if (!CanCapture) return null;
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture()?.GetImage();
        if (image is null)
        {
            Check("window capture " + fileName, false, "viewport image null");
            return null;
        }
        if (image.GetFormat() != Image.Format.Rgba8) image.Convert(Image.Format.Rgba8);
        var path = Path.Combine(AbsolutePath(_outDir), fileName);
        var error = image.SavePng(path);
        // Wide-aware: 800x600 window -> 800x600 shot; 1280x720 -Wide -> 1280x720 shot (visible 1066x600, scaled).
        var expectedWindow = DisplayServer.WindowGetSize();
        Check("window capture " + fileName, error == Error.Ok && image.GetWidth() == expectedWindow.X && image.GetHeight() == expectedWindow.Y,
            $"label={label} err={error} size={image.GetWidth()}x{image.GetHeight()} window={expectedWindow.X}x{expectedWindow.Y}");
        GD.Print($"PUFFFUME R60 SHOT {fileName} label={label}");
        return image;
    }

    /// <summary>Content coords (LevelScene/board space) -> captured screenshot pixels; adds WidescreenLayout.ContentOffset and the viewport scale.</summary>
    private Rect2 ShotRect(Rect2 contentRect, Image shot)
    {
        var visible = GetViewport().GetVisibleRect().Size;
        var offset = WidescreenLayout.ContentOffset(visible);
        var scale = shot.GetWidth() / visible.X;
        return new Rect2((contentRect.Position.X + offset.X) * scale, (contentRect.Position.Y + offset.Y) * scale,
            contentRect.Size.X * scale, contentRect.Size.Y * scale);
    }

    private readonly record struct DiffStats(int Count, double R, double G, double B);

    private static DiffStats RegionDiff(Image before, Image after, Rect2 rect)
    {
        var x0 = Math.Clamp((int)MathF.Floor(rect.Position.X), 0, before.GetWidth() - 1);
        var y0 = Math.Clamp((int)MathF.Floor(rect.Position.Y), 0, before.GetHeight() - 1);
        var x1 = Math.Clamp((int)MathF.Ceiling(rect.Position.X + rect.Size.X), 0, before.GetWidth());
        var y1 = Math.Clamp((int)MathF.Ceiling(rect.Position.Y + rect.Size.Y), 0, before.GetHeight());
        var count = 0; double r = 0, g = 0, b = 0;
        for (var y = y0; y < y1; y++)
        {
            for (var x = x0; x < x1; x++)
            {
                var a = before.GetPixel(x, y);
                var c = after.GetPixel(x, y);
                var delta = MathF.Abs(a.R - c.R) + MathF.Abs(a.G - c.G) + MathF.Abs(a.B - c.B);
                if (delta <= 0.06f) continue;
                count++; r += c.R * 255.0; g += c.G * 255.0; b += c.B * 255.0;
            }
        }
        if (count == 0) return new DiffStats(0, 0, 0, 0);
        return new DiffStats(count, r / count, g / count, b / count);
    }

    private static string Shot(float value) => value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

    private async Task RunAsync()
    {
        try
        {
            await RunCoreAsync();
        }
        catch (Exception ex)
        {
            _failures++;
            GD.PrintErr("PUFFFUME R60 EXCEPTION " + ex);
        }
        GD.Print($"PUFFFUME R60 SUMMARY checks={_checks} pass={_checks - _failures} fail={_failures}");
        GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
    }

    private async Task RunCoreAsync()
    {
        var profile = WriteProfile("puff-fume-2-7");
        OS.SetEnvironment("PVZ_PROFILE_PATH", profile);
        Engine.TimeScale = 0.0;
        GetTree().Paused = false;
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")
                     ?? throw new InvalidOperationException("LevelScene.tscn missing");
        _level = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(_level, "2-7");
        AddChild(_level);
        await NextFrames(2);
        _runtime = Field<LevelRuntime>(_level, "_runtime") ?? throw new InvalidOperationException("runtime missing");
        var chooserConfirmed = false;
        var guard = 0;
        while (_runtime.Phase != LevelPhase.Battle && guard++ < 40000)
        {
            if (_runtime.Phase == LevelPhase.Chooser && !chooserConfirmed)
            {
                var pool = _runtime.ChooserPoolSeedIds.ToList();
                Check("real 2-7 chooser pool offers PUFF_SHROOM and FUME_SHROOM",
                    pool.Contains("PUFF_SHROOM") && pool.Contains("FUME_SHROOM"), string.Join(",", pool));
                var picks = new List<string> { "PUFF_SHROOM", "FUME_SHROOM", "SUN_SHROOM", "SCAREDY_SHROOM", "SUNFLOWER", "WALL_NUT" };
                _runtime.ConfirmChooser(picks);
                chooserConfirmed = true;
            }
            _runtime.Step();
        }
        Check("real 2-7 LevelScene reaches Battle", _runtime.Phase == LevelPhase.Battle,
            $"phase={_runtime.Phase} guard={guard} tick={_runtime.Tick} battleTick={_runtime.BattleTick}");
        _bridge = (ActorSceneBridge)_runtime.Bridge;
        _combat = (IActorCombatBridge)_runtime.Bridge;
        Check("battle start: night 2-7, zero projectiles, zero trails, zero existing zombies",
            _runtime.Layout.Terrain == TerrainKind.Night && _runtime.Projectiles.Count == 0 &&
            _runtime.ProjectileTrails.Count == 0 &&
            !_combat.SnapshotActors().Any(s => s.IsZombie && s.IsAlive),
            $"terrain={_runtime.Layout.Terrain} projectiles={_runtime.Projectiles.Count} trails={_runtime.ProjectileTrails.Count}");
        Check("cards: PUFF_SHROOM + FUME_SHROOM selected", SlotOf(_runtime, "PUFF_SHROOM") >= 0 && SlotOf(_runtime, "FUME_SHROOM") >= 0,
            string.Join(",", _runtime.BattleCards.Select(c => c.SeedId)));
        // Same probe isolation as the other r60/r54 night probes: freeze wave spawning and grant
        // test sun so the Fume-shroom card (75) is affordable; neither touches gameplay code.
        SetField(_runtime, "_waveCountdown", 10_000_000);
        SetField(_runtime, "_zombieHealthToNextWave", -1);
        SetField(_runtime, "_hugeWaveCountdown", 0);
        SetField(_runtime, "_battleSun", 5000);
        GD.Print($"PUFFFUME R60 BATTLE_START tick={_runtime.Tick} battleTick={_runtime.BattleTick} boardShift={_runtime.BoardShiftX} sun={_runtime.Sun}");

        // ================================================================ PUFF-SHROOM
        var puffSlot = SlotOf(_runtime, "PUFF_SHROOM");
        Check("TryPlant PUFF_SHROOM at col1 row0 (real LevelRuntime.TryPlant)", _runtime.TryPlant(puffSlot, 1, 0));
        var puffSnap = _combat.SnapshotActors().FirstOrDefault(s => s.IsPlant && s.ActorId == "P_09" && s.IsAlive);
        Check("P_09 live snapshot present", puffSnap.Handle > 0, $"handle={puffSnap.Handle} x={puffSnap.X} y={puffSnap.Y}");
        var puffHandle = (long)puffSnap.Handle;
        var puffState = _bridge.TryGetActorState(puffSnap.Handle)!;
        var px = puffState.X;
        var py = puffState.Y;
        Check("P_09 origin = col1 row0 (x=120 + Rand(10)-5, mY=rowY=80 + Rand(6)-3)",
            px >= 114.99f && px <= 124.01f && py >= 76.99f && py <= 82.01f,
            $"px={Shot(px)} py={Shot(py)} (State.Y is original mY, not Sprite offset)");
        var puffActor = ActorNodeFor(_bridge, puffHandle) as PlantActor;
        Check("real Puff actor node + body reanim bound", puffActor?.Sprite?.Body is not null,
            $"anim={puffActor?.Sprite?.Body?.CurrentAnimation?.Name}");

        // Puff attack rect right edge: zX = px + 254 is the inclusive touch; px+254.01 must not fire.
        var outX = px + 254.01f;
        Check("SpawnZombieAtForTest Z_01 beyond Puff attack rect", _runtime.SpawnZombieAtForTest("Z_01", outX, 0));
        var zSnap = _combat.SnapshotActors().Where(s => s.IsZombie && s.IsAlive && s.Row == 0 && MathF.Abs(s.X - outX) <= 1f)
            .OrderByDescending(s => s.Handle).FirstOrDefault();
        var zState = _bridge.TryGetActorState(zSnap.Handle)!;
        zState.Speed = 0f;
        zState.X = outX;
        var puffCueBase = _runtime.Audio.CueLog.Count;
        var cooldownMin = int.MaxValue; var cooldownMax = int.MinValue;
        for (var i = 0; i < 300; i++)
        {
            _runtime.Step();
            zState.X = outX; zState.Speed = 0f;
            cooldownMin = Math.Min(cooldownMin, puffState.AttackCooldown);
            cooldownMax = Math.Max(cooldownMax, puffState.AttackCooldown);
        }
        Check("PUFF out-of-range (zX=mX+254.01, 300 ticks): 0 shots / 0 projectiles / 0 shot cues / 0 muzzle",
            puffState.ShotsFired == 0 && !_runtime.Projectiles.Any(p => p.ProjectileId == "PUFF") &&
            !_runtime.Audio.CueLog.Skip(puffCueBase).Any(c => c == "puff" || c == "shoot") &&
            ParticleNodes("puff_shroom_muzzle").Count == 0,
            $"shots={puffState.ShotsFired} cooldownRange=[{cooldownMin},{cooldownMax}] projectiles={_runtime.Projectiles.Count} " +
            $"newCues=[{string.Join(",", _runtime.Audio.CueLog.Skip(puffCueBase))}] muzzleNodes={ParticleNodes("puff_shroom_muzzle").Count}");
        Check("cooldown still decremented/reset while no target (not frozen)", cooldownMin <= 1 && cooldownMax >= 120,
            $"min={cooldownMin} max={cooldownMax}");

        Image? puffBaseline = await CaptureAsync("00_puff_before_shot.png", "idle baseline before Puff fires");
        var boundaryX = px + 254f;
        zState.X = boundaryX;
        var puffStartTick = -1; var puffStartAnim = string.Empty; var startAnimActive = false;
        for (var i = 0; i < 400 && puffState.ShotsFired == 0; i++)
        {
            _runtime.Step();
            zState.X = boundaryX; zState.Speed = 0f;
            if (puffStartTick < 0 && puffState.ShotActive && puffState.ShotsFired == 0)
            {
                puffStartTick = _runtime.Tick;
                startAnimActive = puffActor?.Sprite?.Body?.CurrentAnimation?.Name == "anim_shooting";
                puffStartAnim = puffActor?.Sprite?.Body?.CurrentAnimation?.Name ?? string.Empty;
            }
        }
        Check("PUFF inclusive boundary zX=mX+254 starts shot: anim_shooting plays, release at +28 ticks",
            puffStartTick > 0 && startAnimActive && puffState.ShotsFired == 1,
            $"startTick={puffStartTick} startAnim={puffStartAnim} shots={puffState.ShotsFired} tick={_runtime.Tick}");
        var puffProj = _runtime.Projectiles.FirstOrDefault(p => p.ProjectileId == "PUFF");
        Check("real runtime projectile object is PuffProjectile (not PeaProjectile)",
            puffProj is PuffProjectile && puffProj is not PeaProjectile,
            $"type={puffProj?.GetType().Name} id={puffProj?.ProjectileId}");
        Check("Puff release at (mX+40,mY+40), same-tick UpdateProjectiles moved +3.33 age=1",
            puffProj is not null && Near(puffProj.X, px + 40f + 3.33f) && Near(puffProj.Y, py + 40f) &&
            puffProj.Row == 0 && puffProj.AgeTicks == 1 && puffProj.Damage == 20,
            puffProj is null ? "no projectile" : $"x={Shot(puffProj.X)} y={Shot(puffProj.Y)} age={puffProj.AgeTicks} dmg={puffProj.Damage}");
        Check("PuffProjectile: motion=puff, no shadow, no pea collision extend, no torchwood, puff1 image",
            puffProj is PuffProjectile pp0 && pp0.Motion == ProjectileMotionKind.Puff && !pp0.HasGroundShadow &&
            pp0.CollisionLeftExtend == 0 && !pp0.CanConvertAtTorchwood &&
            pp0.Definition.Image == "particles/PuffShroom_puff1.png" && !pp0.TryGroundShadowAnchor(TerrainKind.Night, out _),
            puffProj is null ? "" : $"image={puffProj.Definition.Image} motion={puffProj.Motion}");
        if (puffProj is not null)
        {
            var frame1 = puffProj.ResolveDraw(32f, 27f);
            var scale1 = 0.3f + 0.7f * 1f / 30f;
            Check("age1 draw: 32x27 centered (X+16,Y+13.5) scaled 0.3+0.7*age/30",
                Near(frame1.Width, 32f * scale1, 0.001f) && Near(frame1.Height, 27f * scale1, 0.001f) &&
                Near(frame1.X, puffProj.X + 16f - 32f * scale1 / 2f, 0.001f) &&
                Near(frame1.Y, puffProj.Y + 13.5f - 27f * scale1 / 2f, 0.001f),
                $"frame=({Shot(frame1.X)},{Shot(frame1.Y)},{Shot(frame1.Width)},{Shot(frame1.Height)})");
        }
        Check("Puff trail state created: puff_shroom_trail attached at (proj.X+13, proj.Y+13)",
            _runtime.ActiveProjectileTrailCount == 1 && _runtime.ProjectileTrails.Count == 1 &&
            _runtime.ProjectileTrails[0].Name == "puff_shroom_trail" && puffProj is not null &&
            Near(_runtime.ProjectileTrails[0].CenterX, puffProj.X + 13f) && Near(_runtime.ProjectileTrails[0].CenterY, puffProj.Y + 13f),
            _runtime.ProjectileTrails.Count == 0 ? "no trail" : $"name={_runtime.ProjectileTrails[0].Name} center=({Shot(_runtime.ProjectileTrails[0].CenterX)},{Shot(_runtime.ProjectileTrails[0].CenterY)})");
        var muzzleNodes = ParticleNodes("puff_shroom_muzzle");
        Check("real muzzle ParticleEffectNode at (mX+58,mY+53) z=LevelLayerZ.TopParticle=591 spawns 6..8 puff2 particles",
            muzzleNodes.Count == 1 && muzzleNodes[0].State is { } ms && Near(ms.CenterX, px + 58f) && Near(ms.CenterY, py + 53f) &&
            muzzleNodes[0].ZIndex == LevelLayerZ.TopParticle && !muzzleNodes[0].ZAsRelative && ms.Name == "puff_shroom_muzzle" && ms.LiveParticleCount >= 6 && ms.LiveParticleCount <= 8 &&
            muzzleNodes[0].IsInsideTree(),
            muzzleNodes.Count == 0 ? "no muzzle node" : $"center=({Shot(muzzleNodes[0].State!.CenterX)},{Shot(muzzleNodes[0].State!.CenterY)}) z={muzzleNodes[0].ZIndex} live={muzzleNodes[0].State!.LiveParticleCount} total={muzzleNodes[0].State!.TotalSpawned}");
        var puffFireCues = _runtime.Audio.CueLog.Skip(puffCueBase).Where(c => c == "shoot" || c == "puff").ToList();
        Check("Puff fire cues in order: shoot (FOLEY_THROW) then puff (FOLEY_PUFF)",
            puffFireCues.Count == 2 && puffFireCues[0] == "shoot" && puffFireCues[1] == "puff",
            $"cues=[{string.Join(",", _runtime.Audio.CueLog.Skip(puffCueBase))}]");
        // Move the boundary zombie far away so this first spore flies its full 75-tick lifetime.
        var farX = px + 520f;
        zState.X = farX;
        var maxAgeSeen = 0; var age16Captured = false; var age30Captured = false;
        var diffAt30 = default(DiffStats); var frame30 = default(ProjectileDrawFrame);
        for (var i = 0; i < 120; i++)
        {
            var live = _runtime.Projectiles.FirstOrDefault(p => p.ProjectileId == "PUFF");
            if (live is null) break;
            maxAgeSeen = Math.Max(maxAgeSeen, live.AgeTicks);
            if (live.AgeTicks == 16 && !age16Captured)
            {
                age16Captured = true;
                await CaptureAsync("01_puff_spore_flight_age16.png", "PuffSpore puff1 age16 scale~.67 centered");
            }
            if (live.AgeTicks == 30 && !age30Captured)
            {
                age30Captured = true;
                frame30 = live.ResolveDraw(32f, 27f);
                var shot30 = await CaptureAsync("02_puff_spore_flight_age30.png", "PuffSpore puff1 age30 scale 1.0 full size");
                if (shot30 is not null && puffBaseline is not null)
                {
                    diffAt30 = RegionDiff(puffBaseline, shot30, ShotRect(new Rect2(frame30.X, frame30.Y, frame30.Width, frame30.Height), shot30));
                    Check("window pixels: purple puff1 drawn inside age30 rect (baseline-vs-shot diff)",
                        diffAt30.Count >= 100 && diffAt30.B > diffAt30.G && diffAt30.R > diffAt30.G,
                        $"rect=({Shot(frame30.X)},{Shot(frame30.Y)},{Shot(frame30.Width)},{Shot(frame30.Height)}) changed={diffAt30.Count} meanRGB=({diffAt30.R:0.1},{diffAt30.G:0.1},{diffAt30.B:0.1})");
                }
                var trailLayer = Field<ParticleStateLayer>(_level!, "_projectileTrailLayer");
                Check("trail layer source has live puff_shroom_trail render items (window: actually drawn)",
                    trailLayer is not null && trailLayer.Source is not null && trailLayer.Source().Count == 1 &&
                    (!CanCapture || trailLayer.LastDrawnCount > 0),
                    $"layer={(trailLayer != null)} source={(trailLayer?.Source?.Invoke().Count ?? -1)} drawn={trailLayer?.LastDrawnCount ?? -1} canCapture={CanCapture}");
            }
            _runtime.Step();
            zState.X = farX; zState.Speed = 0f;
        }
        Check("Puff spore lives 75 ticks in real runtime: last seen age 74 then removed before collision",
            maxAgeSeen == 74 && !_runtime.Projectiles.Any(p => p.ProjectileId == "PUFF"),
            $"maxAgeSeen={maxAgeSeen} remaining={_runtime.Projectiles.Count(p => p.ProjectileId == "PUFF")}");
        Check("Projectile::Die PUFF triggers trail FadeOut cross-fade (state still alive, 50 ticks)",
            _runtime.ProjectileTrailCrossFades >= 1 && _runtime.ActiveProjectileTrailCount >= 1,
            $"crossfades={_runtime.ProjectileTrailCrossFades} active={_runtime.ActiveProjectileTrailCount}");
        for (var i = 0; i < 55; i++)
        {
            _runtime.Step();
            zState.X = farX; zState.Speed = 0f;
        }
        Check("trail FadeOut expires (no projectiles/trails after ~50 ticks)",
            _runtime.ActiveProjectileTrailCount == 0 && _runtime.ProjectileTrails.Count == 0,
            $"active={_runtime.ActiveProjectileTrailCount} trails={_runtime.ProjectileTrails.Count}");

        // Second Puff shot hits the boundary zombie: 20 damage + PuffSplat particle pool.
        zState.X = boundaryX;
        var hitsBefore = _runtime.ProjectileHitCount;
        var healthBefore = zState.Health;
        var hitGuard = 0;
        while (_runtime.ProjectileHitCount == hitsBefore && hitGuard++ < 500)
        {
            _runtime.Step();
            zState.X = boundaryX; zState.Speed = 0f;
        }
        Check("real Puff shot at zX=mX+254 hits: 20 damage (270->250), ProjectileHitCount+1, PuffSplat active",
            _runtime.ProjectileHitCount == hitsBefore + 1 && zState.Health == healthBefore - 20 &&
            _runtime.LastProjectileHit is { ProjectileId: "PUFF" } hit && zState.Health == 250 &&
            _runtime.ProjectileParticles.ActiveEffects > 0,
            $"hits={_runtime.ProjectileHitCount - hitsBefore} hp={healthBefore}->{zState.Health} guard={hitGuard} " +
            $"last={(hitGuard > 0 ? _runtime.LastProjectileHit?.ProjectileId : "none")} activeSplat={_runtime.ProjectileParticles.ActiveEffects}");
        var splatItems = _runtime.ProjectileParticles.RenderItems;
        Check("PuffSplat renders PuffShroomPuff2 sprites (not pea splat)",
            splatItems.Count > 0 && splatItems.All(s => s.Texture.Contains("PuffShroomPuff2", StringComparison.OrdinalIgnoreCase)),
            string.Join(",", splatItems.Select(s => s.Texture).Distinct()));
        await CaptureAsync("03_puff_hit_splat.png", "Puff spore hit: zombie 250 HP + PuffSplat particles");
        Check("zombie still alive after Puff 20 damage (270->250)", zState.IsAlive);
        // Remove the test zombie so the Puff stops seeking; the plant stays in the scene.
        _combat.ApplyDamageToActor(zSnap.Handle, 100000, DamageKind.Shovel);
        for (var i = 0; i < 3; i++) _runtime.Step();
        Check("Puff target removed: zombie no longer alive", !zState.IsAlive);

        // ================================================================ FUME-SHROOM
        var fumeSlot = SlotOf(_runtime, "FUME_SHROOM");
        Check("TryPlant FUME_SHROOM at col1 row4 (real TryPlant)", _runtime.TryPlant(fumeSlot, 1, 4));
        var fumeSnap = _combat.SnapshotActors().FirstOrDefault(s => s.IsPlant && s.ActorId == "P_11" && s.IsAlive);
        Check("P_11 live snapshot present", fumeSnap.Handle > 0, $"handle={fumeSnap.Handle} x={fumeSnap.X} y={fumeSnap.Y}");
        var fumeHandle = (long)fumeSnap.Handle;
        var fumeState = _bridge.TryGetActorState(fumeSnap.Handle)!;
        var fx = fumeState.X; var fy = fumeState.Y;
        Check("P_11 origin col1 row4: x=120, State.Y=rowY=480 (no height offset for Fume)",
            Near(fx, 120f) && Near(fy, 480f), $"fx={Shot(fx)} fy={Shot(fy)}");
        var fumeActor = ActorNodeFor(_bridge, fumeHandle) as PlantActor;
        Check("real Fume actor node + body reanim bound", fumeActor?.Sprite?.Body is not null,
            $"anim={fumeActor?.Sprite?.Body?.CurrentAnimation?.Name}");

        var foutX = fx + 364.01f;
        Check("SpawnZombieAtForTest Z_01 beyond Fume attack rect", _runtime.SpawnZombieAtForTest("Z_01", foutX, 4));
        var fzSnap = _combat.SnapshotActors().Where(s => s.IsZombie && s.IsAlive && s.Row == 4 && MathF.Abs(s.X - foutX) <= 1f)
            .OrderByDescending(s => s.Handle).FirstOrDefault();
        var fzState = _bridge.TryGetActorState(fzSnap.Handle)!;
        fzState.Speed = 0f; fzState.X = foutX;
        var fumeCueBase = _runtime.Audio.CueLog.Count;
        for (var i = 0; i < 300; i++)
        {
            _runtime.Step();
            fzState.X = foutX; fzState.Speed = 0f;
        }
        Check("FUME out-of-range (zX=mX+364.01, 300 ticks): 0 shots / 0 damage specs / 0 fume cues / 0 cloud nodes",
            fumeState.ShotsFired == 0 && fzState.Health == 270 &&
            !_runtime.Audio.CueLog.Skip(fumeCueBase).Any(c => c == "fume" || c == "splat") &&
            ParticleNodes("fume_cloud").Count == 0,
            $"shots={fumeState.ShotsFired} hp={fzState.Health} newCues=[{string.Join(",", _runtime.Audio.CueLog.Skip(fumeCueBase))}] clouds={ParticleNodes("fume_cloud").Count}");

        Image? fumeBaseline = await CaptureAsync("04_fume_before_shot.png", "Fume idle baseline before shot");
        var fboundary = fx + 364f;
        fzState.X = fboundary;
        var bX = fx + 150f;
        Check("SpawnZombieAtForTest Z_01 inside Fume rect at mX+150", _runtime.SpawnZombieAtForTest("Z_01", bX, 4));
        var bSnap = _combat.SnapshotActors().Where(s => s.IsZombie && s.IsAlive && s.Row == 4 && MathF.Abs(s.X - bX) <= 1f)
            .OrderByDescending(s => s.Handle).FirstOrDefault();
        var bState = _bridge.TryGetActorState(bSnap.Handle)!;
        bState.Speed = 0f; bState.X = bX;
        var fumeStartTick = -1; var cloudTick = -1; var fumeFireTick = -1;
        ParticleEffectNode? cloudNode = null; ParticleEffectState? cloudState = null;
        var animAtCloud = string.Empty; var animAtStart = string.Empty; var cloudZ = -1;
        for (var i = 0; i < 500 && fumeState.ShotsFired == 0; i++)
        {
            _runtime.Step();
            fzState.X = fboundary; fzState.Speed = 0f;
            bState.X = bX; bState.Speed = 0f;
            if (fumeStartTick < 0 && fumeState.ShotActive && fumeState.ShotsFired == 0)
            {
                fumeStartTick = _runtime.Tick;
                animAtStart = fumeActor?.Sprite?.Body?.CurrentAnimation?.Name ?? string.Empty;
            }
            if (cloudNode is null)
            {
                var clouds = ParticleNodes("fume_cloud");
                if (clouds.Count > 0)
                {
                    cloudNode = clouds[0];
                    cloudState = cloudNode.State;
                    cloudTick = _runtime.Tick;
                    cloudZ = cloudNode.ZIndex;
                    animAtCloud = fumeActor?.Sprite?.Body?.CurrentAnimation?.Name ?? string.Empty;
                    GD.Print($"PUFFFUME R60 CLOUD tick={cloudTick} start={fumeStartTick} center=({Shot(cloudState!.CenterX)},{Shot(cloudState.CenterY)}) z={cloudZ} anim={animAtCloud}");
                }
            }
            if (fumeState.ShotsFired > 0)
            {
                fumeFireTick = _runtime.Tick;
                break;
            }
        }
        Check("FUME inclusive boundary zX=mX+364 starts shot: anim_shooting plays",
            fumeStartTick > 0 && animAtStart == "anim_shooting" && fumeState.ShotsFired == 1,
            $"startTick={fumeStartTick} anim={animAtStart} shots={fumeState.ShotsFired} fireTick={fumeFireTick}");
        Check("FumeCloud spawned exactly at ShotTick 35 (start+35) from (mX+85,mY+31), z=RowBandZ.Particle(4)=470, anim_shooting active",
            cloudNode is not null && cloudTick == fumeStartTick + 35 && cloudState is not null &&
            Near(cloudState.CenterX, fx + 85f) && Near(cloudState.CenterY, fy + 31f) && cloudZ == RowBandZ.Particle(fumeState.Row) &&
            animAtCloud == "anim_shooting",
            cloudState is null ? "no cloud" : $"tick={cloudTick} want={fumeStartTick + 35} center=({Shot(cloudState.CenterX)},{Shot(cloudState.CenterY)}) want=({Shot(fx + 85f)},{Shot(fy + 31f)}) z={cloudZ} anim={animAtCloud}");
        Check("Fume Fire at ShotTick 49: in-range zombie 270->250, boundary zombie untouched (270), Shot hits=1",
            fumeFireTick == fumeStartTick + 49 && bState.Health == 250 && fzState.Health == 270 &&
            _runtime.ActorEvents.Any(e => e.Kind == "Shot" && e.ActorId == (int)fumeHandle && e.Value == 1),
            $"fireTick={fumeFireTick} want={fumeStartTick + 49} bHp={bState.Health} boundaryHp={fzState.Health} " +
            $"shotEvents=[{string.Join(",", _runtime.ActorEvents.Where(e => e.Kind == "Shot" && e.ActorId == (int)fumeHandle).Select(e => e.Value))}]");
        var fumeCues = _runtime.Audio.CueLog.Skip(fumeCueBase).Where(c => c == "splat" || c == "fume").ToList();
        Check("Fume cues: one splat for the one hit, then fume last (FOLEY_SPLAT per hit -> FOLEY_FUME)",
            fumeCues.Count == 2 && fumeCues[0] == "splat" && fumeCues[1] == "fume",
            $"filtered=[{string.Join(",", fumeCues)}] raw=[{string.Join(",", _runtime.Audio.CueLog.Skip(fumeCueBase))}]");
        var fumeShotNode = await CaptureAsync("05_fume_fire_hit.png", "Fume shooting animation frame + cloud + damaged zombie");
        if (fumeShotNode is not null && CanCapture && cloudState is not null)
        {
            var cloudRect = ShotRect(new Rect2(fx + 96f, fy + 1f, 260f, 100f), fumeShotNode);
            var cloudDiff = RegionDiff(fumeBaseline!, fumeShotNode, cloudRect);
            Check("window pixels: FumeCloud particles drawn to the right of the Fume (baseline-vs-shot diff)",
                cloudDiff.Count >= 3, $"cloudRect={cloudRect} changed={cloudDiff.Count} meanRGB=({cloudDiff.R:0.1},{cloudDiff.G:0.1},{cloudDiff.B:0.1})");
        }
        var cloudNodeDrawnOk = cloudNode is not null && cloudNode.State is not null;
        Check("FumeCloud node is a real ParticleEffectNode in the scene with live puff1 particles",
            cloudNodeDrawnOk && cloudNode!.IsInsideTree() && (cloudNode.DrawnItemCount > 0 || !CanCapture),
            cloudNode is null ? "no node" : $"inside={cloudNode.IsInsideTree()} drawn={cloudNode.DrawnItemCount} live={cloudNode.State!.LiveParticleCount} updates={cloudNode.State.Updates}");

        // Let the cloud state run its whole 100-tick lifetime on the real host clock.
        var cloudGuard = 0;
        while (cloudState is not null && !cloudState.Finished && cloudGuard++ < 180)
        {
            _runtime.Step();
            fzState.X = fboundary; fzState.Speed = 0f; bState.X = bX; bState.Speed = 0f;
        }
        Check("FumeCloud 100-tick state completes on the real bridge clock: 40 puff1 particles launched, Finished",
            cloudState is not null && cloudState.Finished && cloudState.TotalSpawned == 40,
            cloudState is null ? "no cloud" : $"finished={cloudState.Finished} updates={cloudState.Updates} spawned={cloudState.TotalSpawned} guard={cloudGuard}");
        await NextFrames(2);
        Check("FumeCloud node freed after state completion", cloudNode is null || !GodotObject.IsInstanceValid(cloudNode),
            cloudNode is null ? "no node" : $"valid={GodotObject.IsInstanceValid(cloudNode)}");
        GD.Print($"PUFFFUME R60 END tick={_runtime.Tick} battleTick={_runtime.BattleTick} phase={_runtime.Phase}");
    }
}
