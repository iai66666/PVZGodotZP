using System;
using Godot;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

/// <summary>
/// r87-dialogs: drag state and routing for the self-drawn LevelScene popups. One DialogDrag
/// instance per dialog keeps offsets independent (Options stays where it was while a
/// confirmation is opened on top); only the topmost dialog receives a drag. Every
/// coordinate check uses the same logical pointer transformation as the drawing transform.
/// </summary>
public partial class LevelScene
{
    /// <summary>r107: real visible drag surface in content-local coords: (-O,0,800+2O,600)
    /// at 16:9, the original (0,0,800,600) at 4:3. Every self-drawn dialog drag clamps to it.</summary>
    private Rect2 DialogDragSpan => WsSpan();
    private static readonly Rect2 OptionsDialogPanelRect = new(OptionsOrigin, new Vector2(423f, 498f));
    private readonly DialogDrag _pauseOptionsDrag = new();
    private readonly DialogDrag _pauseRestartDrag = new();
    private readonly DialogDrag _pauseGamePausedDrag = new();
    private readonly DialogDrag _leaveGameDrag = new();
    private readonly DialogDrag _resumePromptDrag = new();
    private readonly DialogDrag _resumeRestartDrag = new();
    private readonly DialogDrag _gameOverDrag = new();

    internal Vector2 PauseOptionsDragOffset => _pauseOptionsDrag.Offset;
    internal Vector2 PauseRestartDragOffset => _pauseRestartDrag.Offset;
    internal Vector2 PauseGamePausedDragOffset => _pauseGamePausedDrag.Offset;
    internal Vector2 LeaveGameDragOffset => _leaveGameDrag.Offset;
    internal Vector2 ResumePromptDragOffset => _resumePromptDrag.Offset;
    internal Vector2 ResumeRestartDragOffset => _resumeRestartDrag.Offset;
    internal Vector2 GameOverDragOffset => _gameOverDrag.Offset;
    internal bool GameOverDragging => _gameOverDrag.IsDragging;
    internal bool PauseOptionsDragging => _pauseOptionsDrag.IsDragging;
    internal bool PauseGamePausedDragging => _pauseGamePausedDrag.IsDragging;
    internal bool ResumePromptDragging => _resumePromptDrag.IsDragging;

    /// <summary>New pause menu / GAME PAUSED instance starts centered (r87-dialogs).</summary>
    private void ResetPauseMenuDrags()
    {
        _pauseOptionsDrag.Reset();
        _pauseRestartDrag.Reset();
        _pauseGamePausedDrag.Reset();
        _leaveGameDrag.Reset();
        if (_pauseDialogZombie != null)
            _pauseDialogZombie.Position = PauseDialogZombieOrigin;
    }

    /// <summary>A newly presented Continue Game? prompt starts centered (r87-dialogs).</summary>
    private void ResetResumePromptDrags()
    {
        _resumePromptDrag.Reset();
        _resumeRestartDrag.Reset();
    }

    // ------------------------------------------------------------------ pause / options / confirmations

    private Vector2 ActivePausedDialogOffset
    {
        get
        {
            if (_confirmRestart) return _pauseRestartDrag.Offset;
            if (_confirmLeaveGame) return _leaveGameDrag.Offset;
            if (_pauseDialog) return _pauseGamePausedDrag.Offset;
            return _pauseOptionsDrag.Offset;
        }
    }

