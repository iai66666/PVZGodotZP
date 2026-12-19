using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;

namespace PVZGodotZP.Level;

/// <summary>r116 3-6 Board::DoFwoosh flame row (Board.cpp 9281-9328). One entry per DoFwoosh
/// call; a newer call on the same row replaces the previous flames (source ReanimationDie).
/// CountdownTicks is mFwooshCountDown (100): while &gt; 0 every 100 Hz tick decrements it and
/// the first (Count - remaining) flames switch to anim_done, remaining = curve(50..0,12..0).
/// The flame reanims stay until replaced or battle end, same as the source mFwooshID slots.</summary>
public sealed class FwooshRuntime
{
    public int Serial;
    public int Row;
    public string Reanim = string.Empty;
    public string Animation = "anim_flame";
    public string DoneAnimation = "anim_done";
    public float DoneRateFps = 15f;
    public float BaseRateFps = 12f;
    public int CountdownTicks;
    public int StartCountdownTicks;
    public int FadeTicks = 50;
    public int ZIndex;
    public FwooshFlame[] Flames = Array.Empty<FwooshFlame>();
    public int[] DoneAtTick;
    public int ElapsedTicks;
    public bool Replaced;

    public int RemainingFlames
    {
        get
        {
            if (FadeTicks <= 0) return 0;
            var c = Math.Clamp(CountdownTicks, 0, FadeTicks);
            return (int)MathF.Round(Flames.Length * c / (float)FadeTicks);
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
            _iceTimer[row] = IceTrailTimerTicks;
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
        foreach (var old in _fwooshStates)
        {
            if (old.Row == spec.Row)
                old.Replaced = true;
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
            runtime.DoneAtTick[i] = -1;
        }
        _fwooshStates.Add(runtime);
        GD.Print($"LEVEL fwoosh row={spec.Row} flames={count} countdown={spec.CountdownTicks} z={spec.ZIndex} tick={Tick}");
    }

    /// <summary>Board::UpdateFwoosh 9308-9328 once per Battle 100 Hz tick.</summary>
    private void AdvanceFwoosh()
    {
        for (var k = _fwooshStates.Count - 1; k >= 0; k--)
        {
            var f = _fwooshStates[k];
            if (f.Replaced)
            {
                _fwooshStates.RemoveAt(k);
                continue;
            }
            f.ElapsedTicks++;
            if (f.CountdownTicks <= 0) continue;
            f.CountdownTicks--;
            var remaining = f.RemainingFlames;
            var doneCount = f.Flames.Length - remaining;
            for (var i = 0; i < doneCount && i < f.DoneAtTick.Length; i++)
            {
                if (f.DoneAtTick[i] < 0)
                    f.DoneAtTick[i] = f.ElapsedTicks;
            }
        }
    }

    public IReadOnlyList<FwooshRuntime> FwooshStates => _fwooshStates;

    private void ClearFwoosh() => _fwooshStates.Clear();
}
