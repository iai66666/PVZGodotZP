using Godot;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// r87-dialogs: shared popup drag state, ported from the original Sexy::Dialog drag.
/// Source: PvZ-Portable/src/SexyAppFramework/widget/Dialog.cpp:345-399.
///   MouseDown (click count 1): mDragging=true; mDragMouseX/Y = dialog-local pointer.
///   MouseDrag: aNewX = mX + x - mDragMouseX, clamped so the dialog overhangs the
///     viewport by at most 8 px on each side; then the drag anchor is recomputed
///     (mX + x - aNewX) and clamped to [8, size-9] so the pointer cannot outrun the dialog.
///   MouseUp: mDragging=false.
/// This class only owns state. Hosts decide where a drag may begin (a non-interactive
/// point of the topmost dialog, never a button/slider/checkbox/row/edit child), and
/// apply Offset to both drawing and hit tests. Offsets are relative to the dialog's
/// default position, so Reset() restores the original placement.
/// </summary>
public sealed class DialogDrag
{
    /// <summary>Dialog overhang allowance on each screen edge (Dialog.cpp:361-372).</summary>
    public const float ScreenOverhang = 8f;
    /// <summary>Clamped drag anchor range is [8, size-9] (Dialog.cpp:379-387).</summary>
    public const float AnchorInset = 8f;

    /// <summary>Current translation from the dialog's default (closed/reopened) position.</summary>
    public Vector2 Offset { get; private set; }

    /// <summary>True between a successful Begin and End (the dialog owns the pointer).</summary>
    public bool IsDragging { get; private set; }

    /// <summary>True once this drag changed Offset; a press/release without movement is a click.</summary>
    public bool Moved { get; private set; }

    /// <summary>Pointer local to the dialog after the latest clamp (mDragMouseX/Y).</summary>
    public Vector2 AnchorLocal { get; private set; }
    private Vector2 _pressPointer;

    /// <summary>Forget the drag and restore the default position (close/reopen/mode change).</summary>
    public void Reset()
    {
        Offset = Vector2.Zero;
        IsDragging = false;
        Moved = false;
        AnchorLocal = Vector2.Zero;
        _pressPointer = Vector2.Zero;
    }

    /// <summary>
    /// Dialog::MouseDown: start only when the pointer is inside the dialog's current
    /// rectangle. Callers pass the dialog's default rectangle and the first click of a
    /// press (theClickCount == 1) after ruling out every interactive child rect.
    /// </summary>
    public bool Begin(Vector2 pointer, Rect2 dialogAtRest)
    {
        if (IsDragging)
            return false;
        var current = new Rect2(dialogAtRest.Position + Offset, dialogAtRest.Size);
        if (!current.HasPoint(pointer))
            return false;
        IsDragging = true;
        Moved = false;
        AnchorLocal = pointer - current.Position;
        _pressPointer = pointer;
        return true;
    }

    /// <summary>
    /// Dialog::MouseDrag. Returns true when Offset changed. The viewport is the logical
    /// 800x600 dialog surface (canvas_items stretch), matching the original widget manager.
    /// </summary>
    public bool Move(Vector2 pointer, Rect2 dialogAtRest, Vector2 viewport)
    {
        if (!IsDragging)
            return false;
        // Any pointer travel during the press is a drag gesture even when the dialog is already
        // clamped against the screen edge and cannot translate further. A stationary press/release
        // stays a click (GAME PAUSED blank-area resume relies on this distinction).
        if (pointer != _pressPointer)
            Moved = true;
        var previous = Offset;
        var currentX = dialogAtRest.Position.X + Offset.X;
        var currentY = dialogAtRest.Position.Y + Offset.Y;
        var localX = pointer.X - currentX;
        var localY = pointer.Y - currentY;
        var newX = currentX + localX - AnchorLocal.X;
        var newY = currentY + localY - AnchorLocal.Y;

        // Dialog.cpp:361-372: keep the whole dialog on screen except for an 8 px overhang.
        if (newX < -ScreenOverhang)
            newX = -ScreenOverhang;
        else if (newX + dialogAtRest.Size.X > viewport.X + ScreenOverhang)
            newX = viewport.X - dialogAtRest.Size.X + ScreenOverhang;
        if (newY < -ScreenOverhang)
            newY = -ScreenOverhang;
        else if (newY + dialogAtRest.Size.Y > viewport.Y + ScreenOverhang)
            newY = viewport.Y - dialogAtRest.Size.Y + ScreenOverhang;

        // Dialog.cpp:374-387: mDragMouseX/Y = old mX + local x - aNewX, clamped to [8, size-9].
        var anchorX = currentX + localX - newX;
        var anchorY = currentY + localY - newY;
        if (anchorX < AnchorInset)
            anchorX = AnchorInset;
        else if (anchorX > dialogAtRest.Size.X - AnchorInset - 1f)
            anchorX = dialogAtRest.Size.X - AnchorInset - 1f;
        if (anchorY < AnchorInset)
            anchorY = AnchorInset;
        else if (anchorY > dialogAtRest.Size.Y - AnchorInset - 1f)
            anchorY = dialogAtRest.Size.Y - AnchorInset - 1f;
        AnchorLocal = new Vector2(anchorX, anchorY);

        // Dialog.cpp:389: Move(aNewX, aNewY); offsets stay relative to the default rect.
        Offset = new Vector2(newX - dialogAtRest.Position.X, newY - dialogAtRest.Position.Y);
        if (Offset != previous)
        {
            Moved = true;
            return true;
        }
        return false;
    }

    /// <summary>Dialog::MouseUp. Returns whether the drag actually moved (click suppression).</summary>
    public bool End()
    {
        if (!IsDragging)
            return false;
        IsDragging = false;
        return Moved;
    }
}
