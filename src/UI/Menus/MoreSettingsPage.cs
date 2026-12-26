using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// r106 "More settings" normal page (NOT a floating/draggable dialog). The entry now lives
/// inside the main-menu and pause Options panels; nothing here reads a mouse drag, keeps a
/// drag offset or draws a floating window.
///   * 4:3: the original 800x600 Challenge_Background.jpg is drawn 1:1 at local (0,0).
///   * 16:9 (setting ON and a real 1066x600 viewport): the SAME original bitmap is widened
///     with a horizontal 9-slice (180px original caps + stretched middle band) so the original
///     outer frame, stone title bar and paper content panel keep the exact 4:3 structure.
///     No widescreen-package / wide-patch bitmap is loaded for this page.
/// The heading, checkbox row and Back button remain at their original 800x600 coordinates
/// inside the centered content root. Toggling writes video/widescreen16x9 and immediately
/// calls WidescreenLayout.ApplyDisplayMode (no scene reload); the same page stays open.
/// Back / Escape closes the page; the page itself never moves with the mouse.
/// </summary>
public partial class MoreSettingsPage : Control
{
    // r109: four checkbox rows now share the same column (50px pitch, 46x45 native checkbox
    // size) leaving room for the original-stone Hotkeys entry above the unchanged Back slab.
    public static readonly Rect2 WidescreenCheckboxRect = new(471f, 162f, 46f, 45f);
    /// <summary>r160 "Extra Balance Adjustments" checkbox on the exact row of the r107 HD texture
    /// option removed in r144: second data-driven row below 16:9 (same 46x45 checkbox, 50px pitch,
    /// well above the original Back slab at y=432).</summary>
    public static readonly Rect2 ExtraBalanceCheckboxRect = new(471f, 212f, 46f, 45f);
    /// <summary>r109 "Big Sun" checkbox (default OFF).</summary>
    public static readonly Rect2 BigSunCheckboxRect = new(471f, 262f, 46f, 45f);
    /// <summary>r109 "Auto Collect" checkbox (default OFF).</summary>
    public static readonly Rect2 AutoCollectCheckboxRect = new(471f, 312f, 46f, 45f);
    /// <summary>r109 original stone 3-slice button (209x46, same material as pause Options) that
    /// opens the hotkey subpage.</summary>
    public static readonly Rect2 HotkeysButtonRect = new(295f, 372f, 209f, 46f);
    /// <summary>r111 original-stone entry left of the unchanged r109 HotkeysButtonRect; opens FPS &amp; Display.</summary>
    public static readonly Rect2 FpsDisplayButtonRect = new(70f, 372f, 209f, 46f);
    public static readonly Rect2 BackButtonRect = new(218f, 432f, 360f, 100f);
    /// <summary>r111 FPS &amp; Display subpage: ONE original-stone cycle button. Each click advances
    /// 30 -> 60 -> 120 -> 240 -> 30; its caption always shows the current value.</summary>
    public static readonly Rect2 FpsLimitCycleButtonRect = new(295f, 130f, 209f, 46f);
    /// <summary>r111 persisted "show FPS/TPS" checkbox on the FPS &amp; Display subpage.</summary>
    public static readonly Rect2 ShowPerformanceStatsCheckboxRect = new(471f, 252f, 46f, 45f);
    /// <summary>r114 accessibility "Screen Shake" checkbox (default ON). Same original-stone
    /// checkbox in the same column, 50 px pitch below Show FPS/TPS; ends y=347, well above the
    /// unchanged Back slab (y=432). Toggles video/screen_shake immediately and persists it.</summary>
    public static readonly Rect2 ScreenShakeCheckboxRect = new(471f, 302f, 46f, 45f);
    /// <summary>r114 accessibility "Explosion Flash" checkbox (default ON); independent of shake.</summary>
    public static readonly Rect2 ExplosionFlashCheckboxRect = new(471f, 352f, 46f, 45f);
    /// <summary>r109 hotkey subpage: original-stone rows, 209x46 each, 3 columns.
    /// r138: 15 actions fill the complete 3x5 grid (row top 124, 50px pitch → last row ends 370).
    /// Reset/Clear get their own row below the grid at y=376..422, still 10px above the
    /// unchanged Back slab at y=432. Every Rect is inside 800x600 and pairwise disjoint.</summary>
    public static readonly Rect2 HotkeyResetRect = new(295f, 376f, 209f, 46f);
    public static readonly Rect2 HotkeyClearRect = new(522f, 376f, 209f, 46f);
    public const int HotkeyColumns = 3;
    public const int HotkeyGridRows = 5;
    public const float HotkeyColumnStep = 227f;
    public const float HotkeyRowStep = 50f;
    public const float HotkeyRowTop = 124f;
    public const float HotkeyRowLeft = 68f;
    public const float HotkeyRowWidth = 209f;
    public const float HotkeyRowHeight = 46f;

    private static readonly string[] s_hotkeyRowIds =
    {
        "slot1", "slot2", "slot3", "slot4", "slot5", "slot6", "slot7", "slot8", "slot9", "slot10",
        "shovel", "slow", "fullscreen", "planthealth", "zombiehealth",
    };

    // r113: live pages register here so the GLOBAL fullscreen hotkey can yield to a pending
    // rebind capture (the page consumes that key itself and stores it as the new binding).
    private static readonly HashSet<MoreSettingsPage> s_livePages = new();

    /// <summary>True while any live MoreSettingsPage is waiting for a new hotkey key.</summary>
    public static bool AnyHotkeyCaptureActive
    {
        get
        {
            foreach (var page in s_livePages)
            {
                if (GodotObject.IsInstanceValid(page) && page.IsOpen && page._waitingHotkeyRow >= 0)
                    return true;
            }
            return false;
        }
    }

    public static Rect2 HotkeyRowRectAt(int index) =>
        index < 0 || index >= MenuSettings.HotkeyActionCount
            ? default
            : new Rect2(HotkeyRowLeft + index % HotkeyColumns * HotkeyColumnStep,
                HotkeyRowTop + index / HotkeyColumns * HotkeyRowStep, HotkeyRowWidth, HotkeyRowHeight);

    public static string HotkeyRowIdAt(int index) =>
        index >= 0 && index < s_hotkeyRowIds.Length ? s_hotkeyRowIds[index] : string.Empty;

    /// <summary>r138: shared local-space hit test for the 15 hotkey stones (also used by probes
    /// to prove mouse hit / hover use the same Rects the buttons are drawn at).</summary>
    public static int HotkeyRowIndexAt(Vector2 localPoint)
    {
        for (var i = 0; i < MenuSettings.HotkeyActionCount; i++)
            if (HotkeyRowRectAt(i).HasPoint(localPoint))
                return i;
        return -1;
    }

    private static readonly Rect2 SurfaceRect = new(0f, 0f, 800f, 600f);

    private static readonly Color LabelColor = new(107f / 255f, 109f / 255f, 145f / 255f, 1f);
    private static readonly Color CnLabelColor = new(107f / 255f, 109f / 255f, 144f / 255f, 1f);
    private static readonly Color CnGreen = new(0f, 214f / 255f, 0f, 1f);
    private static readonly Color CnGreenHover = new(0f, 1f, 0f, 1f);
    private static readonly Color TitleGrey = new(220f / 255f, 220f / 255f, 220f / 255f, 1f);
    private static readonly Color PaperFallback = new(0.96f, 0.83f, 0.56f, 1f);

    public MenuAssets Assets = null!;
    public StartupLocalization? Localization;
    public Action? Closed;

