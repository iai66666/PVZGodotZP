using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using PVZGodotZP.Presentation;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.UI;

/// <summary>
/// r106/r108: the optional local widescreen artwork layer. Only two page directories remain in
/// assets_local/generated/widescreen_16x9 (gitignored, never committed):
///   main_menu/ - the three native wide SelectorScreen background layers (wide sky, BG_Left, BG_Right);
///   title/     - the dedicated 1066x600 title illustration used by TitleScreen only.
/// The title page is pure illustration (nothing to 9-slice), so it keeps this dedicated wide
/// bitmap; every other page uses original assets: its old r104 fallback, or a runtime composition
/// drawn from the original 800x600 art only (r106 Challenge 9-slice, r107 Almanac/Award slices).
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
    public const string TitleWideKind = "pack_titlescreen_1066x600";
    // r137: optional 16:9 StoreScreen layer from the same user-provided widescreen pack's
    // extended/store/ audit set (6 files). The pack ships no Store layout code/data: these
    // are the native wide day/night backdrops plus a 788x495 car whose closed hatch is a
    // separate overlay layer; StoreScreenOverlay places them (WideStoreCar* constants).
    public const string StoreWideKind = "pack_store_wide_1066x600_788x495";
    public const int StoreWideWidth = 1066;
    public const int StoreWideHeight = 600;
    public const int StoreWideCarWidth = 788;
    public const int StoreWideCarHeight = 495;

    /// <summary>Day/night Store backdrop (1066x600, opaque) from widescreen_16x9/store/.</summary>
    public static Texture2D? StoreBackground(bool night) => Load(
        night ? "store/store_backgroundnight.png" : "store/store_background.png",
        StoreWideWidth, StoreWideHeight);

    /// <summary>Wide open hatchback (day). Includes the raised hatch; no 4:3 overlay is drawn on top.</summary>
    public static Texture2D? StoreCarDay() => Load("store/store_car.png", StoreWideCarWidth, StoreWideCarHeight);
    /// <summary>Wide open hatchback at night (full night-tinted car, replaces the 4:3 night patches).</summary>
    public static Texture2D? StoreCarNight() => Load("store/store_car_night.png", StoreWideCarWidth, StoreWideCarHeight);
    /// <summary>Closed-hatch covering layer drawn over the wide open car (day).</summary>
    public static Texture2D? StoreCarClosedDay() => Load("store/store_carclosed.png", StoreWideCarWidth, StoreWideCarHeight);
    /// <summary>Night glass / hatch detail drawn over day-closed + night-car layers.</summary>
    public static Texture2D? StoreCarClosedNight() => Load("store/store_carclosed_night.png", StoreWideCarWidth, StoreWideCarHeight);

    /// <summary>True only when all six validated wide store textures loaded.</summary>
    public static bool StoreWideArtAvailable() =>
        StoreBackground(false) != null && StoreBackground(true) != null &&
        StoreCarDay() != null && StoreCarNight() != null &&
        StoreCarClosedDay() != null && StoreCarClosedNight() != null;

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
            if (!string.IsNullOrWhiteSpace(env))
            {
                _root = MenuAssets.ToAbsolutePath(env);
            }
            else if (AndroidAssetBootstrap.IsAndroid)
            {
                // The APK ships the wide layer as raw bytes under android_payload; after the
                // one-time bootstrap it sits beside the extracted startup_slice in user://.
                AndroidAssetBootstrap.EnsureExtracted();
                _root = AndroidAssetBootstrap.ExtractedRoot(AndroidAssetBootstrap.WidescreenLayer);
            }
            else
            {
                _root = ProjectSettings.GlobalizePath(DefaultRoot);
            }
            return _root;
        }
    }

    /// <summary>
    /// v1.0.1: true for the 16:9-art viewport of the ON mode: logical height 600 and width from
    /// 800 (4:3 screen, both sides of the 1066-wide art cropped) up to 1066.667 (16:9 exact).
    /// Wider screens use Keep with base 1066x600 -> width 1066; 16:10 Expand -> width 960.
    /// </summary>
    public static bool IsWideViewport(Vector2 visible)
    {
        if (visible.Y <= 1f)
            return false;
        var maxWidth = WidescreenLayout.ContentHeight * 16f / 9f; // 600 * 16/9 = 1066.667
        return Mathf.Abs(visible.Y - WidescreenLayout.ContentHeight) <= 1.0f &&
               visible.X >= WidescreenLayout.ContentWidth - 1.0f &&
               visible.X <= maxWidth + 1.5f;
    }

    /// <summary>Widescreen setting ON and a 16:9-art-compatible logical viewport (height 600, width 800..1066.667).</summary>
    public static bool IsActive(Control owner)
    {
        if (owner == null || !owner.IsInsideTree())
            return false;
        if (!WidescreenLayout.IsWidescreenEnabled)
            return false;
        return IsWideViewport(WidescreenLayout.VisibleSize(owner));
    }

    /// <summary>
    /// Content-local origin for a centered 1066x600 wide element inside the 800x600 content
    /// root. v1.0.1: always -133 (it was only -133 for visible >= 1066 before): on a narrower
    /// screen the 1066-wide illustration is centered and both sides are cropped equally.
    /// </summary>
    public static Vector2 Origin1066(Control owner)
    {
        var visible = WidescreenLayout.VisibleSize(owner);
        var offset = WidescreenLayout.ContentOffset(visible);
        return new Vector2((visible.X - WideWidth) * 0.5f - offset.X, 0f);
    }

    // ---- the ONLY files read by the optional wide layer (native main-menu selector art) ----
    public static Texture2D? MainMenuSky() => Load("main_menu/selectorscreen_bg.png", 1066, 600);
    public static Texture2D? MainMenuLeft() => Load("main_menu/selectorscreen_bg_left.png", 609, 680);
    public static Texture2D? MainMenuRight() => Load("main_menu/selectorscreen_bg_right.png", 863, 560);

    /// <summary>
    /// r108: TitleScreen-only 16:9 illustration from the user-provided widescreen pack
    /// (title/titlescreen.jpg, 1066x600, byte-identical to the audited original). It is a
    /// re-composed full illustration, not padding and not a 9-slice source; it is drawn while
    /// the 16:9 setting is ON and the logical viewport is 600 high (width 800..1066.667: wider
    /// screens keep 1066 with black side bars, narrower screens crop the art's sides).
    /// Missing/wrong-size art returns null -> original 800 title centered on pure black.
    /// </summary>
    public static Texture2D? TitleBackground() => Load("title/titlescreen.jpg", 1066, 600);

    /// <summary>
    /// r106 MoreSettings 16:9 backdrop: horizontal 9-slice of the ORIGINAL 800x600
    /// Challenge_Background.jpg. The original outer frame, title stone bar and paper panel
    /// keep their structure across the wide page. No wide bitmap is written or loaded.
    /// </summary>
    public static bool DrawOriginalChallengeWide(CanvasItem canvas, Texture2D? original, Vector2 origin)
    {
        if (canvas == null || !IsChallengeBackdrop(original))
            return false;
        // v1.0.18: accept the original 800x600 bitmap and its derived integer-upscaled HD layer
        // (e.g. 3200x2400). The destination geometry stays the original 800x600 layout; only the
        // source rectangles are scaled, so the HD copy changes sharpness and nothing else.
        var width = original!.GetWidth();
        var scale = original.GetHeight() / 600f;
        var cap = ChallengeSliceCap;
        var sourceCap = cap * scale;
        var sourceMiddleWidth = (800f - 2f * cap) * scale; // 440 * scale
        var sourceHeight = 600f * scale;
        var middleWidth = WideWidth - 2f * cap;   // 706
        canvas.DrawTextureRectRegion(original,
            new Rect2(origin.X, origin.Y, cap, 600f), new Rect2(0f, 0f, sourceCap, sourceHeight), Colors.White);
        canvas.DrawTextureRectRegion(original,
            new Rect2(origin.X + cap, origin.Y, middleWidth, 600f),
            new Rect2(sourceCap, 0f, sourceMiddleWidth, sourceHeight), Colors.White);
        canvas.DrawTextureRectRegion(original,
            new Rect2(origin.X + WideWidth - cap, origin.Y, cap, 600f),
            new Rect2(width - sourceCap, 0f, sourceCap, sourceHeight), Colors.White);
        return true;
    }

    /// <summary>Original Challenge_Background 800x600 or an integer-scaled derived copy (3200x2400).</summary>
    public static bool IsChallengeBackdrop(Texture2D? texture)
    {
        if (texture == null)
            return false;
        var height = texture.GetHeight();
        return height >= 600 && height % 600 == 0 && texture.GetWidth() == (height / 600) * 800;
    }

    // ---------------------------------------------------------------------------------
    // r107: content-aligned horizontal slices of the ORIGINAL 800x600 page bitmaps.
    //
    // Same idea as DrawOriginalChallengeWide above (one original bitmap is cut into
    // horizontal bands; no wide-patch file, no wide bitmap is written, no soft side fill),
    // but the band boundaries are chosen from the page's own layout so that every panel,
    // grid, button stone, sketch and frame line stays at its original 800x600 pixel
    // column +133 (the centred content root). Only the plain paper bands just inside
    // the left/right frame are widened by 133 px each (800 -> 1066 at 16:9).
    // Each array is a flat knot list: srcX0,dstX0,srcX1,dstX1,...,800,1066.
    //   source x=0   -> dst 0    (left outer frame corner 1:1)
    //   source x=400 -> dst 533  (centre stays centre)
    //   source x=800 -> dst 1066 (right outer frame corner 1:1)
    // Every original structural coordinate x in the untouched middle maps to x+133,
    // exactly where the centred 800x600 content root draws its matching UI.
    // ---------------------------------------------------------------------------------
    public const string AlmanacWideKind = "original_almanac_bespoke_slices_1066";
    public const string AwardWideKind = "original_award_bespoke_slices_1066";

    // Paper band between the inner frame line and the brown panel (Index page).
    public static readonly float[] AlmanacIndexWideSlices =
        { 0f, 0f, 14f, 14f, 21f, 154f, 776f, 909f, 784f, 1050f, 800f, 1066f };
    // Paper band between the inner frame line and the seed grid / sunflower sketch (Plant page).
    public static readonly float[] AlmanacPlantWideSlices =
        { 0f, 0f, 16f, 16f, 24f, 157f, 776f, 909f, 784f, 1050f, 800f, 1066f };
    // Paper band between the inner frame line and the zombie sketch / window grid (Zombie page).
    // The sketch starts ~x36, so the measured low-edge paper band is [16..32].
    public static readonly float[] AlmanacZombieWideSlices =
        { 0f, 0f, 16f, 16f, 32f, 165f, 776f, 909f, 784f, 1050f, 800f, 1066f };
    // AwardScreen_Back: wide clean paper margins left and right of the title bar / card column.
    public static readonly float[] AwardWideSlices =
        { 0f, 0f, 40f, 40f, 70f, 203f, 690f, 823f, 760f, 1026f, 800f, 1066f };

    public static float[] AlmanacWideSlicesFor(AlmanacPage page) => page switch
    {
        AlmanacPage.Plants => AlmanacPlantWideSlices,
        AlmanacPage.Zombies => AlmanacZombieWideSlices,
        _ => AlmanacIndexWideSlices,
    };

    /// <summary>
    /// r107: draws one original 800x600 bitmap across the full 1066x600 wide page using its
    /// horizontal band knot list. 'origin' is the content-local top-left of the wide page
    /// (-133,0 at 16:9 inside the centred 800x600 root). Returns false when the caller should
    /// draw the original 1:1 page instead (4:3, missing/wrong-sized texture, invalid knots).
    /// </summary>
    public static bool DrawOriginalWideSlices(CanvasItem canvas, Texture2D? original, Vector2 origin,
        float[]? knots)
    {
        if (canvas == null || original == null || knots == null || knots.Length < 4 ||
            original.GetWidth() != 800 || original.GetHeight() != 600)
            return false;
        for (var i = 0; i + 3 < knots.Length; i += 2)
        {
            var sx0 = knots[i]; var dx0 = knots[i + 1];
            var sx1 = knots[i + 2]; var dx1 = knots[i + 3];
            if (sx1 <= sx0 || dx1 <= dx0 || sx0 < 0f || sx1 > 800f)
                return false;
        }
        if (Mathf.Abs(knots[^2] - 800f) > 0.01f || Mathf.Abs(knots[^1] - WideWidth) > 0.01f)
            return false;
        // Verification invariant: the original page centre (x=400) must land on the wide
        // centre (533), the same mapping the centred content root + MoreSettings use.
        if (Mathf.Abs(MapWideSliceX(knots, 400f) - 533f) > 0.01f)
            return false;
        for (var i = 0; i + 3 < knots.Length; i += 2)
        {
            var sx0 = knots[i]; var dx0 = knots[i + 1];
            var sx1 = knots[i + 2]; var dx1 = knots[i + 3];
            canvas.DrawTextureRectRegion(original,
                new Rect2(origin.X + dx0, origin.Y, dx1 - dx0, WideHeight),
                new Rect2(sx0, 0f, sx1 - sx0, 600f), Colors.White);
        }
        return true;
    }

    /// <summary>Source X -> destination X for a flat knot list (linear inside each band).</summary>
    public static float MapWideSliceX(float[] knots, float sourceX)
    {
        if (knots == null || knots.Length < 4)
            return sourceX;
        for (var i = 0; i + 3 < knots.Length; i += 2)
        {
            var sx0 = knots[i]; var dx0 = knots[i + 1];
            var sx1 = knots[i + 2]; var dx1 = knots[i + 3];
            if (sourceX <= sx1 || i + 5 >= knots.Length)
            {
                if (sx1 <= sx0)
                    return dx0;
                return dx0 + (sourceX - sx0) * (dx1 - dx0) / (sx1 - sx0);
            }
        }
        return sourceX;
    }

    /// <summary>r107 Almanac 16:9: original Almanac_IndexBack / PlantBack / ZombieBack stretched
    /// horizontally to 1066x600 by its content-aligned paper-band slices. No ambient wash.</summary>
    public static bool DrawOriginalAlmanacWide(CanvasItem canvas, AlmanacPage page, Texture2D? original,
        Vector2 origin) => DrawOriginalWideSlices(canvas, original, origin, AlmanacWideSlicesFor(page));

    /// <summary>r107 AwardScreen 16:9: original AwardScreen_Back.jpg widened to 1066x600 by its
    /// own paper-band slices. Title bar / card / text / packet / button stay centred.</summary>
    public static bool DrawOriginalAwardWide(CanvasItem canvas, Texture2D? original, Vector2 origin) =>
        DrawOriginalWideSlices(canvas, original, origin, AwardWideSlices);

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
            // v1.0.3: StartupPreloader enumerates this whole directory asynchronously and stores
            // decoded wide art in the shared raw cache. Keep validating the published dimensions
            // here, but reuse the already-uploaded Texture2D on first use.
            if (AssetCache.TryGetTexture(full, out var shared))
            {
                if (shared.GetWidth() != expectedWidth || shared.GetHeight() != expectedHeight)
                {
                    Cache[relative] = null;
                    NoteOnce($"wrong dimensions {relative}: got {shared.GetWidth()}x{shared.GetHeight()} expected {expectedWidth}x{expectedHeight}");
                    return null;
                }
                Cache[relative] = shared;
                GD.Print($"WIDESCREEN art loaded {relative} {expectedWidth}x{expectedHeight}");
                return shared;
            }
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
            AssetCache.StoreTexture(full, texture);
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
