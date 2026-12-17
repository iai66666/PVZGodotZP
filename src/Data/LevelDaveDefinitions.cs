using System.Text.Json.Serialization;

namespace PVZGodotZP.Data;

/// <summary>
/// v3 optional Crazy Dave intro script + original tutorials (r67). Entirely data-driven:
/// the runtime never checks level ids; each level's JSON lists its candidate variants in
/// priority order, and the first matching variant is selected from the live profile snapshot.
/// Absent/null = no Dave and no tutorial whatsoever (1-1 / 1-2 / 2-10 default exemption).
/// </summary>
public sealed class LevelDaveDefinition
{
    /// <summary>Ordered dialogue variants. First whose "when" matches the profile/event wins.</summary>
    public List<DaveScriptVariantDefinition> Variants { get; set; } = new();

    /// <summary>Optional interactive shovel tutorial (1-5 first adventure, generic by data).</summary>
    public DaveShovelTutorialDefinition? ShovelTutorial { get; set; }

    /// <summary>Optional More-Sun Advice tutorial (1-3/1-4/1-6/1-7 first adventure, once per process).</summary>
    public DaveMoreSunDefinition? MoreSun { get; set; }

    /// <summary>Optional seed-slot upsell offers referenced by hooks (1503 / 1553).</summary>
    public List<DaveUpgradeOfferDefinition> UpgradeOffers { get; set; } = new();

    /// <summary>Original cutscene music while mCrazyDaveTime &gt; 0: Crazy Dave main theme.</summary>
    public string MusicTrack { get; set; } = "crazy_dave";

    /// <summary>IsNonScrollingCutscene(): at t==4000 the cutscene jumps to 6000+daveTime;
    /// camera stays on the lawn for the whole intro (1-5, 2-5). Data-driven, not level-id.</summary>
    public bool NonScrollingCutscene { get; set; }

    [JsonIgnore]
    public bool IsEmpty => Variants.Count == 0 && ShovelTutorial == null && MoreSun == null && UpgradeOffers.Count == 0;
}

/// <summary>One dialogue script variant (start key + hooks). Consecutive lines use key+1 lookup.</summary>
public sealed class DaveScriptVariantDefinition
{
    /// <summary>Stable id for logs/tests (not consulted by runtime).</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Optional predicate snapshot. Null/empty = always.</summary>
    public DaveConditionsDefinition? When { get; set; }

    /// <summary>Starting numeric CRAZY_DAVE key (e.g. 2400 =&gt; [CRAZY_DAVE_2400]).</summary>
    public int StartKey { get; set; }

    /// <summary>Actions executed when this variant becomes active (before the first line).</summary>
    public List<string> OnStart { get; set; } = new();

    /// <summary>Message hooks: showBowlingLine / enableGraves / leave / beginTutorial:&lt;id&gt;.</summary>
    public List<DaveHookDefinition> Hooks { get; set; } = new();

    /// <summary>Plants placed before the intro (first-adventure 1-5: 3 Peashooters).</summary>
    public List<DavePreseedPlantDefinition> Preseed { get; set; } = new();
}

/// <summary>Profile/event predicate (all non-null fields must match — logical AND).</summary>
public sealed class DaveConditionsDefinition
{
    /// <summary>true = AdventureFinished == false (first play-through, incl. retry after fail);
    /// false = replay after a finished adventure. null = either.</summary>
    public bool? FirstAdventure { get; set; }

    /// <summary>Purchases == value (card-slot upgrade tier).</summary>
    public int? PurchasesEquals { get; set; }

    /// <summary>Coins &gt;= value (internal coin units; 75 = $750).</summary>
    public int? MinCoins { get; set; }

    /// <summary>DidntPurchasePacketUpgrade &lt;= value (2 declines = no more offers; use 1 for "&lt; 2").</summary>
    public int? MaxDeclines { get; set; }

    /// <summary>Runtime event token consumed by this variant, e.g. "tutorialCompleted:shovel_clear".</summary>
    public string AfterEvent { get; set; } = string.Empty;
}

/// <summary>A hook fired when a dialogue key is entered or advanced from.</summary>
public sealed class DaveHookDefinition
{
    /// <summary>Numeric CRAZY_DAVE message index (e.g. 406, 2406, 1503).</summary>
    public int Key { get; set; }

