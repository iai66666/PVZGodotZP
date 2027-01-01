using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// Restored original save-management UI (PvZ-Portable source):
///   UserDialog       - 'WHO ARE YOU?' roster list, OK/Cancel/Rename/Delete, current user first,
///                      other users in alphabetical order, '(Create a New User)' row when &lt; 8.
///   NewUserDialog    - 'NEW USER' / 'RENAME USER' single-line name edit (12 chars, A-Z a-z 0-9
///                      and space; consecutive spaces collapsed and trimmed).
///   LawnDialog       - stone-frame confirm / error message boxes (Yes/No, single OK).
/// Layout and colours follow LawnDialog::CalcSize/Draw, LawnDialog::Resize, Dialog::Resize,
/// UserDialog.cpp (list rect/colours), NewUserDialog.cpp (edit box geometry) and
/// DrawStoneButton (button_left/middle/right + green inset fonts).
/// </summary>
public partial class ProfileDialogOverlay : Control
{
    public StartupAssets Assets = null!;
    public StartupLocalization? Localization;
    public Action? Closed;
    public Action<UserProfile?>? CurrentChanged;
    public Action<string>? PlayCue;

    private const int ScreenWidth = 800;
    private const int ScreenHeight = 600;
    private const int DialogHeaderOffset = 45;
    private const int CenterRowHeight = 54;
    private const int TopMidWidth = 93;
    private const int TopLeftWidth = 107;
    private const int TopRightWidth = 120;
    private const int TopHeight = 97;
    private const int BottomHeight = 112;
    private const int BigBottomHeight = 148;
    private const int HeaderImageWidth = 187;
    private const int ButtonHeight = 46;
    private const int ButtonMidWidth = 46;
    private const int ButtonMinWidth = 71;
    private const int ListRowHeight = 24;
    private const int EditMaxChars = 12;
    // v1.1.7 (same 1051 LawnDialog rule as v1.0.27 B31 pause dialog): the CN_V2 1051
    // dialog header face advances 24px while our cn24b pipeline advances 26px, and the
    // CN dialog body face corresponds to cn13 with the 1051 DwarvenTodcraft15 line spacing
    // of 24px (not cn15 and not cn13's 19px line box).
    private const float CnHeaderScale = 24f / 26f;
    private const float CnHeaderShiftX = 10f;
    private const float CnBodyLineHeight = 24f;
    private const float CnListChineseScale = 18f / 21f;
    // v1.1.8: 1051 UserDialog.cpp:22 ListWidget uses FONT_BRIANNETOD16; CN_V2's gdi42 face for
    // that font advances CJK by 18px (v1.1.7 reference 14b: CN create-row glyph pitch 18.2,
    // ink height 16). cn19 advances 21px -> render the Chinese roster row at 18/21.

    private enum Mode { UserList, CreateUser, RenameUser, ConfirmDelete, Message }
    public enum DialogAction { None, Ok, Cancel, Yes, No, Rename, Delete }

    private sealed class DialogButtonInfo
    {
        public DialogAction Action;
        public string Label = string.Empty;
        public Rect2 Rect;
    }

    private Mode _mode;
    private Mode _messageReturnMode;
    private readonly List<UserProfile> _profiles = new();
    private readonly List<string> _rows = new();
    private UserProfile? _current;
    private string _currentName = string.Empty;
    private int _numUsers;
    private int _createRowIndex = -1;
    private int _selectedIndex;
    private int _returnSelectedIndex;
    private int _hoverRow = -1;
    private string _editText = string.Empty;
    private string _renameOldName = string.Empty;
    private string _deleteName = string.Empty;
    private string _messageHeader = string.Empty;
    private string _messageLines = string.Empty;
    private string _header = string.Empty;
    private string _lines = string.Empty;
    private List<string>? _wrappedLines;
    private bool _closed;
    private bool _chinese;
    // r113: live dialogs register here so the global fullscreen hotkey yields while a name
    // edit box owns the keyboard (text input must never toggle the display).
    private static readonly HashSet<ProfileDialogOverlay> s_liveDialogs = new();
    private bool _tallBottom = true;
    private bool _verticalCenterText;
    private int _dialogW;
    private int _dialogH;
    private Vector2 _origin;
    private Vector2 _mousePosition;
    private DialogAction _hoverAction = DialogAction.None;
    private DialogAction _pressedAction = DialogAction.None;
    private readonly List<DialogButtonInfo> _buttons = new();
    private Rect2 _listRect;
    private Rect2 _editRect;
    private int _bgW;
    private int _bgH;
    private Vector2 _bgOrigin;
    private Rect2 _bgListRect;
    private List<DialogButtonInfo> _bgButtons = new();
    private bool _caretVisible = true;
    private ulong _caretForceUntil;
    // v1.0.2: mobile OS soft-keyboard session for the custom-drawn name box (Android/iOS).
    // _mobileKeyboardShown: Show was requested and neither Hide nor an OS dismissal ended it.
    // _mobileKeyboardOpen: get_height() confirmed the keyboard is actually on screen.
    private bool _mobileKeyboardShown;
    private bool _mobileKeyboardOpen;
    private bool _mobileKeyboardHeightSeen;
    private bool _mobileKeyboardZeroPending;
    private ulong _mobileKeyboardZeroSince;
    // r108: the profile dialog is click-only: no DialogDrag state (drag is opt-in, default off).

    // fonts
    private MenuFont? _headerFont;
    private MenuFont? _linesFont;
    private MenuFont? _listFont;
    private MenuFont? _listChineseFont;
    private MenuFont? _buttonFont;
    private MenuFont? _buttonFontHover;
    private MenuFont? _cnButtonFont;

    // textures
    private Texture2D? _topLeft, _topMid, _topRight;
    private Texture2D? _centerLeft, _centerMid, _centerRight;
    private Texture2D? _bottomLeft, _bottomMid, _bottomRight;
    private Texture2D? _bigBottomLeft, _bigBottomMid, _bigBottomRight;
    private Texture2D? _headerImage;
    private Texture2D? _buttonLeft, _buttonMid, _buttonRight;
    private Texture2D? _buttonDownLeft, _buttonDownMid, _buttonDownRight;

    // UserDialog list colours (UserDialog.cpp gUserListWidgetColors).
    private static readonly Color ListBackground = new(23f / 255f, 24f / 255f, 35f / 255f, 1f);
    private static readonly Color ListText = new(235f / 255f, 225f / 255f, 180f / 255f, 1f);
    private static readonly Color ListHilite = new(255f, 255f, 255f, 1f);
    private static readonly Color ListSelect = new(20f / 255f, 180f / 255f, 15f / 255f, 1f);
    // LawnDialog::SetHeaderColor / SetLinesColor: Color(0xE0, 0xBB, 0x62).
    private static readonly Color DialogTextColor = new(224f / 255f, 187f / 255f, 98f / 255f, 1f);
    private static readonly Color CnGreen = new(0f, 214f / 255f, 0f, 1f);
    private static readonly Color CnGreenHover = new(0f, 1f, 0f, 1f);
    private static readonly Color EditBoxGold = new(223f / 255f, 203f / 255f, 108f / 255f, 1f);
    private static readonly Color EditBoxBrown = new(98f / 255f, 65f / 255f, 20f / 255f, 1f);