    /// <summary>
    /// Dialog::MouseDown gate for the visible paused popup. Buttons, checkboxes and the
    /// WHOLE slider track rects are child widgets in the source and never start a dialog
    /// drag. Everything else inside the topmost dialog rect (title, body, panel background)
    /// begins the drag; only the topmost rect is consulted, so a confirmation over Options
    /// moves alone.
    /// </summary>
    private bool TryBeginPausedDialogDrag(Vector2 pointer, bool doubleClick)
    {
        if (doubleClick)
            return false;
        if (_confirmRestart)
        {
            var local = pointer - _pauseRestartDrag.Offset;
            if (ConfirmRestartYesRect.HasPoint(local) || ConfirmRestartNoRect.HasPoint(local))
                return false;
            return _pauseRestartDrag.Begin(pointer, RestartConfirmDialogRect);
        }
        if (_confirmLeaveGame)
        {
            var local = pointer - _leaveGameDrag.Offset;
            if (LeaveGameYesRect.HasPoint(local) || LeaveGameNoRect.HasPoint(local))
                return false;
            return _leaveGameDrag.Begin(pointer, LeaveGameDialogRect);
        }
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

    /// <summary>Move whichever paused dialog owns the active drag. Returns true while dragging.</summary>
    private bool MovePausedDialogDrag(Vector2 pointer)
    {
        DialogDrag drag;
        Rect2 rect;
        if (_confirmRestart)
        {
            drag = _pauseRestartDrag; rect = RestartConfirmDialogRect;
        }
        else if (_confirmLeaveGame)
        {
            drag = _leaveGameDrag; rect = LeaveGameDialogRect;
        }
        else if (_pauseDialog)
        {
            drag = _pauseGamePausedDrag; rect = PauseDialogRect;
        }
        else
        {
            drag = _pauseOptionsDrag; rect = OptionsDialogPanelRect;
        }
        if (!drag.IsDragging)
            return false;
        if (drag.Move(pointer, rect, DialogDragSpan) && ReferenceEquals(drag, _pauseGamePausedDrag))
            SyncPauseDialogZombieDragPosition();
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
        if (_pauseRestartDrag.IsDragging)
        {
            _pauseRestartDrag.End();
            return true;
        }
        if (_leaveGameDrag.IsDragging)
        {
            _leaveGameDrag.End();
            return true;
        }
        return false;
    }

    // ------------------------------------------------------------------ Continue Game? prompt

    private DialogDrag ActiveResumeDrag => _confirmResumeRestart ? _resumeRestartDrag : _resumePromptDrag;
    private Rect2 ActiveResumeDialogRect => _confirmResumeRestart ? ResumeRestartConfirmRect : ResumePromptDialogRect;
    private Vector2 ActiveResumePromptOffset => ActiveResumeDrag.Offset;

    private bool TryBeginResumePromptDrag(Vector2 pointer, bool doubleClick)
    {
        if (doubleClick)
            return false;
        var local = pointer - ActiveResumePromptOffset;
        if (_confirmResumeRestart)
        {
            if (ResumeRestartConfirmYesRect.HasPoint(local) || ResumeRestartConfirmNoRect.HasPoint(local))
                return false;
        }
        else if (ResumePromptContinueRect.HasPoint(local) || ResumePromptRestartRect.HasPoint(local) ||
                 ResumePromptCancelRect.HasPoint(local))
        {
            return false;
        }
        return ActiveResumeDrag.Begin(pointer, ActiveResumeDialogRect);
    }

    private bool MoveResumePromptDrag(Vector2 pointer)
    {
        var drag = ActiveResumeDrag;
        if (!drag.IsDragging)
            return false;
        drag.Move(pointer, ActiveResumeDialogRect, DialogDragSpan);
        return true;
    }

    private void HandleResumePromptRelease(Vector2 pointer)
    {
        var drag = ActiveResumeDrag;
        if (drag.IsDragging)
            drag.End();
    }

    // ------------------------------------------------------------------ GameOverDialog

    private bool TryBeginGameOverDrag(Vector2 pointer, bool doubleClick)
    {
        if (doubleClick || _runtime == null || _runtime.Phase != LevelPhase.Lost)
            return false;
        var local = pointer - _gameOverDrag.Offset;
        // TRY AGAIN is a child stone button of the dialog and moves with it; MAIN MENU is a
        // separate button pinned to the screen top-right (LawnDialog.cpp:533-538) so its
        // hit test never subtracts the dialog offset.
        if (GameOverTryAgainRect.HasPoint(local) || GameOverMenuRect.HasPoint(WsRightHud(pointer)))
            return false;
        return _gameOverDrag.Begin(pointer, GameOverDialogRect);
    }

    private void MoveGameOverDrag(Vector2 pointer)
    {
        if (!_gameOverDrag.IsDragging)
            return;
        if (_gameOverDrag.Move(pointer, GameOverDialogRect, DialogDragSpan))
            _gameOverLayer?.QueueRedraw();
    }

    private void HandleLostPress(Vector2 pointer, bool doubleClick)
    {
        if (TryBeginGameOverDrag(pointer, doubleClick))
        {
            _pauseLeftHeld = false;
            _gameOverLayer?.QueueRedraw();
            return;
        }
        HandleLostClick(pointer);
    }

    private void HandleLostRelease(Vector2 pointer)
    {
        if (!_gameOverDrag.IsDragging)
            return;
        _gameOverDrag.End();
        _pauseLeftHeld = false;
        _gameOverLayer?.QueueRedraw();
    }
}