    /// <summary>True while this page is alive (also read by SelectorMenuScreen dialog guards).</summary>
    public bool IsOpen => !_closed && GodotObject.IsInstanceValid(this);
    public int SettingRowCount => _rows.Count;
    public string FirstSettingRowId => _rows.Count > 0 ? _rows[0].Id : string.Empty;
    public string LastSettingRowId => _rows.Count > 0 ? _rows[_rows.Count - 1].Id : string.Empty;
    /// <summary>r107: true once the HD checkbox was toggled on this page instance. Hosts use
    /// this after Back/Escape to know whether the main-menu asset layer must be rebuilt.</summary>
    public bool HdTexturesToggled { get; private set; }
    public Rect2 SurfaceLocalRect => SurfaceRect;

    // r109 hotkey subpage state (same normal page Control, same original background, no drag).
    public bool HotkeysPageOpen => _hotkeysPageOpen;
    public bool HotkeyAwaitingKey => _waitingHotkeyRow >= 0;
    public int HotkeyWaitingRow => _waitingHotkeyRow;
    public int HotkeySelectedRow => _selectedHotkeyRow;
    public int HotkeyRowCount => MenuSettings.HotkeyActionCount;
    /// <summary>r138: index of the hotkey stone under the pointer (or -1). Valid only while
    /// the hotkeys subpage is open; hover drawing and probe checks read the same helper.
    /// The last mouse-motion local position received by _GuiInput wins so pushed-input probes
    /// and a real pointer resolve hover through the exact same painted Rects.</summary>
    public int HotkeyHoverRow => _hotkeysPageOpen ? HotkeyRowIndexAt(HotkeyHoverPoint) : -1;
    private Vector2 HotkeyHoverPoint => _hasHoverLocal ? _hoverLocal : GetLocalMousePosition();
    public string HotkeyRowId(int index) => HotkeyRowIdAt(index);
    public Rect2 HotkeyRowRect(int index) => HotkeyRowRectAt(index);
    public Key HotkeyRowCurrentKey(int index) => MenuSettings.GetHotkey(index);
    public string HotkeyRowDisplayText(int index) => HotkeyDisplayText(index);

    // r111 FPS & Display subpage state (same normal non-draggable page and background).
    public bool FpsDisplayPageOpen => _fpsDisplayPageOpen;
    public int FpsLimitOptionCount => PerformancePreferences.FpsLimits.Count;
    public int FpsLimitOptionAt(int index) => PerformancePreferences.FpsLimits[index];
    public Rect2 FpsCycleButtonRect => FpsLimitCycleButtonRect;
    public string FpsLimitCycleLabel => FpsLimitButtonLabel(Localization?.IsChinese == true);
    public int SelectedFpsLimit => MenuSettings.PerformanceFpsLimit;
    public bool ShowPerformanceStatsSetting => MenuSettings.ShowPerformanceStats;
    public bool ScreenShakeSetting => MenuSettings.ScreenShakeEnabled;
    public bool ExplosionFlashSetting => MenuSettings.ExplosionFlashEnabled;
    public bool ExtraBalanceAdjustmentsSetting => MenuSettings.ExtraBalanceAdjustments;

    /// <summary>Which background the page is drawing: original_challenge_9slice_1066,
    /// original_800 or fallback_color. Read by the real-window probe.</summary>
    public string BackgroundKind
    {
        get
        {
            if (WidescreenArt.IsActive(this))
            {
                if (_originalChallenge != null && _originalChallenge.GetWidth() == 800 && _originalChallenge.GetHeight() == 600)
                    return WidescreenArt.ChallengeWideKind;
            }
            return _originalBackground != null ? "original_800" : "fallback_color";
        }
    }

    private readonly List<SettingRow> _rows = new();
    private MenuFont? _titleFont;
    private MenuFont? _labelFont;
    private MenuFont? _backFontEn;
    private MenuFont? _backFontHoverEn;
    private MenuFont? _backFontCn;
    private Texture2D? _checkboxOff;
    private Texture2D? _checkboxOn;
    private Texture2D? _backNormal;
    private Texture2D? _backDownTexture;
    private Texture2D? _originalChallenge;
    private Texture2D? _originalBackground;
    private bool _closed;
    private bool _backDown;
    private bool _hotkeysDown;
    private bool _fpsDisplayDown;
    private bool _fpsCycleDown;
    private bool _fpsDisplayPageOpen;
    private bool _resetDown;
    private bool _clearDown;
    private bool _hotkeysPageOpen;
    private int _waitingHotkeyRow = -1;
    private int _selectedHotkeyRow = -1;
    private Vector2 _hoverLocal;
    private bool _hasHoverLocal;
    private SystemFont? _cjkFallback;

    private sealed class SettingRow
    {
        public string Id = string.Empty;
        public Rect2 Rect;
        public string LabelKey = string.Empty;
        public string LabelFallback = string.Empty;
        public Func<bool> Read = () => false;
        public Action Toggle = () => { };
    }

    public override void _Ready()
    {
        MenuSettings.EnsureLoaded();
        s_livePages.Add(this);
        Position = Vector2.Zero;
        Size = new Vector2(800f, 600f);
        MouseFilter = MouseFilterEnum.Stop;
        TextureFilter = TextureFilterEnum.Linear;
        ZIndex = 3000;

        var chinese = Localization?.IsChinese == true;
        _titleFont = chinese
            ? Localization?.BigFont ?? Localization?.Font ?? Assets.Font("cn24b")
            : Assets.Font("HouseofTerror28") ?? Assets.Font("DwarvenTodcraft24");
        // Same face/roles as the r104 main-menu Options panel labels: cn19 (font6) for CN,
        // DwarvenTodcraft18 for EN; both are original bitmap faces from startup_slice.
        _labelFont = chinese
            ? Localization?.Font ?? Localization?.OptionsFont
            : Assets.Font("DwarvenTodcraft18");
        _backFontEn = Assets.Font("DwarvenTodcraft36GreenInset");
        _backFontHoverEn = Assets.Font("DwarvenTodcraft36BrightGreenInset") ?? _backFontEn;
        _backFontCn = chinese ? Localization?.BigFont ?? Localization?.Font : null;
        // r109: the original CN bitmap atlas has no glyphs for 快-捷-键 / 缓 / 默 etc.
        // Covered text always uses the original bitmap faces; only a missing code point is
        // drawn by this bold system fallback so the new labels stay readable.
        _cjkFallback = new SystemFont
        {
            FontNames = new[]
            {
                "Microsoft YaHei", "Microsoft YaHei UI", "SimHei", "Noto Sans CJK SC",
                "Source Han Sans SC", "PingFang SC", "WenQuanYi Micro Hei", "Arial Unicode MS",
            },
            FontWeight = 600,
            AllowSystemFallback = true,
        };

        _checkboxOff = Assets.Texture("options_checkbox0.png") ?? Assets.Texture("options_checkbox_off.png");
        _checkboxOn = Assets.Texture("options_checkbox1.png") ?? Assets.Texture("options_checkbox_on.png");
        _backNormal = Assets.Texture("options_backtogamebutton0.png") ?? Assets.Texture("options_button.png");
        _backDownTexture = Assets.Texture("options_backtogamebutton2.png") ?? Assets.Texture("options_button_down.png");

        // Both 4:3 and 16:9 use the ORIGINAL 800x600 challenge page: at 4:3 it is drawn 1:1,
        // at 16:9 the exact same bitmap is widened with a horizontal 9-slice (see _Draw).
        // The almanac paper remains only a last-resort fallback when the challenge file is missing.
        _originalChallenge = Localization?.Texture("images/Challenge_Background.jpg")
                             ?? Assets.Texture("images/Challenge_Background.jpg")
                             ?? Assets.Texture("Challenge_Background.jpg");
        _originalBackground = _originalChallenge ?? Assets.Texture("images/Almanac_IndexBack.jpg");

        _rows.Add(new SettingRow
        {
            Id = "widescreen16x9",
            Rect = WidescreenCheckboxRect,
            LabelKey = "OPTIONS_WIDESCREEN",
            LabelFallback = chinese ? "16:9 屏幕" : "16:9 Widescreen",
            Read = () => MenuSettings.Widescreen16x9,
            Toggle = ToggleWidescreen,
        });
        // r160: "Extra Balance Adjustments" takes the slot freed by the removed r144 HD option:
        // directly below 16:9 (471,212). Default ON keeps the port's previous behaviour.
        _rows.Add(new SettingRow
        {
            Id = "extraBalance",
            Rect = ExtraBalanceCheckboxRect,
            LabelKey = "OPTIONS_EXTRA_BALANCE_ADJUSTMENTS",
            LabelFallback = chinese ? "额外平衡性调整" : "Extra Balance Adjustments",
            Read = () => MenuSettings.ExtraBalanceAdjustments,
            Toggle = ToggleExtraBalanceAdjustments,
        });
        // r144: user removed the More Settings HD Textures option.
        _rows.Add(new SettingRow
        {
            Id = "bigSun",
            Rect = BigSunCheckboxRect,
            LabelKey = "OPTIONS_BIG_SUN",
            LabelFallback = chinese ? "大阳光" : "Big Sun",
            Read = () => MenuSettings.BigSun,
            Toggle = ToggleBigSun,
        });
        _rows.Add(new SettingRow
        {
            Id = "autoCollect",
            Rect = AutoCollectCheckboxRect,
            LabelKey = "OPTIONS_AUTO_COLLECT",
            LabelFallback = chinese ? "自动收集" : "Auto Collect",
            Read = () => MenuSettings.AutoCollect,
            Toggle = ToggleAutoCollect,
        });

        var viewport = GetViewport();
        if (viewport != null)
            viewport.SizeChanged += OnViewportSizeChanged;
        GD.Print($"MORE SETTINGS open rows={_rows.Count} extraBalance={MenuSettings.ExtraBalanceAdjustments} " +
                 $"bigSun={MenuSettings.BigSun} autoCollect={MenuSettings.AutoCollect} " +
                 $"fpsLimit={MenuSettings.PerformanceFpsLimit} showStats={MenuSettings.ShowPerformanceStats} " +
                 $"cjkFallback={(chinese ? _cjkFallback.HasChar('键') + "/" + _cjkFallback.HasChar('捷') : "na")} " +
                 $"background={BackgroundKind} hd={HdTexturePack.Describe()} {WidescreenLayout.DescribeState()} " +
                 $"fourThreeBackground={(GodotObject.IsInstanceValid(_originalBackground) ? _originalBackground!.GetWidth() + "x" + _originalBackground!.GetHeight() : "missing")}");
        QueueRedraw();
    }

