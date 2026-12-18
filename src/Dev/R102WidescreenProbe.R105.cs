using System;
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
/// r105 real-window probe updates:
///   menu       main-menu OptionsOverlay now has only the 4 original rows; 16:9 row removed.
///   more       new More Settings button/page (4:3 in-800 + 16:9 right-band), migrated 16:9
///              row toggle, immediate apply, cfg persistence, drag/shifted hit, Back close,
///              native wide SelectorScreen variant (20fps/48 tracks/only 2 tracks+3 symbols).
///   cam/hud    wide 1666x600 stage backgrounds apply original offsetX-133; original camera
///              and board shift now fit the full wide art (r104's 1400px clamp not needed).
///   almanac    in-level Index/Plants/Zombies wide 1066 backgrounds; almanacmenu same from menu.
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

    private static (Texture2D? Texture, float OffsetX, float OffsetY, bool Wide) ReadStageTuple(object? tuple)
    {
        if (tuple == null)
            return (null, 0f, 0f, false);
        var type = tuple.GetType();
        return (type.GetField("Item1")?.GetValue(tuple) as Texture2D,
            (float)(type.GetField("Item2")?.GetValue(tuple) ?? 0f),
            (float)(type.GetField("Item3")?.GetValue(tuple) ?? 0f),
            (bool)(type.GetField("Item4")?.GetValue(tuple) ?? false));
    }

    // ------------------------------------------------------------------ r105: Options 4-row regression
    private async Task RunMenuV105Async()
    {
        var startWindow = DisplayServer.WindowGetSize();
        var startWide = MenuSettings.Widescreen16x9;
        var startOff = !startWide;
        var visible = GetViewport().GetVisibleRect().Size;
        GD.Print($"R102 MENU v105 start window={startWindow} wide={startWide} visible={visible} {WidescreenLayout.DescribeState()}");
        var menu = GD.Load<PackedScene>("res://src/Scenes/MainMenu.tscn")?.Instantiate<SelectorMenuScreen>()
                   ?? throw new Exception("MainMenu.tscn missing");
        AddChild(menu);
        var idle = await WaitUntil(() => Raw(menu, "_phase")?.ToString() == "Idle", 5000);
        Check("menu v105 reaches Idle", idle, $"phase={Raw(menu, "_phase")}");
        await Frames(5);
        visible = GetViewport().GetVisibleRect().Size;
        var rootOffset = WidescreenLayout.ContentOffset(visible);
        var menuBackdrop = GetTree().Root.GetNodeOrNull<WidescreenBackdrop>("WidescreenBackdrop");

        Check("r105: no fake side stage/HUD layer on the main menu",
            GetTree().Root.GetNodeOrNull("WidescreenStage") == null && menuBackdrop != null &&
            menuBackdrop.GetNodeOrNull("SideHud") == null && menuBackdrop.GetNodeOrNull("Hud") == null);
        Check("r105: content root at layout offset, 800x600; clip true only at 4:3",
            Near(menu.Position, rootOffset) && Near(menu.Size, new Vector2(800f, 600f)) && menu.ClipContents == startOff,
            $"pos={menu.Position} size={menu.Size} clip={menu.ClipContents} offset={rootOffset}");
        Check("r105: wide selector variant active iff real 16:9 and wide layer present",
            menu.SelectorArtIsWide == !startOff && (startOff || menu.WideSelectorDefinition != null),
            $"wideActive={menu.SelectorArtIsWide} setting={MenuSettings.Widescreen16x9} {WidescreenArt.Describe()}");
        var sky = menu.GetNodeOrNull<TextureRect>("Sky");
        var original = menu.OriginalSelectorDefinition;
        if (!startOff)
        {
            var wide = menu.WideSelectorDefinition!;
            Check("r105 ON: native wide art selected, r104 blurred menu backdrop removed",
                menuBackdrop != null && (bool)(Raw(menuBackdrop, "_black") ?? false) &&
                !(bool)(Raw(menuBackdrop, "_feather") ?? true) && Raw(menuBackdrop, "_blurTexture") == null,
                $"black={Raw(menuBackdrop, "_black")} feather={Raw(menuBackdrop, "_feather")} blur={(Raw(menuBackdrop, "_blurTexture") != null)}");
            Check("r105 ON: wide SelectorScreen keeps 20fps / 48 tracks / 706 frames (not the 12fps recompile)",
                MathF.Abs(wide.Fps - 20f) < 0.001f && wide.Tracks.Count == 48 && wide.TimelineFrames == 706 &&
                MathF.Abs(original.Fps - 20f) < 0.001f && original.Tracks.Count == 48,
                $"wide fps={wide.Fps} tracks={wide.Tracks.Count} timeline={wide.TimelineFrames}; original fps={original.Fps} tracks={original.Tracks.Count}");
            var bg = wide.FindTrack("SelectorScreen_BG")!;
            var left = wide.FindTrack("SelectorScreen_BG_Left")!;
            Check("r105 ON: only BG x=-133 sx=sy=1 and BG_Left x=-133 changed for every frame",
                bg.Frames.All(f => MathF.Abs(f.X + 133f) < 0.001f && MathF.Abs(f.Sx - 1f) < 0.001f && MathF.Abs(f.Sy - 1f) < 0.001f) &&
                left.Frames.All(f => MathF.Abs(f.X + 133f) < 0.001f) &&
                bg.Frames.Zip(original.FindTrack("SelectorScreen_BG")!.Frames, (a, b) => MathF.Abs(a.Y - b.Y) < 0.001f && a.Image == b.Image).All(v => v),
                $"bg[0]=({bg.Frames[0].X},{bg.Frames[0].Sx},{bg.Frames[0].Sy}) left[0].X={left.Frames[0].X} leftYMatches={left.Frames.Zip(original.FindTrack("SelectorScreen_BG_Left")!.Frames, (a, b) => MathF.Abs(a.Y - b.Y) < 0.001f && a.Image == b.Image).All(v => v)}");
            Check("r105 ON: other 46 tracks untouched (BG_Center/BG_Right are original instances/images)",
                ReferenceEquals(wide.FindTrack("SelectorScreen_BG_Center"), original.FindTrack("SelectorScreen_BG_Center")) &&
                ReferenceEquals(wide.FindTrack("SelectorScreen_BG_Right"), original.FindTrack("SelectorScreen_BG_Right")) &&
                wide.Tracks.Where((t, i) => t.Name is not ("SelectorScreen_BG" or "SelectorScreen_BG_Left")).All(t => ReferenceEquals(t, original.FindTrack(t.Name))));
            Check("r105 ON: 3 wide symbols remapped; BG_Center stays original 720x350",
                wide.GetTexture("IMAGE_REANIM_SELECTORSCREEN_BG")?.Texture.GetSize() == new Vector2(1066f, 600f) &&
                wide.GetTexture("IMAGE_REANIM_SELECTORSCREEN_BG_LEFT")?.Texture.GetSize() == new Vector2(609f, 680f) &&
                wide.GetTexture("IMAGE_REANIM_SELECTORSCREEN_BG_RIGHT")?.Texture.GetSize() == new Vector2(863f, 560f) &&
                ReferenceEquals(wide.GetTexture("IMAGE_REANIM_SELECTORSCREEN_BG_CENTER")?.Texture,
                    original.GetTexture("IMAGE_REANIM_SELECTORSCREEN_BG_CENTER")?.Texture));
            Check("r105 ON: BuildSky native 1066x600 at content (-133,0) (no 800 StretchMode.Scale squeeze)",
                sky != null && sky.Texture.GetSize() == new Vector2(1066f, 600f) && Near(sky.Position, new Vector2(-133f, 0f)) &&
                Near(sky.Size, new Vector2(1066f, 600f)), $"sky={(sky != null ? sky.Position + "/" + sky.Size : "null")}");
            var background = Raw(menu, "_background") as ReanimPlayer;
            var foreground = Raw(menu, "_menu") as ReanimPlayer;
            var centerT = background?.GetTrackTransform("SelectorScreen_BG_Center").Origin ?? new Vector2(-999, -999);
            var leftT = background?.GetTrackTransform("SelectorScreen_BG_Left").Origin ?? new Vector2(-999, -999);
            var rightT = foreground?.GetTrackTransform("SelectorScreen_BG_Right").Origin ?? new Vector2(-999, -999);
            Check("r105 ON: idle transforms Center(80,250) Left(-133,-79.8) Right(71,41)",
                Near(centerT, new Vector2(80f, 250f), 0.25f) && Near(leftT, new Vector2(-133f, -79.8f), 0.25f) && Near(rightT, new Vector2(71f, 41f), 0.25f),
                $"center={centerT} left={leftT} right={rightT}");
            var bgTracks = background?.GetVisibleTrackNames() ?? new System.Collections.Generic.List<string>();
            var fgTracks = foreground?.GetVisibleTrackNames() ?? new System.Collections.Generic.List<string>();
            Check("r105 ON: z order sky -> clouds -> Center -> Left -> Right (draw nodes + track order)",
                background != null && foreground != null && sky != null &&
                sky.GetIndex() < background.GetIndex() && background.GetIndex() < foreground.GetIndex() &&
                TrackIndex(bgTracks, "SelectorScreen_BG_Center") >= 0 && TrackIndex(bgTracks, "SelectorScreen_BG_Left") > TrackIndex(bgTracks, "SelectorScreen_BG_Center") &&
                fgTracks.Contains("SelectorScreen_BG_Right") && !fgTracks.Contains("SelectorScreen_BG_Left") && !fgTracks.Contains("SelectorScreen_BG_Center"),
                $"bgTracks=[{string.Join(",", bgTracks)}] fgRight={fgTracks.Contains("SelectorScreen_BG_Right")}");
        }
        else
        {
            Check("r105 OFF 4:3: original selector definition kept; original sky rect 800x600 at (0,0)",
                !menu.SelectorArtIsWide && sky != null && sky.Texture.GetSize() == new Vector2(100f, 75f) &&
                Near(sky.Position, Vector2.Zero) && Near(sky.Size, new Vector2(800f, 600f)) &&
                MenuSettings.Widescreen16x9 == false);
            Check("r105 OFF 4:3: no wide image is read at all (strict Widescreen16x9 && real 16:9 gate)",
                WidescreenArt.Describe().Contains("loaded=0", StringComparison.Ordinal), WidescreenArt.Describe());
            Check("r105 OFF 4:3: r104 blur fallback state still built (never rendered at offset 0)",
                menuBackdrop != null && Raw(menuBackdrop, "_blurTexture") is Texture2D &&
                (bool)(Raw(menuBackdrop, "_feather") ?? false) && !(bool)(Raw(menuBackdrop, "_black") ?? true));
        }

        var button = menu.MoreSettingsButton;
        if (startOff)
        {
            Check("r105 4:3: More Settings visible/interactive inside 800 using originals (622,556,156x42)",
                button != null && button.Visible && button.Interactive && !button.UseRightBand &&
                Near(button.Position, new Vector2(622f, 556f)) && Near(button.Size, new Vector2(156f, 42f)) &&
                button.SeedButton != null && button.SeedGlow != null && button.Font != null,
                $"btn={(button != null ? button.Position + "/" + button.Size + " vis=" + button.Visible + " int=" + button.Interactive : "null")}");
        }
        else
        {
            Check("r105 16:9: More Settings in free right band stone 3-slice (808,546,117x46)",
                button != null && button.Visible && button.Interactive && button.UseRightBand &&
                Near(button.Position, new Vector2(808f, 546f)) && Near(button.Size, new Vector2(117f, 46f)) &&
                button.StoneLeft != null && button.StoneMiddle != null && button.StoneRight != null && button.Font != null,
                $"btn={(button != null ? button.Position + "/" + button.Size + " vis=" + button.Visible + " int=" + button.Interactive : "null")}");
        }

        Call(menu, "OpenOptions");
        await Frames(4);
        var options = Raw(menu, "_options") as OptionsOverlay;
        Check("r105: main-menu OptionsOverlay still opens", options != null && GodotObject.IsInstanceValid(options));
        if (options == null) return;
        Check("r105: 16:9 row removed from OptionsOverlay (no WidescreenCheckboxRect field; no OPTIONS_WIDESCREEN draw path)",
            typeof(OptionsOverlay).GetField("WidescreenCheckboxRect", F) == null);
        await Shot("menu_options_v105");
        var wideBefore = MenuSettings.Widescreen16x9;
        var oldRowCenter = rootOffset + new Vector2(494f, 346f);
        await ClickAsync(oldRowCenter);
        Check("r105: clicking old 5th-row location in Options does not toggle 16:9 or move the dialog",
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
        await Shot("menu_options_v105_dragged");
        await ClickAsync(rootOffset + options.DialogDragOffset + new Vector2(494f, 263f));
        Check("Options shifted 3D checkbox still hits after drag", MenuSettings.Acceleration3D == !accelBefore &&
            Near(options.DialogDragOffset, new Vector2(60f, 30f)));
        await ClickAsync(rootOffset + options.DialogDragOffset + new Vector2(494f, 263f));
        Check("Options shifted 3D checkbox toggles back after drag", MenuSettings.Acceleration3D == accelBefore);

        await ClickAsync(rootOffset + options.DialogDragOffset + new Vector2(398f, 482f));
        await Frames(3);
        Check("Options original OK button still closes the dialog after drag", !GodotObject.IsInstanceValid(options));
        var cfg = ConfigText();
        Check("r105: menu_settings.cfg keeps video keys and Options never changes widescreen16x9",
            cfg.Contains(startWide ? "widescreen16x9=true" : "widescreen16x9=false", StringComparison.OrdinalIgnoreCase) &&
            cfg.Contains("acceleration3d=", StringComparison.OrdinalIgnoreCase) &&
            cfg.Contains("fullscreen=", StringComparison.OrdinalIgnoreCase), cfg.Replace("\n", " "));
    }

    // ------------------------------------------------------------------ r105: More Settings page
    private async Task RunMoreSettingsAsync()
    {
        GD.Print($"R102 MORE v105 start window={DisplayServer.WindowGetSize()} {WidescreenLayout.DescribeState()}");
        var menu = GD.Load<PackedScene>("res://src/Scenes/MainMenu.tscn")?.Instantiate<SelectorMenuScreen>()
                   ?? throw new Exception("MainMenu.tscn missing");
        AddChild(menu);
        var idle = await WaitUntil(() => Raw(menu, "_phase")?.ToString() == "Idle", 5000);
        Check("more: menu reaches Idle at 4:3 OFF (800x600)", idle && !MenuSettings.Widescreen16x9 &&
            Near(GetViewport().GetVisibleRect().Size, new Vector2(800f, 600f)), $"{WidescreenLayout.DescribeState()}");
        await Frames(5);
        await Shot("more_menu_off_800x600");
        var button = menu.MoreSettingsButton;
        Check("more 4:3: entry visible+interactive with original checkbox/stone assets loaded",
            button != null && button.Visible && button.Interactive && !button.UseRightBand &&
            Near(button.Position, new Vector2(622f, 556f)) && Near(button.Size, new Vector2(156f, 42f)),
            $"btn={(button != null ? button.Position + "/" + button.Size + " vis=" + button.Visible + " int=" + button.Interactive : "null")}");
        if (button == null) return;

        await ClickAsync(button.Position + button.Size * 0.5f);
        await Frames(4);
        var overlay = menu.ActiveMoreSettings;
        Check("more 4:3: real click on the in-800 entry opens MoreSettingsOverlay (not OptionsOverlay)",
            menu.IsMoreSettingsOpen() && overlay != null && GodotObject.IsInstanceValid(overlay) &&
            (Raw(menu, "_options") == null || !GodotObject.IsInstanceValid(Raw(menu, "_options") as GodotObject)),
            $"open={menu.IsMoreSettingsOpen()}");
        if (overlay == null) return;
        Check("more: page is data-driven with exactly one migrated row id=widescreen16x9",
            overlay.SettingRowCount == 1 && overlay.FirstSettingRowId == "widescreen16x9");
        Check("more 4:3: page draws the original 800 challenge background (not the 1066 wide image)",
            overlay.BackgroundKind == "original_800" &&
            Raw(overlay, "_originalBackground") is Texture2D origBg && origBg.GetSize() == new Vector2(800f, 600f) &&
            WidescreenArt.Describe().Contains("loaded=0", StringComparison.Ordinal),
            $"kind={overlay.BackgroundKind} size={(Raw(overlay, "_originalBackground") as Texture2D)?.GetSize()} {WidescreenArt.Describe()}");
        Check("more 4:3: page root remains content-local (0,0), selector root still (0,0)",
            Near(overlay.Position, Vector2.Zero) && Near(overlay.Size, new Vector2(800f, 600f)) && Near(menu.Position, Vector2.Zero));
        await Shot("more_settings_off_800x600");

        var backCenter = MoreSettingsOverlay.BackButtonRect.GetCenter();
        await ClickAsync(backCenter);
        await Frames(4);
        Check("more 4:3: original material Back button closes the page and returns to the menu",
            !menu.IsMoreSettingsOpen() && !GodotObject.IsInstanceValid(overlay) &&
            menu.MoreSettingsButton!.Visible && menu.MoreSettingsButton!.Interactive &&
            !MenuSettings.Widescreen16x9 && Near(menu.Position, Vector2.Zero), $"open={menu.IsMoreSettingsOpen()}");
        await Shot("more_menu_off_after_back_800x600");

        await ClickAsync(button.Position + button.Size * 0.5f);
        await Frames(4);
        overlay = menu.ActiveMoreSettings;
        Check("more 4:3: entry still opens the page after Back", overlay != null);
        if (overlay == null) return;
        var rowCenter = MoreSettingsOverlay.WidescreenCheckboxRect.GetCenter();
        var offsetBefore = overlay.DialogDragOffset;
        await PressAsync(rowCenter);
        await Frames(7);
        Check("more: click 16:9 ON persists video/widescreen16x9=true and applies immediately",
            MenuSettings.Widescreen16x9 && ConfigText().Contains("widescreen16x9=true", StringComparison.OrdinalIgnoreCase), ConfigText().Replace("\n", " "));
        Check("more: 4:3 window grew to 1280x720", DisplayServer.WindowGetSize() == new Vector2I(1280, 720), $"window={DisplayServer.WindowGetSize()}");
        Check("more: after toggle visible=1066x600, selector root at (133,0), page still open and alive",
            Near(GetViewport().GetVisibleRect().Size, new Vector2(1066f, 600f)) && Near(menu.Position, new Vector2(133f, 0f)) &&
            menu.IsMoreSettingsOpen() && GodotObject.IsInstanceValid(overlay), $"{WidescreenLayout.DescribeState()} pos={menu.Position}");
        Check("more: toggle press is not a DialogDrag", Near(overlay.DialogDragOffset, offsetBefore) && !overlay.DialogDragging,
            $"offset={overlay.DialogDragOffset} dragging={overlay.DialogDragging}");
        await ReleaseAsync();
        await Frames(3);
        Check("more ON: page background switched to native 1066x600 challenge_background",
            overlay.BackgroundKind == "widescreen_challenge_1066" &&
            WidescreenArt.SharedPageBackground()?.GetSize() == new Vector2(1066f, 600f),
            $"kind={overlay.BackgroundKind} size={WidescreenArt.SharedPageBackground()?.GetSize()}");
        Check("more ON: heading/row stay in the centered 800 content (checkbox local rect unchanged; root at 133)",
            MoreSettingsOverlay.WidescreenCheckboxRect == new Rect2(471f, 241f, 46f, 45f) && Near(menu.Position, new Vector2(133f, 0f)) &&
            Near(overlay.Position, Vector2.Zero), $"row={MoreSettingsOverlay.WidescreenCheckboxRect} menuPos={menu.Position}");
        var skyAfterOn = menu.GetNodeOrNull<TextureRect>("Sky");
        var backdropAfterOn = GetTree().Root.GetNodeOrNull<WidescreenBackdrop>("WidescreenBackdrop");
        Check("more ON: underlying selector immediately rebuilt as native wide variant (no reload)",
            menu.SelectorArtIsWide && !menu.ClipContents && skyAfterOn != null &&
            skyAfterOn.Texture.GetSize() == new Vector2(1066f, 600f) && Near(skyAfterOn.Position, new Vector2(-133f, 0f)),
            $"wide={menu.SelectorArtIsWide} clip={menu.ClipContents} sky={(skyAfterOn != null ? skyAfterOn.Position + "/" + skyAfterOn.Size : "null")}");
        Check("more ON: no r104 blurred menu behind the native wide selector",
            backdropAfterOn != null && (bool)(Raw(backdropAfterOn, "_black") ?? false) &&
            !(bool)(Raw(backdropAfterOn, "_feather") ?? true) && Raw(backdropAfterOn, "_blurTexture") == null);
        Check("more ON: More Settings entry adapted to wide right band (808,546,117x46)",
            button.UseRightBand && Near(button.Position, new Vector2(808f, 546f)) && Near(button.Size, new Vector2(117f, 46f)),
            $"useRightBand={button.UseRightBand} pos={button.Position} size={button.Size}");
        await Shot("more_settings_on_1280x720");

        var wideOffset = WidescreenLayout.ContentOffset(GetViewport().GetVisibleRect().Size);
        await PressAsync(wideOffset + rowCenter);
        await Frames(7);
        await ReleaseAsync();
        await Frames(3);
        Check("more: shifted click ON->OFF persists false and returns view to 800x600 at root (0,0)",
            !MenuSettings.Widescreen16x9 && ConfigText().Contains("widescreen16x9=false", StringComparison.OrdinalIgnoreCase) &&
            Near(GetViewport().GetVisibleRect().Size, new Vector2(800f, 600f)) && Near(menu.Position, Vector2.Zero) &&
            DisplayServer.WindowGetSize() == new Vector2I(1280, 720),
            $"{WidescreenLayout.DescribeState()} window={DisplayServer.WindowGetSize()}");
        Check("more OFF: page stays open and switches back to the original 800 background",
            menu.IsMoreSettingsOpen() && overlay.BackgroundKind == "original_800" &&
            !menu.SelectorArtIsWide && menu.ClipContents && Near(menu.Position, Vector2.Zero),
            $"kind={overlay.BackgroundKind} wide={menu.SelectorArtIsWide} clip={menu.ClipContents}");
        var skyAfterOff = menu.GetNodeOrNull<TextureRect>("Sky");
        Check("more OFF: selector restored to original 800 sky at (0,0); entry back in the 800 candidate",
            skyAfterOff != null && skyAfterOff.Texture.GetSize() == new Vector2(100f, 75f) &&
            Near(skyAfterOff.Position, Vector2.Zero) && Near(skyAfterOff.Size, new Vector2(800f, 600f)) &&
            !button.UseRightBand && Near(button.Position, new Vector2(622f, 556f)) && Near(button.Size, new Vector2(156f, 42f)),
            $"sky={(skyAfterOff != null ? skyAfterOff.Position + "/" + skyAfterOff.Size : "null")} btn={button.Position}/{button.Size}");
        await Shot("more_settings_off_again_1280x720");

        // OFF -> ON again while the 1280x720 window stays 4:3-letterboxed logically.
        await PressAsync(rowCenter);
        await Frames(7);
        await ReleaseAsync();
        await Frames(3);
        Check("more: OFF->ON again at 1280x720 window (logical 1066x600, root 133) and page stays open",
            MenuSettings.Widescreen16x9 && Near(GetViewport().GetVisibleRect().Size, new Vector2(1066f, 600f)) &&
            Near(menu.Position, new Vector2(133f, 0f)) && menu.IsMoreSettingsOpen() && menu.SelectorArtIsWide);
        if (!MenuSettings.Widescreen16x9 || !GodotObject.IsInstanceValid(overlay)) return;

        // Drag the page content from its blank paper: content-local (250,180) -> (310,210).
        await PressAsync(new Vector2(133f + 250f, 180f));
        await MoveHeldAsync(new Vector2(133f + 310f, 210f));
        Check("more: wide full-page DialogDrag follows the original clamp (+8,+8 max overhang for an 800px surface)",
            overlay.DialogDragging && Near(overlay.DialogDragOffset, new Vector2(8f, 8f)),
            $"offset={overlay.DialogDragOffset} dragging={overlay.DialogDragging}");
        await ReleaseAsync();
        await Shot("more_settings_on_dragged_1280x720");

        await PressAsync(new Vector2(133f, 0f) + overlay.DialogDragOffset + rowCenter);
        await Frames(7);
        await ReleaseAsync();
        await Frames(3);
        Check("more: dragged row hit maps to local coords and toggles OFF while keeping dialog offset",
            !MenuSettings.Widescreen16x9 && Near(overlay.DialogDragOffset, new Vector2(8f, 8f)) && menu.IsMoreSettingsOpen(),
            $"wide={MenuSettings.Widescreen16x9} offset={overlay.DialogDragOffset} open={menu.IsMoreSettingsOpen()}");
        await Shot("more_settings_off_dragged_1280x720");

        await ClickAsync(overlay.DialogDragOffset + backCenter);
        await Frames(4);
        Check("more: shifted original Back button closes the dragged page; menu interactive again",
            !menu.IsMoreSettingsOpen() && !GodotObject.IsInstanceValid(overlay) &&
            menu.MoreSettingsButton!.Visible && menu.MoreSettingsButton!.Interactive);
        Check("more: final state 4:3 OFF persisted, original 800 menu at (0,0)",
            !MenuSettings.Widescreen16x9 && ConfigText().Contains("widescreen16x9=false", StringComparison.OrdinalIgnoreCase) &&
            Near(GetViewport().GetVisibleRect().Size, new Vector2(800f, 600f)) && Near(menu.Position, Vector2.Zero) &&
            !menu.SelectorArtIsWide && menu.ClipContents, $"{WidescreenLayout.DescribeState()}");

        await ClickAsync(button.Position + button.Size * 0.5f);
        await Frames(4);
        Check("more: entry remains clickable after dynamic toggle cycles (back at 4:3)", menu.IsMoreSettingsOpen());
        var finalOverlay = menu.ActiveMoreSettings;
        if (finalOverlay != null)
        {
            await ClickAsync(MoreSettingsOverlay.BackButtonRect.GetCenter());
            await Frames(3);
            Check("more: second Back closes cleanly", !menu.IsMoreSettingsOpen());
        }
    }

    // ------------------------------------------------------------------ r105: in-level pause Options 4 rows
    private async Task RunMore1920Async()
    {
        var menu = GD.Load<PackedScene>("res://src/Scenes/MainMenu.tscn")?.Instantiate<SelectorMenuScreen>()
                   ?? throw new Exception("MainMenu.tscn missing");
        AddChild(menu);
        var idle = await WaitUntil(() => Raw(menu, "_phase")?.ToString() == "Idle", 5000);
        Check("more1920: menu Idle with config ON at a real 1920x1080 window",
            idle && MenuSettings.Widescreen16x9 && DisplayServer.WindowGetSize() == new Vector2I(1920, 1080) &&
            Near(GetViewport().GetVisibleRect().Size, new Vector2(1066f, 600f)) &&
            Near(menu.Position, new Vector2(133f, 0f)) && menu.SelectorArtIsWide,
            $"window={DisplayServer.WindowGetSize()} visible={GetViewport().GetVisibleRect().Size} {WidescreenLayout.DescribeState()}");
        await Frames(6);
        var shot = await Shot("menu_on_1920x1080_v105");
        Check("more1920: raw window capture is 1920x1080 (native wide menu, not resampled)",
            shot != null && shot.GetWidth() == 1920 && shot.GetHeight() == 1080,
            $"shot={(shot != null ? shot.GetWidth() + "x" + shot.GetHeight() : "null")}");
        var button = menu.MoreSettingsButton;
        Check("more1920: More Settings entry in the right band, visible/interactive",
            button != null && button.Visible && button.Interactive && button.UseRightBand &&
            Near(button.Position, new Vector2(808f, 546f)) && Near(button.Size, new Vector2(117f, 46f)),
            $"btn={(button != null ? button.Position + "/" + button.Size + " vis=" + button.Visible + " int=" + button.Interactive : "null")}");
        if (button == null) return;
        await ClickAsync(menu.Position + button.Position + button.Size * 0.5f);
        await Frames(5);
        var overlay = menu.ActiveMoreSettings;
        Check("more1920: real click opens the page; wide 1066 background; root centered at 133",
            overlay != null && menu.IsMoreSettingsOpen() && overlay.BackgroundKind == "widescreen_challenge_1066" &&
            Near(overlay.Position, Vector2.Zero) && Near(menu.Position, new Vector2(133f, 0f)),
            $"open={menu.IsMoreSettingsOpen()} kind={overlay?.BackgroundKind}");
        if (overlay == null) return;
        await Shot("more_settings_on_1920x1080_v105");
        await ClickAsync(menu.Position + MoreSettingsOverlay.BackButtonRect.GetCenter());
        await Frames(5);
        Check("more1920: Back button closes; native wide menu still active and entry interactive again",
            !menu.IsMoreSettingsOpen() && menu.SelectorArtIsWide &&
            menu.MoreSettingsButton!.Visible && menu.MoreSettingsButton!.Interactive);
        await Shot("menu_after_more_back_on_1920x1080_v105");

        await ClickAsync(menu.Position + button.Position + button.Size * 0.5f);
        await Frames(5);
        overlay = menu.ActiveMoreSettings;
        if (overlay == null)
        {
            Check("more1920: reopen for toggle", false);
            return;
        }
        await PressAsync(menu.Position + MoreSettingsOverlay.WidescreenCheckboxRect.GetCenter());
        await Frames(7);
        await ReleaseAsync();
        await Frames(4);
        Check("more1920: 16:9 ON->OFF at 1920x1080 window keeps window, logical view becomes 800x600, original page bg",
            !MenuSettings.Widescreen16x9 && DisplayServer.WindowGetSize() == new Vector2I(1920, 1080) &&
            Near(GetViewport().GetVisibleRect().Size, new Vector2(800f, 600f)) && Near(menu.Position, Vector2.Zero) &&
            menu.IsMoreSettingsOpen() && overlay.BackgroundKind == "original_800" && !menu.SelectorArtIsWide,
            $"{WidescreenLayout.DescribeState()} window={DisplayServer.WindowGetSize()} kind={overlay.BackgroundKind}");
        await Shot("more_settings_off_at_1920x1080_window_v105");
        await ClickAsync(MoreSettingsOverlay.BackButtonRect.GetCenter());
        await Frames(5);
        Check("more1920: Back at 4:3 closes; original 800 menu interactive",
            !menu.IsMoreSettingsOpen() && menu.MoreSettingsButton!.Visible && menu.MoreSettingsButton!.Interactive &&
            !menu.SelectorArtIsWide && menu.ClipContents);
        await Shot("menu_off_at_1920x1080_window_v105");
    }

    private async Task RunLevelV105Async()
    {
        var startWide = MenuSettings.Widescreen16x9;
        var startWindow = DisplayServer.WindowGetSize();
        GD.Print($"R102 LEVEL v105 start window={startWindow} wide={startWide} {WidescreenLayout.DescribeState()}");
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
        Check("level v105: 1-1 reaches Battle", battle, $"phase={Prop(Raw(level, "_runtime"), "Phase")}");
        await Frames(8);
        Check("level v105: r105 removed the 16:9 row from the self-drawn pause Options",
            typeof(LevelScene).GetField("OptionsWidescreenCheckRect", F) == null &&
            typeof(LevelScene).GetMethod("ToggleWidescreen", F) == null &&
            typeof(LevelScene).GetMethod("DrawWidescreenCheckbox", F) == null);
        Call(level, "SetPaused", true, false);
        await Frames(4);
        Check("level v105: pause Options panel opens (paused, no pause dialog)",
            (bool)(Raw(level, "_paused") ?? false) && !(bool)(Raw(level, "_pauseDialog") ?? false));
        await Shot("level_pause_options_v105");

        var rootOffset = WidescreenLayout.ContentOffset(GetViewport().GetVisibleRect().Size);
        var wideBefore = MenuSettings.Widescreen16x9;
        var oldRowCenter = rootOffset + new Vector2(494f, 319f);
        await ClickAsync(oldRowCenter);
        Check("level v105: clicking the old 5th-row location does not toggle 16:9 and is not a drag",
            MenuSettings.Widescreen16x9 == wideBefore && Near(level.PauseOptionsDragOffset, Vector2.Zero) &&
            !level.PauseOptionsDragging && (bool)(Raw(level, "_paused") ?? false),
            $"wide={MenuSettings.Widescreen16x9} offset={level.PauseOptionsDragOffset} dragging={level.PauseOptionsDragging}");

        var accelBefore = MenuSettings.Acceleration3D;
        await ClickAsync(rootOffset + new Vector2(494f, 248f));
        Check("level v105: 3D Acceleration still toggles", MenuSettings.Acceleration3D == !accelBefore);
        await ClickAsync(rootOffset + new Vector2(494f, 248f));
        Check("level v105: 3D Acceleration toggles back", MenuSettings.Acceleration3D == accelBefore);

        await PressAsync(rootOffset + new Vector2(260f, 80f));
        await MoveHeldAsync(rootOffset + new Vector2(320f, 110f));
        Check("level v105: pause Options panel title drags by local (60,30)",
            level.PauseOptionsDragging && Near(level.PauseOptionsDragOffset, new Vector2(60f, 30f)),
            $"offset={level.PauseOptionsDragOffset} dragging={level.PauseOptionsDragging}");
        await ReleaseAsync();
        await Shot("level_pause_options_v105_dragged");
        await ClickAsync(rootOffset + level.PauseOptionsDragOffset + new Vector2(494f, 248f));
        Check("level v105: shifted 3D checkbox still hits after drag", MenuSettings.Acceleration3D == !accelBefore &&
            Near(level.PauseOptionsDragOffset, new Vector2(60f, 30f)));
        await ClickAsync(rootOffset + level.PauseOptionsDragOffset + new Vector2(494f, 248f));
        Check("level v105: shifted 3D checkbox toggles back", MenuSettings.Acceleration3D == accelBefore);
        Check("level v105: 16:9 setting is untouched by pause Options (moved to More Settings only)",
            MenuSettings.Widescreen16x9 == wideBefore);

        if (startWide)
        {
            var pausedBefore = (bool)(Raw(level, "_paused") ?? false);
            await ClickAsync(new Vector2(30f, 300f));
            Check("level v105: empty side-band click does nothing to level state",
                pausedBefore == (bool)(Raw(level, "_paused") ?? false) && MenuSettings.Widescreen16x9 == wideBefore);
        }
    }

    // ------------------------------------------------------------------ r105: wide 1666 stage backgrounds
    private async Task RunCamV105Async()
    {
        var level = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")?.Instantiate<LevelScene>()
                    ?? throw new Exception("LevelScene.tscn missing");
        SetRaw(level, "_levelId", "1-1");
        SetRaw(level, "_seed", 12345u);
        SetRaw(level, "_startTick", 100);
        AddChild(level);
        await Frames(4);
        var visible = GetViewport().GetVisibleRect().Size;
        var half = WidescreenLayout.ContentOffset(visible).X;
        Check("cam v105: widescreen ON at 1280x720 -> visible 1066x600, offset 133",
            MenuSettings.Widescreen16x9 && Near(visible, new Vector2(1066f, 600f)) && MathF.Abs(half - 133f) < 0.01f,
            WidescreenLayout.DescribeState());
        var rt = Raw(level, "_runtime")!;
        float RawCamera() => (float)(rt.GetType().GetProperty("CameraX")?.GetValue(rt) ?? float.NaN);
        var stage = ReadStageTuple(Call(level, "StageBackdrop"));
        Check("cam v105: stage resolves the 1666x600 wide background and -353 draw offset (-220 offsetX -133)",
            stage.Wide && stage.Texture != null && stage.Texture.GetSize() == new Vector2(1666f, 600f) &&
            MathF.Abs(stage.OffsetX + 353f) < 0.01f, $"wide={stage.Wide} tex={stage.Texture?.GetSize()} offsetX={stage.OffsetX}");

        var raw100 = RawCamera();
        var cam100 = (float)(Prop(level, "StageCameraX") ?? float.NaN);
        Check("cam v105: intro tick~100 raw CameraX stays -220; wide art covers it so StageCameraX is the same",
            MathF.Abs(raw100 + 220f) < 2f && MathF.Abs(cam100 - raw100) < 0.01f, $"raw={raw100} stageCam={cam100}");
        Check("cam v105: stage origin = offsetX-133-camera = -133 = visible content left edge (no gap)",
            MathF.Abs(stage.OffsetX - cam100 + 133f) < 0.05f, $"origin={stage.OffsetX - cam100}");
        await Shot("cam_intro_left_wide_v105");

        Call(rt, "SeekTo", 2500);
        await Frames(2);
        var rawMid = RawCamera();
        var camMid = (float)(Prop(level, "StageCameraX") ?? float.NaN);
        Check("cam v105: mid pan StageCameraX equals runtime CameraX", MathF.Abs(rawMid - camMid) < 0.05f,
            $"raw={rawMid} stageCam={camMid}");
        Call(rt, "SeekTo", 3500);
        await Frames(3);
        var raw3500 = RawCamera();
        var cam3500 = (float)(Prop(level, "StageCameraX") ?? float.NaN);
        Check("cam v105: intro tick~3500 raw CameraX stays 380; StageCameraX is 380 with 1666 art",
            MathF.Abs(raw3500 - 380f) < 3f && MathF.Abs(cam3500 - raw3500) < 0.05f, $"raw={raw3500} stageCam={cam3500}");
        Check("cam v105: stage right edge = offsetX-133-cam+1666 = 933 = 800+O exactly",
            MathF.Abs(stage.OffsetX - cam3500 + 1666f - (800f + half)) < 0.05f, $"right={stage.OffsetX - cam3500 + 1666f}");
        var entityRoot = (Node2D)Raw(level, "_entityRoot")!;
        Check("cam v105: actor root uses the same camera", MathF.Abs(entityRoot.Position.X + cam3500) < 0.05f,
            $"entityRoot.X={entityRoot.Position.X} cam={cam3500}");
        await Shot("cam_intro_right_wide_v105");

        var shiftRight = (float)(Call(level, "StageShiftFor", 220f) ?? float.NaN);
        var originAfterShift = stage.OffsetX - cam3500 + shiftRight;
        Check("cam v105: ZombiesWon 220px shift fits the 1666 wide art at the right-clamped camera",
            MathF.Abs(shiftRight - 220f) < 0.05f && originAfterShift >= (800f + half - 1666f) - 0.1f && originAfterShift <= -half + 0.1f,
            $"shift={shiftRight} originAfter={originAfterShift}");
    }

    // ------------------------------------------------------------------ r105: wide Almanac (in-level)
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
        Check("almanac v105: 1-1 reaches gameplay (Battle, or unlocked-profile Chooser)", reached,
            $"phase={Prop(Raw(level, "_runtime"), "Phase")}");
        await Frames(8);
        var opened = (bool)(Call(level, "OpenInLevelAlmanac", "r105-probe", null, -1) ?? false);
        Check("almanac v105: opens in-level for the unlocked profile fixture", opened,
            $"inLevelAlmanacOpen={Raw(level, "_inLevelAlmanacOpen")} protocolLevel={UserProfileStore.LoadOrCreate().Level}");
        await Frames(8);
        var launcher = Raw(level, "_almanacLauncher");
        var overlay = Prop(launcher, "Overlay") as AlmanacOverlay;
        Check("almanac v105: overlay alive; content root still 800x600@(133,0); board frozen",
            overlay != null && (bool)(Raw(level, "_inLevelAlmanacOpen") ?? false) &&
            Near(level.Position, new Vector2(133f, 0f)),
            $"open={Raw(level, "_inLevelAlmanacOpen")} pos={level.Position} overlay={overlay != null}");
        if (overlay == null) return;
        var wideLayer = Raw(overlay, "_layerWide") as AlmanacDrawLayer;
        var backLayer = Raw(overlay, "_layerBack") as AlmanacDrawLayer;
        Check("almanac v105 Index: 1066 wide layer visible at content (-133,0), underneath original 800 layers",
            overlay.Page == AlmanacPage.Index && wideLayer != null && wideLayer.Visible &&
            Near(wideLayer.Position, new Vector2(-133f, 0f)) && Near(wideLayer.Size, new Vector2(1066f, 600f)) &&
            backLayer != null && wideLayer.GetIndex() < backLayer.GetIndex() &&
            (bool)(Call(overlay, "IsWideBackdropActive") ?? false) &&
            WidescreenArt.AlmanacBackground(AlmanacPage.Index)?.GetSize() == new Vector2(1066f, 600f),
            $"page={overlay.Page} layerPos={wideLayer?.Position} layerSize={wideLayer?.Size}");
        Check("almanac v105: centered original overlay stays (0,0,800x600); grid/button/hit rects untouched",
            Near(overlay.Position, Vector2.Zero) && Near(overlay.Size, new Vector2(800f, 600f)) &&
            AlmanacOverlay.PlantsButtonRect == new Rect2(130f, 345f, 156f, 42f) &&
            AlmanacOverlay.ZombiesButtonRect == new Rect2(487f, 345f, 210f, 48f) &&
            Near(overlay.SeedPosition(overlay.Catalog.GetPlant(overlay.VisibleSeeds[0])!), new Vector2(26f, 92f)));
        await Shot("level_almanac_index_wide_1280x720");
        var pausedBefore = (bool)(Raw(level, "_paused") ?? false);
        await ClickAsync(new Vector2(30f, 300f));
        Check("almanac v105: side-band click still ignored while open",
            pausedBefore == (bool)(Raw(level, "_paused") ?? false) && (bool)(Raw(level, "_inLevelAlmanacOpen") ?? false));

        overlay.ShowPage(AlmanacPage.Plants);
        await Frames(8);
        Check("almanac v105 Plants: wide layer active with native 1066x600 plant paper",
            overlay.Page == AlmanacPage.Plants && wideLayer!.Visible &&
            WidescreenArt.AlmanacBackground(AlmanacPage.Plants)?.GetSize() == new Vector2(1066f, 600f),
            $"page={overlay.Page} kind={overlay.Page}");
        await Shot("level_almanac_plants_wide_1280x720");

        overlay.ShowPage(AlmanacPage.Zombies);
        await Frames(8);
        Check("almanac v105 Zombies: wide layer active with native 1066x600 zombie paper",
            overlay.Page == AlmanacPage.Zombies && wideLayer!.Visible &&
            WidescreenArt.AlmanacBackground(AlmanacPage.Zombies)?.GetSize() == new Vector2(1066f, 600f));
        await Shot("level_almanac_zombies_wide_1280x720");
    }

    // ------------------------------------------------------------------ r105: wide Almanac from main menu
    private async Task RunAlmanacMenuAsync()
    {
        var menu = GD.Load<PackedScene>("res://src/Scenes/MainMenu.tscn")?.Instantiate<SelectorMenuScreen>()
                   ?? throw new Exception("MainMenu.tscn missing");
        AddChild(menu);
        var idle = await WaitUntil(() => Raw(menu, "_phase")?.ToString() == "Idle", 5000);
        Check("almanacmenu v105: wide main menu idle and Almanac entry unlocked/visible",
            idle && menu.SelectorArtIsWide && menu.AlmanacButton != null && menu.AlmanacButton.Visible,
            $"phase={Raw(menu, "_phase")} wide={menu.SelectorArtIsWide} almanac={menu.AlmanacButton != null}");
        await Frames(6);
        var button = menu.AlmanacButton;
        if (button == null) return;
        await ClickAsync(menu.Position + button.Position + button.Size * 0.5f);
        await Frames(6);
        var overlay = menu.ActiveAlmanac;
        Check("almanacmenu v105: real click opens the centered Almanac from the native wide main menu",
            menu.IsAlmanacOverlayOpen() && overlay != null && Near(menu.Position, new Vector2(133f, 0f)),
            $"open={menu.IsAlmanacOverlayOpen()} pos={menu.Position}");
        if (overlay == null) return;
        var wideLayer = Raw(overlay, "_layerWide") as AlmanacDrawLayer;
        Check("almanacmenu v105 Index: native 1066 paper under the 800 centered content",
            wideLayer != null && wideLayer.Visible && Near(wideLayer.Position, new Vector2(-133f, 0f)) &&
            (bool)(Call(overlay, "IsWideBackdropActive") ?? false));
        await Shot("menu_almanac_index_wide_1280x720");
        overlay.ShowPage(AlmanacPage.Plants);
        await Frames(8);
        await Shot("menu_almanac_plants_wide_1280x720");
        Check("almanacmenu v105 Plants: wide background remains active/-133",
            wideLayer != null && wideLayer.Visible && overlay.Page == AlmanacPage.Plants &&
            WidescreenArt.AlmanacBackground(AlmanacPage.Plants) != null);
        overlay.ShowPage(AlmanacPage.Zombies);
        await Frames(8);
        await Shot("menu_almanac_zombies_wide_1280x720");
        Check("almanacmenu v105 Zombies: wide background remains active/-133",
            wideLayer != null && wideLayer.Visible && overlay.Page == AlmanacPage.Zombies &&
            WidescreenArt.AlmanacBackground(AlmanacPage.Zombies) != null);
    }
}
