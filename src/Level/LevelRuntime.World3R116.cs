using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;

namespace PVZGodotZP.Level;

/// <summary>v1.0.15 Board::DoFwoosh/UpdateFwoosh flame row (Board.cpp 9618-9667). One entry per
/// DoFwoosh call. A newer DoFwoosh on the SAME row kills only that row's still-anim_flame
/// slots (source ReanimationDie 9622-9630); flames that UpdateFwoosh already switched to
/// anim_done were nulled out of mFwooshID (9661) and keep playing their one-shot to the end.
/// The countdown is the ONE board-wide Board::mFwooshCountDown (100), shared by all rows:
/// every 100 Hz tick UpdateFwoosh decrements it and switches the first (Count - remaining)
/// live slots of EVERY row to anim_done (remaining = round(12*countdown/50), linear curve).
/// A switched reanimation (REANIM_PLAY_ONCE_FULL_LAST_FRAME, 15 fps, 10 frames) dies when
/// mAnimTime reaches 1 — 67 ticks after the switch.</summary>
public sealed class FwooshRuntime
{
    /// <summary>DoneAtTick slot values: still anim_flame (mFwooshID slot live) = -1;
    /// killed by a newer same-row DoFwoosh (ReanimationDie) = -2; otherwise the state's
    /// ElapsedTicks when UpdateFwoosh switched the flame to anim_done (>= 0).</summary>
    public const int NotDone = -1;
    public const int Killed = -2;
    public const int DoneLifetimeTicks = 67;

    public int Serial;
    public int Row;
    public string Reanim = string.Empty;
    public string Animation = "anim_flame";
    public string DoneAnimation = "anim_done";
    public float DoneRateFps = 15f;
    public float BaseRateFps = 12f;
    /// <summary>Mirror of LevelRuntime._fwooshCountdownTicks (Board::mFwooshCountDown).</summary>
    public int CountdownTicks;
    public int StartCountdownTicks;
    public int FadeTicks = 50;
    public int ZIndex;
    public FwooshFlame[] Flames = Array.Empty<FwooshFlame>();
    public int[] DoneAtTick = Array.Empty<int>();
    public int ElapsedTicks;

    public int RemainingFlames
    {
        get
        {
            if (FadeTicks <= 0) return 0;
            var c = Math.Clamp(CountdownTicks, 0, FadeTicks);
            return (int)MathF.Floor(Flames.Length * c / (float)FadeTicks + 0.5f);
        }
    }

    public bool IsDone(int index) => DoneAtTick[index] >= 0;
}

public sealed partial class LevelRuntime
{
    public const float BoardIceStart = 800f;
    public const float BobsledIceMinXLimit = 700f;
    public const int IceTrailTimerTicks = 3000;
    private readonly int[] _iceTimer = new int[BoardGeometry.MaxRows];
    private readonly float[] _iceMinX = new float[BoardGeometry.MaxRows];
    private bool _iceInitialized;
    private readonly List<FwooshRuntime> _fwooshStates = new();
    private int _fwooshSerial;
    // v1.0.15 Board::mFwooshCountDown (Board.cpp 9643): ONE board-wide field, not per row.
    private int _fwooshCountdownTicks;

    private void EnsureIceInitialized()
    {
        if (_iceInitialized) return;
        for (var i = 0; i < _iceMinX.Length; i++) _iceMinX[i] = BoardIceStart;
        _iceInitialized = true;
    }

    /// <summary>Board::mIceTimer[row] (0 = no ice).</summary>
    public int IceTimer(int row)
    {
        EnsureIceInitialized();
        return row >= 0 && row < _iceTimer.Length ? _iceTimer[row] : 0;
    }

    /// <summary>Board::mIceMinX[row] (BOARD_ICE_START=800 when absent).</summary>
    public float IceMinX(int row)
    {
        EnsureIceInitialized();
        return row >= 0 && row < _iceMinX.Length ? _iceMinX[row] : BoardIceStart;
    }

    public bool HasIceAtRow(int row) => IceTimer(row) != 0;

    /// <summary>Board::CanAddBobSled (Board.cpp 2625-2635): any row with live ice and minX &lt; 700.</summary>
    public bool CanAddBobSled()
    {
        EnsureIceInitialized();
        for (var row = 0; row < BoardGeometry.MaxRows; row++)
            if (_iceTimer[row] > 0 && _iceMinX[row] < BobsledIceMinXLimit)
                return true;
        return false;
    }

    /// <summary>Plant::DoSpecial JALAPENO: mBoard-&gt;mIceTimer[mRow] = 20.</summary>
    public void SetIceTimer(int row, int ticks)
    {
        EnsureIceInitialized();
        if (row < 0 || row >= _iceTimer.Length) return;
        _iceTimer[row] = Math.Max(0, ticks);
        GD.Print($"LEVEL ice timer row={row} ticks={_iceTimer[row]} minX={_iceMinX[row]:F1} tick={Tick}");
    }

    /// <summary>Zombie::UpdateZamboni 4041-4058: mIceMinX[row]=min(...), ice timer 3000 when anIceX&lt;800.</summary>
    public void ExtendIceTrail(int row, float iceX)
    {
        EnsureIceInitialized();
        if (row < 0 || row >= _ice_timer_length) return;
        _iceMinX[row] = MathF.Min(_iceMinX[row], iceX);
        if (iceX < 800f)
            // 1051 Zombie::UpdateZamboni 4088-4095: after setting 3000, Bobsled Bonanza
            // overrides it back to INT_MAX so the pre-existing ice never expires.
            _iceTimer[row] = BobsledBonanzaActive ? int.MaxValue : IceTrailTimerTicks;
    }

