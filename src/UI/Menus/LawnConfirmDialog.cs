using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// v1.0.27 original LawnDialog-style confirmation: 13 dialog tiles + dialog_header, DwarvenTodcraft24
/// header / DwarvenTodcraft15 body in the original E0BB62 text colour (CN cn24b/cn15), and two
/// standard green-inset stone buttons (StoneButtonArt.Draw: EN GreenInset/BrightGreenInset
/// white; CN cn19 RGB(0,214,0)/(0,255,0) with the native (-2,-1) black shadow).
/// Geometry mirrors LawnDialog::CalcSize/Resize as already used by ProfileDialogOverlay
/// (two-button branch) and ModeLockedDialog (frame/wrap/body). Used for the port's rewatch-credits
/// prompt and the 1051 GameSelector ConfirmQuit dialog (DIALOG_QUIT, BUTTONS_OK_CANCEL).
/// </summary>
public partial class LawnConfirmDialog : Control
{
    private const int ScreenWidth = 800;
    private const int ScreenHeight = 600;
    private const int DialogHeaderOffset = 45;
    private const int CenterRowHeight = 54;
    private const int TopMidWidth = 93;
    private const int TopLeftWidth = 107;
    private const int TopRightWidth = 120;
    private const int TopHeight = 97;
    private const int BottomHeight = 112;
    private const int HeaderImageWidth = 187;
    private const int ButtonHeight = 46;
    private const int ButtonMidWidth = 46;
    private const int ButtonMinWidth = 71;
    // v1.1.8 (1051 LawnDialog rule, same as v1.1.7 ProfileDialogOverlay / v1.0.27 B31):
    // CN dialog header = cn24b * 24/26 (the 1051 CN header face advances 24px, ours 26px),
    // shifted 10px left of the dialog centre; CN dialog body = cn13 with the 1051
    // DwarvenTodcraft15 line spacing of 24px (not cn15, not cn13's 19px line box).
    private const float CnHeaderScale = 24f / 26f;
    // Calibrated on docs/evidence/v1.1.8/fonts/reference/10_quit_mainmenu_dialog.png: the CN
    // header string comes from LawnStrings as "退出 " (trailing padding space is part of the
    // measured width), so only a further 5px left shift is needed (ink centre 387 vs dialog 399.5).
    private const float CnHeaderShiftX = 5f;
    private const float CnBodyLineHeight = 24f;
    private static readonly Color DialogTextColor = new(224f / 255f, 187f / 255f, 98f / 255f, 1f);
    private static readonly Color CnGreen = new(0f, 214f / 255f, 0f, 1f);
    private static readonly Color CnGreenHover = new(0f, 1f, 0f, 1f);

    public StartupAssets Assets = null!;
    public StartupLocalization? Localization;
    public string Kind = "confirm";
    public string HeaderKey = string.Empty;
    public string HeaderFallbackEn = string.Empty;
    public string HeaderFallbackCn = string.Empty;
    public string BodyKey = string.Empty;
    public string BodyFallbackEn = string.Empty;
    public string BodyFallbackCn = string.Empty;
    public string PrimaryLabelKey = "DIALOG_BUTTON_OK";
    public string PrimaryFallbackEn = "OK";
    public string PrimaryFallbackCn = "确定";
    public string SecondaryLabelKey = "DIALOG_BUTTON_CANCEL";
    public string SecondaryFallbackEn = "CANCEL";
    public string SecondaryFallbackCn = "取消";
    public Action<string>? PlayCue;
    public Action? Accepted;
    public Action? Cancelled;
    public Action? Closed;

    private bool _chinese;
    private bool _closed;
    private string _header = string.Empty;
    private string _body = string.Empty;
    private string _primaryLabel = string.Empty;
    private string _secondaryLabel = string.Empty;
    private List<string> _wrappedLines = new();
    private int _dialogW;
    private int _dialogH;
    private Vector2 _origin;
    private Rect2 _primaryRect;
    private Rect2 _secondaryRect;
    private int _hoverIndex = -1;
    private int _pressedIndex = -1;
    private Vector2 _pointerLocal;
    private bool _pointerFromEvent;
    private MenuFont? _headerFont;
    private MenuFont? _linesFont;
    private MenuFont? _buttonFont;
    private MenuFont? _buttonFontHover;
    private MenuFont? _cnButtonFont;
    private Texture2D? _topLeft, _topMid, _topRight;
    private Texture2D? _centerLeft, _centerMid, _centerRight;
    private Texture2D? _bottomLeft, _bottomMid, _bottomRight;
    private Texture2D? _headerImage;
    private Texture2D? _buttonLeft, _buttonMid, _buttonRight;
    private Texture2D? _buttonDownLeft, _buttonDownMid, _buttonDownRight;

