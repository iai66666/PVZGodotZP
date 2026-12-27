using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

/// <summary>
/// r109 gameplay options ("Big Sun" / "Auto Collect"). Both are read live from the persisted
/// MenuSettings at the single shared spawn/creation points below; no level id or plant id is
/// ever consulted. The option values only change sun values / the collected flag; the original
/// motion, fade, bank flight, scoring, wallet persistence, sound and reanimation stay untouched.
/// </summary>
public sealed partial class LevelRuntime
{
    /// <summary>Normal sun value -> effective value for the current Big Sun option.</summary>
    public static int EffectiveSunValue(int normalValue)
    {
        MenuSettings.EnsureLoaded();
        return MenuSettings.BigSun ? SunValueRules.ApplyBigSun(normalValue) : normalValue;
    }

    /// <summary>
    /// r109 Auto Collect for a newly created sun: immediately enter the original "Collected"
    /// state. UpdateSuns' collected-flight branch then moves it to the bank target, grows/shrinks
    /// it with the existing SunSprite rendering and credits the sun value on arrival. The same
    /// "sun_collected" cue a click plays is requested here. SunHitTest rejects Collected tokens,
    /// so a later click can never collect the same token again.
    /// </summary>
    private SunToken AutoCollectSunIfEnabled(SunToken sun)
    {
        if (!MenuSettings.AutoCollect || sun.Collected || Phase != LevelPhase.Battle)
            return sun;
        sun = sun with { Collected = true, FadeTicks = 0 };
        Audio.PlayCue("sun_collected");
        return sun;
    }

    /// <summary>
    /// r109 Auto Collect for a newly created money coin: reuse BeginCoinCollection exactly as a
    /// click does (Collected=true, bank fade counter, coin_collected/chime cue, Collected flight
    /// and ScoreCoin on arrival). Already-collected tokens are returned unchanged and CoinHitTest
    /// rejects Collected tokens, so no double collection is possible.
    /// </summary>
    private CoinToken AutoCollectCoinIfEnabled(CoinToken coin)
    {
        // Coin::TryAutoCollectAfterLevelAward (Coin.cpp 1024-1045) explicitly excludes
        // COIN_MOTION_FROM_PRESENT. R165 reward FanOutCoins are FROM_PRESENT sub-coins: they
        // must arc out for their age-80 self-collect (Coin.cpp 484-496) rather than vanish on
        // creation just because the user enabled Auto Collect.
        if (!MenuSettings.AutoCollect || coin.Collected || Phase != LevelPhase.Battle || coin.FromPresent)
            return coin;
        return BeginCoinCollection(coin, playCollectSound: true);
    }
}
