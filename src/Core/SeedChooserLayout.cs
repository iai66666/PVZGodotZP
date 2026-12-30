using System;
using System.Collections.Generic;

namespace PVZGodotZP.Core;

/// <summary>
/// Original SeedChooserScreen layout / animation math (local 1.0.0.1051, ctor 0x483380,
/// Draw 0x484690; cross-checked against PvZ-Portable SeedChooserScreen.cpp / CutScene.cpp).
/// Pure data so the Godot UI and the Core unit tests share one definition of the 8-column
/// seed grid, the seed bank slot positions, the 250 ms slide/flight timings and the
/// double-smoothstep EASE_IN_OUT curve. Nothing in here depends on a level id.
/// </summary>
public static class SeedChooserLayout
{
    // IMAGE_SEEDCHOOSER_BACKGROUND 465x513 is drawn at widget-local (0, 87).
    public const int PanelTop = 87;
    public const int PanelWidth = 465;
    public const int PanelHeight = 513;
    // SEED_CHOOSER_OFFSET_Y = 516: the whole chooser widget slides from 516 to 0.
    public const int SlideOffsetY = 516;
    // TimeSeedChoserSlideOn/Off: 4000..4250 / 4500..4750 (250 ms). Seed flights in
    // SeedChooserScreen::ClickedSeedInChooser/Bank use 25 updates; shifted bank seeds 15.
    public const int SlideTicks = 25;
    public const int FlightTicks = 25;
    public const int BankShiftTicks = 15;
    // r123 "重选上次卡牌" (reselect last cards): 1.0.0.1051 / PvZ-Portable have no such
    // button. Every re-picked card still uses the exact original ClickedSeedInChooser
    // flight (FlightTicks=25, double-smoothstep EASE_IN_OUT, SOUND_TAP). 10 ticks (100 ms)
    // between launches gives overlapping flights like a quick manual multi-pick while
    // staying readable: 6 cards finish in 5*10+25=75 ticks, 10 cards in 9*10+25=115 ticks.
    public const int ReselectStaggerTicks = 10;
    public const int GridColumns = 8;
    public const int GridStepX = 53;
    public const int GridOriginX = 22;
    public const int GridRows5StepY = 73;
    public const int GridRows5OriginY = 128;
    public const int GridRows6StepY = 70;
    public const int GridRows6OriginY = 123;
    public const int GridSlotCount5Rows = 40;
    public const int GridSlotCount6Rows = 48;
    public const int SeedTypeCount = 49;
    public const int ImitaterSeedIndex = 48;
    public const int SeedPacketWidth = 50;
    public const int SeedPacketHeight = 70;
    // DrawSeedPacket(g, x, y, seed, ..., 0, 55, true, false) leaves a grayness-55 ghost
    // in the original grid cell once a seed has left the chooser tray.
    public const int GhostGrayness = 55;
    public const int FullGrayness = 255;

    // CutScene::StartLevelIntro / AnimateBoard (PvZ-Portable CutScene.cpp L666,1159-1174):
    // the bank sits at x=0 while seeds are chosen. After Let's Rock, once the chooser has
    // slid off (4500..4750), mSeedBank->Move animates 0 -> 10 over TimeSeedBankRightStart..End
    // (local/source 4750..6000 = 125 ticks, CURVE_EASE_OUT) and mCutSceneDarken animates
    // 255 -> 128 over the same window. r40 drew chooser x=0 and battle HUD x=10 with no
    // transition, so every slot jumped 10 px at handoff. These constants play that native move.
    public const int SeedBankOffsetX = 0;
    public const int SeedBankOffsetXEnd = 10;
    // Fallback relative timing for chooser fixtures without an intro camera: 4750/6000 minus
    // the 4250 checkpoint = 50/175 ticks after confirmation (same absolute window).
    public const int BankSlideDelayTicks = 50;
    public const int BankSlideTicks = 125;
    public const int BankCutSceneDarkenStart = 255;
    public const int BankCutSceneDarkenEnd = 128;
    // CutScene.cpp timing constants (ms, TimelineTick advances 10 per 100 Hz Step).
    // These are generic cutscene states, never level ids: slide-on 4000..4250, freeze at
    // 4250 while choosing, slide-off 4500..4750, bank right-shift 4750..6000 + darken, and
    // camera pan-left 4500..6000 evaluated by the intro camera track.
    public const int ChooserSlideOnCutsceneStartTick = 4000;
    public const int ChooserSlideOnCutsceneEndTick = 4250;
    public const int ChooserSlideOffCutsceneStartTick = 4500;
    public const int ChooserSlideOffCutsceneEndTick = 4750;
    public const int BankRightCutsceneStartTick = 4750;
    public const int BankRightCutsceneEndTick = 6000;