    public bool IsOpen => !_closed && GodotObject.IsInstanceValid(this);
    public bool IsChinese => _chinese;
    public string HeaderText => _header;
    public string BodyText => _body;
    public string PrimaryLabel => _primaryLabel;
    public string SecondaryLabel => _secondaryLabel;
    public int DialogWidth => _dialogW;
    public int DialogHeight => _dialogH;
    public Vector2 DialogOrigin => _origin;
    public Rect2 DialogRect => new(_origin, new Vector2(_dialogW, _dialogH));
    public Rect2 PrimaryButtonRect => _primaryRect;
    public Rect2 SecondaryButtonRect => _secondaryRect;
    public int HoverIndex => _hoverIndex;
    public int PressedIndex => _pressedIndex;

    public override void _Ready()
    {
        Position = Vector2.Zero;
        Size = new Vector2(ScreenWidth, ScreenHeight);
        MouseFilter = MouseFilterEnum.Stop;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        TextureFilter = TextureFilterEnum.Linear;
        ZIndex = 4000;
        _chinese = Localization?.IsChinese == true;
        LoadFontsAndTextures();
        PickTexts();
        ComputeLayout();
        GD.Print($"LAWN_DIALOG ready kind={Kind} chinese={_chinese} w={_dialogW} h={_dialogH} origin=({_origin.X},{_origin.Y}) " +
                 $"primary=({_primaryRect.Position.X},{_primaryRect.Position.Y},{_primaryRect.Size.X},{_primaryRect.Size.Y}) " +
                 $"secondary=({_secondaryRect.Position.X},{_secondaryRect.Position.Y},{_secondaryRect.Size.X},{_secondaryRect.Size.Y}) " +
                 $"header=[{_header}] body=[{_body.Replace("\n", "\\n")}] primaryLabel=[{_primaryLabel}] secondaryLabel=[{_secondaryLabel}]");
        QueueRedraw();
    }

    private void LoadFontsAndTextures()
    {
        if (_chinese)
        {
            _headerFont = Localization?.HintFont ?? Localization?.Font;
            // v1.1.8: 1051 CN dialog lines use the cn13 face; cn15 made the body 16px/char and
            // wrapped one segment earlier than the original captures.
            _linesFont = Assets.Font("cn13") ?? Localization?.SmallFont ?? Localization?.OptionsFont ?? Localization?.Font;
            _cnButtonFont = Localization?.Font ?? Localization?.OptionsFont;
        }
        else
        {
            _headerFont = Assets.Font("DwarvenTodcraft24");
            _linesFont = Assets.Font("DwarvenTodcraft15");
            _buttonFont = Assets.Font("DwarvenTodcraft18GreenInset");
            _buttonFontHover = Assets.Font("DwarvenTodcraft18BrightGreenInset") ?? _buttonFont;
        }
        _topLeft = Assets.Texture("images/dialog_topleft.png");
        _topMid = Assets.Texture("images/dialog_topmiddle.png");
        _topRight = Assets.Texture("images/dialog_topright.png");
        _centerLeft = Assets.Texture("images/dialog_centerleft.png");
        _centerMid = Assets.Texture("images/dialog_centermiddle.png");
        _centerRight = Assets.Texture("images/dialog_centerright.png");
        _bottomLeft = Assets.Texture("images/dialog_bottomleft.png");
        _bottomMid = Assets.Texture("images/dialog_bottommiddle.png");
        _bottomRight = Assets.Texture("images/dialog_bottomright.png");
        _headerImage = Assets.Texture("images/dialog_header.png");
        _buttonLeft = Assets.Texture("images/button_left.png");
        _buttonMid = Assets.Texture("images/button_middle.png");
        _buttonRight = Assets.Texture("images/button_right.png");
        _buttonDownLeft = Assets.Texture("images/button_down_left.png");
        _buttonDownMid = Assets.Texture("images/button_down_middle.png");
        _buttonDownRight = Assets.Texture("images/button_down_right.png");
        if (_topLeft == null || _topMid == null || _topRight == null || _centerLeft == null || _centerMid == null ||
            _centerRight == null || _bottomLeft == null || _bottomMid == null || _bottomRight == null)
            GD.PrintErr("LAWN_DIALOG: dialog tiles missing");
        if (_headerFont == null || _linesFont == null)
            GD.PrintErr("LAWN_DIALOG: dialog fonts missing");
    }

