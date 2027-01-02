using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Core.ZenGarden;
using PVZGodotZP.Data;
using PVZGodotZP.Simulation;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

/// <summary>One ScaryPot grid item (original GRIDITEM_SCARY_POT). Column/Row are the 9x5 pot grid;
/// State 0..2 indexes Scary_Pot.png and chooses the shatter particle (QUESTION/LEAF/ZOMBIE).</summary>
public sealed class ScaryPotRuntime
{
    public int Id;
    public int Column;
    public int Row;
    public bool IsSeed;
    public int SeedIndex = -1;
    public string SeedId = string.Empty;
    public int ZombieTypeIndex = -1;
    public string ZombieId = string.Empty;
    public ScaryPotState State = ScaryPotState.Question;
    /// <summary>R165 SCARYPOT_SUN (ENDLESS only): opens into SunCount 25-sun coins.</summary>
    public bool IsSun;
    public int SunCount;
    /// <summary>R165 GridItem::mTransparentCounter (0..50): Plantern reveal inside the 3x3 block.</summary>
    public int TransparentCounter;
    public bool IsAlive = true;
}

/// <summary>COIN_USABLE_SEED_PACKET (Coin.cpp 195-200, 330-335, 594-605, 1249-1260, 1374-1384,
/// 1438-1444, 1498-1518). Top-left coordinates mPosX/mPosY; 50x70 card. Falling uses the
/// COIN_MOTION_FROM_PLANT constants; when clickable it becomes the cursor usable seed.</summary>
public sealed class UsableSeedPacketState
{
    public int Id;
    public int SeedIndex = -1;
    public string SeedId = string.Empty;
    public float X;
    public float Y;
    public float VelocityX;
    public float VelocityY;
    public float GroundY;
    public int Age;
    public int DisappearCounter;
    public int TimesDropped;
    public float Scale = VasebreakerRules.UsableSeedStartScale;
    public bool HitGround;
    /// <summary>v1.0.21 Raining Seeds: COIN_MOTION_FROM_SKY_SLOW (constant 0.33, no gravity,
    /// no wall bounce, initial scale 1) instead of the Vasebreaker FROM_PLANT arc.</summary>
    public bool FromSky;
    /// <summary>v1.0.21 SLOT_MACHINE: COIN_MOTION_COIN (gravity 0.15, scale 1.0, coin ground
    /// clamp/offset) instead of the Vasebreaker FROM_PLANT arc.</summary>
    public bool CoinMotion;
    public bool Collected;
    public int FadeTicks;
    public bool IsAlive = true;
}

/// <summary>
/// r141 4-5 Vasebreaker / Scary Potter runtime. Every rule is selected by the JSON
/// minigameMode=scary_potter + scaryPotter block (no level id is consulted).
///
/// Source anchors: Challenge::ScaryPotterPopulate 3535-3596 / ChangePotType 3505-3533 /
/// MalletPot 3803-3814 / Update 3781-3801 / Start 3758-3764 / OpenPot 3874-3925 /
/// JackExplode 3927-3941 / PuzzleNextStageClear 3943-4000; Board::UpdateLevelEndSequence
/// 1705-1755; Board::FadeOutLevel 1836-1888; Challenge::AdvanceCrazyDaveDialog 992-1010;
/// Challenge::Update 1925-1935 (seed bank slide only with sun &gt; 0); Zombie::Initialize
/// 512-515 (Jack phaseCounter=10).
/// </summary>
public sealed partial class LevelRuntime
{
    /// <summary>v1.2.7 v1127-mobile-save: raised after a Scary Potter ENDLESS round transition has
    /// fully built the next round (PuzzleNextStageClear + ScaryPotterPopulate done, stage++,
    /// counter=0, new pots laid out). LevelScene saves the resume slot (no RNG/gameplay change).</summary>
    public event Action? ScaryPotterEndlessRoundStarted;
    public const int ScaryPotterStageClearTicks = 500;      // FadeOutLevel non-final counter
    public const int ScaryPotterDaveTalkAtCounter = 300;     // UpdateLevelEndSequence
    public const int ScaryPotterAfterDaveCounter = 100;      // set right after PuzzleNextStageClear
    public const int ScaryPotterDaveFirstStageKey = 2700;    // stage 0
    public const int ScaryPotterDaveNextStageKey = 2800;     // stages 1..2 (only one more transition)
    public const int ScaryPotterDavePopulateFirstKey = 2702; // AdvanceCrazyDaveDialog
    public const int ScaryPotterDavePopulateNextKey = 2801;

    private readonly List<ScaryPotRuntime> _scaryPots = new();
    private readonly List<UsableSeedPacketState> _usableSeedPackets = new();
    private readonly List<ParticleEffectState> _scaryPotterShatterParticles = new();
    private readonly List<ScaryPotterRakeState> _scaryPotterRakes = new();
    private int _scaryPotterStage;
    private int _nextScaryPotId = 1;
    private int _nextUsableSeedPacketId = 1;
    private int _scaryPotterNextStageCounter;
    private int _scaryPotterMalletState; // 0 NORMAL, 1 MALLETING
    private int _scaryPotterMalletGridX;
    private int _scaryPotterMalletGridY;
    private int _scaryPotterMalletAge = -1;
    private int _scaryPotterMalletDelayTicks;
    private bool _scaryPotterBattleDaveActive;
    private int _scaryPotterUsableInHandId = -1;
    private float _scaryPotterSeedBankY = -87f;
    private int _scaryPotterSpawnedZombies;
    private int _scaryPotterShatterSpawnCount;
    private int _scaryPotterOpenCount;
    private int _scaryPotterLeafCount;
    private int _scaryPotterRakeCharges;
    private int _scaryPotterRakeChargesAtStart;
    private int _scaryPotterLastAwardColumn;
    private int _scaryPotterLastAwardRow;
    private bool _scaryPotterStageClearFaded;
    // R165 Puzzle-page Vasebreaker: cleared stage count, endless award-coin gate, last cleared cell.
    private int _scaryPotterClearedStages;
    private bool _scaryPotterEndlessPhaseDone;
    private bool _scaryPotterEndlessAwardPending;
    private int _scaryPotterEndlessAwardCoinId = -1;
    private int _scaryPotterClearedColumn;
    private int _scaryPotterClearedRow;
    // R165 SP1 first-time Crazy Dave opening (original CutScene mCrazyDaveDialogStart=3000).
    private bool _vasebreakerPreviouslyBeatenAtStart;
    private bool _vasebreakerIntroDaveActive;
    // R165 SP1..9 replay: original SpawnLevelAward drops COIN_AWARD_MONEY_BAG, not a trophy.
    private bool _vasebreakerReplayAwardPending;
    private int _vasebreakerReplayAwardCoinId = -1;
    public bool VasebreakerReplayAwardPending => _vasebreakerReplayAwardPending;

    public bool ScaryPotterActive => Plan.MinigameMode == "scary_potter" && Plan.ScaryPotter is { Enabled: true };
    /// <summary>R165 standalone CHALLENGE_PAGE_PUZZLE level (P-SP-1..9 / P-SP-ENDLESS), not adventure 4-5.</summary>
    public bool IsVasebreakerPuzzleMode => ScaryPotterActive && Plan.ScaryPotter!.PuzzleMode;
    /// <summary>Vasebreaker ENDLESS (Challenge.cpp 3724-3742 / 3836): stage never final, infinite stages.</summary>
    public bool IsVasebreakerEndless => IsVasebreakerPuzzleMode && Plan.ScaryPotter!.Endless is { Enabled: true };
    /// <summary>Number of stages completed by this run (ENDLESS streak while playing; SP1..9 is 0 or 1).</summary>
    public int ScaryPotterClearedStages => _scaryPotterClearedStages;
    /// <summary>True while ENDLESS waits for the stage%10 award coin to be collected before fading out.</summary>
    public bool ScaryPotterEndlessAwardPending => _scaryPotterEndlessAwardPending;
    /// <summary>Board::UpdateMousePosition mHighlighted (pot id, -1 = none). Visual only.</summary>
    public int ScaryPotterHoveredPotId { get; private set; } = -1;
    public ScaryPotterPlan? ScaryPotterConfig => ScaryPotterActive ? Plan.ScaryPotter : null;
    public int ScaryPotterStage => _scaryPotterStage;
    public int ScaryPotterStageCount => Plan.ScaryPotter?.Stages.Count ?? 0;
    public bool IsFinalScaryPotterStage => ScaryPotterActive && !IsVasebreakerEndless &&
        _scaryPotterStage >= Math.Max(0, ScaryPotterStageCount - 1);
    public IReadOnlyList<ScaryPotRuntime> ScaryPots => _scaryPots;
    public int ScaryPotterPotCount
    {
        get
        {
            var n = 0;
            for (var i = 0; i < _scaryPots.Count; i++)
                if (_scaryPots[i].IsAlive) n++;
            return n;
        }
    }
    public int ScaryPotterOpenedCount => _scaryPotterOpenCount;
    public int ScaryPotterLeafPotCount => _scaryPotterLeafCount;
    public int ScaryPotterSpawnedZombieCount => _scaryPotterSpawnedZombies;
    public int ScaryPotterNextStageCounter => _scaryPotterNextStageCounter;
    public bool ScaryPotterMalletActive => _scaryPotterMalletState == 1;
    public int ScaryPotterMalletGridX => _scaryPotterMalletGridX;
    public int ScaryPotterMalletGridY => _scaryPotterMalletGridY;
    /// <summary>0 on the click tick; -1 when no hammer is in flight.</summary>
    public int ScaryPotterMalletAge => ScaryPotterMalletActive ? _scaryPotterMalletAge : -1;
    public int ScaryPotterMalletDelayTicks => _scaryPotterMalletDelayTicks;
    public bool ScaryPotterBattleDaveDialogueActive => _scaryPotterBattleDaveActive;
    public int ScaryPotterDaveMessageIndex => _scaryPotterBattleDaveActive ? _daveMessageIndex : -1;
    /// <summary>Board::IsScaryPotterDaveTalking: level scary + end-sequence counter &gt; 0 + Dave not OFF.</summary>
    public bool ScaryPotterDaveTalking => ScaryPotterActive && ((_scaryPotterNextStageCounter > 0 && _davePhase != DavePhase.Off)
        || _vasebreakerIntroDaveActive);
    /// <summary>True while SP1's first-run opening Dave lines are on screen (blocks pot clicks).</summary>
    public bool VasebreakerIntroDaveActive => _vasebreakerIntroDaveActive;
    public float ScaryPotterSeedBankY => _scaryPotterSeedBankY;
    public IReadOnlyList<UsableSeedPacketState> UsableSeedPackets => _usableSeedPackets;
    public bool UsableSeedInHand => _scaryPotterUsableInHandId >= 0 &&
        _usableSeedPackets.Any(packet => packet.Id == _scaryPotterUsableInHandId && packet.Collected);
    public string UsableSeedInHandId
    {
        get
        {
            if (!UsableSeedInHand) return string.Empty;
            return _usableSeedPackets.First(packet => packet.Id == _scaryPotterUsableInHandId).SeedId;
        }
    }
    public IReadOnlyList<ParticleEffectState> ScaryPotterShatterParticles => _scaryPotterShatterParticles;
    public IReadOnlyList<ScaryPotterRakeState> ScaryPotterRakes => _scaryPotterRakes;