    public override void _ExitTree()
    {
        s_livePages.Remove(this);
        var viewport = GetViewport();
        if (viewport != null && GodotObject.IsInstanceValid(viewport))
            viewport.SizeChanged -= OnViewportSizeChanged;
    }

    private void OnViewportSizeChanged() => QueueRedraw();

    private string L(string key, string fallback) => Localization?.Get(key, fallback) ?? fallback;

    /// <summary>r105: migrated 16:9 option — immediate apply + persistence, no scene reload.</summary>
    private void ToggleWidescreen()
    {
        MenuSettings.Widescreen16x9 = !MenuSettings.Widescreen16x9;
        try { MenuSettings.Save(); }
        catch (Exception exception) { GD.PushWarning($"MORE SETTINGS save failed: {exception.Message}"); }
        MenuAudio.PlayClick();
        WidescreenLayout.ApplyDisplayMode(MenuSettings.Widescreen16x9, resizeWindow: true);
        GD.Print($"MORE SETTINGS widescreen16x9 toggled: {MenuSettings.Widescreen16x9} {WidescreenLayout.DescribeState()} " +
                 $"background={BackgroundKind}");
        QueueRedraw();
    }

    /// <summary>
    /// r160 "Extra Balance Adjustments": master switch for the port-only balance changes
    /// (currently the Threepeater edge-lane compensation). Persisted immediately to
    /// gameplay/extra_balance_adjustments; the rules read the live switch, so the next volley
    /// already obeys the new value. ON = port compensation, OFF = original game.
    /// </summary>
    private void ToggleExtraBalanceAdjustments()
    {
        MenuSettings.ExtraBalanceAdjustments = !MenuSettings.ExtraBalanceAdjustments;
        SaveSettingsQuiet("extraBalance");
        MenuAudio.PlayClick();
        GD.Print($"MORE SETTINGS extraBalance toggled: {MenuSettings.ExtraBalanceAdjustments} " +
                 $"cfg=gameplay/extra_balance_adjustments={(MenuSettings.ExtraBalanceAdjustments ? "true" : "false")}");
        QueueRedraw();
    }

    /// <summary>
    /// r107: HD texture mode (video/hd_textures, default OFF). Persist, refresh this page's own
    /// textures immediately, re-upload every live tracked texture in place (r108: covers the
    /// current level's MenuAssets/Reanim/particles/shadows/coins too), and mark the page so the
    /// main-menu host re-creates its asset layer on Back. Level hosts invalidate their opaque
    /// raster caches on the page's Closed callback; no level reload / RNG advance is involved.
    /// </summary>
    private void ToggleHdTextures()
    {
        MenuSettings.HdTextures = !MenuSettings.HdTextures;
        try { MenuSettings.Save(); }
        catch (Exception exception) { GD.PushWarning($"MORE SETTINGS save failed: {exception.Message}"); }
        MenuAudio.PlayClick();
        HdTexturePack.InvalidateCaches();
        var refresh = HdTexturePack.RefreshRegisteredTextures();
        HdTexturesToggled = true;
        RefreshTexturesForHdMode();
        GD.Print($"MORE SETTINGS hdTextures toggled: {MenuSettings.HdTextures} {HdTexturePack.Describe()} " +
                 $"refresh=[{refresh}] (live textures updated in place; main menu still rebuilds on Back)");
        QueueRedraw();
    }

    /// <summary>r109 "Big Sun": persisted immediately; future sun values read it live.</summary>
    private void ToggleBigSun()
    {
        MenuSettings.BigSun = !MenuSettings.BigSun;
        SaveSettingsQuiet("bigSun");
        MenuAudio.PlayClick();
        GD.Print($"MORE SETTINGS bigSun toggled: {MenuSettings.BigSun} cfg={(MenuSettings.BigSun ? "big_sun=true" : "big_sun=false")}");
        QueueRedraw();
    }

    /// <summary>r109 "Auto Collect": persisted immediately; future sun/coin spawns read it live.</summary>
    private void ToggleAutoCollect()
    {
        MenuSettings.AutoCollect = !MenuSettings.AutoCollect;
        SaveSettingsQuiet("autoCollect");
        MenuAudio.PlayClick();
        GD.Print($"MORE SETTINGS autoCollect toggled: {MenuSettings.AutoCollect} cfg={(MenuSettings.AutoCollect ? "auto_collect=true" : "auto_collect=false")}");
        QueueRedraw();
    }

    private static void SaveSettingsQuiet(string context)
    {
        try { MenuSettings.Save(); }
        catch (Exception exception) { GD.PushWarning($"MORE SETTINGS {context} save failed: {exception.Message}"); }
    }

    /// <summary>Re-read the handful of textures this page draws through a fresh MenuAssets so the
    /// page backdrop/checkbox reflect the just-toggled HD mode (never touches wide art).</summary>
    private void RefreshTexturesForHdMode()
    {
        if (Assets == null || string.IsNullOrWhiteSpace(Assets.RootPath))
            return;
        var fresh = new MenuAssets(Assets.RootPath);
        _checkboxOff = fresh.Texture("options_checkbox0.png") ?? fresh.Texture("options_checkbox_off.png");
        _checkboxOn = fresh.Texture("options_checkbox1.png") ?? fresh.Texture("options_checkbox_on.png");
        _backNormal = fresh.Texture("options_backtogamebutton0.png") ?? fresh.Texture("options_button.png");
        _backDownTexture = fresh.Texture("options_backtogamebutton2.png") ?? fresh.Texture("options_button_down.png");
        _originalChallenge = Localization?.Texture("images/Challenge_Background.jpg")
                             ?? fresh.Texture("images/Challenge_Background.jpg")
                             ?? fresh.Texture("Challenge_Background.jpg");
        _originalBackground = _originalChallenge ?? fresh.Texture("images/Almanac_IndexBack.jpg");
    }