    private string T(string key, string en, string cn)
    {
        var fallback = _chinese ? cn : en;
        var value = string.IsNullOrEmpty(key) ? null : Localization?.Get(key, fallback);
        return string.IsNullOrEmpty(value) ? fallback : value;
    }

    private void PickTexts()
    {
        _header = T(HeaderKey, HeaderFallbackEn, HeaderFallbackCn);
        _body = T(BodyKey, BodyFallbackEn, BodyFallbackCn);
        _primaryLabel = T(PrimaryLabelKey, PrimaryFallbackEn, PrimaryFallbackCn);
        _secondaryLabel = T(SecondaryLabelKey, SecondaryFallbackEn, SecondaryFallbackCn);
    }

    private float HeaderLineHeight(MenuFont font) => _chinese ? Math.Max(font.LineHeight, 36f) : font.LineHeight;
    private float LinesLineHeight(MenuFont font) => _chinese ? CnBodyLineHeight : font.LineHeight;

    private void ComputeLayout()
    {
        var w = 82;
        if (_headerFont != null && _header.Length > 0)
            w += Mathf.CeilToInt(_headerFont.Measure(_header, _chinese ? CnHeaderScale : 1f));
        const int imageWidth = TopLeftWidth + TopRightWidth + TopMidWidth; // 320
        if (w <= imageWidth) w = imageWidth;
        else
        {
            var rem = (w - imageWidth) % TopMidWidth;
            if (rem != 0) w += TopMidWidth - rem;
        }
        var h = 35 + 36 + DialogHeaderOffset;
        if (_headerFont != null && _header.Length > 0)
            h += (int)Mathf.Ceil(HeaderLineHeight(_headerFont)) + 10;
        if (_linesFont != null && _body.Length > 0)
        {
            w += TopMidWidth;
            _wrappedLines = WrapLines(_body, _linesFont, w - 86);
            h += (int)Mathf.Ceil(_wrappedLines.Count * LinesLineHeight(_linesFont)) + 30;
        }
        h += 24; // Dialog ctor: null button component image -> mButtonHeight = 24
        var imageHeight = TopHeight + BottomHeight + DialogHeaderOffset; // 254
        if (h < imageHeight) h = imageHeight;
        else
        {
            var rem = (h - imageHeight) % CenterRowHeight;
            if (rem != 0) h += CenterRowHeight - rem;
        }
        _dialogW = w;
        _dialogH = h;
        _origin = new Vector2(Mathf.FloorToInt((ScreenWidth - _dialogW) / 2f), Mathf.FloorToInt((ScreenHeight - _dialogH) / 2f));
        // LawnDialog::Resize BUTTONS_OK_CANCEL (two buttons): same branch as ProfileDialogOverlay.
        var areaX = 31;
        var areaY = _dialogH - 36 - ButtonHeight + 2;
        var areaWidth = _dialogW - 46 - 36 + 8;
        var extra = (areaWidth - 10) / 2 - ButtonMidWidth - ButtonMinWidth + 1;
        extra = RoundUpTiles(extra, ButtonMidWidth);
        var buttonWidth = ButtonMinWidth + extra;
        _primaryRect = new Rect2(_origin.X + areaX, _origin.Y + areaY, buttonWidth, ButtonHeight);
        _secondaryRect = new Rect2(_origin.X + areaX + areaWidth - buttonWidth, _origin.Y + areaY, buttonWidth, ButtonHeight);
    }

    private static int RoundUpTiles(int extra, int tileWidth)
    {
        if (extra <= 0) return 0;
        var remainder = extra % tileWidth;
        return remainder == 0 ? extra : extra + tileWidth - remainder;
    }

    private static List<string> WrapLines(string text, MenuFont? font, float maxWidth)
    {
        var result = new List<string>();
        if (font == null || text.Length == 0) return result;
        foreach (var paragraph in text.Split('\n'))
        {
            var words = paragraph.Split(' ');
            var line = string.Empty;
            foreach (var word in words)
            {
                var candidate = line.Length == 0 ? word : line + " " + word;
                if (font.Measure(candidate, 1f) <= maxWidth) { line = candidate; continue; }
                if (line.Length > 0) { result.Add(line); line = string.Empty; }
                var chunk = string.Empty;
                foreach (var character in word)
                {
                    var next = chunk + character;
                    if (chunk.Length > 0 && font.Measure(next, 1f) > maxWidth)
                    { result.Add(chunk); chunk = character.ToString(); }
                    else chunk = next;
                }
                line = chunk;
            }
            if (line.Length > 0 || words.Length == 0) result.Add(line);
        }
        return result;
    }

