using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.UI;

/// <summary>
/// r106: the optional local widescreen artwork layer. Only the three native main-menu
/// SelectorScreen background layers remain (assets_local/generated/widescreen_16x9/main_menu):
/// the wide sky, BG_Left and BG_Right. Every other page uses original assets: its old
/// r104 fallback, or a runtime composition drawn from the original 800x600 art only.
/// The layer is read only when MenuSettings.Widescreen16x9 is ON and the actual logical
/// viewport is 16:9 (1066x600). Original assets are never overwritten.
/// </summary>
public static class WidescreenArt
{
    public const string DefaultRoot = "res://assets_local/generated/widescreen_16x9";
    public const string AssetRootEnvironmentVariable = "PVZ_WIDESCREEN_ASSET_ROOT";
    public const float WideWidth = 1066f;
    public const float WideHeight = 600f;
    public const float SelectorWideOffsetX = -133f;

    // r106: 16:9 MoreSettings background, generated at draw time from the original
    // 800x600 Challenge_Background.jpg only. It is a horizontal 9-slice: both original
    // 180px caps (stone frame corners / title bar ends / paper edge) stay 1:1, and only
    // the middle 440px band is stretched to 706px. Centre orig x=400 maps to 533.
    public const float ChallengeSliceCap = 180f;
    public const string ChallengeWideKind = "original_challenge_9slice_1066";

    private const string SelectorBgSymbol = "IMAGE_REANIM_SELECTORSCREEN_BG";
    private const string SelectorLeftSymbol = "IMAGE_REANIM_SELECTORSCREEN_BG_LEFT";
    private const string SelectorRightSymbol = "IMAGE_REANIM_SELECTORSCREEN_BG_RIGHT";
    private const string SelectorCenterSymbol = "IMAGE_REANIM_SELECTORSCREEN_BG_CENTER";

    private static readonly Dictionary<string, Texture2D?> Cache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> Noted = new(StringComparer.OrdinalIgnoreCase);
    private static string? _root;

    /// <summary>Directory the optional wide main-menu layer is read from (environment override supported for tests).</summary>
    public static string RootPath
    {
        get
        {
            if (_root != null)
                return _root;
            var env = OS.GetEnvironment(AssetRootEnvironmentVariable);
            _root = string.IsNullOrWhiteSpace(env)
                ? ProjectSettings.GlobalizePath(DefaultRoot)
                : MenuAssets.ToAbsolutePath(env);
            return _root;
        }
    }

    /// <summary>True only for the 16:9 logical viewport produced by the 16:9 Expand mode (~1066x600).</summary>
    public static bool IsWideViewport(Vector2 visible)
    {
        if (visible.Y <= 1f)
            return false;
        if (WidescreenLayout.ContentOffset(visible).X <= 0.5f)
            return false;
        var expectedWidth = WidescreenLayout.ContentHeight * 16f / 9f; // 600 * 16/9 = 1066.667
        return Mathf.Abs(visible.Y - WidescreenLayout.ContentHeight) <= 1.0f &&
               Mathf.Abs(visible.X - expectedWidth) <= 1.5f;
    }

    /// <summary>Widescreen setting ON and a real 16:9 logical viewport (not merely the persisted flag).</summary>
    public static bool IsActive(Control owner)
    {
        if (owner == null || !owner.IsInsideTree())
            return false;
        if (!WidescreenLayout.IsWidescreenEnabled)
            return false;
        return IsWideViewport(WidescreenLayout.VisibleSize(owner));
    }

    /// <summary>
    /// Screen-local origin for a 1066x600 wide element inside the centered 800x600 content
    /// root (-133 at 1066 wide). Kept for the selector sky variant and original-texture helpers.
    /// </summary>
    public static Vector2 Origin1066(Control owner)
    {
        var visible = WidescreenLayout.VisibleSize(owner);
        var offset = WidescreenLayout.ContentOffset(visible);
        return new Vector2(-offset.X + Mathf.Max(0f, (visible.X - WideWidth) * 0.5f), 0f);
    }

    // ---- the ONLY files read by the optional wide layer (native main-menu selector art) ----
    public static Texture2D? MainMenuSky() => Load("main_menu/selectorscreen_bg.png", 1066, 600);
    public static Texture2D? MainMenuLeft() => Load("main_menu/selectorscreen_bg_left.png", 609, 680);
    public static Texture2D? MainMenuRight() => Load("main_menu/selectorscreen_bg_right.png", 863, 560);

