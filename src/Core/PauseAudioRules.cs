namespace PVZGodotZP.Core;

/// <summary>
/// r141 review6 N-02: Board::Pause 4687-4691 calls GamePause/GameMusicPause only when
/// !thePause || mApp->mGameScene != SCENE_LEVEL_INTRO. Entering pause during the intro
/// leaves music and FOLEYFLAGS_MUTE_ON_PAUSE voices running; leaving that pause calls both
/// with false, which are no-ops because their paused state was never set. This port models
/// the whole Intro pause with one bypass flag held by LevelScene.SetPaused and read by
/// AudioDirector.SyncTreePause (music StreamPaused and SyncFoleyPauseState).
/// </summary>
public static class PauseAudioRules
{
    /// <summary>True when the tree pause must be mirrored into GamePause/Foley pause state.</summary>
    public static bool ShouldApplyPauseAudio(bool treePaused, bool introPauseBypass) =>
        treePaused && !introPauseBypass;

    /// <summary>True when SyncTreePause should PauseMusic(true); Almanac music guard or Intro bypass wins.</summary>
    public static bool ShouldPauseMusic(bool treePaused, bool musicKeepsPlayingInTreePause, bool introPauseBypass) =>
        treePaused && !musicKeepsPlayingInTreePause && !introPauseBypass;
}
