using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Godot;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Dev;

/// <summary>
/// Development scene: four reanim characters side by side, looping playback,
/// then a viewport screenshot and quit.  Designed for non-interactive verification:
///
///   godot --path . res://src/Dev/ReanimLab.tscn -- ^
///       --screenshot="D:\path\screenshot.png" ^
///       --asset-root="res://assets_local/generated/reanim_runtime" ^
///       --delay=2
///
/// The default screenshot path is res://docs/evidence/reanim_runtime_lab.png
/// (gitignored local evidence); no user-specific absolute path is hard-coded.
/// </summary>
public partial class ReanimLab : Control
{
    private readonly Dictionary<ReanimActor, (Label Label, string Caption)> _actorLabels = new();
    private readonly List<ReanimActor> _actors = new();
    private readonly List<string> _validation = new();
    private ReanimAssetLibrary? _assets;
    private Node2D _actorLayer = null!;
    private Label _status = null!;
    private Label _footer = null!;
    private string _screenshotPath = "res://docs/evidence/reanim_runtime_lab.png";
    private double _delaySeconds = 1.2;
    private int _imageWidth;
    private int _imageHeight;

    public override async void _Ready()
    {
        var args = ParseArgs(OS.GetCmdlineUserArgs());
        _screenshotPath = GetArg(args, "screenshot", _screenshotPath);
        _delaySeconds = Math.Clamp(
            ParseFloat(GetArg(args, "delay", "1.2"), 1.2f), 0.1, 30.0);

        BuildChrome();
        try
        {
            BuildActors(args);
        }
        catch (Exception ex)
        {
            GD.PrintErr($"REANIM LAB FAILED: {ex}");
            _status.Text = $"ERROR: {ex.Message}";
            _footer.Text = "Fix the asset root or JSON/PNG files and re-run.";
        }

        await ToSignal(GetTree().CreateTimer(_delaySeconds), SceneTreeTimer.SignalName.Timeout);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        CaptureScreenshot();
        PrintValidation();
        GetTree().Quit();
    }

    public override void _Process(double delta)
    {
        foreach (var (actor, entry) in _actorLabels)
            entry.Label.Text = $"{entry.Caption}\n{DescribeRuntime(actor)}";
    }