    public override void _Ready()
    {
        s_liveDialogs.Add(this);
        Position = Vector2.Zero;
        Size = new Vector2(ScreenWidth, ScreenHeight);
        MouseFilter = MouseFilterEnum.Stop;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        TextureFilter = TextureFilterEnum.Linear;
        ZIndex = 3000;
        _chinese = Localization?.IsChinese == true;
        _suppressBackgroundUserDialog = StartInCreateUser;
        LoadFontsAndTextures();
        MouseExited += OnMouseExited;
        if (StartInCreateUser)
        {
            // v1.1.7: 1051 GameSelector::DoCreateUserDialog -> NewUserDialog (NEW_USER /
            // PLEASE_ENTER_NAME / OK+CANCEL). With no profile the Cancel path shows the name
            // error (FinishCreateUserDialog: mPlayerInfo == null), so the dialog cannot dismiss
            // itself without a name.
            ReloadProfiles();
            OpenCreateUser();
        }
        else
        {
            OpenUserList();
        }
    }

    public override void _ExitTree()
    {
        // v1.0.2: never leave the system keyboard on top of a following screen if this overlay is freed directly.
        HideMobileKeyboard();
        s_liveDialogs.Remove(this);
    }

    /// <summary>v1.1.7 first-run: the original GameSelector NEW_USER flow opens the NewUserDialog
    /// directly (CreateUser mode) instead of the "Who are you?" roster. Must be set before AddChild.</summary>
    public bool StartInCreateUser { get; set; }
    // v1.1.7 first-run: the original NewUserDialog is opened directly by GameSelector with
    // mPlayerInfo == null (LawnApp.cpp DoCreateUserDialog); no "Who are you?" UserDialog exists
    // behind it. Only the Change User flow keeps the UserDialog alive underneath (cn_17/cn_18).
    private bool _suppressBackgroundUserDialog;

    /// <summary>r113: true while the name edit box owns the keyboard (CreateUser/RenameUser).</summary>
    public bool IsEditingName => !_closed && (_mode is Mode.CreateUser or Mode.RenameUser);

    /// <summary>True while any live profile dialog is in a name edit mode (text input owns keys).</summary>
    public static bool AnyTextEditingActive
    {
        get
        {
            foreach (var dialog in s_liveDialogs)
                if (GodotObject.IsInstanceValid(dialog) && dialog.IsEditingName)
                    return true;
            return false;
        }
    }

    private void LoadFontsAndTextures()
    {
        if (_chinese)
        {
            _headerFont = Localization?.HintFont ?? Localization?.Font;
            // v1.1.7: 1051 CN dialogs draw their lines in the cn13 face (B31); cn15 made the
            // error body 16px/char, wrapping one word-segment earlier than the original
            // ("...档案用" / "于保存..." instead of "...档案用于保存" / "游戏积分和进度.").
            _linesFont = Assets.Font("cn13") ?? Localization?.SmallFont ?? Localization?.OptionsFont ?? Localization?.Font;
            _cnButtonFont = Localization?.Font ?? Localization?.OptionsFont;
        }
        else
        {
            _headerFont = Assets.Font("DwarvenTodcraft24");
            _linesFont = Assets.Font("DwarvenTodcraft15");
        }
        _listFont = Assets.Font("BrianneTod16");
        // v1.1.8: CN roster rows (the create-row is the only non-ASCII user name) use the
        // FONT_BRIANNETOD16 CN face = cn19 at 18/21 (measured on the v1.1.7 reference 14b).
        _listChineseFont = _chinese ? (Assets.Font("cn19") ?? Localization?.Font ?? Localization?.OptionsFont) : null;
        _buttonFont = Assets.Font("DwarvenTodcraft18GreenInset");
        _buttonFontHover = Assets.Font("DwarvenTodcraft18BrightGreenInset") ?? _buttonFont;

        _topLeft = Assets.Texture("images/dialog_topleft.png");
        _topMid = Assets.Texture("images/dialog_topmiddle.png");
        _topRight = Assets.Texture("images/dialog_topright.png");
        _centerLeft = Assets.Texture("images/dialog_centerleft.png");
        _centerMid = Assets.Texture("images/dialog_centermiddle.png");
        _centerRight = Assets.Texture("images/dialog_centerright.png");
        _bottomLeft = Assets.Texture("images/dialog_bottomleft.png");
        _bottomMid = Assets.Texture("images/dialog_bottommiddle.png");
        _bottomRight = Assets.Texture("images/dialog_bottomright.png");
        _bigBottomLeft = Assets.Texture("images/dialog_bigbottomleft.png");
        _bigBottomMid = Assets.Texture("images/dialog_bigbottommiddle.png");
        _bigBottomRight = Assets.Texture("images/dialog_bigbottomright.png");
        _headerImage = Assets.Texture("images/dialog_header.png");
        _buttonLeft = Assets.Texture("images/button_left.png");
        _buttonMid = Assets.Texture("images/button_middle.png");
        _buttonRight = Assets.Texture("images/button_right.png");
        _buttonDownLeft = Assets.Texture("images/button_down_left.png");
        _buttonDownMid = Assets.Texture("images/button_down_middle.png");
        _buttonDownRight = Assets.Texture("images/button_down_right.png");
        if (_headerFont == null || _linesFont == null || _listFont == null)
            GD.PushWarning($"PROFILE ui: missing dialog font header={_headerFont?.Name ?? "-"} lines={_linesFont?.Name ?? "-"} list={_listFont?.Name ?? "-"}");
    }

    // ------------------------------------------------------------------ localized text (original dialogs are not in LawnStrings)

    private string T(string key) => key switch
    {
        // CN strings are the exact 1.0.0.1051 exe strings (r14_str_dump.txt 0x6675a8,
        // 0x66760c, 0x667620, 0x667670, 0x667680, 0x6676bc, 0x66880c, 0x66824, 0x66830)
        // plus cn_16_user_select.png ("你叫啥？" / "（建立一位新用户）" / "好").
        "WHO_ARE_YOU" => _chinese ? "你叫啥？" : "WHO ARE YOU?",
        "CREATE_NEW_USER" => _chinese ? "（建立一位新用户）" : "(Create a New User)",
        "NEW_USER" => _chinese ? "新用户" : "NEW USER",
        "RENAME_USER" => _chinese ? "重命名用户" : "RENAME USER",
        "PLEASE_ENTER_NAME" => _chinese ? "请输入你的名字：" : "Please enter your name:",
        "ENTER_YOUR_NAME" => _chinese ? "输入你的名字" : "Enter Your Name",
        "USER_ERROR_MESSAGE" => _chinese
            ? "请输入你的名字,以创建新的用户档案.档案用于保存游戏积分和进度."
            : "Please enter your name to create a new user profile for storing high score data and game progress.",
        "NAME_CONFLICT" => _chinese ? "名字冲突" : "Name Conflict",
        "ENTER_UNIQUE_PLAYER_NAME" => _chinese
            ? "你输入的名字已经被使用了. 请输入一个与众不同的玩家名."
            : "The name you entered is already being used.  Please enter a unique player name.",
        "ARE_YOU_SURE" => _chinese ? "你确定吗？" : "Are You Sure?",
        "DELETE_USER_WARNING" => _chinese
            ? "将从玩家簿中永久删除'{0}'！"
            : "This will permanently remove '{0}' from the player roster!",
        "OK" => _chinese ? "好" : "OK",
        "CANCEL" => _chinese ? "取消" : "Cancel",
        "YES" => _chinese ? "是" : "Yes",
        "NO" => _chinese ? "否" : "No",
        "RENAME" => _chinese ? "重命名" : "Rename",
        "DELETE" => _chinese ? "删除" : "Delete",
        _ => key,
    };

    // ------------------------------------------------------------------ state transitions (LawnApp.cpp 734-998)

