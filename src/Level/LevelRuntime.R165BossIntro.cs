using Godot;

namespace PVZGodotZP.Level;

/// <summary>R165 B3: CutScene::StartLevelIntro / AnimateBoard final-boss intro timeline.
///   * CutScene.cpp 790-797 + 828-834: final boss adventure (non-restart) sets
///     mCrazyDaveDialogStart=2300; mCrazyDaveTime = (TimeEarlyDaveLeaveEnd - TimePanRightStart)
///     + 4000 for IsFinalBossLevel&amp;&amp;IsAdventureMode.
///   * CutScene.cpp 848: mBossTime=4000 for IsFinalBossLevel.
///   * CutScene.cpp 1270-1277: PlayBossEnter at TimeReadySetPlantStart + mLawnMowerTime + mCrazyDaveTime.
///   * CutScene.cpp 1280-1283: StartGameMusic at aTimeSeedBankOnStart (conveyor level:
///     TimeSeedBankOnStart + (mBossTime - TimeSeedChoserSlideOnStart + TimePanLeftEnd) + mCrazyDaveTime).
///   * CutScene.cpp 1286-1294: ReadySetPlant at ...+ mBossTime; final boss does not fade the music.
///   * CutScene.cpp 1419: cutscene end adds mBossTime (battle start moves 4000 later).
/// </summary>
public sealed partial class LevelRuntime
{
    /// <summary>CutScene constants: mBossTime=4000, TimeSeedBankOnStart=4000, TimePanLeftEnd=6000.</summary>
    public const int BossIntroTimeTicks = 4000;
    private int _bossIntroTicks;
    private int _bossEnterTick;
    private bool _bossEnteredDuringIntro;
    private bool _introBossMusicStarted;

    public int BossIntroTicks => _bossIntroTicks;
    public int BossEnterTick => _bossEnterTick;
    public bool BossEnteredDuringIntro => _bossEnteredDuringIntro;
    public bool IntroBossMusicStarted => _introBossMusicStarted;
    /// <summary>aTimeSeedBankOnStart for a conveyor-boss level: 4000 + (mBossTime - 4000 + 6000) + mCrazyDaveTime.</summary>
    public int IntroBossMusicTick => 4000 + (_bossIntroTicks - 4000 + 6000) + _daveShiftTicks; // = 4000 + 6000 + shift
    /// <summary>CutScene 828-834: finished/first-time final boss adds 4000 to mCrazyDaveTime.</summary>
    public int BossDaveExtraTicks => IsBossLevelActive ? 4000 : 0;

    private void AdvanceBossIntroTimeline()
    {
        if (!IsBossLevelActive)
            return;
        // CutScene.cpp 1280: boss BGM starts at aTimeSeedBankOnStart (before ReadySetPlant).
        if (!_introBossMusicStarted && TimelineTick >= IntroBossMusicTick &&
            Phase is LevelPhase.Intro or LevelPhase.LawnLay or LevelPhase.ReadySetPlant)
        {
            _introBossMusicStarted = true;
            var music = Definition.Music;
            if (!ResumeAudioSilent)
            {
                // 1051 Music::MakeSureMusicIsPlaying at aTimeSeedBankOnStart hard-stops all
                // music before FINAL_BOSS. Clear any pending 1.5s preview fade held for Ready,
                // so the Dave theme tail never overlaps the new Brainiac theme.
                Audio.StopMusicNow(0f);
                Audio.PlayLevelMusic(music.Track, music.LoopOffsetSeconds, (float)music.VolumeDb, 0.5f);
            }
            GD.Print($"LEVEL boss intro music tick={TimelineTick} track={music.Track} loopOffset={music.LoopOffsetSeconds:F6}");
        }
        // CutScene.cpp 1270-1277: PlayBossEnter -> Challenge::PlayBossEnter -> AddZombie(ZOMBIE_BOSS, 0).
        if (!_bossEnteredDuringIntro && TimelineTick >= _bossEnterTick && _bossEnterTick > 0 &&
            Phase is LevelPhase.Intro or LevelPhase.LawnLay or LevelPhase.ReadySetPlant)
        {
            _bossEnteredDuringIntro = true;
            InitializeBossBattle();
            GD.Print($"LEVEL boss enter tick={TimelineTick} (TimeReadySetPlantStart+mower+mCrazyDaveTime) handle={_bossHandle} phase={Phase}");
        }
    }
}
