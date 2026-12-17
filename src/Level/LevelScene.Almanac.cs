using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

/// <summary>r67-almanac: battle-side persistence of the zombie seen/defeated set.
/// The original gZombieDefeated[] is session-only; per the r67 task it is persisted in
/// UserProfile.SeenZombies. The runtime enqueues the legacy zombie id from the same unfiltered
/// IActorHost.ZombieLootRequested hook point that mirrors Zombie::DropLoot's
/// AlmanacPlayerDefeatedZombie call; this partial drains the queue once per frame.
/// r86: also hosts the in-level Suburban Almanac dialog shared by AwardScreen VIEW ALMANAC
/// and the SeedChooser ALMANAC button (one AlmanacLauncher, same AlmanacOverlay/data).</summary>
public partial class LevelScene
{
    private readonly HashSet<string> _almanacDefeatedThisSession = new(StringComparer.OrdinalIgnoreCase);
    private AlmanacLauncher? _almanacLauncher;
    private bool _inLevelAlmanacOpen;
    private bool _almanacOverlayOwnsTreePause;
    private Action? _afterInLevelAlmanacClosed;
    private string _inLevelAlmanacSource = string.Empty;

    /// <summary>True while the in-level Almanac dialog owns input and freezes the board.</summary>
    public bool IsInLevelAlmanacOpen => _inLevelAlmanacOpen;
    public AlmanacOverlay? ActiveInLevelAlmanac => _almanacLauncher?.Overlay;

    private void DrainAlmanacDefeats()
    {
        while (_runtime.TryDequeueAlmanacDefeatedZombie(out var zombieId))
        {
            if (!_almanacDefeatedThisSession.Add(zombieId))
                continue;
            if (_selfTest)
                continue;
            try
            {
                UserProfileStore.RecordZombieSeen(zombieId);
            }
            catch (Exception exception)
            {
                GD.PrintErr($"ALMANAC seen zombie persist failed id={zombieId}: {exception.Message}");
            }
        }
    }

    // ------------------------------------------------------------------ r86 in-level Almanac

    private static bool ProfileCanShowAlmanac(UserProfile? profile) =>
        AlmanacLauncher.IsUnlocked(profile);

    /// <summary>Live CanShowAlmanac(profile.Level, profile.AdventureFinished) for the chooser button.</summary>
    private bool IsChooserAlmanacUnlockedNow()
    {
        try
        {
            return ProfileCanShowAlmanac(UserProfileStore.LoadOrCreate());
        }
        catch (Exception exception)
        {
            GD.PushWarning($"ALMANAC chooser unlock read failed: {exception.Message}");
            return false;
        }
    }

    /// <summary>
    /// Opens the shared in-level Almanac overlay. The board clock is frozen (runtime ticks +
    /// scene tree pause so ReanimPlayers and the chooser previews stop; AudioDirector pauses
    /// and resumes the music stream with the tree pause). Esc belongs to the overlay while it
    /// is open; <paramref name="onClosed"/> runs after the board/input state is restored.
    /// </summary>
    private bool OpenInLevelAlmanac(string source, Action? onClosed = null)
    {
        if (_inLevelAlmanacOpen || _notMigrated || _almanacLauncher?.IsOpen == true)
            return false;
        UserProfile profile;
        try
        {
            profile = UserProfileStore.LoadOrCreate();
        }
        catch (Exception exception)
        {
            GD.PushWarning($"ALMANAC host profile read failed: {exception.Message}");
            return false;
        }
        if (!ProfileCanShowAlmanac(profile))
        {
            GD.Print($"LEVEL almanac open refused (locked) source={source} level={profile.Level}");
            return false;
        }
        _almanacLauncher ??= new AlmanacLauncher(this);
        _almanacLauncher.PlayCue = cue =>
        {
            if (cue == "grave")
                _audio.PlaySfx("gravebutton.ogg", -6f);
            else
                _audio.PlaySfx("tap.ogg", -8f);
        };
        _afterInLevelAlmanacClosed = onClosed;
        _inLevelAlmanacSource = source;
        if (!_almanacLauncher.Open(profile, profile.Language, OnInLevelAlmanacClosed))
        {
            _afterInLevelAlmanacClosed = null;
            _inLevelAlmanacSource = string.Empty;
            GD.PushWarning($"LEVEL almanac open failed source={source}");
            return false;
        }
        _inLevelAlmanacOpen = true;
        _almanacOverlayOwnsTreePause = !GetTree().Paused;
        if (_almanacOverlayOwnsTreePause)
        {
            _treePaused = true;
            GetTree().Paused = true;
        }
        // The real in-level dialog has opened: the main-menu first-run auto popup is a fallback
        // only (old saves / AwardScreen left via another route). Consume the one-time flag so
        // returning to the main menu cannot show the same Almanac a second time.
        ConsumeAlmanacPopupPending();
        GD.Print($"LEVEL almanac OPEN source={source} phase={_runtime.Phase} level={profile.Level} " +
                 $"treePaused={GetTree().Paused} probe={_almanacOverlayOwnsTreePause}");
        _pauseLayer?.QueueRedraw();
        _pauseTextLayer?.QueueRedraw();
        return true;
    }