    private void ReloadProfiles()
    {
        _profiles.Clear();
        _profiles.AddRange(UserProfileStore.GetProfiles());
        _current = UserProfileStore.GetCurrentProfile();
        _currentName = _current?.Name ?? string.Empty;
        _rows.Clear();
        if (_current != null)
            _rows.Add(_current.Name);
        foreach (var profile in _profiles)
        {
            if (!profile.Name.Equals(_currentName, StringComparison.OrdinalIgnoreCase))
                _rows.Add(profile.Name);
        }
        _numUsers = _profiles.Count;
        _createRowIndex = _profiles.Count < UserProfileStore.MaxProfiles ? _rows.Count : -1;
        if (_createRowIndex >= 0)
            _rows.Add(T("CREATE_NEW_USER"));
        if (_selectedIndex >= _rows.Count)
            _selectedIndex = Math.Max(0, _rows.Count - 1);
    }

    private void OpenUserList()
    {
        ReloadProfiles();
        _mode = Mode.UserList;
        _selectedIndex = Math.Clamp(_selectedIndex, 0, Math.Max(0, _rows.Count - 1));
        FinishModeChange();
        GD.Print($"PROFILE ui mode=list current={_currentName} users={_numUsers} rows=[{string.Join(",", _rows)}] size={_dialogW}x{_dialogH}");
    }

    private void OpenUserListAt(int index)
    {
        ReloadProfiles();
        _mode = Mode.UserList;
        _selectedIndex = Math.Clamp(index, 0, Math.Max(0, _rows.Count - 1));
        FinishModeChange();
    }

    private void OpenUserListByName(string name)
    {
        ReloadProfiles();
        _mode = Mode.UserList;
        var index = _rows.FindIndex(row => row.Equals(name, StringComparison.OrdinalIgnoreCase));
        _selectedIndex = index >= 0 ? index : 0;
        FinishModeChange();
    }

    private void OpenCreateUser()
    {
        _returnSelectedIndex = _selectedIndex;
        _mode = Mode.CreateUser;
        _editText = string.Empty;
        FinishModeChange();
        GD.Print($"PROFILE ui mode=create users={_numUsers}");
    }

    private void OpenRenameUser(string name)
    {
        _returnSelectedIndex = _selectedIndex;
        _renameOldName = name;
        _editText = name;
        _mode = Mode.RenameUser;
        FinishModeChange();
        GD.Print($"PROFILE ui mode=rename name={name}");
    }

    private void OpenConfirmDelete(string name)
    {
        _returnSelectedIndex = _selectedIndex;
        _deleteName = name;
        _mode = Mode.ConfirmDelete;
        FinishModeChange();
        GD.Print($"PROFILE ui mode=confirm-delete name={name}");
    }

    private void ShowMessage(string header, string lines, Mode returnMode)
    {
        _messageHeader = header;
        _messageLines = lines;
        _messageReturnMode = returnMode;
        _mode = Mode.Message;
        FinishModeChange();
        GD.Print($"PROFILE ui mode=message header={header} return={returnMode}");
    }

    private void FinishModeChange()
    {
        // Each UserDialog / NewUserDialog / LawnDialog in the source is a fresh centered
        // widget; hover/pressed state and the layout are recomputed on every mode change.
        _hoverRow = -1;
        _hoverAction = DialogAction.None;
        _pressedAction = DialogAction.None;
        _caretForceUntil = Time.GetTicksMsec() + 600;
        ComputeLayout();
        UpdateHoverFromMouse();
        // v1.0.2: entering NEW USER / RENAME USER focuses the single name box; leaving it (roster,
        // confirm, message) or closing the dialog drops the soft keyboard. Desktop is a no-op.
        SyncMobileKeyboardToMode();
        QueueRedraw();
    }

    private string GetSelectedName()
    {
        if (_selectedIndex < 0 || _selectedIndex >= _numUsers || _selectedIndex >= _rows.Count)
            return string.Empty;
        return _rows[_selectedIndex];
    }

    private void Close()
    {
        if (_closed)
            return;
        HideMobileKeyboard();
        _closed = true;
        GD.Print("PROFILE ui closed");
        Closed?.Invoke();
        QueueFree();
    }

    private void NotifyCurrentChanged()
    {
        _current = UserProfileStore.GetCurrentProfile();
        _currentName = _current?.Name ?? string.Empty;
        CurrentChanged?.Invoke(_current);
    }

    private void ConfirmSelectedUser()
    {
        var name = GetSelectedName();
        if (name.Length == 0)
        {
            Close();
            return;
        }
        if (!name.Equals(_currentName, StringComparison.OrdinalIgnoreCase))
        {
            var selected = UserProfileStore.SwitchProfile(name);
            if (selected != null)
            {
                _current = selected;
                _currentName = selected.Name;
                CurrentChanged?.Invoke(selected);
            }
        }
        Close();
    }

    private void Activate(DialogAction action)
    {
        if (_closed || action == DialogAction.None)
            return;
        PlayCue?.Invoke("grave");
        switch (_mode)
        {
            case Mode.UserList:
                if (action == DialogAction.Ok) ConfirmSelectedUser();
                else if (action == DialogAction.Cancel) Close();
                else if (action == DialogAction.Rename)
                {
                    var name = GetSelectedName();
                    if (name.Length > 0) OpenRenameUser(name);
                }
                else if (action == DialogAction.Delete)
                {
                    var name = GetSelectedName();
                    if (name.Length > 0) OpenConfirmDelete(name);
                }
                break;
            case Mode.CreateUser:
                if (action == DialogAction.Ok) SubmitCreateUser();
                else if (action == DialogAction.Cancel) CancelCreateUser();
                break;
            case Mode.RenameUser:
                if (action == DialogAction.Ok) SubmitRenameUser();
                else if (action == DialogAction.Cancel) OpenUserListAt(_returnSelectedIndex);
                break;
            case Mode.ConfirmDelete:
                if (action == DialogAction.Yes) ConfirmDeleteUser();
                else if (action == DialogAction.No) OpenUserListAt(_returnSelectedIndex);
                break;
            case Mode.Message:
                if (action == DialogAction.Ok) ReturnFromMessage();
                break;
        }
    }

    private void SubmitCreateUser()
    {
        var status = UserProfileStore.TryCreateProfile(_editText, out var created);
        switch (status)
        {
            case ProfileNameStatus.Ok:
                if (created != null)
                {
                    _current = created;
                    _currentName = created.Name;
                    CurrentChanged?.Invoke(created);
                }
                Close();
                break;
            case ProfileNameStatus.EmptyName:
                ShowMessage(T("ENTER_YOUR_NAME"), T("USER_ERROR_MESSAGE"), Mode.CreateUser);
                break;
            case ProfileNameStatus.NameConflict:
                ShowMessage(T("NAME_CONFLICT"), T("ENTER_UNIQUE_PLAYER_NAME"), Mode.CreateUser);
                break;
            case ProfileNameStatus.RosterFull:
                OpenUserListAt(_returnSelectedIndex);
                break;
            default:
                GD.PushWarning($"PROFILE ui create rejected status={status}");
                break;
        }
    }

    private void CancelCreateUser()
    {
        if (_profiles.Count == 0)
        {
            // FinishCreateUserDialog: with no current user even Cancel shows the name error.
            ShowMessage(T("ENTER_YOUR_NAME"), T("USER_ERROR_MESSAGE"), Mode.CreateUser);
            return;
        }
        OpenUserListAt(_returnSelectedIndex);
    }

