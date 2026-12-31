using System;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;

namespace PVZGodotZP.Level;

public sealed partial class LevelRuntime
{
    // R148 P48 Board::Update 5764-5766 / Plant.cpp 4185-4201: CURSOR_TYPE_COBCANNON_TARGET
    // state. Non-zero target handle means the next left mouse press is the target click.
    private long _cobCannonTargetHandle;
    private float _cobCannonMouseX, _cobCannonMouseY;
    private int _cobCannonCursorDelayCounter;
    private int _cobCannonFireSerial;

    public bool CobCannonTargeting => _cobCannonTargetHandle != 0;
    public int CobCannonFireSerial => _cobCannonFireSerial;
    public int CobCannonCursorDelay => _cobCannonCursorDelayCounter;
    public Vector2 CobCannonTargetCursor => new(_cobCannonMouseX, _cobCannonMouseY);

    public void CancelCobCannonTargeting()
    {
        if (_cobCannonTargetHandle != 0)
            GD.Print($"LEVEL cob target cancel handle={_cobCannonTargetHandle}");
        _cobCannonTargetHandle = 0;
        _cobCannonCursorDelayCounter = 0;
    }

    /// <summary>v1.1.6 V116-saves: right-click cancellation of a picked Cob Cannon target.
    /// Only the target cursor/handle state changes; journal so replay clears the same state.</summary>
    public bool CancelCobCannonTargetingFromInput()
    {
        if (_cobCannonTargetHandle == 0) return false;
        CancelCobCannonTargeting();
        LogResumeAction("cobcancel");
        return true;
    }

    private void AdvanceCobCannonTargeting()
    {
        if (_cobCannonCursorDelayCounter > 0) _cobCannonCursorDelayCounter--;
    }

    /// <summary>Board MouseDown normal cursor: hit a READY CobCannon (Plant::MouseHitTest
    /// 4185-4201). Stores its handle, cursor start point and delay30; mouse button itself does
    /// not fire. Returns true when a READY cannon consumed the click.</summary>
    public bool TryPickCobCannonAt(Vector2 position)
    {
        if (Phase != LevelPhase.Battle || Bridge is not ActorSceneBridge scene) return false;
        foreach (var snapshot in ((IActorCombatBridge)Bridge).SnapshotActors())
        {
            if (!snapshot.IsPlant || !snapshot.IsAlive) continue;
            if (!Bridge.TryGetActorDefinition(snapshot.ActorId, out var definition) ||
                !definition.HasComponent("cobCannon")) continue;
            if (scene.TryGetActorState(snapshot.Handle) is not { } state) continue;
            if (state.State != CobCannonComponent.StateReady) continue;
            // Plant rect COB_CANNON mX+0,mY,width140,height80 (source GetPlantRect).
            if (position.X < state.X || position.X >= state.X + 140f ||
                position.Y < state.Y || position.Y >= state.Y + 80f) continue;
            _cobCannonTargetHandle = state.Handle;
            _cobCannonCursorDelayCounter = 30;
            _cobCannonMouseX = position.X;
            _cobCannonMouseY = position.Y;
            LogResumeAction("cobpick", x: position.X, y: position.Y);
            GD.Print($"LEVEL cob target pick handle={state.Handle} x={position.X:F1} y={position.Y:F1} delay={_cobCannonCursorDelayCounter}");
            return true;
        }
        return false;
    }

    /// <summary>MouseDownCobcannonFire 3592-3611. Valid click y>=80. If delay>0 and the
    /// click is within 100px of the READY pick point, ignore the accidental click. Otherwise
    /// CobCannonFire(targetX-47,targetY) on the still-live selected cannon and ClearCursor.
    /// Returns true when a target-cursor click was consumed (including ignored protection).</summary>
    public bool TryFireCobCannonTargetAt(Vector2 position)
    {
        if (!CobCannonTargeting) return false;
        if (position.Y < 80f)
        {
            GD.Print($"LEVEL cob target ignored y<80 x={position.X:F1} y={position.Y:F1}");
            return true;
        }
        var dx = position.X - _cobCannonMouseX;
        var dy = position.Y - _cobCannonMouseY;
        if (_cobCannonCursorDelayCounter > 0 && dx * dx + dy * dy < 100f * 100f)
        {
            GD.Print($"LEVEL cob target protected delay={_cobCannonCursorDelayCounter} dist={MathF.Sqrt(dx * dx + dy * dy):F1}");
            return true;
        }
        var handle = _cobCannonTargetHandle;
        CancelCobCannonTargeting();
        if (Bridge is not ActorSceneBridge scene || scene.TryGetActorState((int)handle) is not { } state)
            return true;
        if (state.GetComponent<CobCannonComponent>() is not { } comp || !comp.BeginFire(state, position.X, position.Y))
            return true;
        _cobCannonFireSerial++;
        LogResumeAction("cobfire", x: position.X, y: position.Y);
        GD.Print($"LEVEL cob target fire handle={handle} click=({position.X:F1},{position.Y:F1})");
        return true;
    }
}