    /// <summary>Board::InitLevel -&gt; Challenge::InitLevel -&gt; ScaryPotterPopulate at stage 0. Called
    /// from the constructor right after the wave schedule is composed, before any preview RNG.</summary>
    private void InitializeScaryPotterLevel()
    {
        if (!ScaryPotterActive)
            return;
        _scaryPotterStage = 0;
        _scaryPots.Clear();
        _usableSeedPackets.Clear();
        _scaryPotterShatterParticles.Clear();
        _scaryPotterRakes.Clear();
        _nextScaryPotId = 1;
        _nextUsableSeedPacketId = 1;
        _scaryPotterNextStageCounter = 0;
        _scaryPotterMalletState = 0;
        _scaryPotterMalletAge = -1;
        _scaryPotterBattleDaveActive = false;
        _scaryPotterUsableInHandId = -1;
        _scaryPotterSeedBankY = -87f;
        _scaryPotterOpenCount = 0;
        _scaryPotterLeafCount = 0;
        _scaryPotterSpawnedZombies = 0;
        _scaryPotterShatterSpawnCount = 0;
        _scaryPotterStageClearFaded = false;
        _scaryPotterClearedStages = 0;
        _scaryPotterEndlessPhaseDone = false;
        _scaryPotterEndlessAwardPending = false;
        _scaryPotterEndlessAwardCoinId = -1;
        _scaryPotterClearedColumn = 0;
        _scaryPotterClearedRow = 0;
        _vasebreakerReplayAwardPending = false;
        _vasebreakerReplayAwardCoinId = -1;
        ScaryPotterPopulate();
    }

    /// <summary>Challenge::ScaryPotterPopulate. Pure weighted picks are in VasebreakerRules;
    /// this wrapper owns the shared board RNG draws and creates the runtime grid items in
    /// exactly the source group order.</summary>
    private void ScaryPotterPopulate()
    {
        if (!ScaryPotterActive) return;
        var plan = Plan.ScaryPotter!;
        if (plan.Stages.Count == 0) return;
        // R165: ResolveStage selects the literal adventure stage, the single Puzzle stage, or the
        // ENDLESS scaled stage (every 10 stages one more Gargantuar replaces one ordinary zombie).
        var placements = VasebreakerRules.Populate(VasebreakerRules.ResolveStage(plan, _scaryPotterStage), _rng);
        foreach (var placement in placements)
        {
            _scaryPots.Add(new ScaryPotRuntime
            {
                Id = _nextScaryPotId++,
                Column = placement.Column, Row = placement.Row,
                IsSeed = placement.IsSeed, SeedIndex = placement.IsSeed ? placement.ContentTypeIndex : -1,
                SeedId = placement.IsSeed ? placement.ContentId : string.Empty,
                ZombieTypeIndex = placement.IsSeed || placement.IsSun ? -1 : placement.ContentTypeIndex,
                ZombieId = placement.IsSeed || placement.IsSun ? string.Empty : placement.ContentId,
                IsSun = placement.IsSun, SunCount = placement.SunCount,
                State = placement.State, IsAlive = true,
            });
            if (placement.State == ScaryPotState.Leaf) _scaryPotterLeafCount++;
        }
        _scaryPotterEndlessPhaseDone = false;
        GD.Print($"LEVEL scary potter populate stage={_scaryPotterStage} pots={placements.Count} " +
                 $"leaf={placements.Count(p => p.State == ScaryPotState.Leaf)} " +
                 $"cells=[{string.Join(";", placements.Select(p => $"({p.Column},{p.Row}){(p.IsSeed ? p.ContentId : p.ContentId)}"))}]");
    }

    public ScaryPotRuntime? ScaryPotterPotAt(int column, int row)
    {
        for (var i = 0; i < _scaryPots.Count; i++)
        {
            var pot = _scaryPots[i];
            if (pot.IsAlive && pot.Column == column && pot.Row == row) return pot;
        }
        return null;
    }

    public bool ScaryPotterHasPotAt(int column, int row) => ScaryPotterPotAt(column, row) is not null;

    /// <summary>Board::MouseHitTest/UpdateMousePosition 3144-3160: while the normal cursor is
    /// over a live pot (and no mallet/Dave/card/shovel/usable coin is active) that pot is
    /// highlighted. Returns the pot id or -1.</summary>
    public int UpdateScaryPotterHover(Vector2 position)
    {
        var id = -1;
        if (ScaryPotterActive && Phase == LevelPhase.Battle && !ScaryPotterDaveTalking &&
            _scaryPotterMalletState == 0 && _selectedCard < 0 && !_shovelSelected && !UsableSeedInHand)
        {
            var column = BoardGeometry.PixelToGridX((int)MathF.Floor(position.X));
            var row = BoardGeometry.PixelToGridY((int)MathF.Floor(position.X), (int)MathF.Floor(position.Y),
                Plan.Terrain, Plan.Rows);
            if (column >= 0 && row >= 0)
                id = ScaryPotterPotAt(column, row)?.Id ?? -1;
        }
        ScaryPotterHoveredPotId = id;
        return id;
    }

    private int ResolveScaryPotterMalletDelayTicks()
    {
        var plan = Plan.ScaryPotter!;
        var definition = Assets.Reanim(plan.HammerReanim);
        var frames = definition?.FindAnimation(plan.HammerAnimation)?.FrameCount ?? 0;
        if (frames <= 0)
        {
            GD.PushWarning($"LEVEL scary potter hammer '{plan.HammerReanim}/{plan.HammerAnimation}' missing; using EN 8-frame fallback");
            frames = 8;
        }
        var ticks = (int)MathF.Ceiling(frames * 100f / Math.Max(1f, plan.HammerAnimRate));
        GD.Print($"LEVEL scary potter mallet anim={plan.HammerReanim}/{plan.HammerAnimation} frames={frames} " +
                 $"rate={plan.HammerAnimRate} delayTicks={ticks}");
        return Math.Max(1, ticks);
    }

    /// <summary>Board::MouseDown -&gt; Challenge::MouseDown 1090-1094 -&gt; ScaryPotterMalletPot.
    /// Board::MouseHitTest 4254-4267 requires CURSOR_TYPE_NORMAL (no card / usable coin / shovel),
    /// state != MALLETING, PLAYING, and a live pot in PixelToGrid(x,y). Returns true when a
    /// hammer swing was started.</summary>
    public bool ScaryPotterClickAt(Vector2 position)
    {
        if (!ScaryPotterActive || Phase != LevelPhase.Battle || _houseEntryActive || _levelAwardActive)
            return false;
        if (ScaryPotterDaveTalking || _scaryPotterBattleDaveActive)
            return false;
        if (_scaryPotterMalletState != 0)
            return false;
        if (_selectedCard >= 0 || _shovelSelected || UsableSeedInHand)
            return false;
        var column = BoardGeometry.PixelToGridX((int)MathF.Floor(position.X));
        var row = BoardGeometry.PixelToGridY((int)MathF.Floor(position.X), (int)MathF.Floor(position.Y),
            Plan.Terrain, Plan.Rows);
        if (column < 0 || row < 0) return false;
        var pot = ScaryPotterPotAt(column, row);
        if (pot is null) return false;
        _scaryPotterMalletState = 1;
        _scaryPotterMalletGridX = column;
        _scaryPotterMalletGridY = row;
        _scaryPotterMalletAge = 0;
        _scaryPotterMalletDelayTicks = ResolveScaryPotterMalletDelayTicks();
        LogResumeAction("pot", a: column, b: row, x: position.X, y: position.Y);
        Audio.PlayCue("swing"); // FOLEY_SWING
        GD.Print($"LEVEL scary potter mallet click grid=({column},{row}) tick={BattleTick} delay={_scaryPotterMalletDelayTicks}");
        return true;
    }