    private void SubmitRenameUser()
    {
        if (UserProfileStore.NormalizeNewUserName(_editText).Length == 0)
            return; // FinishRenameUserDialog returns silently for an empty name.
        var oldProfile = _profiles.Find(candidate => candidate.Name.Equals(_renameOldName, StringComparison.OrdinalIgnoreCase));
        var oldId = oldProfile?.Id ?? 0;
        if (!UserProfileStore.TryRenameProfile(_renameOldName, _editText, out var status))
        {
            if (status == ProfileNameStatus.NameConflict)
                ShowMessage(T("NAME_CONFLICT"), T("ENTER_UNIQUE_PLAYER_NAME"), Mode.RenameUser);
            else
                GD.PushWarning($"PROFILE ui rename rejected status={status}");
            return;
        }
        ReloadProfiles();
        var renamed = oldId != 0 ? _profiles.Find(candidate => candidate.Id == oldId) : null;
        var newName = renamed?.Name ?? UserProfileStore.NormalizeNewUserName(_editText);
        NotifyCurrentChanged();
        OpenUserListByName(newName);
    }

    private void ConfirmDeleteUser()
    {
        var previousIndex = _returnSelectedIndex;
        var name = _deleteName;
        if (!UserProfileStore.DeleteProfile(name))
        {
            ReloadProfiles();
            OpenUserListAt(previousIndex);
            return;
        }
        ReloadProfiles();
        NotifyCurrentChanged();
        if (_profiles.Count == 0)
        {
            // FinishConfirmDeleteUserDialog: no profile left -> DoCreateUserDialog() opens over the list.
            _mode = Mode.CreateUser;
            _editText = string.Empty;
            _returnSelectedIndex = 0;
            FinishModeChange();
            GD.Print("PROFILE ui mode=create users=0 (roster empty after delete)");
            return;
        }
        OpenUserListAt(Math.Max(previousIndex - 1, 0));
    }

    private void ReturnFromMessage()
    {
        if (_messageReturnMode == Mode.CreateUser)
        {
            _mode = Mode.CreateUser;
            FinishModeChange();
        }
        else if (_messageReturnMode == Mode.RenameUser)
        {
            _mode = Mode.RenameUser;
            FinishModeChange();
        }
        else
        {
            OpenUserListAt(_returnSelectedIndex);
        }
    }

    // ------------------------------------------------------------------ layout (LawnDialog::CalcSize, Dialog::Resize, LawnDialog::Resize)

    private void ComputeLayout()
    {
        var extraX = 0;
        var extraY = 0;
        _tallBottom = true;
        _verticalCenterText = true;
        _lines = string.Empty;
        switch (_mode)
        {
            case Mode.UserList:
                _header = T("WHO_ARE_YOU");
                extraX = 210;
                extraY = 270;
                _verticalCenterText = false;
                break;
            case Mode.CreateUser:
                _header = T("NEW_USER");
                _lines = T("PLEASE_ENTER_NAME");
                extraX = 110;
                extraY = 40;
                _tallBottom = false;
                _verticalCenterText = false;
                break;
            case Mode.RenameUser:
                _header = T("RENAME_USER");
                _lines = T("PLEASE_ENTER_NAME");
                extraX = 110;
                extraY = 40;
                _tallBottom = false;
                _verticalCenterText = false;
                break;
            case Mode.ConfirmDelete:
                _header = T("ARE_YOU_SURE");
                _lines = string.Format(T("DELETE_USER_WARNING"), _deleteName);
                _tallBottom = false;
                break;
            case Mode.Message:
                _header = _messageHeader;
                _lines = _messageLines;
                _tallBottom = false;
                break;
        }
        var size = CalcDialogSize(_header, _lines, extraX, extraY, _tallBottom);
        // 1.0.0.1051 CN exe measures header advances with its GDI face: cn_16_user_select.png
        // shows the "你叫啥？" UserDialog at 506 wide, x=147, with a 364 wide list.
        if (_chinese && _mode == Mode.UserList)
            size.X = 506;
        _dialogW = size.X;
        _dialogH = size.Y;
        _origin = new Vector2(Mathf.FloorToInt((ScreenWidth - _dialogW) / 2f), Mathf.FloorToInt((ScreenHeight - _dialogH) / 2f));
        _wrappedLines = _lines.Length > 0 ? WrapLines(_lines, _linesFont, _dialogW - 86) : null;
        ComputeBackgroundUserListLayout();
        BuildButtons();
        _listRect = _mode == Mode.UserList
            ? new Rect2(_origin.X + 66f, _origin.Y + 138f, _dialogW - 142f, 200f)
            : default;
        _editRect = _mode is Mode.CreateUser or Mode.RenameUser
            ? new Rect2(_origin.X + 48f, _origin.Y + _dialogH - 155f, _dialogW - 106f, 28f)
            : default;
    }

    private Vector2I CalcDialogSize(string header, string lines, int extraX, int extraY, bool tallBottom)
    {
        var headerFont = _headerFont;
        var linesFont = _linesFont;
        // LawnDialog: mContentInsets = Insets(36, 35, 46, 36) -> L36 T35 R46 B36.
        var width = 82 + extraX;
        if (headerFont != null && header.Length > 0)
            width += Mathf.CeilToInt(headerFont.Measure(header, _chinese ? CnHeaderScale : 1f));
        const int imageWidth = TopLeftWidth + TopRightWidth + TopMidWidth; // 320
        if (width <= imageWidth)
        {
            width = imageWidth;
        }
        else
        {
            var extra = width - imageWidth;
            var remainder = extra % TopMidWidth;
            if (remainder != 0)
                width += TopMidWidth - remainder;
        }
        var height = 35 + 36 + extraY + DialogHeaderOffset;
        if (headerFont != null && header.Length > 0)
            height += (int)Mathf.Ceil(HeaderLineHeight(headerFont)) + 10;
        if (linesFont != null && lines.Length > 0)
        {
            width += TopMidWidth;
            var wrapped = WrapLines(lines, linesFont, width - 86);
            height += (int)Mathf.Ceil(wrapped.Count * LinesLineHeight(linesFont)) + 30;
        }
        height += 24; // Dialog ctor: null button component image -> mButtonHeight = 24
        var bottomHeight = tallBottom ? BigBottomHeight : BottomHeight;
        var imageHeight = TopHeight + bottomHeight + DialogHeaderOffset;
        if (height < imageHeight)
        {
            height = imageHeight;
        }
        else
        {
            var extra = height - imageHeight;
            var remainder = extra % CenterRowHeight;
            if (remainder != 0)
                height += CenterRowHeight - remainder;
        }
        return new Vector2I(width, height);
    }

    // The 1.0.0.1051 CN dialogs keep the DwarvenTodcraft24 36px header line slot; the
    // generated cn24b BMFont has a 24px line box, so line slot metrics are kept separately.
    private float HeaderLineHeight(MenuFont font) => _chinese ? Math.Max(font.LineHeight, 36f) : font.LineHeight;

    private float LinesLineHeight(MenuFont font) => _chinese ? CnBodyLineHeight : font.LineHeight;

    private void BuildButtons()
    {
        _buttons.Clear();
        _buttons.AddRange(BuildModeButtons(_mode, _dialogW, _dialogH, _origin, _tallBottom));
    }

    private void ComputeBackgroundUserListLayout()
    {
        var size = CalcDialogSize(T("WHO_ARE_YOU"), string.Empty, 210, 270, true);
        if (_chinese)
            size.X = 506;
        _bgW = size.X;
        _bgH = size.Y;
        _bgOrigin = new Vector2(Mathf.FloorToInt((ScreenWidth - _bgW) / 2f), Mathf.FloorToInt((ScreenHeight - _bgH) / 2f));
        _bgListRect = new Rect2(_bgOrigin.X + 66f, _bgOrigin.Y + 138f, _bgW - 142f, 200f);
        _bgButtons = BuildModeButtons(Mode.UserList, _bgW, _bgH, _bgOrigin, true);
    }

