using PVZGodotZP.Data;

namespace PVZGodotZP.Core;

/// <summary>
/// r60: pure 100 Hz state machine for GOTY/PvZ-Portable Music::UpdateMusicBurst scheme 2
/// (MUSIC_TUNE_NIGHT_MOONGRAINS). The melody (main) and drums are two module instances:
///   OFF       main 1, drums 0. >= start zombies (or huge-wave countdown) starts STARTING.
///   STARTING  queue drums at the current main order; when the main order changes the drums
///             become audible at once (volume 1) and JumpToOrder 76 (main even) / 77 (odd).
///             From the following tick main fades linearly 1 -> 0 over mainFadeOutTicks.
///   ON        main 0, drums 1, at least onMinTicks; then < stop zombies begins FINISHING.
///   FINISHING finishTicks: drums fade linearly 1 -> 0 over drumsFadeTicks; main stays 0 until
///             only mainFadeInTicks remain, then ramps 0 -> 1; OFF once counter 0 and drums OFF.
/// Every bound, threshold and jump order comes from music_schemes.json via MusicBurstSpec.
/// All counters are remaining ticks, exactly like the original code.
/// </summary>
public sealed class MusicBurstScheme2
{
    public const int BurstOff = 0;
    public const int BurstStarting = 1;
    public const int BurstOn = 2;
    public const int BurstFinishing = 3;

    public const int DrumsOff = 0;
    public const int DrumsOnQueued = 1;
    public const int DrumsOn = 2;
    public const int DrumsFading = 4;

    private readonly MusicBurstSpec _spec;

    public MusicBurstScheme2(MusicBurstSpec spec)
    {
        _spec = spec ?? throw new ArgumentNullException(nameof(spec));
        Reset();
    }

    public MusicBurstSpec Spec => _spec;
    public int State { get; private set; }
    public int Counter { get; private set; }
    public int DrumsState { get; private set; }
    public int DrumsCounter { get; private set; }
    public int QueuedMainOrder { get; private set; } = -1;
    public int HugeTicks { get; private set; }
    /// <summary>Linear gain multiplier for the main (melody) instance, 0..1.</summary>
    public float MainVolume { get; private set; } = 1f;
    /// <summary>Linear gain multiplier for the drums instance, 0..1.</summary>
    public float DrumsVolume { get; private set; }
    /// <summary>Non-negative only on the tick the drums join; caller must JumpToOrder this value.</summary>
    public int DrumsJumpOrder { get; private set; } = -1;

    public void Reset()
    {
        State = BurstOff; Counter = 0;
        DrumsState = DrumsOff; DrumsCounter = 0; QueuedMainOrder = -1;
        HugeTicks = 0; MainVolume = 1f; DrumsVolume = 0f; DrumsJumpOrder = -1;
    }

    /// <summary>Same 400-tick huge-wave lead the project already feeds for scheme1 (Board override stand-in).</summary>
    public void TriggerHuge() => HugeTicks = _spec.HugeTicks;

    /// <summary>One 100 Hz update. mainOrder is the packed tracker order of the main instance.</summary>
    public void Tick(int zombiesOnScreen, int mainOrder)
    {
        if (HugeTicks > 0) HugeTicks--;
        DrumsJumpOrder = -1;
        if (Counter > 0) Counter--;
        if (DrumsCounter > 0) DrumsCounter--;
        var trigger = zombiesOnScreen >= _spec.StartZombies || HugeTicks > 0;
        var main = 1f;
        switch (State)
        {
            case BurstOff:
                if (trigger) { State = BurstStarting; Counter = _spec.MainFadeOutTicks; }
                break;
            case BurstStarting:
                if (DrumsState == DrumsOff)
                {
                    DrumsState = DrumsOnQueued;
                    QueuedMainOrder = mainOrder;
                    Counter = _spec.MainFadeOutTicks;
                }
                else if (DrumsState == DrumsOnQueued)
                {
                    // While the drums wait for the next main order the 400-tick counter keeps resetting.
                    Counter = _spec.MainFadeOutTicks;
                }
                else
                {
                    main = Math.Clamp(Counter / (float)_spec.MainFadeOutTicks, 0f, 1f);
                    if (Counter == 0)
                    {
                        State = BurstOn;
                        Counter = _spec.OnMinTicks;
                    }
                }
                break;
            case BurstOn:
                main = 0f;
                if (Counter == 0 && zombiesOnScreen < _spec.StopZombies && HugeTicks == 0)
                {
                    State = BurstFinishing;
                    Counter = _spec.FinishTicks;
                    DrumsState = DrumsFading;
                    DrumsCounter = _spec.DrumsFadeTicks;
                }
                break;
            case BurstFinishing:
                main = Counter >= _spec.MainFadeInTicks
                    ? 0f
                    : Math.Clamp((_spec.MainFadeInTicks - Counter) / (float)_spec.MainFadeInTicks, 0f, 1f);
                if (Counter == 0 && DrumsState == DrumsOff) State = BurstOff;
                break;
        }

        var drums = 0f;
        switch (DrumsState)
        {
            case DrumsOnQueued:
                if (mainOrder >= 0 && mainOrder != QueuedMainOrder)
                {
                    drums = 1f;
                    DrumsState = DrumsOn;
                    DrumsJumpOrder = mainOrder % 2 == 0 ? _spec.JumpEvenOrder : _spec.JumpOddOrder;
                }
                break;
            case DrumsOn:
                drums = 1f;
                break;
            case DrumsFading:
                drums = Math.Clamp(DrumsCounter / (float)_spec.DrumsFadeTicks, 0f, 1f);
                if (DrumsCounter == 0) DrumsState = DrumsOff;
                break;
        }
        MainVolume = main;
        DrumsVolume = drums;
    }

    /// <summary>Offline helper: run several 100 Hz updates at one fixed main order (returns the last jump seen).</summary>
    public int TickMultiple(int zombiesOnScreen, int ticks, int mainOrder)
    {
        var jump = -1;
        for (var i = 0; i < ticks; i++)
        {
            Tick(zombiesOnScreen, mainOrder);
            if (DrumsJumpOrder >= 0) jump = DrumsJumpOrder;
        }
        return jump;
    }
}

