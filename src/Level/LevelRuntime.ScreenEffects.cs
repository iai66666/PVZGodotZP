using System.Collections.Generic;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

/// <summary>
/// r114 explosion accessibility: deterministic 100 Hz presentation state for the two effects the
/// user asked about, owned by the same Step() clock as the simulation (so Engine.TimeScale=0.3
/// makes them last 0.3x wall time and pausing freezes them; render FPS never enters the math).
///
///   * Screen shake: original Board::ShakeBoard(amountX, amountY) = counter 12; every Board::Update
///     decrements, resets at 0, otherwise flips X optionally and samples CURVE_BOUNCE. Requested by
///     the exact original callers that exist in this port: CherryBomb fuseExplosion (3,-4),
///     PotatoMine proximityMine (3,-4), Doom-shroom doomBlast (3,-4) — all data params. Ice-shroom
///     has no original ShakeBoard call, so it only flashes. See ScreenShakeRules.
///   * Explosion flash: Doom (purple, 50 ticks) and Ice (blue, 30 ticks) full-screen flashes only.
///     See ExplosionFlashRules (original PARTICLE_FULLSCREEN DoomFlash/IceFlash tracks).
///
/// This partial file is presentation-only: no RNG draw, no actor/logic field, no save/snapshot
/// field and no ActorSceneEvent (golden digests therefore keep the exact pre-r114 value). The
/// MenuSettings gates are read when presenting (so toggling them takes effect on the next frame,
/// including while the runtime tick is frozen by pause).
/// </summary>
public sealed partial class LevelRuntime
{
    /// <summary>One active full-screen explosion flash. Age is 100 Hz ticks since the trigger tick.</summary>
    public readonly record struct ScreenFlashEntry(ExplosionFlashKind Kind, int Age, int DurationTicks)
    {
        public ExplosionFlashSample Sample => ExplosionFlashRules.Sample(Kind, Age);
    }

    private readonly List<ScreenFlashEntry> _screenFlashes = new();
    // Raw deterministic Board::ShakeBoard state (never gated): counter = mShakeCounter, amounts =.
    private int _shakeCounter;
    private int _shakeDurationTicks = ScreenShakeRules.DefaultDurationTicks;
    private int _shakeAmountX;
    private int _shakeAmountY;
    private int _shakeOffsetX;
    private int _shakeOffsetY;
    private int _shakeSerial;
    private int _shakeStep;

    /// <summary>Active full-screen flashes, oldest first (raw timeline; drawing applies the gate).</summary>
    public IReadOnlyList<ScreenFlashEntry> ScreenFlashes => _screenFlashes;
    public int ScreenFlashCount => _screenFlashes.Count;

    /// <summary>Raw original mShakeCounter (12 at request, 11..1 bouncing, 0 ended).</summary>
    public int ScreenShakeCounter => _shakeCounter;
    public int ScreenShakeDurationTicks => _shakeDurationTicks;
    public int ScreenShakeSerial => _shakeSerial;
    /// <summary>Requested X amount after the deterministic flip history (diagnostics/tests).</summary>
    public int ScreenShakeAmountX => _shakeAmountX;
    public int ScreenShakeAmountY => _shakeAmountY;
    public int RawScreenShakeOffsetX => _shakeOffsetX;
    public int RawScreenShakeOffsetY => _shakeOffsetY;

    /// <summary>
    /// Visual board offset in logical pixels: the raw deterministic bounce gated by the persisted
    /// video/screen_shake setting. Zero whenever the setting is OFF (immediate, no restart).
    /// </summary>
    public int ScreenShakeOffsetX => MenuSettings.ScreenShakeEnabled ? _shakeOffsetX : 0;
    public int ScreenShakeOffsetY => MenuSettings.ScreenShakeEnabled ? _shakeOffsetY : 0;
    /// <summary>True while a shake request is bouncing, independent of the accessibility gate.</summary>
    public bool ScreenShakeActive => _shakeCounter > 0;
    /// <summary>True while the bounced offset is actually allowed to move the picture.</summary>
    public bool ScreenShakeVisible => _shakeCounter > 0 && MenuSettings.ScreenShakeEnabled;

