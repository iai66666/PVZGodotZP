namespace PVZGodotZP.Level;

/// <summary>v1.0.29: credits ESC-pause music latch assertions. The dialog latch lives in
/// AudioDirector (SetDialogMusicPause / _dialogMusicPause) and is consumed by SyncTreePause;
/// Credits wires it in PauseCredits/ResumeCredits/RequestMainMenu/ReplayMovie/_ExitTree
/// (validated end-to-end by the real-1x pauseaudio probe, see docs/evidence/v1.0.29).</summary>
public partial class LevelScene
{
    private void RunAudioPauseSelfTests()
    {
        Check("v1.0.29 B36 dialog music latch rule: latch dominates all tree/guard combos; clearing falls back to tree pause",
            PVZGodotZP.UI.Audio.AudioDirector.SelfTestDialogMusicPauseLatch());
        var dir = PVZGodotZP.UI.Audio.AudioDirector.Instance;
        var stateOk = false;
        if (dir != null)
        {
            var guardBefore = dir.MusicKeepsPlayingInTreePause;
            try
            {
                dir.SetDialogMusicPause(false);
                var off0 = !dir.DialogMusicPause;
                dir.SetDialogMusicPause(true);
                var on1 = dir.DialogMusicPause;
                dir.SetDialogMusicPause(true); // idempotent
                var on2 = dir.DialogMusicPause;
                dir.SetDialogMusicPause(false);
                var off1 = !dir.DialogMusicPause;
                stateOk = off0 && on1 && on2 && off1 && dir.MusicKeepsPlayingInTreePause == guardBefore;
            }
            finally
            {
                dir.SetDialogMusicPause(false);
            }
        }
        Check("v1.0.29 B36 dialog music latch state: set/clear idempotent, clears cleanly, Almanac guard untouched", stateOk);
    }
}
