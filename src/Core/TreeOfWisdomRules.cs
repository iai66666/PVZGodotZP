using System;
using System.Collections.Generic;
using System.Globalization;

namespace PVZGodotZP.Core;

// v1.0.8 P4b Tree of Wisdom: pure rules ported 1:1 from the EN 1.0.0.1051 decompile
// (Lawn/Challenge.cpp:5293-5713 TreeOfWisdom*, Lawn/Board.cpp:166-177/1307-1361/
// 4456-4468/4533-4601/4689-4740/6855-7022/9801-9807, Lawn/CursorObject.cpp:115-117,
// Lawn/Widget/StoreScreen.cpp:973-1005). No Godot dependency: every number below is a
// source constant and the state machine runs at the game's fixed 100 Hz tick.

public enum TreeOfWisdomState
{
    Normal = 0,
    WaitingToBabble = 1,
    Babbling = 2,
    GiveWisdom = 3,
    JustGrew = 4,
}

/// <summary>The original Sexy::Rect is integer, inclusive top-left, exclusive right/bottom.</summary>
public readonly record struct TreeOfWisdomRect(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;
    public int Bottom => Y + Height;
    public bool Contains(int x, int y) => x >= X && x < Right && y >= Y && y < Bottom;
    public bool Contains(float x, float y) => x >= X && x < Right && y >= Y && y < Bottom;
}

public readonly record struct TreeOfWisdomPoint(int X, int Y);

/// <summary>Per-cloud reanimation state (Challenge::mCloudsCounter[i] + Reanimation anim fields).</summary>
public sealed class TreeOfWisdomCloudState
{
    public int Counter;
    /// <summary>Original Reanimation::mAnimTime (normalized 0..1 over the cloud's frame span).</summary>
    public float AnimTime;
    /// <summary>Original Reanimation::mAnimRate (frames per second; 0 frozen, 0.2 when drifting).</summary>
    public float AnimRate;
    /// <summary>Original Reanimation::mLoopCount > 0: PLAY_ONCE_AND_HOLD reached its last frame.</summary>
    public bool Looped;
}

public static class TreeOfWisdomRules
{
    /// <summary>UserProfile.ChallengeRecords key; same spelling as the store item id (K08).</summary>
    public const string RecordKey = "TREE_OF_WISDOM";
    public const string TreeFoodItemId = "TREE_FOOD";
    public const string GrowAnimationPrefix = "anim_grow";
    public const string HeightTemplateKey = "TREE_OF_WISDOM";
    public const string HeightPlaceholder = "{HEIGHT}";
    public const int PurchaseCountOffset = 1000;
    public const int CloudCount = 6;
    public const int TreeFoodX = 340;
    public const int TreeFoodY = 300;
    public const int MaxFoodStock = 10;
    // Challenge.cpp TreeOfWisdomDraw / Init constants.
    public const int HeightTextThreshold = 50;
    public const int HeightTextCenterX = 400;
    public const int HeightTextY = 20;
    public const int HoverAlphaShort = 128;
    public const int HoverAlphaTall = 48;
    public const int HoverRootAlpha = 32;
    public const int HoverHeightCutoff = 18;
    public const int BubbleTextOffsetX = 25;
    public const int BubbleTextOffsetY = 6;
    public const int BubbleTextWidth = 233;
    public const int BubbleTextHeight = 144;
    // Animation rates are original frames-per-second PlayReanim arguments.
    public const float InitTreeAnimRate = 18f;
    public const float InitTreeAnimTime = 0.99f;
    public const float GrowAnimRate = 8f;
    public const float CloudBeginAnimRate = 0.2f;
    // State counters (ticks at 100 Hz).
    public const int BabbleTicks = 400;
    public const int GiveWisdomTicks = 1000;
    public const int JustGrewTicks = 120;
    public const int WaitingMin = 700;
    public const int WaitingMax = 1500;
    public const int WaitingAgainMin = 700;
    public const int WaitingAgainMax = 1000;
    public const int SayRepeatTicks = 600;
    public const int RepeatNovelty = 47;
    public const int BounceCurveStart = 55;
    public const int BounceCurveEnd = 20;
    public const int BouncePreviousSizeTicks = 30;
    public const float BounceScaleStart = 1.0f;
    public const float BounceScaleEnd = 1.2f;
    // Toolbar / chrome rects from Board.cpp.
    public const int ShovelBankX = 456;
    public const int ShovelBankWidth = 70;
    public const int ShovelBankHeight = 87; // IMAGE_SEEDBANK->GetHeight()
    public const int FoodButtonX = 30;
    public const int NextGardenHitX = 564;
    public const int NextGardenDrawX = 566;
    public static readonly TreeOfWisdomRect NextGardenButtonRect = new(NextGardenHitX, 0, 70, 87);
    public static readonly TreeOfWisdomRect FoodButtonRect = new(FoodButtonX, 0, 70, 87);
    public static readonly TreeOfWisdomRect StoreButtonRect = new(678, 33, 109, 40);
    public static readonly TreeOfWisdomRect MenuButtonRect = new(628, -10, 163, 46);