    /// <summary>IActorHost.ScreenShakeRequest -> here. Original Board::ShakeBoard last call wins.</summary>
    public void RequestScreenShake(int amountX, int amountY, int ticks)
    {
        if (ticks <= 0)
            return;
        // Disabled at trigger time: do not even start the timeline (no counter, no offset).
        // A toggle during a live shake is handled every Step in AdvanceScreenEffects + getters.
        if (!MenuSettings.ScreenShakeEnabled)
        {
            GD.Print($"LEVEL screen shake suppressed (video/screen_shake=false) x={amountX} y={amountY} tick={Tick}");
            return;
        }
        _shakeCounter = ticks;
        _shakeDurationTicks = ticks;
        _shakeAmountX = amountX;
        _shakeAmountY = amountY;
        _shakeSerial++;
        _shakeStep = 0;
        // The trigger tick keeps the previous offset (0): Board::Update handles mShakeCounter at
        // its top, before UpdateGame calls DoSpecial/ShakeBoard; the first bounce is next tick.
        GD.Print($"LEVEL screen shake request x={amountX} y={amountY} ticks={ticks} tick={Tick} serial={_shakeSerial}");
    }

    /// <summary>IActorHost.ScreenFlashRequest -> here. Only Doom/Ice pass a known kind.</summary>
    public void RequestScreenFlash(ExplosionFlashKind kind)
    {
        var ticks = ExplosionFlashRules.DurationTicks(kind);
        if (ticks <= 0)
            return;
        // Disabled at trigger time: no flash entry at all (zero purple/blue pixels, zero state).
        if (!MenuSettings.ExplosionFlashEnabled)
        {
            GD.Print($"LEVEL explosion flash suppressed (video/explosion_flash=false) kind={kind} tick={Tick}");
            return;
        }
        _screenFlashes.Add(new ScreenFlashEntry(kind, 0, ticks));
        GD.Print($"LEVEL explosion flash request kind={kind} ticks={ticks} tick={Tick} active={_screenFlashes.Count}");
    }

    /// <summary>
    /// One 100 Hz Step, called at the top of Step() before Bridge.Tick exactly where the original
    /// Board::Update processed mShakeCounter before UpdateGame. Every shake/flash age therefore
    /// advances once per fixed simulation tick (slow motion / pause / replay / 30-240 FPS identical).
    /// </summary>
    private void AdvanceScreenEffects()
    {
        // Accessibility toggles can change at any time (More Settings stays live while paused).
        // Cancel in-flight state as soon as a gate is OFF, so re-enabling never resumes a stale
        // bounce/flash. While paused (no Step) the getters/Draw already return zero/nothing.
        if (!MenuSettings.ScreenShakeEnabled)
        {
            _shakeCounter = 0;
            _shakeOffsetX = 0;
            _shakeOffsetY = 0;
            _shakeStep = 0;
        }
        if (!MenuSettings.ExplosionFlashEnabled)
            _screenFlashes.Clear();

        if (_shakeCounter > 0)
        {
            _shakeCounter--;
            if (_shakeCounter == 0)
            {
                _shakeOffsetX = 0;
                _shakeOffsetY = 0;
            }
            else
            {
                _shakeStep++;
                if (ScreenShakeRules.FlipX(_shakeSerial, _shakeStep))
                    _shakeAmountX = -_shakeAmountX;
                _shakeOffsetX = ScreenShakeRules.CurveOffset(_shakeAmountX, _shakeCounter, _shakeDurationTicks);
                _shakeOffsetY = ScreenShakeRules.CurveOffset(_shakeAmountY, _shakeCounter, _shakeDurationTicks);
            }
        }

        for (var i = _screenFlashes.Count - 1; i >= 0; i--)
        {
            var flash = _screenFlashes[i];
            var age = flash.Age + 1;
            if (age >= flash.DurationTicks)
                _screenFlashes.RemoveAt(i);
            else
                _screenFlashes[i] = flash with { Age = age };
        }
    }

    /// <summary>Clear transient screen effects at battle init / house-entry / win (no state leaks).</summary>
    private void ResetScreenEffects()
    {
        _screenFlashes.Clear();
        _shakeCounter = 0;
        _shakeOffsetX = 0;
        _shakeOffsetY = 0;
        _shakeAmountX = 0;
        _shakeAmountY = 0;
        _shakeStep = 0;
        _shakeDurationTicks = ScreenShakeRules.DefaultDurationTicks;
    }
}
