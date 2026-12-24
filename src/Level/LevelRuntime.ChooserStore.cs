using System;
using System.Linq;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

/// <summary>r142 SeedChooserScreen_Store -> StoreScreen closed. Mirror the already-saved
/// profile (wallet + PACKET_UPGRADE tier + new plant unlocks) into this live runtime while
/// the chooser remains open. The same policy is re-evaluated; if an upgrade makes the
/// unlocked pool fit the enlarged capacity, the already-visible chooser is kept open and
/// its target becomes min(effective capacity, pool) rather than collapsing to AutoSeeds.
/// This is the data half of SeedChooserScreen::UpdateAfterPurchase (the UI half repositions
/// bank/grid packages in LevelScene.ApplyChooserUpdateAfterPurchase).</summary>
public sealed partial class LevelRuntime
{
    public bool SyncPersistedProfileAfterChooserStore(UserProfile profile)
    {
        _walletCoins = CoinRules.ClampWallet(profile.Coins);
        _packetUpgrades = Math.Clamp(profile.Purchases, 0, SeedChooserPolicy.MaxPurchasedSlots);
        _coinsEarnedTotal = Math.Max(Math.Max(0L, profile.CoinsEarnedTotal), _walletCoins);
        if (!UsesSeedChooser || _chooserProfileSnapshot == null || Phase != LevelPhase.Chooser)
        {
            GD.Print($"LEVEL chooser STORE sync wallet={_walletCoins} packetUpgrades={_packetUpgrades} (not in chooser)");
            return false;
        }
        // R97: store Back re-reads the persisted profile; rebuild through the same effective-profile
        // gate as initial boot so W5 finished profiles still keep the first-run fallback pool
        // (5-2 34 /5-1 33), AdventureFinished=false, IsFirstTimeAdventure=true and zero auto-picks.
        _chooserProfileSnapshot = BuildEffectiveChooserProfile(new SeedChooserProfile
        {
            Unlocks = profile.Unlocks.ToArray(),
            AdventureFinished = profile.AdventureFinished,
            Purchases = _packetUpgrades,
            Level = profile.Level,
            Coins = _walletCoins,
            DidntPurchasePacketUpgrade = Math.Max(0, profile.DidntPurchasePacketUpgrade),
        })!;
        var evaluated = SeedChooserPolicy.Evaluate(Data, Definition, _chooserProfileSnapshot, _chooserPolicyOverride);
        if (evaluated.ShowChooser)
        {
            _chooserDecision = evaluated;
        }
        else
        {
            _chooserDecision = new SeedChooserDecision
            {
                Policy = evaluated.Policy,
                ShowChooser = true,
                Pool = evaluated.Pool,
                AutoSeeds = Array.Empty<string>(),
                Required = Math.Min(evaluated.EffectiveCapacity, evaluated.Pool.Count),
                AvailableCount = evaluated.AvailableCount,
                EffectiveCapacity = evaluated.EffectiveCapacity,
                BaseCapacity = evaluated.BaseCapacity,
                Purchases = evaluated.Purchases,
                RetailSeedsAvailable = evaluated.RetailSeedsAvailable,
                Reason = evaluated.Reason + " (chooser kept open after store purchase)",
            };
        }
        _autoCardSeedIds = Array.Empty<string>();
        GD.Print($"LEVEL chooser decision refreshed after store purchases={_chooserDecision.Purchases} " +
                 $"cap={_chooserDecision.EffectiveCapacity} show={_chooserDecision.ShowChooser} " +
                 $"required={_chooserDecision.Required} pool={_chooserDecision.Pool.Count} " +
                 $"wallet={_walletCoins} packetUpgrades={_packetUpgrades}");
        return true;
    }
}