    public static int ClampHeight(int height) => Math.Clamp(height, 0, int.MaxValue);

    /// <summary>TreeOfWisdomInit: ClampInt(TreeOfWisdomGetSize(), 1, 50) -> anim_grow1..50.</summary>
    public static int InitAnimationSize(int height) => Math.Clamp(height, 1, 50);

    public static string InitAnimationName(int height) => GrowAnimationPrefix + InitAnimationSize(height).ToString(CultureInfo.InvariantCulture);

    /// <summary>TreeOfWisdomGrow: anim_grow{ClampInt(newSize, 1, 51)} at rate 8.</summary>
    public static int GrowAnimationSize(int heightAfterGrow) => Math.Clamp(heightAfterGrow, 1, 51);

    public static string GrowAnimationName(int heightAfterGrow) => GrowAnimationPrefix + GrowAnimationSize(heightAfterGrow).ToString(CultureInfo.InvariantCulture);

    public static string TalkKey(int talkIndex) => "TREE_OF_WISDOM_" + talkIndex.ToString(CultureInfo.InvariantCulture);

    /// <summary>[TREE_OF_WISDOM_HIEGHT] keeps the original misspelling; replace {HEIGHT} with aCurSize.</summary>
    public static string FormatHeight(string template, int currentSize) =>
        template.Replace(HeightPlaceholder, currentSize.ToString(CultureInfo.InvariantCulture));

    /// <summary>TreeOfWisdomDraw: hover white overlay alpha for the tree/wood group (group 2).</summary>
    public static int HoverTreeAlpha(int height) => height < HoverHeightCutoff ? HoverAlphaShort : HoverAlphaTall;

    /// <summary>TreeOfWisdomDraw: hover white overlay alpha for overlay/leaf/bunch (group 4, the roots).</summary>
    public const int HoverOverlayAlpha = HoverRootAlpha;

    public static bool ShowsHeightText(int currentSize) => currentSize >= HeightTextThreshold;

    /// <summary>TreeOfWisdomDraw aCurSize: while JUST_GREW and counter&gt;30 the height text shows
    /// the previous size (aCurSize--) so the number changes at the end of the bounce.</summary>
    public static int DisplaySize(int height, TreeOfWisdomState state, int stateCounter) =>
        state == TreeOfWisdomState.JustGrew && stateCounter > BouncePreviousSizeTicks ? Math.Max(0, height - 1) : height;

    /// <summary>TodAnimateCurveFloat(55, 20, counter, 1.0, 1.2, CURVE_BOUNCE) for the JUST_GREW
    /// bounce (Challenge.cpp:5376; TodCommon.cpp:275-278, 370-410). Outside (20,55) clamped to 1.0.
    /// float. Caution: at counter==37.5 the peak is 1.2; integer ticks 37/38 give ~1.198.</summary>
    public static float JustGrewScale(int stateCounter)
    {
        var age = (stateCounter - BounceCurveStart) / (float)(BounceCurveEnd - BounceCurveStart);
        if (age <= 0f) return BounceScaleStart;
        if (age >= 1f) return BounceScaleStart; // CURVE_BOUNCE returns positionStart when clamped high
        var warped = 1f - Math.Abs(2f * age - 1f);
        return (BounceScaleEnd - BounceScaleStart) * warped + BounceScaleStart;
    }