    /// <summary>Challenge::ScaryPotterUpdate: the hammer reanim loop count gates the open. Our
    /// age runs one tick per 100 Hz update from the click frame; ticks = ceil(frames*100/rate).</summary>
    private void TickScaryPotterMallet()
    {
        if (_scaryPotterMalletState != 1)
            return;
        _scaryPotterMalletAge++;
        if (_scaryPotterMalletAge < _scaryPotterMalletDelayTicks)
            return;
        var pot = ScaryPotterPotAt(_scaryPotterMalletGridX, _scaryPotterMalletGridY);
        if (pot is not null)
            ScaryPotterOpenPot(pot);
        _scaryPotterMalletGridX = 0;
        _scaryPotterMalletGridY = 0;
        _scaryPotterMalletState = 0;
        _scaryPotterMalletAge = -1;
    }

    /// <summary>Challenge::ScaryPotterOpenPot 3874-3925.</summary>
    public bool ScaryPotterOpenPot(ScaryPotRuntime pot)
    {
        if (!pot.IsAlive) return false;
        var pixelX = BoardGeometry.GridToPixelX(pot.Column);
        var pixelY = BoardGeometry.GridToPixelY(pot.Column, pot.Row, Plan.Terrain);
        var oldState = pot.State;
        if (pot.IsSeed)
        {
            SpawnUsableSeedPacket(pixelX + 20, pixelY, pot.SeedIndex, pot.SeedId);
        }
        else if (pot.IsSun)
        {
            SpawnScaryPotterSunCoins(pot, pixelX, pixelY);
        }
        else
        {
            SpawnScaryPotZombie(pot, pixelX);
        }
        pot.IsAlive = false;
        _scaryPotterOpenCount++;

        if (BoardAdviceKey == Plan.ScaryPotter!.InitialAdviceKey)
            ShowBoardAdvice(Plan.ScaryPotter!.DestroyAdviceKey);

        if (ScaryPotterIsCompleted())
        {
            if (IsFinalScaryPotterStage)
                ScaryPotterSpawnLevelAward(pot.Column, pot.Row);
            else
                ScaryPotterPuzzlePhaseComplete(pot.Column, pot.Row);
        }

        if (!ResumeAudioSilent) Audio.PlaySfx("bonk.ogg", 0f); // PlaySample(SOUND_BONK)
        Audio.PlayCue("vase_breaking");                        // PlayFoley(FOLEY_VASE_BREAKING)
        var particleId = oldState == ScaryPotState.Leaf ? "vase_shatter_leaf"
            : oldState == ScaryPotState.Zombie ? "vase_shatter_zombie" : "vase_shatter";
        SpawnScaryPotterShatterParticle(particleId, pixelX + 20f, pixelY);
        Report(new ActorSceneEvent("scary_pot_open", pot.Id, pot.Column, pot.Row.ToString()));
        GD.Print($"LEVEL scary potter open id={pot.Id} grid=({pot.Column},{pot.Row}) seed={pot.SeedId} " +
                 $"zombie={pot.ZombieId} state={oldState} alivePots={ScaryPotterPotCount} " +
                 $"enemyZombies={AliveEnemyZombieCount} stage={_scaryPotterStage} completed={ScaryPotterIsCompleted()}");
        return true;
    }

    /// <summary>Challenge::ScaryPotterIsCompleted 3766-3779.</summary>
    public bool ScaryPotterIsCompleted() => ScaryPotterPotCount == 0 && AliveEnemyZombieCount == 0;

    /// <summary>Challenge::PuzzlePhaseComplete 3840-3867. Adventure 4-5 non-final keeps its
    /// 500-tick Dave sequence. Puzzle SP1..9 takes SpawnLevelAward instead. Vasebreaker ENDLESS
    /// is never final: every 10th zero-based stage drops an award coin, the other stages call
    /// FadeOutLevel (500 ticks + streak advice) then PuzzleNextStageClear + ScaryPotterPopulate
    /// (Board::UpdateLevelEndSequence 1724-1736).</summary>
    private void ScaryPotterPuzzlePhaseComplete(int gridX, int gridY)
    {
        if (_scaryPotterNextStageCounter > 0 || _scaryPotterEndlessPhaseDone)
            return;
        _scaryPotterClearedColumn = gridX;
        _scaryPotterClearedRow = gridY;
        if (IsVasebreakerPuzzleMode)
        {
            _scaryPotterClearedStages++;
            _scaryPotterEndlessPhaseDone = true;
            if (IsVasebreakerEndless)
            {
                if (VasebreakerRules.IsEndlessAwardStage(Plan.ScaryPotter!, _scaryPotterStage))
                {
                    ScaryPotterSpawnEndlessAward(gridX, gridY);
                    return;
                }
                ScaryPotterEndlessFadeOut();
                return;
            }
            return;
        }
        _scaryPotterNextStageCounter = ScaryPotterStageClearTicks;
        ClearBoardAdvice();
        _scaryPotterStageClearFaded = true;
        GD.Print($"LEVEL scary potter stage {_scaryPotterStage} clear -> nextStageCounter=500 " +
                 $"tick={BattleTick} stageFade={_scaryPotterStageClearFaded}");
    }

    /// <summary>R165 ENDLESS: Board::FadeOutLevel 1844-1885 non-final ScaryPotter path. No win
    /// music; nextStageCounter=500 and the streak advice is shown. The actual stage sweep and
    /// re-populate happen at counter==0 in UpdateScaryPotterEndSequence.</summary>
    private void ScaryPotterEndlessFadeOut()
    {
        _scaryPotterNextStageCounter = ScaryPotterStageClearTicks;
        _scaryPotterStageClearFaded = true;
        ClearBoardAdvice();
        // Board::FadeOutLevel 1877-1883: ADVICE_MORE_SCARY_POTS with {STREAK} replaced by
        // mSurvivalStage+1 (the just-finished zero-based stage -> completed count) and
        // PuzzleSaveStreak before the displayed advice. BIG_MIDDLE is the original style;
        // the port's Board advice band is the available plain-text channel.
        var streak = _scaryPotterClearedStages;
        var template = Assets.Localization.Text("ADVICE_MORE_SCARY_POTS",
            "More vases incoming!\nCurrent Streak: {STREAK}");
        ShowBoardAdviceText("ADVICE_MORE_SCARY_POTS", template.Replace("{STREAK}", streak.ToString()));
        GD.Print($"LEVEL scary potter ENDLESS fade stage={_scaryPotterStage} streak={streak} " +
                 $"nextStageCounter={_scaryPotterNextStageCounter} tick={BattleTick}");
    }

    /// <summary>ENDLESS award stage (Challenge::PuzzlePhaseComplete 4192-4219 → PuzzleIsAwardStage
    /// 4182-4189). One shared Rand(100): &lt;15 present when the Zen Garden can drop potted-plant
    /// loot else money bag; &lt;30 chocolate when CanDropChocolate else money bag; otherwise
    /// diamond bag. The gates are the real 1051 predicates over the persisted ZenGarden state
    /// and StorePurchases (never the removed r165 placeholder counters):
    ///   CanDropPottedPlantLoot = AdventureFinished &amp;&amp; !IsZenGardenFull(true)
    ///   CanDropChocolate = HasPurchasedStinky &amp;&amp; (purchases[CHOCOLATE]-1000 &lt; 10).
    /// The coin must be collected (or auto-collected by the option) before FadeOutLevel.</summary>
    /// <summary>v1.0.28 pure award resolver: with Zen disabled (canPresent/canChocolate false) the
    /// original 1051 ENDLESS fallback is money bag for rolls 0..29 (<15 and <30 bands) and diamond
    /// bag for 30..99. The single Rand(100) draw/order is unchanged; only ENDLESS awards use this.</summary>
    internal static CoinKind ResolveScaryPotterEndlessAwardKind(int roll) =>
        roll < 30 ? CoinKind.AwardMoneyBag : CoinKind.AwardBagDiamond;