    /// <summary>
    /// r106 MoreSettings 16:9 backdrop: horizontal 9-slice of the ORIGINAL 800x600
    /// Challenge_Background.jpg. The original outer frame, title stone bar and paper panel
    /// keep their structure across the wide page. No wide bitmap is written or loaded.
    /// </summary>
    public static bool DrawOriginalChallengeWide(CanvasItem canvas, Texture2D? original, Vector2 origin)
    {
        if (canvas == null || original == null || original.GetWidth() != 800 || original.GetHeight() != 600)
            return false;
        var cap = ChallengeSliceCap;
        var middleSourceWidth = 800f - 2f * cap; // 440
        var middleWidth = WideWidth - 2f * cap;   // 706
        canvas.DrawTextureRectRegion(original,
            new Rect2(origin.X, origin.Y, cap, 600f), new Rect2(0f, 0f, cap, 600f), Colors.White);
        canvas.DrawTextureRectRegion(original,
            new Rect2(origin.X + cap, origin.Y, middleWidth, 600f),
            new Rect2(cap, 0f, middleSourceWidth, 600f), Colors.White);
        canvas.DrawTextureRectRegion(original,
            new Rect2(origin.X + WideWidth - cap, origin.Y, cap, 600f),
            new Rect2(800f - cap, 0f, cap, 600f), Colors.White);
        return true;
    }

    /// <summary>
    /// r106 Almanac 16:9 ambient wings: a soft, heavily dimmed enlargement of the SAME
    /// original 800x600 Almanac bitmap used behind the 1:1 centered page. Only original art
    /// feeds it (runtime Image, no new asset file, no new UI). Returns null on failure.
    /// </summary>
    public static Texture2D? SoftAmbientFromOriginal(Texture2D? original, int width = 1066, int height = 600)
    {
        if (original == null)
            return null;
        try
        {
            var image = original.GetImage();
            if (image == null || image.IsEmpty())
                return null;
            if (image.IsCompressed())
                image.Decompress();
            // Very small downsample + smooth upsample = soft colour wash of the original art.
            // Keeps the wings quiet (no recognisable duplicated buttons/cards), only the page's
            // own warm/cool colours continue behind its original centered frame.
            image.Resize(40, 30, Image.Interpolation.Bilinear);
            image.Resize(width, height, Image.Interpolation.Cubic);
            return ImageTexture.CreateFromImage(image);
        }
        catch (Exception exception)
        {
            GD.Print($"WIDESCREEN ambient fallback: {exception.Message}");
            return null;
        }
    }

    /// <summary>Status summary for probes/logs (never includes secrets or mutates anything).</summary>
    public static string Describe()
    {
        var loaded = new List<string>();
        foreach (var pair in Cache)
            if (pair.Value != null)
                loaded.Add(pair.Key);
        loaded.Sort(StringComparer.OrdinalIgnoreCase);
        return $"root={RootPath} loaded={loaded.Count} [{string.Join(",", loaded)}]";
    }

    private static Texture2D? Load(string relative, int expectedWidth, int expectedHeight)
    {
        if (Cache.TryGetValue(relative, out var cached))
            return cached;
        var full = Path.Combine(RootPath, relative.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(full))
        {
            Cache[relative] = null;
            NoteOnce("missing " + relative);
            return null;
        }
        try
        {
            var image = Image.LoadFromFile(full);
            if (image == null || image.IsEmpty())
            {
                Cache[relative] = null;
                NoteOnce("empty image " + relative);
                return null;
            }
            if (image.GetWidth() != expectedWidth || image.GetHeight() != expectedHeight)
            {
                Cache[relative] = null;
                NoteOnce($"wrong dimensions {relative}: got {image.GetWidth()}x{image.GetHeight()} expected {expectedWidth}x{expectedHeight}");
                return null;
            }
            var texture = ImageTexture.CreateFromImage(image);
            Cache[relative] = texture;
            GD.Print($"WIDESCREEN art loaded {relative} {expectedWidth}x{expectedHeight}");
            return texture;
        }
        catch (Exception exception)
        {
            Cache[relative] = null;
            NoteOnce($"load failed {relative}: {exception.Message}");
            return null;
        }
    }

    private static void NoteOnce(string message)
    {
        if (Noted.Add(message))
            GD.Print($"WIDESCREEN art fallback: {message}");
    }

