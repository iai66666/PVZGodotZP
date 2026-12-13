using System;

namespace PVZGodotZP.Presentation.Battle;

public enum MusicBurstState
{
    Off,
    Starting,
    On,
    Finishing,
}

/// <summary>
/// Day burst state machine from audio-music-layers/report §5 and bgm_layers.json.
/// tick=100 Hz: START 400, drums queue 100, ON min 800, FINISH 800, drums fade 50.
/// The original UpdateMusicBurst address is not located; this is GOTY-crossed behavior.
/// Hi-hats are linear 0..1; melody stays 1; drums hard-cut on a 32-row mark.
/// </summary>
public sealed class MusicBurstStateMachine
{
    public const int StartTicks = 400;
    public const int DrumsQueueTicks = 100;
    public const int OnMinTicks = 800;
    public const int FinishTicks = 800;
    public const int DrumsFadeTicks = 50;
    public const double MarkSeconds = 2.084;
    public const int HugeTicks = 400;

    public MusicBurstState State { get; private set; } = MusicBurstState.Off;
    public int Counter { get; private set; }
    public float HihatVolume { get; private set; }
    public float DrumsVolume { get; private set; }
    private int _drumsEnterAt;
    private int _drumsQueuedAt = -1;
    private int _finishDrumsAt;
    private int _hugeTicks;

    public void Reset()
    {
        State = MusicBurstState.Off;
        Counter = 0;
        HihatVolume = 0f;
        DrumsVolume = 0f;
        _drumsEnterAt = 0;
        _drumsQueuedAt = -1;
        _finishDrumsAt = 0;
        _hugeTicks = 0;
    }

    public void TriggerHuge() => _hugeTicks = HugeTicks;

    public void Tick(int zombieCount, int ticks = 1, bool paused = false)
    {
        if (paused || ticks <= 0)
            return;
        if (_hugeTicks > 0)
            _hugeTicks = Math.Max(0, _hugeTicks - ticks);
        var trigger = zombieCount >= 10 || _hugeTicks > 0;

        switch (State)
        {
            case MusicBurstState.Off:
                if (trigger)
                    BeginStarting();
                break;
            case MusicBurstState.Starting:
                Counter += ticks;
                HihatVolume = Math.Min(1f, Counter / (float)StartTicks);
                if (_drumsQueuedAt < 0 && Counter >= DrumsQueueTicks)
                {
                    _drumsQueuedAt = Counter;
                    _drumsEnterAt = NextMark(Counter);
                }
                if (_drumsQueuedAt >= 0 && Counter >= _drumsEnterAt)
                    DrumsVolume = 1f;
                if (Counter >= StartTicks)
                {
                    State = MusicBurstState.On;
                    Counter = 0;
                    HihatVolume = 1f;
                    DrumsVolume = 1f;
                }
                break;
            case MusicBurstState.On:
                Counter += ticks;
                HihatVolume = 1f;
                DrumsVolume = 1f;
                if (Counter >= OnMinTicks && zombieCount < 4 && _hugeTicks == 0)
                {
                    State = MusicBurstState.Finishing;
                    Counter = 0;
                    _finishDrumsAt = NextMark(0) + DrumsFadeTicks;
                }
                break;
            case MusicBurstState.Finishing:
                Counter += ticks;
                HihatVolume = Math.Max(0f, 1f - Counter / (float)FinishTicks);
                if (Counter >= _finishDrumsAt)
                    DrumsVolume = 0f;
                if (Counter >= FinishTicks)
                    State = MusicBurstState.Off;
                break;
        }

        if (State == MusicBurstState.Finishing && trigger)
            BeginStarting();
    }

    private void BeginStarting()
    {
        State = MusicBurstState.Starting;
        Counter = 0;
        HihatVolume = 0f;
        DrumsVolume = 0f;
        _drumsQueuedAt = -1;
        _drumsEnterAt = 0;
        _finishDrumsAt = 0;
    }

    private static int NextMark(int counter) =>
        (int)Math.Ceiling((counter + 1) / (MarkSeconds * 100.0)) * (int)(MarkSeconds * 100.0);
}