    private const int _ice_timer_length = BoardGeometry.MaxRows;

    private void AdvanceIce()
    {
        EnsureIceInitialized();
        for (var row = 0; row < _iceTimer.Length; row++)
        {
            if (_iceTimer[row] == 0) continue;
            _iceTimer[row]--;
            if (_iceTimer[row] == 0)
            {
                _iceMinX[row] = BoardIceStart;
                GD.Print($"LEVEL ice expired row={row} tick={Tick}");
            }
        }
    }

    private void ClearIce()
    {
        for (var row = 0; row < _iceTimer.Length; row++)
        {
            _iceTimer[row] = 0;
            _iceMinX[row] = BoardIceStart;
        }
        _iceInitialized = true;
    }

    /// <summary>Board::DoFwoosh (Board.cpp 9281-9306): 12 flame reanims along the row.</summary>
    public void RequestFwoosh(in FwooshSpec spec)
    {
        // 9622-9631: only THIS row's live mFwooshID slots are ReanimationDie'd. Slots that
        // already switched to anim_done were nulled there (9661) and are no longer in the
        // slot array, so those flames finish their one-shot unaffected.
        foreach (var old in _fwooshStates)
        {
            if (old.Row != spec.Row) continue;
            for (var i = 0; i < old.DoneAtTick.Length; i++)
                if (old.DoneAtTick[i] == FwooshRuntime.NotDone)
                    old.DoneAtTick[i] = FwooshRuntime.Killed;
        }
        var count = spec.Flames?.Count ?? 0;
        var runtime = new FwooshRuntime
        {
            Serial = ++_fwooshSerial,
            Row = spec.Row,
            Reanim = spec.Reanim,
            Animation = spec.Animation,
            DoneAnimation = spec.DoneAnimation,
            DoneRateFps = spec.DoneRateFps,
            CountdownTicks = spec.CountdownTicks,
            StartCountdownTicks = spec.CountdownTicks,
            FadeTicks = spec.FadeTicks,
            ZIndex = spec.ZIndex,
            Flames = new FwooshFlame[count],
            DoneAtTick = new int[count],
            BaseRateFps = 12f,
        };
        for (var i = 0; i < count; i++)
        {
            runtime.Flames[i] = spec.Flames![i];
            runtime.DoneAtTick[i] = FwooshRuntime.NotDone;
        }
        _fwooshStates.Add(runtime);
        // 9643: mFwooshCountDown = 100. A DoFwoosh on ANY row restarts this clock for every
        // live flame row, exactly like the single source Board member.
        _fwooshCountdownTicks = spec.CountdownTicks;
        foreach (var live in _fwooshStates) live.CountdownTicks = spec.CountdownTicks;
        GD.Print($"LEVEL fwoosh row={spec.Row} flames={count} countdown={spec.CountdownTicks} z={spec.ZIndex} tick={Tick}");
    }

    /// <summary>Board::UpdateFwoosh 9647-9667 once per 100 Hz tick. Step calls this BEFORE
    /// Bridge.Tick because the source runs mEffectSystem->Update (every reanimation mAnimTime
    /// advance) and UpdateFwoosh before UpdateGame -> Plant::Update -> DoSpecial -> DoFwoosh.</summary>
    private void AdvanceFwoosh()
    {
        for (var k = _fwooshStates.Count - 1; k >= 0; k--)
        {
            var f = _fwooshStates[k];
            f.ElapsedTicks++;
            if (IsFwooshExpired(f)) _fwooshStates.RemoveAt(k);
        }
        if (_fwooshCountdownTicks <= 0) return;   // 9649: if (mFwooshCountDown == 0) return;
        _fwooshCountdownTicks--;
        for (var k = 0; k < _fwooshStates.Count; k++)
        {
            var f = _fwooshStates[k];
            f.CountdownTicks = _fwooshCountdownTicks;
            // TodAnimateCurve(50, 0, countdown, 12, 0, CURVE_LINEAR) -> FloatRoundToInt.
            var remaining = f.FadeTicks > 0
                ? (int)MathF.Floor(f.Flames.Length * Math.Clamp(_fwooshCountdownTicks, 0, f.FadeTicks) / (float)f.FadeTicks + 0.5f)
                : 0;
            var doneCount = f.Flames.Length - remaining;
            for (var i = 0; i < doneCount && i < f.DoneAtTick.Length; i++)
                if (f.DoneAtTick[i] == FwooshRuntime.NotDone)
                    f.DoneAtTick[i] = f.ElapsedTicks;
        }
    }

    /// <summary>REANIM_PLAY_ONCE_FULL_LAST_FRAME dies at mAnimTime >= 1:
    /// 0.01 * 15 / 10 per tick * 67 ticks = 1.005 -> mDead. Killed flames are gone at once.</summary>
    private static bool IsFwooshExpired(FwooshRuntime f)
    {
        for (var i = 0; i < f.DoneAtTick.Length; i++)
        {
            var d = f.DoneAtTick[i];
            if (d == FwooshRuntime.NotDone) return false;
            if (d >= 0 && f.ElapsedTicks - d < FwooshRuntime.DoneLifetimeTicks) return false;
        }
        return true;
    }

    public IReadOnlyList<FwooshRuntime> FwooshStates => _fwooshStates;

    private void ClearFwoosh()
    {
        _fwooshStates.Clear();
        _fwooshCountdownTicks = 0;
    }
}