    private static void DrawBaseline(CanvasItem canvas, MenuFont? font, string text, float originX,
        float baselineY, float scale, Color color)
    {
        if (font == null || string.IsNullOrEmpty(text))
            return;
        var bounds = font.InkBounds(text, scale);
        font.Draw(canvas, text, new Vector2(originX + bounds.Left, baselineY + bounds.Top), scale, color);
    }

    private static void DrawBaselineRight(CanvasItem canvas, MenuFont? font, string text, float rightX,
        float baselineY, Color color)
    {
        if (font == null || string.IsNullOrEmpty(text))
            return;
        DrawBaseline(canvas, font, text, rightX - font.Measure(text, 1f), baselineY, 1f, color);
    }

    private static void DrawBaselineCentered(CanvasItem canvas, MenuFont? font, string text, float centerX,
        float baselineY, float scale, Color color)
    {
        if (font == null || string.IsNullOrEmpty(text))
            return;
        DrawBaseline(canvas, font, text, centerX - font.Measure(text, scale) * 0.5f, baselineY, scale, color);
    }

    private static void DrawBaselineCenteredWithOutline(CanvasItem canvas, MenuFont? font, string text,
        float centerX, float baselineY, float scale, Color color, Color outline, int pixels)
    {
        if (font == null || string.IsNullOrEmpty(text))
            return;
        var bounds = font.InkBounds(text, scale);
        font.DrawWithOutline(canvas, text,
            new Vector2(centerX - font.Measure(text, scale) * 0.5f + bounds.Left, baselineY + bounds.Top),
            scale, color, outline, pixels);
    }

    private static void DrawCnGlyphPass(CanvasItem canvas, MenuFont font, string text, float penX,
        float cellTop, Color color)
    {
        var pen = penX;
        foreach (var character in text)
        {
            var one = character.ToString();
            if (character != ' ' && character != '\t' && character != '\n' && character != '\r')
            {
                var bounds = font.InkBounds(one, 1f);
                font.Draw(canvas, one, new Vector2(pen + bounds.Left, cellTop), 1f, color);
            }
            pen += Math.Max(1f, font.Measure(one, 1f) - 1f);
        }
    }

    private static void DrawCnGlyphText(CanvasItem canvas, MenuFont? font, string text, float penX,
        float cellTop, Color fill, float shadowDx = 1f, float shadowDy = 1f)
    {
        if (font == null || string.IsNullOrEmpty(text))
            return;
        DrawCnGlyphPass(canvas, font, text, penX + shadowDx, cellTop + shadowDy, Colors.Black);
        DrawCnGlyphPass(canvas, font, text, penX, cellTop, fill);
    }

    private static float CnNativeWidth(MenuFont font, string text)
    {
        var width = 0f;
        foreach (var character in text)
            width += Math.Max(1f, font.Measure(character.ToString(), 1f) - 1f);
        return width;
    }

    public override void _Draw()
    {
        DrawPageBackground();
        if (_hotkeysPageOpen)
        {
            DrawHotkeysPage();
            return;
        }
        if (_fpsDisplayPageOpen)
        {
            DrawFpsDisplayPage();
            return;
        }

        var title = L("MORE_SETTINGS", "More Settings");
        DrawBaselineCentered(this, _titleFont, title, 400f, 60f, 1f, TitleGrey);

        foreach (var row in _rows)
        {
            // Chinese labels are supplied by the row's localized fallback: the shared
            // StartupLocalization._strings map always contains the English base table, so
            // Get("OPTIONS_WIDESCREEN") would otherwise return the English caption in CN.
            var label = Localization?.IsChinese == true ? row.LabelFallback : L(row.LabelKey, row.LabelFallback);
            var checkbox = row.Rect;
            if (Localization?.IsChinese == true && _labelFont != null)
            {
                DrawCnGlyphText(this, _labelFont, label,
                    checkbox.Position.X - 9f - CnNativeWidth(_labelFont, label),
                    checkbox.Position.Y + 2f, CnLabelColor);
            }
            else
            {
                DrawBaselineRight(this, _labelFont, label, checkbox.Position.X - 9f,
                    checkbox.Position.Y + 22f, LabelColor);
            }
            var image = row.Read() ? _checkboxOn : _checkboxOff;
            if (image != null)
                DrawTextureRect(image, new Rect2(checkbox.Position, image.GetSize()), false, Colors.White);
            else
                DrawRect(new Rect2(checkbox.Position, new Vector2(42f, 39f)),
                    row.Read() ? new Color(0.25f, 0.8f, 0.25f) : new Color(0.2f, 0.25f, 0.3f));
        }

        DrawFpsDisplayEntryButton();
        DrawHotkeysEntryButton();
        DrawBackButton();
    }

    // ---------------------------------------------------------------------
    // r111 FPS & Display subpage: original-stone cycle button + original checkbox/title/background,
    // zero page position, never draggable. Left entry button keeps r109 HotkeysButtonRect intact.
    // ---------------------------------------------------------------------
    private void DrawFpsDisplayEntryButton()
    {
        var mouse = GetLocalMousePosition();
        var hover = FpsDisplayButtonRect.HasPoint(mouse);
        var chinese = Localization?.IsChinese == true;
        var label = chinese ? "帧率与显示" : "FPS & Display";
        DrawStoneButton(this, FpsDisplayButtonRect, label, _fpsDisplayDown && hover, hover, chinese);
    }

    private string FpsLimitButtonLabel(bool chinese) =>
        (chinese ? "帧率上限: " : "FPS Limit: ") + MenuSettings.PerformanceFpsLimit;

    private void DrawFpsDisplayPage()
    {
        var chinese = Localization?.IsChinese == true;
        var title = chinese ? "帧率与显示" : "FPS & Display";
        DrawSubpageTitle(title);
        var mouse = GetLocalMousePosition();
        // One button, not a grid: every click advances the persisted four-tier cycle and the
        // caption immediately re-renders the new current value in the original stone style.
        var hover = FpsLimitCycleButtonRect.HasPoint(mouse);
        DrawStoneButton(this, FpsLimitCycleButtonRect, FpsLimitButtonLabel(chinese),
            down: _fpsCycleDown && hover, hover: hover, chinese: chinese);

        var checkbox = ShowPerformanceStatsCheckboxRect;
        var label = chinese ? "显示 FPS/TPS" : "Show FPS/TPS";
        if (chinese && _labelFont != null)
        {
            DrawCnGlyphText(this, _labelFont, label,
                checkbox.Position.X - 9f - CnNativeWidth(_labelFont, label),
                checkbox.Position.Y + 2f, CnLabelColor);
        }
        else
        {
            DrawBaselineRight(this, _labelFont, label, checkbox.Position.X - 9f,
                checkbox.Position.Y + 22f, LabelColor);
        }
        var image = MenuSettings.ShowPerformanceStats ? _checkboxOn : _checkboxOff;
        if (image != null)
            DrawTextureRect(image, new Rect2(checkbox.Position, image.GetSize()), false, Colors.White);
        else
            DrawRect(new Rect2(checkbox.Position, new Vector2(42f, 39f)),
                MenuSettings.ShowPerformanceStats ? new Color(0.25f, 0.8f, 0.25f) : new Color(0.2f, 0.25f, 0.3f));
        // r114: two original-style accessibility checkboxes on the SAME FPS & Display subpage.
        DrawFpsDisplayCheckbox(ScreenShakeCheckboxRect, chinese ? "屏幕抖动" : "Screen Shake",
            MenuSettings.ScreenShakeEnabled, chinese);
        DrawFpsDisplayCheckbox(ExplosionFlashCheckboxRect, chinese ? "爆炸闪屏" : "Explosion Flash",
            MenuSettings.ExplosionFlashEnabled, chinese);
        DrawBackButton();
    }