    /// <summary>
    /// S1: builds a 16:9 SelectorScreen definition from the currently used (localized) SelectorScreen
    /// definition. The original definition is never mutated. Exactly two tracks change from the
    /// original 20 fps / 706-frame / 48-track timeline:
    ///   SelectorScreen_BG       every frame x=-133, sx=1, sy=1 (the wide sky is natively 1066x600)
    ///   SelectorScreen_BG_Left  every frame x=-133 (the wide left layer is 609 wide)
    /// Three image symbols are remapped to the wide-only files; BG_Center and every other symbol,
    /// track and keyframe keep the original definition/localization. The recompiled package's
    /// 20->12 fps side effect is deliberately not adopted.
    /// </summary>
    public static ReanimDefinition? TryBuildWideSelector(ReanimDefinition? original)
    {
        if (original == null)
            return null;
        var sky = MainMenuSky();
        var left = MainMenuLeft();
        var right = MainMenuRight();
        if (sky == null || left == null || right == null)
            return null;

        var tracks = new List<ReanimTrack>(original.Tracks.Count);
        var changed = 0;
        foreach (var track in original.Tracks)
        {
            if (string.Equals(track.Name, "SelectorScreen_BG", StringComparison.OrdinalIgnoreCase))
            {
                tracks.Add(CloneTrackWithDelta(track, -133f, 1f, 1f));
                changed++;
            }
            else if (string.Equals(track.Name, "SelectorScreen_BG_Left", StringComparison.OrdinalIgnoreCase))
            {
                tracks.Add(CloneTrackWithDelta(track, -133f, null, null));
                changed++;
            }
            else
            {
                // The other 46 tracks are intentionally the original instances (zero edits).
                tracks.Add(track);
            }
        }
        if (changed != 2 || original.FindTrack("SelectorScreen_BG_Center") == null)
        {
            NoteOnce($"selector variant skipped: expected 2 layout tracks + original BG_Center, found {changed}");
            return null;
        }

        var variant = new ReanimDefinition(
            original.Name + "@Wide16x9",
            original.SourcePath + "#widescreen16x9",
            original.Fps,
            original.TimelineFrames,
            tracks,
            original.Animations,
            original.ImageFiles);

        // Copy every resolved texture from the live (possibly localized) original definition so
        // the wide variant uses exactly the same original buttons/text/woodsigns as the 4:3 menu.
        // Clone every already-resolved texture, including symbols registered at runtime after
        // load (localized change-user press, almanac/key shadows). Otherwise a variant built
        // lazily after a 4:3 start would lose those localized track overrides.
        foreach (var pair in original.Textures)
            variant.SetTexture(pair.Key, pair.Value);
        variant.SetTexture(SelectorBgSymbol, new ReanimTextureInfo(sky, 1, 1, "widescreen16x9/main_menu/selectorscreen_bg.png"));
        variant.SetTexture(SelectorLeftSymbol, new ReanimTextureInfo(left, 1, 1, "widescreen16x9/main_menu/selectorscreen_bg_left.png"));
        variant.SetTexture(SelectorRightSymbol, new ReanimTextureInfo(right, 1, 1, "widescreen16x9/main_menu/selectorscreen_bg_right.png"));
        // BG_Center must stay the original texture; assert the localized/original instance is kept.
        var center = original.GetTexture(SelectorCenterSymbol);
        if (center != null)
            variant.SetTexture(SelectorCenterSymbol, center);

        GD.Print($"WIDESCREEN selector variant built name={variant.Name} fps={variant.Fps} tracks={variant.Tracks.Count} " +
                 $"timeline={variant.TimelineFrames} changedTracks={changed} changedSymbols=3 centerSize={center?.Texture?.GetSize().ToString() ?? "none"}");
        return variant;
    }

    private static ReanimTrack CloneTrackWithDelta(ReanimTrack source, float x, float? sx, float? sy)
    {
        var frames = new ReanimFrame[source.Frames.Length];
        for (var i = 0; i < frames.Length; i++)
        {
            var f = source.Frames[i];
            frames[i] = new ReanimFrame
            {
                X = x,
                Y = f.Y,
                Kx = f.Kx,
                Ky = f.Ky,
                Sx = sx ?? f.Sx,
                Sy = sy ?? f.Sy,
                F = f.F,
                A = f.A,
                Image = f.Image,
            };
        }
        return new ReanimTrack { Index = source.Index, Name = source.Name, Frames = frames };
    }
}