    private void ScaryPotterSpawnEndlessAward(int gridX, int gridY)
    {
        // v1.0.28: Zen Garden runtime is removed. ENDLESS awards keep the original single
        // Rand(100) roll and the 15/15/70 bands, but canPresent/canChocolate are permanently
        // false (the original 1051 fallback when Zen loot is unavailable): roll<15 and <30
        // become the normal COIN_AWARD_MONEY_BAG (5 gold fan-out), >=30 stays COIN_AWARD_BAG_DIAMOND
        // (1 diamond). No Zen profile read/write, no AwardPresent/AwardChocolate can spawn.
        // Only ENDLESS puzzle awards change here; ordinary adventure/vasebreaker awards and the
        // vase contents (seeds/suns used in the current battle) are untouched.
        var hit = _rng.NextBelow(100);
        var kind = ResolveScaryPotterEndlessAwardKind(hit);
        var coinX = BoardGeometry.GridToPixelX(gridX) + 40;
        var coinY = BoardGeometry.GridToPixelY(gridX, gridY, Plan.Terrain) + 40;
        _scaryPotterEndlessAwardCoinId = SpawnCoinForTest(kind, coinX, coinY, CoinSpawnMotion.Coin);
        _scaryPotterEndlessAwardPending = true;
        GD.Print($"LEVEL scary potter ENDLESS AWARD stage={_scaryPotterStage} streak={_scaryPotterClearedStages} " +
                 $"roll={hit} kind={kind} coinId={_scaryPotterEndlessAwardCoinId} at=({coinX},{coinY}) " +
                 $"zenDisabled=true fallback={(hit < 30 ? "moneyBag" : "diamondBag")} tick={BattleTick}");
        // Source SpawnLevelAward / PuzzlePhaseComplete start the win result immediately; here
        // the next-stage transition waits for the award coin collection below.
    }

    /// <summary>Challenge::SpawnLevelAward(theGridX,theGridY) 2004-2037 (adventure final stage):
    /// COIN_FINAL_SEED_PACKET at GridToPixel+40, FOLEY_SPAWN_SUN handled by BeginLevelAward.</summary>
    private void ScaryPotterSpawnLevelAward(int column, int row)
    {
        if (_levelAwardActive || _levelAwardCollecting || _vasebreakerReplayAwardPending)
            return;
        _scaryPotterLastAwardColumn = column;
        _scaryPotterLastAwardRow = row;
        if (IsVasebreakerPuzzleMode && !IsVasebreakerEndless && _vasebreakerPreviouslyBeatenAtStart)
        {
            // Challenge::SpawnLevelAward 2011-2013: IsAdventureMode() false and HasBeatenChallenge
            // true -> COIN_AWARD_MONEY_BAG at GridToPixel+40 instead of COIN_TROPHY. The money
            // bag's coin fan-out/collection calls FadeOutLevel (no classic GOT_TROPHY screen).
            var replayX = BoardGeometry.GridToPixelX(column) + 40;
            var replayY = BoardGeometry.GridToPixelY(column, row, Plan.Terrain) + 40;
            _vasebreakerReplayAwardPending = true;
            _vasebreakerReplayAwardCoinId = AddCoin(CoinKind.AwardMoneyBag, replayX, replayY, CoinSpawnMotion.Coin);
            SpawnScaryPotterScreenFlash();
            GD.Print($"LEVEL scary potter REPLAY award spawn kind=AwardMoneyBag grid=({column},{row}) pos=({replayX},{replayY}) coinId={_vasebreakerReplayAwardCoinId}");
            return;
        }
        // v1.1.8 v103 finding: 4-5 is adventure + scary_potter (not IsVasebreakerPuzzleMode), so
        // it skipped the puzzle-replay branch above and fell through to Definition.Reward
        // (SPLIT_PEA) even after AdventureFinished. 1051 Zombie::TrySpawnLevelAward 7129-7131 /
        // Challenge::SpawnLevelAward 2259-2261 use the same HasFinishedAdventure -> money bag
        // rule for this path; share the WinLevel selector so finished replay of 4-5 drops
        // COIN_AWARD_MONEY_BAG while the first clear keeps SPLIT_PEA and 4-9 keeps its note.
        var reward = SelectedAdventureWinReward();
        // CN_V2 Challenge::SpawnLevelAward 0x424B13..0x424B42: a non-adventure first clear
        // when exactly the 48th trophy is pending (47 before) drops COIN_AWARD_GOLD_SUNFLOWER
        // (22), whose Collect fans out 5 diamonds (Coin.cpp 1186-1189).
        if (!IsAdventureMode && !IsVasebreakerEndless && _miniGameTotalTrophiesBefore == 47)
            reward = BuildMiniGameAwardReward(MiniGameChallengeRules.GoldSunflower);
        if (reward is null || !reward.HasDrop)
        {
            BeginNoRewardFadeOut();
            return;
        }
        var x = BoardGeometry.GridToPixelX(column) + 40f;
        var y = BoardGeometry.GridToPixelY(column, row, Plan.Terrain) + 40f;
        BeginLevelAward(reward, x, y);
        SpawnScaryPotterScreenFlash(); // Challenge::SpawnLevelAward 2019
        GD.Print($"LEVEL scary potter FINAL award spawn grid=({column},{row}) pos=({x},{y}) kind={reward.EffectiveKind} seed={reward.EffectiveSeedId}");
    }

    /// <summary>Board::UpdateLevelEndSequence 1705-1755 for the adventure ScaryPotter path:
    /// 500 -&gt; ... -&gt; 300: CrazyDaveEnter + CrazyDaveTalkIndex(2700/2800) + PuzzleNextStageClear
    /// (stage++ and board sweep) then counter=100; counter freezes while Dave is not OFF
    /// (IsScaryPotterDaveTalking).</summary>
    private void UpdateScaryPotterEndSequence()
    {
        if (!ScaryPotterActive) return;
        if (_scaryPotterNextStageCounter <= 0) return;
        if (ScaryPotterDaveTalking) return;
        _scaryPotterNextStageCounter--;
        if (IsVasebreakerPuzzleMode)
        {
            // Board::UpdateLevelEndSequence 1724-1736 non-adventure ScaryPotter branch: after
            // 500 ticks sweep the stage, increment mSurvivalStage and repopulate the next set.
            if (_scaryPotterNextStageCounter == 0 && IsVasebreakerEndless)
            {
                ScaryPotterPuzzleNextStageClear();
                ScaryPotterPopulate();
                // v1.2.7: new round fully established (incl. award-stage fade path) -> auto-save.
                ScaryPotterEndlessRoundStarted?.Invoke();
            }
            return;
        }
        if (_scaryPotterNextStageCounter == ScaryPotterDaveTalkAtCounter)
        {
            ScaryPotterDaveEnterAndTalk(_scaryPotterStage == 0
                ? ScaryPotterDaveFirstStageKey : ScaryPotterDaveNextStageKey);
            ScaryPotterPuzzleNextStageClear();
            _scaryPotterNextStageCounter = ScaryPotterAfterDaveCounter;
        }
    }

    private void ScaryPotterDaveEnterAndTalk(int key)
    {
        DaveEnter();
        if (SetDaveMessage(key))
        {
            _scaryPotterBattleDaveActive = true;
            GD.Print($"LEVEL scary potter battle dave talk key={key} stage={_scaryPotterStage} tick={BattleTick}");
        }
        else
        {
            GD.PrintErr($"LEVEL scary potter missing Dave text key={key}");
            DaveLeave(musicFade: false);
        }
    }

    /// <summary>Challenge::AdvanceCrazyDaveDialog 992-1010 in battle. Advancing to 2702 or
    /// 2801 performs ScaryPotterPopulate + PlayFoley(FOLEY_PLANT) + Board::PlaceRake.</summary>
    public bool AdvanceScaryPotterDaveDialogue()
    {
        if (!_scaryPotterBattleDaveActive || _daveMessageIndex < 0)
            return false;
        var next = _daveMessageIndex + 1;
        if (!TryGetDaveRaw(next, out _))
        {
            _scaryPotterBattleDaveActive = false;
            _vasebreakerIntroDaveActive = false;
            DaveLeave(musicFade: false); // CrazyDaveLeave; no intro/choose-seeds music switch
            GD.Print($"LEVEL scary potter battle dave leave after={_daveMessageIndex} tick={BattleTick}");
            LogResumeAction("spdave");
            return true;
        }
        SetDaveMessage(next);
        if (next == ScaryPotterDavePopulateFirstKey || next == ScaryPotterDavePopulateNextKey)
        {
            ScaryPotterPopulate();
            Audio.PlayCue("plant_placed"); // PlayFoley(FOLEY_PLANT)
            PlaceRake();
        }
        LogResumeAction("spdave");
        return true;
    }