    /// <summary>r114: original checkbox/title style for a boolean option on the FPS &amp; Display
    /// subpage. Chinese captions go through the mixed atlas/system-font helper because the
    /// original cn19 bitmap may lack some of the new characters; English uses the same
    /// DwarvenTodcraft18 right-aligned label as Show FPS/TPS.</summary>
    private void DrawFpsDisplayCheckbox(Rect2 checkbox, string label, bool on, bool chinese)
    {
        if (chinese && _labelFont != null)
        {
            var width = MixedCnWidth(_labelFont, label);
            DrawMixedCnLine(this, _labelFont, label, checkbox.Position.X - 9f - width,
                checkbox.Position.Y + 2f, CnLabelColor, 1f, 1f);
        }
        else
        {
            DrawBaselineRight(this, _labelFont, label, checkbox.Position.X - 9f,
                checkbox.Position.Y + 22f, LabelColor);
        }
        var image = on ? _checkboxOn : _checkboxOff;
        if (image != null)
            DrawTextureRect(image, new Rect2(checkbox.Position, image.GetSize()), false, Colors.White);
        else
            DrawRect(new Rect2(checkbox.Position, new Vector2(42f, 39f)),
                on ? new Color(0.25f, 0.8f, 0.25f) : new Color(0.2f, 0.25f, 0.3f));
    }

    private void DrawSubpageTitle(string title)
    {
        var chinese = Localization?.IsChinese == true;
        if (chinese && _titleFont != null)
        {
            if (_titleFont.Covers(title))
            {
                DrawBaselineCentered(this, _titleFont, title, 400f, 60f, 1f, TitleGrey);
            }
            else
            {
                var width = MixedCnWidth(_titleFont, title);
                DrawMixedCnLine(this, _titleFont, title, 400f - width * 0.5f, 60f - _titleFont.Base, TitleGrey);
            }
        }
        else
        {
            DrawBaselineCentered(this, _titleFont, title, 400f, 60f, 1f, TitleGrey);
        }
    }

    // ---------------------------------------------------------------------
    // r109 hotkey settings subpage (same normal page, same original background/9-slice).
    // ---------------------------------------------------------------------
    private string HotkeyLabel(int index)
    {
        var chinese = Localization?.IsChinese == true;
        if (index < 0 || index >= MenuSettings.HotkeyActionCount)
            return string.Empty;
        if (index < MenuSettings.HotkeySlotCount)
            return chinese ? $"植物槽 {index + 1}" : $"Seed Slot {index + 1}";
        if (index == MenuSettings.HotkeyShovelIndex)
            return chinese ? "铲子" : "Shovel";
        if (index == MenuSettings.HotkeySlowIndex)
            return chinese ? "速度循环" : "Speed Cycle";
        if (index == MenuSettings.HotkeyFullscreenIndex)
            return chinese ? "全屏" : "Fullscreen";
        if (index == MenuSettings.HotkeyPlantHealthIndex)
            return chinese ? "植物血量" : "Plant HP";
        if (index == MenuSettings.HotkeyZombieHealthIndex)
            return chinese ? "僵尸血量" : "Zombie HP";
        return string.Empty;
    }

    /// <summary>Display name of a bound key code (uppercase ASCII: TAB, Q, 1, SPACE, ...).</summary>
    public static string HotkeyKeyName(Key key)
    {
        if (key == Key.None)
            return "NONE";
        var name = OS.GetKeycodeString(key);
        if (string.IsNullOrWhiteSpace(name))
            name = key.ToString();
        return name.Trim().ToUpperInvariant();
    }

    private string HotkeyDisplayText(int index)
    {
        var label = HotkeyLabel(index);
        if (index == _waitingHotkeyRow)
            return label + ": ...";
        var key = MenuSettings.GetHotkey(index);
        var keyName = key == Key.None
            ? (Localization?.IsChinese == true ? "无" : "None")
            : HotkeyKeyName(key);
        return label + ": " + keyName;
    }

    private Texture2D? ResolveStoneTexture(string name) => Assets.Texture("images/" + name) ?? Assets.Texture(name);

    private void DrawStoneButton(CanvasItem canvas, Rect2 rect, string label, bool down, bool hover, bool chinese)
    {
        if (!chinese)
        {
            StoneButtonArt.Draw(canvas, rect, label, down, hover, false, ResolveStoneTexture, Assets.Font, CnGreen, CnGreenHover);
            return;
        }
        // Same original button slices + CN caption layout as StoneButtonArt.Draw; the caption
        // path also covers the handful of CJK code points missing from the old bitmap atlas.
        StoneButtonArt.Draw(canvas, rect, string.Empty, down, hover, true, ResolveStoneTexture, Assets.Font, CnGreen, CnGreenHover);
        var font = Assets.Font("cn19") ?? _labelFont;
        if (font == null)
            return;
        var textWidth = MixedCnWidth(font, label);
        var penX = rect.Position.X + (rect.Size.X - textWidth) * 0.5f + 1f + (down ? 1f : 0f);
        var cellTop = rect.Position.Y + 9f + (down ? 1f : 0f);
        var fill = hover || down ? CnGreenHover : CnGreen;
        DrawMixedCnLine(canvas, font, label, penX, cellTop, fill, -2f, -1f);
    }

    private void DrawHotkeysEntryButton()
    {
        var mouse = GetLocalMousePosition();
        var hover = HotkeysButtonRect.HasPoint(mouse);
        var chinese = Localization?.IsChinese == true;
        var label = chinese ? "快捷键" : "Hotkeys";
        DrawStoneButton(this, HotkeysButtonRect, label, _hotkeysDown && hover, hover, chinese);
    }

    private void DrawHotkeysPage()
    {
        var chinese = Localization?.IsChinese == true;
        var title = chinese ? "快捷键" : "Hotkeys";
        if (chinese && _titleFont != null)
        {
            if (_titleFont.Covers(title))
            {
                DrawBaselineCentered(this, _titleFont, title, 400f, 60f, 1f, TitleGrey);
            }
            else
            {
                var width = MixedCnWidth(_titleFont, title);
                DrawMixedCnLine(this, _titleFont, title, 400f - width * 0.5f, 60f - _titleFont.Base, TitleGrey);
            }
        }
        else
        {
            DrawBaselineCentered(this, _titleFont, title, 400f, 60f, 1f, TitleGrey);
        }
        DrawHotkeyHint(chinese);
        var mouse = GetLocalMousePosition();
        var hoverRow = HotkeyRowIndexAt(HotkeyHoverPoint);
        for (var i = 0; i < MenuSettings.HotkeyActionCount; i++)
        {
            var rect = HotkeyRowRectAt(i);
            var hover = i == hoverRow;
            var selected = i == _selectedHotkeyRow;
            var waiting = i == _waitingHotkeyRow;
            DrawStoneButton(this, rect, HotkeyDisplayText(i), down: waiting, hover: hover || selected, chinese: chinese);
        }
        DrawStoneButton(this, HotkeyResetRect, chinese ? "重置" : "Reset",
            _resetDown && HotkeyResetRect.HasPoint(mouse), HotkeyResetRect.HasPoint(mouse), chinese);
        DrawStoneButton(this, HotkeyClearRect, chinese ? "清空" : "Clear",
            _clearDown && HotkeyClearRect.HasPoint(mouse), HotkeyClearRect.HasPoint(mouse), chinese);
        DrawBackButton();
    }

