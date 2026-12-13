namespace PVZGodotZP.Presentation.Battle;

/// <summary>
/// Evidence-driven 100 Hz game-over cutscene timing.
/// CutScene::UpdateZombiesWon @ 0x43C410; constants @ 0x64FE50.
/// chomp 5100/5600, scream 6000, shake 7000/8000, GameOver+losemusic 11000.
/// Adventure GameOverDialog text is empty; the cutscene line is kept here.
/// </summary>
public sealed class GameOverCutscene
{
    public const string Message = "ZOMBIE ATE YOUR BRAINS!";
    public const int Chomp1Tick = 5100;
    public const int Chomp2Tick = 5600;
    public const int ScreamTick = 6000;
    public const int ShakeStartTick = 7000;
    public const int ShakeEndTick = 8000;
    public const int GameOverTick = 11000;

    public bool Active { get; private set; }
    public bool Finished { get; private set; }
    public int Ticks { get; private set; }

    public void Start()
    {
        Active = true;
        Finished = false;
        Ticks = 0;
    }

    public void Finish()
    {
        Ticks = GameOverTick;
        Active = false;
        Finished = true;
    }

    public bool ShakeActive =>
        Active && Ticks >= ShakeStartTick && Ticks < ShakeEndTick;

    /// <summary>Advance; bit 1=chomp1, 2=chomp2, 4=scream, 8=finished.</summary>
    public int Advance(int ticks)
    {
        if (!Active || ticks <= 0)
            return 0;
        var before = Ticks;
        Ticks += ticks;
        var flags = 0;
        if (before < Chomp1Tick && Ticks >= Chomp1Tick)
            flags |= 1;
        if (before < Chomp2Tick && Ticks >= Chomp2Tick)
            flags |= 2;
        if (before < ScreamTick && Ticks >= ScreamTick)
            flags |= 4;
        if (Ticks >= GameOverTick)
        {
            Active = false;
            Finished = true;
            flags |= 8;
        }
        return flags;
    }
}