    /// <summary>TreeOfWisdomDraw bubble anchor (Challenge.cpp:5346-5361).</summary>
    public static TreeOfWisdomPoint BubblePosition(int height)
    {
        if (height < 7) return new TreeOfWisdomPoint(400, 152);
        if (height < 12) return new TreeOfWisdomPoint(395, 60);
        return new TreeOfWisdomPoint(390, 52);
    }

    /// <summary>Bubble wrapped text rect: Rect(aPosX+25, aPosY+6, 233, 144) (Challenge.cpp:5365).</summary>
    public static TreeOfWisdomRect BubbleTextRect(int height)
    {
        var p = BubblePosition(height);
        return new TreeOfWisdomRect(p.X + BubbleTextOffsetX, p.Y + BubbleTextOffsetY, BubbleTextWidth, BubbleTextHeight);
    }

    /// <summary>TreeOfWisdomHitTest (Challenge.cpp:5674-5695): four inclusive-exclusive integer rects.</summary>
    public static TreeOfWisdomRect HitRect(int treeSize)
    {
        if (treeSize <= 1) return new TreeOfWisdomRect(310, 175, 275, 175);
        if (treeSize < 7) return new TreeOfWisdomRect(290, 255, 205, 195);
        if (treeSize < 12) return new TreeOfWisdomRect(290, 215, 205, 225);
        return new TreeOfWisdomRect(280, 155, 225, 305);
    }

    /// <summary>Raw mPurchases[TREE_FOOD]; stock shown as xN is raw - 1000, clamped to 0 for the label.</summary>
    public static int TreeFoodCharges(int rawPurchase) => Math.Max(0, rawPurchase - PurchaseCountOffset);

    public static bool CanPickTreeFood(int rawPurchase) => rawPurchase > PurchaseCountOffset;

    /// <summary>Board::CanUseGameObject for GAMEMODE_TREE_OF_WISDOM: only TREE_FOOD and NEXT_GARDEN.</summary>
    public static bool CanUseTreeFood => true;

    /// <summary>Random.cpp RandRangeInt: inclusive on both ends using the project's shared MT19937.</summary>
    public static int RandRangeInt(Mt19937 rng, int minInclusive, int maxInclusive)
    {
        ArgumentNullException.ThrowIfNull(rng);
        if (maxInclusive < minInclusive) throw new ArgumentOutOfRangeException(nameof(maxInclusive));
        return minInclusive + rng.NextBelow(maxInclusive - minInclusive + 1);
    }

    // ------------------------------------------------------------------ profile records (K08)

    /// <summary>TreeOfWisdomGetSize: mChallengeRecords[GetCurrentChallengeIndex()] (0 when absent).</summary>
    public static int GetHeight(IReadOnlyDictionary<string, int>? records)
    {
        if (records == null) return 0;
        if (records.TryGetValue(RecordKey, out var value)) return value;
        foreach (var pair in records)
            if (string.Equals(pair.Key, RecordKey, StringComparison.OrdinalIgnoreCase)) return pair.Value;
        return 0;
    }

    /// <summary>StoreScreen.cpp:981-984 purchase side effect: mChallengeRecords[TOW] = 1 (at least 1 for
    /// an existing migrated record). Only affects the canonical key; removes differently cased copies.</summary>
    public static int EnsurePurchasedRecord(IDictionary<string, int>? records)
    {
        if (records == null) return 0;
        var previous = GetHeight(records as IReadOnlyDictionary<string, int> ?? ToReadOnly(records));
        var next = Math.Max(1, previous);
        RemoveCaseVariants(records);
        records[RecordKey] = next;
        return next;
    }