    private void DrawHotkeyHint(bool chinese)
    {
        if (chinese && _labelFont != null)
        {
            var text = _waitingHotkeyRow >= 0
                ? "正在等待新的按键...  Esc 取消"
                : "点击项目，再按新的按键；Esc 取消，冲突互换。";
            var width = MixedCnWidth(_labelFont, text);
            var color = _waitingHotkeyRow >= 0 ? new Color(0.62f, 0.25f, 0.08f, 1f) : LabelColor;
            // r138: rows now start at y=124 (15 actions fill the 3x5 grid), so the hint moves up
            // 6px to keep the same clear gap above the first row.
            DrawMixedCnLine(this, _labelFont, text, 400f - width * 0.5f, 94f, color, 1f, 1f);
        }
        else if (!chinese && _labelFont != null)
        {
            var text = _waitingHotkeyRow >= 0
                ? "Waiting for a key...  Esc cancels"
                : "Click an item, then press a new key. Esc cancels; conflicts swap.";
            DrawBaselineCentered(this, _labelFont, text, 400f, 110f, 1f, LabelColor);
        }
    }

    // --- mixed original-bitmap / missing-glyph fallback caption helpers -----------------
    private float MixedCnWidth(MenuFont font, string text)
    {
        var width = 0f;
        var fontSize = font.Base + 2;
        foreach (var character in text)
        {
            var one = character.ToString();
            if (font.Covers(one))
            {
                width += Math.Max(1f, font.Measure(one, 1f) - 1f);
            }
            else if (_cjkFallback != null)
            {
                width += _cjkFallback.GetStringSize(one, HorizontalAlignment.Left, -1, fontSize).X;
            }
        }
        return width;
    }

    private float MixedCnPass(CanvasItem canvas, MenuFont font, string text, float penX, float cellTop, Color color)
    {
        var pen = penX;
        var fontSize = font.Base + 2;
        foreach (var character in text)
        {
            var one = character.ToString();
            if (character is ' ' or '\t' or '\n' or '\r')
            {
                pen += Math.Max(1f, font.Measure(one, 1f) - 1f);
                continue;
            }
            if (font.Covers(one))
            {
                var bounds = font.InkBounds(one, 1f);
                font.Draw(canvas, one, new Vector2(pen + bounds.Left, cellTop), 1f, color);
                pen += Math.Max(1f, font.Measure(one, 1f) - 1f);
            }
            else if (_cjkFallback != null)
            {
                var width = _cjkFallback.GetStringSize(one, HorizontalAlignment.Left, -1, fontSize).X;
                canvas.DrawString(_cjkFallback, new Vector2(pen, cellTop + fontSize * 0.88f), one,
                    HorizontalAlignment.Left, -1, fontSize, color);
                pen += MathF.Max(1f, width);
            }
        }
        return pen - penX;
    }

    private void DrawMixedCnLine(CanvasItem canvas, MenuFont font, string text, float penX, float cellTop,
        Color fill, float shadowDx = 0f, float shadowDy = 0f)
    {
        if (shadowDx != 0f || shadowDy != 0f)
            MixedCnPass(canvas, font, text, penX + shadowDx, cellTop + shadowDy, Colors.Black);
        MixedCnPass(canvas, font, text, penX, cellTop, fill);
    }

    private void DrawPageBackground()
    {
        if (WidescreenArt.IsActive(this) && _originalChallenge != null)
        {
            var origin = WidescreenArt.Origin1066(this);
            // r106: horizontal 9-slice of the ORIGINAL 800x600 art only. The original
            // outer frame / title stone bar / paper content panel now span the wide page.
            if (WidescreenArt.DrawOriginalChallengeWide(this, _originalChallenge, origin))
                return;
        }
        if (_originalBackground != null)
        {
            DrawTextureRect(_originalBackground, SurfaceRect, false, Colors.White);
            return;
        }
        DrawRect(SurfaceRect, PaperFallback);
    }

    private void DrawBackButton()
    {
        var hover = BackButtonRect.HasPoint(GetLocalMousePosition());
        var down = _backDown && hover;
        var texture = down && _backDownTexture != null ? _backDownTexture : _backNormal;
        if (texture != null)
            DrawTextureRect(texture, BackButtonRect, false, Colors.White);
        else
            DrawRect(BackButtonRect, new Color(0.3f, 0.31f, 0.4f));

        var label = L("MORE_SETTINGS_BACK", "Back");
        if (Localization?.IsChinese == true)
        {
            var cnFont = _backFontCn;
            if (cnFont == null)
                return;
            var fill = hover || down ? CnGreenHover : CnGreen;
            var penX = BackButtonRect.Position.X + BackButtonRect.Size.X * 0.5f - 1f -
                       CnNativeWidth(cnFont, label) * 0.5f + (down ? 2f : 0f);
            var cellTop = BackButtonRect.Position.Y + (down ? 1f : -5f) + 34f;
            DrawCnGlyphText(this, cnFont, label, penX, cellTop, fill, -2f, -1f);
            return;
        }
        var font = hover || down ? _backFontHoverEn : _backFontEn;
        if (font == null)
            return;
        var offsetY = down ? -4f : -5f;
        var baseline = BackButtonRect.Position.Y + offsetY +
                       (BackButtonRect.Size.Y - font.Base / 6f - 1f + font.Base) / 2f;
        DrawBaselineCenteredWithOutline(this, font, label,
            BackButtonRect.Position.X - 2f + BackButtonRect.Size.X * 0.5f, baseline, 1f, Colors.White,
            new Color(0f, 0f, 0f, 0f), 0);
    }

    public override bool _HasPoint(Vector2 point)
    {
        var half = WidescreenLayout.ContentOffset(GetViewport().GetVisibleRect().Size).X;
        if (half <= 0.01f)
            return point.X >= 0f && point.Y >= 0f && point.X < 800f && point.Y < 600f;
        return point.X >= -half - 0.01f && point.X <= 800f + half + 0.01f &&
               point.Y >= -0.01f && point.Y <= 600f + 0.01f;
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (_closed)
            return;
        if (@event is InputEventMouseMotion motion)
        {
            // r106: normal page, no DialogDrag. Motion only refreshes hover feedback.
            // r138: remember the local pointer position for the hotkey hover index (the
            // painted hover and HotkeyHoverRow read the same last-motion position).
            _hoverLocal = motion.Position;
            _hasHoverLocal = true;
            QueueRedraw();
            AcceptEvent();
            return;
        }
        if (@event is not InputEventMouseButton mouse)
            return;
        if (_hotkeysPageOpen)
        {
            HandleHotkeysMouse(mouse);
            return;
        }
        if (_fpsDisplayPageOpen)
        {
            HandleFpsDisplayMouse(mouse);
            return;
        }
        if (mouse.ButtonIndex != MouseButton.Left)
            return;
        if (mouse.Pressed)
        {
            var position = mouse.Position;
            foreach (var row in _rows)
            {
                if (!row.Rect.HasPoint(position))
                    continue;
                row.Toggle();
                AcceptEvent();
                return;
            }
            if (FpsDisplayButtonRect.HasPoint(position))
            {
                _fpsDisplayDown = true;
                _hotkeysDown = false;
                _backDown = false;
                QueueRedraw();
                AcceptEvent();
                return;
            }
            if (HotkeysButtonRect.HasPoint(position))
            {
                _hotkeysDown = true;
                _fpsDisplayDown = false;
                _backDown = false;
                QueueRedraw();
                AcceptEvent();
                return;
            }
            if (BackButtonRect.HasPoint(position))
            {
                _backDown = true;
                _hotkeysDown = false;
                _fpsDisplayDown = false;
                QueueRedraw();
                AcceptEvent();
                return;
            }
            // Blank/title/paper presses do NOT start any drag in r106 (normal page).
            _backDown = false;
            _hotkeysDown = false;
            _fpsDisplayDown = false;
            AcceptEvent();
            return;
        }
        if (_fpsDisplayDown)
        {
            _fpsDisplayDown = false;
            var insideFps = FpsDisplayButtonRect.HasPoint(mouse.Position);
            QueueRedraw();
            if (insideFps)
                OpenFpsDisplayPage();
            AcceptEvent();
            return;
        }
        if (_hotkeysDown)
        {
            _hotkeysDown = false;
            var inside = HotkeysButtonRect.HasPoint(mouse.Position);
            QueueRedraw();
            if (inside)
                OpenHotkeysPage();
            AcceptEvent();
            return;
        }
        if (_backDown)
        {
            _backDown = false;
            var inside = BackButtonRect.HasPoint(mouse.Position);
            QueueRedraw();
            if (inside)
                ClosePage();
            AcceptEvent();
        }
    }