    private List<DialogButtonInfo> BuildModeButtons(Mode mode, int w, int h, Vector2 origin, bool tall)
    {
        var result = new List<DialogButtonInfo>();
        // LawnDialog::Resize: buttons area x = contentLeft-5, y = h-contentBottom-46+2 (+5 tall),
        // width = w-contentRight-contentLeft+8.
        var areaX = 31;
        var areaY = h - 36 - 46 + 2 + (tall ? 5 : 0);
        var areaWidth = w - 46 - 36 + 8;
        if (mode != Mode.Message)
        {
            var extra = (areaWidth - 10) / 2 - ButtonMidWidth - ButtonMinWidth + 1;
            extra = RoundUpTiles(extra, ButtonMidWidth);
            var buttonWidth = ButtonMinWidth + extra;
            var left = new Rect2(origin.X + areaX, origin.Y + areaY, buttonWidth, ButtonHeight);
            var right = new Rect2(origin.X + areaX + areaWidth - buttonWidth, origin.Y + areaY, buttonWidth, ButtonHeight);
            var destructive = mode == Mode.ConfirmDelete;
            result.Add(new DialogButtonInfo
            {
                Action = destructive ? DialogAction.Yes : DialogAction.Ok,
                Label = destructive ? T("YES") : T("OK"),
                Rect = left,
            });
            result.Add(new DialogButtonInfo
            {
                Action = destructive ? DialogAction.No : DialogAction.Cancel,
                Label = destructive ? T("NO") : T("CANCEL"),
                Rect = right,
            });
            if (mode == Mode.UserList)
            {
                result.Add(new DialogButtonInfo
                {
                    Action = DialogAction.Rename,
                    Label = T("RENAME"),
                    Rect = new Rect2(left.Position.X, left.Position.Y - ButtonHeight, left.Size.X, ButtonHeight),
                });
                result.Add(new DialogButtonInfo
                {
                    Action = DialogAction.Delete,
                    Label = T("DELETE"),
                    Rect = new Rect2(right.Position.X, right.Position.Y - ButtonHeight, right.Size.X, ButtonHeight),
                });
            }
        }
        else
        {
            var extra = areaWidth - ButtonMidWidth - ButtonMinWidth + 1;
            extra = RoundUpTiles(extra, ButtonMidWidth);
            var buttonWidth = ButtonMinWidth + extra;
            var x = areaX + (areaWidth - buttonWidth) / 2;
            result.Add(new DialogButtonInfo
            {
                Action = DialogAction.Ok,
                Label = T("OK"),
                Rect = new Rect2(origin.X + x, origin.Y + areaY, buttonWidth, ButtonHeight),
            });
        }
        return result;
    }

    private static int RoundUpTiles(int extra, int tileWidth)
    {
        if (extra <= 0)
            return 0;
        var remainder = extra % tileWidth;
        return remainder == 0 ? extra : extra + tileWidth - remainder;
    }

    private static List<string> WrapLines(string text, MenuFont? font, float maxWidth)
    {
        var result = new List<string>();
        if (font == null || text.Length == 0)
            return result;
        foreach (var paragraph in text.Split('\n'))
        {
            var words = paragraph.Split(' ');
            var line = string.Empty;
            foreach (var word in words)
            {
                var candidate = line.Length == 0 ? word : line + " " + word;
                if (font.Measure(candidate, 1f) <= maxWidth)
                {
                    line = candidate;
                    continue;
                }
                if (line.Length > 0)
                {
                    result.Add(line);
                    line = string.Empty;
                }
                // A single word wider than the dialog (CN sentences have no spaces): break by character.
                var chunk = string.Empty;
                foreach (var character in word)
                {
                    var next = chunk + character;
                    if (chunk.Length > 0 && font.Measure(next, 1f) > maxWidth)
                    {
                        result.Add(chunk);
                        chunk = character.ToString();
                    }
                    else
                    {
                        chunk = next;
                    }
                }
                line = chunk;
            }
            if (line.Length > 0 || words.Length == 0)
                result.Add(line);
        }
        return result;
    }

    // ------------------------------------------------------------------ input

    /// <summary>r107: pointer picking covers the whole real visible span (content-local
    /// (-133,0,1066,600) at 16:9) so the modal dialog consumes clicks in the side bands;
    /// r108 the dialog is not draggable. At 4:3 the span is (0,0,800,600).</summary>
    public override bool _HasPoint(Vector2 point) => WidescreenLayout.VisibleSpanInContent(this).HasPoint(point);

    public override void _GuiInput(InputEvent @event)
    {
        if (_closed)
            return;
        if (@event is InputEventMouseMotion motion)
        {
            _mousePosition = motion.Position;
            UpdateHoverFromMouse();
            AcceptEvent();
            return;
        }
        if (@event is InputEventMouseButton mouse && mouse.ButtonIndex == MouseButton.Left)
        {
            _mousePosition = mouse.Position;
            if (mouse.Pressed)
            {
                // r108: click-only dialog again — buttons, roster rows and the name edit
                // child get the plain pointer path; there is no drag branch.
                OnMouseDown(mouse.Position, mouse.DoubleClick);
                AcceptEvent();
                return;
            }
            var pressed = _pressedAction;
            _pressedAction = DialogAction.None;
            var releasedOver = HitButton(mouse.Position);
            QueueRedraw();
            if (pressed != DialogAction.None && pressed == releasedOver)
                Activate(pressed);
            AcceptEvent();
            return;
        }
    }

    private void OnMouseExited()
    {
        _hoverAction = DialogAction.None;
        _hoverRow = -1;
        _pressedAction = DialogAction.None;
        QueueRedraw();
    }

    private void OnMouseDown(Vector2 position, bool doubleClick)
    {
        // v1.0.2: on mobile OS a tap/focus on the visible name box raises the system keyboard.
        // Button taps are allowed to finish their normal press/release Activate path first; that
        // mode transition calls HideMobileKeyboard() so no mid-click keyboard reflow can eat the release.
        if ((_mode is Mode.CreateUser or Mode.RenameUser) && EditBoxHitRect.Grow(1f).HasPoint(position))
        {
            ShowMobileKeyboard();
            return;
        }
        _hoverAction = HitButton(position);
        if (_hoverAction != DialogAction.None)
        {
            _pressedAction = _hoverAction;
            QueueRedraw();
            return;
        }
        if (_mode is Mode.CreateUser or Mode.RenameUser)
        {
            // Focus left the name box: drop the keyboard, keep the name text and the edit mode.
            HideMobileKeyboard();
            return;
        }
        if (_mode == Mode.UserList)
        {
            var row = HitRow(position);
            if (row < 0)
                return;
            if (row == _createRowIndex)
            {
                PlayCue?.Invoke("tap");
                OpenCreateUser();
                return;
            }
            if (row < _numUsers)
            {
                _selectedIndex = row;
                QueueRedraw();
                if (doubleClick)
                    ConfirmSelectedUser();
            }
        }
    }

    private DialogAction HitButton(Vector2 position)
    {
        foreach (var button in _buttons)
        {
            if (button.Rect.HasPoint(position))
                return button.Action;
        }
        return DialogAction.None;
    }