    private static IReadOnlyDictionary<string, int> ToReadOnly(IDictionary<string, int> records)
    {
        var copy = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in records) copy[pair.Key] = pair.Value;
        return copy;
    }

    public static void RemoveCaseVariants(IDictionary<string, int> records)
    {
        var stale = new List<string>();
        foreach (var pair in records)
            if (!string.Equals(pair.Key, RecordKey, StringComparison.Ordinal) &&
                string.Equals(pair.Key, RecordKey, StringComparison.OrdinalIgnoreCase))
                stale.Add(pair.Key);
        foreach (var key in stale) records.Remove(key);
    }
}

/// <summary>
/// Mutable Tree of Wisdom talk/grow state. One instance == one TOW board. 100 Hz Update mirrors
/// Challenge::TreeOfWisdomUpdate exactly: tool completion first, state counter, state switch,
/// then all six clouds (the decompiled source loops 6..1 over a [6] array; the shipped visible
/// screen draws six clouds from TreeOfWisdomInit, so the port advances cloud 5..0 safely).
/// </summary>
public sealed class TreeOfWisdomRuntime
{
    public int Height { get; private set; }
    public TreeOfWisdomState State { get; private set; } = TreeOfWisdomState.Normal;
    public int StateCounter { get; private set; }
    public int TalkIndex { get; private set; }
    /// <summary>GRIDITEM_ZEN_TOOL with GRIDITEM_STATE_ZEN_TOOL_FERTILIZER exists on the board.</summary>
    public bool ToolActive { get; private set; }
    /// <summary>The play-once-and-hold tool reanimation finished (mLoopCount > 0).</summary>
    public TreeOfWisdomCloudState[] Clouds { get; } = new TreeOfWisdomCloudState[TreeOfWisdomRules.CloudCount];
    public int[] CloudFrameCounts { get; set; } = new int[TreeOfWisdomRules.CloudCount];
    // Animation the view should currently show. The scene reads these after Initialize/Grow.
    public string AnimationName { get; private set; } = string.Empty;
    public float AnimationRate { get; private set; }
    public int Revision { get; private set; }

    public TreeOfWisdomRuntime(int height)
    {
        Height = TreeOfWisdomRules.ClampHeight(height);
        for (var i = 0; i < Clouds.Length; i++) Clouds[i] = new TreeOfWisdomCloudState();
    }

    public bool CanFeed => State != TreeOfWisdomState.JustGrew && !ToolActive;

    /// <summary>TreeOfWisdomInit (Challenge.cpp:5391-5439).</summary>
    public void Initialize(Mt19937 rng)
    {
        ArgumentNullException.ThrowIfNull(rng);
        var initSize = TreeOfWisdomRules.InitAnimationSize(Height);
        AnimationName = TreeOfWisdomRules.GrowAnimationPrefix + initSize.ToString(CultureInfo.InvariantCulture);
        AnimationRate = TreeOfWisdomRules.InitTreeAnimRate;
        for (var i = 0; i < Clouds.Length; i++)
        {
            var cloud = Clouds[i];
            var counter = TreeOfWisdomRules.RandRangeInt(rng, -6000, 2000);
            cloud.Counter = counter;
            cloud.Looped = false;
            if (counter < 0)
            {
                cloud.AnimTime = -counter / 6000f;
                cloud.AnimRate = TreeOfWisdomRules.CloudBeginAnimRate;
                cloud.Counter = 0;
            }
            else
            {
                cloud.AnimTime = 0f;
                cloud.AnimRate = 0f;
            }
        }
        State = TreeOfWisdomState.WaitingToBabble;
        StateCounter = TreeOfWisdomRules.RandRangeInt(rng, TreeOfWisdomRules.WaitingMin, TreeOfWisdomRules.WaitingMax);
        TalkIndex = 0;
        ToolActive = false;
        Revision++;
    }

