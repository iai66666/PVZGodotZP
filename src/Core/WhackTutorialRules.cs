namespace PVZGodotZP.Core;

/// <summary>B03 / 1051 Challenge::WhackAZombieUpdate 4906-4922 and SeedPacket.cpp 674-677,
/// 868-871: Whack's first banked sun starts a 1500-tick BEFORE_PICK_SEED tutorial, then a
/// 400-tick PICK_SEED phase where every bank packet flashes at GetFlashingColor(ticks,75).
/// Clicking any packet in either phase completes it. Board::UpdateTutorial decrements the
/// timer before Challenge::Update runs WhackAZombieUpdate.</summary>
public static class WhackTutorialRules
{
    public const int Off = 0;
    public const int BeforePickSeed = 1;
    public const int PickSeed = 2;
    public const int Completed = 3;
    public const int BeforePickSeedTicks = 1500;
    public const int PickSeedTicks = 400;
    public const int FlashPeriodTicks = 75;

    /// <summary>TodCommon.cpp GetFlashingColor(counter,75).mRed: 255 at counter%75==0, 55 at 37.</summary>
    public static int FlashGray(int counter, int flashTime = FlashPeriodTicks)
    {
        var half = flashTime / 2;
        if (half <= 0)
            return 255;
        var age = ((counter % flashTime) + flashTime) % flashTime;
        return System.Math.Clamp(55 + 200 * System.Math.Abs(half - age) / half, 0, 255);
    }

    /// <summary>One 100 Hz battle tick: timer decrement first, then the source transition checks.
    /// bankedSun is mBoard->mSunMoney, not the spendable (banked + in-flight) sun.</summary>
    public static (int State, int Counter) Step(int state, int counter, int bankedSun)
    {
        if (state is BeforePickSeed or PickSeed && counter > 0)
            counter--;
        if (state == Off && bankedSun > 0)
        {
            state = BeforePickSeed;
            counter = BeforePickSeedTicks;
        }
        if (state == BeforePickSeed && counter == 0)
        {
            state = PickSeed;
            counter = PickSeedTicks;
        }
        if (state == PickSeed && counter == 0)
            state = Completed;
        return (state, counter);
    }

    public static int PacketClicked(int state) =>
        state is BeforePickSeed or PickSeed ? Completed : state;
}
