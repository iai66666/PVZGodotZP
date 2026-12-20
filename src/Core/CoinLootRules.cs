namespace PVZGodotZP.Core;

/// <summary>
/// Board::CanDropLoot gate (PvZ-Portable Lawn/Board.cpp:9234-9237):
///   return !mCutScene->ShouldRunUpsellBoard() &amp;&amp;
///          (!mApp->IsFirstTimeAdventureMode() || mLevel &gt;= 11);
/// IsFirstTimeAdventureMode() is IsAdventureMode() &amp;&amp; !HasFinishedAdventure()
/// (LawnApp.cpp:2456-2458). The per-level data field CoinDropEnabled already encodes the
/// first-play-through portion (false for 1-1..1-10, true from 2-1 on). This helper adds the
/// second original term: once the adventure has been finished (profile.AdventureFinished =
/// mFinishedAdventure &gt; 0), replaying 1-x may drop coins again. The port ships no upsell
/// cutscene and no non-adventure mode on this loot path, so no further terms are needed.
/// </summary>
public static class CoinLootRules
{
    public static bool CanDropLoot(bool coinDropEnabled, bool adventureFinished) =>
        coinDropEnabled || adventureFinished;
}