    /// <summary>Challenge::PuzzleNextStageClear 3943-4000: SOUND_HUGE_WAVE, counter/progress 0,
    /// all on-board zombies DieNoLoot + all plants Die, cursor refresh, usable seed packets die,
    /// other coins auto-collect, every grid item dies, mSurvivalStage++, clear advice, award flag
    /// false, PARTICLE_SCREEN_FLASH at board centre.</summary>
    private void ScaryPotterPuzzleNextStageClear()
    {
        _scaryPotterNextStageCounter = 0;
        _progressMeterWidth = 0;
        // v1.2.6: every on-board zombie (including dying/corpse/burned) DieNoLoot - no death
        // clip, no loot, no shared RNG; every plant Die (RequestRemove); remove all actor nodes
        // and transient FX/audio immediately (source PuzzleNextStageClear 4297-4350 sweep).
        var removedActors = ClearPuzzleTransitionActorsAndEffects("scary-potter-puzzle-next-stage");
        // PlaySample(SOUND_HUGE_WAVE) once; after the transient-audio sweep so it cannot be stopped by it.
        if (!ResumeAudioSilent) Audio.PlaySfx("hugewave.ogg", -8f);
        CancelUsableSeedSelection(playDrop: false);
        _selectedCard = -1;
        _shovelSelected = false;
        for (var i = 0; i < _usableSeedPackets.Count; i++)
            _usableSeedPackets[i].IsAlive = false;
        _usableSeedPackets.Clear();
        _scaryPotterUsableInHandId = -1;
        // Other standing coins: Coin::TryAutoCollectAfterLevelAward (money only; suns have their
        // own path and adventure 4-5 has no suns). This is start-of-collection, not ScoreCoin.
        AutoCollectMoneyAfterLevelAward();
        foreach (var pot in _scaryPots) pot.IsAlive = false;
        _scaryPots.Clear();
        foreach (var rake in _scaryPotterRakes) rake.IsAlive = false;
        _scaryPotterRakes.Clear();
        _scaryPotterStage++;
        _scaryPotterEndlessAwardPending = false;
        _scaryPotterEndlessAwardCoinId = -1;
        _scaryPotterEndlessPhaseDone = false;
        ClearBoardAdvice();
        SpawnScaryPotterScreenFlash();
        GD.Print($"LEVEL scary potter PuzzleNextStageClear -> stage={_scaryPotterStage} tick={BattleTick} " +
                 $"usableSeeds={_usableSeedPackets.Count} pots={ScaryPotterPotCount} counter={_scaryPotterNextStageCounter} " +
                 $"removedActors={removedActors} flashes={_puzzleScreenFlashes.Count}");
    }

    /// <summary>ScaryPotterIsCompleted after a kill or open triggers the same branch as source
    /// ScaryPotterOpenPot 3906-3916 / Zombie::TrySpawnLevelAward 7158-7192.</summary>
    private bool TryFinishScaryPotterIfComplete()
    {
        if (!ScaryPotterActive || Phase != LevelPhase.Battle) return false;
        if (_scaryPotterNextStageCounter > 0 || _levelAwardActive || _levelAwardCollecting || _vasebreakerReplayAwardPending) return false;
        if (!ScaryPotterIsCompleted()) return false;
        if (IsFinalScaryPotterStage)
        {
            var column = BoardGeometry.PixelToGridXKeepOnBoard((int)MathF.Floor(_lastZombieX + 55f));
            var row = Math.Clamp((int)MathF.Floor((_lastZombieY - BoardGeometry.LawnYMin - 30f) /
                BoardGeometry.RowHeightNormal), 0, Math.Max(0, Plan.Rows - 1));
            ScaryPotterSpawnLevelAward(column, row);
        }
        else
        {
            var column = BoardGeometry.PixelToGridXKeepOnBoard((int)MathF.Floor(_lastZombieX + 55f));
            var row = Math.Clamp((int)MathF.Floor((_lastZombieY - BoardGeometry.LawnYMin - 30f) /
                BoardGeometry.RowHeightNormal), 0, Math.Max(0, Plan.Rows - 1));
            ScaryPotterPuzzlePhaseComplete(column, row);
        }
        return true;
    }

    private void TickScaryPotter()
    {
        if (!ScaryPotterActive) return;
        // Board::Update order: UpdateGameObjects (coins/particles update) precedes
        // Challenge::Update (ScaryPotterUpdate -> open pot). A coin/particle created by an
        // open is therefore not updated in the same 100 Hz tick.
        UpdateUsableSeedPackets();
        AdvanceScaryPotterShatterParticles();
        AdvancePuzzleScreenFlashes();
        TickScaryPotterMallet();
        UpdateScaryPotterPlanternReveal();
        if (_scaryPotterEndlessAwardPending && !_coins.Any(coin => coin.Id == _scaryPotterEndlessAwardCoinId))
        {
            // Coin::Collect -> Board::FadeOutLevel: only now may the next stage fade begin.
            _scaryPotterEndlessAwardPending = false;
            GD.Print($"LEVEL scary potter ENDLESS AWARD collected coinId={_scaryPotterEndlessAwardCoinId} " +
                     $"stage={_scaryPotterStage} tick={BattleTick}");
            _scaryPotterEndlessAwardCoinId = -1;
            ScaryPotterEndlessFadeOut();
        }
        // Challenge::Update 1925-1935: the seed bank only slides down when sun is available.
        if (_scaryPotterSeedBankY < 0f && SpendableSun > 0)
        {
            _scaryPotterSeedBankY += 2f;
            if (_scaryPotterSeedBankY > 0f) _scaryPotterSeedBankY = 0f;
        }
    }

    /// <summary>Challenge::StartLevel 229-232 -> ScaryPotterStart: adventure shows the HINT_STAY
    /// advice ("Click on a vase ..."). The bank stays at its CutScene off-screen Y.</summary>
    private void InitializeScaryPotterBattle()
    {
        _scaryPotterSeedBankY = -87f;
        _scaryPotterStageClearFaded = false;
        var plan = Plan.ScaryPotter;
        // Source ScaryPotterStart 3758-3764: the HINT_STAY shovel advice is adventure 4-5 only; Challenge-page Vasebreaker has no initial advice.
        if (plan is not null && !plan.PuzzleMode && !string.IsNullOrEmpty(plan.InitialAdviceKey))
            ShowBoardAdvice(plan.InitialAdviceKey, sticky: true);
        // Original CutScene.cpp 812-815 sets mCrazyDaveDialogStart=3000 for SCARY_POTTER_1 only
        // when !HasBeatenChallenge. v1.0.18: that opening Dave is the real first-clear Intro
        // cutscene (P-SP-1.json intro + dave: CrazyDaveEnter at 2000, TalkIndex(3000) at 2750,
        // CutScene::AnimateBoard 1099-1116). The old in-battle DaveEnter+SetDaveMessage pair
        // immediately overwrote anim_enter with the talk clip, so Dave never walked in from the
        // left; it is removed. Replays drop the Intro in LevelScene (HasBeatenChallenge).
        _vasebreakerIntroDaveActive = false;
    }


    /// <summary>R165 GridItem::UpdateScaryPot 507-541: while a live Plantern is not in the
    /// ground layer within Chebyshev distance 1 (|col|&lt;=1 &amp;&amp; |row|&lt;=1) of a pot, that
    /// pot's mTransparentCounter rises by 1/tick up to 50; otherwise it falls by 1/tick to 0.
    /// Purely presentational input consumed by DrawScaryPotRow (DrawScaryPot 324-387).</summary>
    private void UpdateScaryPotterPlanternReveal()
    {
        if (_scaryPots.Count == 0) return;
        var planterCells = new List<(int Column, int Row)>();
        if (Bridge is IActorCombatBridge combat)
        {
            var planternSeed = Data.GetPlant("PLANTERN").SeedIndex;
            if (Bridge.TryGetActorIdForSeed(planternSeed, out var planternActorId))
            {
                var snapshots = combat.SnapshotActors();
                for (var i = 0; i < snapshots.Count; i++)
                {
                    var snapshot = snapshots[i];
                    if (!snapshot.IsPlant || !snapshot.IsAlive) continue;
                    if (!string.Equals(snapshot.ActorId, planternActorId, StringComparison.Ordinal)) continue;
                    var column = BoardGeometry.PixelToGridX((int)MathF.Round(snapshot.X));
                    if (column >= 0) planterCells.Add((column, snapshot.Row));
                }
            }
        }
        foreach (var pot in _scaryPots)
        {
            if (!pot.IsAlive) continue;
            var revealed = false;
            for (var i = 0; i < planterCells.Count; i++)
            {
                if (Math.Abs(planterCells[i].Column - pot.Column) <= 1 && Math.Abs(planterCells[i].Row - pot.Row) <= 1) { revealed = true; break; }
            }
            pot.TransparentCounter = revealed ? Math.Min(50, pot.TransparentCounter + 1) : Math.Max(0, pot.TransparentCounter - 1);
        }
    }

