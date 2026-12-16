using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;

namespace PVZGodotZP.Dev;

/// <summary>
/// r41 mine-position / preview-pose probe. Boots the real LevelScene (1-7 fixed seed bank:
/// POTATO_MINE at its data-driven slot) with a temp profile, drives the real _GuiInput card
/// click + pointer, and captures pixel-diff evidence for:
///   cursor ghost (mouse-attached) / grid preview / planted actor.
/// It also records the Node2D transforms of the three so screenshot-mask bboxes can be
/// compared against exact geometry. No shipped level id is branched in runtime code.
/// </summary>
public partial class MinePosR41Probe : Node
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private string _outDir = "work/minepos-r41/out";
    private string _profileDir = "work/minepos-r41/profiles";
    private int _checks;
    private int _failures;
    private readonly List<string> _metrics = new();

    private static T? Field<T>(object target, string name) where T : class =>
        target.GetType().GetField(name, Flags)?.GetValue(target) as T;

    private static object? RawField(object target, string name) =>
        target.GetType().GetField(name, Flags)?.GetValue(target);

    private static void SetField(object target, string name, object? value)
    {
        var field = target.GetType().GetField(name, Flags) ?? throw new InvalidOperationException($"field {name} missing");
        field.SetValue(target, value);
    }

    private static object? Call(object target, string name, params object?[] args)
    {
        var method = target.GetType().GetMethod(name, Flags)
                     ?? throw new InvalidOperationException($"method {name} missing on {target.GetType().Name}");
        return method.Invoke(target, args);
    }

    private static string AbsolutePath(string path) => Path.IsPathRooted(path)
        ? Path.GetFullPath(path)
        : Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), path));

    public override void _Ready()
    {
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--out=", StringComparison.Ordinal)) _outDir = raw["--out=".Length..];
            else if (raw.StartsWith("--profiles=", StringComparison.Ordinal)) _profileDir = raw["--profiles=".Length..];
        }
        Directory.CreateDirectory(AbsolutePath(_outDir));
        Directory.CreateDirectory(AbsolutePath(_profileDir));
        GD.Print($"MINEPOS41 ready out={_outDir}");
        _ = RunAsync();
    }

    private async Task NextFrames(int count = 1)
    {
        for (var i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = $"MINEPOS41 {(ok ? "PASS" : "FAIL")} {name}" + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
        _metrics.Add(line);
    }

    private void Note(string text)
    {
        GD.Print("MINEPOS41 NOTE " + text);
        _metrics.Add("NOTE " + text);
    }

    private static bool Near(float a, float b, float eps = 0.01f) => MathF.Abs(a - b) <= eps;

    private string WriteProfile(string fileName)
    {
        var path = Path.Combine(AbsolutePath(_profileDir), fileName + ".json");
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = "MinePosR41",
            ["Language"] = "zh-Hans",
            ["Level"] = 8,
            ["Unlocks"] = new[] { "POTATO_MINE" },
            ["AdventureFinished"] = false,
        };
        File.WriteAllText(path, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
        return path;
    }

    private async Task<(LevelScene Level, LevelRuntime Runtime)> BootAsync(string levelId)
    {
        var profile = WriteProfile("minepos-" + levelId);
        OS.SetEnvironment("PVZ_PROFILE_PATH", profile);
        Engine.TimeScale = 1.0;
        GetTree().Paused = false;
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")
                     ?? throw new InvalidOperationException("LevelScene.tscn missing");
        var level = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(level, levelId);
        AddChild(level);
        var runtime = Field<LevelRuntime>(level, "_runtime")
                      ?? throw new InvalidOperationException("LevelScene._runtime missing");
        var guard = 0;
        while (runtime.Phase != LevelPhase.Battle && guard++ < 2400)
            await NextFrames(1);
        if (runtime.Phase != LevelPhase.Battle)
            throw new InvalidOperationException($"level {levelId} never reached Battle (phase={runtime.Phase})");
        Engine.TimeScale = 0.0;
        await NextFrames(2);
        GD.Print($"MINEPOS41 BOOT level={levelId} tick={runtime.BattleTick} phase={runtime.Phase} " +
                 $"cards=[{string.Join(",", runtime.BattleCards.Select(c => c.CardId))}]");
        return (level, runtime);
    }

    private async Task CloseAsync(LevelScene level)
    {
        Engine.TimeScale = 1.0;
        GetTree().Paused = false;
        level.QueueFree();
        await NextFrames(2);
    }

    private Image Grab()
    {
        var image = GetViewport().GetTexture().GetImage()
                    ?? throw new InvalidOperationException("viewport image null");
        if (image.GetFormat() != Image.Format.Rgba8)
            image.Convert(Image.Format.Rgba8);
        if (image.GetWidth() != 800 || image.GetHeight() != 600)
            image.Resize(800, 600, Image.Interpolation.Bilinear);
        image.Convert(Image.Format.Rgba8);
        return image;
    }

    private async Task<Image> CaptureAsync(string fileName)
    {
        await NextFrames(2);
        var image = Grab();
        var path = Path.Combine(AbsolutePath(_outDir), fileName);
        var error = image.SavePng(path);
        if (error != Error.Ok)
            throw new InvalidOperationException($"SavePng {error} {path}");
        GD.Print($"MINEPOS41 SHOT {fileName}");
        return image;
    }

    private static byte[] Bytes(Image image)
    {
        if (image.GetFormat() != Image.Format.Rgba8)
            image.Convert(Image.Format.Rgba8);
        return image.GetData();
    }

    private readonly record struct MaskStat(int Count, int MinX, int MinY, int MaxX, int MaxY)
    {
        public int Width => MaxX - MinX + 1;
        public int Height => MaxY - MinY + 1;
        public double Cx => (MinX + MaxX) * 0.5;
        public double Cy => (MinY + MaxY) * 0.5;
        public override string ToString() => $"n={Count} bbox=({MinX},{MinY})-({MaxX},{MaxY}) size={Width}x{Height} center=({Cx:F1},{Cy:F1})";
    }

    /// <summary>Pixels in the lawn rectangle (screen space) whose RGBA differs by more than threshold.</summary>
    private static MaskStat DiffMask(Image a, Image b, int regionLeft, int regionTop, int regionRight, int regionBottom,
        float threshold = 0.03f)
    {
        var ab = Bytes(a);
        var bb = Bytes(b);
        var count = 0;
        var minX = int.MaxValue; var minY = int.MaxValue; var maxX = -1; var maxY = -1;
        for (var y = Math.Max(0, regionTop); y < Math.Min(a.GetHeight(), regionBottom); y++)
        {
            for (var x = Math.Max(0, regionLeft); x < Math.Min(a.GetWidth(), regionRight); x++)
            {
                var i = (y * a.GetWidth() + x) * 4;
                var d = Math.Abs(ab[i] - bb[i]) + Math.Abs(ab[i + 1] - bb[i + 1]) + Math.Abs(ab[i + 2] - bb[i + 2]) + Math.Abs(ab[i + 3] - bb[i + 3]);
                if (d / 255f < threshold) continue;
                count++;
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }
        }
        if (count == 0) return new MaskStat(0, 0, 0, -1, -1);
        return new MaskStat(count, minX, minY, maxX, maxY);
    }

    private async Task RunAsync()
    {
        try
        {
            await RunMinePreviewAsync();
            await RunDataDrivenPoseChecksAsync();
            GD.Print($"MINEPOS41 SUMMARY checks={_checks} failures={_failures}");
            File.WriteAllText(Path.Combine(AbsolutePath(_outDir), "metrics.txt"), string.Join("\n", _metrics) + "\n");
        }
        catch (Exception exception)
        {
            _failures++;
            GD.PrintErr("MINEPOS41 EXCEPTION " + exception);
        }
        GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
    }

    private static Vector2 SpriteEffectiveOrigin(Node2D node)
    {
        // Node2D local transform: the drawn child at local (0,0) is at node.Position when the node has no parent transform.
        return node.GetGlobalTransform().Origin;
    }

    private async Task RunMinePreviewAsync()
    {
        var (level, runtime) = await BootAsync("1-7");
        var slot = -1;
        for (var i = 0; i < runtime.BattleCards.Count; i++)
            if (runtime.BattleCards[i].CardId == "POTATO_MINE") slot = i;
        Check("1-7 fixed seed bank contains POTATO_MINE and card rect is valid",
            slot >= 0,
            $"slot={slot} cards=[{string.Join(",", runtime.BattleCards.Select(c => c.CardId))}]");
        if (slot < 0) throw new InvalidOperationException("POTATO_MINE card missing from 1-7 bank");
        SetField(runtime, "_battleSun", 500);
        var cardRect = (Rect2)(Call(level, "CardArtRect", slot) ?? default(Rect2));
        GD.Print($"MINEPOS41 card slot={slot} rect={cardRect}");

        // Real GUI card click picks the seed.
        level._GuiInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = cardRect.GetCenter() });
        Check("real _GuiInput click on POTATO_MINE card selects slot", runtime.SelectedCard == slot,
            $"selected={runtime.SelectedCard}");

        // Deterministic pointer in the middle of lawn cell (3,2): cell rect x 280..360, y 280..380.
        var cell = new Vector2(320f, 330f);
        SetField(level, "_demoPointer", cell);
        await NextFrames(2);
        var ghost = Field<LevelPlantPoseView>(level, "_plantCursorGhost")
                    ?? throw new InvalidOperationException("_plantCursorGhost missing");
        var grid = Field<LevelPlantPoseView>(level, "_plantGridPreview")
                   ?? throw new InvalidOperationException("_plantGridPreview missing");

        // Resolve card identity + actor definition independently to print the data-driven expectation.
        var catalog = CardCatalog.LoadEmbedded(GameDataLoader.LoadEmbedded());
        catalog.TryGet("POTATO_MINE", out var identity);
        var actorCatalog = ActorCatalog.LoadEmbedded();
        actorCatalog.TryGet(ActorId.Parse("P_05"), out var p05);
        var visual = p05.Reanim!;
        Note($"identity ActorArtAnimation='{identity.ActorArtAnimation}' ActorArtAnimTime={identity.ActorArtAnimTime} " +
             $"cacheScale=({identity.ActorArtCacheScaleX},{identity.ActorArtCacheScaleY}) cacheOrigin=({identity.ActorArtCacheOriginX},{identity.ActorArtCacheOriginY}) " +
             $"| actor visual idle='{visual.BodyIdle}' offset=({visual.OffsetX},{visual.OffsetY}) scale=({visual.ScaleX},{visual.ScaleY}) cacheAnimTime={visual.CacheAnimTime}");

        var ghostAnim = ghost.Body?.CurrentAnimation?.Name ?? "";
        var gridAnim = grid.Body?.CurrentAnimation?.Name ?? "";
        Note($"ghost visible={ghost.Visible} pos={ghost.Position} scale={ghost.Scale} anim={ghostAnim} " +
             $"cursor={(ghost.Body?.Cursor ?? -1)} globalFrame={ghost.Body?.CurrentGlobalFrame ?? -1} tint={ghost.Tint}");
        Note($"grid visible={grid.Visible} pos={grid.Position} scale={grid.Scale} anim={gridAnim} " +
             $"cursor={(grid.Body?.Cursor ?? -1)} globalFrame={grid.Body?.CurrentGlobalFrame ?? -1} tint={grid.Tint}");

        // Frozen visual-only captures: process off so manual visibility toggles persist while the viewport still redraws.
        level.SetProcess(false);
        var hover = await CaptureAsync("01_hover_both.png");
        ghost.Visible = false;
        var previewOnly = await CaptureAsync("02_preview_only.png");
        ghost.Visible = true;
        grid.Visible = false;
        var cursorOnly = await CaptureAsync("03_cursor_only.png");
        ghost.Visible = false;
        grid.Visible = true;
        var gridOnlyAgain = await CaptureAsync("02b_preview_only_again.png");
        ghost.Visible = false;
        grid.Visible = false;
        var baseImage = await CaptureAsync("04_base_no_ghost.png");
        ghost.Visible = true;
        grid.Visible = true;
        level.SetProcess(true);
        await NextFrames(2);

        // Mask statistics in the lawn region only (HUD / card bank selection state is above y=85).
        var lawnL = 0; var lawnT = 90; var lawnR = 800; var lawnB = 600;
        var maskPreview = DiffMask(previewOnly, baseImage, lawnL, lawnT, lawnR, lawnB);
        var maskCursor = DiffMask(cursorOnly, baseImage, lawnL, lawnT, lawnR, lawnB);
        var maskPreview2 = DiffMask(gridOnlyAgain, baseImage, lawnL, lawnT, lawnR, lawnB);
        Note($"MASK preview {maskPreview}");
        Note($"MASK preview_again {maskPreview2}");
        Note($"MASK cursor {maskCursor}");
        Check("preview_only is stable across two captures", maskPreview.Count == maskPreview2.Count && maskPreview.MinX == maskPreview2.MinX && maskPreview.MaxY == maskPreview2.MaxY,
            $"{maskPreview} vs {maskPreview2}");

        // Expected geometry (source data):
        //  cached cursor ghost = cursorDrawPos + (cacheOrigin-padding) + cacheScale*track
        //  cached cell preview = cell + (cacheOrigin-padding) + cacheScale*track
        var cacheOffset = new Vector2(identity.ActorArtCacheOriginX - 20f, identity.ActorArtCacheOriginY - 20f);
        var cacheScale = new Vector2(identity.ActorArtCacheScaleX, identity.ActorArtCacheScaleY);
        var expectedGhostPos = cell + new Vector2(-35f, -60f) + cacheOffset;
        // Hovered cell is column 3 row 2: GridToPixel(3,2) = (280,280) = original mY=rowY;
        // r60 runtime root is rowY (no -3) and PlantDrawHeightOffset for PotatoMine is 0.
        // Preview origin = cellTopLeft + cacheOffset (cacheOrigin 32,32 - padding 20).
        var expectedGridPos = new Vector2(280f, 280f) + cacheOffset;
        Check("cursor ghost pose uses ActorArt cached frame: anim_armed, cache scale .8, cache offset +12,+12 at mouse+(-35,-60)",
            ghostAnim == "anim_armed" && ghost.Scale.DistanceTo(cacheScale) < 0.001f &&
            ghost.Position.DistanceTo(expectedGhostPos) < 0.01f && ghost.Visible,
            $"anim={ghostAnim} scale={ghost.Scale} pos={ghost.Position} expectedPos={expectedGhostPos}");
        Check("grid preview pose uses ActorArt cached frame: anim_armed, cache scale .8, cache offset +12,+12 at cell origin",
            gridAnim == "anim_armed" && grid.Scale.DistanceTo(cacheScale) < 0.001f &&
            grid.Position.DistanceTo(expectedGridPos) < 0.01f && grid.Visible,
            $"anim={gridAnim} scale={grid.Scale} pos={grid.Position} expectedPos={expectedGridPos}");
        Check("cursor ghost and grid preview use the same cached pose and scale",
            ghostAnim == gridAnim && ghost.Scale == grid.Scale,
            $"ghostAnim={ghostAnim} gridAnim={gridAnim} ghostScale={ghost.Scale} gridScale={grid.Scale}");

        // Cursor mask should equal preview mask shifted by the difference of their two view origins.
        var anchorShift = ghost.Position - grid.Position;
        Check("cursor-only pixel mask equals preview-only pixel mask shifted by cursorPos-gridPos",
            Math.Abs(maskCursor.MinX - (maskPreview.MinX + anchorShift.X)) <= 2f &&
            Math.Abs(maskCursor.MinY - (maskPreview.MinY + anchorShift.Y)) <= 2f &&
            Math.Abs(maskCursor.Width - maskPreview.Width) <= 3 &&
            Math.Abs(maskCursor.Height - maskPreview.Height) <= 3 && maskCursor.Count > 100,
            $"shift={anchorShift} preview={maskPreview} cursor={maskCursor}");

        // Real click on the lawn cell plants the actor.
        level._GuiInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = cell });
        await NextFrames(2);
        var actor = Field<Node2D>(level, "_entityLayer")?.GetChildren().OfType<PlantActor>().FirstOrDefault();
        Check("real _GuiInput click plants a P_05 PlantActor at the hovered cell", actor is not null && runtime.SelectedCard == -1,
            $"actor={(actor is null ? "null" : "P_05")} selected={runtime.SelectedCard}");
        if (actor is null) throw new InvalidOperationException("plant actor missing after click");
        var sprite = actor.Sprite ?? throw new InvalidOperationException("plant sprite missing");
        var shadow = sprite.GetNodeOrNull<ActorShadow>("Shadow");
        Note($"actor pos={actor.Position} state=({actor.State.X},{actor.State.Y}) spritePos={sprite.Position} spriteScale={sprite.Scale} " +
             $"bodyAnim={sprite.Body?.CurrentAnimation?.Name} shadow={(shadow is null ? "none" : shadow.Visible.ToString())}");
        var spriteOrigin = actor.Position + sprite.Position;
        Check("planted actor body origin equals grid preview origin (cell + 12,+12) and same scale .8",
            spriteOrigin.DistanceTo(grid.Position) < 0.01f && sprite.Scale.DistanceTo(grid.Scale) < 0.001f,
            $"actorPos={actor.Position} spritePos={sprite.Position} spriteOrigin={spriteOrigin} gridPos={grid.Position} spriteScale={sprite.Scale} gridScale={grid.Scale}");

        var buriedImage = await CaptureAsync("05_planted_buried_after_click.png");

        // Let the planting debris particle (Board::AddPlant DoPlantingEffects at +41,+74)
        // expire before the BODY pixel diff; the mine stays buried for 1500 ticks.
        for (var i = 0; i < 220; i++) runtime.Step();
        await NextFrames(2);
        Note($"stepped to BattleTick={runtime.BattleTick}; mine state={actor.State.State} still buried; debris should be gone");

        // For a pixel-diff of BODY ALIGNMENT only: pose the planted actor's frozen body with the
        // same cached clip as the preview (anim_armed frame 0), hide its shadow, capture.
        // This is visual evidence posing, not a gameplay state change (runtime isn't stepped).
        actor.SetProcess(false);
        sprite.SetProcess(false);
        if (sprite.Body is { } body)
        {
            sprite.PlayBody("anim_armed", true, 1f, force: true);
            body.Pause();
            body.SeekFramePosition(0f);
        }
        if (shadow is not null) shadow.Visible = false;
        await NextFrames(2);
        Note($"capture state: actorProcessing={actor.IsProcessing()} spriteProcessing={sprite.IsProcessing()} " +
             $"shadowVisible={(shadow is null ? "none" : shadow.Visible.ToString())} bodyCursor={sprite.Body?.Cursor} " +
             $"globalFrame={sprite.Body?.CurrentGlobalFrame}");
        var plantedArmed = await CaptureAsync("06_planted_body_armed_frame0_shadow_hidden.png");
        var maskPlanted = DiffMask(plantedArmed, baseImage, lawnL, lawnT, lawnR, lawnB);
        Note($"MASK planted_armed_frame0_body {maskPlanted}");
        Note($"MASK preview {maskPreview} cursor {maskCursor}");
        // r60-layers / original PlantInitialize POTATOMINE: an in-play mine hides its body's
        // own anim_glow track (AssignRenderGroupToTrack("anim_glow", HIDDEN)); the light is
        // a second MineGlow player attached at anim_light only once the mine is really ARMED.
        // This buried actor is only posed to anim_armed for a BODY geometry oracle, so it has
        // no MineGlow and now correctly lacks the body-glow halo present in the standalone
        // ActorArt preview.  Hide the same authored track on the preview Body before comparing
        // origin/scale/clip.  The armed inline MineGlow layer has its own R60LayersProbe oracle;
        // the preview/cursor checks above keep using the untouched full authored pose.
        var glowTrack = p05.FindComponent("proximityMine")?.GetString("glowAnimation", "anim_glow") ?? "anim_glow";
        var plantedGlowHidden = sprite.Body is { } plantedBody && plantedBody.HiddenTracks.Contains(glowTrack);
        level.SetProcess(false);
        ghost.Visible = false;
        if (grid.Body is { } previewBody)
        {
            previewBody.HiddenTracks.Add(glowTrack);
            previewBody.QueueRedraw();
        }
        grid.Visible = true;
        await NextFrames(2);
        var previewBodyOnly = await CaptureAsync("06b_grid_preview_body_only_glow_hidden.png");
        var maskPreviewBody = DiffMask(previewBodyOnly, baseImage, lawnL, lawnT, lawnR, lawnB);
        grid.Visible = false;
        level.SetProcess(true);
        Note($"MASK preview_body_only_anim_glow_hidden {maskPreviewBody}");
        Check("planted armed body (in-play anim_glow hidden) mask equals grid preview body mask with the same track hidden (same origin, scale and cached clip)",
            plantedGlowHidden && grid.Body is not null && grid.Body.HiddenTracks.Contains(glowTrack) &&
            Math.Abs(maskPlanted.MinX - maskPreviewBody.MinX) <= 2 &&
            Math.Abs(maskPlanted.MinY - maskPreviewBody.MinY) <= 2 &&
            Math.Abs(maskPlanted.MaxX - maskPreviewBody.MaxX) <= 2 &&
            Math.Abs(maskPlanted.MaxY - maskPreviewBody.MaxY) <= 2 &&
            maskPlanted.Count > 100 && maskPreviewBody.Count > 100 &&
            Math.Abs(maskPlanted.Count - maskPreviewBody.Count) <= 0.05 * Math.Max(maskPlanted.Count, maskPreviewBody.Count),
            $"planted={maskPlanted} previewBody={maskPreviewBody} glowTrack={glowTrack} plantedGlowHidden={plantedGlowHidden} previewGlowHidden={grid.Body?.HiddenTracks.Contains(glowTrack)} countRatio={(double)maskPlanted.Count / Math.Max(1, maskPreviewBody.Count):F3}");

        _ = hover; _ = buriedImage; _ = maskCursor;
        await CloseAsync(level);
    }

    /// <summary>
    /// Generic check over every Actor card: LevelPlantPoseView.Configure must take its cached
    /// animation / time / scale / origin from CardIdentity.ActorArt* and reanim.cacheAnimTime
    /// (the same inputs RuntimeSeedPacketRenderer uses for the card's native cached frame).
    /// </summary>
    private async Task RunDataDrivenPoseChecksAsync()
    {
        var assets = new LevelAssets();
        var data = GameDataLoader.LoadEmbedded();
        var cards = CardCatalog.LoadEmbedded(data);
        var actors = ActorCatalog.LoadEmbedded();
        var library = assets.ReanimLibrary;
        if (library == null)
        {
            Check("ReanimLibrary available for data-driven cached pose checks", false);
            return;
        }
        var actorCards = 0;
        var overrides = 0;
        var bad = new List<string>();
        var sunflowerOk = false;
        var sunflowerNote = "";
        var potatoOk = false;
        var potatoNote = "";
        var peaHeadOk = false;
        foreach (var identity in cards.All)
        {
            if (identity.ArtKind != CardArtKind.Actor) continue;
            if (!ActorId.TryParse(identity.ActorId, out var key) || !actors.TryGet(key, out var def) || def.Reanim == null) continue;
            var visual = def.Reanim;
            var view = new LevelPlantPoseView { Name = "PoseCheck_" + identity.Id };
            AddChild(view);
            view.Configure(def, library, identity.ActorArtAnimation, identity.ActorArtAnimTime,
                identity.ActorArtCacheScaleX, identity.ActorArtCacheScaleY,
                identity.ActorArtCacheOriginX, identity.ActorArtCacheOriginY);
            var body = view.Body;
            var anim = body?.CurrentAnimation;
            var wantedAnim = !string.IsNullOrWhiteSpace(identity.ActorArtAnimation) ? identity.ActorArtAnimation : visual.BodyIdle;
            var expectedAnim = library.LoadDefinition(visual.Body).FindAnimation(wantedAnim)?.Name
                               ?? library.LoadDefinition(visual.Body).FindAnimation(visual.BodyIdle)?.Name
                               ?? visual.BodyIdle;
            var time = Math.Clamp(identity.ActorArtAnimTime ?? visual.CacheAnimTime, 0f, 0.99999f);
            var expectedCursor = time * Math.Max(0, (anim?.FrameCount ?? 1) - 1);
            view.SetPosePosition(Vector2.Zero);
            var expectedOffset = new Vector2(identity.ActorArtCacheOriginX - 20f, identity.ActorArtCacheOriginY - 20f);
            var expectedScale = new Vector2(identity.ActorArtCacheScaleX, identity.ActorArtCacheScaleY);
            var ok = view.IsConfigured && anim?.Name == expectedAnim &&
                     Math.Abs((body?.Cursor ?? -1f) - expectedCursor) < 0.001f &&
                     view.Scale.DistanceTo(expectedScale) < 0.001f &&
                     view.Position.DistanceTo(expectedOffset) < 0.001f;
            actorCards++;
            if (identity.HasActorArtOverride) overrides++;
            if (!ok)
                bad.Add($"{identity.Id}:anim={anim?.Name}/{expectedAnim},cursor={body?.Cursor}/{expectedCursor},scale={view.Scale}/{expectedScale},off={view.Position}/{expectedOffset}");
            if (identity.Id == "SUNFLOWER")
            {
                var expectedSun = library.LoadDefinition(visual.Body).FindAnimation("anim_idle")?.FrameCount ?? 0;
                sunflowerOk = ok && anim?.Name == "anim_idle" && Math.Abs((body?.Cursor ?? 0f) - 0.15f * Math.Max(0, expectedSun - 1)) < 0.001f &&
                              (body?.Cursor ?? 0f) > 0.01f && visual.CacheAnimTime == 0.15f;
                sunflowerNote = $"anim={anim?.Name} cursor={body?.Cursor:F3} frames={anim?.FrameCount} cacheAnimTime={visual.CacheAnimTime} scale={view.Scale} off={(view.Position - Vector2.Zero)}";
            }
            if (identity.Id == "POTATO_MINE")
            {
                potatoOk = ok && anim?.Name == "anim_armed" && Math.Abs(body?.Cursor ?? -1f) < 0.001f &&
                           view.Scale == new Vector2(0.8f, 0.8f) && view.Position == new Vector2(12f, 12f);
                potatoNote = $"anim={anim?.Name} cursor={body?.Cursor} global={body?.CurrentGlobalFrame} scale={view.Scale} offset={view.Position}";
            }
            if (identity.Id == "PEASHOOTER")
                peaHeadOk = view.Head?.CurrentAnimation?.Name == "anim_head_idle" && anim?.Name == "anim_idle";
            view.QueueFree();
        }
        Check("all Actor cards configure cached pose from CardIdentity.ActorArt*/visual.CacheAnimTime (same inputs as card rasterizer)",
            actorCards >= 6 && bad.Count == 0, $"actorCards={actorCards} overrides={overrides} bad=[{string.Join("; ", bad)}]");
        Check("Sunflower cached pose samples visual.CacheAnimTime=0.15 at anim_idle (not frame 0)", sunflowerOk, sunflowerNote);
        Check("PotatoMine cached pose samples actorCardArt anim_armed at animTime 0, cache scale .8, origin 32,32 -> offset +12,+12",
            potatoOk, potatoNote);
        Check("Peashooter two-layer cached pose keeps head anim_head_idle on the body anim_idle pose", peaHeadOk);
        await NextFrames(1);
    }
}
