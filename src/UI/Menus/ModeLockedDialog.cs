using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// R166: original GameSelector locked-mode feedback = LawnMessageBox(DIALOG_MESSAGE, [MODE_LOCKED],
/// [MINIGAME|PUZZLE|SURVIVAL_LOCKED_MESSAGE], [DIALOG_BUTTON_OK], "", BUTTONS_FOOTER).
/// A modal, non-draggable LawnDialog (GameSelector.cpp 1180-1196; LawnDialog.cpp 38-155/237-383):
/// 13 original dialog tiles + dialog_header, DwarvenTodcraft24 header / DwarvenTodcraft15 body
/// in (224,187,98), centered vertically, one stone footer OK button (Dwarven18GreenInset).
/// Geometry follows LawnDialog::CalcSize/Resize (the same copied formulas as ProfileDialogOverlay),
/// centered via CenterDialog: floor((800-w)/2), floor((600-h)/2). EN minigame dialog = 413x308
/// at (193,146), matching the original reference capture en_08_minigame_locked.png.
/// OK press plays one SOUND_GRAVEBUTTON via PlayGraveButton; OK release inside closes (no extra
/// sound). Space/Enter/Y/Escape close via LawnDialog::KeyDown (no sound).
/// </summary>
public partial class ModeLockedDialog : Control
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
    // v1.1.8: 1051 LawnDialog CN typography (same rule as ProfileDialogOverlay v1.1.7 / B31):
    // header cn24b * 24/26 shifted 10px left; body cn13 with DwarvenTodcraft15's 24px line spacing.
    private const float CnHeaderScale = 24f / 26f;
    private const float CnHeaderShiftX = 10f;
    private const float CnBodyLineHeight = 24f;

    public StartupAssets Assets = null!;
    public StartupLocalization? Localization;
    public ModeUnlockKind Mode = ModeUnlockKind.None;
    public Action? Closed;
    /// <summary>Selector passes PlaySound(_grave) = SOUND_GRAVEBUTTON; called once on OK press.</summary>
    public Action? PlayGraveButton;

    private bool _chinese;
    private bool _closed;
    private string _header = string.Empty;
    private string _lines = string.Empty;
    private string _okLabel = string.Empty;
    private List<string> _wrappedLines = new();
    private int _dialogW;
    private int _dialogH;
    private Vector2 _origin;
    private Rect2 _okRect;
    private bool _hoverOk;
    private bool _pressedOk;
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
    private static readonly Color DialogTextColor = new(224f / 255f, 187f / 255f, 98f / 255f, 1f);
    private static readonly Color CnGreen = new(0f, 214f / 255f, 0f, 1f);
    private static readonly Color CnGreenHover = new(0f, 1f, 0f, 1f);

    public bool IsOpen => !_closed && GodotObject.IsInstanceValid(this);
    public string HeaderText => _header;
    public string BodyText => _lines;
    public string OkLabel => _okLabel;
    public string ModeId => Mode.ToString();
    public int DialogWidth => _dialogW;
    public int DialogHeight => _dialogH;
    public Vector2 DialogOrigin => _origin;
    public Rect2 DialogRect => new(_origin, new Vector2(_dialogW, _dialogH));
    public Rect2 OkButtonRect => _okRect;
    public bool HoverOk => _hoverOk;
    public bool PressedOk => _pressedOk;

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
        GD.Print($"LOCKED_DIALOG ready mode={Mode} chinese={_chinese} w={_dialogW} h={_dialogH} " +
                 $"origin=({_origin.X},{_origin.Y}) ok=({_okRect.Position.X},{_okRect.Position.Y},{_okRect.Size.X},{_okRect.Size.Y}) " +
                 $"header={_header} lines={_lines.Replace("\n", "\\n")}");
        QueueRedraw();
    }

    private void LoadFontsAndTextures()
    {
        if (_chinese)
        {
            _headerFont = Localization?.HintFont ?? Localization?.Font;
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
            GD.PrintErr("LOCKED_DIALOG: dialog tiles missing");
        if (_headerFont == null || _linesFont == null) GD.PrintErr("LOCKED_DIALOG: dialog fonts missing");
    }

    private void PickTexts()
    {
        _header = _chinese ? "未解锁！" : "Locked!";
        _okLabel = _chinese ? "确定" : "OK";
        _lines = Mode switch
        {
            ModeUnlockKind.Minigames => _chinese ? "进行更多新冒险来解锁迷你游戏。" : "Play more Adventure to \nunlock the Mini-games.",
            ModeUnlockKind.Puzzle => _chinese ? "进行更多新冒险来解锁解谜模式。" : "Play more Adventure to \nunlock Puzzle Mode.",
            ModeUnlockKind.Survival => _chinese ? "进行更多新冒险来解锁生存模式。" : "Play more Adventure to \nunlock Survival Mode.",
            _ => string.Empty,
        };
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
        if (_linesFont != null && _lines.Length > 0)
        {
            w += TopMidWidth;
            _wrappedLines = WrapLines(_lines, _linesFont, w - 86);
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
        // LawnDialog::Resize single yes button (BUTTONS_FOOTER).
        var areaX = 31;
        var areaY = _dialogH - 36 - ButtonHeight + 2;
        var areaWidth = _dialogW - 46 - 36 + 8;
        var extra = areaWidth - ButtonMidWidth - ButtonMinWidth + 1;
        if (extra <= 0) extra = 0;
        else if (extra % ButtonMidWidth != 0) extra += ButtonMidWidth - extra % ButtonMidWidth;
        var buttonW = ButtonMinWidth + extra;
        var bx = areaX + (areaWidth - buttonW) / 2;
        _okRect = new Rect2(_origin.X + bx, _origin.Y + areaY, buttonW, ButtonHeight);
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

    private Vector2 _pointerLocal;
    private bool _pointerFromEvent;
    private Vector2 PointerLocal => _pointerFromEvent ? _pointerLocal : GetLocalMousePosition();

    public override void _Process(double delta)
    {
        if (_closed) return;
        var hover = _okRect.HasPoint(PointerLocal);
        if (hover == _hoverOk) return;
        _hoverOk = hover;
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (_closed) return;
        if (@event is InputEventMouseMotion motion)
        {
            _pointerLocal = motion.Position;
            _pointerFromEvent = true;
            return;
        }
        if (@event is InputEventMouseButton mouse && mouse.ButtonIndex == MouseButton.Left)
        {
            if (mouse.Pressed)
            {
                if (_okRect.HasPoint(mouse.Position))
                {
                    _pressedOk = true;
                    _hoverOk = true;
                    GD.Print($"LOCKED_DIALOG gravebutton cue mode={Mode}");
                    PlayGraveButton?.Invoke();
                    QueueRedraw();
                }
                AcceptEvent();
                return;
            }
            if (!_pressedOk) { AcceptEvent(); return; }
            _pressedOk = false;
            QueueRedraw();
            if (_okRect.HasPoint(mouse.Position)) CloseFromOk("click");
            AcceptEvent();
        }
    }

    public override void _Input(InputEvent @event)
    {
        if (_closed) return;
        if (@event is InputEventKey key && key.Pressed && !key.Echo &&
            key.Keycode is Key.Enter or Key.KpEnter or Key.Space or Key.Y or Key.Escape)
        {
            // LawnDialog::KeyDown (210-234): Space/Return/y = YES footer; Escape with no No button = YES.
            GetViewport().SetInputAsHandled();
            CloseFromOk("key:" + key.Keycode);
        }
    }

    public void CloseFromOk(string reason = "direct")
    {
        if (_closed) return;
        _closed = true;
        _pressedOk = false;
        GD.Print($"LOCKED_DIALOG close mode={Mode} reason={reason}");
        Closed?.Invoke();
        QueueFree();
    }

    public override void _Draw()
    {
        if (_closed) return;
        DrawFrame();
        DrawHeaderAndLines();
        DrawStoneButton();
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
        // Original WriteWordWrapped uses ImageFont ascent-ascentPadding for the first baseline;
        // the BMFont LineHeight here is 24 with base 18. The reference en_08_minigame_locked
        // capture has the two-line body 4px higher than the raw LineHeight block estimate
        // (header/frame/button are pixel-identical), so use the measured baseline offset.
        // -4 was measured for the EN Dw15 face; CN cn13 uses the same CN LawnDialog formula as
        // LawnConfirmDialog (no extra offset; reference exit-dialog body ink y296..308).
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

    private void DrawStoneButton()
    {
        // v1.0.27 GameButton.cpp DrawStoneButton via the shared painter: EN
        // GreenInset/BrightGreenInset + White; CN cn19 RGB(0,214,0)/(0,255,0) hover/down with
        // the original (-2,-1) Inset shadow (replaces the old 1px all-around outline).
        StoneButtonArt.Draw(this, _okRect, _okLabel, _pressedOk, _hoverOk, _chinese,
            name => name switch
            {
                "button_left.png" => _buttonLeft,
                "button_middle.png" => _buttonMid,
                "button_right.png" => _buttonRight,
                "button_down_left.png" => _buttonDownLeft ?? _buttonLeft,
                "button_down_middle.png" => _buttonDownMid ?? _buttonMid,
                "button_down_right.png" => _buttonDownRight ?? _buttonRight,
                _ => null,
            },
            name => _chinese
                ? (name == "cn19" ? (_cnButtonFont ?? _linesFont) : null)
                : (name == "DwarvenTodcraft18BrightGreenInset" ? _buttonFontHover ?? _buttonFont : _buttonFont),
            CnGreen, CnGreenHover);
    }

    private void DrawBaseline(MenuFont font, string text, float penX, float baselineY, Color color, float scale = 1f)
    {
        if (string.IsNullOrEmpty(text)) return;
        var bounds = font.InkBounds(text, scale);
        font.Draw(this, text, new Vector2(penX + bounds.Left, baselineY + bounds.Top), scale, color);
    }
}