    /// <summary>R165 Challenge::ScaryPotterOpenPot 3886-3893 SCARYPOT_SUN: AddCoin(COIN_SUN,
    /// FROM_PLANT) at pot pixel (x+15*i,y) for i=0..SunCount-1. CoinInitialize FROM_PLANT
    /// draws two RandRangeFloat and one Rand(20) per sun on the shared board RNG. SpawnProducedSun
    /// stores the reanim centre: COIN_SUN top-left + (30,30). The coin values stay 25 base sun</summary>
    private void SpawnScaryPotterSunCoins(ScaryPotRuntime pot, int pixelX, int pixelY)
    {
        for (var i = 0; i < pot.SunCount; i++)
        {
            var topLeftX = pixelX + 15 * i;
            var topLeftY = pixelY;
            // CoinInitialize 330-335: same three shared-RNG draws as the usable seed packet.
            var velocityY = -1.7f - (float)_rng.NextFloatRange(1.7);
            var velocityX = -0.4f + (float)_rng.NextFloatRange(0.8);
            var groundY = topLeftY + 15f + _rng.NextBelow(20);
            SpawnProducedSun(25, topLeftX + 30f, topLeftY + 30f, velocityX, velocityY, groundY, 0.4f);
        }
        GD.Print($"LEVEL scary potter sun pot opened id={pot.Id} count={pot.SunCount} grid=({pot.Column},{pot.Row}) pixel=({pixelX},{pixelY})");
    }
    // ---- usable seed packet (COIN_USABLE_SEED_PACKET) ------------------------------------
    private void SpawnUsableSeedPacket(int topLeftX, int topLeftY, int seedIndex, string seedId)
    {
        // CoinInitialize COIN_MOTION_FROM_PLANT 330-335, in this exact shared-RNG order.
        var velocityY = -1.7f - (float)_rng.NextFloatRange(1.7);
        var velocityX = -0.4f + (float)_rng.NextFloatRange(0.8);
        var groundY = topLeftY + 15f + _rng.NextBelow(20);
        var packet = new UsableSeedPacketState
        {
            Id = _nextUsableSeedPacketId++, SeedIndex = seedIndex, SeedId = seedId,
            X = topLeftX, Y = topLeftY, VelocityX = velocityX, VelocityY = velocityY,
            GroundY = groundY, Age = 0, DisappearCounter = 0, TimesDropped = 0,
            Scale = VasebreakerRules.UsableSeedStartScale, HitGround = false, Collected = false,
            FadeTicks = 0, IsAlive = true,
        };
        _usableSeedPackets.Add(packet);
        GD.Print($"LEVEL scary potter usable seed spawn id={packet.Id} seed={seedId} pos=({topLeftX},{topLeftY}) " +
                 $"vel=({velocityX:F4},{velocityY:F4}) ground={groundY:F1}");
    }

    private void UpdateUsableSeedPackets()
    {
        for (var i = _usableSeedPackets.Count - 1; i >= 0; i--)
        {
            var packet = _usableSeedPackets[i];
            if (!packet.IsAlive)
            {
                _usableSeedPackets.RemoveAt(i);
                continue;
            }
            packet.Age++;
            if (packet.FadeTicks > 0)
            {
                packet.FadeTicks--;
                if (packet.FadeTicks <= 0)
                {
                    packet.IsAlive = false;
                    _usableSeedPackets.RemoveAt(i);
                }
                continue;
            }
            if (packet.Collected)
            {
                // Coin::UpdateCollected for COIN_USABLE_SEED_PACKET: only mDisappearCounter++.
                packet.DisappearCounter++;
                continue;
            }
            UpdateUsableSeedFall(packet);
        }
    }

    private void UpdateUsableSeedFall(UsableSeedPacketState packet)
    {
        // Coin::UpdateFall 484-606. Vasebreaker packets use COIN_MOTION_FROM_PLANT
        // (gravity 0.09, wall bounce, scale growth to 1); Raining Seeds packets use
        // COIN_MOTION_FROM_SKY_SLOW 324-328 (constant velY 0.33, velX 0, no bounce, scale 1
        // from CoinInitialize). Both share land -> DisappearCounter -> fade 15 ticks.
        if (packet.Y + packet.VelocityY < packet.GroundY)
        {
            packet.Y += packet.VelocityY;
            if (!packet.FromSky)
                packet.VelocityY += packet.CoinMotion ? 0.15f : 0.09f;
            packet.X += packet.VelocityX;
            if (!packet.FromSky)
            {
                const float boardWidth = 800f;
                const float packetWidth = 50f;
                if (packet.X > boardWidth - packetWidth)
                {
                    packet.X = boardWidth - packetWidth;
                    packet.VelocityX = -0.4f - (float)_rng.NextFloatRange(0.4);
                }
                else if (packet.X < 0f)
                {
                    packet.X = 0f;
                    packet.VelocityX = 0.4f + (float)_rng.NextFloatRange(0.4);
                }
            }
        }
        else
        {
            if (!packet.HitGround)
                packet.HitGround = true; // PlayGroundSound: no usable-seed sound
            packet.Y = packet.GroundY;
            packet.X = MathF.Round(packet.X);
            packet.DisappearCounter++;
            // Coin::GetDisappearTime 1498-1518: 1500 only for ScaryPotter/SlotMachine packets,
            // 750 for every other usable packet including Raining Seeds' sky drops.
            var disappearTicks = packet.FromSky
                ? RainingSeedsRules.DisappearTicks
                : VasebreakerRules.UsableSeedDisappearTicks;
            if (packet.DisappearCounter >= disappearTicks)
                packet.FadeTicks = VasebreakerRules.UsableSeedFadeTicks;
        }
        // Coin::UpdateFall 594-605: only COIN_MOTION_FROM_PLANT grows the 0.4 packet to 1.0.
        // COIN_MOTION_COIN (slot payouts) starts at scale 1 and has no growth pass.
        if (!packet.FromSky && !packet.CoinMotion && packet.Scale < 1f)
        {
            packet.Scale += 0.02f;
            if (packet.Scale > 1f) packet.Scale = 1f;
        }
    }

    public bool UsableSeedPacketHitTest(UsableSeedPacketState packet, Vector2 point) =>
        !packet.Collected && point.X >= packet.X && point.X < packet.X + SeedPacketLayout.Width &&
        point.Y >= packet.Y && point.Y < packet.Y + SeedPacketLayout.Height;

    /// <summary>Coin::MouseHitTest 1413-1460 + Coin::MouseDown 1386-1403 + Collect 1249-1260 for
    /// COIN_USABLE_SEED_PACKET: only with CURSOR_TYPE_NORMAL (we are called only then); newest
    /// matching packet wins. SOUND_SEEDLIFT, mark collected, cursor usable-seed in hand.</summary>
    public bool TryCollectUsableSeedAt(Vector2 position)
    {
        if (!UsableSeedPacketsActive || Phase != LevelPhase.Battle || _houseEntryActive) return false;
        if (_scaryPotterMalletState != 0) return false;
        if (_selectedCard >= 0 || _shovelSelected || UsableSeedInHand) return false;
        if (ScaryPotterDaveTalking) return false;
        for (var i = _usableSeedPackets.Count - 1; i >= 0; i--)
        {
            var packet = _usableSeedPackets[i];
            if (!packet.IsAlive || !UsableSeedPacketHitTest(packet, position)) continue;
            Audio.PlaySfx("seedlift.ogg", -3f); // PlayCollectSound SOUND_SEEDLIFT
            packet.Collected = true;
            packet.FadeTicks = 0;
            packet.GroundY = packet.Y;
            _scaryPotterUsableInHandId = packet.Id;
            LogResumeAction("useed", x: position.X, y: position.Y);
            GD.Print($"LEVEL scary potter usable seed clicked id={packet.Id} seed={packet.SeedId} " +
                     $"pos=({packet.X:F1},{packet.Y:F1}) tick={BattleTick}");
            return true;
        }
        return false;
    }

    /// <summary>Coin::DroppedUsableSeed 1374-1384 + RefreshSeedPacketFromCursor: un-collect; on
    /// the first drop clamp mDisappearCounter to 1200; timesDropped++.</summary>
    public void CancelUsableSeedSelection(bool playDrop = true)
    {
        if (_scaryPotterUsableInHandId < 0) return;
        var packet = _usableSeedPackets.FirstOrDefault(p => p.Id == _scaryPotterUsableInHandId);
        _scaryPotterUsableInHandId = -1;
        if (packet is null) return;
        packet.Collected = false;
        if (packet.TimesDropped == 0)
            packet.DisappearCounter = Math.Min(packet.DisappearCounter, VasebreakerRules.UsableSeedDropCounterCap);
        packet.TimesDropped++;
        if (playDrop) Audio.PlayCue("drop");
        GD.Print($"LEVEL scary potter usable seed dropped id={packet.Id} seed={packet.SeedId} counter={packet.DisappearCounter}");
    }

    /// <summary>v1.1.6 V116-saves: a left click outside the board or on non-plantable
    /// terrain drops the usable seed in hand directly (scene Board::MouseDownWithPlant).
    /// This changes packet Collected/TimesDropped/DisappearCounter and plays FOLEY_DROP,
    /// which consumes the shared board RNG; journal it so replay reproduces the drop and
    /// the subsequent cursor state. Other cancel paths (right click/ESC) already go through
    /// CancelBattleSelection's logged "cancel".</summary>
    public bool DropUsableSeedFromInput()
    {
        if (!UsableSeedInHand) return false;
        CancelUsableSeedSelection();
        LogResumeAction("useeddrop");
        return true;
    }

    public string UsableSeedInHandActorId
    {
        get
        {
            if (!UsableSeedInHand) return string.Empty;
            return Bridge.TryGetActorIdForSeed(
                (int)_usableSeedPackets.First(p => p.Id == _scaryPotterUsableInHandId).SeedIndex, out var actorId)
                ? actorId : string.Empty;
        }
    }