    private void ConsumeAlmanacPopupPending()
    {
        try
        {
            var fresh = UserProfileStore.LoadOrCreate();
            if (!fresh.AlmanacPopupPending)
                return;
            fresh.AlmanacPopupPending = false;
            UserProfileStore.Save(fresh);
            GD.Print("LEVEL almanac consumed AlmanacPopupPending fallback flag");
        }
        catch (Exception exception)
        {
            GD.PushWarning($"ALMANAC pending consume failed: {exception.Message}");
        }
    }

    private void OnInLevelAlmanacClosed()
    {
        if (!_inLevelAlmanacOpen && _afterInLevelAlmanacClosed == null)
            return;
        _inLevelAlmanacOpen = false;
        if (_almanacOverlayOwnsTreePause)
        {
            _almanacOverlayOwnsTreePause = false;
            _treePaused = false;
            GetTree().Paused = false;
        }
        var after = _afterInLevelAlmanacClosed;
        _afterInLevelAlmanacClosed = null;
        var source = _inLevelAlmanacSource;
        _inLevelAlmanacSource = string.Empty;
        if (_runtime?.Phase == LevelPhase.Chooser)
        {
            RefreshChooserAlmanacUnlock();
            EnsureChooserMusicAfterAlmanac();
        }
        _pauseLayer?.QueueRedraw();
        _pauseTextLayer?.QueueRedraw();
        GD.Print($"LEVEL almanac CLOSED source={source} phase={_runtime?.Phase} treePaused={GetTree().Paused}");
        after?.Invoke();
    }

    /// <summary>
    /// SeedChooserScreen_Almanac: DoAlmanacDialog()-&gt;WaitForResult(true); when the dialog
    /// closes the original calls MakeSureMusicIsPlaying(MUSIC_TUNE_CHOOSE_YOUR_SEEDS). The
    /// tree-pause watcher in AudioDirector already resumes the paused stream; if the track was
    /// not the chooser preview (or had been dropped) start the same data-driven preview tune
    /// that DaveLeave starts when the chooser opens.
    /// </summary>
    private void EnsureChooserMusicAfterAlmanac()
    {
        if (_runtime == null || _runtime.Phase != LevelPhase.Chooser ||
            !_runtime.ChooseSeedsOnCurrentLevel())
            return;
        if (string.Equals(_audio.LastMusicTrack, "chooseyourseeds", StringComparison.OrdinalIgnoreCase))
        {
            GD.Print($"LEVEL almanac closed chooser music resumes track={_audio.LastMusicTrack} " +
                     $"held={_audio.PreviewMusicHeld} tick={_runtime.TimelineTick}");
            return;
        }
        var music = _definition.Intro?.Music;
        var defaults = new LevelPreviewMusicDefinition();
        var loopOffset = music?.LoopOffsetSeconds ?? defaults.LoopOffsetSeconds;
        var volumeDb = (float)(music?.VolumeDb ?? defaults.VolumeDb);
        var fadeSeconds = (music?.FadeInTicks ?? defaults.FadeInTicks) / 1000f;
        var ready = _definition.ReadySetPlant is { Enabled: true } readySet ? readySet : null;
        _audio.PlayPreviewMusic("chooseyourseeds", loopOffset, volumeDb, fadeSeconds, 0.0,
            holdStopUntilReady: ready != null, readyCue: ready?.Cue ?? string.Empty);
        GD.Print($"LEVEL almanac closed chooser music restored track=chooseyourseeds " +
                 $"tick={_runtime.TimelineTick}");
    }
}
