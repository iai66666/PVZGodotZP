using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Dev;

/// <summary>
/// r41 plant shadow anchor probe (real LevelAssets + ActorCatalog + Actor.Spawn).
/// Pixel ruling from the original EN 1.0.0.1051 running capture: FUN_005127C0 is
/// TOP-LEFT anchored at scale 1. Original Plant::DrawShadow passes offsets relative
/// to (mX,mY); Godot plants spawn at rowY-3 while original mY=rowY, so actor-local
/// top-left = source offset + (0,+3): generic (-3,54), Chomper (-21,60). Body
/// scale/offset (P_05 0.8 at +12,+12) is inverse-compensated and animations never
/// move the sibling ActorShadow. No production plant/level ids are consulted.
/// r56: expectations now use the full data-driven Plant::DrawShadow table (night cel,
/// Puff .5, Fume 1.3, Sun small/growing/big stage multiplier) instead of the old
/// r41 eight-plant snapshot. NightShadowR56Probe covers the StageIsNight + render path.
///
/// Run checks:
///   Godot_v4.8-stable_mono_win64_console.exe --headless --path . res://src/Dev/ShadowR41Probe.tscn
/// Run rendered evidence (800x600 flat lawn-green stage; saves path and path_noshadow):
///   Godot_v4.8-stable_mono_win64_console.exe --path . --resolution 800x600 \
///     res://src/Dev/ShadowR41Probe.tscn -- --shadow-shot=work/shadow-r41/after_plants.png
/// </summary>
public partial class ShadowR41Probe : Node2D
{
    private const float Eps = 0.001f;
    private readonly List<Actor> _stageActors = new();
    private string _shot = string.Empty;
    private int _checks;
    private int _failures;

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = "SHADOWR41 " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    private static bool Near(Vector2 a, Vector2 b) =>
        MathF.Abs(a.X - b.X) <= Eps && MathF.Abs(a.Y - b.Y) <= Eps;

    private static Vector2 EffectiveTopLeft(ActorSprite sprite, ActorShadow shadow) =>
        sprite.Position + new Vector2(sprite.Scale.X * shadow.Position.X, sprite.Scale.Y * shadow.Position.Y);

    private static Vector2 EffectiveScale(ActorSprite sprite, ActorShadow shadow) =>
        new(sprite.Scale.X * shadow.ShadowScale.X, sprite.Scale.Y * shadow.ShadowScale.Y);

    private static string V(Vector2 v) => $"({v.X:0.###},{v.Y:0.###})";

    public override void _Ready()
    {
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--shadow-shot=", StringComparison.Ordinal))
                _shot = arg["--shadow-shot=".Length..];
        }

        if (!string.IsNullOrWhiteSpace(_shot))
        {
            try
            {
                BuildStage();
            }
            catch (Exception ex)
            {
                GD.PrintErr("SHADOWR41 SHOT EXCEPTION " + ex);
                GetTree().Quit(2);
                return;
            }
            _ = CaptureAsync();
            return;
        }