    // ToolTipWidget::CalculateSize (local FUN_0051a710; PvZ-Portable ToolTipWidget.cpp):
    // the wrap threshold depends only on title/warning width (NOT the unwrapped body), with
    // a 100 px floor; after wrapping, the box is the widest title/line + 10 px padding.
    // Height = (title ? titleAscent+8 : 6) + (warning ? bodyAscent+2 : 0) + lineCount*bodyAscent
    //          + lineCount*2 - 2.  Callers pass the measured MenuFont.Base (ascent) of
    // FONT_TINYBOLD=Pix118Bold (9) and FONT_PICO129 (10 EN / cn12); e.g. Split Pea 2 lines
    // => 9+8+2*10+4-2=39 px, matching reference en_18_seed_chooser.png.

    // Board::UpdateToolTip SCENE_LEVEL_INTRO preview-zombie tooltip uses
    // Zombie::GetZombieRect(): default (mPosX+36, mPosY, 42x115), with GetDrawPos mBodyY=-mAltitude
    // (Zombie.cpp:204/8305-8322). BUNGEE overrides mZombieRect = Rect(-20,22,110,94)
    // (Zombie.cpp:338) and PHASE_BUNGEE_CUTSCENE runs the sin curve 0..80 every chooser
    // 100Hz tick (Zombie.cpp:1389-1396), so its rect is x=actorX-20, y=actorY-altitude+22, 110x94.
    // SpawnPreviewActors passes raw slot.X/Y as Actor.State.X/Y; State==mPos here (no overlay +15,-8).
    public const float PreviewZombieHitOffsetX = 36f;
    public const float PreviewZombieHitOffsetY = 0f;
    public const float PreviewZombieHitWidth = 42f;
    public const float PreviewZombieHitHeight = 115f;
    public const int PreviewZombieBungeeLegacyIndex = 20;
    public const float PreviewZombieBungeeHitOffsetX = -20f;
    public const float PreviewZombieBungeeHitOffsetY = 22f;
    public const float PreviewZombieBungeeHitWidth = 110f;
    public const float PreviewZombieBungeeHitHeight = 94f;
    public const float PreviewZombieTooltipMaxLeft = PanelWidth;

    // Widget-local rects (ctor 0x483380). The chooser widget is offset by CurrentOffsetY.
    public static readonly ChooserRect StartButton = new(154, 545, 156, 42);
    public static readonly ChooserRect MenuButton = new(681, -10, 117, 46);
    // r123 user-requested bottom bar (reference screenshot 706x104): Almanac moves from its
    // retail right slot (560,572) to the left of Let's Rock; the new “重选上次卡牌” button
    // mirrors it on the right. Both are vertically centered on Start (y=553..579) and 21 px
    // from its edge: 22..133 | 154..310 | 331..442 — symmetric around x=232 (Start center).
    // StoreButton keeps its retail local rect (680,572,111x26). On 4:3 this is screen x=680;
    // on 16:9 the chooser StoreButton (only) is right-screen-anchored at screen width-111-9
    // =946.67@1066.67 (content-local 680+O), so the 9px retail right margin is retained.
    public static readonly ChooserRect AlmanacButton = new(22, 553, 111, 26);
    public static readonly ChooserRect ReselectLastButton = new(331, 553, 111, 26);
    public static readonly ChooserRect StoreButton = new(680, 572, 111, 26);
    // IMAGE_IMITATERSEED is 50x70 at (464, 515); IMAGE_SEEDCHOOSER_IMITATERADDON 66x93 at (459, 503).
    public static readonly ChooserRect ImitaterButton = new(464, 515, 50, 70);
    public static readonly ChooserRect ImitaterAddOnRect = new(459, 503, 66, 93);
    // ViewLawn / Random are source widgets kept for parity documentation only (not drawn).
    public static readonly ChooserRect ViewLawnButton = new(22, 561, 111, 26);

