using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Combat;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Dev;

/// <summary>
/// r56 F-06 verification, r60 geometry expectations (real LevelAssets/ActorCatalog/Actor.Spawn + real LevelScene 2-7):
///  * authentic deployed plantshadow.png (919 B) / plantshadow2.png (710 B) are distinct 86x36
///    cells; every one of the 15 Plant::DrawShadow actors binds day vs night by host.IsNight,
///    keeping the same center-scaled top-left and effective scale;
///  * Puff .5, Fume 1.3, Sun small .5 -> growing .5+.5*body.SourceAnimTime -> big 1, driven by
///    the real PlantActor ticks in a real night battle; generic first-eight day shadows stay
///    at their original source-parameter/scale and still use plantshadow.png. r60: the
///    parameter is relative to original mY=rowY and PvzpDrawImageCelCenterScaledF fixes
///    the cel centre at parameter+(43,18) (top-left=param+(43,18)*(1-scale)); r41/r56
///    expectations that treated the parameter as top-left were wrong;
///  * night GroundShadowLayer selects plantshadow2 for zombies; a real Z_01 is spawned for
///    the final screenshot;
///  * real-window 800x600 captures: controlled all-15 day/night stages, real night battle
///    baseline, Puff+Sun+Fume planted, Sun growing midpoint, Sun big, zombie+ground shadow.
/// Run: Godot ... --headless --path . res://src/Dev/NightShadowR56Probe.tscn -- --out=...
///      Godot ... --path . --resolution 800x600 --fixed-fps 60 --mute res://src/Dev/NightShadowR56Probe.tscn -- --out=...
/// </summary>
public partial class NightShadowR56Probe : Node
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static readonly FieldInfo ActorsField =
        typeof(ActorSceneBridge).GetField("_actors", Flags) ?? throw new InvalidOperationException("_actors missing");
    private static readonly FieldInfo SunsField =
        typeof(LevelRuntime).GetField("_suns", Flags) ?? throw new InvalidOperationException("_suns missing");
    private const string DaySha = "1c574d7145a9cc64fd322efde3349e824ff83abb36d02db852aede60cbb404fd";
    private const string NightSha = "4d29a97bbee4272058c639ae3647d93cba8c3dce636eeb26ff41e149bfbec353";
    private readonly List<string> _metrics = new();
    private string _outDir = "work/night-shadow-r56";
    private int _checks;
    private int _failures;
    private ReanimAssetLibrary _library = null!;
    private Texture2D _dayTexture = null!;
    private Texture2D _nightTexture = null!;
    private int _nextHandle = 96000;

    public override void _Ready()
    {
        foreach (var raw in OS.GetCmdlineUserArgs())
            if (raw.StartsWith("--out=", StringComparison.Ordinal))
                _outDir = raw["--out=".Length..];
        Directory.CreateDirectory(AbsolutePath(_outDir));
        GD.Print($"NIGHTSHADOWR56 READY out={AbsolutePath(_outDir)} display={DisplayServer.GetName()}");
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
        var line = $"NIGHTSHADOWR56 {(condition ? "PASS" : "FAIL")} {name}" + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!condition) GD.PrintErr(line);
        _metrics.Add(line);
    }

    private static bool Near(float a, float b, float eps = 0.001f) => MathF.Abs(a - b) <= eps;
    private static bool Near(Vector2 a, Vector2 b, float eps = 0.001f) => Near(a.X, b.X, eps) && Near(a.Y, b.Y, eps);
    private static string V(Vector2 v) => $"({v.X:0.###},{v.Y:0.###})";
    private static Vector2 EffectiveTopLeft(ActorSprite sprite, ActorShadow shadow) =>
        sprite.Position + new Vector2(sprite.Scale.X * shadow.Position.X, sprite.Scale.Y * shadow.Position.Y);
    private static Vector2 EffectiveScale(ActorSprite sprite, ActorShadow shadow) =>
        new(sprite.Scale.X * shadow.ShadowScale.X, sprite.Scale.Y * shadow.ShadowScale.Y);

    private static T? Field<T>(object target, string name) where T : class =>
        target.GetType().GetField(name, Flags)?.GetValue(target) as T;

    private static void SetField(object target, string name, object? value)
    {
        var field = target.GetType().GetField(name, Flags) ?? throw new InvalidOperationException($"field {name} missing");
        field.SetValue(target, value);
    }

    private static Actor? ActorNodeFor(ActorSceneBridge bridge, long handle) =>
        ActorsField.GetValue(bridge) is IDictionary dict && dict[handle] is Actor actor ? actor : null;

    private static void ClearSuns(LevelRuntime runtime)
    {
        if (SunsField.GetValue(runtime) is IList suns)
            suns.Clear();
    }

    private static int SlotOf(LevelRuntime runtime, string seedId)
    {
        for (var i = 0; i < runtime.BattleCards.Count; i++)
        {
            if (string.Equals(runtime.BattleCards[i].SeedId, seedId, StringComparison.OrdinalIgnoreCase))
                return i;
        }
        return -1;
    }

    private static bool SamePixels(Texture2D? a, Texture2D? b)
    {
        if (a is null || b is null || a.GetWidth() != b.GetWidth() || a.GetHeight() != b.GetHeight())
            return false;
        return a.GetImage().GetData().SequenceEqual(b.GetImage().GetData());
    }

    private static (Vector2 Min, Vector2 Max, long AlphaSum) AlphaStats(Texture2D texture)
    {
        var image = texture.GetImage();
        var min = new Vector2(texture.GetWidth(), texture.GetHeight());
        var max = new Vector2(-1, -1);
        long sum = 0;
        for (var y = 0; y < texture.GetHeight(); y++)
        {
            for (var x = 0; x < texture.GetWidth(); x++)
            {
                var alpha = image.GetPixel(x, y).A8;
                sum += alpha;
                if (alpha == 0) continue;
                min = new Vector2(MathF.Min(min.X, x), MathF.Min(min.Y, y));
                max = new Vector2(MathF.Max(max.X, x), MathF.Max(max.Y, y));
            }
        }
        return (min, max, sum);
    }

    private static string Sha256(string path) =>
        Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();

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
        Check("window capture " + fileName, error == Error.Ok && image.GetWidth() == 800 && image.GetHeight() == 600,
            $"label={label} err={error} size={image.GetWidth()}x{image.GetHeight()} path={path}");
        GD.Print($"NIGHTSHADOWR56 SHOT {fileName} err={error} size={image.GetWidth()}x{image.GetHeight()} label={label}");
        return image;
    }

    private async Task RunAsync()
    {
        try
        {
            Engine.TimeScale = 0.0;
            GetTree().Paused = false;
            VerifyAssets();
            CheckActorBindings();
            if (CanCapture) await CaptureControlledStagesAsync();
            await RunRealLevelSceneAsync();
        }
        catch (Exception ex)
        {
            _failures++;
            GD.PrintErr("NIGHTSHADOWR56 EXCEPTION " + ex);
        }
        GD.Print($"NIGHTSHADOWR56 SUMMARY checks={_checks} pass={_checks - _failures} fail={_failures}");
        GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
    }

    private void VerifyAssets()
    {
        var assets = new LevelAssets();
        _library = assets.ReanimLibrary ?? throw new InvalidOperationException("ReanimLibrary missing");
        var imageRoot = Path.GetFullPath(Path.Combine(_library.RootPath, "..", "images"));
        var dayPath = Path.Combine(imageRoot, "plantshadow.png");
        var nightPath = Path.Combine(imageRoot, "plantshadow2.png");
        Check("authentic day/night original PNGs deployed beside runtime reanim root",
            File.Exists(dayPath) && File.Exists(nightPath), $"root={imageRoot}");
        if (!File.Exists(dayPath) || !File.Exists(nightPath))
            throw new FileNotFoundException("plantshadow.png or plantshadow2.png missing", imageRoot);
        var dayBytes = File.ReadAllBytes(dayPath);
        var nightBytes = File.ReadAllBytes(nightPath);
        var daySha = Sha256(dayPath);
        var nightSha = Sha256(nightPath);
        Check("day cel is original 919B plantshadow.png SHA-256", dayBytes.Length == 919 && daySha == DaySha, $"len={dayBytes.Length} sha={daySha}");
        Check("night cel is original 710B plantshadow2.png SHA-256", nightBytes.Length == 710 && nightSha == NightSha, $"len={nightBytes.Length} sha={nightSha}");
        _dayTexture = ActorShadow.LoadTexture(_library.RootPath, "plantshadow.png")
                      ?? throw new InvalidOperationException("ActorShadow could not load plantshadow.png");
        _nightTexture = ActorShadow.LoadTexture(_library.RootPath, "plantshadow2.png")
                        ?? throw new InvalidOperationException("ActorShadow could not load plantshadow2.png");
        var dayStats = AlphaStats(_dayTexture);
        var nightStats = AlphaStats(_nightTexture);
        Check("both shadow cels are 86x36; distinct baked elliptical alpha supports",
            _dayTexture.GetWidth() == 86 && _dayTexture.GetHeight() == 36 &&
            _nightTexture.GetWidth() == 86 && _nightTexture.GetHeight() == 36 &&
            Near(dayStats.Min, new Vector2(12, 4)) && Near(dayStats.Max, new Vector2(75, 31)) &&
            Near(nightStats.Min, new Vector2(14, 5)) && Near(nightStats.Max, new Vector2(73, 32)) &&
            dayStats.AlphaSum == 143300 && nightStats.AlphaSum == 64532 && !SamePixels(_dayTexture, _nightTexture),
            $"day alpha {V(dayStats.Min)}..{V(dayStats.Max)} sum={dayStats.AlphaSum}; night alpha {V(nightStats.Min)}..{V(nightStats.Max)} sum={nightStats.AlphaSum}");
        var shadowRule = new GroundShadowLayer { PlantShadow = _dayTexture, NightPlantShadow = _nightTexture };
        Check("GroundShadowLayer selects day by default and night for StageIsNight",
            ReferenceEquals(shadowRule.ActiveZombieShadow, _dayTexture) &&
            (shadowRule.StageIsNight = true) && ReferenceEquals(shadowRule.ActiveZombieShadow, _nightTexture));
        shadowRule.Free();
        GD.Print($"NIGHTSHADOWR56 ASSET daySize=86x36 dayAlphaSum={dayStats.AlphaSum} nightSize=86x36 nightAlphaSum={nightStats.AlphaSum} stageSet=Night,Fog");
    }

    // r60: source Plant::DrawShadow parameter relative to original mY=rowY, including
    // PlantDrawHeightOffset (Puff +5; Scaredy -14; others 0 in these six entries).
    private static Vector2 SourceParameter(string legacyId) => legacyId switch
    {
        "CHOMPER" => new Vector2(-21, 57),
        "SUN_SHROOM" => new Vector2(-3, 42),
        "PUFF_SHROOM" => new Vector2(-3, 47),
        "FUME_SHROOM" => new Vector2(-3, 47),
        "SCAREDY_SHROOM" => new Vector2(-9, 41),
        _ => new Vector2(-3, 51),
    };

    // Independent source oracle PvzpDrawImageCelCenterScaledF: 86x36 cel centre c=(43,18)
    // stays fixed at parameter+c for every scale; drawn top-left = parameter+c*(1-scale).
    private static Vector2 ExpectedTopLeft(Vector2 parameter, Vector2 scale) =>
        new(parameter.X + 43f * (1f - scale.X), parameter.Y + 18f * (1f - scale.Y));

    private Actor SpawnCheckActor(ActorDefinition definition, ActorCatalog catalog, bool stageIsNight, Node parent)
    {
        var host = new NullActorHost { IsNight = stageIsNight };
        var actor = Actor.Spawn(ActorId.Parse(definition.Id), catalog, _library, 320f, 80f, 1,
            aiEnabled: false, isPreview: false, host: host, handle: _nextHandle++, parent: parent);
        actor.SetProcess(false);
        actor.SetAnimationsFrozen(true);
        actor.SyncVisualFrame();
        return actor;
    }

    private void CheckActorBindings()
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var layer = new Node2D { Name = "R56HiddenCheckLayer", Visible = false };
        AddChild(layer);
        Check("StageIsNight model: Night/Fog true, Day/Pool/Roof false",
            BoardGeometry.StageIsNight(TerrainKind.Night) && BoardGeometry.StageIsNight(TerrainKind.Fog) &&
            !BoardGeometry.StageIsNight(TerrainKind.Day) && !BoardGeometry.StageIsNight(TerrainKind.Pool) &&
            !BoardGeometry.StageIsNight(TerrainKind.Roof));
        var shadowed = catalog.Plants.Where(p => p.Shadow is not null).ToList();
        Check("catalog exposes 15 Plant::DrawShadow actors (GRAVE_BUSTER stays shadowless)",
            shadowed.Count == 15 && catalog.Plants.Any(p => p.LegacyId == "GRAVE_BUSTER" && p.Shadow is null),
            $"shadowed={shadowed.Count}");
        var preservedDayIds = new HashSet<string> { "P_01", "P_02", "P_03", "P_04", "P_05", "P_06", "P_07", "P_08" };
        var dayPreserved = 0;
        var boundPairs = 0;
        foreach (var definition in shadowed)
        {
            var spec = definition.Shadow!;
            var dayActor = SpawnCheckActor(definition, catalog, stageIsNight: false, layer);
            var nightActor = SpawnCheckActor(definition, catalog, stageIsNight: true, layer);
            var daySprite = dayActor.Sprite!;
            var nightSprite = nightActor.Sprite!;
            var dayShadow = daySprite.GetNodeOrNull<ActorShadow>("Shadow");
            var nightShadow = nightSprite.GetNodeOrNull<ActorShadow>("Shadow");
            var id = definition.LegacyId;
            var dayBody = daySprite.Body;
            var nightBody = nightSprite.Body;
            if (dayShadow is null || nightShadow is null || dayBody is null || nightBody is null)
            {
                Check($"{id} day+night ActorShadow/Body exist", false);
                continue;
            }
            var expectedDayFactor = spec.ScaleFactorFor(dayActor.State.State, dayBody.SourceAnimTime);
            var expectedNightFactor = spec.ScaleFactorFor(nightActor.State.State, nightBody.SourceAnimTime);
            var expectedDayScale = new Vector2(spec.ScaleX, spec.ScaleY) * expectedDayFactor;
            var expectedNightScale = new Vector2(spec.ScaleX, spec.ScaleY) * expectedNightFactor;
            var sourceParameter = SourceParameter(id);
            var expectedDayTopLeft = ExpectedTopLeft(sourceParameter, expectedDayScale);
            var expectedNightTopLeft = ExpectedTopLeft(sourceParameter, expectedNightScale);
            var dayOrigin = EffectiveTopLeft(daySprite, dayShadow);
            var nightOrigin = EffectiveTopLeft(nightSprite, nightShadow);
            var dayScale = EffectiveScale(daySprite, dayShadow);
            var nightScale = EffectiveScale(nightSprite, nightShadow);
            var dayOk = dayShadow.Visible && !daySprite.UsesNightShadow && SamePixels(dayShadow.Texture, _dayTexture) &&
                        Near(dayOrigin, expectedDayTopLeft) && Near(dayScale, expectedDayScale);
            var nightOk = nightShadow.Visible && nightSprite.UsesNightShadow && SamePixels(nightShadow.Texture, _nightTexture) &&
                          !SamePixels(nightShadow.Texture, _dayTexture) && Near(nightOrigin, expectedNightTopLeft) &&
                          Near(nightScale, expectedNightScale);
            var orderOk = nightShadow.GetIndex() < nightBody.GetIndex() && nightShadow.ZIndex == spec.ZIndex && spec.ZIndex == 0;
            Check($"{id} day=plantshadow.png night=plantshadow2.png, centre-scaled top-left {V(expectedDayTopLeft)} (param {V(sourceParameter)}) and scale {V(expectedDayScale)} unchanged by StageIsNight",
                dayOk && nightOk && orderOk && Near(dayOrigin, nightOrigin) && Near(dayScale, nightScale),
                $"day(texDay={SamePixels(dayShadow.Texture, _dayTexture)} origin={V(dayOrigin)} scale={V(dayScale)} stage x{daySprite.ShadowStageFactor:0.###}) " +
                $"night(uses={nightSprite.UsesNightShadow} texNight={SamePixels(nightShadow.Texture, _nightTexture)} origin={V(nightOrigin)} scale={V(nightScale)} stage x{nightSprite.ShadowStageFactor:0.###}) " +
                $"specBase=({spec.ScaleX},{spec.ScaleY}) expectedFactor={expectedDayFactor:0.###} z={nightShadow.ZIndex} beforeBody={nightShadow.GetIndex()}<{nightBody.GetIndex()}");
            if (dayOk && nightOk) boundPairs++;
            if (preservedDayIds.Contains(definition.Id))
            {
                var preserved = dayOk && Near(dayScale, Vector2.One) && Near(dayOrigin, expectedDayTopLeft);
                if (preserved) dayPreserved++;
            }
            GD.Print($"NIGHTSHADOWR56 PAIR id={definition.Id} {id} param={V(sourceParameter)} dayOrigin={V(dayOrigin)} expectedDayTopLeft={V(expectedDayTopLeft)} dayScale={V(dayScale)} nightOrigin={V(nightOrigin)} nightScale={V(nightScale)} png=plantshadow2.png");
        }
        Check("all 15 plant actors bound in both stages with identical geometry", boundPairs == 15, $"boundPairs={boundPairs}");
        Check("Day 1-10 existing eight plants keep plantshadow.png with their source DrawShadow parameters and effective scale 1",
            dayPreserved == 8, $"preservedDay={dayPreserved}/8 ids=[PEASHOOTER,SUNFLOWER,CHERRY_BOMB,WALL_NUT,POTATO_MINE,SNOW_PEA,CHOMPER,REPEATER]");
        var puffDef = shadowed.Single(p => p.LegacyId == "PUFF_SHROOM");
        var fumeDef = shadowed.Single(p => p.LegacyId == "FUME_SHROOM");
        var puffNight = SpawnCheckActor(puffDef, catalog, true, layer);
        var fumeNight = SpawnCheckActor(fumeDef, catalog, true, layer);
        var puffShadow = puffNight.Sprite!.GetNode<ActorShadow>("Shadow");
        var fumeShadow = fumeNight.Sprite!.GetNode<ActorShadow>("Shadow");
        Check("Puff-shroom real ActorShadow: plantshadow2, param (-3,47) scale .5 -> centre-scaled top-left (18.5,56), centre (40,65)",
            puffShadow.Visible && SamePixels(puffShadow.Texture, _nightTexture) &&
            Near(EffectiveTopLeft(puffNight.Sprite, puffShadow), new Vector2(18.5f, 56f)) &&
            Near(EffectiveScale(puffNight.Sprite, puffShadow), new Vector2(0.5f, 0.5f)),
            $"origin={V(EffectiveTopLeft(puffNight.Sprite, puffShadow))} scale={V(EffectiveScale(puffNight.Sprite, puffShadow))} shadowNull=False");
        Check("Fume-shroom real ActorShadow: plantshadow2, param (-3,47) scale 1.3 -> centre-scaled top-left (-15.9,41.6), centre (40,65)",
            fumeShadow.Visible && SamePixels(fumeShadow.Texture, _nightTexture) &&
            Near(EffectiveTopLeft(fumeNight.Sprite, fumeShadow), new Vector2(-15.9f, 41.6f)) &&
            Near(EffectiveScale(fumeNight.Sprite, fumeShadow), new Vector2(1.3f, 1.3f)),
            $"origin={V(EffectiveTopLeft(fumeNight.Sprite, fumeShadow))} scale={V(EffectiveScale(fumeNight.Sprite, fumeShadow))}");
        GD.Print("NIGHTSHADOWR56 DAY8 preserved=true dayTexture=plantshadow.png paramTable=(-3,51)|Chomper(-21,57)|MineBodyInverseComp=true scale=1");
        layer.QueueFree();
    }

    private static readonly (string Id, float X, float Y)[] StageSlots =
    {
        ("PEASHOOTER", 90, 145), ("SUNFLOWER", 240, 145), ("CHERRY_BOMB", 390, 145), ("WALL_NUT", 540, 145), ("POTATO_MINE", 690, 145),
        ("SNOW_PEA", 90, 310), ("CHOMPER", 240, 310), ("REPEATER", 390, 310), ("PUFF_SHROOM", 540, 310), ("SUN_SHROOM", 690, 310),
        ("FUME_SHROOM", 90, 475), ("HYPNO_SHROOM", 240, 475), ("SCAREDY_SHROOM", 390, 475), ("ICE_SHROOM", 540, 475), ("DOOM_SHROOM", 690, 475),
    };

    private Node2D BuildStage(ActorCatalog catalog, bool night)
    {
        var stage = new Node2D { Name = night ? "NightStage" : "DayStage" };
        stage.AddChild(new ColorRect
        {
            Color = new Color(0.62f, 0.78f, 0.46f), Position = Vector2.Zero, Size = new Vector2(800f, 600f), ZIndex = -100,
        });
        AddLabel(stage, night
                ? "r56 controlled NIGHT stage  (StageIsNight=true)  ->  IMAGE_PLANTSHADOW2 / plantshadow2.png"
                : "r56 controlled DAY stage  (StageIsNight=false)  ->  IMAGE_PLANTSHADOW / plantshadow.png",
            new Vector2(18f, 14f), 16);
        AddLabel(stage, "r60 centre-fixed: Puff .5 param(-3,47) TL(18.5,56) | Fume 1.3 param(-3,47) TL(-15.9,41.6) | Sun .5 param(-3,42) TL(18.5,51)",
            new Vector2(18f, 40f), 13);
        foreach (var (id, x, y) in StageSlots)
        {
            var definition = catalog.Plants.Single(p => p.LegacyId == id);
            var host = new NullActorHost { IsNight = night };
            var actor = Actor.Spawn(ActorId.Parse(definition.Id), catalog, _library, x, y, 1,
                aiEnabled: false, isPreview: false, host: host, handle: _nextHandle++, parent: stage);
            actor.SetProcess(false);
            actor.SetAnimationsFrozen(true);
            actor.SyncVisualFrame();
            AddLabel(stage, id, new Vector2(x - 52f, y + 77f), 11);
        }
        return stage;
    }

    private static Label AddLabel(Node parent, string text, Vector2 position, int fontSize)
    {
        var label = new Label
        {
            Text = text,
            Position = position,
            Modulate = new Color(0.05f, 0.11f, 0.05f),
            ZIndex = 90,
        };
        label.AddThemeFontSizeOverride("font_size", fontSize);
        parent.AddChild(label);
        return label;
    }

    private async Task CaptureControlledStagesAsync()
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var dayStage = BuildStage(catalog, night: false);
        AddChild(dayStage);
        await NextFrames(2);
        var dayImage = await CaptureAsync("01_controlled_day_all15.png", "StageIsNight=false, all 15 Plant::DrawShadow actors");
        dayStage.QueueFree();
        await NextFrames(2);

        var nightStage = BuildStage(catalog, night: true);
        AddChild(nightStage);
        await NextFrames(2);
        var nightImage = await CaptureAsync("02_controlled_night_all15.png", "StageIsNight=true, all 15 Plant::DrawShadow actors");
        nightStage.QueueFree();
        await NextFrames(2);
        if (dayImage is not null && nightImage is not null)
        {
            var a = dayImage.GetData();
            var b = nightImage.GetData();
            var diff = 0;
            for (var i = 0; i + 3 < Math.Min(a.Length, b.Length); i += 4)
                if (a[i] != b[i] || a[i + 1] != b[i + 1] || a[i + 2] != b[i + 2] || a[i + 3] != b[i + 3]) diff++;
            Check("controlled day vs night 800x600 frames differ (night cel visibly selected)", diff > 100, $"differingPixels={diff}");
        }
    }

    private string WriteProfile(string fileName)
    {
        var data = GameDataLoader.LoadEmbedded();
        var unlocks = data.Plants.Select(plant => plant.Id).Append("SHOVEL").Distinct().ToList();
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = "NightShadowR56Probe", ["Language"] = "en", ["Level"] = 17,
            ["Unlocks"] = unlocks, ["AdventureFinished"] = false, ["Purchases"] = 0,
        };
        var dir = Path.Combine(AbsolutePath(_outDir), "profiles");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, fileName + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
        return path;
    }

    private async Task RunRealLevelSceneAsync()
    {
        var profile = WriteProfile("night-shadow-r56-2-7");
        OS.SetEnvironment("PVZ_PROFILE_PATH", profile);
        Engine.TimeScale = 0.0;
        GetTree().Paused = false;
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")
                     ?? throw new InvalidOperationException("LevelScene.tscn missing");
        var level = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(level, "2-7");
        AddChild(level);
        await NextFrames(2);
        var runtime = Field<LevelRuntime>(level, "_runtime") ?? throw new InvalidOperationException("LevelRuntime missing");
        var chooserConfirmed = false;
        var guard = 0;
        while (runtime.Phase != LevelPhase.Battle && guard++ < 40000)
        {
            if (runtime.Phase == LevelPhase.Chooser && !chooserConfirmed)
            {
                var pool = runtime.ChooserPoolSeedIds.ToList();
                var picks = new List<string> { "SUN_SHROOM", "FUME_SHROOM", "SCAREDY_SHROOM", "PUFF_SHROOM", "SUNFLOWER", "WALL_NUT" };
                Check("2-7 real chooser offers the six probe cards",
                    picks.All(id => pool.Contains(id, StringComparer.OrdinalIgnoreCase)),
                    $"pool={string.Join(",", pool)}");
                runtime.ConfirmChooser(picks);
                chooserConfirmed = true;
            }
            runtime.Step();
        }
        Check("real LevelScene 2-7 reaches Battle on Night terrain", runtime.Phase == LevelPhase.Battle && runtime.Layout.Terrain == TerrainKind.Night,
            $"phase={runtime.Phase} terrain={runtime.Layout.Terrain} tick={runtime.Tick} battleTick={runtime.BattleTick} guard={guard}");
        if (runtime.Phase != LevelPhase.Battle) return;
        SetField(runtime, "_waveCountdown", 10_000_000);
        SetField(runtime, "_zombieHealthToNextWave", -1);
        SetField(runtime, "_hugeWaveCountdown", 0);
        SetField(runtime, "_battleSun", 5000);
        var bridge = (ActorSceneBridge)runtime.Bridge;
        var combat = (IActorCombatBridge)runtime.Bridge;
        var ground = level.FindChild("GroundShadowLayer", true, false) as GroundShadowLayer;
        Check("real 2-7 GroundShadowLayer is StageIsNight and actively selects plantshadow2 for zombies",
            ground is not null && ground.StageIsNight && SamePixels(ground.NightPlantShadow, _nightTexture) &&
            SamePixels(ground.ActiveZombieShadow, _nightTexture) && !SamePixels(ground.ActiveZombieShadow, _dayTexture),
            ground is null ? "missing" : $"stageNight={ground.StageIsNight} nightSelected={SamePixels(ground.ActiveZombieShadow, _nightTexture)}");
        await CaptureAsync("03_real_2-7_battle_baseline_night_mowers.png", "real LevelScene 2-7 before planting; mower shadows use plantshadow2");

        var placements = new (string Seed, string ActorId, int Col, int Row)[] { ("PUFF_SHROOM", "P_09", 1, 0), ("SUN_SHROOM", "P_10", 2, 0), ("FUME_SHROOM", "P_11", 1, 1), ("SUNFLOWER", "P_02", 3, 1), ("WALL_NUT", "P_04", 1, 2), ("SCAREDY_SHROOM", "P_14", 3, 2) };
        var handles = new Dictionary<string, int>();
        foreach (var p in placements)
        {
            var slot = SlotOf(runtime, p.Seed);
            var expectedRowY = BoardGeometry.GridToPixelY(0, p.Row, runtime.Layout.Terrain);
            var planted = slot >= 0 && runtime.TryPlant(slot, p.Col, p.Row);
            var request = planted ? bridge.SpawnRequests[^1] : default;
            var snap = combat.SnapshotActors().FirstOrDefault(s => s.IsPlant && s.ActorId == p.ActorId);
            bridge.TryGetActorDefinition(p.ActorId, out var placedDefinition);
            var jitter = placedDefinition.PlantInitializeJitter;
            // r60: original PlantInitialize mPos=(GridToPixelX,GridToPixelY=rowY), then the
            // Puff/Sun switch-tail jitter rolls are added to State. Plants without jitter must
            // land exactly on rowY; jittered ones must sit inside their source jitter window
            // around rowY (never an extra global -3). SpawnRequests stores the final state.
            var dx = request.WorldX - BoardGeometry.GridToPixelX(p.Col);
            var dy = request.WorldY - expectedRowY;
            var rowOk = jitter is null
                ? Near(dx, 0f) && Near(dy, 0f)
                : dx >= jitter.XOffset - 0.001f && dx <= jitter.XOffset + jitter.XRandomRange - 1 + 0.001f &&
                  dy >= jitter.YOffset - 0.001f && dy <= jitter.YOffset + jitter.YRandomRange - 1 + 0.001f;
            Check($"real TryPlant {p.Seed} {p.ActorId} at col={p.Col} row={p.Row}: root mY=original rowY {expectedRowY} (+source Puff/Sun jitter only)",
                planted && snap.Handle > 0 && rowOk && Near(snap.X, request.WorldX) && Near(snap.Y, request.WorldY),
                $"slot={slot} planted={planted} handle={snap.Handle} finalPos=({request.WorldX},{request.WorldY}) expectedRowY={expectedRowY} delta=({dx},{dy}) jitter={(jitter is null ? "none" : $"x[{jitter.XOffset}..{jitter.XOffset + jitter.XRandomRange - 1}] y[{jitter.YOffset}..{jitter.YOffset + jitter.YRandomRange - 1}]")}");
            if (planted && snap.Handle > 0) handles[p.ActorId] = snap.Handle;
        }
        runtime.Step();
        ClearSuns(runtime);
        var nightPlantedOk = 0;
        foreach (var p in placements)
        {
            if (!handles.TryGetValue(p.ActorId, out var handle) || ActorNodeFor(bridge, handle) is not { Sprite: { } sprite })
            {
                Check($"{p.Seed} live actor present with night texture", false);
                continue;
            }
            var sh = sprite.GetNodeOrNull<ActorShadow>("Shadow");
            var ok = sh is { Visible: true } && sprite.UsesNightShadow && SamePixels(sh.Texture, _nightTexture) && !SamePixels(sh.Texture, _dayTexture);
            if (ok) nightPlantedOk++;
            Check($"{p.Seed} live night actor uses plantshadow2.png (not plantshadow.png)", ok,
                $"shadow={(sh is null ? "null" : "present")} usesNight={sprite.UsesNightShadow} texNight={SamePixels(sh?.Texture, _nightTexture)}");
        }
        Check("all six live planted actors (Puff/Sun/Fume/Sunflower/Wallnut/Scaredy) rendered with night cel", nightPlantedOk == 6, $"ok={nightPlantedOk}/6");

        var sunActor = ActorNodeFor(bridge, handles["P_10"]);
        var sunSprite = sunActor?.Sprite ?? throw new InvalidOperationException("Sun-shroom sprite missing");
        var sunSpec = sunActor!.State.Definition.Shadow!;
        var body = sunSprite.Body ?? throw new InvalidOperationException("Sun-shroom body missing");
        var sunState = bridge.TryGetActorState(handles["P_10"]) ?? throw new InvalidOperationException("Sun-shroom state missing");
        Check("live Sun small: anim_idle, plantshadow2, param (-3,42), factor .5 -> centre-scaled top-left (18.5,51), centre (40,60)",
            sunState.State == SunProducerComponent.StateSmall && body.CurrentAnimation?.Name == "anim_idle" &&
            Near(sunSprite.ShadowStageFactor, 0.5f) && Near(EffectiveScale(sunSprite, sunSprite.GetNode<ActorShadow>("Shadow")), new Vector2(0.5f, 0.5f)) &&
            Near(EffectiveTopLeft(sunSprite, sunSprite.GetNode<ActorShadow>("Shadow")), new Vector2(18.5f, 51f)),
            $"state={sunState.State} anim={body.CurrentAnimation?.Name} factor={sunSprite.ShadowStageFactor} scale={V(EffectiveScale(sunSprite, sunSprite.GetNode<ActorShadow>("Shadow")))} origin={V(EffectiveTopLeft(sunSprite, sunSprite.GetNode<ActorShadow>("Shadow")))}");
        await CaptureAsync("04_real_2-7_plants_small_puff_fume_sun.png", "real plants: Puff x.5, Fume x1.3, Sun small x.5, night shadows");

        var puffShadow = ActorNodeFor(bridge, handles["P_09"])!.Sprite!.GetNode<ActorShadow>("Shadow");
        var puffSprite = ActorNodeFor(bridge, handles["P_09"])!.Sprite!;
        Check("live Puff-shroom: ActorShadow param (-3,47), night texture, scale .5 -> top-left (18.5,56), centre (40,65)",
            puffShadow.Visible && Near(EffectiveScale(puffSprite, puffShadow), new Vector2(0.5f, 0.5f)) &&
            Near(EffectiveTopLeft(puffSprite, puffShadow), new Vector2(18.5f, 56f)) && SamePixels(puffShadow.Texture, _nightTexture),
            $"scale={V(EffectiveScale(puffSprite, puffShadow))} origin={V(EffectiveTopLeft(puffSprite, puffShadow))}");
        var fumeShadow = ActorNodeFor(bridge, handles["P_11"])!.Sprite!.GetNode<ActorShadow>("Shadow");
        var fumeSprite = ActorNodeFor(bridge, handles["P_11"])!.Sprite!;
        Check("live Fume-shroom: ActorShadow param (-3,47), night texture, scale 1.3 -> top-left (-15.9,41.6), centre (40,65)",
            fumeShadow.Visible && Near(EffectiveScale(fumeSprite, fumeShadow), new Vector2(1.3f, 1.3f)) &&
            Near(EffectiveTopLeft(fumeSprite, fumeShadow), new Vector2(-15.9f, 41.6f)) && SamePixels(fumeShadow.Texture, _nightTexture),
            $"scale={V(EffectiveScale(fumeSprite, fumeShadow))} origin={V(EffectiveTopLeft(fumeSprite, fumeShadow))}");

        var growTick = -1;
        var bigTick = -1;
        var mismatch = 0;
        var minGrowingFactor = 10f;
        var maxGrowingFactor = -1f;
        var midFactor = -1f;
        var midAnimTime = -1f;
        var midCaptured = false;
        for (var i = 0; i < 12200; i++)
        {
            runtime.Step();
            ClearSuns(runtime);
            var st = bridge.TryGetActorState(handles["P_10"]);
            if (st is null) break;
            var factor = sunSprite.ShadowStageFactor;
            var expected = sunSpec.ScaleFactorFor(st.State, sunSprite.Body?.SourceAnimTime ?? 0f);
            if (!Near(factor, expected, 0.0002f)) mismatch++;
            var eff = EffectiveScale(sunSprite, sunSprite.GetNode<ActorShadow>("Shadow"));
            if (!Near(eff, new Vector2(expected, expected), 0.0002f)) mismatch++;
            // Growing shadow stays centred at source parameter+(43,18): top-left moves as
            // param + (43,18)*(1-factor), never pinned at (-3,45).
            var expectedGrowingTopLeft = new Vector2(-3f + 43f * (1f - expected), 42f + 18f * (1f - expected));
            if (!Near(EffectiveTopLeft(sunSprite, sunSprite.GetNode<ActorShadow>("Shadow")), expectedGrowingTopLeft)) mismatch++;
            if (st.State == SunProducerComponent.StateGrowing)
            {
                if (growTick < 0) growTick = runtime.BattleTick;
                minGrowingFactor = MathF.Min(minGrowingFactor, factor);
                maxGrowingFactor = MathF.Max(maxGrowingFactor, factor);
                if (!midCaptured && (sunSprite.Body?.SourceAnimTime ?? 0f) >= 0.45f)
                {
                    midCaptured = true;
                    midFactor = factor;
                    midAnimTime = sunSprite.Body?.SourceAnimTime ?? -1f;
                    Check("live Sun GROWING midpoint: anim_grow, shadow factor=.5+.5*SourceAnimTime between .5 and 1",
                        body.CurrentAnimation?.Name == "anim_grow" && midFactor > 0.5f && midFactor < 1f && Near(midFactor, expected, 0.0002f),
                        $"anim={body.CurrentAnimation?.Name} sourceAnimTime={midAnimTime:0.#####} factor={midFactor:0.#####} effectiveScale={V(EffectiveScale(sunSprite, sunSprite.GetNode<ActorShadow>("Shadow")))}");
                    await CaptureAsync("05_real_2-7_sun_growing_mid.png", "real GROWING mid anim_grow .5+.5*animTime ~.75, plantshadow2");
                }
            }
            else if (st.State == SunProducerComponent.StateBig)
            {
                bigTick = runtime.BattleTick;
                break;
            }
        }
        Check("live Sun reaches GROWING then BIG on tick-driven body", growTick > 0 && bigTick > growTick, $"growTick={growTick} bigTick={bigTick} delta={bigTick - growTick}");
        Check("live Sun shadow factor/effective scale/centre-scaled top-left matched .5 + .5*body.AnimTime at every observed growing tick", mismatch == 0 && midCaptured,
            $"mismatches={mismatch} midCaptured={midCaptured} observedGrowingFactor={minGrowingFactor:0.####}..{maxGrowingFactor:0.####} midpoint={midFactor:0.####}@{midAnimTime:0.####}");
        var bigState = bridge.TryGetActorState(handles["P_10"])!;
        var bigShadow = sunSprite.GetNode<ActorShadow>("Shadow");
        Check("live Sun BIG: anim_bigidle, plantshadow2, shadow factor 1.0, effective scale 1, top-left=source param (-3,42), centre (40,60)",
            bigState.State == SunProducerComponent.StateBig && body.CurrentAnimation?.Name == "anim_bigidle" &&
            Near(sunSprite.ShadowStageFactor, 1f) && Near(EffectiveScale(sunSprite, bigShadow), Vector2.One) &&
            Near(EffectiveTopLeft(sunSprite, bigShadow), new Vector2(-3f, 42f)) && SamePixels(bigShadow.Texture, _nightTexture),
            $"state={bigState.State} anim={body.CurrentAnimation?.Name} factor={sunSprite.ShadowStageFactor} scale={V(EffectiveScale(sunSprite, bigShadow))} origin={V(EffectiveTopLeft(sunSprite, bigShadow))}");
        await CaptureAsync("06_real_2-7_sun_big.png", "real BIG Sun x1.0, Puff x.5, Fume x1.3, all plantshadow2");

        var spawned = runtime.SpawnZombieAtForTest("Z_01", 720f, 4);
        runtime.Step();
        ClearSuns(runtime);
        var zombie = combat.SnapshotActors().FirstOrDefault(s => s.IsZombie);
        var items = ground?.Source?.Invoke() ?? Array.Empty<GroundShadowItem>();
        Check("real night zombie creates a GroundShadowItem and layer still selects plantshadow2",
            spawned && zombie.Handle > 0 && items.Any(item => item.Kind == GroundShadowKind.Zombie) &&
            ground is { StageIsNight: true } && SamePixels(ground.ActiveZombieShadow, _nightTexture),
            $"spawned={spawned} zombieHandle={zombie.Handle} zombieGroundShadows={items.Count(item => item.Kind == GroundShadowKind.Zombie)} activeShadowIsNight={SamePixels(ground?.ActiveZombieShadow, _nightTexture)}");
        await CaptureAsync("07_real_2-7_big_sun_with_night_zombie_ground_shadow.png", "real night Z_01 at right with GroundShadowLayer plantshadow2");
        level.QueueFree();
        await NextFrames(2);
    }
}