    public override bool _HasPoint(Vector2 point) => WidescreenLayout.VisibleSpanInContent(this).HasPoint(point);

    private int HitButton(Vector2 p) => _primaryRect.HasPoint(p) ? 0 : _secondaryRect.HasPoint(p) ? 1 : -1;

    private Vector2 PointerLocal => _pointerFromEvent ? _pointerLocal : GetLocalMousePosition();

    public override void _Process(double delta)
    {
        if (_closed) return;
        var hover = HitButton(PointerLocal);
        if (hover == _hoverIndex) return;
        _hoverIndex = hover;
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (_closed) return;
        if (@event is InputEventMouseMotion motion)
        {
            _pointerLocal = motion.Position;
            _pointerFromEvent = true;
            var h = HitButton(_pointerLocal);
            if (h != _hoverIndex) { _hoverIndex = h; QueueRedraw(); }
            return;
        }
        if (@event is not InputEventMouseButton mouse || mouse.ButtonIndex != MouseButton.Left)
            return;
        _pointerLocal = mouse.Position;
        _pointerFromEvent = true;
        if (mouse.Pressed)
        {
            var hit = HitButton(mouse.Position);
            if (hit >= 0)
            {
                _pressedIndex = hit;
                _hoverIndex = hit;
                PlayCue?.Invoke("grave");
                QueueRedraw();
            }
            else if (!DialogRect.HasPoint(mouse.Position))
            {
                Cancel("outside");
            }
            AcceptEvent();
            return;
        }
        if (_pressedIndex < 0) { AcceptEvent(); return; }
        var released = _pressedIndex;
        _pressedIndex = -1;
        QueueRedraw();
        if (HitButton(mouse.Position) == released)
            Activate(released, "click");
        AcceptEvent();
    }

    public override void _Input(InputEvent @event)
    {
        if (_closed) return;
        if (@event is not InputEventKey key || !key.Pressed || key.Echo)
            return;
        // LawnDialog::KeyDown: Enter/Space/Y = yes; N = no when a No button exists; Escape = cancel/no.
        if (key.Keycode is Key.Enter or Key.KpEnter or Key.Space or Key.Y)
        {
            GetViewport().SetInputAsHandled();
            Activate(0, "key:" + key.Keycode);
        }
        else if (key.Keycode is Key.Escape or Key.N)
        {
            GetViewport().SetInputAsHandled();
            Cancel("key:" + key.Keycode);
        }
    }

    public void Cancel(string reason = "direct")
    {
        if (_closed) return;
        _closed = true;
        _pressedIndex = -1;
        _hoverIndex = -1;
        GD.Print($"LAWN_DIALOG cancel kind={Kind} reason={reason}");
        Cancelled?.Invoke();
        Closed?.Invoke();
        if (GodotObject.IsInstanceValid(this)) QueueFree();
    }

    public void Activate(int index, string reason = "direct")
    {
        if (_closed) return;
        _closed = true;
        _pressedIndex = -1;
        _hoverIndex = -1;
        GD.Print($"LAWN_DIALOG activate kind={Kind} index={index} label={(index == 0 ? _primaryLabel : _secondaryLabel)} reason={reason}");
        if (index == 0) Accepted?.Invoke();
        else Cancelled?.Invoke();
        Closed?.Invoke();
        if (GodotObject.IsInstanceValid(this)) QueueFree();
    }

    public override void _Draw()
    {
        if (_closed) return;
        DrawFrame();
        DrawHeaderAndLines();
        DrawStoneButton(_primaryRect, _primaryLabel, 0);
        DrawStoneButton(_secondaryRect, _secondaryLabel, 1);
    }