    private int HitRow(Vector2 position)
    {
        if (_mode != Mode.UserList || !_listRect.HasPoint(position))
            return -1;
        var row = Mathf.FloorToInt((position.Y - _listRect.Position.Y - 4f) / ListRowHeight);
        return row >= 0 && row < _rows.Count ? row : -1;
    }

    private void UpdateHoverFromMouse()
    {
        var hoverAction = HitButton(_mousePosition);
        var hoverRow = HitRow(_mousePosition);
        if (hoverAction == _hoverAction && hoverRow == _hoverRow)
            return;
        _hoverAction = hoverAction;
        _hoverRow = hoverRow;
        _mouseDefaultCursorShape = hoverAction != DialogAction.None || hoverRow >= 0
            ? CursorShape.PointingHand
            : CursorShape.Arrow;
        MouseDefaultCursorShape = _mouseDefaultCursorShape;
        QueueRedraw();
    }

    private CursorShape _mouseDefaultCursorShape = CursorShape.Arrow;

    public override void _Input(InputEvent @event)
    {
        if (_closed || @event is not InputEventKey key || !key.Pressed)
            return;
        var handled = false;
        if (_mode is Mode.CreateUser or Mode.RenameUser)
            handled = HandleEditKey(key);
        else
        {
            // r113: this dialog swallows every key in its list / confirm / message modes.
            // Let the global fullscreen hotkey act first there; name edit modes above stay
            // pure text input (FullscreenHotkey also yields while AnyTextEditingActive).
            if (FullscreenHotkey.TryHandle(key))
                return;
            handled = HandleDialogKey(key);
        }
        if (handled)
            GetViewport().SetInputAsHandled();
    }

    private bool HandleEditKey(InputEventKey key)
    {
        // Soft keyboards on Android deliver Return via the IME action as Key.Enter and Backspace as
        // Key.Backspace; accept the raw Unicode control codes too in case a keyboard only emits them.
        if (key.Keycode is Key.Enter or Key.KpEnter || key.Unicode is 10 or 13)
        {
            Activate(DialogAction.Ok);
            return true;
        }
        if (key.Keycode == Key.Escape)
        {
            Activate(DialogAction.Cancel);
            return true;
        }
        if (key.Keycode == Key.Backspace || key.Unicode == 8)
        {
            if (_editText.Length > 0)
            {
                _editText = _editText[..^1];
                _caretForceUntil = Time.GetTicksMsec() + 600;
                QueueRedraw();
            }
            return true;
        }
        if (key.Echo)
            return true;
        var unicode = key.Unicode;
        if (unicode >= 32 && unicode < 127)
        {
            var character = (char)unicode;
            var allowed = character >= 'A' && character <= 'Z' ||
                          character >= 'a' && character <= 'z' ||
                          character >= '0' && character <= '9' ||
                          character == ' ';
            // v1.1.7 reference: leading spaces are not accepted by the edit box ("  Ab   cd  "
            // displays as "Ab   cd  "); spaces after the first character are kept as typed and
            // only folded/trimmed when the name is confirmed (NewUserDialog::GetName).
            if (allowed && _editText.Length < EditMaxChars && !(character == ' ' && _editText.Length == 0))
            {
                _editText += character;
                _caretForceUntil = Time.GetTicksMsec() + 600;
                QueueRedraw();
            }
            return true;
        }
        // Swallow control keys (Tab, Shift, arrows...) so the selector never sees them.
        return key.Keycode is not (Key.Shift or Key.Ctrl or Key.Alt or Key.Meta);
    }

    private bool HandleDialogKey(InputEventKey key)
    {
        var isYes = key.Keycode is Key.Enter or Key.KpEnter or Key.Space or Key.Y;
        var isNo = key.Keycode is Key.Escape or Key.N;
        switch (_mode)
        {
            case Mode.UserList:
                if (isYes) Activate(DialogAction.Ok);
                else if (isNo) Activate(DialogAction.Cancel);
                return true;
            case Mode.ConfirmDelete:
                if (isYes) Activate(DialogAction.Yes);
                else if (isNo) Activate(DialogAction.No);
                return true;
            case Mode.Message:
                if (isYes || isNo) Activate(DialogAction.Ok);
                return true;
            default:
                return false;
        }
    }

    // ------------------------------------------------------------------ v1.0.2 mobile OS virtual keyboard

    private const ulong KeyboardDismissGraceMs = 150;

    /// <summary>v1.0.2: visible name box bounds (border included) in dialog-local coordinates.</summary>
    private Rect2 EditBoxHitRect => new(_editRect.Position - new Vector2(8f, 4f), _editRect.Size + new Vector2(16f, 8f));

    /// <summary>v1.0.2: the name box in global canvas coordinates, the counterpart of LineEdit::get_global_rect().</summary>
    private Rect2 EditBoxGlobalRect()
    {
        var box = EditBoxHitRect.Grow(1f);
        var transform = GetGlobalTransformWithCanvas();
        var topLeft = transform * box.Position;
        var bottomRight = transform * box.End;
        return new Rect2(topLeft, bottomRight - topLeft);
    }

    /// <summary>v1.0.2: wake/refresh the OS soft keyboard for the name box. Android/iOS only; desktop is a no-op.</summary>
    private void ShowMobileKeyboard()
    {
        if (_closed || !IsEditingName || !MobileVirtualKeyboard.IsSupported)
            return;
        var cursor = _editText.Length;
        MobileVirtualKeyboard.Show(_editText, EditBoxGlobalRect(), DisplayServer.VirtualKeyboardType.Default,
            EditMaxChars, cursor, cursor);
        _mobileKeyboardShown = true; // Show requested; actual visibility is confirmed via get_height() in _Process.
        _mobileKeyboardOpen = false;
        _mobileKeyboardHeightSeen = false;
        _mobileKeyboardZeroPending = false;
        _mobileKeyboardZeroSince = 0;
        _caretForceUntil = Time.GetTicksMsec() + 600;
        QueueRedraw();
    }

    /// <summary>v1.0.2: hide the OS soft keyboard for the current name-edit session (no-op on desktop).</summary>
    private void HideMobileKeyboard()
    {
        var wasShown = _mobileKeyboardShown;
        _mobileKeyboardShown = false;
        _mobileKeyboardOpen = false;
        _mobileKeyboardHeightSeen = false;
        _mobileKeyboardZeroPending = false;
        _mobileKeyboardZeroSince = 0;
        if (wasShown && MobileVirtualKeyboard.IsSupported)
            MobileVirtualKeyboard.Hide();
    }

    /// <summary>v1.0.2: keep keyboard ownership aligned with the dialog mode (name edit &lt;-&gt; roster/message/close).</summary>
    private void SyncMobileKeyboardToMode()
    {
        if (_mode is Mode.CreateUser or Mode.RenameUser)
            ShowMobileKeyboard();
        else
            HideMobileKeyboard();
    }

