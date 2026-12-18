using System;
using Godot;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

/// <summary>
/// r87-dialogs / r108-drag-policy: drag state and routing for the self-drawn LevelScene popups.
/// r108: only the two original pause dialogs keep DialogDrag — the in-level ESC pause Options
/// panel and the GAME PAUSED dialog. Restart? / Leave Game? confirmations, Continue Game? and
/// its nested restart confirmation, GameOverDialog and Dave's upsell are click-only: they have
/// no DialogDrag state at all, so their buttons keep the plain pointer path.
/// </summary>
public partial class LevelScene
{
    /// <summary>r107: real visible drag surface in content-local coords: (-O,0,800+2O,600)
    /// at 16:9, the original (0,0,800,600) at 4:3. Both r108 draggable pause dialogs clamp to it.</summary>
    private Rect2 DialogDragSpan => WsSpan();
    private static readonly Rect2 OptionsDialogPanelRect = new(OptionsOrigin, new Vector2(423f, 498f));

    // r108: the ONLY two LevelScene dialogs allowed to drag (explicit opt-in; default is off).
    private readonly DialogDrag _pauseOptionsDrag = new(DialogDragTarget.PauseOptions);
    private readonly DialogDrag _pauseGamePausedDrag = new(DialogDragTarget.GamePaused);

    internal Vector2 PauseOptionsDragOffset => _pauseOptionsDrag.Offset;
    internal Vector2 PauseGamePausedDragOffset => _pauseGamePausedDrag.Offset;
    internal bool PauseOptionsDragging => _pauseOptionsDrag.IsDragging;
    internal bool PauseGamePausedDragging => _pauseGamePausedDrag.IsDragging;

    /// <summary>New pause menu / GAME PAUSED instance starts centered (r87-dialogs).</summary>
    private void ResetPauseMenuDrags()
    {
        _pauseOptionsDrag.Reset();
        _pauseGamePausedDrag.Reset();
        if (_pauseDialogZombie != null)
            _pauseDialogZombie.Position = PauseDialogZombieOrigin;
    }

    // ------------------------------------------------------------------ pause Options / GAME PAUSED drag

    /// <summary>Offset of the visible pause dialog: only the two draggable pause dialogs have
    /// one. Restart? / Leave Game? confirmations are fixed (zero) and click-only.</summary>
    private Vector2 ActivePausedDialogOffset
    {
        get
        {
            if (_confirmRestart || _confirmLeaveGame)
                return Vector2.Zero;
            if (_pauseDialog)
                return _pauseGamePausedDrag.Offset;
            return _pauseOptionsDrag.Offset;
        }
    }

    /// <summary>
    /// Dialog::MouseDown gate for the two draggable pause dialogs. Buttons, checkboxes and the
    /// WHOLE slider track rects are child widgets in the source and never start a dialog drag.
    /// Everything else inside the topmost dialog rect (title, body, panel background) begins the
    /// drag. The confirmations (Restart? / Leave Game?) on top of Options are not draggable:
    /// this returns false for them so their buttons keep the plain click path.
    /// </summary>
    private bool TryBeginPausedDialogDrag(Vector2 pointer, bool doubleClick)
    {
        if (doubleClick || _confirmRestart || _confirmLeaveGame)
            return false;
        if (_pauseDialog)
        {
            var local = pointer - _pauseGamePausedDrag.Offset;
            // The footer Resume Game stone button is a child widget. The rest of the
            // GAME PAUSED panel is dialog background; a click without movement still resumes
            // on release, while a press that moves becomes a drag and never resumes.
            if (PauseDialogButtonRect.HasPoint(local))
                return false;
            return _pauseGamePausedDrag.Begin(pointer, PauseDialogRect);
        }
        var optionsLocal = pointer - _pauseOptionsDrag.Offset;
        if (OptionsMusicSliderRect.HasPoint(optionsLocal) || OptionsSfxSliderRect.HasPoint(optionsLocal) ||
            OptionsAccelerationCheckRect.HasPoint(optionsLocal) || OptionsFullscreenCheckRect.HasPoint(optionsLocal) ||
            PauseRestartRect.HasPoint(optionsLocal) || PauseMainMenuRect.HasPoint(optionsLocal) ||
            PauseMoreSettingsRect.HasPoint(optionsLocal) || PauseBackToGameRect.HasPoint(optionsLocal))
            return false;
        return _pauseOptionsDrag.Begin(pointer, OptionsDialogPanelRect);
    }

    /// <summary>Move whichever pause dialog owns the active drag. Returns true while dragging.</summary>
    private bool MovePausedDialogDrag(Vector2 pointer)
    {
        // Restart? / Leave Game? confirmations are not draggable and sit on top of Options.
        if (_confirmRestart || _confirmLeaveGame)
            return false;
        if (_pauseDialog)
        {
            if (!_pauseGamePausedDrag.IsDragging)
                return false;
            if (_pauseGamePausedDrag.Move(pointer, PauseDialogRect, DialogDragSpan))
                SyncPauseDialogZombieDragPosition();
            return true;
        }
        if (!_pauseOptionsDrag.IsDragging)
            return false;
        _pauseOptionsDrag.Move(pointer, OptionsDialogPanelRect, DialogDragSpan);
        return true;
    }

    /// <summary>GAME PAUSED is a composite: frame, text layer and Zombie_paper node share one offset.</summary>
    private void SyncPauseDialogZombieDragPosition()
    {
        if (_pauseDialogZombie != null)
            _pauseDialogZombie.Position = PauseDialogZombieOrigin + _pauseGamePausedDrag.Offset;
    }

    /// <summary>End the paused dialog drag on pointer-up. A stationary GAME PAUSED click resumes.</summary>
    private bool EndPausedDialogDrag(Vector2 pointer)
    {
        if (_confirmRestart || _confirmLeaveGame)
            return false;
        if (_pauseGamePausedDrag.IsDragging)
        {
            var moved = _pauseGamePausedDrag.Moved;
            _pauseGamePausedDrag.End();
            if (!moved)
            {
                GD.Print($"LEVEL pause dialog resume click=({pointer.X:F0},{pointer.Y:F0})");
                SetPaused(false);
            }
            return true;
        }
        if (_pauseOptionsDrag.IsDragging)
        {
            _pauseOptionsDrag.End();
            return true;
        }
        return false;
    }
}