    private void DrawFrame()
    {
        if (_topLeft == null || _topMid == null || _topRight == null || _centerLeft == null || _centerMid == null ||
            _centerRight == null || _bottomLeft == null || _bottomMid == null || _bottomRight == null)
        {
            DrawRect(DialogRect, new Color(0.16f, 0.17f, 0.24f, 1f));
            return;
        }
        var repeatX = (_dialogW - TopRightWidth - TopLeftWidth) / TopMidWidth;
        var repeatY = (_dialogH - TopHeight - BottomHeight - DialogHeaderOffset) / CenterRowHeight;
        var x = _origin.X;
        var y = _origin.Y + DialogHeaderOffset;
        DrawTexture(_topLeft, new Vector2(x, y)); x += TopLeftWidth;
        for (var i = 0; i < repeatX; i++) { DrawTexture(_topMid, new Vector2(x, y)); x += TopMidWidth; }
        DrawTexture(_topRight, new Vector2(x, y));
        y += TopHeight;
        for (var row = 0; row < repeatY; row++)
        {
            x = _origin.X;
            DrawTexture(_centerLeft, new Vector2(x, y)); x += TopLeftWidth;
            for (var i = 0; i < repeatX; i++) { DrawTexture(_centerMid, new Vector2(x, y)); x += TopMidWidth; }
            DrawTexture(_centerRight, new Vector2(x, y));
            y += CenterRowHeight;
        }
        x = _origin.X;
        DrawTexture(_bottomLeft, new Vector2(x, y)); x += TopLeftWidth;
        for (var i = 0; i < repeatX; i++) { DrawTexture(_bottomMid, new Vector2(x, y)); x += TopMidWidth; }
        DrawTexture(_bottomRight, new Vector2(x, y));
        if (_headerImage != null)
            DrawTexture(_headerImage, new Vector2(_origin.X + (_dialogW - HeaderImageWidth) / 2f - 5f, _origin.Y));
    }

    private void DrawHeaderAndLines()
    {
        if (_headerFont == null) return;
        var headerScale = _chinese ? CnHeaderScale : 1f;
        var headerWidth = _headerFont.Measure(_header, headerScale);
        var baseline = _origin.Y + 35f + DialogHeaderOffset + (_chinese ? 27f : _headerFont.Base);
        DrawBaseline(_headerFont, _header, _origin.X + (_dialogW - headerWidth) * 0.5f - (_chinese ? CnHeaderShiftX : 0f), baseline, DialogTextColor, headerScale);
        if (_wrappedLines.Count == 0 || _linesFont == null) return;
        var linesFont = _linesFont;
        var headerHeight = HeaderLineHeight(_headerFont);
        var top = _origin.Y + 35f + DialogHeaderOffset + headerHeight + 10f;
        var blockHeight = _wrappedLines.Count * LinesLineHeight(linesFont);
        var areaHeight = _dialogH - 36 - 24 - (top - _origin.Y) - 55;
        // -4 was measured for the EN Dw15 face; the CN cn13 face needs no extra offset against
        // the 1051 quit reference (body ink y296..308).
        top += (areaHeight - blockHeight) / 2f - (_chinese ? 0f : 4f);
        const float left = 38f;
        var areaWidth = _dialogW - 86f;
        for (var i = 0; i < _wrappedLines.Count; i++)
        {
            var line = _wrappedLines[i];
            if (line.Length == 0) continue;
            var width = linesFont.Measure(line, 1f);
            var penX = _origin.X + left + (areaWidth - width) * 0.5f;
            var lineBaseline = top + i * LinesLineHeight(linesFont) + linesFont.Base;
            DrawBaseline(linesFont, line, penX, lineBaseline, DialogTextColor);
        }
    }

    private void DrawStoneButton(Rect2 rect, string label, int index)
    {
        var hover = _hoverIndex == index;
        var down = _pressedIndex == index && hover;
        StoneButtonArt.Draw(this, rect, label, down, hover, _chinese, ResolveStoneTexture, ResolveStoneFont, CnGreen, CnGreenHover);
    }

    private Texture2D? ResolveStoneTexture(string name) => name switch
    {
        "button_left.png" => _buttonLeft,
        "button_middle.png" => _buttonMid,
        "button_right.png" => _buttonRight,
        "button_down_left.png" => _buttonDownLeft,
        "button_down_middle.png" => _buttonDownMid,
        "button_down_right.png" => _buttonDownRight,
        _ => Assets.Texture("images/" + name),
    };

    private MenuFont? ResolveStoneFont(string name)
    {
        if (_chinese)
            return name == "cn19" ? _cnButtonFont : null;
        return name == "DwarvenTodcraft18BrightGreenInset" ? _buttonFontHover : _buttonFont;
    }

    private void DrawBaseline(MenuFont font, string text, float penX, float baselineY, Color color, float scale = 1f)
    {
        if (string.IsNullOrEmpty(text)) return;
        var bounds = font.InkBounds(text, scale);
        font.Draw(this, text, new Vector2(penX + bounds.Left, baselineY + bounds.Top), scale, color);
    }
}
