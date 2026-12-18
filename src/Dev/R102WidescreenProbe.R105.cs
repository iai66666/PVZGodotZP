using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

/// <summary>
/// r106 real-window widescreen probe (replaces the r105 expectations):
///   menu / more / more1920 : Options hosts the More Settings stone button; MoreSettingsPage is
///                            a normal non-draggable page drawn from the ORIGINAL 800x600
///                            Challenge_Background (1:1 at 4:3, horizontal 9-slice at 16:9).
///   level                  : pause Options has Restart / Main Menu / More Settings stacked
///                            original stone buttons; More Settings opens the same normal page.
///   cam / hud              : original 1400px stage backgrounds again (r104 camera clamps).
///   almanac / almanacmenu  : original 800x600 Almanac page centered 1:1 over dim ambient
///                            wings made at runtime from the same original bitmap.
/// r108: the optional wide-art directory is audited to contain ONLY the three native main-menu
/// images plus the Title-only 1066x600 illustration (title/titlescreen.jpg).
/// </summary>
public partial class R102WidescreenProbe
{
    private static int TrackIndex(System.Collections.Generic.IReadOnlyList<string> names, string name)
    {
        for (var i = 0; i < names.Count; i++)
            if (string.Equals(names[i], name, StringComparison.OrdinalIgnoreCase))
                return i;
        return -1;
    }

    private static Rect2 StaticRect(Type type, string name)
    {
        var field = type.GetField(name, F) ?? throw new Exception("missing static rect " + name);
        return (Rect2)(field.GetValue(null) ?? default(Rect2));
    }

    private async Task PressEscapeAsync()
    {
        GetViewport().PushInput(new InputEventKey
        {
            Keycode = Key.Escape, PhysicalKeycode = Key.Escape, Pressed = true,
        }, true);
        await NextFrame();
        GetViewport().PushInput(new InputEventKey
        {
            Keycode = Key.Escape, PhysicalKeycode = Key.Escape, Pressed = false,
        }, true);
        await Frames(4);
    }