    /// <summary>TreeOfWisdomGrow (Challenge.cpp:5442-5458): record++, anim_grow{clamp(size,1,51)} rate 8.
    /// Caller plays the animation named by AnimationName and the PLANTGROW foley.</summary>
    public void Grow()
    {
        Height = TreeOfWisdomRules.ClampHeight(Height + 1);
        AnimationName = TreeOfWisdomRules.GrowAnimationName(Height);
        AnimationRate = TreeOfWisdomRules.GrowAnimRate;
        if (Height > 1)
        {
            State = TreeOfWisdomState.JustGrew;
            StateCounter = TreeOfWisdomRules.JustGrewTicks;
        }
        else
        {
            State = TreeOfWisdomState.Normal;
        }
        Revision++;
    }

    /// <summary>TreeOfWisdomFertilize (Challenge.cpp:5461-5479) after the purchase debit and the
    /// tool grid item were created by the caller: state NORMAL, cursor cleared. Counter untouched.</summary>
    public void Fertilize()
    {
        ToolActive = true;
        State = TreeOfWisdomState.Normal;
        Revision++;
    }

    /// <summary>TreeOfWisdomToolUpdate: hold tool reanim reached its end -> grow + GridItemDie.</summary>
    public void CompleteToolIfFinished(bool toolAnimationFinished)
    {
        if (!ToolActive || !toolAnimationFinished) return;
        ToolActive = false;
        Grow();
    }

    /// <summary>TreeOfWisdomLeave: every ZEN_TOOL gets a final Grow then GridItemDie.
    /// Returns true when a pending tool grew the tree (the caller persists the record).</summary>
    public bool Leave()
    {
        if (!ToolActive) return false;
        ToolActive = false;
        Grow();
        return true;
    }

    /// <summary>TreeOfWisdomBabble (Challenge.cpp:5482-5505).</summary>
    public void Babble(Mt19937 rng)
    {
        State = TreeOfWisdomState.Babbling;
        StateCounter = TreeOfWisdomRules.BabbleTicks;
        var size = Height;
        var hit = TreeOfWisdomRules.RandRangeInt(rng, 0, 2);
        if (size <= 1) TalkIndex = 600;
        else if (hit == 0 && size >= 5) TalkIndex = 500;
        else if (hit == 1) TalkIndex = TreeOfWisdomRules.RandRangeInt(rng, 101, 110);
        else
        {
            var baseIndex = size < 12 ? 201 : size < 50 ? 301 : 401;
            TalkIndex = rng.NextBelow(4) + baseIndex;
        }
        Revision++;
    }

    /// <summary>TreeOfWisdomGiveWisdom (Challenge.cpp:5508-5534).</summary>
    public void GiveWisdom()
    {
        State = TreeOfWisdomState.GiveWisdom;
        StateCounter = TreeOfWisdomRules.GiveWisdomTicks;
        var size = Height;
        if (size == 100) TalkIndex = 800;
        else if (size == 500) TalkIndex = 900;
        else if (size == 1000) TalkIndex = 1000;
        else if (size > 1000) TalkIndex = 1100;
        else TalkIndex = Math.Clamp(size - 1, 1, 49);
        Revision++;
    }

    /// <summary>TreeOfWisdomSayRepeat (Challenge.cpp:5537-5558). Short-circuit && order preserved:
    /// size&lt;100 draws nothing; size>=100 draws Rand(47), then 500-clause only after the previous
    /// clause failed, etc.</summary>
    public void SayRepeat(Mt19937 rng)
    {
        var size = Height;
        if (size >= 100 && rng.NextBelow(TreeOfWisdomRules.RepeatNovelty) == 0) TalkIndex = 800;
        else if (size >= 500 && rng.NextBelow(TreeOfWisdomRules.RepeatNovelty) == 0) TalkIndex = 900;
        else if (size >= 1000 && rng.NextBelow(TreeOfWisdomRules.RepeatNovelty) == 0) TalkIndex = 1000;
        else TalkIndex = TreeOfWisdomRules.RandRangeInt(rng, 2, Math.Clamp(size, 3, 49));
        StateCounter = TreeOfWisdomRules.SayRepeatTicks;
        Revision++;
    }