        try
        {
            RunChecks();
        }
        catch (Exception ex)
        {
            _failures++;
            GD.PrintErr("SHADOWR41 EXCEPTION " + ex);
        }
        GD.Print($"SHADOWR41 SUMMARY checks={_checks} failures={_failures}");
        GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
    }

    private static (Vector2 Min, Vector2 Max, bool Any) AlphaBounds(Texture2D texture)
    {
        var image = texture.GetImage();
        var w = texture.GetWidth();
        var h = texture.GetHeight();
        var minX = w;
        var minY = h;
        var maxX = -1;
        var maxY = -1;
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                if (image.GetPixel(x, y).A <= 0.001f)
                    continue;
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }
        }
        return maxX < 0
            ? (Vector2.Zero, Vector2.Zero, false)
            : (new Vector2(minX, minY), new Vector2(maxX, maxY), true);
    }

    private void RunChecks()
    {
        var assets = new LevelAssets();
        var catalog = ActorCatalog.LoadEmbedded();
        var library = assets.ReanimLibrary ?? throw new InvalidOperationException("ReanimLibrary missing");
        var layer = new Node2D { Name = "ShadowR41CheckLayer" };
        AddChild(layer);

        var shadowed = catalog.Plants.Where(p => p.Shadow is not null).ToList();
        var sawPea = false;
        var sawSunflower = false;
        var sawChomper = false;
        var sawMine = false;
        var handle = 94100L;

        foreach (var definition in shadowed)
        {
            var spec = definition.Shadow!;
            var actor = Actor.Spawn(ActorId.Parse(definition.Id), catalog, library, 320f, 260f, 2,
                aiEnabled: false, isPreview: false, handle: handle++, parent: layer);
            actor.SetProcess(false);
            actor.SetAnimationsFrozen(true);
            actor.SyncVisualFrame();
            var sprite = actor.Sprite ?? throw new InvalidOperationException($"{definition.Id} has no Sprite");
            var shadow = sprite.GetNodeOrNull<ActorShadow>("Shadow");
            var body = sprite.Body;
            var id = definition.LegacyId;
            Check($"{id} owns visible ActorShadow before Body, built from actors.json data",
                shadow is { Visible: true, Texture: not null } && body is not null &&
                shadow.GetIndex() < body.GetIndex() && shadow.ZIndex == spec.ZIndex &&
                string.Equals(spec.Layer, "actor", StringComparison.OrdinalIgnoreCase),
                $"index={(shadow is not null && body is not null ? $"{shadow.GetIndex()}<{body.GetIndex()}" : "missing")} z={shadow?.ZIndex} layer={spec.Layer}");
            if (shadow is null || shadow.Texture is null || body is null)
                continue;

            var texture = shadow.Texture;
            var texSize = new Vector2(texture.GetWidth(), texture.GetHeight());
            var bounds = AlphaBounds(texture);
            Check($"{id} shadow texture is 86x36 plantshadow.png with baked alpha bbox (12,4)-(75,31)",
                texSize == new Vector2(86f, 36f) && bounds.Any && bounds.Min == new Vector2(12f, 4f) && bounds.Max == new Vector2(75f, 31f),
                $"texture={texSize} alpha={V(bounds.Min)}..{V(bounds.Max)}");

            // ActorShadow._Draw must be top-left anchored; LocalDrawRect exposes that exact rect.
            var localRect = shadow.LocalDrawRect;
            Check($"{id} ActorShadow draws its local rect TOP-LEFT at (0,0), not centred",
                localRect.Position == Vector2.Zero && Near(localRect.Size, texSize * shadow.ShadowScale),
                $"localRectPos={V(localRect.Position)} localSize={V(localRect.Size)} ShadowScale={V(shadow.ShadowScale)}");

            var effectiveOrigin = EffectiveTopLeft(sprite, shadow);
            var effectiveScale = EffectiveScale(sprite, shadow);
            var expectedOrigin = new Vector2(spec.OffsetX, spec.OffsetY);
            var stageFactor = spec.ScaleFactorFor(actor.State.State, body.SourceAnimTime);
            var expectedScale = new Vector2(spec.ScaleX, spec.ScaleY) * stageFactor;
            Check($"{id} sprite.Position+Scale*shadow.Position == spec.Offset {V(expectedOrigin)} and effective scale {V(expectedScale)} (stage x{stageFactor:0.###})",
                Near(effectiveOrigin, expectedOrigin) && Near(effectiveScale, expectedScale),
                $"spritePos={V(sprite.Position)} spriteScale={V(sprite.Scale)} shadowPos={V(shadow.Position)} shadowScale={V(shadow.ShadowScale)} effectivePos={V(effectiveOrigin)} effectiveScale={V(effectiveScale)}");

            // Data contract: source Plant::DrawShadow special offsets + the rowY-3 plant origin correction.
            var sourceExpected = id switch
            {
                "CHOMPER" => new Vector2(-21f, 60f),
                "SUN_SHROOM" => new Vector2(-3f, 45f),
                "PUFF_SHROOM" => new Vector2(-3f, 45f),
                "FUME_SHROOM" => new Vector2(-3f, 50f),
                "SCAREDY_SHROOM" => new Vector2(-9f, 58f),
                _ => new Vector2(-3f, 54f),
            };
            Check($"{id} actor-local top-left is source+origin(+3Y): expected {V(sourceExpected)}",
                Near(expectedOrigin, sourceExpected),
                $"spec=({spec.OffsetX},{spec.OffsetY}) expected={V(sourceExpected)}");

            // The baked ellipse's actor-space rect from the real texture pixels must follow the anchor.
            var alphaOrigin = effectiveOrigin + bounds.Min * effectiveScale;
            var alphaEnd = effectiveOrigin + (bounds.Max + Vector2.One) * effectiveScale;
            var alphaRect = new Rect2(alphaOrigin, alphaEnd - alphaOrigin);
            var expectedAlpha = new Rect2(expectedOrigin + bounds.Min * expectedScale,
                (bounds.Max - bounds.Min + Vector2.One) * expectedScale);
            Check($"{id} baked alpha support follows top-left anchor: actor-space {V(alphaRect.Position)}..{V(alphaRect.End)}",
                Near(alphaRect.Position, expectedAlpha.Position) && Near(alphaRect.End, expectedAlpha.End),
                $"worldAt(320,260) expectedAlphaTL={V(new Vector2(320f, 260f) + alphaOrigin)} bottomRight={V(new Vector2(320f, 260f) + alphaEnd)}");
            GD.Print($"SHADOWR41 CASE id={id} actor=(320,260) actorLocalTopLeft={V(effectiveOrigin)} actorLocalAlpha={V(alphaOrigin)}..{V(alphaEnd)} width=86 height=36 z=0 spritePos={V(sprite.Position)} spriteScale={V(sprite.Scale)} shadowPos={V(shadow.Position)} shadowScale={V(shadow.ShadowScale)}");

            // Real body clips through their timeline must not move the shadow sibling.
            var baselinePos = effectiveOrigin;
            var baselineScale = effectiveScale;
            var animationMoves = 0;
            var animations = sprite.BodyDefinition?.Animations ?? Array.Empty<ReanimAnimation>();
            foreach (var animation in animations)
            {
                if (!body.TryPlay(animation.Name, true, 1f))
                    continue;
                foreach (var t in new[] { 0f, 0.25f, 0.5f, 0.75f, 0.99f })
                {
                    body.SeekNormalized(t);
                    var nowPos = EffectiveTopLeft(sprite, shadow);
                    var nowScale = EffectiveScale(sprite, shadow);
                    if (!Near(nowPos, baselinePos) || !Near(nowScale, baselineScale) || shadow.LocalDrawRect.Position != Vector2.Zero)
                        animationMoves++;
                }
            }
            Check($"{id} {animations.Count} body clips x 5 frames leave ActorShadow actor-local top-left {V(baselinePos)} unchanged",
                animations.Count > 0 && animationMoves == 0,
                $"animations={animations.Count} movedSamples={animationMoves}");

            // A transformed Body node must also leave the sibling shadow untouched.
            body.Position = new Vector2(37f, -19f);
            body.Scale = new Vector2(0.5f, 1.5f);
            var bodyTransformedPos = EffectiveTopLeft(sprite, shadow);
            var bodyTransformedScale = EffectiveScale(sprite, shadow);
            Check($"{id} transformed Body node does not move/scale the shadow sibling",
                Near(bodyTransformedPos, baselinePos) && Near(bodyTransformedScale, baselineScale));
            body.Position = Vector2.Zero;
            body.Scale = Vector2.One;

            // Real runtime movement: actor-local rect fixed, world top-left moves with actor by delta.
            var worldBefore = actor.Position + baselinePos;
            actor.WorldX += 70f;
            actor.WorldY -= 20f;
            actor.SyncVisualFrame();
            var movedLocal = EffectiveTopLeft(sprite, shadow);
            var worldAfter = actor.Position + movedLocal;
            Check($"{id} actor move (+70,-20) shifts world shadow by (+70,-20) while actor-local stays {V(baselinePos)}",
                Near(movedLocal, baselinePos) && Near(worldAfter - worldBefore, new Vector2(70f, -20f)),
                $"worldBefore={V(worldBefore)} worldAfter={V(worldAfter)} local={V(movedLocal)}");

            if (id == "PEASHOOTER")
            {
                sawPea = true;
                Check("P_01 Peashooter generic source (-3,51) -> actor-local top-left (-3,54); alpha (9,58)-(72,85)",
                    Near(baselinePos, new Vector2(-3f, 54f)) && Near(alphaOrigin, new Vector2(9f, 58f)) && Near(alphaEnd, new Vector2(73f, 86f)),
                    $"topLeft={V(baselinePos)} alpha={V(alphaOrigin)}..{V(alphaEnd)}");
            }
            else if (id == "SUNFLOWER")
            {
                sawSunflower = true;
                Check("P_02 Sunflower generic source (-3,51) -> actor-local top-left (-3,54); original row1 actor Y=rowY-3 => world Y=231 at rowY=180",
                    Near(baselinePos, new Vector2(-3f, 54f)) && Near(alphaOrigin, new Vector2(9f, 58f)) && Near(alphaEnd, new Vector2(73f, 86f)),
                    $"topLeft={V(baselinePos)} alpha={V(alphaOrigin)}..{V(alphaEnd)} worldTopLeftAt(40,177)={V(new Vector2(40f, 177f) + baselinePos)} alphaBottom={177f + alphaEnd.Y - 1f}");
            }
            else if (id == "CHOMPER")
            {
                sawChomper = true;
                Check("P_07 Chomper special source (-21,57) -> actor-local top-left (-21,60), 1:1 scale; not centred",
                    Near(baselinePos, new Vector2(-21f, 60f)) && Near(baselineScale, Vector2.One) && Near(alphaOrigin, new Vector2(-9f, 64f)),
                    $"topLeft={V(baselinePos)} alpha={V(alphaOrigin)}..{V(alphaEnd)}");
            }
            else if (id == "POTATO_MINE")
            {
                sawMine = true;
                var expectedNodePos = new Vector2((spec.OffsetX - sprite.Position.X) / sprite.Scale.X,
                    (spec.OffsetY - sprite.Position.Y) / sprite.Scale.Y);
                Check("P_05 PotatoMine body .8 at (+12,+12) inverse-compensated: actor-local top-left (-3,54), effective scale 1.0",
                    Near(sprite.Position, new Vector2(12f, 12f)) && Near(sprite.Scale, new Vector2(0.8f, 0.8f)) &&
                    Near(shadow.Position, expectedNodePos) && Near(shadow.ShadowScale, new Vector2(1.25f, 1.25f)) &&
                    Near(baselinePos, new Vector2(-3f, 54f)) && Near(baselineScale, Vector2.One),
                    $"spritePos={V(sprite.Position)} spriteScale={V(sprite.Scale)} shadowPos={V(shadow.Position)} ShadowScale={V(shadow.ShadowScale)} effectivePos={V(baselinePos)} effectiveScale={V(baselineScale)}");
            }
        }

        Check("catalog-scanned all 15 DrawShadow plants incl. Puff; Pea/Sunflower/Chomper/PotatoMine exercised",
            shadowed.Count == 15 && sawPea && sawSunflower && sawChomper && sawMine,
            $"shadowedPlants={shadowed.Count} pea={sawPea} sunflower={sawSunflower} chomper={sawChomper} mine={sawMine}");
    }

    private void BuildStage()
    {
        var assets = new LevelAssets();
        var catalog = ActorCatalog.LoadEmbedded();
        var library = assets.ReanimLibrary ?? throw new InvalidOperationException("ReanimLibrary missing");
        AddChild(new ColorRect
        {
            Color = new Color(0.48f, 0.78f, 0.30f),
            Position = Vector2.Zero,
            Size = new Vector2(800f, 600f),
            ZIndex = -100,
        });
        AddLabel("r41 plant shadows — TOP-LEFT anchor = source (mX+dx, mY+dy) + Godot plant origin (+0,+3)", new Vector2(18f, 18f), 17);
        AddLabel("Chomper (-21,57) -> actor-local (-21,60)   |   PotatoMine (-3,51) -> (-3,54) with body 0.8/+12 inverse compensation", new Vector2(18f, 44f), 14);

        // Each named stage entry uses the real Actor.Spawn path with the real catalog order.
        var stage = new (string LegacyId, float X, float Y)[]
        {
            ("PEASHOOTER", 100f, 220f),
            ("SUNFLOWER", 280f, 220f),
            ("CHOMPER", 470f, 220f),
            ("POTATO_MINE", 660f, 220f),
        };
        var row = 1;
        var handle = 94200L;
        foreach (var entry in stage)
        {
            var definition = catalog.Plants.First(p => string.Equals(p.LegacyId, entry.LegacyId, StringComparison.OrdinalIgnoreCase));
            var actor = Actor.Spawn(ActorId.Parse(definition.Id), catalog, library, entry.X, entry.Y, row++, aiEnabled: false,
                isPreview: false, handle: handle++, parent: this);
            actor.SetProcess(false);
            actor.SetAnimationsFrozen(true);
            actor.SyncVisualFrame();
            _stageActors.Add(actor);
            var shadow = actor.Sprite?.GetNodeOrNull<ActorShadow>("Shadow");
            var spec = definition.Shadow;
            if (shadow is not null && spec is not null)
            {
                var effective = EffectiveTopLeft(actor.Sprite!, shadow);
                GD.Print($"SHADOWR41 STAGE {entry.LegacyId} actor=({entry.X},{entry.Y}) actorLocalTL={V(effective)} worldTL={V(new Vector2(entry.X, entry.Y) + effective)} shadowPos={V(shadow.Position)} shadowScale={V(shadow.ShadowScale)} spritePos={V(actor.Sprite!.Position)} spriteScale={V(actor.Sprite.Scale)}");
                AddLabel($"{entry.LegacyId}\nactor-local top-left {V(effective)}", new Vector2(entry.X - 68f, 495f), 14);
            }
        }
    }

    private Label AddLabel(string text, Vector2 position, int fontSize)
    {
        var label = new Label
        {
            Text = text,
            Position = position,
            Modulate = new Color(0.08f, 0.12f, 0.08f),
            ZIndex = 90,
        };
        label.AddThemeFontSizeOverride("font_size", fontSize);
        AddChild(label);
        return label;
    }

    private async Task CaptureAsync()
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var viewportImage = GetViewport().GetTexture().GetImage();
        if (viewportImage is null)
        {
            GD.PrintErr("SHADOWR41 no viewport image");
            GetTree().Quit(4);
            return;
        }
        if (viewportImage.GetWidth() != 800 || viewportImage.GetHeight() != 600)
        {
            GD.PrintErr($"SHADOWR41 viewport is {viewportImage.GetWidth()}x{viewportImage.GetHeight()}, pass --resolution 800x600");
            GetTree().Quit(6);
            return;
        }

        var absolute = Path.IsPathRooted(_shot) ? _shot : Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), _shot));
        Directory.CreateDirectory(Path.GetDirectoryName(absolute)!);
        var error = viewportImage.SavePng(absolute);
        GD.Print($"SHADOWR41 SHOT {absolute} error={error}");
        if (error != Error.Ok)
        {
            GetTree().Quit(5);
            return;
        }

        foreach (var actor in _stageActors)
            actor.Sprite?.SetShadowVisible(false);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var noShadowImage = GetViewport().GetTexture().GetImage();
        var noShadowPath = Path.Combine(Path.GetDirectoryName(absolute)!,
            Path.GetFileNameWithoutExtension(absolute) + "_noshadow" + Path.GetExtension(absolute));
        var noShadowError = noShadowImage is null ? Error.Failed : noShadowImage.SavePng(noShadowPath);
        GD.Print($"SHADOWR41 SHOT_NOSHADOW {noShadowPath} error={noShadowError}");
        GetTree().Quit(noShadowError == Error.Ok ? 0 : 5);
    }
}