    public bool CanPlantUsableSeedAt(int gridX, int gridY)
    {
        if (!UsableSeedInHand || !TryResolveUsableSeedActor(UsableSeedInHandId, out _, out var actorId))
            return false;
        return CanPlantSeedAt(actorId, gridX, gridY);
    }

    private bool TryResolveUsableSeedActor(string seedId, out int seedIndex, out string actorId)
    {
        seedIndex = -1; actorId = string.Empty;
        var packet = _usableSeedPackets.FirstOrDefault(p => p.Id == _scaryPotterUsableInHandId);
        if (packet is null) return false;
        seedIndex = packet.SeedIndex;
        return Bridge.TryGetActorIdForSeed(packet.SeedIndex, out actorId);
    }

    /// <summary>Board::MouseDownWithPlant CURSOR_TYPE_PLANT_FROM_USABLE_COIN success branch
    /// 3868-3874: AddPlant at the clicked cell, the coin Die()s; no sun cost, no seed-bank
    /// recharge. Returns false when the cell is not plantable (cursor stays, as source).</summary>
    public bool TryPlantUsableSeedAt(int gridX, int gridY)
    {
        if (!UsableSeedInHand || Phase != LevelPhase.Battle) return false;
        if (!TryResolveUsableSeedActor(UsableSeedInHandId, out var seedIndex, out var actorId))
            return false;
        if (!CanPlantSeedAt(actorId, gridX, gridY))
            return false;
        var plantX = BoardGeometry.GridToPixelX(gridX);
        var rowY = BoardGeometry.GridToPixelY(0, gridY, Plan.Terrain);
        var leftFacing = _usableSeedPackets.Any(p => p.Id == _scaryPotterUsableInHandId &&
            string.Equals(p.SeedId, "LEFTPEATER", StringComparison.OrdinalIgnoreCase));
        var handle = Bridge.Spawn(new ActorSpawnRequest(actorId, plantX, rowY, gridY,
            true, false, string.Empty, Array.Empty<string>(), LeftFacingShooter: leftFacing));
        if (handle.Id == 0) return false;
        _plantHandles.Add(handle);
        _plantsPlaced++;
        var packet = _usableSeedPackets.FirstOrDefault(p => p.Id == _scaryPotterUsableInHandId);
        _scaryPotterUsableInHandId = -1;
        if (packet != null)
        {
            packet.IsAlive = false;
            packet.Collected = false;
            _usableSeedPackets.Remove(packet);
        }
        var plantedInPool = BoardGeometry.IsWaterRow(Plan.Terrain, gridY);
        Audio.PlayCue(plantedInPool ? "plant_water" : "plant_placed");
        LogResumeAction("uplant", a: gridX, b: gridY, c: seedIndex);
        if (plantedInPool)
        {
            SpawnPoolPlantingParticle(plantX + 41f, rowY + 74f, gridY);
        }
        else
        {
            _plantingParticles.Spawn(plantX + 41f, rowY + 74f, gridY);
        }
        OnPlantPlaced();
        ClearBoardAdvice();
        GD.Print($"LEVEL scary potter planted usable seed={UsableSeedInHandId} actor={actorId} grid=({gridX},{gridY}) " +
                 $"plants={_plantsPlaced} sun={_battleSun}");
        return true;
    }

    // ---- pot zombie spawn (AddZombieInRow) ------------------------------------------------
    private void SpawnScaryPotZombie(ScaryPotRuntime pot, int potPixelX)
    {
        if (!Bridge.TryGetActorIdForZombie(pot.ZombieTypeIndex, out var actorId))
        {
            GD.PrintErr($"LEVEL scary potter unknown zombie type index={pot.ZombieTypeIndex}");
            return;
        }
        var y = GetRowYForRow(Plan, pot.Row);
        var handle = SpawnZombieActor(new ActorSpawnRequest(actorId, 0f, y, pot.Row, true, false,
            string.Empty, Array.Empty<string>(), RollInitializeSpawnX: true));
        if (handle.Id == 0) return;
        _scaryPotterSpawnedZombies++;
        // AddZombieInRow(...)->mPosX = aXPos (Challenge 3884): the Initialize x roll above is
        // consumed first and then overridden by the pot's grid X.
        if (Bridge is ActorSceneBridge scene && scene.TryGetActorState(handle.Id) is { } state)
        {
            state.X = potPixelX;
            scene.ResyncSpawnedActorAfterStateOverride(handle.Id);
        }
        GD.Print($"LEVEL scary potter zombie spawn handle={handle.Id} actor={actorId} row={pot.Row} x={potPixelX} " +
                 $"tick={BattleTick}");
    }

    // ---- Jack in the box chain -------------------------------------------------------------
    /// <summary>Challenge::ScaryPotterJackExplode 3927-3941. Source uses
    /// PixelToGridX(thePosX,thePosY)/PixelToGridY then GridInRange(...,1,1) and iterates
    /// mGridItems in creation order opening every live pot in that 3x3 block.</summary>
    public void ScaryPotterJackExplode(float centerX, float centerY)
    {
        if (!ScaryPotterActive) return;
        var centerColumn = BoardGeometry.PixelToGridX((int)MathF.Floor(centerX));
        var centerRow = BoardGeometry.PixelToGridY((int)MathF.Floor(centerX), (int)MathF.Floor(centerY),
            Plan.Terrain, Plan.Rows);
        if (centerColumn < 0 || centerRow < 0) return;
        var snapshot = _scaryPots.ToArray();
        var opened = 0;
        foreach (var pot in snapshot)
        {
            if (!pot.IsAlive) continue;
            if (!VasebreakerRules.InJackExplosionRange(pot.Column, pot.Row, centerColumn, centerRow)) continue;
            if (ScaryPotterOpenPot(pot)) opened++;
        }
        GD.Print($"LEVEL scary potter JackExplode center=({centerColumn},{centerRow}) opened={opened} tick={BattleTick}");
    }

    // ---- RAKE (optional store item; ALL levels after Round8) -------------------------------
    private bool _rakeLawnItemsPlaced;

    /// <summary>Round8 CutScene::PlaceLawnItems 594-612 mPlacedLawnItems: one-shot per board.
    /// Original order is AddFlowerPots then PlaceRake (mowers were already initialised).</summary>
    private void EnsureCutSceneRakePlaced()
    {
        if (_rakeLawnItemsPlaced) return;
        _rakeLawnItemsPlaced = true;
        PlaceRoofFlowerPots();
        PlaceRake();
    }

    /// <summary>Source Board::StageHasZombieWalkInFromRight 8744-8758 for the modes this port
    /// implements. Whack-a-zombie and ScaryPotter return false; FinalBoss/IZombie/Squirrel/
    /// ice/zen/tree/zombiquarium modes are not ported. Wall-nut Bowling is NOT in that list
    /// and is therefore allowed (its other exclusions are different game modes).</summary>
    private bool StageHasZombieWalkInFromRight =>
        !WhackAZombieActive && !ScaryPotterActive;

    /// <summary>Source PlaceRake row loop: for aRow 0..MAX_GRID_SIZE_Y-1, only aRow != 5 and
    /// mPlantRow[aRow]==PLANTROW_NORMAL get weight 1. Source Board::PickBackground 1024-1038
    /// makes rows 0..4 all NORMAL except the first-time Adventure dirt exclusions on levels
    /// 1..3 (the port carries them in Plan.PlayableRows). Pool/fog rows 2,3 are POOL, never
    /// NORMAL. On an AdventureFinished profile IsFirstTimeAdventureMode is false, so the
    /// dirt exclusions no longer apply: all non-water rows below row5 are NORMAL.</summary>
    private List<int> RakeNormalPlantRows()
    {
        var rows = new List<int>();
        // LawnApp::IsFirstTimeAdventureMode 2539-2542 (Board::PickBackground 1024-1038): only a
        // real first-time adventure level applies the dirt exclusions; ScaryPotter clones inherited
        // type=adventure from their base JSON but are not Adventure Mode.
        var firstTimeAdventureDirtRules = IsFirstTimeAdventureMode;
        for (var row = 0; row < BoardGeometry.MaxRows; row++)
        {
            if (row == 5 || row >= Plan.Rows) continue;
            if (BoardGeometry.IsWaterRow(Plan.Terrain, row)) continue;
            if (firstTimeAdventureDirtRules && !Plan.PlayableRows.Contains(row)) continue;
            rows.Add(row);
        }
        return rows;
    }