    private void BuildChrome()
    {
        // Background: dark header band, lawn, dirt strip.  Simple local-dev art only.
        AddColorRect(new Color(0.09f, 0.12f, 0.07f), 0, 0, 800, 600);
        AddColorRect(new Color(0.13f, 0.20f, 0.10f), 0, 0, 800, 300);
        AddColorRect(new Color(0.25f, 0.43f, 0.16f), 0, 300, 800, 180);
        AddColorRect(new Color(0.31f, 0.23f, 0.14f), 0, 480, 800, 120);
        for (var i = 0; i < 4; i++)
            AddColorRect(new Color(0.22f, 0.38f, 0.14f), 0, 312 + i * 42, 800, 14);
        AddColorRect(new Color(0.43f, 0.34f, 0.20f), 0, 480, 800, 2);
        AddColorRect(new Color(0.05f, 0.07f, 0.04f, 0.8f), 0, 0, 800, 110);

        var title = new Label
        {
            Text = "REANIM RUNTIME LAB",
            Position = new Vector2(24, 16),
            Size = new Vector2(520, 38),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        title.AddThemeFontSizeOverride("font_size", 30);
        title.AddThemeColorOverride("font_color", new Color(0.96f, 0.92f, 0.72f));
        AddChild(title);

        var subtitle = new Label
        {
            Text = "Godot 4.8 C# · body/head attach · per-track skew · cel rects",
            Position = new Vector2(26, 56),
            Size = new Vector2(700, 24),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        subtitle.AddThemeFontSizeOverride("font_size", 15);
        subtitle.AddThemeColorOverride("font_color", new Color(0.74f, 0.82f, 0.62f));
        AddChild(subtitle);

        var hint = new Label
        {
            Text = "loop playback · auto screenshot + quit",
            Position = new Vector2(500, 60),
            Size = new Vector2(276, 24),
            HorizontalAlignment = HorizontalAlignment.Right,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        hint.AddThemeFontSizeOverride("font_size", 13);
        hint.AddThemeColorOverride("font_color", new Color(0.58f, 0.68f, 0.5f));
        AddChild(hint);

        _actorLayer = new Node2D { Name = "Actors" };
        AddChild(_actorLayer);

        _status = new Label
        {
            Text = "loading...",
            Position = new Vector2(24, 548),
            Size = new Vector2(752, 20),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _status.AddThemeFontSizeOverride("font_size", 13);
        _status.AddThemeColorOverride("font_color", new Color(0.75f, 0.8f, 0.65f));
        AddChild(_status);

        _footer = new Label
        {
            Text = "",
            Position = new Vector2(24, 570),
            Size = new Vector2(752, 22),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _footer.AddThemeFontSizeOverride("font_size", 12);
        _footer.AddThemeColorOverride("font_color", new Color(0.56f, 0.62f, 0.46f));
        AddChild(_footer);
    }

    private void BuildActors(Dictionary<string, string> args)
    {
        var required = new[] { "PeaShooter", "SunFlower", "Wallnut", "Zombie" };
        var explicitRoot = args.TryGetValue("asset-root", out var rootArg) ? rootArg : null;
        var root = ReanimAssetLocator.ResolveRoot(explicitRoot, required);
        _assets = new ReanimAssetLibrary(root);

        // Feet are aligned near y=465. Plants are displayed at 1.4x and the
        // zombie at 1.0x for lab readability; the renderer itself uses reanim units.
        var peaDefinition = args.TryGetValue("pea-def", out var peaDef) && !string.IsNullOrWhiteSpace(peaDef)
            ? peaDef
            : null;
        AddActor(ReanimActorKind.PeaShooter, new Vector2(55, 355), 1.4f,
            "PEASHOOTER · 2 layers", "body anim_idle + head anim_head_idle", 120, peaDefinition);
        AddActor(ReanimActorKind.SunFlower, new Vector2(235, 355), 1.4f,
            "SUNFLOWER · 1 layer", "anim_idle", 300);
        AddActor(ReanimActorKind.WallNut, new Vector2(420, 358), 1.4f,
            "WALLNUT · 1 layer", "anim_idle", 480);
        AddActor(ReanimActorKind.Zombie, new Vector2(618, 337), 1.0f,
            "ZOMBIE · walk", "anim_walk · cone/bucket/screendoor hidden", 660);

        _status.Text =
            $"assets: {Path.GetFileName(_assets.RootPath)}  ·  {_assets.CachedTextureCount} textures  ·  "
            + $"{_assets.Warnings.Count} warnings  ·  base viewport 800x600";
        _footer.Text = _assets.RootPath;

        foreach (var actor in _actors)
        {
            _validation.Add(
                $"{actor.Kind}: body={actor.Body?.CurrentAnimation?.Name} "
                + $"head={actor.Head?.CurrentAnimation?.Name ?? "-"} "
                + $"def={actor.Body?.Definition?.Name ?? "?"}");
        }
        GD.Print($"REANIM LAB asset root: {_assets.RootPath}");
    }

    private void AddActor(ReanimActorKind kind, Vector2 position, float scale,
        string caption, string tag, int labelCenterX, string? peaShooterDefinition = null)
    {
        var actor = new ReanimActor
        {
            Name = kind.ToString(),
            Position = position,
            Scale = new Vector2(scale, scale),
        };
        _actorLayer.AddChild(actor);
        actor.Configure(kind, _assets!, peaShooterDefinition);
        if (kind == ReanimActorKind.Zombie)
            actor.PlayWalk();
        else
            actor.PlayIdle();
        _actors.Add(actor);

        var label = new Label
        {
            // Keep the initial text short: Label grows to its minimum width when text is
            // assigned, and a long first line would permanently widen the hit box.
            Text = caption,
            TooltipText = tag,
            Position = new Vector2(labelCenterX - 90, 492),
            Size = new Vector2(180, 40),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        label.AddThemeFontSizeOverride("font_size", 12);
        label.AddThemeColorOverride("font_color", new Color(0.97f, 0.94f, 0.82f));
        label.AddThemeColorOverride("font_outline_color", new Color(0.03f, 0.04f, 0.02f, 0.95f));
        label.AddThemeConstantOverride("outline_size", 4);
        AddChild(label);
        _actorLabels[actor] = (label, caption);
    }

    private void AddColorRect(Color color, float x, float y, float width, float height)
    {
        var rect = new ColorRect
        {
            Color = color,
            Position = new Vector2(x, y),
            Size = new Vector2(width, height),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        AddChild(rect);
    }

    private static string DescribeRuntime(ReanimActor actor)
    {
        if (actor.Body == null)
            return "not loaded";
        if (actor.Head == null)
            return $"{actor.Body.CurrentAnimation?.Name} #{actor.Body.CurrentGlobalFrame}"
                   + $"  ·  {actor.Body.LastDrawnPartCount}p";
        return $"body #{actor.Body.CurrentGlobalFrame} head #{actor.Head.CurrentGlobalFrame}"
               + $"  ·  {actor.Body.LastDrawnPartCount + actor.Head.LastDrawnPartCount}p";
    }

    private void CaptureScreenshot()
    {
        var fullPath = ReanimAssetLocator.ToAbsolutePath(_screenshotPath);
        try
        {
            var directory = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            var image = GetViewport().GetTexture().GetImage();
            _imageWidth = image.GetWidth();
            _imageHeight = image.GetHeight();
            var error = image.SavePng(fullPath);
            GD.Print($"SCREENSHOT path={fullPath} size={_imageWidth}x{_imageHeight} error={error}");
            var center = image.GetPixel(_imageWidth / 2, _imageHeight / 2);
            GD.Print($"SCREENSHOT centerPixel=({center.R:F2},{center.G:F2},{center.B:F2},{center.A:F2})");
            if (_status != null)
                _status.Text = $"assets: {Path.GetFileName(_assets?.RootPath ?? "?")}  ·  "
                               + $"{_assets?.CachedTextureCount ?? 0} textures  ·  "
                               + $"{_assets?.Warnings.Count ?? 0} warnings  ·  screenshot {_imageWidth}x{_imageHeight}";
            if (error != Error.Ok)
                GD.PrintErr($"SCREENSHOT failed: {error}");
        }
        catch (Exception ex)
        {
            GD.PrintErr($"SCREENSHOT exception: {ex}");
        }
    }

    private void PrintValidation()
    {
        GD.Print("VALIDATE BEGIN");
        PrintSelfChecks();
        GD.Print($"VALIDATE screenshot={_screenshotPath} size={_imageWidth}x{_imageHeight}");
        if (_assets != null)
        {
            GD.Print($"VALIDATE assetRoot={_assets.RootPath}");
            GD.Print($"VALIDATE warnings={_assets.Warnings.Count}");
            foreach (var warning in _assets.Warnings.Take(20))
                GD.Print($"VALIDATE warning: {warning}");
        }

        foreach (var actor in _actors)
        {
            var body = actor.Body;
            if (body == null)
            {
                GD.Print($"VALIDATE {actor.Kind}: body missing");
                continue;
            }

            var definition = body.Definition;
            var missing = definition?.MissingImageSymbols.Count ?? 0;
            GD.Print(
                $"VALIDATE {actor.Kind}: def={definition?.Name} fps={definition?.Fps} "
                + $"timeline={definition?.TimelineFrames} tracks={definition?.Tracks.Count} "
                + $"anims={definition?.Animations.Count} missingImages={missing}");
            GD.Print(
                $"VALIDATE {actor.Kind}: bodyAnim={body.CurrentAnimation?.Name} "
                + $"bodyFrame={body.CurrentGlobalFrame} bodyParts={body.LastDrawnPartCount} "
                + $"visibleTracks={body.GetVisibleTrackNames().Count}");

            if (actor.Head != null)
            {
                var overlay = actor.Head.OverlayTransform;
                GD.Print(
                    $"VALIDATE {actor.Kind}: headAnim={actor.Head.CurrentAnimation?.Name} "
                    + $"headFrame={actor.Head.CurrentGlobalFrame} headParts={actor.Head.LastDrawnPartCount} "
                    + $"overlayOrigin=({overlay.Origin.X:F2},{overlay.Origin.Y:F2})");
            }

            if (actor.Kind == ReanimActorKind.PeaShooter)
            {
                var stemTrackVisible = body.HasTrack("anim_stem");
                var stalkBottom = body.IsTrackVisibleNow("stalk_bottom");
                var stalkTop = body.IsTrackVisibleNow("stalk_top");
                var headFaceVisible = actor.Head?.IsTrackVisibleNow("anim_face") ?? false;
                actor.TryGetStemAttachmentPointGlobal(out var attachPoint);
                GD.Print(
                    $"VALIDATE {actor.Kind}: stemTrack={stemTrackVisible} stalkBottom={stalkBottom} "
                    + $"stalkTop={stalkTop} headFace={headFaceVisible} "
                    + $"attachWorld=({attachPoint.X:F2},{attachPoint.Y:F2})");
            }

            if (actor.Kind == ReanimActorKind.Zombie)
            {
                var visible = body.GetVisibleTrackNames();
                var leaked = visible.Intersect(actor.HiddenZombieAccessories, StringComparer.OrdinalIgnoreCase).ToList();
                GD.Print(
                    $"VALIDATE {actor.Kind}: hiddenAccessories={actor.HiddenZombieAccessories.Count} "
                    + $"leaked={leaked.Count} [{string.Join(",", leaked)}]");
            }
        }

        foreach (var (_, entry) in _actorLabels)
        {
            var label = entry.Label;
            GD.Print(
                $"VALIDATE label '{entry.Caption}': pos=({label.Position.X:F1},{label.Position.Y:F1}) "
                + $"size=({label.Size.X:F1},{label.Size.Y:F1}) "
                + $"min=({label.GetMinimumSize().X:F1},{label.GetMinimumSize().Y:F1}) "
                + $"global=({label.GlobalPosition.X:F1},{label.GlobalPosition.Y:F1})");
        }
        GD.Print("VALIDATE END");
    }

    private void PrintSelfChecks()
    {
        var translated = ReanimPlayer.BuildMatrix(10f, 20f, 0f, 0f, 1f, 1f);
        var rotated = ReanimPlayer.BuildMatrix(0f, 0f, 30f, 30f, 1f, 1f);
        var skewed = ReanimPlayer.BuildMatrix(0f, 0f, 20f, 0f, 1f, 1f);
        GD.Print(
            $"VALIDATE self translation=({translated.Origin.X:F1},{translated.Origin.Y:F1}) "
            + $"rotation30 x=({rotated.X.X:F3},{rotated.X.Y:F3}) y=({rotated.Y.X:F3},{rotated.Y.Y:F3}) "
            + $"skew20 x=({skewed.X.X:F3},{skewed.X.Y:F3}) y=({skewed.Y.X:F3},{skewed.Y.Y:F3})");

        var pea = _assets?.LoadDefinition("PeaShooterSingle");
        if (pea == null)
            return;
        var idle = pea.FindAnimation("anim_idle");
        var head = pea.FindAnimation("anim_head_idle");
        GD.Print(
            $"VALIDATE self pea fps={pea.Fps} idle={idle?.StartFrame}..{idle?.EndFrame} "
            + $"head={head?.StartFrame}..{head?.EndFrame}");
        var track = pea.FindTrack("backleaf");
        if (track != null)
        {
            var frame4 = track.Frames[4];
            var frame5 = track.Frames[5];
            GD.Print(
                $"VALIDATE self inherit backleaf f4=({frame4.X:F2},{frame4.Y:F2}) "
                + $"f5=({frame5.X:F2},{frame5.Y:F2}) inheritedX={Mathf.IsEqualApprox(frame4.X, frame5.X)} "
                + $"changedY={!Mathf.IsEqualApprox(frame4.Y, frame5.Y)}");
        }
    }

    private static Dictionary<string, string> ParseArgs(string[] userArgs)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in userArgs)
        {
            if (!raw.StartsWith("--", StringComparison.Ordinal))
                continue;
            var text = raw[2..];
            var equals = text.IndexOf('=');
            if (equals >= 0)
                result[text[..equals]] = text[(equals + 1)..];
            else
                result[text] = "true";
        }
        return result;
    }

    private static string GetArg(Dictionary<string, string> args, string key, string fallback) =>
        args.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) ? value : fallback;

    private static float ParseFloat(string text, float fallback) =>
        float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : fallback;
}