    /// <summary>
    /// v1.0.2: Android/iOS can dismiss the soft keyboard without a Godot key event (system Back
    /// or the IME hide button). virtual_keyboard_get_height() is &gt; 0 while it is visible and 0
    /// while hidden. After a positive height was seen, a stable zero (past the hide animation
    /// grace) ends the session: the dialog stays in its name edit mode with its text intact and
    /// the next tap on the name box calls Show again. Android 7/8 may report 0 on the first
    /// opening frames, so a session that has never reported a positive height stays shown.
    /// </summary>
    private void PollMobileKeyboard()
    {
        if (!_mobileKeyboardShown)
            return;
        if (!MobileVirtualKeyboard.IsSupported)
        {
            _mobileKeyboardShown = false;
            _mobileKeyboardOpen = false;
            _mobileKeyboardHeightSeen = false;
            _mobileKeyboardZeroPending = false;
            return;
        }
        if (MobileVirtualKeyboard.GetHeight() > 0)
        {
            _mobileKeyboardHeightSeen = true;
            _mobileKeyboardOpen = true;
            _mobileKeyboardZeroPending = false;
            return;
        }
        if (!_mobileKeyboardHeightSeen)
            return;
        var now = Time.GetTicksMsec();
        if (!_mobileKeyboardZeroPending)
        {
            _mobileKeyboardZeroPending = true;
            _mobileKeyboardZeroSince = now;
            return;
        }
        if (now - _mobileKeyboardZeroSince < KeyboardDismissGraceMs)
            return;
        // OS-initiated dismissal: keep the name text and edit mode, only forget the keyboard session.
        _mobileKeyboardShown = false;
        _mobileKeyboardOpen = false;
        _mobileKeyboardHeightSeen = false;
        _mobileKeyboardZeroPending = false;
        _mobileKeyboardZeroSince = 0;
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (_closed)
            return;
        PollMobileKeyboard();
        if (_mode is Mode.CreateUser or Mode.RenameUser)
        {
            var visible = Time.GetTicksMsec() < _caretForceUntil || (Time.GetTicksMsec() / 530UL) % 2UL == 0UL;
            if (visible != _caretVisible)
            {
                _caretVisible = visible;
                QueueRedraw();
            }
        }
    }

    // ------------------------------------------------------------------ drawing

    public override void _Draw()
    {
        if (_closed)
            return;
        if (_mode != Mode.UserList && !_suppressBackgroundUserDialog)
            DrawBackgroundUserDialog();
        DrawFrame(_dialogW, _dialogH, _origin, _tallBottom);
        DrawHeaderAndLines();
        switch (_mode)
        {
            case Mode.UserList:
                DrawUserListBlock(_listRect, _selectedIndex, _hoverRow);
                break;
            case Mode.CreateUser:
            case Mode.RenameUser:
                DrawEditBox();
                break;
        }
        DrawButtonList(_buttons, true);
    }

    private void DrawBackgroundUserDialog()
    {
        // LawnApp keeps UserDialog alive behind NewUserDialog / message / confirm boxes
        // (cn_17_new_user.png, cn_18_after_newuser.png): same frame, roster and four stone
        // buttons remain visible underneath, non-interactive.
        DrawFrame(_bgW, _bgH, _bgOrigin, true);
        DrawHeaderText(T("WHO_ARE_YOU"), _bgW, _bgOrigin);
        DrawUserListBlock(_bgListRect, _selectedIndex, -1);
        DrawButtonList(_bgButtons, false);
    }

    private void DrawFrame(int w, int h, Vector2 origin, bool tallBottom)
    {
        var bottomLeft = tallBottom ? _bigBottomLeft : _bottomLeft;
        var bottomMid = tallBottom ? _bigBottomMid : _bottomMid;
        var bottomRight = tallBottom ? _bigBottomRight : _bottomRight;
        if (_topLeft == null || _topMid == null || _topRight == null || _centerLeft == null || _centerMid == null ||
            _centerRight == null || bottomLeft == null || bottomMid == null || bottomRight == null)
        {
            DrawRect(new Rect2(origin.X, origin.Y + DialogHeaderOffset, w, h - DialogHeaderOffset),
                new Color(0.16f, 0.17f, 0.24f, 1f));
            DrawRect(new Rect2(origin.X, origin.Y + DialogHeaderOffset, w, h - DialogHeaderOffset),
                new Color(0.38f, 0.39f, 0.52f, 1f), false, 3f);
            return;
        }
        var repeatX = (w - TopRightWidth - TopLeftWidth) / TopMidWidth;
        var bottomHeight = tallBottom ? BigBottomHeight : BottomHeight;
        var repeatY = (h - TopHeight - bottomHeight - DialogHeaderOffset) / CenterRowHeight;
        var x = origin.X;
        var y = origin.Y + DialogHeaderOffset;
        DrawTexture(_topLeft, new Vector2(x, y));
        x += TopLeftWidth;
        for (var i = 0; i < repeatX; i++)
        {
            DrawTexture(_topMid, new Vector2(x, y));
            x += TopMidWidth;
        }
        DrawTexture(_topRight, new Vector2(x, y));
        y += TopHeight;
        for (var row = 0; row < repeatY; row++)
        {
            x = origin.X;
            DrawTexture(_centerLeft, new Vector2(x, y));
            x += TopLeftWidth;
            for (var i = 0; i < repeatX; i++)
            {
                DrawTexture(_centerMid, new Vector2(x, y));
                x += TopMidWidth;
            }
            DrawTexture(_centerRight, new Vector2(x, y));
            y += CenterRowHeight;
        }
        x = origin.X;
        DrawTexture(bottomLeft, new Vector2(x, y));
        x += TopLeftWidth;
        for (var i = 0; i < repeatX; i++)
        {
            DrawTexture(bottomMid, new Vector2(x, y));
            x += TopMidWidth;
        }
        DrawTexture(bottomRight, new Vector2(x, y));
        if (_headerImage != null)
            DrawTexture(_headerImage, new Vector2(origin.X + (w - HeaderImageWidth) / 2f - 5f, origin.Y));
    }

    private void DrawHeaderText(string text, int w, Vector2 origin)
    {
        if (_headerFont == null || text.Length == 0)
            return;
        // v1.1.7: 1051 CN header face advances 24px (cn24b advance 26 * 24/26 = 0.923) and
        // sits 10px left of the dialog centre (same rule as B31's pause dialog, title ink centre
        // x388 for a 506 dialog; reference NewUser/error titles are also left of centre).
        var scale = _chinese ? CnHeaderScale : 1f;
        var width = _headerFont.Measure(text, scale);
        // Original baseline: contentTop 35 + DIALOG_HEADER_OFFSET 45 + header ascent.
        // CN titles in cn_16/cn_17 sit at the same +27 line baseline as DwarvenTodcraft24.
        var baseline = origin.Y + 35f + DialogHeaderOffset + (_chinese ? 27f : _headerFont.Base);
        DrawBaseline(_headerFont, text, origin.X + (w - width) * 0.5f - (_chinese ? CnHeaderShiftX : 0f), baseline, DialogTextColor, scale);
    }

    private void DrawHeaderAndLines()
    {
        DrawHeaderText(_header, _dialogW, _origin);
        if (_wrappedLines == null || _linesFont == null || _wrappedLines.Count == 0)
            return;
        var linesFont = _linesFont;
        var headerHeight = _headerFont != null ? HeaderLineHeight(_headerFont) : 0f;
        var top = _origin.Y + 35f + DialogHeaderOffset + headerHeight + 10f;
        var blockHeight = _wrappedLines.Count * LinesLineHeight(linesFont);
        if (_verticalCenterText)
        {
            var areaHeight = _dialogH - 36 - 24 - (top - _origin.Y) - 55 - (_tallBottom ? 36 : 0);
            top += (areaHeight - blockHeight) / 2f;
        }
        var left = _origin.X + 38f;
        var areaWidth = _dialogW - 86f;
        for (var i = 0; i < _wrappedLines.Count; i++)
        {
            var line = _wrappedLines[i];
            if (line.Length == 0)
                continue;
            var width = linesFont.Measure(line, 1f);
            var penX = left + (areaWidth - width) * 0.5f;
            var baseline = top + i * LinesLineHeight(linesFont) + linesFont.Base;
            DrawBaseline(linesFont, line, penX, baseline, DialogTextColor);
        }
    }