    /// <summary>r108: only the three native main-menu images + the Title-only wide illustration
    /// may live in widescreen_16x9 (every other page keeps original art / runtime slices).</summary>
    private void CheckWideArtWhitelist()
    {
        var root = WidescreenArt.RootPath;
        var dirs = Directory.Exists(root)
            ? Directory.GetDirectories(root).Select(d => Path.GetFileName(d) ?? "").OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray()
            : Array.Empty<string>();
        var images = Directory.Exists(root)
            ? Directory.GetFiles(root, "*", SearchOption.AllDirectories)
                .Where(f => f.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase))
                .Select(f => Path.GetRelativePath(root, f).Replace('\\', '/').ToLowerInvariant())
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray()
            : Array.Empty<string>();
        var expected = new[]
        {
            "main_menu/selectorscreen_bg.png",
            "main_menu/selectorscreen_bg_left.png",
            "main_menu/selectorscreen_bg_right.png",
            "title/titlescreen.jpg",
        };
        Check("r108 wide-art directory contains ONLY main_menu (3 native SelectorScreen images) + title (1066x600 illustration)",
            dirs.SequenceEqual(new[] { "main_menu", "title" }) && images.SequenceEqual(expected),
            $"dirs=[{string.Join(",", dirs)}] images=[{string.Join(",", images)}]");
        var t = typeof(WidescreenArt);
        var removed = new[] { "AlmanacBackground", "AwardBackground", "SharedPageBackground", "LevelBackground" };
        Check("r108 WidescreenArt: only TitleBackground is restored; no loader/API for almanac/award/shared-page/level wide-patch art",
            removed.All(n => t.GetMethod(n, F) == null) && t.GetMethod("TitleBackground", F) != null,
            string.Join(",", removed.Where(n => t.GetMethod(n, F) != null)));
        // Read the file as a plain Image here so the whitelist check never populates the
        // WidescreenArt cache (OFF/4:3 runs still assert loaded=0).
        var titleWidePath = Path.Combine(root, "title", "titlescreen.jpg");
        var titleWideImage = File.Exists(titleWidePath) ? Image.LoadFromFile(titleWidePath) : null;
        Check("r108 title wide illustration is the audited 1066x600 image (local, optional, not a 9-slice)",
            titleWideImage != null && titleWideImage.GetWidth() == 1066 && titleWideImage.GetHeight() == 600 &&
            t.GetMethod("TitleBackground", F) != null && WidescreenArt.TitleWideKind == "pack_titlescreen_1066x600",
            $"size={titleWideImage?.GetSize()} exists={File.Exists(titleWidePath)}");
        var asm = typeof(SelectorMenuScreen).Assembly;
        Check("r106 obsolete MoreSettingsOverlay / MoreSettingsButton types are removed",
            asm.GetType("PVZGodotZP.UI.Menus.MoreSettingsOverlay") == null &&
            asm.GetType("PVZGodotZP.UI.Menus.MoreSettingsButton") == null);
        Check("r106 MoreSettingsPage has no DialogDrag state / offset / API",
            typeof(MoreSettingsPage).GetField("_dialogDrag", F) == null &&
            typeof(MoreSettingsPage).GetField("DialogDragOffset", F) == null &&
            typeof(MoreSettingsPage).GetField("DialogDragging", F) == null &&
            typeof(MoreSettingsPage).GetProperty("DialogDragOffset", F) == null &&
            typeof(MoreSettingsPage).GetProperty("DialogDragging", F) == null);
        Check("r106 no standalone MoreSettingsButton property or field on SelectorMenuScreen",
            typeof(SelectorMenuScreen).GetProperty("MoreSettingsButton", F) == null &&
            typeof(SelectorMenuScreen).GetField("_moreSettingsButton", F) == null);
    }

    // ------------------------------------------------------------------ r106: main menu Options + wide selector
    private async Task RunMenuV105Async()
    {
        var startWindow = DisplayServer.WindowGetSize();
        var startWide = MenuSettings.Widescreen16x9;
        var startOff = !startWide;
        var visible = GetViewport().GetVisibleRect().Size;
        GD.Print($"R102 MENU r106 start window={startWindow} wide={startWide} visible={visible} {WidescreenLayout.DescribeState()}");
        CheckWideArtWhitelist();
        var menu = GD.Load<PackedScene>("res://src/Scenes/MainMenu.tscn")?.Instantiate<SelectorMenuScreen>()
                   ?? throw new Exception("MainMenu.tscn missing");
        AddChild(menu);
        var idle = await WaitUntil(() => Raw(menu, "_phase")?.ToString() == "Idle", 5000);
        Check("menu r106 reaches Idle", idle, $"phase={Raw(menu, "_phase")}");
        await Frames(5);
        await Shot(startWide ? $"menu_on_{DisplayServer.WindowGetSize().X}_v106" : "menu_off_800_v106");
        visible = GetViewport().GetVisibleRect().Size;
        var rootOffset = WidescreenLayout.ContentOffset(visible);
        var menuBackdrop = GetTree().Root.GetNodeOrNull<WidescreenBackdrop>("WidescreenBackdrop");

        Check("r105/r106: no fake side stage/HUD layer on the main menu",
            GetTree().Root.GetNodeOrNull("WidescreenStage") == null && menuBackdrop != null &&
            menuBackdrop.GetNodeOrNull("SideHud") == null && menuBackdrop.GetNodeOrNull("Hud") == null);
        Check("r105/r106: content root at layout offset, 800x600; clip true only at 4:3",
            Near(menu.Position, rootOffset) && Near(menu.Size, new Vector2(800f, 600f)) && menu.ClipContents == startOff,
            $"pos={menu.Position} size={menu.Size} clip={menu.ClipContents} offset={rootOffset}");
        Check("r105/r106: wide selector variant active iff real 16:9 and the three native menu files exist",
            menu.SelectorArtIsWide == !startOff && (startOff || menu.WideSelectorDefinition != null),
            $"wideActive={menu.SelectorArtIsWide} setting={MenuSettings.Widescreen16x9} {WidescreenArt.Describe()}");
        Check("r106: no standalone More Settings button node on the main menu (entry lives only inside Options)",
            menu.GetNodeOrNull("MoreSettingsButton") == null && menu.GetNodeOrNull("MoreSettingsPage") == null);
        var sky = menu.GetNodeOrNull<TextureRect>("Sky");
        var original = menu.OriginalSelectorDefinition;
        if (!startOff)
        {
            var wide = menu.WideSelectorDefinition!;
            Check("r105/r106 ON: native wide art selected, r104 blurred menu backdrop removed",
                menuBackdrop != null && (bool)(Raw(menuBackdrop, "_black") ?? false) &&
                !(bool)(Raw(menuBackdrop, "_feather") ?? true) && Raw(menuBackdrop, "_blurTexture") == null,
                $"black={Raw(menuBackdrop, "_black")} feather={Raw(menuBackdrop, "_feather")} blur={(Raw(menuBackdrop, "_blurTexture") != null)}");
            Check("r105/r106 ON: wide SelectorScreen keeps 20fps / 48 tracks / 706 frames (not the 12fps recompile)",
                MathF.Abs(wide.Fps - 20f) < 0.001f && wide.Tracks.Count == 48 && wide.TimelineFrames == 706 &&
                MathF.Abs(original.Fps - 20f) < 0.001f && original.Tracks.Count == 48,
                $"wide fps={wide.Fps} tracks={wide.Tracks.Count} timeline={wide.TimelineFrames}; original fps={original.Fps} tracks={original.Tracks.Count}");
            var bg = wide.FindTrack("SelectorScreen_BG")!;
            var left = wide.FindTrack("SelectorScreen_BG_Left")!;
            Check("r106 ON: only BG x=-133 sx=sy=1 and BG_Left x=-133 changed for every frame",
                bg.Frames.All(f => MathF.Abs(f.X + 133f) < 0.001f && MathF.Abs(f.Sx - 1f) < 0.001f && MathF.Abs(f.Sy - 1f) < 0.001f) &&
                left.Frames.All(f => MathF.Abs(f.X + 133f) < 0.001f) &&
                bg.Frames.Zip(original.FindTrack("SelectorScreen_BG")!.Frames, (a, b) => MathF.Abs(a.Y - b.Y) < 0.001f && a.Image == b.Image).All(v => v));
            Check("r106 ON: other 46 tracks untouched (BG_Center/BG_Right are original instances/images)",
                ReferenceEquals(wide.FindTrack("SelectorScreen_BG_Center"), original.FindTrack("SelectorScreen_BG_Center")) &&
                ReferenceEquals(wide.FindTrack("SelectorScreen_BG_Right"), original.FindTrack("SelectorScreen_BG_Right")) &&
                wide.Tracks.Where((t, i) => t.Name is not ("SelectorScreen_BG" or "SelectorScreen_BG_Left")).All(t => ReferenceEquals(t, original.FindTrack(t.Name))));
            Check("r106 ON: 3 wide symbols remapped; BG_Center stays original 720x350",
                wide.GetTexture("IMAGE_REANIM_SELECTORSCREEN_BG")?.Texture.GetSize() == new Vector2(1066f, 600f) &&
                wide.GetTexture("IMAGE_REANIM_SELECTORSCREEN_BG_LEFT")?.Texture.GetSize() == new Vector2(609f, 680f) &&
                wide.GetTexture("IMAGE_REANIM_SELECTORSCREEN_BG_RIGHT")?.Texture.GetSize() == new Vector2(863f, 560f) &&
                ReferenceEquals(wide.GetTexture("IMAGE_REANIM_SELECTORSCREEN_BG_CENTER")?.Texture,
                    original.GetTexture("IMAGE_REANIM_SELECTORSCREEN_BG_CENTER")?.Texture));
            Check("r106 ON: BuildSky native 1066x600 at content (-133,0) (no 800 StretchMode.Scale squeeze)",
                sky != null && sky.Texture.GetSize() == new Vector2(1066f, 600f) && Near(sky.Position, new Vector2(-133f, 0f)) &&
                Near(sky.Size, new Vector2(1066f, 600f)), $"sky={(sky != null ? sky.Position + "/" + sky.Size : "null")}");
            var background = Raw(menu, "_background") as ReanimPlayer;
            var foreground = Raw(menu, "_menu") as ReanimPlayer;
            var centerT = background?.GetTrackTransform("SelectorScreen_BG_Center").Origin ?? new Vector2(-999, -999);
            var leftT = background?.GetTrackTransform("SelectorScreen_BG_Left").Origin ?? new Vector2(-999, -999);
            var rightT = foreground?.GetTrackTransform("SelectorScreen_BG_Right").Origin ?? new Vector2(-999, -999);
            Check("r106 ON: idle transforms Center(80,250) Left(-133,-79.8) Right(71,41)",
                Near(centerT, new Vector2(80f, 250f), 0.25f) && Near(leftT, new Vector2(-133f, -79.8f), 0.25f) && Near(rightT, new Vector2(71f, 41f), 0.25f),
                $"center={centerT} left={leftT} right={rightT}");
            var bgTracks = background?.GetVisibleTrackNames() ?? new System.Collections.Generic.List<string>();
            var fgTracks = foreground?.GetVisibleTrackNames() ?? new System.Collections.Generic.List<string>();
            Check("r106 ON: z order sky -> clouds -> Center -> Left -> Right (draw nodes + track order)",
                background != null && foreground != null && sky != null &&
                sky.GetIndex() < background.GetIndex() && background.GetIndex() < foreground.GetIndex() &&
                TrackIndex(bgTracks, "SelectorScreen_BG_Center") >= 0 && TrackIndex(bgTracks, "SelectorScreen_BG_Left") > TrackIndex(bgTracks, "SelectorScreen_BG_Center") &&
                fgTracks.Contains("SelectorScreen_BG_Right") && !fgTracks.Contains("SelectorScreen_BG_Left") && !fgTracks.Contains("SelectorScreen_BG_Center"));
        }
        else
        {
            Check("r106 OFF 4:3: original selector definition kept; original sky rect 800x600 at (0,0)",
                !menu.SelectorArtIsWide && sky != null && sky.Texture.GetSize() == new Vector2(100f, 75f) &&
                Near(sky.Position, Vector2.Zero) && Near(sky.Size, new Vector2(800f, 600f)) &&
                MenuSettings.Widescreen16x9 == false);
            Check("r106 OFF 4:3: no wide image is read at all (strict Widescreen16x9 && real 16:9 gate)",
                WidescreenArt.Describe().Contains("loaded=0", StringComparison.Ordinal), WidescreenArt.Describe());
            Check("r106 OFF 4:3: r104 blur fallback state still built (never rendered at offset 0)",
                menuBackdrop != null && Raw(menuBackdrop, "_blurTexture") is Texture2D &&
                (bool)(Raw(menuBackdrop, "_feather") ?? false) && !(bool)(Raw(menuBackdrop, "_black") ?? true));
        }

        Call(menu, "OpenOptions");
        await Frames(4);
        var options = Raw(menu, "_options") as OptionsOverlay;
        Check("r106: main-menu OptionsOverlay still opens", options != null && GodotObject.IsInstanceValid(options));
        if (options == null) return;
        Check("r106: 16:9 row removed from OptionsOverlay (no WidescreenCheckboxRect field)",
            typeof(OptionsOverlay).GetField("WidescreenCheckboxRect", F) == null);
        Check("r106: Options has the original-stone More Settings button at 295,378 209x46 (same size as pause buttons)",
            OptionsOverlay.MoreSettingsButtonRect == new Rect2(295f, 378f, 209f, 46f) &&
            typeof(OptionsOverlay).GetField("MoreSettingsButtonRect", F) != null,
            $"rect={OptionsOverlay.MoreSettingsButtonRect}");
        Check("r106: Options More Settings button does not intersect the 4 rows, sliders, OK slab or panel title drag area",
            !OptionsOverlay.MoreSettingsButtonRect.Intersects(new Rect2(387f, 172f, 135f, 40f)) &&
            !OptionsOverlay.MoreSettingsButtonRect.Intersects(new Rect2(387f, 204f, 135f, 40f)) &&
            !OptionsOverlay.MoreSettingsButtonRect.Intersects(new Rect2(471f, 241f, 46f, 45f)) &&
            !OptionsOverlay.MoreSettingsButtonRect.Intersects(new Rect2(472f, 277f, 46f, 45f)) &&
            !OptionsOverlay.MoreSettingsButtonRect.Intersects(new Rect2(218f, 432f, 360f, 100f)) &&
            OptionsOverlay.MoreSettingsButtonRect.End.Y <= 432f && OptionsOverlay.MoreSettingsButtonRect.Position.Y >= 322f);
        await Shot("menu_options_v106");
        var wideBefore = MenuSettings.Widescreen16x9;
        var oldRowCenter = rootOffset + new Vector2(494f, 346f);
        await ClickAsync(oldRowCenter);
        Check("r106: clicking the old 5th-row location in Options does not toggle 16:9 or move the dialog",
            MenuSettings.Widescreen16x9 == wideBefore && GodotObject.IsInstanceValid(options) &&
            Near(options.DialogDragOffset, Vector2.Zero) && !options.DialogDragging,
            $"wide={MenuSettings.Widescreen16x9} offset={options.DialogDragOffset} dragging={options.DialogDragging}");

        var accelBefore = MenuSettings.Acceleration3D;
        await ClickAsync(rootOffset + new Vector2(494f, 263f));
        Check("Options row 3D Acceleration still toggles", MenuSettings.Acceleration3D == !accelBefore);
        await ClickAsync(rootOffset + new Vector2(494f, 263f));
        Check("Options 3D Acceleration toggles back", MenuSettings.Acceleration3D == accelBefore);

        await PressAsync(rootOffset + new Vector2(260f, 80f));
        await MoveHeldAsync(rootOffset + new Vector2(320f, 110f));
        Check("Options title drag still works in local (60,30)", options.DialogDragging && Near(options.DialogDragOffset, new Vector2(60f, 30f)),
            $"offset={options.DialogDragOffset} dragging={options.DialogDragging}");
        await ReleaseAsync();
        await Shot("menu_options_v106_dragged");
        await ClickAsync(rootOffset + options.DialogDragOffset + new Vector2(494f, 263f));
        Check("Options shifted 3D checkbox still hits after drag", MenuSettings.Acceleration3D == !accelBefore &&
            Near(options.DialogDragOffset, new Vector2(60f, 30f)));
        await ClickAsync(rootOffset + options.DialogDragOffset + new Vector2(494f, 263f));
        Check("Options shifted 3D checkbox toggles back after drag", MenuSettings.Acceleration3D == accelBefore);

        // r106: the Options More Settings stone button is shifted with the dragged dialog and opens the page.
        await ClickAsync(rootOffset + options.DialogDragOffset + OptionsOverlay.MoreSettingsButtonRect.GetCenter());
        await Frames(5);
        var page = menu.ActiveMoreSettings;
        Check("r106: shifted Options More Settings stone opens the normal page; Options closes",
            page != null && GodotObject.IsInstanceValid(page) && menu.IsMoreSettingsOpen() &&
            Raw(menu, "_options") == null && Near(page.Position, Vector2.Zero) && Near(page.Size, new Vector2(800f, 600f)),
            $"page={(page != null)} root={(Raw(menu, "_options") != null)}");
        if (page == null) return;
        Check("r106: main-menu page background is original 800 Challenge at 4:3 / original 9-slice at 16:9",
            page.BackgroundKind == (startOff ? "original_800" : WidescreenArt.ChallengeWideKind) &&
            Raw(page, "_originalChallenge") is Texture2D challenge && challenge.GetSize() == new Vector2(800f, 600f),
            $"kind={page.BackgroundKind} orig={(Raw(page, "_originalChallenge") as Texture2D)?.GetSize()}");
        Check("r106: MoreSettingsPage position is content-local zero and stays there after a blank press-move",
            Near(page.Position, Vector2.Zero) && Near(menu.Position, rootOffset));
        await PressAsync(rootOffset + new Vector2(250f, 180f));
        await MoveHeldAsync(rootOffset + new Vector2(310f, 210f));
        Check("r106: pressing title/blank on MoreSettingsPage does NOT drag the page or root",
            Near(page.Position, Vector2.Zero) && Near(menu.Position, rootOffset) &&
            menu.IsMoreSettingsOpen() && page.BackgroundKind == (startOff ? "original_800" : WidescreenArt.ChallengeWideKind));
        await ReleaseAsync();
        await Frames(2);
        await Shot("menu_options_more_page_v106");
        await ClickAsync(rootOffset + MoreSettingsPage.BackButtonRect.GetCenter());
        await Frames(5);
        var optionsAfterBack = Raw(menu, "_options") as OptionsOverlay;
        Check("r106: page Back closes it and returns to a fresh Options dialog at offset zero",
            !menu.IsMoreSettingsOpen() && !GodotObject.IsInstanceValid(page) &&
            optionsAfterBack != null && GodotObject.IsInstanceValid(optionsAfterBack) &&
            Near(optionsAfterBack.DialogDragOffset, Vector2.Zero),
            $"open={menu.IsMoreSettingsOpen()} options={(optionsAfterBack != null)}");
        if (optionsAfterBack == null) return;
        await ClickAsync(rootOffset + optionsAfterBack.DialogDragOffset + new Vector2(398f, 482f));
        await Frames(3);
        Check("r106: Options original OK button still closes after the More Settings round trip",
            !GodotObject.IsInstanceValid(optionsAfterBack) && Raw(menu, "_options") == null && !menu.IsMoreSettingsOpen());
        var cfg = ConfigText();
        Check("r106: menu_settings.cfg keeps video keys and Options never changes widescreen16x9",
            cfg.Contains(startWide ? "widescreen16x9=true" : "widescreen16x9=false", StringComparison.OrdinalIgnoreCase) &&
            cfg.Contains("acceleration3d=", StringComparison.OrdinalIgnoreCase) &&
            cfg.Contains("fullscreen=", StringComparison.OrdinalIgnoreCase), cfg.Replace("\n", " "));
    }

    // ------------------------------------------------------------------ r106: Options -> More Settings page (800 OFF -> ON -> OFF ...)
    private async Task RunMoreSettingsAsync()
    {
        GD.Print($"R102 MORE r106 start window={DisplayServer.WindowGetSize()} {WidescreenLayout.DescribeState()}");
        CheckWideArtWhitelist();
        var menu = GD.Load<PackedScene>("res://src/Scenes/MainMenu.tscn")?.Instantiate<SelectorMenuScreen>()
                   ?? throw new Exception("MainMenu.tscn missing");
        AddChild(menu);
        var idle = await WaitUntil(() => Raw(menu, "_phase")?.ToString() == "Idle", 5000);
        Check("more r106: menu reaches Idle at 4:3 OFF (800x600)", idle && !MenuSettings.Widescreen16x9 &&
            Near(GetViewport().GetVisibleRect().Size, new Vector2(800f, 600f)), $"{WidescreenLayout.DescribeState()}");
        await Frames(5);
        await Shot("more_menu_off_800x600_v106");
        Check("r106: menu only has no standalone More Settings button node",
            menu.GetNodeOrNull("MoreSettingsButton") == null && !menu.IsMoreSettingsOpen());

        Call(menu, "OpenOptions");
        await Frames(4);
        var options = Raw(menu, "_options") as OptionsOverlay;
        Check("r106 4:3: Options opens and shows the original-stone More Settings entry in its lower blank area",
            options != null && GodotObject.IsInstanceValid(options) &&
            OptionsOverlay.MoreSettingsButtonRect == new Rect2(295f, 378f, 209f, 46f));
        if (options == null) return;
        await Shot("more_menu_options_off_800x600");
        await ClickAsync(OptionsOverlay.MoreSettingsButtonRect.GetCenter());
        await Frames(5);
        var page = menu.ActiveMoreSettings;
        Check("r106 4:3: real click on Options' More Settings opens MoreSettingsPage; Options is gone",
            menu.IsMoreSettingsOpen() && page != null && GodotObject.IsInstanceValid(page) &&
            Raw(menu, "_options") == null, $"open={menu.IsMoreSettingsOpen()}");
        if (page == null) return;
        Check("more r106/r107/r109: page is data-driven with rows widescreen16x9, hdTextures, bigSun, autoCollect",
            page.SettingRowCount == 4 && page.FirstSettingRowId == "widescreen16x9" &&
            page.LastSettingRowId == "autoCollect" &&
            MoreSettingsPage.WidescreenCheckboxRect == new Rect2(471f, 162f, 46f, 45f) &&
            MoreSettingsPage.HdTexturesCheckboxRect == new Rect2(471f, 212f, 46f, 45f) &&
            MoreSettingsPage.BigSunCheckboxRect == new Rect2(471f, 262f, 46f, 45f) &&
            MoreSettingsPage.AutoCollectCheckboxRect == new Rect2(471f, 312f, 46f, 45f) &&
            MoreSettingsPage.HotkeysButtonRect == new Rect2(295f, 372f, 209f, 46f),
            $"rows={page.SettingRowCount} last={page.LastSettingRowId}");
        Check("more r106 4:3: page draws original 800 Challenge_Background.jpg at 1:1 (not a wide-patch image)",
            page.BackgroundKind == "original_800" &&
            Raw(page, "_originalChallenge") is Texture2D origBg && origBg.GetSize() == new Vector2(800f, 600f) &&
            WidescreenArt.Describe().Contains("loaded=0", StringComparison.Ordinal),
            $"kind={page.BackgroundKind} size={(Raw(page, "_originalChallenge") as Texture2D)?.GetSize()} {WidescreenArt.Describe()}");
        Check("more r106 4:3: page root remains content-local (0,0), selector root still (0,0)",
            Near(page.Position, Vector2.Zero) && Near(page.Size, new Vector2(800f, 600f)) && Near(menu.Position, Vector2.Zero));
        await Shot("more_settings_off_800x600_v106");

        await PressAsync(new Vector2(250f, 180f));
        await MoveHeldAsync(new Vector2(310f, 210f));
        Check("more r106: blank/title press-move on the 4:3 page is not a drag; page and menu stay put",
            Near(page.Position, Vector2.Zero) && Near(menu.Position, Vector2.Zero) && menu.IsMoreSettingsOpen() &&
            page.BackgroundKind == "original_800");
        await ReleaseAsync();
        await Frames(2);
        Check("more r106: page has no DialogDrag members",
            typeof(MoreSettingsPage).GetField("_dialogDrag", F) == null &&
            typeof(MoreSettingsPage).GetProperty("DialogDragOffset", F) == null);

        await ClickAsync(MoreSettingsPage.BackButtonRect.GetCenter());
        await Frames(5);
        var optionsBack = Raw(menu, "_options") as OptionsOverlay;
        Check("more r106 4:3: Back closes page and returns to Options at offset zero; menu state is still OFF",
            !menu.IsMoreSettingsOpen() && !GodotObject.IsInstanceValid(page) && optionsBack != null &&
            GodotObject.IsInstanceValid(optionsBack) && Near(optionsBack.DialogDragOffset, Vector2.Zero) &&
            !MenuSettings.Widescreen16x9 && Near(menu.Position, Vector2.Zero) && !menu.SelectorArtIsWide,
            $"open={menu.IsMoreSettingsOpen()} options={(optionsBack != null)}");
        if (optionsBack == null) return;
        await ClickAsync(OptionsOverlay.MoreSettingsButtonRect.GetCenter());
        await Frames(5);
        page = menu.ActiveMoreSettings;
        Check("more r106 4:3: Options entry opens the page again after Back", page != null);
        if (page == null) return;
        Check("more r106/r109: 4-row checkbox column (471,162/212/262/312,46,45) + Back slab unchanged (218,432,360,100)",
            MoreSettingsPage.WidescreenCheckboxRect == new Rect2(471f, 162f, 46f, 45f) &&
            MoreSettingsPage.HdTexturesCheckboxRect == new Rect2(471f, 212f, 46f, 45f) &&
            MoreSettingsPage.BigSunCheckboxRect == new Rect2(471f, 262f, 46f, 45f) &&
            MoreSettingsPage.AutoCollectCheckboxRect == new Rect2(471f, 312f, 46f, 45f) &&
            MoreSettingsPage.BackButtonRect == new Rect2(218f, 432f, 360f, 100f));

        var rowCenter = MoreSettingsPage.WidescreenCheckboxRect.GetCenter();
        await PressAsync(rowCenter);
        await Frames(8);
        Check("more r106: checkbox press toggles 16:9 ON, persists cfg and applies immediately",
            MenuSettings.Widescreen16x9 && ConfigText().Contains("widescreen16x9=true", StringComparison.OrdinalIgnoreCase), ConfigText().Replace("\n", " "));
        Check("more r106: 4:3 800x600 window grew to 1280x720", DisplayServer.WindowGetSize() == new Vector2I(1280, 720), $"window={DisplayServer.WindowGetSize()}");
        Check("more r106: after ON visible=1066x600, content root at (133,0), page still open and alive",
            Near(GetViewport().GetVisibleRect().Size, new Vector2(1066f, 600f)) && Near(menu.Position, new Vector2(133f, 0f)) &&
            menu.IsMoreSettingsOpen() && GodotObject.IsInstanceValid(page), $"{WidescreenLayout.DescribeState()} pos={menu.Position}");
        Check("more r106: toggle press does not offset the page (normal page, position zero)",
            Near(page.Position, Vector2.Zero) && menu.IsMoreSettingsOpen());
        await ReleaseAsync();
        await Frames(4);
        Check("more r106 ON: background is the ORIGINAL 800x600 Challenge widened by 9-slice (outer frame + title bar + paper)",
            page.BackgroundKind == WidescreenArt.ChallengeWideKind &&
            Raw(page, "_originalChallenge") is Texture2D challengeOn && challengeOn.GetSize() == new Vector2(800f, 600f),
            $"kind={page.BackgroundKind} orig={(Raw(page, "_originalChallenge") as Texture2D)?.GetSize()}");
        Check("more r106 ON: no wide-patch bitmap was loaded for this page (only main_menu selector files)",
            WidescreenArt.Describe().Contains("loaded=3", StringComparison.Ordinal) &&
            WidescreenArt.Describe().Contains("main_menu/selectorscreen_bg.png", StringComparison.Ordinal) &&
            !WidescreenArt.Describe().Contains("challenge", StringComparison.OrdinalIgnoreCase) &&
            !WidescreenArt.Describe().Contains("almanac", StringComparison.OrdinalIgnoreCase),
            WidescreenArt.Describe());
        Check("more r106 ON: heading/row stay in centered 800 content (same checkbox rect; root 133, page local 0)",
            MoreSettingsPage.WidescreenCheckboxRect == new Rect2(471f, 162f, 46f, 45f) &&
            Near(menu.Position, new Vector2(133f, 0f)) && Near(page.Position, Vector2.Zero),
            $"row={MoreSettingsPage.WidescreenCheckboxRect} menuPos={menu.Position} pagePos={page.Position}");
        var skyAfterOn = menu.GetNodeOrNull<TextureRect>("Sky");
        var backdropAfterOn = GetTree().Root.GetNodeOrNull<WidescreenBackdrop>("WidescreenBackdrop");
        Check("more r106 ON: underlying selector immediately rebuilt as native wide variant (no reload)",
            menu.SelectorArtIsWide && !menu.ClipContents && skyAfterOn != null &&
            skyAfterOn.Texture.GetSize() == new Vector2(1066f, 600f) && Near(skyAfterOn.Position, new Vector2(-133f, 0f)),
            $"wide={menu.SelectorArtIsWide} clip={menu.ClipContents} sky={(skyAfterOn != null ? skyAfterOn.Position + "/" + skyAfterOn.Size : "null")}");
        Check("more r106 ON: no r104 blurred menu behind the native wide selector",
            backdropAfterOn != null && (bool)(Raw(backdropAfterOn, "_black") ?? false) &&
            !(bool)(Raw(backdropAfterOn, "_feather") ?? true) && Raw(backdropAfterOn, "_blurTexture") == null);
        await Shot("more_settings_on_1280x720_v106");

        var wideOffset = WidescreenLayout.ContentOffset(GetViewport().GetVisibleRect().Size);
        await PressAsync(wideOffset + new Vector2(250f, 180f));
        await MoveHeldAsync(wideOffset + new Vector2(310f, 210f));
        Check("more r106 ON: blank/title press-move does NOT drag the wide page (still local zero, root 133)",
            Near(page.Position, Vector2.Zero) && Near(menu.Position, new Vector2(133f, 0f)) &&
            menu.IsMoreSettingsOpen() && page.BackgroundKind == WidescreenArt.ChallengeWideKind,
            $"page={page.Position} menu={menu.Position}");
        await ReleaseAsync();
        await Frames(3);
        await Shot("more_settings_on_no_drag_1280x720_v106");

        await PressAsync(wideOffset + rowCenter);
        await Frames(8);
        await ReleaseAsync();
        await Frames(4);
        Check("more r106: shifted click ON->OFF persists false and returns view to 800x600 at root (0,0)",
            !MenuSettings.Widescreen16x9 && ConfigText().Contains("widescreen16x9=false", StringComparison.OrdinalIgnoreCase) &&
            Near(GetViewport().GetVisibleRect().Size, new Vector2(800f, 600f)) && Near(menu.Position, Vector2.Zero) &&
            DisplayServer.WindowGetSize() == new Vector2I(1280, 720),
            $"{WidescreenLayout.DescribeState()} window={DisplayServer.WindowGetSize()}");
        Check("more r106 OFF: page stays open and switches back to original 800 background at local zero",
            menu.IsMoreSettingsOpen() && page.BackgroundKind == "original_800" && Near(page.Position, Vector2.Zero) &&
            !menu.SelectorArtIsWide && menu.ClipContents && Near(menu.Position, Vector2.Zero),
            $"kind={page.BackgroundKind} wide={menu.SelectorArtIsWide} clip={menu.ClipContents}");
        var skyAfterOff = menu.GetNodeOrNull<TextureRect>("Sky");
        Check("more r106 OFF: selector restored to original 800 sky at (0,0); no external menu button returns",
            skyAfterOff != null && skyAfterOff.Texture.GetSize() == new Vector2(100f, 75f) &&
            Near(skyAfterOff.Position, Vector2.Zero) && Near(skyAfterOff.Size, new Vector2(800f, 600f)) &&
            menu.GetNodeOrNull("MoreSettingsButton") == null,
            $"sky={(skyAfterOff != null ? skyAfterOff.Position + "/" + skyAfterOff.Size : "null")}");
        await Shot("more_settings_off_again_1280x720_v106");

        // OFF -> ON again while the 1280x720 window stays, logically 800x600 at content origin.
        await PressAsync(rowCenter);
        await Frames(8);
        await ReleaseAsync();
        await Frames(4);
        Check("more r106: OFF->ON again at 1280x720 window (logical 1066x600, root 133) and page stays open",
            MenuSettings.Widescreen16x9 && Near(GetViewport().GetVisibleRect().Size, new Vector2(1066f, 600f)) &&
            Near(menu.Position, new Vector2(133f, 0f)) && menu.IsMoreSettingsOpen() && menu.SelectorArtIsWide &&
            Near(page.Position, Vector2.Zero) && page.BackgroundKind == WidescreenArt.ChallengeWideKind);
        if (!GodotObject.IsInstanceValid(page)) return;
        // Restore OFF for the Escape test / final state.
        await PressAsync(new Vector2(133f, 0f) + rowCenter);
        await Frames(8);
        await ReleaseAsync();
        await Frames(4);
        Check("more r106: toggled back OFF; page remains open normal page at local zero",
            !MenuSettings.Widescreen16x9 && Near(GetViewport().GetVisibleRect().Size, new Vector2(800f, 600f)) &&
            Near(menu.Position, Vector2.Zero) && menu.IsMoreSettingsOpen() && Near(page.Position, Vector2.Zero));

        await PressEscapeAsync();
        var optionsAfterEsc = Raw(menu, "_options") as OptionsOverlay;
        Check("more r106: Escape closes the page and returns to Options (not a dialog); menu stays OFF at 4:3",
            !menu.IsMoreSettingsOpen() && !GodotObject.IsInstanceValid(page) &&
            optionsAfterEsc != null && GodotObject.IsInstanceValid(optionsAfterEsc) &&
            optionsAfterEsc.DialogDragOffset == Vector2.Zero &&
            !MenuSettings.Widescreen16x9 && ConfigText().Contains("widescreen16x9=false", StringComparison.OrdinalIgnoreCase) &&
            Near(GetViewport().GetVisibleRect().Size, new Vector2(800f, 600f)) && Near(menu.Position, Vector2.Zero) &&
            !menu.SelectorArtIsWide && menu.ClipContents, $"{WidescreenLayout.DescribeState()}");
        if (optionsAfterEsc == null) return;
        await ClickAsync(optionsAfterEsc.DialogDragOffset + new Vector2(398f, 482f));
        await Frames(4);
        Check("more r106: OK closes the returned Options; no standalone More Settings entry is visible on the menu",
            Raw(menu, "_options") == null && !menu.IsMoreSettingsOpen() &&
            menu.GetNodeOrNull("MoreSettingsButton") == null && Near(menu.Position, Vector2.Zero));
    }

    // ------------------------------------------------------------------ r106: real 1920x1080 ON flow
    private async Task RunMore1920Async()
    {
        var menu = GD.Load<PackedScene>("res://src/Scenes/MainMenu.tscn")?.Instantiate<SelectorMenuScreen>()
                   ?? throw new Exception("MainMenu.tscn missing");
        AddChild(menu);
        var idle = await WaitUntil(() => Raw(menu, "_phase")?.ToString() == "Idle", 5000);
        Check("more1920 r106: menu Idle with config ON at a real 1920x1080 window",
            idle && MenuSettings.Widescreen16x9 && DisplayServer.WindowGetSize() == new Vector2I(1920, 1080) &&
            Near(GetViewport().GetVisibleRect().Size, new Vector2(1066f, 600f)) &&
            Near(menu.Position, new Vector2(133f, 0f)) && menu.SelectorArtIsWide,
            $"window={DisplayServer.WindowGetSize()} visible={GetViewport().GetVisibleRect().Size} {WidescreenLayout.DescribeState()}");
        await Frames(6);
        var shot = await Shot("menu_on_1920x1080_v106");
        Check("more1920 r106: raw window capture is 1920x1080 (native wide menu, not resampled)",
            shot != null && shot.GetWidth() == 1920 && shot.GetHeight() == 1080,
            $"shot={(shot != null ? shot.GetWidth() + "x" + shot.GetHeight() : "null")}");
        Check("more1920 r106: no standalone More Settings button on the native wide menu",
            menu.GetNodeOrNull("MoreSettingsButton") == null);

        Call(menu, "OpenOptions");
        await Frames(5);
        var options = Raw(menu, "_options") as OptionsOverlay;
        Check("more1920 r106: Options opens at root 133 with the original-stone More Settings entry at (295,378,209,46)",
            options != null && GodotObject.IsInstanceValid(options) &&
            OptionsOverlay.MoreSettingsButtonRect == new Rect2(295f, 378f, 209f, 46f));
        if (options == null) return;
        await Shot("menu_options_on_1920x1080_v106");
        await ClickAsync(menu.Position + OptionsOverlay.MoreSettingsButtonRect.GetCenter());
        await Frames(6);
        var page = menu.ActiveMoreSettings;
        Check("more1920 r106: real click opens normal page; original 9-slice wide backdrop; root 133/page 0",
            page != null && menu.IsMoreSettingsOpen() && page.BackgroundKind == WidescreenArt.ChallengeWideKind &&
            Near(page.Position, Vector2.Zero) && Near(menu.Position, new Vector2(133f, 0f)),
            $"open={menu.IsMoreSettingsOpen()} kind={page?.BackgroundKind}");
        if (page == null) return;
        await Shot("more_settings_on_1920x1080_v106");
        await PressAsync(menu.Position + MoreSettingsPage.WidescreenCheckboxRect.GetCenter());
        await Frames(8);
        await ReleaseAsync();
        await Frames(5);
        Check("more1920 r106: 16:9 ON->OFF at 1920x1080 window keeps window, logical view 800x600, original 800 page",
            !MenuSettings.Widescreen16x9 && DisplayServer.WindowGetSize() == new Vector2I(1920, 1080) &&
            Near(GetViewport().GetVisibleRect().Size, new Vector2(800f, 600f)) && Near(menu.Position, Vector2.Zero) &&
            menu.IsMoreSettingsOpen() && page.BackgroundKind == "original_800" && !menu.SelectorArtIsWide &&
            Near(page.Position, Vector2.Zero),
            $"{WidescreenLayout.DescribeState()} window={DisplayServer.WindowGetSize()} kind={page.BackgroundKind}");
        await Shot("more_settings_off_at_1920x1080_window_v106");
        await ClickAsync(MoreSettingsPage.BackButtonRect.GetCenter());
        await Frames(5);
        var optionsBack = Raw(menu, "_options") as OptionsOverlay;
        Check("more1920 r106: Back at 4:3 closes page and returns to Options; menu is original 800, clip true",
            !menu.IsMoreSettingsOpen() && !GodotObject.IsInstanceValid(page) && optionsBack != null &&
            GodotObject.IsInstanceValid(optionsBack) && Near(optionsBack.DialogDragOffset, Vector2.Zero) &&
            !menu.SelectorArtIsWide && menu.ClipContents);
        if (optionsBack == null) return;
        await ClickAsync(new Vector2(398f, 482f));
        await Frames(5);
        Check("more1920 r106: OK closes Options; no standalone entry is visible on the restored 4:3 menu",
            Raw(menu, "_options") == null && !menu.IsMoreSettingsOpen() &&
            menu.GetNodeOrNull("MoreSettingsButton") == null && Near(menu.Position, Vector2.Zero));
        await Shot("menu_off_at_1920x1080_window_v106");
    }

    // ------------------------------------------------------------------ r106: in-level pause Options + normal page
    private async Task RunLevelV105Async()
    {
        var startWide = MenuSettings.Widescreen16x9;
        var startWindow = DisplayServer.WindowGetSize();
        GD.Print($"R102 LEVEL r106 start window={startWindow} wide={startWide} {WidescreenLayout.DescribeState()}");
        var level = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")?.Instantiate<LevelScene>()
                    ?? throw new Exception("LevelScene.tscn missing");
        SetRaw(level, "_levelId", "1-1");
        SetRaw(level, "_seed", 12345u);
        AddChild(level);
        var battle = await WaitUntil(() =>
        {
            var rt = Raw(level, "_runtime");
            return rt != null && rt.GetType().GetProperty("Phase")?.GetValue(rt)?.ToString() == "Battle";
        }, 6000);
        Check("level r106: 1-1 reaches Battle", battle, $"phase={Prop(Raw(level, "_runtime"), "Phase")}");
        await Frames(8);
        Check("level r106: the old 5th (16:9) pause option fields/methods stay removed",
            typeof(LevelScene).GetField("OptionsWidescreenCheckRect", F) == null &&
            typeof(LevelScene).GetMethod("ToggleWidescreen", F) == null &&
            typeof(LevelScene).GetMethod("DrawWidescreenCheckbox", F) == null);
        Check("level r106: original stage backgrounds restored (no wide StageBackdrop path)",
            typeof(LevelScene).GetMethod("StageBackdrop", F) == null &&
            typeof(WidescreenArt).GetMethod("LevelBackground", F) == null);
        Call(level, "SetPaused", true, false);
        await Frames(4);
        Check("level r106: pause Options panel opens (paused, no pause dialog)",
            (bool)(Raw(level, "_paused") ?? false) && !(bool)(Raw(level, "_pauseDialog") ?? false));
        var rootOffset = WidescreenLayout.ContentOffset(GetViewport().GetVisibleRect().Size);
        var wideBefore = MenuSettings.Widescreen16x9;
        var restartRect = StaticRect(typeof(LevelScene), "PauseRestartRect");
        var mainRect = StaticRect(typeof(LevelScene), "PauseMainMenuRect");
        var moreRect = StaticRect(typeof(LevelScene), "PauseMoreSettingsRect");
        var backRect = StaticRect(typeof(LevelScene), "PauseBackToGameRect");
        Check("level r106: pause Options stacks three identical 209x46 original stone buttons Restart/MainMenu/MoreSettings",
            restartRect == new Rect2(295f, 303f, 209f, 46f) && mainRect == new Rect2(295f, 342f, 209f, 46f) &&
            moreRect == new Rect2(295f, 381f, 209f, 46f) && restartRect.Size == mainRect.Size && mainRect.Size == moreRect.Size,
            $"restart={restartRect} main={mainRect} more={moreRect}");
        Check("level r106: the three buttons fit between unchanged 4 rows and original Back slab (no overlap with rows/Back)",
            backRect == new Rect2(218f, 432f, 360f, 100f) &&
            !restartRect.Intersects(new Rect2(471f, 226f, 46f, 45f)) &&
            !restartRect.Intersects(new Rect2(472f, 257f, 46f, 45f)) && !moreRect.Intersects(backRect) &&
            moreRect.End.Y <= backRect.Position.Y, $"moreEnd={moreRect.End.Y} backTop={backRect.Position.Y}");
        await Shot("level_pause_options_v106");

        await PressAsync(rootOffset + new Vector2(260f, 80f));
        await MoveHeldAsync(rootOffset + new Vector2(320f, 110f));
        Check("level r106: pause Options panel title drags by local (60,30) (original DialogDrag retained in Options)",
            level.PauseOptionsDragging && Near(level.PauseOptionsDragOffset, new Vector2(60f, 30f)),
            $"offset={level.PauseOptionsDragOffset} dragging={level.PauseOptionsDragging}");
        await ReleaseAsync();
        await Shot("level_pause_options_v106_dragged");

        var accelBefore = MenuSettings.Acceleration3D;
        await ClickAsync(rootOffset + level.PauseOptionsDragOffset + new Vector2(494f, 248f));
        Check("level r106: shifted 3D Acceleration still toggles", MenuSettings.Acceleration3D == !accelBefore &&
            Near(level.PauseOptionsDragOffset, new Vector2(60f, 30f)));
        await ClickAsync(rootOffset + level.PauseOptionsDragOffset + new Vector2(494f, 248f));
        Check("level r106: shifted 3D Acceleration toggles back", MenuSettings.Acceleration3D == accelBefore);

        await ClickAsync(rootOffset + level.PauseOptionsDragOffset + moreRect.GetCenter());
        await Frames(6);
        var page = level.ActiveMoreSettingsPage;
        Check("level r106: shifted More Settings stone opens the normal MoreSettingsPage (not a drag dialog); paused stays",
            page != null && GodotObject.IsInstanceValid(page) && level.IsMoreSettingsPageOpen &&
            (bool)(Raw(level, "_paused") ?? false) && Near(level.PauseOptionsDragOffset, new Vector2(60f, 30f)) &&
            Near(page.Position, Vector2.Zero) && Near(page.Size, new Vector2(800f, 600f)),
            $"page={(page != null)} offset={level.PauseOptionsDragOffset} paused={Raw(level, "_paused")}");
        if (page == null) return;
        Check("level r106: in-level page background is original Challenge 800 at 4:3 / original 9-slice at 16:9",
            page.BackgroundKind == (startWide ? WidescreenArt.ChallengeWideKind : "original_800") &&
            Raw(page, "_originalChallenge") is Texture2D challenge && challenge.GetSize() == new Vector2(800f, 600f),
            $"kind={page.BackgroundKind} orig={(Raw(page, "_originalChallenge") as Texture2D)?.GetSize()}");
        await Shot("level_pause_more_settings_v106");

        await PressAsync(rootOffset + new Vector2(250f, 180f));
        await MoveHeldAsync(rootOffset + new Vector2(310f, 210f));
        Check("level r106: blank press-move on the in-level MoreSettings page does not drag it/level",
            Near(page.Position, Vector2.Zero) && Near(level.Position, rootOffset) &&
            (bool)(Raw(level, "_paused") ?? false) && level.IsMoreSettingsPageOpen);
        await ReleaseAsync();
        await Frames(2);

        var rowCenter = MoreSettingsPage.WidescreenCheckboxRect.GetCenter();
        if (startWide)
        {
            await PressAsync(rootOffset + rowCenter);
            await Frames(8);
            await ReleaseAsync();
            await Frames(4);
            Check("level r106: toggle ON->OFF inside pause page: page stays open at local zero, level root 0, original 800 bg",
                !MenuSettings.Widescreen16x9 && Near(GetViewport().GetVisibleRect().Size, new Vector2(800f, 600f)) &&
                Near(level.Position, Vector2.Zero) && level.IsMoreSettingsPageOpen && Near(page.Position, Vector2.Zero) &&
                page.BackgroundKind == "original_800" && (bool)(Raw(level, "_paused") ?? false),
                $"{WidescreenLayout.DescribeState()} pos={level.Position} kind={page.BackgroundKind}");
            await PressAsync(rowCenter);
            await Frames(8);
            await ReleaseAsync();
            await Frames(4);
            Check("level r106: toggle OFF->ON back inside pause page: logical 1066 root 133, page stays open, 9-slice bg",
                MenuSettings.Widescreen16x9 && Near(GetViewport().GetVisibleRect().Size, new Vector2(1066f, 600f)) &&
                Near(level.Position, new Vector2(133f, 0f)) && level.IsMoreSettingsPageOpen && Near(page.Position, Vector2.Zero) &&
                page.BackgroundKind == WidescreenArt.ChallengeWideKind && (bool)(Raw(level, "_paused") ?? false),
                $"{WidescreenLayout.DescribeState()} pos={level.Position} kind={page.BackgroundKind}");
        }
        else
        {
            await PressAsync(rowCenter);
            await Frames(8);
            await ReleaseAsync();
            await Frames(4);
            Check("level r106: toggle OFF->ON inside 4:3 pause page: window grows 1280x720, logical 1066 root 133, 9-slice bg",
                MenuSettings.Widescreen16x9 && DisplayServer.WindowGetSize() == new Vector2I(1280, 720) &&
                Near(GetViewport().GetVisibleRect().Size, new Vector2(1066f, 600f)) && Near(level.Position, new Vector2(133f, 0f)) &&
                level.IsMoreSettingsPageOpen && Near(page.Position, Vector2.Zero) &&
                page.BackgroundKind == WidescreenArt.ChallengeWideKind && (bool)(Raw(level, "_paused") ?? false),
                $"{WidescreenLayout.DescribeState()} window={DisplayServer.WindowGetSize()} pos={level.Position} kind={page.BackgroundKind}");
            await PressAsync(new Vector2(133f, 0f) + rowCenter);
            await Frames(8);
            await ReleaseAsync();
            await Frames(4);
            Check("level r106: toggle ON->OFF back inside pause page: view 800 root 0 page stays open at zero, original bg",
                !MenuSettings.Widescreen16x9 && Near(GetViewport().GetVisibleRect().Size, new Vector2(800f, 600f)) &&
                Near(level.Position, Vector2.Zero) && level.IsMoreSettingsPageOpen && Near(page.Position, Vector2.Zero) &&
                page.BackgroundKind == "original_800" && (bool)(Raw(level, "_paused") ?? false),
                $"{WidescreenLayout.DescribeState()} pos={level.Position} kind={page.BackgroundKind}");
        }
        await Shot("level_pause_more_settings_after_toggle_v106");
        await ClickAsync(rootOffset + MoreSettingsPage.BackButtonRect.GetCenter());
        await Frames(5);
        Check("level r106: page Back closes it and returns to the paused Options at its previous (60,30) offset; state restored",
            !level.IsMoreSettingsPageOpen && !GodotObject.IsInstanceValid(page) && (bool)(Raw(level, "_paused") ?? false) &&
            Near(level.PauseOptionsDragOffset, new Vector2(60f, 30f)) && MenuSettings.Widescreen16x9 == wideBefore &&
            Near(level.Position, rootOffset) && ConfigText().Contains(wideBefore ? "widescreen16x9=true" : "widescreen16x9=false", StringComparison.OrdinalIgnoreCase),
            $"{WidescreenLayout.DescribeState()} offset={level.PauseOptionsDragOffset} paused={Raw(level, "_paused")} pos={level.Position}");
        Check("level r106: 16:9 setting is untouched by pause Options (moved to More Settings page only)", MenuSettings.Widescreen16x9 == wideBefore);
        await Shot("level_pause_options_after_more_back_v106");
        if (startWide)
        {
            var pausedBefore = (bool)(Raw(level, "_paused") ?? false);
            await ClickAsync(new Vector2(30f, 300f));
            Check("level r106: empty side-band click does nothing to level state",
                pausedBefore == (bool)(Raw(level, "_paused") ?? false) && MenuSettings.Widescreen16x9 == wideBefore &&
                !level.IsMoreSettingsPageOpen);
        }
    }

    // ------------------------------------------------------------------ r106: original 1400px level art + r104 camera clamps
    private async Task RunCamV105Async()
    {
        CheckWideArtWhitelist();
        var level = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")?.Instantiate<LevelScene>()
                    ?? throw new Exception("LevelScene.tscn missing");
        SetRaw(level, "_levelId", "1-1");
        SetRaw(level, "_seed", 12345u);
        SetRaw(level, "_startTick", 100);
        AddChild(level);
        await Frames(4);
        var visible = GetViewport().GetVisibleRect().Size;
        Check("cam r106: widescreen ON at 1280x720 after apply", MenuSettings.Widescreen16x9 && Near(visible, new Vector2(1066f, 600f)) &&
            Near(WidescreenLayout.ContentOffset(visible), new Vector2(133f, 0f)), WidescreenLayout.DescribeState());
        Check("cam r106: wide StageBackdrop removed; original 1400px stage art is in use again",
            typeof(LevelScene).GetMethod("StageBackdrop", F) == null &&
            typeof(WidescreenArt).GetMethod("LevelBackground", F) == null &&
            WidescreenArt.Describe().Contains("loaded=0", StringComparison.Ordinal), WidescreenArt.Describe());
        var rt = Raw(level, "_runtime")!;
        float RawCamera() => (float)(rt.GetType().GetProperty("CameraX")?.GetValue(rt) ?? float.NaN);
        var halfW = WidescreenLayout.ContentOffset(GetViewport().GetVisibleRect().Size).X;
        var raw100 = RawCamera();
        var cam100 = (float)(Prop(level, "StageCameraX") ?? float.NaN);
        Check("cam r106: intro tick~100 raw CameraX is still -220 (runtime untouched)", MathF.Abs(raw100 + 220f) < 2f, $"raw={raw100}");
        Check("cam r106: StageCameraX clamps -220 -> -220+half (original 1400px background covers screen left edge)",
            MathF.Abs(cam100 - (-220f + halfW)) < 0.05f, $"stageCam={cam100} half={halfW}");
        Check("cam r106: stage origin (offsetX-cam) sits at the original texture's left edge, no fill gap",
            MathF.Abs(-220f - cam100 + halfW) < 0.05f, $"origin={-220f - cam100}");
        await Shot("cam_intro_left_clamped_v106");
        Call(rt, "SeekTo", 2500);
        await Frames(2);
        var rawMid = RawCamera();
        var camMid = (float)(Prop(level, "StageCameraX") ?? float.NaN);
        // r107: the 16:9 display camera is no longer Mathf.Clamp(raw); it evaluates the same
        // keyframe times/easing with the keyframe X values remapped into [-220+half, 380-half].
        var expectedMidRemap = (-220f + halfW) + (600f - 2f * halfW) * ((rawMid + 220f) / 600f);
        Check("cam r107: mid pan is the keyframe-X remap (same smoothing over covered range), not the raw value clamp",
            MathF.Abs(camMid - expectedMidRemap) < 0.08f && MathF.Abs(rawMid - camMid) > 0.3f &&
            camMid > (-220f + halfW) - 0.2f && camMid < (800f + halfW - 380f) + 0.2f,
            $"raw={rawMid} stageCam={camMid} remapExpected={expectedMidRemap}");
        Call(rt, "SeekTo", 3500);
        await Frames(3);
        var raw3500 = RawCamera();
        var cam3500 = (float)(Prop(level, "StageCameraX") ?? float.NaN);
        Check("cam r106: intro tick~3500 raw CameraX is still 380", MathF.Abs(raw3500 - 380f) < 3f, $"raw={raw3500}");
        var expectedRightClamp = -220f - (800f + halfW - 1400f);
        Check("cam r106: StageCameraX clamps 380 -> 247 (original background right edge = screen right)",
            MathF.Abs(cam3500 - expectedRightClamp) < 0.05f, $"stageCam={cam3500} expected={expectedRightClamp}");
        Check("cam r106: stage right edge = (800+O) exactly at the 1400px texture right edge",
            MathF.Abs(-220f - cam3500 + 1400f - (800f + halfW)) < 0.05f, $"right={-220f - cam3500 + 1400f}");
        var entityRoot = (Node2D)Raw(level, "_entityRoot")!;
        Check("cam r106: actor root uses the same clamped camera", MathF.Abs(entityRoot.Position.X + cam3500) < 0.05f,
            $"entityRoot.X={entityRoot.Position.X} cam={cam3500}");
        await Shot("cam_intro_right_clamped_v106");
        var shiftRight = (float)(Call(level, "StageShiftFor", 220f) ?? float.NaN);
        var originAfterShift = -220f - cam3500 + shiftRight;
        // r107: at the remapped right-end camera (247) the background starts at the texture's
        // right-edge limit, so the full raw 0..220 board shift fits without a value clamp.
        Check("cam r107: board shift at the remapped right-end camera fits fully (220) and stays within the 1400px art",
            MathF.Abs(shiftRight - 220f) < 0.05f &&
            originAfterShift >= (800f + halfW - 1400f) - 0.1f && originAfterShift <= -halfW + 0.1f,
            $"shift={shiftRight} originAfter={originAfterShift}");
    }

    // ------------------------------------------------------------------ r107: original Almanac widened by content-aligned horizontal slices (in-level)
    private async Task RunAlmanacWideAsync()
    {
        var level = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")?.Instantiate<LevelScene>()
                    ?? throw new Exception("LevelScene.tscn missing");
        SetRaw(level, "_levelId", "1-1");
        SetRaw(level, "_seed", 12345u);
        AddChild(level);
        var reached = await WaitUntil(() =>
        {
            var ph = Prop(Raw(level, "_runtime"), "Phase")?.ToString();
            return ph == "Battle" || ph == "Chooser";
        }, 6000);
        Check("almanac r107: 1-1 reaches gameplay (Battle, or unlocked-profile Chooser)", reached,
            $"phase={Prop(Raw(level, "_runtime"), "Phase")}");
        await Frames(8);
        var opened = (bool)(Call(level, "OpenInLevelAlmanac", "r107-probe", null, -1) ?? false);
        Check("almanac r107: opens in-level for the unlocked profile fixture", opened,
            $"inLevelAlmanacOpen={Raw(level, "_inLevelAlmanacOpen")} protocolLevel={UserProfileStore.LoadOrCreate().Level}");
        await Frames(10);
        var launcher = Raw(level, "_almanacLauncher");
        var overlay = Prop(launcher, "Overlay") as AlmanacOverlay;
        Check("almanac r107: overlay alive; content root still 800x600@(133,0); board frozen",
            overlay != null && (bool)(Raw(level, "_inLevelAlmanacOpen") ?? false) && Near(level.Position, new Vector2(133f, 0f)),
            $"open={Raw(level, "_inLevelAlmanacOpen")} pos={level.Position} overlay={overlay != null}");
        if (overlay == null) return;
        var wideLayer = Raw(overlay, "_layerWideBack") as AlmanacDrawLayer;
        var backLayer = Raw(overlay, "_layerBack") as AlmanacDrawLayer;
        var orig = Call(overlay, "CurrentOriginalBackground") as Texture2D;
        Check("almanac r107 Index: original 800x600 Almanac_IndexBack is the page bitmap; no wide-patch almanac file / blur API",
            overlay.Page == AlmanacPage.Index && orig != null && orig.GetSize() == new Vector2(800f, 600f) &&
            WidescreenArt.Describe().Contains("loaded=0", StringComparison.Ordinal) &&
            typeof(WidescreenArt).GetMethod("AlmanacBackground", F) == null &&
            typeof(WidescreenArt).GetMethod("SoftAmbientFromOriginal", F) == null &&
            Raw(overlay, "_layerAmbient") == null && Raw(overlay, "_ambientCache") == null,
            $"orig={orig?.GetSize()} {WidescreenArt.Describe()}");
        Check("almanac r107 Index: widened original back layer visible at content (-133,0) 1066x600, below the unchanged 800x600 content layers",
            wideLayer != null && wideLayer.Visible && (bool)(Prop(overlay, "IsWideBackdropActive") ?? false) &&
            Near(wideLayer.Position, new Vector2(-133f, 0f)) && Near(wideLayer.Size, new Vector2(1066f, 600f)) &&
            wideLayer.GetIndex() < backLayer!.GetIndex() && backLayer.Visible &&
            Near(backLayer.Position, Vector2.Zero) && Near(backLayer.Size, new Vector2(800f, 600f)),
            $"widePos={wideLayer?.Position} size={wideLayer?.Size} active={Prop(overlay, "IsWideBackdropActive")}");
        Check("almanac r107 Index: horizontal slices are centre-preserving original-800 bands (400->533, structures keep their original column +133)",
            WidescreenArt.AlmanacIndexWideSlices.Length == 12 &&
            MathF.Abs(WidescreenArt.MapWideSliceX(WidescreenArt.AlmanacIndexWideSlices, 0f)) < 0.01f &&
            MathF.Abs(WidescreenArt.MapWideSliceX(WidescreenArt.AlmanacIndexWideSlices, 400f) - 533f) < 0.01f &&
            MathF.Abs(WidescreenArt.MapWideSliceX(WidescreenArt.AlmanacIndexWideSlices, 800f) - 1066f) < 0.01f &&
            MathF.Abs(WidescreenArt.MapWideSliceX(WidescreenArt.AlmanacIndexWideSlices, 23f) - 156f) < 0.01f &&
            MathF.Abs(WidescreenArt.MapWideSliceX(WidescreenArt.AlmanacIndexWideSlices, 394f) - 527f) < 0.01f &&
            MathF.Abs(WidescreenArt.MapWideSliceX(WidescreenArt.AlmanacIndexWideSlices, 410f) - 543f) < 0.01f &&
            MathF.Abs(WidescreenArt.MapWideSliceX(WidescreenArt.AlmanacIndexWideSlices, 771f) - 904f) < 0.01f,
            $"400->{WidescreenArt.MapWideSliceX(WidescreenArt.AlmanacIndexWideSlices, 400f)} 23->{WidescreenArt.MapWideSliceX(WidescreenArt.AlmanacIndexWideSlices, 23f)}");
        Check("almanac r107: centred original content overlay stays (0,0,800x600); grid/button/hit rects untouched",
            Near(overlay.Position, Vector2.Zero) && Near(overlay.Size, new Vector2(800f, 600f)) &&
            AlmanacOverlay.PlantsButtonRect == new Rect2(130f, 345f, 156f, 42f) &&
            AlmanacOverlay.ZombiesButtonRect == new Rect2(487f, 345f, 210f, 48f) &&
            Near(overlay.SeedPosition(overlay.Catalog.GetPlant(overlay.VisibleSeeds[0])!), new Vector2(26f, 92f)));
        await Shot("level_almanac_index_wide_1280");
        var pausedBefore = (bool)(Raw(level, "_paused") ?? false);
        await ClickAsync(new Vector2(30f, 300f));
        Check("almanac r107: side-band click still ignored while open",
            pausedBefore == (bool)(Raw(level, "_paused") ?? false) && (bool)(Raw(level, "_inLevelAlmanacOpen") ?? false));

        overlay.ShowPage(AlmanacPage.Plants);
        await Frames(10);
        var origPlants = Call(overlay, "CurrentOriginalBackground") as Texture2D;
        Check("almanac r107 Plants: original 800x600 Almanac_PlantBack; widened slices keep every seed-grid column on its original x+133",
            overlay.Page == AlmanacPage.Plants && wideLayer!.Visible && origPlants != null && origPlants.GetSize() == new Vector2(800f, 600f) &&
            backLayer != null && Near(backLayer.Position, Vector2.Zero) &&
            WidescreenArt.Describe().Contains("loaded=0", StringComparison.Ordinal) &&
            MathF.Abs(WidescreenArt.MapWideSliceX(WidescreenArt.AlmanacPlantWideSlices, 26f) - 159f) < 0.01f &&
            MathF.Abs(WidescreenArt.MapWideSliceX(WidescreenArt.AlmanacPlantWideSlices, 390f) - 523f) < 0.01f &&
            MathF.Abs(WidescreenArt.MapWideSliceX(WidescreenArt.AlmanacPlantWideSlices, 400f) - 533f) < 0.01f &&
            MathF.Abs(WidescreenArt.MapWideSliceX(WidescreenArt.AlmanacPlantWideSlices, 459f) - 592f) < 0.01f &&
            MathF.Abs(WidescreenArt.MapWideSliceX(WidescreenArt.AlmanacPlantWideSlices, 776f) - 909f) < 0.01f &&
            MathF.Abs(WidescreenArt.MapWideSliceX(WidescreenArt.AlmanacPlantWideSlices, 784f) - 1050f) < 0.01f &&
            MathF.Abs(WidescreenArt.MapWideSliceX(WidescreenArt.AlmanacPlantWideSlices, 800f) - 1066f) < 0.01f,
            $"page={overlay.Page} orig={origPlants?.GetSize()} wideVis={wideLayer?.Visible} backPos={backLayer?.Position} loaded={WidescreenArt.Describe()} maps={WidescreenArt.MapWideSliceX(WidescreenArt.AlmanacPlantWideSlices, 26f):F2},{WidescreenArt.MapWideSliceX(WidescreenArt.AlmanacPlantWideSlices, 390f):F2},{WidescreenArt.MapWideSliceX(WidescreenArt.AlmanacPlantWideSlices, 400f):F2},{WidescreenArt.MapWideSliceX(WidescreenArt.AlmanacPlantWideSlices, 459f):F2},{WidescreenArt.MapWideSliceX(WidescreenArt.AlmanacPlantWideSlices, 783f):F2},{WidescreenArt.MapWideSliceX(WidescreenArt.AlmanacPlantWideSlices, 800f):F2}");
        await Shot("level_almanac_plants_wide_1280");

        overlay.ShowPage(AlmanacPage.Zombies);
        await Frames(10);
        var origZombies = Call(overlay, "CurrentOriginalBackground") as Texture2D;
        Check("almanac r107 Zombies: original 800x600 Almanac_ZombieBack; widened slices keep the window grid / sketch on original x+133",
            overlay.Page == AlmanacPage.Zombies && wideLayer!.Visible && origZombies != null && origZombies.GetSize() == new Vector2(800f, 600f) &&
            backLayer != null && Near(backLayer.Position, Vector2.Zero) &&
            WidescreenArt.Describe().Contains("loaded=0", StringComparison.Ordinal) &&
            MathF.Abs(WidescreenArt.MapWideSliceX(WidescreenArt.AlmanacZombieWideSlices, 32f) - 165f) < 0.01f &&
            MathF.Abs(WidescreenArt.MapWideSliceX(WidescreenArt.AlmanacZombieWideSlices, 36f) - 169f) < 0.01f &&
            MathF.Abs(WidescreenArt.MapWideSliceX(WidescreenArt.AlmanacZombieWideSlices, 784f) - 1050f) < 0.01f &&
            MathF.Abs(WidescreenArt.MapWideSliceX(WidescreenArt.AlmanacZombieWideSlices, 400f) - 533f) < 0.01f &&
            MathF.Abs(WidescreenArt.MapWideSliceX(WidescreenArt.AlmanacZombieWideSlices, 484f) - 617f) < 0.01f &&
            MathF.Abs(WidescreenArt.MapWideSliceX(WidescreenArt.AlmanacZombieWideSlices, 800f) - 1066f) < 0.01f,
            $"page={overlay.Page} orig={origZombies?.GetSize()} wideVis={wideLayer?.Visible} backPos={backLayer?.Position} maps={WidescreenArt.MapWideSliceX(WidescreenArt.AlmanacZombieWideSlices, 22f):F2},{WidescreenArt.MapWideSliceX(WidescreenArt.AlmanacZombieWideSlices, 400f):F2},{WidescreenArt.MapWideSliceX(WidescreenArt.AlmanacZombieWideSlices, 484f):F2},{WidescreenArt.MapWideSliceX(WidescreenArt.AlmanacZombieWideSlices, 800f):F2}");
        await Shot("level_almanac_zombies_wide_1280");
    }

    // ------------------------------------------------------------------ r107: original Almanac widened by content-aligned slices (main menu)
    private async Task RunAlmanacMenuAsync()
    {
        CheckWideArtWhitelist();
        var menu = GD.Load<PackedScene>("res://src/Scenes/MainMenu.tscn")?.Instantiate<SelectorMenuScreen>()
                   ?? throw new Exception("MainMenu.tscn missing");
        AddChild(menu);
        var idle = await WaitUntil(() => Raw(menu, "_phase")?.ToString() == "Idle", 5000);
        Check("almanacmenu r107: wide main menu idle and Almanac entry unlocked/visible",
            idle && menu.SelectorArtIsWide && menu.AlmanacButton != null && menu.AlmanacButton.Visible,
            $"phase={Raw(menu, "_phase")} wide={menu.SelectorArtIsWide} almanac={menu.AlmanacButton != null}");
        await Frames(6);
        var button = menu.AlmanacButton;
        if (button == null) return;
        await ClickAsync(menu.Position + button.Position + button.Size * 0.5f);
        await Frames(8);
        var overlay = menu.ActiveAlmanac;
        Check("almanacmenu r107: real click opens the centred Almanac from the native wide main menu",
            menu.IsAlmanacOverlayOpen() && overlay != null && Near(menu.Position, new Vector2(133f, 0f)),
            $"open={menu.IsAlmanacOverlayOpen()} pos={menu.Position}");
        if (overlay == null) return;
        var wideLayer = Raw(overlay, "_layerWideBack") as AlmanacDrawLayer;
        var backLayer = Raw(overlay, "_layerBack") as AlmanacDrawLayer;
        var orig = Call(overlay, "CurrentOriginalBackground") as Texture2D;
        Check("almanacmenu r107 Index: original 800 bitmap widened by content-aligned slices; no ambient/blur layer, no wide almanac file loaded",
            wideLayer != null && wideLayer.Visible && Near(wideLayer.Position, new Vector2(-133f, 0f)) &&
            Near(wideLayer.Size, new Vector2(1066f, 600f)) && wideLayer.GetIndex() < backLayer!.GetIndex() &&
            backLayer != null && Near(backLayer.Position, Vector2.Zero) &&
            orig != null && orig.GetSize() == new Vector2(800f, 600f) &&
            (bool)(Prop(overlay, "IsWideBackdropActive") ?? false) &&
            Raw(overlay, "_layerAmbient") == null && Raw(overlay, "_ambientCache") == null &&
            WidescreenArt.Describe().Contains("loaded=3", StringComparison.Ordinal) &&
            !WidescreenArt.Describe().Contains("almanac", StringComparison.OrdinalIgnoreCase),
            $"orig={orig?.GetSize()} {WidescreenArt.Describe()}");
        await Shot("menu_almanac_index_wide_1280");
        overlay.ShowPage(AlmanacPage.Plants);
        await Frames(10);
        await Shot("menu_almanac_plants_wide_1280");
        Check("almanacmenu r107 Plants: original PlantBack widened by its slices; content layer stays at (0,0) 800x600",
            wideLayer != null && wideLayer.Visible && overlay.Page == AlmanacPage.Plants &&
            (Call(overlay, "CurrentOriginalBackground") as Texture2D)?.GetSize() == new Vector2(800f, 600f) &&
            Near(backLayer!.Position, Vector2.Zero));
        overlay.ShowPage(AlmanacPage.Zombies);
        await Frames(10);
        await Shot("menu_almanac_zombies_wide_1280");
        Check("almanacmenu r107 Zombies: original ZombieBack widened by its slices; no wide almanac patch ever loaded",
            wideLayer != null && wideLayer.Visible && overlay.Page == AlmanacPage.Zombies &&
            (Call(overlay, "CurrentOriginalBackground") as Texture2D)?.GetSize() == new Vector2(800f, 600f) &&
            Near(backLayer!.Position, Vector2.Zero) &&
            WidescreenArt.Describe().Contains("loaded=3", StringComparison.Ordinal));
    }
}