    // ---------------------------------------------------------------------
    // r111 FPS & Display mouse handling: one original-stone cycle button, persisted stats
    // checkbox, and Back to main. No drag handling exists on this normal page.
    // ---------------------------------------------------------------------
    private void HandleFpsDisplayMouse(InputEventMouseButton mouse)
    {
        if (mouse.ButtonIndex != MouseButton.Left)
            return;
        var position = mouse.Position;
        if (mouse.Pressed)
        {
            if (FpsLimitCycleButtonRect.HasPoint(position))
            {
                _fpsCycleDown = true;
                _backDown = false;
                QueueRedraw();
                AcceptEvent();
                return;
            }
            if (ShowPerformanceStatsCheckboxRect.HasPoint(position))
            {
                ToggleShowPerformanceStats();
                AcceptEvent();
                return;
            }
            if (ScreenShakeCheckboxRect.HasPoint(position))
            {
                ToggleScreenShake();
                AcceptEvent();
                return;
            }
            if (ExplosionFlashCheckboxRect.HasPoint(position))
            {
                ToggleExplosionFlash();
                AcceptEvent();
                return;
            }
            if (BackButtonRect.HasPoint(position))
            {
                _backDown = true;
                _fpsCycleDown = false;
                QueueRedraw();
                AcceptEvent();
                return;
            }
            _backDown = false;
            _fpsCycleDown = false;
            AcceptEvent();
            return;
        }
        if (_fpsCycleDown)
        {
            _fpsCycleDown = false;
            var insideCycle = FpsLimitCycleButtonRect.HasPoint(position);
            QueueRedraw();
            if (insideCycle)
                CycleFpsLimit();
            AcceptEvent();
            return;
        }
        if (!_backDown)
            return;
        _backDown = false;
        var insideBack = BackButtonRect.HasPoint(position);
        QueueRedraw();
        if (insideBack)
            LeaveFpsDisplayPage();
        AcceptEvent();
    }

    private void OpenFpsDisplayPage()
    {
        if (_fpsDisplayPageOpen)
            return;
        _fpsDisplayPageOpen = true;
        _hotkeysPageOpen = false;
        _fpsDisplayDown = false;
        _fpsCycleDown = false;
        _hotkeysDown = false;
        _backDown = false;
        MenuAudio.PlayClick();
        GD.Print($"MORE SETTINGS fpsDisplay open limit={MenuSettings.PerformanceFpsLimit} " +
                 $"showStats={MenuSettings.ShowPerformanceStats} engineMaxFps={Engine.MaxFps} " +
                 $"screenShake={MenuSettings.ScreenShakeEnabled} explosionFlash={MenuSettings.ExplosionFlashEnabled}");
        QueueRedraw();
    }

    private void LeaveFpsDisplayPage()
    {
        if (!_fpsDisplayPageOpen)
            return;
        _fpsDisplayPageOpen = false;
        _backDown = false;
        _fpsCycleDown = false;
        _fpsDisplayDown = false;
        MenuAudio.PlayClick();
        GD.Print("MORE SETTINGS fpsDisplay back -> main");
        QueueRedraw();
    }

    /// <summary>Advance the single cycle button: 30 -> 60 -> 120 -> 240 -> 30.</summary>
    private void CycleFpsLimit()
    {
        var from = MenuSettings.PerformanceFpsLimit;
        var next = PerformancePreferences.NextFpsLimit(from);
        GD.Print($"MORE SETTINGS fpsCycle from={from} next={next} order=[30,60,120,240]");
        SelectFpsLimit(next);
    }

    private void SelectFpsLimit(int limit)
    {
        if (!PerformancePreferences.IsValidFpsLimit(limit))
            return;
        if (MenuSettings.PerformanceFpsLimit == limit)
        {
            GD.Print($"MORE SETTINGS fpsLimit unchanged tier={limit}");
            QueueRedraw();
            return;
        }
        MenuSettings.PerformanceFpsLimit = limit;
        SaveSettingsQuiet("fpsLimit");
        MenuAudio.PlayClick();
        var applied = PerformanceDisplay.Instance?.ApplySettingsFpsLimit("more-settings") ?? false;
        GD.Print($"MORE SETTINGS fpsLimit selected={limit} engineMaxFps={Engine.MaxFps} applied={applied} " +
                 $"reason={(PerformanceDisplay.Instance?.FpsLimitSkipReason ?? "no-autoload")} cfg=video/max_fps");
        QueueRedraw();
    }

    private void ToggleShowPerformanceStats()
    {
        MenuSettings.ShowPerformanceStats = !MenuSettings.ShowPerformanceStats;
        SaveSettingsQuiet("showPerfStats");
        MenuAudio.PlayClick();
        PerformanceDisplay.Instance?.RefreshFromSettings("more-settings");
        GD.Print($"MORE SETTINGS showPerformanceStats toggled: {MenuSettings.ShowPerformanceStats} " +
                 $"cfg=video/show_perf_stats={(MenuSettings.ShowPerformanceStats ? "true" : "false")}");
        QueueRedraw();
    }

    /// <summary>r114 "Screen Shake" (video/screen_shake, default ON): persisted immediately,
    /// applied immediately because every shake source reads MenuSettings.ScreenShakeEnabled
    /// when it draws (board ShakeBoard bounce, HouseEntry reanim shake, Plant body shake).</summary>
    private void ToggleScreenShake()
    {
        MenuSettings.ScreenShakeEnabled = !MenuSettings.ScreenShakeEnabled;
        SaveSettingsQuiet("screenShake");
        MenuAudio.PlayClick();
        GD.Print($"MORE SETTINGS screenShake toggled: {MenuSettings.ScreenShakeEnabled} " +
                 $"cfg=video/screen_shake={(MenuSettings.ScreenShakeEnabled ? "true" : "false")}");
        QueueRedraw();
    }

    /// <summary>r114 "Explosion Flash" (video/explosion_flash, default ON): persisted immediately;
    /// gates only the Doom purple / Ice blue full-screen flash, independent from Screen Shake.</summary>
    private void ToggleExplosionFlash()
    {
        MenuSettings.ExplosionFlashEnabled = !MenuSettings.ExplosionFlashEnabled;
        SaveSettingsQuiet("explosionFlash");
        MenuAudio.PlayClick();
        GD.Print($"MORE SETTINGS explosionFlash toggled: {MenuSettings.ExplosionFlashEnabled} " +
                 $"cfg=video/explosion_flash={(MenuSettings.ExplosionFlashEnabled ? "true" : "false")}");
        QueueRedraw();
    }