    /// <summary>TreeOfWisdomUpdate minus the Reanimation::Update calls (clouds are advanced by the
    /// caller via AdvanceClouds so the view remains the single animation clock).</summary>
    public void Update(Mt19937 rng, bool toolAnimationFinished, bool scenePlaying = true)
    {
        CompleteToolIfFinished(toolAnimationFinished);
        // Challenge::TreeOfWisdomUpdate: the state counter only runs while mApp->mGameScene ==
        // SCENE_PLAYING. During the first-entry CutScene::Update time (including the frozen Dave
        // 3200 dialogue and the leaving/end phase) the counter stays untouched.
        if (scenePlaying && StateCounter > 0) StateCounter--;
        if (StateCounter == 0)
        {
            if (State == TreeOfWisdomState.JustGrew) GiveWisdom();
            else if (State == TreeOfWisdomState.WaitingToBabble) Babble(rng);
            else if (State == TreeOfWisdomState.Babbling || State == TreeOfWisdomState.GiveWisdom)
            {
                if (TalkIndex == 500) SayRepeat(rng);
                else
                {
                    State = TreeOfWisdomState.WaitingToBabble;
                    StateCounter = TreeOfWisdomRules.RandRangeInt(rng, TreeOfWisdomRules.WaitingAgainMin, TreeOfWisdomRules.WaitingAgainMax);
                    Revision++;
                }
            }
        }
    }

    /// <summary>Original cloud timer block (Challenge.cpp:5607-5626), iterating all six clouds in
    /// the source's descending order 5..0 (not the OOB 6..1). Random draw count is one per cloud
    /// whose loop count is positive and whose countdown already reached zero.</summary>
    public void UpdateCloudCounters(Mt19937 rng)
    {
        for (var i = Clouds.Length - 1; i >= 0; i--)
        {
            var cloud = Clouds[i];
            if (cloud.Counter > 0)
            {
                cloud.Counter--;
                if (cloud.Counter == 0)
                {
                    cloud.Looped = false;
                    cloud.AnimTime = 0f;
                    cloud.AnimRate = TreeOfWisdomRules.CloudBeginAnimRate;
                }
            }
            else if (cloud.Looped)
            {
                cloud.Counter = TreeOfWisdomRules.RandRangeInt(rng, 2000, 4000);
            }
        }
    }

    /// <summary>Reanimation::Update for each cloud (PLAY_ONCE_AND_HOLD): one 100 Hz step.
    /// Returns true when a cloud's visible animTime moved (view needs to seek).</summary>
    public bool AdvanceClouds(float dtSeconds)
    {
        var changed = false;
        for (var i = 0; i < Clouds.Length; i++)
        {
            var cloud = Clouds[i];
            if (cloud.AnimRate <= 0f || cloud.Looped) continue;
            var frames = Math.Max(1, CloudFrameCounts[i]);
            cloud.AnimTime += dtSeconds * cloud.AnimRate / frames;
            if (cloud.AnimTime >= 1f)
            {
                cloud.AnimTime = 1f;
                cloud.Looped = true;
            }
            changed = true;
        }
        return changed;
    }

    /// <summary>One full 100 Hz tick in source order: state/tool first, then all six clouds.
    /// (Challenge::TreeOfWisdomUpdate is called from Challenge::Update; the cloud block is inside
    /// the same function, so cloud timers advance even when a state transition happened.)</summary>
    public void Tick(Mt19937 rng, bool toolAnimationFinished, float dtSeconds = 0.01f, bool scenePlaying = true)
    {
        // Board::Update order: EffectSystem::Update (all reanims, incl. clouds) runs BEFORE
        // Challenge::Update, and TreeOfWisdomUpdate calls aReanimCloud->Update() once more.
        // The clouds therefore receive two 100 Hz steps per tick; the tree/tool only one.
        AdvanceClouds(dtSeconds);
        Update(rng, toolAnimationFinished, scenePlaying);
        UpdateCloudCounters(rng);
        AdvanceClouds(dtSeconds);
    }
}
