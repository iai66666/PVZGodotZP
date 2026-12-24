using System;
using System.Collections.Generic;
using System.Globalization;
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
/// r61 D1 REAL 2-7 regression probe: Scaredy-shroom (P_14) must fire the PROJECTILE_PUFF spore
/// body with MOTION_STRAIGHT, not Puff-shroom's short-lived MOTION_PUFF.
///   * real LevelScene 2-7, real TryPlant P_14 at col0 row3 (mX=40, mY=380) → right-side Z_01 at
///     mX+400 row3, frozen at gap400 (inside Scaredy's mX+60..mX+860 attack rect);
///   * shot is StraightSporeProjectile / SCAREDY_PUFF, 20 dmg, 3.33 px/tick, plain 40x40 spore
///     rect, no ground shadow, not PeaProjectile/PuffProjectile, no torchwood, PuffSplat + trail;
///   * survives age 74/75/76 (unlike Puff's age75 pre-collision death), window screenshots at
///     age30 and age75 show the purple puff1 in the projectile draw rect;
///   * hit is recorded on Z_01: health 270→250, impact cue hit (FOLEY_SPLAT), real PuffShroomPuff2 impact
///     particles active, hit.X matches the independent closed-form contact age (gap400 → 111);
///   * control: Puff-shroom (P_09) still fires PuffProjectile / PUFF with Motion=Puff and dies
///     at age75 before hitting a zombie moved out of reach.
/// Run (window): Godot_console.exe --path . --resolution 800x600 --fixed-fps 60 --mute res://src/Dev/ScaredySporeR61Probe.tscn -- --out=...
/// </summary>
public partial class ScaredySporeR61Probe : Node
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private string _outDir = "work/scaredy-spore-r61";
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
        GD.Print($"SCAREDYR61 READY out={AbsolutePath(_outDir)} display={DisplayServer.GetName()}");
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
        var line = $"SCAREDYR61 {(condition ? "PASS" : "FAIL")} {name}" + (detail.Length > 0 ? " | " + detail : "");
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
            ["Name"] = "ScaredySporeR61Probe",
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
        // Wide-aware: 800x600 window -> 800x600 shot; 1280x720 -Wide -> 1280x720 shot (visible is 1066x600, scaled).
        var expectedWindow = DisplayServer.WindowGetSize();
        Check("window capture " + fileName, error == Error.Ok && image.GetWidth() == expectedWindow.X && image.GetHeight() == expectedWindow.Y,
            $"label={label} err={error} size={image.GetWidth()}x{image.GetHeight()} window={expectedWindow.X}x{expectedWindow.Y}");
        GD.Print($"SCAREDYR61 SHOT {fileName} label={label}");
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

    private static string Shot(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    private async Task RunAsync()
    {
        try
        {
            await RunCoreAsync();
        }
        catch (Exception ex)
        {
            _failures++;
            GD.PrintErr("SCAREDYR61 EXCEPTION " + ex);
        }
        GD.Print($"SCAREDYR61 SUMMARY checks={_checks} pass={_checks - _failures} fail={_failures}");
        GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
    }

    private async Task RunCoreAsync()
    {
        var profile = WriteProfile("scaredy-straight-2-7");
        OS.SetEnvironment("PVZ_PROFILE_PATH", profile);
        Engine.TimeScale = 0.0;
        GetTree().Paused = false;
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")
                     ?? throw new InvalidOperationException("LevelScene.tscn missing");
        _level = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(_level, "2-7");
        AddChild(_level);
        await NextFrames(3);
        _runtime = Field<LevelRuntime>(_level, "_runtime") ?? throw new InvalidOperationException("runtime missing");
        var chooserConfirmed = false;
        var guard = 0;
        while (_runtime.Phase != LevelPhase.Battle && guard++ < 40000)
        {
            if (_runtime.Phase == LevelPhase.Chooser && !chooserConfirmed)
            {
                var pool = _runtime.ChooserPoolSeedIds.ToList();
                Check("real 2-7 chooser pool offers SCAREDY_SHROOM + PUFF_SHROOM",
                    pool.Contains("SCAREDY_SHROOM") && pool.Contains("PUFF_SHROOM"), string.Join(",", pool));
                var picks = new List<string> { "SCAREDY_SHROOM", "PUFF_SHROOM", "FUME_SHROOM", "SUN_SHROOM", "SUNFLOWER", "WALL_NUT" };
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
        // Same probe isolation as PuffFumeR60Probe/NightPlantsAR54Probe: freeze wave spawning and
        // grant test sun; neither touches gameplay code or projectile rules.
        SetField(_runtime, "_waveCountdown", 10_000_000);
        SetField(_runtime, "_zombieHealthToNextWave", -1);
        SetField(_runtime, "_hugeWaveCountdown", 0);
        SetField(_runtime, "_battleSun", 5000);

        // ============================================================ SCAREDY-SHROOM (D1)
        var slot = SlotOf(_runtime, "SCAREDY_SHROOM");
        Check("TryPlant SCAREDY_SHROOM at col0 row3 (real LevelRuntime.TryPlant)", slot >= 0 && _runtime.TryPlant(slot, 0, 3));
        var plantSnap = _combat.SnapshotActors().FirstOrDefault(s => s.IsPlant && s.ActorId == "P_14" && s.IsAlive);
        Check("P_14 live snapshot present", plantSnap.Handle > 0, $"handle={plantSnap.Handle} x={plantSnap.X} y={plantSnap.Y}");
        var plantState = _bridge.TryGetActorState(plantSnap.Handle)!;
        var px = plantState.X;
        var py = plantState.Y;
        Check("P_14 col0 row3 origin (40,380); its definition projectile is SCAREDY_PUFF",
            Near(px, 40f) && Near(py, 380f) && plantState.Definition.Projectile == "SCAREDY_PUFF",
            $"px={Shot(px)} py={Shot(py)} projectile={plantState.Definition.Projectile}");
        var targetX = px + 400f;
        Check("SpawnZombieAtForTest Z_01 at mX+400 row3", _runtime.SpawnZombieAtForTest("Z_01", targetX, 3));
        var zSnap = _combat.SnapshotActors().Where(s => s.IsZombie && s.IsAlive && s.Row == 3 && s.ActorId == "Z_01")
            .OrderByDescending(s => s.Handle).FirstOrDefault();
        var zState = _bridge.TryGetActorState(zSnap.Handle)!;
        zState.Speed = 0f;
        zState.X = targetX;
        var hp0 = zState.Health;
        Check("Z_01 pinned at gap400 inside Scaredy attack rect mX+60..mX+860; hp0=270",
            Near(zState.X - px, 400f) && hp0 == 270 &&
            RangedAttackTargetRules.Qualifies(px + 60f, px + 860f, zState.X),
            $"zX={Shot(zState.X)} gap={Shot(zState.X - px)} hp={hp0}");

        var baseline = await CaptureAsync("00_scaredy_before_shot.png", "Scaredy idle + Z_01 pinned at gap400");
        var trailLayer = Field<ParticleStateLayer>(_level, "_projectileTrailLayer");
        var projLayer = Field<LevelProjectileLayer>(_level, "_projectileLayer");
        var cueBase = _runtime.Audio.CueLog.Count;
        var hitBase = _runtime.ProjectileHitCount;

        BattleProjectile? firstSpore = null;
        var firstId = -1;
        var shotTick = -1;
        var hitTick = -1;
        var hitAge = -1;
        var lastAge = 0;
        var lastX = 0f;
        var originX = 0f;
        var firstAge = 0;
        var age30Captured = false;
        var age75Captured = false;
        var diff30 = default(DiffStats);
        var diff75 = default(DiffStats);
        var trailAtShotOk = false;
        var trailAtShotDetail = "no shot";
        var muzzleOk = false;
        var muzzleDetail = "no shot";
        var age30LayerOk = false;
        var age30LayerDetail = "no age30 sample";

        for (var t = 1; t <= 800; t++)
        {
            _runtime.Step();
            zState.X = targetX;
            zState.Speed = 0f;
            if (firstSpore is null)
            {
                firstSpore = _runtime.Projectiles.FirstOrDefault(p => p.ProjectileId == "SCAREDY_PUFF" || p.ProjectileId == "PUFF");
                if (firstSpore is not null)
                {
                    shotTick = _runtime.BattleTick;
                    firstId = firstSpore.Id;
                    firstAge = firstSpore.AgeTicks;
                    originX = firstSpore.X - firstSpore.VelocityX * firstSpore.AgeTicks;
                    GD.Print($"SCAREDYR61 SCAREDY first id={firstId} class={firstSpore.GetType().Name} proj={firstSpore.ProjectileId} " +
                             $"motion={firstSpore.Motion} family={firstSpore.Definition.Family} x={Shot(firstSpore.X)} y={Shot(firstSpore.Y)} " +
                             $"age={firstSpore.AgeTicks} originX={Shot(originX)} vx={Shot(firstSpore.VelocityX)} dmg={firstSpore.Damage} " +
                             $"maxAge={firstSpore.MaxAgeTicks} maxX={Shot(firstSpore.Definition.MaxX)}");
                    trailAtShotOk = _runtime.ActiveProjectileTrailCount == 1 && _runtime.ProjectileTrails.Count == 1 &&
                                   _runtime.ProjectileTrails[0].Name == "puff_shroom_trail" &&
                                   Near(_runtime.ProjectileTrails[0].CenterX, firstSpore.X + 13f) &&
                                   Near(_runtime.ProjectileTrails[0].CenterY, firstSpore.Y + 13f);
                    trailAtShotDetail = _runtime.ProjectileTrails.Count == 0
                        ? "no trail"
                        : $"count={_runtime.ProjectileTrails.Count} name={_runtime.ProjectileTrails[0].Name} " +
                          $"center=({Shot(_runtime.ProjectileTrails[0].CenterX)},{Shot(_runtime.ProjectileTrails[0].CenterY)}) " +
                          $"expect=({Shot(firstSpore.X + 13f)},{Shot(firstSpore.Y + 13f)})";
                    var muzzleNodes = ParticleNodes("puff_shroom_muzzle");
                    muzzleOk = muzzleNodes.Count == 1 && muzzleNodes[0].State is { } ms &&
                               Near(ms.CenterX, px + 56f) && Near(ms.CenterY, py + 34f) &&
                               muzzleNodes[0].ZIndex == RowBandZ.At(firstSpore.Row, 61) && muzzleNodes[0].ZAsRelative && ms.LiveParticleCount >= 6 && ms.LiveParticleCount <= 8 &&
                               muzzleNodes[0].IsInsideTree();
                    muzzleDetail = muzzleNodes.Count == 0
                        ? "no muzzle node"
                        : $"nodes={muzzleNodes.Count} center=({Shot(muzzleNodes[0].State!.CenterX)},{Shot(muzzleNodes[0].State!.CenterY)}) " +
                          $"expect=({Shot(px + 56f)},{Shot(py + 34f)}) z={muzzleNodes[0].ZIndex} live={muzzleNodes[0].State!.LiveParticleCount} " +
                          $"total={muzzleNodes[0].State!.TotalSpawned}";
                }
            }
            if (firstSpore is not null && firstId >= 0)
            {
                var live = _runtime.Projectiles.FirstOrDefault(p => p.Id == firstId);
                if (live is not null)
                {
                    lastAge = live.AgeTicks;
                    lastX = live.X;
                    if (live.AgeTicks == 30 && !age30Captured)
                    {
                        age30Captured = true;
                        var frame30 = live.ResolveDraw(32f, 27f);
                        var img30 = await CaptureAsync("01_scaredy_spore_flight_age30.png", "Scaredy straight spore puff1 age30 scale~1");
                        if (img30 is not null && baseline is not null)
                        {
                            diff30 = RegionDiff(baseline, img30, ShotRect(new Rect2(frame30.X, frame30.Y, frame30.Width, frame30.Height), img30));
                            Check("window pixels: purple puff1 drawn inside Scaredy straight spore age30 rect (baseline-vs-shot diff)",
                                diff30.Count >= 100 && diff30.B > diff30.G && diff30.R > diff30.G,
                                $"rect=({Shot(frame30.X)},{Shot(frame30.Y)},{Shot(frame30.Width)},{Shot(frame30.Height)}) changed={diff30.Count} " +
                                $"meanRGB=({diff30.R:0.0},{diff30.G:0.0},{diff30.B:0.0})");
                        }
                        age30LayerOk = projLayer is not null && trailLayer is not null &&
                                       trailLayer.Source is not null && trailLayer.Source().Count == 1 &&
                                       (!CanCapture || (projLayer.LastDrawnCount > 0 && trailLayer.LastDrawnCount > 0));
                        age30LayerDetail = $"projectileDrawn={projLayer?.LastDrawnCount ?? -1} " +
                                           $"trailSource={trailLayer?.Source?.Invoke().Count ?? -1} trailDrawn={trailLayer?.LastDrawnCount ?? -1} canCapture={CanCapture}";
                    }
                    if (live.AgeTicks == 75 && !age75Captured)
                    {
                        age75Captured = true;
                        var frame75 = live.ResolveDraw(32f, 27f);
                        var img75 = await CaptureAsync("02_scaredy_spore_still_alive_age75.png", "Scaredy straight spore alive at age75 (Puff would already be gone)");
                        if (img75 is not null && baseline is not null)
                        {
                            diff75 = RegionDiff(baseline, img75, ShotRect(new Rect2(frame75.X, frame75.Y, frame75.Width, frame75.Height), img75));
                            Check("window pixels: Scaredy spore still visible at age75 (not Puff's age-75 death)",
                                diff75.Count >= 100 && diff75.B > diff75.G && diff75.R > diff75.G,
                                $"rect=({Shot(frame75.X)},{Shot(frame75.Y)},{Shot(frame75.Width)},{Shot(frame75.Height)}) changed={diff75.Count} " +
                                $"meanRGB=({diff75.R:0.0},{diff75.G:0.0},{diff75.B:0.0})");
                        }
                    }
                }
                else
                {
                    hitTick = _runtime.BattleTick;
                    hitAge = lastAge + 1;
                    break;
                }
            }
        }

        var hpAfter = zState.Health;
        var hit = _runtime.LastProjectileHit;
        var cues = _runtime.Audio.CueLog.Skip(cueBase).ToList();
        GD.Print($"SCAREDYR61 SCAREDY result shotTick={shotTick} hitTick={hitTick} lastAgeSeen={lastAge} hitAge={hitAge} lastX={Shot(lastX)} " +
                 $"originX={Shot(originX)} hp={hp0}->{hpAfter} hitCount={_runtime.ProjectileHitCount - hitBase} " +
                 $"lastHit={(hit is { } h0 ? $"{h0.ProjectileId}@id{h0.Id} pX={h0.ProjectileX:0.##} zX={h0.ZombieX:0.##}" : "none")} " +
                 $"cues=[{string.Join(",", cues)}] trailsActive={_runtime.ActiveProjectileTrailCount} trailCrossFades={_runtime.ProjectileTrailCrossFades}");

        Check("real runtime P_14 shot object is StraightSporeProjectile (not PuffProjectile / PeaProjectile) with id SCAREDY_PUFF",
            firstSpore is StraightSporeProjectile && firstSpore is not PuffProjectile && firstSpore is not PeaProjectile &&
            firstSpore.ProjectileId == "SCAREDY_PUFF",
            firstSpore is null ? "no projectile" : $"class={firstSpore.GetType().Name} id={firstSpore.ProjectileId}");
        Check("SCAREDY_PUFF data: Motion Straight, Family Spore, maxAgeTicks 0, maxX 800, RangeFlags Ground, 20dmg/3.33, puff1+trail",
            firstSpore is not null && firstSpore.Motion == ProjectileMotionKind.Straight &&
            firstSpore.Definition.Motion == ProjectileMotionKind.Straight && firstSpore.Definition.Family == ProjectileFamily.Spore &&
            firstSpore.MaxAgeTicks == 0 && Near(firstSpore.Definition.MaxX, 800f) &&
            firstSpore.RangeFlags == DamageRangeFlags.Ground && firstSpore.Damage == 20 && firstSpore.ChillTicks == 0 &&
            Near(firstSpore.VelocityX, 3.33f, 0.001f) &&
            firstSpore.Definition.Image == "particles/PuffShroom_puff1.png" &&
            firstSpore.Definition.TrailParticle == "puff_shroom_trail",
            firstSpore is null ? "" : $"motion={firstSpore.Motion} family={firstSpore.Definition.Family} maxAge={firstSpore.MaxAgeTicks} " +
                                      $"maxX={Shot(firstSpore.Definition.MaxX)} flags={firstSpore.RangeFlags} image={firstSpore.Definition.Image}");
        Check("SCAREDY_PUFF body policy: PuffSplat, no ground shadow, no pea left-extend, no torchwood, plain 40x40 rect",
            firstSpore is not null && firstSpore.SplatKind == ProjectileSplatKind.Puff && !firstSpore.HasGroundShadow &&
            firstSpore.CollisionLeftExtend == 0 && !firstSpore.CanConvertAtTorchwood &&
            !firstSpore.TryGroundShadowAnchor(TerrainKind.Night, out _),
            firstSpore is null ? "" : $"splat={firstSpore.SplatKind} shadow={firstSpore.HasGroundShadow} extend={firstSpore.CollisionLeftExtend} torchwood={firstSpore.CanConvertAtTorchwood}");
        Check("release geometry: origin ~mX+29, y=mY+21, row3, age1 after same-tick motion, velocity 3.33",
            firstSpore is not null && Near(originX, px + 29f, 0.02f) && Near(firstSpore.Y, py + 21f) && firstSpore.Row == 3 &&
            firstAge == 1 && firstSpore.VelocityX > 3.32f && firstSpore.VelocityX < 3.34f,
            firstSpore is null ? "" : $"originX={Shot(originX)} expect={Shot(px + 29f)} y={Shot(firstSpore.Y)} expect={Shot(py + 21f)} " +
                                      $"age={firstAge} vx={Shot(firstSpore.VelocityX)} row={firstSpore.Row}");
        Check("Scaredy shot attaches real puff_shroom_trail at (proj.X+13, proj.Y+13) on the release tick", trailAtShotOk, trailAtShotDetail);
        Check("Scaredy shot spawns real puff_shroom_muzzle ParticleEffectNode at (mX+56,mY+34) z45, 6..8 particles", muzzleOk, muzzleDetail);
        Check("window layers: live projectile layer + puff_shroom_trail layer both drew at age30", age30LayerOk, age30LayerDetail);

        Check("Scaredy spore outlived Puff's age-75 cut-off: last observed alive age > 75 (age75 screenshot captured)",
            lastAge > 75 && hitAge == lastAge + 1 && age75Captured,
            $"lastAgeSeen={lastAge} hitAge={hitAge} age75Captured={age75Captured} x={Shot(lastX)}");
        var expectedHitAge = firstSpore is null ? -1 : (int)MathF.Ceiling((targetX + 36f - 40f - originX) / firstSpore.VelocityX - 1e-4f);
        var prevX = originX + (hitAge - 1) * 3.33f;
        var hitX = originX + hitAge * 3.33f;
        Check("independent contact math at gap400: first overlap at age " + expectedHitAge + " (prev tick short, hit tick reaches zX+36), plain 40 rect",
            hitAge == expectedHitAge && hitX + 40f >= targetX + 36f && prevX + 40f < targetX + 36f &&
            hit is { } h1 && Near(h1.ProjectileX, hitX, 0.1f),
            $"expectedHitAge={expectedHitAge} hitAge={hitAge} hitX={Shot(hitX)} prevRight={Shot(prevX + 40f)} bodyLeft={Shot(targetX + 36f)} " +
            $"recordedX={hit?.ProjectileX ?? -1:0.##}");
        Check("real runtime hit: Z_01 HP 270->250 (-20), ProjectileHitCount+1, LastProjectileHit id SCAREDY_PUFF",
            hit is { } h2 && h2.Id == firstId && h2.ProjectileId == "SCAREDY_PUFF" && hpAfter == hp0 - 20 &&
            _runtime.ProjectileHitCount == hitBase + 1 && hitTick > shotTick && _runtime.Projectiles.All(p => p.Id != firstId),
            $"hp={hp0}->{hpAfter} hits={_runtime.ProjectileHitCount - hitBase} lastHit={hit?.ProjectileId}@id{hit?.Id} hitTick={hitTick} shotTick={shotTick} " +
            $"remainingSameId={_runtime.Projectiles.Count(p => p.Id == firstId)}");
        Check("real audio: fire cues shoot,puff then impact cue hit (FOLEY_THROW -> FOLEY_PUFF -> FOLEY_SPLAT)",
            cues.SequenceEqual(new[] { "shoot", "puff", "hit" }),
            $"cues=[{string.Join(",", cues)}]");
        var splatItems = _runtime.ProjectileParticles.RenderItems;
        Check("real impact particles: active PuffSplat pool after hit, RenderItems all PuffShroomPuff2 sprites (not pea)",
            _runtime.ProjectileParticles.ActiveEffects > 0 && splatItems.Count > 0 &&
            splatItems.All(s => s.Texture.Contains("PuffShroomPuff2", StringComparison.OrdinalIgnoreCase)),
            $"activeEffects={_runtime.ProjectileParticles.ActiveEffects} renderItems={splatItems.Count} " +
            $"textures=[{string.Join(",", splatItems.Select(s => s.Texture).Distinct())}]");
        Check("hit triggers trail FadeOut cross-fade (Projectile::Die PUFF branch) and zombie still alive at 250 HP",
            _runtime.ProjectileTrailCrossFades >= 1 && zState.IsAlive && hpAfter == 250,
            $"crossFades={_runtime.ProjectileTrailCrossFades} activeTrails={_runtime.ActiveProjectileTrailCount} alive={zState.IsAlive} hp={hpAfter}");
        await CaptureAsync("03_scaredy_hit_z01.png", "Scaredy straight spore hits far Z_01: HP 250 + PuffSplat particles");

        // Remove the test zombie; P_14 may finish its animation but has no target in row3 anymore.
        _combat.ApplyDamageToActor(zSnap.Handle, 100000, DamageKind.Shovel);
        for (var i = 0; i < 3; i++)
        {
            _runtime.Step();
            zState.X = targetX;
            zState.Speed = 0f;
        }
        Check("Scaredy target removed after hit", !zState.IsAlive);

        // ============================================================ PUFF-SHROOM REGRESSION
        var puffSlot = SlotOf(_runtime, "PUFF_SHROOM");
        Check("TryPlant PUFF_SHROOM at col1 row0 (real TryPlant)", puffSlot >= 0 && _runtime.TryPlant(puffSlot, 1, 0));
        var puffSnap = _combat.SnapshotActors().FirstOrDefault(s => s.IsPlant && s.ActorId == "P_09" && s.IsAlive && s.Row == 0);
        Check("P_09 live snapshot present", puffSnap.Handle > 0, $"handle={puffSnap.Handle} x={puffSnap.X} y={puffSnap.Y}");
        var puffState = _bridge.TryGetActorState(puffSnap.Handle)!;
        var upx = puffState.X;
        var upy = puffState.Y;
        Check("P_09 still uses projectile PUFF (MOTION_PUFF short-range spore)", puffState.Definition.Projectile == "PUFF",
            $"px={Shot(upx)} py={Shot(upy)} projectile={puffState.Definition.Projectile}");
        var pBoundaryX = upx + 254f; // inclusive right edge of Puff's 230-wide attack rect (zX+36 == mX+290)
        Check("SpawnZombieAtForTest Z_01 at Puff inclusive boundary mX+254 row0", _runtime.SpawnZombieAtForTest("Z_01", pBoundaryX, 0));
        var pzSnap = _combat.SnapshotActors().Where(s => s.IsZombie && s.IsAlive && s.Row == 0 && s.ActorId == "Z_01")
            .OrderByDescending(s => s.Handle).FirstOrDefault();
        var pzState = _bridge.TryGetActorState(pzSnap.Handle)!;
        pzState.Speed = 0f;
        pzState.X = pBoundaryX;
        var pzHp0 = pzState.Health;

        BattleProjectile? firstPuff = null;
        var puffFirstId = -1;
        var puffMaxAgeSeen = 0;
        var puffGoneTick = -1;
        var puffHpAfter = 0;
        var puffStartTick = -1;
        for (var t = 1; t <= 800; t++)
        {
            _runtime.Step();
            pzState.X = firstPuff is null ? pBoundaryX : upx + 520f;
            pzState.Speed = 0f;
            if (firstPuff is null)
            {
                firstPuff = _runtime.Projectiles.FirstOrDefault(p => p.ProjectileId == "PUFF");
                if (firstPuff is not null)
                {
                    puffFirstId = firstPuff.Id;
                    puffStartTick = _runtime.BattleTick;
                    GD.Print($"SCAREDYR61 PUFF first id={puffFirstId} class={firstPuff.GetType().Name} motion={firstPuff.Motion} " +
                             $"x={Shot(firstPuff.X)} y={Shot(firstPuff.Y)} age={firstPuff.AgeTicks} maxAge={firstPuff.MaxAgeTicks}");
                    pzState.X = upx + 520f; // move target out of reach so the spore cannot hit
                    pzState.Speed = 0f;
                }
            }
            if (firstPuff is not null)
            {
                var live = _runtime.Projectiles.FirstOrDefault(p => p.Id == puffFirstId);
                if (live is null)
                {
                    puffGoneTick = _runtime.BattleTick;
                    break;
                }
                puffMaxAgeSeen = Math.Max(puffMaxAgeSeen, live.AgeTicks);
            }
        }
        puffHpAfter = pzState.Health;
        GD.Print($"SCAREDYR61 PUFF result startTick={puffStartTick} goneTick={puffGoneTick} maxAgeSeen={puffMaxAgeSeen} hp={pzHp0}->{puffHpAfter} " +
                 $"lastHit={_runtime.LastProjectileHit?.ProjectileId ?? "none"} class={firstPuff?.GetType().Name} motion={firstPuff?.Motion}");
        Check("Puff-shroom still fires PuffProjectile with id PUFF, Motion=Puff, maxAgeTicks=75, RangeFlags Ground|Dog",
            firstPuff is PuffProjectile && firstPuff.ProjectileId == "PUFF" &&
            firstPuff.Motion == ProjectileMotionKind.Puff && firstPuff.Definition.Motion == ProjectileMotionKind.Puff &&
            firstPuff.MaxAgeTicks == 75 && firstPuff.RangeFlags == (DamageRangeFlags.Ground | DamageRangeFlags.Dog),
            firstPuff is null ? "no projectile" : $"class={firstPuff.GetType().Name} id={firstPuff.ProjectileId} motion={firstPuff.Motion} " +
                                                  $"maxAge={firstPuff.MaxAgeTicks} flags={firstPuff.RangeFlags}");
        Check("Puff spore STILL disappears at age75 before collision: last alive age seen=74, removed, Z_01 HP unchanged, no PUFF hit",
            puffMaxAgeSeen == 74 && puffGoneTick > puffStartTick && puffHpAfter == pzHp0 &&
            _runtime.LastProjectileHit is not { ProjectileId: "PUFF" } &&
            !_runtime.Projectiles.Any(p => p.ProjectileId == "PUFF"),
            $"maxAgeSeen={puffMaxAgeSeen} goneTick={puffGoneTick} startTick={puffStartTick} hp={pzHp0}->{puffHpAfter} " +
            $"lastHit={_runtime.LastProjectileHit?.ProjectileId ?? "none"} remainingPUFF={_runtime.Projectiles.Count(p => p.ProjectileId == "PUFF")}");

        GD.Print($"SCAREDYR61 END tick={_runtime.Tick} battleTick={_runtime.BattleTick} phase={_runtime.Phase}");
    }
}