    /// <summary>Board::PlaceRake 1564-1614 for EVERY level (Round8).
    /// No charge => return without touching RNG. ScaryPotter: gridX starts 7 and is pulled to
    /// each live pot's mGridX-1 (col>0); otherwise StageHasZombieWalkInFromRight (and the
    /// BEGHOULED/BOBSLED modes, not in this port) gate and gridX=7. Row is one equal-weight
    /// PvzpPickFromWeightedArray draw over mPlantRow==NORMAL rows (0..4 for 4-5; 1-1
    /// first-time only row2; pool/fog 0,1,4,5; roof 0..4). Then charge--, create
    /// GRIDITEM_RAKE with state ATTRACTING(26). Consumes exactly one Rnd(total) draw; skipped
    /// entirely when no charge or no eligible row.</summary>
    private void PlaceRake()
    {
        if (_scaryPotterRakeCharges <= 0) return;
        var gridX = 7;
        if (ScaryPotterActive)
        {
            foreach (var pot in _scaryPots)
            {
                if (!pot.IsAlive) continue;
                if (pot.Column <= gridX && pot.Column > 0) gridX = pot.Column - 1;
            }
            if (gridX < 0 || gridX >= BoardGeometry.Columns) return;
        }
        else if (!StageHasZombieWalkInFromRight)
        {
            return;
        }
        var rows = RakeNormalPlantRows();
        if (rows.Count == 0) return;
        var weights = new int[rows.Count];
        for (var i = 0; i < weights.Length; i++) weights[i] = 1;
        var pick = VasebreakerRules.PickWeightedIndex(weights, _rng);
        if (pick < 0 || pick >= rows.Count) return;
        var row = rows[pick];
        _scaryPotterRakeCharges--;
        ScaryPotterRakeChargesUsed++;
        _scaryPotterRakes.Add(new ScaryPotterRakeState { Column = gridX, Row = row, Phase = ScaryPotterRakePhase.Attracting });
        GD.Print($"LEVEL rake placed grid=({gridX},{row}) chargesLeft={_scaryPotterRakeCharges} " +
                 $"scaryPotter={ScaryPotterActive} tick={BattleTick} phase={Phase}");
    }

    /// <summary>Source Board::PickRowForNewZombie 2574-2583 first branch: GetRake() first live
    /// rake, state==ATTRACTING and RowCanHaveZombieType(rake.mGridY, theZombieType) => state
    /// WAITING, PvzpUpdateSmoothArrayPick(mRowPickingArray,...,rake row), return rake row.
    /// No random draw on this branch. The caller must not also call _rowPicker.Pick.</summary>
    private bool TryTakeRakeAttractedRow(ActorDefinition zombieDefinition, int waveIndex, out int row)
    {
        row = -1;
        ScaryPotterRakeState? firstAlive = null;
        foreach (var candidate in _scaryPotterRakes)
        {
            if (!candidate.IsAlive) continue;
            firstAlive = candidate;
            break;
        }
        if (firstAlive is null || firstAlive.Phase != ScaryPotterRakePhase.Attracting) return false;
        if (!RowCanHaveZombieType(zombieDefinition, firstAlive.Row, waveIndex)) return false;
        firstAlive.Phase = ScaryPotterRakePhase.Waiting;
        row = _rowPicker.PickByRakeAttraction(firstAlive.Row);
        GD.Print($"LEVEL rake ATTRACTING->WAITING pulls zombie row={row} wave={waveIndex + 1} tick={BattleTick}");
        return true;
    }

    public int ScaryPotterRakeCharges
    {
        get => _scaryPotterRakeCharges;
        set => _scaryPotterRakeCharges = Math.Max(0, value);
    }
    /// <summary>profile.StorePurchases["RAKE"] at level start (snapshot replay uses this).</summary>
    public int ScaryPotterRakeChargesAtStart => _scaryPotterRakeChargesAtStart;
    /// <summary>Number of charges consumed by Board::PlaceRake in this run (persisted once by LevelScene).</summary>
    public int ScaryPotterRakeChargesUsed { get; private set; }

    /// <summary>GridItem::Update → Reanimation::Update then GridItem::UpdateRake (613-644).
    /// Called from LevelRuntime.Step BEFORE Bridge.Tick, i.e. where Board::Update calls
    /// UpdateGridItems() before UpdateGame (Board.cpp 5811-5815); the previous approximation
    /// ran it after the zombies moved and used a counter==40 proxy for the 0.8s anim event.
    /// Each alive rake does exactly one ScaryPotterRakeRules.Tick per board update. A found
    /// target is any live zombie snapshot passing GridItem::RakeFindZombie's exact gates:
    /// z.IsAlive covers !mDead && !IsDeadOrDying; EffectedByDamage(DamageRangeFlags.Ground)
    /// covers EffectedByDamage(1U); row equality; and the source GetRectOverlap is a horizontal
    /// min(right)-max(left) test (Board.cpp 9019-9023), not a vertical box test.</summary>
    private void UpdateScaryPotterRakes()
    {
        if (_scaryPotterRakes.Count == 0) return;
        var combat = Bridge as IActorCombatBridge;
        foreach (var rake in _scaryPotterRakes)
        {
            if (!rake.IsAlive) continue;
            ActorSnapshot? target = null;
            if (combat != null)
            {
                var snapshots = combat.SnapshotActors();
                target = FindRakeZombie(snapshots, rake);
            }
            var step = ScaryPotterRakeRules.Tick(rake, target != null);
            if (step.Triggered)
            {
                Audio.PlayCue("swing");
                GD.Print($"LEVEL scary potter rake TRIGGERED grid=({rake.Column},{rake.Row}) tick={BattleTick} " +
                         $"counter={rake.Counter} animRate={rake.AnimRate}");
            }
            if (step.HitLanded)
            {
                if (target is { } hit)
                    combat?.ApplyDamageToActor(hit.Handle, ScaryPotterRakeRules.HitDamage, DamageKind.Normal);
                Audio.PlayCue("bonk");
                GD.Print($"LEVEL scary potter rake HIT grid=({rake.Column},{rake.Row}) tick={BattleTick} " +
                         $"animTime={rake.AnimTime:R} last={rake.LastAnimTime:R} counter={rake.Counter} " +
                         $"target={(target is { } t2 ? t2.Handle.ToString() : "none")}");
            }
            if (step.Died)
                GD.Print($"LEVEL scary potter rake DIE grid=({rake.Column},{rake.Row}) tick={BattleTick} counter=0");
        }
        _scaryPotterRakes.RemoveAll(r => !r.IsAlive);
    }

    private ActorSnapshot? FindRakeZombie(IReadOnlyList<ActorSnapshot> snapshots, ScaryPotterRakeState rake)
    {
        var rakeX = BoardGeometry.GridToPixelX(rake.Column);
        foreach (var z in snapshots)
        {
            // GridItem::RakeFindZombie 592-611 600: !IsDeadOrDying && !IsBobsledTeamWithSled()
            // && mRow==mGridY && EffectedByDamage(1U) before the horizontal GetRectOverlap.
            // Round9 R4-D1: the Bobsled LEADER is Phase=Walking and passes EffectedByDamage
            // (Ground) with its -50..275 sled Body; ActorSnapshot.IsBobsledTeamWithSled mirrors
            // ActorInstance.IsBobsledTeamWithSled (whole team while the sled exists) so the
            // leader and every sled follower are skipped exactly like the source.
            if (!ScaryPotterRakeRules.IsRakeFindZombieCandidate(z.IsZombie, z.IsAlive, z.IsBobsledTeamWithSled,
                    z.Row, rake.Row, z.EffectedByDamage(DamageRangeFlags.Ground)))
                continue;
            if (ScaryPotterRakeRules.RakeRectOverlapsZombie(rakeX, z.X, z.Body.Left, z.Body.Width))
                return z;
        }
        return null;
    }

    // ---- particles --------------------------------------------------------------------------
    private void SpawnScaryPotterShatterParticle(string particleId, float x, float y)
    {
        if (!ParticleCatalog.TryGet(particleId, out var definition))
        {
            GD.PushWarning($"LEVEL scary potter particle '{particleId}' missing from ParticleCatalog");
            return;
        }
        var seed = unchecked((uint)(BattleTick + 1) * 2654435761u ^ (uint)_scaryPotterShatterSpawnCount * 2246822519u ^ 0x56415345u);
        _scaryPotterShatterParticles.Add(new ParticleEffectState(definition, x, y, seed));
        _scaryPotterShatterSpawnCount++;
    }

    private void AdvanceScaryPotterShatterParticles()
    {
        for (var i = _scaryPotterShatterParticles.Count - 1; i >= 0; i--)
        {
            var state = _scaryPotterShatterParticles[i];
            if (!state.HasPresentedFirstFrame) continue;
            state.Step();
            if (state.Finished) _scaryPotterShatterParticles.RemoveAt(i);
        }
    }

    /// <summary>Challenge::SpawnLevelAward/PuzzleNextStageClear AddTodParticle(400,300,
    /// RENDER_LAYER_TOP, PARTICLE_SCREEN_FLASH): dedicated top-level flash list (drawn by the
    /// scene PuzzleScreenFlashParticles layer above every actor, below HUD), NOT the
    /// RENDER_LAYER_GROUND VaseShatter shard list. Advanced once per Battle tick by
    /// AdvancePuzzleScreenFlashes().</summary>
    private void SpawnScaryPotterScreenFlash()
    {
        if (!ParticleCatalog.TryGet("screen_flash", out var definition)) return;
        _puzzleScreenFlashes.Add(new ParticleEffectState(definition, 400f, 300f,
            unchecked((uint)BattleTick * 2654435761u ^ 0x53435246u)));
        PuzzleScreenFlashSpawnCount++;
    }
}