    /// <summary>"enter" = after this message becomes current; "advance" = when the player tries
    /// to advance from this message (may intercept it, e.g. 2406 starts the shovel tutorial
    /// and leaves instead of showing 2407).</summary>
    public string Trigger { get; set; } = "enter";

    /// <summary>Actions: showBowlingLine / enableGraves / leave / beginTutorial:&lt;id&gt; /
    /// offerUpgrade:&lt;offerId&gt;.</summary>
    public List<string> Actions { get; set; } = new();
}

/// <summary>A plant placed when its variant is selected (column,row like Board::NewPlant).</summary>
public sealed class DavePreseedPlantDefinition
{
    public string SeedId { get; set; } = string.Empty;
    public int Column { get; set; }
    public int Row { get; set; }
}

/// <summary>Optional upsell offer declared by a dialogue hook (1503 / 1553).</summary>
public sealed class DaveUpgradeOfferDefinition
{
    /// <summary>Offer id referenced by the hook action "offerUpgrade:xxx".</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Cost tier index into CoinRules.GetPacketUpgradeCost (0 =&gt; 75 / $750).</summary>
    public int CostTier { get; set; }

    /// <summary>Message shown after YES (after Dave decrements its current message).</summary>
    public int YesKey { get; set; }

    /// <summary>Message shown after NO.</summary>
    public int NoKey { get; set; }
}

/// <summary>Interactive shovel tutorial (original TutorialState 15..18, 1-5 first adventure).</summary>
public sealed class DaveShovelTutorialDefinition
{
    /// <summary>Id used by "beginTutorial:&lt;id&gt;" and the completion event token.</summary>
    public string Id { get; set; } = "shovel_clear";

    public int PickupState { get; set; } = 15;
    public int DigState { get; set; } = 16;
    public int KeepDiggingState { get; set; } = 17;
    public int CompletedState { get; set; } = 18;

    /// <summary>Timeline rewind applied on completion (original mCutscene->mCutsceneTime = 1500).</summary>
    public int RewindTimelineTick { get; set; } = 1500;

    /// <summary>Countdown/seed type cleared by the tutorial: the shovel must remove every plant of this type.</summary>
    public string TargetSeedId { get; set; } = "PEASHOOTER";

    public string PickupAdviceKey { get; set; } = "ADVICE_CLICK_SHOVEL";
    public string DigAdviceKey { get; set; } = "ADVICE_CLICK_PLANT";
    public string KeepDiggingAdviceKey { get; set; } = "ADVICE_KEEP_DIGGING";
}

/// <summary>More-Sun Advice (original TutorialState 9/10/11, 1-3/1-4/1-6/1-7 first adventure).</summary>
public sealed class DaveMoreSunDefinition
{
    public bool Enabled { get; set; } = true;

    /// <summary>Only first adventure (AdventureFinished == false).</summary>
    public bool FirstAdventureOnly { get; set; } = true;

    /// <summary>Trigger when currentWave &gt; this value (original &gt; 4: the 5th wave has spawned).</summary>
    public int MinWaveExclusive { get; set; } = 4;

    /// <summary>0-based seed bank slot of the sunflower card (original mSeedPackets[1]).</summary>
    public int SlotIndex { get; set; } = 1;

    public string SeedId { get; set; } = "SUNFLOWER";

    /// <summary>Trigger while living sunflowers &lt; this value (original &lt; 3).</summary>
    public int TriggerBelowCount { get; set; } = 3;

    /// <summary>Count that completes the tutorial (original &gt;= 3).</summary>
    public int TargetCount { get; set; } = 3;

    /// <summary>mTutorialTimer = 500 (100 Hz ticks) -&gt; show the follow-up advice once.</summary>
    public int TimerTicks { get; set; } = 500;

    public string StartAdviceKey { get; set; } = "ADVICE_PLANT_SUNFLOWER4";
    public string FinishedAdviceKey { get; set; } = "ADVICE_PLANT_SUNFLOWER5";

    /// <summary>Original icons: arrow bobs at slot card origin + (25,80), particle DownArrow tinted (1,0.9,0.4).</summary>
    public string ArrowTexture { get; set; } = "DownArrow.png";
}