    private void DrawUserListBlock(Rect2 listRect, int selectedIndex, int hoverRow)
    {
        DrawRect(listRect, ListBackground);
        for (var i = 0; i < _rows.Count; i++)
        {
            var rowRect = new Rect2(listRect.Position.X, listRect.Position.Y + 4f + i * ListRowHeight, listRect.Size.X, ListRowHeight);
            if (i == selectedIndex)
                DrawRect(rowRect, ListSelect);
            var text = _rows[i];
            var ascii = IsAscii(text);
            var font = _chinese && !ascii ? _listChineseFont ?? _listFont : _listFont;
            if (font == null)
                continue;
            var color = i == hoverRow ? ListHilite : ListText;
            var scale = _chinese && !ascii ? CnListChineseScale : 1f;
            var width = font.Measure(text, scale);
            var penX = listRect.Position.X + (listRect.Size.X - width) * 0.5f;
            var baseline = rowRect.Position.Y + (ListRowHeight - font.LineHeight * scale) / 2f + font.Base * scale;
            DrawBaseline(font, text, penX, baseline, color, scale);
        }
        DrawRect(listRect, Colors.Black, false, 1f);
    }

    private static bool IsAscii(string text)
    {
        foreach (var character in text)
        {
            if (character >= 128)
                return false;
        }
        return true;
    }

    private void DrawEditBox()
    {
        var box = new Rect2(_editRect.Position - new Vector2(8f, 4f), _editRect.Size + new Vector2(16f, 8f));
        DrawRect(box.Grow(1f), Colors.Black);
        DrawRect(box, EditBoxGold);
        DrawRect(box.Grow(-4f), Colors.Black);
        DrawRect(box.Grow(-5f), EditBoxBrown);
        var font = _listFont;
        if (font == null)
            return;
        var baseline = _editRect.Position.Y + (_editRect.Size.Y - font.LineHeight) * 0.5f + font.Base;
        var textX = _editRect.Position.X + 4f;
        if (_editText.Length > 0)
            DrawBaseline(font, _editText, textX, baseline, new Color(1f, 0.97f, 0.78f));
        if (_caretVisible)
        {
            var caretX = textX + font.Measure(_editText, 1f) + 1f;
            DrawRect(new Rect2(caretX, _editRect.Position.Y + 5f, 2f, _editRect.Size.Y - 10f), Colors.White);
        }
    }

    private void DrawButtonList(List<DialogButtonInfo> buttons, bool interactive)
    {
        foreach (var button in buttons)
        {
            var hovered = interactive && button.Action == _hoverAction;
            var down = interactive && button.Action == _pressedAction && button.Rect.HasPoint(_mousePosition);
            DrawStoneButton(button.Rect, button.Label, hovered, down);
        }
    }

    private void DrawStoneButton(Rect2 rect, string label, bool hovered, bool down)
    {
        // v1.0.27 GameButton.cpp DrawStoneButton via the shared painter. The old CN path used a
        // generic 8-neighbour 1px outline around cn19 instead of the original (-2,-1) single
        // Inset shadow and native cn glyph advances; EN keeps GreenInset/BrightGreenInset + White.
        StoneButtonArt.Draw(this, rect, label, down, hovered, _chinese,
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
            name => name == "cn19"
                ? (_cnButtonFont ?? _linesFont)
                : (name == "DwarvenTodcraft18BrightGreenInset" ? _buttonFontHover ?? _buttonFont : _buttonFont),
            CnGreen, CnGreenHover);
    }

    private void DrawBaseline(MenuFont font, string text, float penX, float baselineY, Color color, float scale = 1f)
    {
        if (string.IsNullOrEmpty(text))
            return;
        var bounds = font.InkBounds(text, scale);
        font.Draw(this, text, new Vector2(penX + bounds.Left, baselineY + bounds.Top), scale, color);
    }

    // ------------------------------------------------------------------ probe / automation hooks (read-only)

    public string ModeName => _mode.ToString();
    public string ProbeHeader => _header;
    public string ProbeLines => _lines;
    public string ProbeEditText => _editText;
    public int ProbeSelectedIndex => _selectedIndex;
    public IReadOnlyList<string> ProbeRows => _rows;
    public Rect2 ProbeDialogRect => new(_origin, new Vector2(_dialogW, _dialogH));
    /// <summary>Screen-space rect of the active dialog (r108: fixed default origin, no drag).</summary>
    public Rect2 ScreenDialogRect => new(_origin, new Vector2(_dialogW, _dialogH));
    public Rect2 ProbeListRect => _listRect;
    public Rect2 ProbeEditRect => _editRect;
    // v1.0.2 mobile keyboard read-only probes (no platform side effects).
    public bool ProbeMobileKeyboardSupported => MobileVirtualKeyboard.IsSupported;
    public bool ProbeMobileKeyboardShown => _mobileKeyboardShown;
    public bool ProbeMobileKeyboardOpen => _mobileKeyboardOpen;
    public bool ProbeMobileKeyboardHeightSeen => _mobileKeyboardHeightSeen;
    public Rect2 ProbeEditBoxHitRect => EditBoxHitRect;
    public Rect2 ProbeEditBoxGlobalRect => EditBoxGlobalRect();
    public IReadOnlyList<string> ProbeButtons
    {
        get
        {
            var result = new List<string>();
            foreach (var button in _buttons)
                result.Add($"{button.Action}@{button.Rect.Position.X:0},{button.Rect.Position.Y:0}:{button.Rect.Size.X:0}x{button.Rect.Size.Y:0}");
            return result;
        }
    }

    public Rect2 ProbeButtonRect(DialogAction action)
    {
        foreach (var button in _buttons)
        {
            if (button.Action == action)
                return button.Rect;
        }
        return default;
    }

    /// <summary>Automation: click a dialog stone button through the same Activate() path as the mouse.</summary>
    public void ProbeActivateAction(string actionName)
    {
        if (Enum.TryParse<DialogAction>(actionName, true, out var action))
            Activate(action);
    }

    /// <summary>Automation: type a character through the same filter as HandleEditKey().</summary>
    public void ProbeType(string text)
    {
        if (_mode is not (Mode.CreateUser or Mode.RenameUser))
            return;
        foreach (var character in text)
        {
            var allowed = character >= 'A' && character <= 'Z' ||
                          character >= 'a' && character <= 'z' ||
                          character >= '0' && character <= '9' ||
                          character == ' ';
            if (allowed && _editText.Length < EditMaxChars && !(character == ' ' && _editText.Length == 0))
                _editText += character;
        }
        _caretForceUntil = Time.GetTicksMsec() + 600;
        QueueRedraw();
    }

    /// <summary>Automation: clear the name edit (same result as pressing Backspace repeatedly).</summary>
    public void ProbeClearEdit()
    {
        if (_mode is not (Mode.CreateUser or Mode.RenameUser))
            return;
        _editText = string.Empty;
        _caretForceUntil = Time.GetTicksMsec() + 600;
        QueueRedraw();
    }

    /// <summary>Automation: select a roster row exactly as a list click does (double-click confirms).</summary>
    public void ProbeClickRow(int index, bool doubleClick = false)
    {
        if (_mode != Mode.UserList || index < 0 || index >= _rows.Count)
            return;
        if (index == _createRowIndex)
        {
            OpenCreateUser();
            return;
        }
        if (index < _numUsers)
        {
            _selectedIndex = index;
            QueueRedraw();
            if (doubleClick)
                ConfirmSelectedUser();
        }
    }
}