    // ---------------------------------------------------------------------
    // r109 hotkey subpage mouse handling: row click starts capture, original-stone
    // Reset/Clear buttons, right-click clears one row, Back returns to the main settings page.
    // ---------------------------------------------------------------------
    private void HandleHotkeysMouse(InputEventMouseButton mouse)
    {
        var position = mouse.Position;
        if (mouse.ButtonIndex == MouseButton.Right)
        {
            if (!mouse.Pressed)
                return;
            var rightRow = HotkeyRowIndexAt(position);
            if (rightRow >= 0)
            {
                ClearHotkeyAt(rightRow, "right-click");
                AcceptEvent();
            }
            return;
        }
        if (mouse.ButtonIndex != MouseButton.Left)
            return;
        if (mouse.Pressed)
        {
            var pressedRow = HotkeyRowIndexAt(position);
            if (pressedRow >= 0)
            {
                BeginHotkeyCapture(pressedRow);
                AcceptEvent();
                return;
            }
            if (HotkeyResetRect.HasPoint(position))
            {
                _resetDown = true;
                _clearDown = false;
                _backDown = false;
                QueueRedraw();
                AcceptEvent();
                return;
            }
            if (HotkeyClearRect.HasPoint(position))
            {
                _clearDown = true;
                _resetDown = false;
                _backDown = false;
                QueueRedraw();
                AcceptEvent();
                return;
            }
            if (BackButtonRect.HasPoint(position))
            {
                _backDown = true;
                _resetDown = false;
                _clearDown = false;
                QueueRedraw();
                AcceptEvent();
                return;
            }
            _resetDown = false;
            _clearDown = false;
            _backDown = false;
            AcceptEvent();
            return;
        }

        var reset = _resetDown;
        var clear = _clearDown;
        var back = _backDown;
        _resetDown = false;
        _clearDown = false;
        _backDown = false;
        if (!reset && !clear && !back)
            return;
        var insideReset = reset && HotkeyResetRect.HasPoint(position);
        var insideClear = clear && HotkeyClearRect.HasPoint(position);
        var insideBack = back && BackButtonRect.HasPoint(position);
        QueueRedraw();
        if (insideReset)
            ResetHotkeysFromInput();
        else if (insideClear)
            ClearSelectedHotkeyFromInput();
        else if (insideBack)
            LeaveHotkeysPage();
        AcceptEvent();
    }

    private void OpenHotkeysPage()
    {
        if (_hotkeysPageOpen)
            return;
        _hotkeysPageOpen = true;
        _fpsDisplayPageOpen = false;
        _waitingHotkeyRow = -1;
        _selectedHotkeyRow = -1;
        _backDown = false;
        _resetDown = false;
        _clearDown = false;
        MenuAudio.PlayClick();
        GD.Print($"MORE SETTINGS hotkeys open rows={MenuSettings.HotkeyActionCount} keys=[{HotkeyListSummary()}]");
        QueueRedraw();
    }

    private void LeaveHotkeysPage()
    {
        if (!_hotkeysPageOpen)
            return;
        _hotkeysPageOpen = false;
        _waitingHotkeyRow = -1;
        _resetDown = false;
        _clearDown = false;
        _backDown = false;
        MenuAudio.PlayClick();
        GD.Print("MORE SETTINGS hotkeys back -> main");
        QueueRedraw();
    }

    private void BeginHotkeyCapture(int index)
    {
        _selectedHotkeyRow = index;
        _waitingHotkeyRow = index;
        _resetDown = false;
        _clearDown = false;
        _backDown = false;
        MenuAudio.PlayClick();
        GD.Print($"MORE SETTINGS hotkey waiting row={s_hotkeyRowIds[index]} current={MenuSettings.GetHotkey(index)}");
        QueueRedraw();
    }

    private void CommitHotkeyBinding(Key newKey)
    {
        var action = _waitingHotkeyRow;
        if (action < 0 || action >= MenuSettings.HotkeyActionCount)
            return;
        _waitingHotkeyRow = -1;
        var oldKey = MenuSettings.GetHotkey(action);
        if (newKey == oldKey)
        {
            GD.Print($"MORE SETTINGS hotkey unchanged row={s_hotkeyRowIds[action]} key={newKey}");
            QueueRedraw();
            return;
        }
        var conflict = MenuSettings.BindHotkey(action, newKey);
        SaveSettingsQuiet("hotkey");
        MenuAudio.PlayClick();
        var swapped = conflict >= 0 ? s_hotkeyRowIds[conflict] : "none";
        GD.Print($"MORE SETTINGS hotkey bound row={s_hotkeyRowIds[action]} old={oldKey} new={newKey} " +
                 $"conflict={swapped} swap={conflict >= 0} keys=[{HotkeyListSummary()}]");
        QueueRedraw();
    }

    private void CancelHotkeyCapture(string reason)
    {
        if (_waitingHotkeyRow < 0)
            return;
        var row = _waitingHotkeyRow;
        _waitingHotkeyRow = -1;
        MenuAudio.PlayClick();
        GD.Print($"MORE SETTINGS hotkey cancel row={s_hotkeyRowIds[row]} reason={reason}");
        QueueRedraw();
    }

    private void ResetHotkeysFromInput()
    {
        MenuSettings.ResetHotkeysToDefaults();
        SaveSettingsQuiet("hotkey-reset");
        _waitingHotkeyRow = -1;
        _selectedHotkeyRow = -1;
        MenuAudio.PlayClick();
        GD.Print($"MORE SETTINGS hotkey reset defaults keys=[{HotkeyListSummary()}]");
        QueueRedraw();
    }

    private void ClearSelectedHotkeyFromInput()
    {
        var action = _waitingHotkeyRow >= 0 ? _waitingHotkeyRow : _selectedHotkeyRow;
        if (action < 0)
        {
            GD.Print("MORE SETTINGS hotkey clear ignored: no selected row");
            return;
        }
        _waitingHotkeyRow = -1;
        _selectedHotkeyRow = action;
        MenuSettings.ClearHotkey(action);
        SaveSettingsQuiet("hotkey-clear");
        MenuAudio.PlayClick();
        GD.Print($"MORE SETTINGS hotkey cleared row={s_hotkeyRowIds[action]} keys=[{HotkeyListSummary()}]");
        QueueRedraw();
    }

    private void ClearHotkeyAt(int index, string source)
    {
        if (index < 0 || index >= MenuSettings.HotkeyActionCount)
            return;
        if (_waitingHotkeyRow == index)
            _waitingHotkeyRow = -1;
        _selectedHotkeyRow = index;
        MenuSettings.ClearHotkey(index);
        SaveSettingsQuiet("hotkey-clear");
        MenuAudio.PlayClick();
        GD.Print($"MORE SETTINGS hotkey cleared row={s_hotkeyRowIds[index]} source={source} keys=[{HotkeyListSummary()}]");
        QueueRedraw();
    }

    private static string HotkeyListSummary()
    {
        var parts = new List<string>(MenuSettings.HotkeyActionCount);
        for (var i = 0; i < MenuSettings.HotkeyActionCount; i++)
            parts.Add(s_hotkeyRowIds[i] + "=" + HotkeyKeyName(MenuSettings.GetHotkey(i)));
        return string.Join(",", parts);
    }

    private void ClosePage()
    {
        if (_closed)
            return;
        _closed = true;
        MenuAudio.PlayClick();
        try { MenuSettings.Save(); }
        catch (Exception exception) { GD.PushWarning($"MORE SETTINGS close save failed: {exception.Message}"); }
        Closed?.Invoke();
        QueueFree();
    }

    public override void _Input(InputEvent @event)
    {
        if (_closed)
            return;
        if (@event is not InputEventKey key || !key.Pressed || key.Echo)
            return;
        if (_hotkeysPageOpen && _waitingHotkeyRow >= 0)
        {
            if (key.Keycode == Key.Escape)
            {
                CancelHotkeyCapture("escape");
                GetViewport().SetInputAsHandled();
                return;
            }
            var pressed = key.Keycode != Key.None ? key.Keycode : key.PhysicalKeycode;
            if (pressed != Key.None)
            {
                // "Press any key": commit the rebind (conflicts swap) and consume the event so
                // the key cannot leak into the level/menu underneath the settings page.
                CommitHotkeyBinding(pressed);
                GetViewport().SetInputAsHandled();
                return;
            }
        }
        if (key.Keycode == Key.Escape)
        {
            if (_hotkeysPageOpen)
                LeaveHotkeysPage();
            else if (_fpsDisplayPageOpen)
                LeaveFpsDisplayPage();
            else
                ClosePage();
            GetViewport().SetInputAsHandled();
        }
    }
}