    // 1051 SeedChooserScreen::Has7Rows 255-262: finished adventure OR the GATLINGPEA purchase OR
    // any purchased TWINSUNFLOWER(41), GLOOMSHROOM(42), CATTAIL(43), WINTERMELON(44),
    // GOLDMAGNET(45).  SPIKEROCK(46), COBCANNON(47) and IMITATER(48) never trigger 6 rows by
    // themselves.  The port keeps premium-plant ownership in profile.Unlocks (Store purchase
    // adds the SeedType id), so the predicate is profile-based, not derived from the chooser pool.
    private static readonly string[] SevenRowPremiumSeeds =
    {
        "GATLING_PEA", "TWIN_SUNFLOWER", "GLOOM_SHROOM", "CATTAIL", "WINTER_MELON", "GOLD_MAGNET",
    };

    /// <summary>Has7Rows() 1051 255-262 from the live profile: AdventureFinished / Unlocks.</summary>
    public static bool Has7Rows(bool adventureFinished, IEnumerable<string>? unlockedSeedIds)
    {
        if (adventureFinished) return true;
        if (unlockedSeedIds == null) return false;
        foreach (var id in unlockedSeedIds)
        {
            if (string.IsNullOrWhiteSpace(id)) continue;
            foreach (var premium in SevenRowPremiumSeeds)
            {
                if (string.Equals(id.Trim(), premium, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
        }
        return false;
    }

    public static int GridSlotCount(bool has7Rows) => has7Rows ? GridSlotCount6Rows : GridSlotCount5Rows;

    /// <summary>
    /// r97 (user-requested deviation): Let's Rock needs any non-empty subset of the
    /// chooser capacity; a full bank is no longer required. An empty bank stays disabled
    /// (and LevelRuntime treats an empty ChooserSelected as the auto-card path). Generic
    /// counts only: no seed type, level id or policy branch is consulted.
    /// </summary>
    public static bool CanStartChooser(int seedsInBank, int chooserCapacity) =>
        chooserCapacity > 0 && seedsInBank > 0;

    /// <summary>GetSeedPositionInChooser for grid seed types (0..47).</summary>
    public static (int X, int Y) GridPosition(int seedIndex, bool has7Rows)
    {
        var row = seedIndex / GridColumns;
        var column = seedIndex % GridColumns;
        var x = column * GridStepX + GridOriginX;
        var y = has7Rows ? row * GridRows6StepY + GridRows6OriginY : row * GridRows5StepY + GridRows5OriginY;
        return (x, y);
    }

    /// <summary>GetSeedPositionInChooser for every seed type, including the hidden Imitater button.</summary>
    public static (int X, int Y) ChooserPosition(int seedIndex, bool has7Rows)
    {
        if (seedIndex == ImitaterSeedIndex)
            return (ImitaterButton.X, ImitaterButton.Y);
        return GridPosition(seedIndex, has7Rows);
    }

    /// <summary>GetSeedPositionInChooser's widget-local packet rect.</summary>
    public static ChooserRect ChooserRectFor(int seedIndex, bool has7Rows)
    {
        var (x, y) = ChooserPosition(seedIndex, has7Rows);
        return new ChooserRect(x, y, SeedPacketWidth, SeedPacketHeight);
    }

    /// <summary>Board::GetSeedPacketPositionX for a non-conveyor seed bank.</summary>
    public static int BankPacketX(int index, int count)
    {
        if (count <= 7) return index * 59 + 85;
        if (count == 8) return index * 54 + 81;
        if (count == 9) return index * 52 + 80;
        return index * 51 + 79;
    }

    /// <summary>Board::GetSeedBankExtraWidth (tiled copy of the bank's right side).</summary>
    public static int BankExtraWidth(int count) => count <= 6 ? 0 : count == 7 ? 60 : count == 8 ? 76 : count == 9 ? 112 : 153;

    /// <summary>Chooser bank packet: mSeedBank->mX(0) + GetSeedPacketPositionX, y=8 (chooser/widget space).</summary>
    public static (int X, int Y) BankPosition(int index, int count) => (BankPacketX(index, count), 8);

    public static ChooserRect BankRectFor(int index, int count)
    {
        var (x, y) = BankPosition(index, count);
        return new ChooserRect(x, y, SeedPacketWidth, SeedPacketHeight);
    }

    /// <summary>PvzpCurveInvQuad(t) = 2t - t^2 = 1 - (1-t)^2, the CURVE_EASE_OUT curve.</summary>
    public static float EaseOut(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return 2f * t - t * t;
    }

    /// <summary>PvzpAnimateCurveFloat(..., CURVE_EASE_OUT).</summary>
    public static float AnimateCurveEaseOut(float start, float end, float age, float from, float to)
    {
        if (age <= start) return from;
        if (age >= end) return to;
        return from + (to - from) * EaseOut((age - start) / (end - start));
    }

    /// <summary>Runtime ticks since ConfirmChooser -> bank X offset 0..10 (4750..6000 ms).</summary>
    public static float BankOffsetXForExit(float elapsedTicks) =>
        AnimateCurveEaseOut(BankSlideDelayTicks, BankSlideDelayTicks + BankSlideTicks, elapsedTicks,
            SeedBankOffsetX, SeedBankOffsetXEnd);

    /// <summary>Runtime ticks since ConfirmChooser -> mCutSceneDarken 255..128 (CURVE_EASE_OUT, same window).</summary>
    public static int BankDarkenForExit(float elapsedTicks) =>
        RoundToInt(AnimateCurveEaseOut(BankSlideDelayTicks, BankSlideDelayTicks + BankSlideTicks, elapsedTicks,
            BankCutSceneDarkenStart, BankCutSceneDarkenEnd));

    /// <summary>CutScene tick (ms) -> mSeedBank->Move X: 0 until 4750, CURVE_EASE_OUT to 10 at 6000.</summary>
    public static float BankOffsetXAtCutsceneTick(int timelineTick) =>
        AnimateCurveEaseOut(BankRightCutsceneStartTick, BankRightCutsceneEndTick, timelineTick,
            SeedBankOffsetX, SeedBankOffsetXEnd);

    /// <summary>CutScene tick (ms) -> mCutSceneDarken: 255 until 4750, CURVE_EASE_OUT to 128 at 6000.</summary>
    public static int BankDarkenAtCutsceneTick(int timelineTick) =>
        RoundToInt(AnimateCurveEaseOut(BankRightCutsceneStartTick, BankRightCutsceneEndTick, timelineTick,
            BankCutSceneDarkenStart, BankCutSceneDarkenEnd));

    /// <summary>ToolTipWidget::CalculateSize wrap threshold: max(title, warning) - 30, min 100.</summary>
    public static float TooltipWrapWidth(float titleWidth, float warningWidth = 0f) =>
        MathF.Max(MathF.Max(titleWidth, warningWidth) - TooltipWrapInset, TooltipMinWrapWidth);

    /// <summary>ToolTipWidget::mWidth = widest title/warning/wrapped line + 10.</summary>
    public static float TooltipBoxWidth(float titleWidth, IReadOnlyList<float> lineWidths, float warningWidth = 0f)
    {
        var widest = MathF.Max(titleWidth, warningWidth);
        if (lineWidths != null)
        {
            foreach (var lineWidth in lineWidths)
                widest = MathF.Max(widest, lineWidth);
        }
        return widest + TooltipPaddingX;
    }

    public const float TooltipWrapInset = 30f;
    public const float TooltipMinWrapWidth = 100f;
    public const float TooltipPaddingX = 10f;
    public const float TooltipLineSpacing = 2f;

    /// <summary>ToolTipWidget::mHeight using the actual measured font ascents (MenuFont.Base).</summary>
    public static float TooltipBoxHeight(float titleAscent, float bodyAscent, bool hasTitle, int lineCount,
        bool hasWarning = false)
    {
        var height = hasTitle ? titleAscent + 8f : 6f;
        // R94 MECH-01 ToolTipWidget::CalculateSize 142-145: the warning reservation uses
        // FONT_TINYBOLD->GetAscent()+2 (the title ascent), not the PICO129 body/warning draw ascent.
        if (hasWarning) height += titleAscent + TooltipLineSpacing;
        height += lineCount * bodyAscent + lineCount * TooltipLineSpacing - TooltipLineSpacing;
        return height;
    }

    /// <summary>
    /// ToolTipWidget::GetLines (local FUN_0051a530): accumulate FONT_PICO129 CharWidth; a
    /// space breaks AFTER the line has reached the wrap width (the overflowing word stays),
    /// '\n' forces a line, consecutive spaces after a break are skipped. CJK auto-break chars
    /// break before themselves at the same threshold. Returns unwrapped trimmed lines in order.
    /// </summary>
    public static List<string> WrapTooltipLines(string text, float wrapWidth, Func<char, float> charWidth)
    {
        var lines = new List<string>();
        if (string.IsNullOrEmpty(text)) return lines;
        var lineStart = 0;
        var lineWidth = 0f;
        var previous = '\0';
        var cur = 0;
        while (cur < text.Length)
        {
            var charStart = cur;
            var ch = text[cur++];
            if (ch == '\r') continue;
            if (ch == '\n')
            {
                lines.Add(text[lineStart..charStart]);
                lineWidth = 0f;
                lineStart = cur;
                previous = '\0';
                continue;
            }
            lineWidth += charWidth(ch);
            if (ch == ' ')
            {
                if (lineWidth >= wrapWidth)
                {
                    lines.Add(text[lineStart..charStart]);
                    while (cur < text.Length && text[cur] == ' ') cur++;
                    lineStart = cur;
                    lineWidth = 0f;
                    previous = '\0';
                    continue;
                }
            }
            else if (IsTooltipAutoBreakChar(ch) && !IsTooltipClosingPunctuation(ch) &&
                     charStart > lineStart && !IsTooltipOpeningPunctuation(previous))
            {
                if (lineWidth >= wrapWidth)
                {
                    lines.Add(text[lineStart..charStart]);
                    cur = charStart;
                    lineStart = cur;
                    lineWidth = 0f;
                    previous = '\0';
                    continue;
                }
            }
            previous = ch;
        }
        if (lineStart < text.Length)
            lines.Add(text[lineStart..]);
        return lines;
    }

    private static bool IsTooltipAutoBreakChar(char ch) => ch >= 0x2E80;

    /// <summary>
    /// r97: CN V2 ToolTipWidget::GetLines (local 0x51a530) is the narrow-string build, not
    /// PvZ-Portable's UTF-8 version. It only ever breaks before an ASCII space or a '\n':
    /// there is no per-CJK-character break. The width accumulated so far is compared with
    /// the threshold before adding the space. A break drops that space (or the newline) and
    /// any spaces following it. That is why CN V2 leaves e.g. CHERRY_BOMB_TOOLTIP
    /// ("炸掉一定区域内的所有僵尸", no spaces) on one line, while descriptions containing
    /// ", " wrap at that comma-space once the preceding text reached the threshold.
    /// Widths are the already-measured CN bitmap-font advances (cn12 xadvance); EN keeps
    /// WrapTooltipLines above and its captured Pix118Bold / Pico129 results are untouched.
    /// </summary>
    public static List<string> WrapTooltipLinesCnv2(string text, float wrapWidth, Func<char, float> charWidth)
    {
        var lines = new List<string>();
        if (string.IsNullOrEmpty(text)) return lines;
        var lineStart = 0;
        var width = 0f;
        var cur = 0;
        while (cur < text.Length)
        {
            var ch = text[cur];
            if (ch == '\n')
            {
                lines.Add(text[lineStart..cur]);
                cur++;
                while (cur < text.Length && text[cur] == ' ') cur++;
                lineStart = cur;
                width = 0f;
                continue;
            }
            if (ch == ' ' && width >= wrapWidth)
            {
                lines.Add(text[lineStart..cur]);
                cur++;
                while (cur < text.Length && text[cur] == ' ') cur++;
                lineStart = cur;
                width = 0f;
                continue;
            }
            if (ch != '\r')
                width += charWidth(ch);
            cur++;
        }
        if (lineStart < text.Length)
            lines.Add(text[lineStart..]);
        return lines;
    }

    private static bool IsTooltipClosingPunctuation(char ch) =>
        "，。、；：？！）》」』】〕〉…".IndexOf(ch) >= 0 || ch is ')' or ']' or '}' or ',' or '.' or ';' or ':' or '!' or '?';

    private static bool IsTooltipOpeningPunctuation(char ch) =>
        "（《「『【〔〈".IndexOf(ch) >= 0 || ch is '(' or '[' or '{';

    /// <summary>Screen-space hit rect of a preview zombie: Zombie::GetZombieRect default
    /// (mPos+36, mPosY-altitude, 42x115) or the BUNGEE override (-20,+22-altitude,110x94).</summary>
    public static (float X, float Y, float Width, float Height) PreviewZombieScreenRect(
        float actorX, float actorY, float cameraX, bool isBungee = false, float altitude = 0f)
    {
        var offsetX = isBungee ? PreviewZombieBungeeHitOffsetX : PreviewZombieHitOffsetX;
        var offsetY = isBungee ? PreviewZombieBungeeHitOffsetY : PreviewZombieHitOffsetY;
        var width = isBungee ? PreviewZombieBungeeHitWidth : PreviewZombieHitWidth;
        var height = isBungee ? PreviewZombieBungeeHitHeight : PreviewZombieHitHeight;
        return (actorX + offsetX - cameraX, actorY - altitude + offsetY, width, height);
    }

    /// <summary>Board::UpdateToolTip 3270-3276 anchor: centre.x = rect.x+rect.width/2+5;
    /// y = rect.bottom-10, EXCEPT BUNGEE overrides y to zombie.mY (== actorY, not rect top).
    /// ToolTipWidget::Draw then centres horizontally (left=center.x-width/2) and uses y directly.
    /// Returned CenterX/TopY are pre-clamp screen coordinates.</summary>
    public static (float CenterX, float TopY) PreviewZombieTooltipAnchor(
        float actorX, float actorY, float cameraX, bool isBungee = false, float altitude = 0f)
    {
        var rect = PreviewZombieScreenRect(actorX, actorY, cameraX, isBungee, altitude);
        return (rect.X + rect.Width * 0.5f + 5f,
            isBungee ? actorY : rect.Y + rect.Height - 10f);
    }

    /// <summary>Board.cpp:3043-3064 ZombieHitTest: among all hit zombies choose the greatest
    /// mY (strictly greater replaces; ties preserve the earlier/spawn-order candidate).</summary>
    public static bool PreviewZombieHitIsBetter(float candidateActorY, float bestActorY, bool hasBest) =>
        !hasBest || candidateActorY > bestActorY;

    /// <summary>PvzpCurveS(PvzpCurveS(t)): CURVE_EASE_IN_OUT used by seed flight and chooser slide.</summary>
    public static float EaseInOut(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        var s = t * t * (3f - 2f * t);
        return s * s * (3f - 2f * s);
    }

    /// <summary>PvzpAnimateCurveFloat(start, end, age, from, to, CURVE_EASE_IN_OUT).</summary>
    public static float AnimateCurve(float start, float end, float age, float from, float to)
    {
        if (age <= start) return from;
        if (age >= end) return to;
        return from + (to - from) * EaseInOut((age - start) / (end - start));
    }

    /// <summary>FloatRoundToInt: C cast after +/-0.5, i.e. round half away from zero.</summary>
    public static int RoundToInt(float value) => (int)(value > 0f ? value + 0.5f : value - 0.5f);

    /// <summary>PvzpAnimateCurve integer variant used for mChosenSeed.mX/mY (rounded each tick).</summary>
    public static int AnimateCurveInt(int start, int end, int age, int from, int to) =>
        RoundToInt(AnimateCurve(start, end, age, from, to));
}

/// <summary>Integer pixel rect used by SeedChooserLayout (Godot independent).</summary>
public readonly record struct ChooserRect(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;
    public int Bottom => Y + Height;
    public (float X, float Y) Center => (X + Width * 0.5f, Y + Height * 0.5f);
    public bool Contains(float x, float y) => x >= X && x < Right && y >= Y && y < Bottom;
    public bool Intersects(ChooserRect other) => X < other.Right && other.X < Right && Y < other.Bottom && other.Y < Bottom;
}
