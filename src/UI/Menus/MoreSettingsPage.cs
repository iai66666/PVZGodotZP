using System;
using System.Collections.Generic;
using Godot;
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
    public static readonly Rect2 WidescreenCheckboxRect = new(471f, 241f, 46f, 45f);
    /// <summary>r107: HD texture mode checkbox, second data-driven row below 16:9 (same checkbox size,
    /// 10px gap, well above the original Back slab at y=432).</summary>
    public static readonly Rect2 HdTexturesCheckboxRect = new(471f, 296f, 46f, 45f);
    public static readonly Rect2 BackButtonRect = new(218f, 432f, 360f, 100f);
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
        _rows.Add(new SettingRow
        {
            Id = "hdTextures",
            Rect = HdTexturesCheckboxRect,
            LabelKey = "OPTIONS_HD_TEXTURES",
            // cn19/cn12 lack the glyph 贴; "高清模式" is fully covered (user's own wording).
            LabelFallback = chinese ? "高清模式" : "HD Textures",
            Read = () => MenuSettings.HdTextures,
            Toggle = ToggleHdTextures,
        });

        var viewport = GetViewport();
        if (viewport != null)
            viewport.SizeChanged += OnViewportSizeChanged;
        GD.Print($"MORE SETTINGS open rows={_rows.Count} background={BackgroundKind} hd={HdTexturePack.Describe()} {WidescreenLayout.DescribeState()} " +
                 $"fourThreeBackground={(GodotObject.IsInstanceValid(_originalBackground) ? _originalBackground!.GetWidth() + "x" + _originalBackground!.GetHeight() : "missing")}");
        QueueRedraw();
    }

    public override void _ExitTree()
    {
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

        DrawBackButton();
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
            QueueRedraw();
            AcceptEvent();
            return;
        }
        if (@event is not InputEventMouseButton mouse || mouse.ButtonIndex != MouseButton.Left)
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
            if (BackButtonRect.HasPoint(position))
            {
                _backDown = true;
                QueueRedraw();
                AcceptEvent();
                return;
            }
            // Blank/title/paper presses do NOT start any drag in r106 (normal page).
            _backDown = false;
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
        if (key.Keycode == Key.Escape)
        {
            ClosePage();
            GetViewport().SetInputAsHandled();
        }
    }
}
