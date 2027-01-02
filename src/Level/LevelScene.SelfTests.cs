using System.Globalization;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Core.ZenGarden;
using PVZGodotZP.Data;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Combat;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.Level;

public partial class LevelScene
{
    // ---------------------------------------------------------------------
    // Verification
    // ---------------------------------------------------------------------
    private void Check(string name, bool ok)
    {
        if (ok)
        {
            _selftestPasses++;
            GD.Print($"LEVEL SELFTEST PASS {name}");
        }
        else
        {
            _selftestFailures++;
            GD.PrintErr($"LEVEL SELFTEST FAIL {name}");
        }
    }

    // r22-wavetiming: original Board::UpdateZombieSpawning takes the normal-health/countdown
    // branch after SpawnZombieWave whenever the just-incremented current-wave index is NOT
    // flagged (including the final wave, whose out-of-range successor is not a flag wave).
    private bool NormalNextWaveCounterOk(int healthStart, int threshold, int countdown, int countdownStart)
    {
        var waves = _plan.Waves;
        var normal = waves.Points?.NormalCountdown ?? 2500;
        var range = Math.Max(1, waves.Points?.CountdownRandomRange ?? 600);
        if (healthStart <= 0 || countdown < normal || countdown >= normal + range || countdownStart != countdown)
            return false;
        var minThreshold = (int)(healthStart * waves.HealthMinFraction);
        var maxThreshold = (int)(healthStart * waves.HealthMaxFraction) + 1;
        return threshold >= minThreshold && threshold <= maxThreshold;
    }

    private void RunSelfTest12()
    {
        GD.Print("LEVEL SELFTEST12 begin");
        var previousProfile = System.Environment.GetEnvironmentVariable("PVZ_PROFILE_PATH");
        var selftestProfilePath = Path.Combine(Path.GetTempPath(), $"pvz-level-selftest12-{System.Environment.ProcessId}.json");
        // Seed the exact profile 1-1 completion persists: Level=2, Unlocks=[SUNFLOWER].
        // The legacy single-profile JSON is accepted by UserProfileStore.LoadOrCreate.
        File.WriteAllText(selftestProfilePath,
            "{\"Name\":\"Player\",\"Language\":\"zh-Hans\",\"Level\":2,\"Unlocks\":[\"SUNFLOWER\"]}");
        System.Environment.SetEnvironmentVariable("PVZ_PROFILE_PATH", selftestProfilePath);
        // Policy snapshot is read when the runtime is built; rebuild with the seeded profile.
        RebuildActorsAndRuntime();

        Check("12 definition is schema v3 id=1-2", _definition.SchemaVersion == 3 && _definition.Id == "1-2");
        Check("12 first-time terrain: rows1..3 only, 5 logical rows",
            _plan.Rows == 5 && _plan.PlayableRows.SequenceEqual(new[] { 1, 2, 3 }));
        Check("12 starts with 50 sun and two runtime-composed packets from source plant reanims (no baked CN packets)",
            _plan.StartingSun == 50 && _definition.StartingSun == 50 &&
            _plan.Cards.Select(card => card.SeedId).SequenceEqual(new[] { "PEASHOOTER", "SUNFLOWER" }) &&
            _definition.SeedBank.Capacity == 10 &&
            _definition.Presentation!.SeedBankSlots == 2 && BankSlotCount() == 6 && // r111: 6-slot bank always laid out
            _definition.Ui!.CardPackets.Count == 0 &&
            _packetRenderer.IsReady("PEASHOOTER") && _packetRenderer.IsReady("SUNFLOWER") &&
            _packetRenderer.CachedArt["PEASHOOTER"].BodyDefinition == "PeaShooterSingle" &&
            _packetRenderer.CachedArt["PEASHOOTER"].BodyAnimation == "anim_idle" &&
            _packetRenderer.CachedArt["PEASHOOTER"].BodyAnimTime == 0f &&
            _packetRenderer.CachedArt["SUNFLOWER"].BodyDefinition == "SunFlower" &&
            _packetRenderer.CachedArt["SUNFLOWER"].BodyAnimation == "anim_idle" &&
            Math.Abs(_packetRenderer.CachedArt["SUNFLOWER"].BodyAnimTime - 0.15f) < 1e-6f &&
            Math.Abs(_packetRenderer.CachedArt["SUNFLOWER"].BodyFramePosition - 3.6f) < 0.001f &&
            _packetRenderer.FindCost("PEASHOOTER") == 100 && _packetRenderer.FindCost("SUNFLOWER") == 50);
        Check("12 nextLevel=1-3 and reward kind=seed seedId=CHERRY_BOMB seeds=[CHERRY_BOMB]",
            _definition.NextLevel == "1-3" &&
            _definition.Reward is { Kind: "seed", SeedId: "CHERRY_BOMB" } &&
            _definition.Reward.Seeds.SequenceEqual(new[] { "CHERRY_BOMB" }) &&
            _definition.Reward.EffectiveAwardMusic == "zen_garden");
        Check("12 no chooser on fresh progress; 1051 first-run ReadySetPlant gated off (replay keeps 1830); 1051 level2 tutorial data",
            _definition.Chooser == null && _definition.ReadySetPlant is { Enabled: true, FirstAdventureEnabled: false } ready12 &&
            ready12.DurationTicks == 1830 && ready12.Cue == "readysetplant.ogg" &&
            ready12.BannerReady == "StartReady.png" && ready12.BannerSet == "StartSet.png" &&
            ready12.BannerPlant == "StartPlant.png" &&
            _runtime.ChooserDecision is
            {
                Policy: SeedChooserPolicyKind.UnlockCount, ShowChooser: false, AvailableCount: 2,
                EffectiveCapacity: 6, Required: 0, Purchases: 0,
            } &&
            _runtime.AutoCardSeedIds.SequenceEqual(new[] { "PEASHOOTER", "SUNFLOWER" }) &&
            !_runtime.ChooserEnabled && !_runtime.ReadySetPlantEnabled &&
            LevelRuntime.IsReadySetPlantActive(ready12, firstTimeAdventure: true) == false &&
            LevelRuntime.IsReadySetPlantActive(ready12, firstTimeAdventure: false) &&
            _definition.Tutorial is { Enabled: true, Kind: "level2", InitialState: 5 } tutorial12 &&
            tutorial12.SunflowersToComplete == 3 && tutorial12.SunflowerPacketSlot == 1 &&
            tutorial12.StartAdvice is { AdviceKey: "ADVICE_PLANT_SUNFLOWER1", MessageStyle: "TutorialLevel2" } &&
            tutorial12.StartTimerTicks == 500 &&
            tutorial12.TimerAdvice is { AdviceKey: "ADVICE_PLANT_SUNFLOWER2" } &&
            tutorial12.FirstWaveAdvice is { AdviceKey: "ADVICE_PLANT_SUNFLOWER3" } &&
            tutorial12.SecondSunflowerAdvice is { AdviceKey: "ADVICE_MORE_SUNFLOWERS" } &&
            tutorial12.BlockSpawningStates.Count == 0);
        Check("12 background is unsodded day with original offsets",
            _definition.Background is { Texture: "background1unsodded.jpg", OffsetX: -220, OffsetY: 0, CameraX: 0 });
        Check("12 lawn rows: unsodded [0,4], sod3row rows1/3 dedup rect, sod1row row2 pre-drawn",
            _definition.Lawn!.UnsoddedRows.SequenceEqual(new[] { 0, 4 }) &&
            _definition.Lawn.SodRows.Count == 3 &&
            _definition.Lawn.SodRows[0] is { Row: 1, Texture: "sod3row_masked.png", X: 15, Y: 149, Width: 771, Height: 355 } &&
            _definition.Lawn.SodRows[1] is { Row: 2, Texture: "sod1row_masked.png", X: 19, Y: 265, Width: 771, Height: 127 } &&
            _definition.Lawn.SodRows[2] is { Row: 3, Texture: "sod3row_masked.png", X: 15, Y: 149, Width: 771, Height: 355 } &&
            _runtime.HasSod && _runtime.HasSodRollAnimation && _sodRollNodes.Count == 2 &&
            _sodRollNodes[0].Position == new Vector2(0, -102) && _sodRollNodes[1].Position == new Vector2(0, 111) &&
            _assets.Texture("sod3row_masked.png") != null);
        Check("12 two SodRolls share 6000..8000 on top order0 + digger foley; particles (35,246)/(35,459) order1",
            _definition.Lawn!.SodRoll is { StartTick: 6000, EndTick: 8000, Reanim: "SodRoll", X: 0, Y: -102, Layer: "top", Order: 0, Foley: "digger_zombie.ogg" } &&
            _definition.Lawn.ExtraSodRolls.Count == 1 &&
            _definition.Lawn.ExtraSodRolls[0] is { StartTick: 6000, EndTick: 8000, Reanim: "SodRoll", X: 0, Y: 111, Layer: "top", Order: 0 } &&
            _definition.Lawn.Particles.Count == 2 &&
            _definition.Lawn.Particles[0] is { Effect: "sod_roll", X: 35, Y: 246, Layer: "top", Order: 1 } &&
            _definition.Lawn.Particles[1] is { Effect: "sod_roll", X: 35, Y: 459, Layer: "top", Order: 1 } &&
            _sodParticles.Origin == new Vector2(35, 246) &&
            _sodParticles.AdditionalOrigins.SequenceEqual(new[] { new Vector2(35, 459) }));
        Check("12 intro timeline: camera6000, sod6000..8000, LawnEnd=ReadyStart=8550, first-run BattleStart=8550 (no Ready)",
            _definition.Intro is { DurationTicks: 8550 } intro12 &&
            intro12.Camera.Keyframes.Select(frame => frame.Tick).SequenceEqual(new[] { 0, 1500, 3500, 4500, 6000 }) &&
            _runtime.IntroEndTick == 6000 && _runtime.SodStartTick == 6000 && _runtime.SodEndTick == 8000 &&
            _runtime.LawnEndTick == 8550 && _runtime.ReadySetPlantStartTick == 8550 &&
            _runtime.BattleStartTick == 8550 && !_runtime.ReadySetPlantEnabled);
        Check("12 initial phase is Intro with 10 Z_01 street previews (11 normals*10/11)",
            _runtime.Phase == LevelPhase.Intro && _runtime.PreviewSpawned &&
            _runtime.PreviewHandles.Count == 10 && ActivePreviewActors().Count == 10 &&
            _runtime.PreviewHandles.All(handle => handle.ActorId == "Z_01") &&
            ActivePreviewActors().All(actor => !actor.State.IsZombie || true) &&
            _runtime.StreetSlots.Count == 10 &&
            _runtime.StreetSlots.Select(slot => (slot.Column, slot.Row)).Distinct().Count() == 10 &&
            _bridge.SpawnRequests.Where(request => request.IsPreview).All(request =>
                request.ActorId == "Z_01" && !request.AiEnabled &&
                request.HideTracks.Contains("Zombie_mustache") && request.HideTracks.Contains("anim_tongue") &&
                request.HideTracks.Contains("anim_cone") && request.HideTracks.Contains("anim_bucket")));
        Check("12 house label + chooseyourseeds preview from start (loop 3.598844, fade 6550+200)",
            !string.IsNullOrWhiteSpace(_runtime.HouseLabel) &&
            _definition.Intro!.HouseLabel is { TextKey: "PLAYERS_HOUSE" } &&
            _definition.Intro.Music is { Track: "chooseyourseeds", FromStart: true, FadeOutStartTick: 6550, FadeOutTicks: 200 } &&
            _audio.LastMusicTrack == "chooseyourseeds" && Math.Abs(_audio.LastMusicStartAt) < 1e-9 &&
            Math.Abs(_audio.LastMusicLoopOffset - 3.598844) < 1e-6);
        Check("12 profile reached here with 1-1 unlock SUNFLOWER, Level 2",
            UserProfileStore.ProfilePath == selftestProfilePath &&
            UserProfileStore.LoadOrCreate().Level == 2 &&
            UserProfileStore.LoadOrCreate().Unlocks.Contains("SUNFLOWER"));

        _runtime.SeekTo(7000);
        Check("12 lawn reveal at 7000 (50% of 6000..8000) with two roll reanims + two dirt bursts",
            _runtime.Phase == LevelPhase.LawnLay && Math.Abs(_runtime.SodProgress - 0.5f) < 0.001f &&
            _runtime.SodRollVisible && _runtime.SodParticlesActive &&
            _audio.CueLog.Contains("foley_digger") &&
            _runtime.SeedBankSlideOffsetY < -1f && !_runtime.IsMowerVisible(2));
        Check("12 first-run has no READY cue: preview music 6550/200 stops immediately (not held)",
            _runtime.PreviewMusicFaded && _audio.DeferredPreviewStops == 0 &&
            !_audio.PreviewStopPending && !_audio.PreviewMusicHeld && _audio.StopMusicCount == 1);
        Check("12 mowers only exist for playable rows and start at source ticks (8250/8200/8150)",
            _runtime.MowerPhaseFor(0) == MowerPhase.Hidden && _runtime.MowerPhaseFor(4) == MowerPhase.Hidden &&
            Math.Abs(_runtime.MowerStartTick(1) - 8250f) < 0.5f &&
            Math.Abs(_runtime.MowerStartTick(2) - 8200f) < 0.5f &&
            Math.Abs(_runtime.MowerStartTick(3) - 8150f) < 0.5f);
        _runtime.SeekTo(8400);
        Check("12 mower intro visible before battle on rows1..3",
            _runtime.Phase == LevelPhase.LawnLay &&
            _runtime.IsMowerVisible(1) && _runtime.IsMowerVisible(2) && _runtime.IsMowerVisible(3));

        _runtime.SeekTo(_runtime.ReadySetPlantStartTick);
        var ready12Pose = ReadyBannerPoseAt(_definition.ReadySetPlant!, 200);
        Check("12 first-run has no READY phase: Battle begins at 8550 with tutorial state5 at mainCounter 1",
            _runtime.Phase == LevelPhase.Battle && _runtime.TimelineTick == 8550 && _runtime.BattleTick == 1 &&
            _runtime.BattleStartTick == 8550 && !_runtime.ReadySetPlantEnabled && !_runtime.ReadyBannerVisible &&
            _runtime.TutorialState == 5 && _runtime.BoardAdviceKey == "ADVICE_PLANT_SUNFLOWER1" &&
            ready12Pose.Visible && ready12Pose.BannerName == _definition.ReadySetPlant!.BannerReady);
        Check("12 first-run READY cue never plays; preview stop is not held",
            !_audio.CueLog.Contains("sfx:" + _definition.ReadySetPlant!.Cue) &&
            !_audio.PreviewStopPending && !_audio.PreviewMusicHeld && _audio.DeferredPreviewStops == 0);

        _runtime.SeekTo(_runtime.BattleStartTick + 10);
        Check("12 phase log Intro->LawnLay->Battle (no ReadySetPlant in first-run)",
            _runtime.Phase == LevelPhase.Battle &&
            _runtime.PhaseLog.Any(line => line.Contains(":Intro:", StringComparison.Ordinal)) &&
            _runtime.PhaseLog.Any(line => line.Contains(":LawnLay:", StringComparison.Ordinal)) &&
            _runtime.PhaseLog.Any(line => line.Contains(":Battle:", StringComparison.Ordinal)) &&
            _runtime.PhaseLog.Count(line => line.Contains(":ReadySetPlant:", StringComparison.Ordinal)) == 0);
        Check("12 battle prefade: seed bank fully slid in, mowers idle, preview actors removed",
            Math.Abs(_runtime.SeedBankSlideOffsetY) < 0.01f &&
            _runtime.MowerPhaseFor(1) == MowerPhase.Idle && _runtime.MowerPhaseFor(2) == MowerPhase.Idle &&
            _runtime.MowerPhaseFor(3) == MowerPhase.Idle && _runtime.PreviewRemoved && _bridge.ActiveCount == 0 &&
            _runtime.BattleMusicStarted && _audio.LastMusicTrack == "mainmusic" &&
            Math.Abs(_audio.LastMusicLoopOffset - 50.050635) < 1e-6);
        Check("12 battle cards: PEASHOOTER/P_01 100 then SUNFLOWER/P_02 50; slot x=95,154",
            _runtime.BattleCards.Count == 2 &&
            _runtime.BattleCards[0] is { SeedId: "PEASHOOTER", ActorId: "P_01", Cost: 100, SeedIndex: 0 } &&
            _runtime.BattleCards[1] is { SeedId: "SUNFLOWER", ActorId: "P_02", Cost: 50, SeedIndex: 1 } &&
            _runtime.BattleCards[1].RechargeTicks == 750 &&
            CardArtRect(0).Position == new Vector2(95, 8) && CardArtRect(1).Position == new Vector2(154, 8));
        // r52 product override: tutorial removed; 1600t (16s) battle countdown compensates the
        // retained 2s sod prelude (BattleStart 10380 vs ordinary 8380) -> overall 26.38s = 1-6.
        Check("12 waves: six, firstCountdown start 1600 (compensates 2s sod prelude), flag meter uses 6 waves per flag",
            _runtime.WaveCount == 6 && _runtime.WaveIndex == 0 && _runtime.WaveCountdownStart == 1600 &&
            _runtime.WaveCountdown is >= 1588 and <= 1590 &&
            _runtime.ProgressMeterHasFlags && _runtime.ProgressMeterWavesPerFlag == 6 &&
            _runtime.ProgressMeterWidth == 0 && !IsFlagMeterVisible());
        Check("12 data budgets: 6 with last flag, forced 2 normals+flag, spend2, total 12",
            _definition.Waves.Points!.Budgets.Count == 6 &&
            _definition.Waves.Points.Budgets.Select(budget => budget.IsFlag)
                .SequenceEqual(new[] { false, false, false, false, false, true }) &&
            _definition.Waves.Points.Budgets[5].ForcedZombies
                .SequenceEqual(new[] { "ZOMBIE", "ZOMBIE", "FLAG_ZOMBIE" }) &&
            _definition.Waves.Points.Budgets.Select(budget => budget.SpendBudget)
                .SequenceEqual(new[] { 1, 1, 1, 2, 2, 2 }) &&
            _definition.Waves.Points.Budgets.Take(5).All(budget => budget.ForcedZombies.Count == 0) &&
            _definition.FirstCountdownReplay == 1800);

        var plantableMatrixOk = true;
        for (var row = 0; row < 5; row++)
        for (var col = 0; col < 9; col++)
            plantableMatrixOk &= _runtime.IsPlantableTerrain(col, row) == (row is >= 1 and <= 3);
        Check("12 first-time lawn: rows0/4 DIRT reject planting, rows1..3×9 columns plantable", plantableMatrixOk);
        var sunflowerSlot = _runtime.BattleCards.ToList().FindIndex(card => card.SeedId == "SUNFLOWER");
        var sunBeforePlant = _runtime.Sun;
        Check("12 planting SUNFLOWER on bare row0 fails; on row1 col4 succeeds, spends 50",
            _runtime.TryPlant(sunflowerSlot, 4, 0) == false && _runtime.Sun == sunBeforePlant &&
            _runtime.TryPlant(sunflowerSlot, 4, 1) && _runtime.Sun == sunBeforePlant - 50 &&
            _runtime.PlantsPlaced == 1 &&
            _bridge is IActorCombatBridge combat12 &&
            combat12.SnapshotActors().Any(snapshot => snapshot.IsPlant && snapshot.IsAlive &&
                snapshot.ActorId == "P_02" && snapshot.Row == 1));
        var sunProducedGuard = 0;
        while (sunProducedGuard++ < 3200 && !_runtime.ActorEvents.Any(evt => evt.Kind == "sun" && evt.Value == 25))
            _runtime.Step();
        Check("12 SUNFLOWER actor produces a 25-sun collectible through the real sunProducer component",
            _runtime.ActorEvents.Any(evt => evt.Kind == "sun" && evt.Value == 25) &&
            _runtime.Suns.Any(sun => sun.Value == 25 && !sun.Falling && !sun.Collected) &&
            _runtime.WaveIndex == 0);

        // ---- Full first-time 1-2 battle using real cards, sun, cooldowns and terrain ----
        RebuildActorsAndRuntime();
        _runtime.AutoDemo = true;
        _runtime.SeekTo(_runtime.BattleStartTick + 10);
        var simGuard = 0;
        var simStartTick = _runtime.Tick;
        var sawFinalWaveBanner = false;
        var finalWaveBannerPeakAge = -1;
        var finalWaveBannerFrameAt96 = false;
        var sawHugeWarning12 = false;
        var hugeWarningFirstBattleTick12 = -1;
        var hugeWarningLastBattleTick12 = -1;
        var hugeWarningTicks12 = 0;
        var hugeWarningStartCountdown12 = -1;
        var hugeWarningKey12 = string.Empty;
        var hugeWarningEnded12 = false;
        // r22-wavetiming: observe the post-SpawnWave state (new _waveIndex/threshold/countdown)
        // at the exact Step of each transition. Zombie-only spawn requests give the wave sizes
        // without including AutoDemo's plant requests.
        var waveSpawns12 = new List<(int Index, int BattleTick, int Countdown, int CountdownStart, int Threshold, int Health, int Zombies)>();
        var trackedWave12 = _runtime.WaveIndex;
        while (_runtime.Phase == LevelPhase.Battle && simGuard++ < 300000)
        {
            _runtime.Step();
            if (_runtime.HugeWaveWarningActive)
            {
                if (!sawHugeWarning12)
                {
                    sawHugeWarning12 = true;
                    hugeWarningFirstBattleTick12 = _runtime.BattleTick;
                    hugeWarningStartCountdown12 = _runtime.HugeWaveCountdown;
                    hugeWarningKey12 = _runtime.HugeWaveWarningTextKey;
                }
                hugeWarningLastBattleTick12 = _runtime.BattleTick;
                hugeWarningTicks12++;
            }
            else if (sawHugeWarning12)
            {
                hugeWarningEnded12 = true;
            }
            if (_runtime.WaveIndex != trackedWave12)
            {
                // r109: wave followers after the first are released on later ticks (same-wave
                // stagger). The wave composition size is the pregenerated table; the actual
                // number of live SpawnRequests is checked below (12 spawned total).
                waveSpawns12.Add((trackedWave12, _runtime.BattleTick, _runtime.WaveCountdown,
                    _runtime.WaveCountdownStart, _runtime.ZombieHealthToNextWave, _runtime.ZombieHealthWaveStart,
                    _runtime.WaveZombiePlan[trackedWave12].Count));
                trackedWave12 = _runtime.WaveIndex;
            }
            if (!_runtime.FinalWaveBannerActive)
                continue;
            sawFinalWaveBanner = true;
            finalWaveBannerPeakAge = Math.Max(finalWaveBannerPeakAge, _runtime.FinalWaveBannerAge);
            if (_runtime.FinalWaveBannerAge == 96)
            {
                UpdateFinalWaveBanner();
                finalWaveBannerFrameAt96 = _finalWaveBanner != null && _finalWaveBanner.Visible &&
                    Math.Abs(_finalWaveBanner.Cursor - 11.52f) < 0.02f;
            }
        }
        UpdateFinalWaveBanner();
        GD.Print($"LEVEL SELFTEST12 demo battle result phase={_runtime.Phase} ticks={_runtime.Tick - simStartTick} " +
                 $"battleTick={_runtime.BattleTick} wave={_runtime.WaveIndex}/{_runtime.WaveCount} " +
                 $"sun={_runtime.Sun} plants={_runtime.PlantsPlaced} mowerUsed={_runtime.MowerUsed}");
        var combatRequests = _bridge.SpawnRequests
            .Where(request => !request.IsPreview && request.ActorId is "Z_01" or "Z_04")
            .ToList();
        var normalCount = combatRequests.Count(request => request.ActorId == "Z_01");
        var flagCount = combatRequests.Count(request => request.ActorId == "Z_04");
        var lastFive = combatRequests.Skip(Math.Max(0, combatRequests.Count - 5))
            .Select(request => request.ActorId).ToList();
        Check("12 autoplay wins the full 6-wave battle (award collected, Phase=Won)",
            _runtime.Phase == LevelPhase.Won && _runtime.WaveIndex == 6 && simGuard < 300000);
        Check("12 source wave cues: awooga once (wave1), siren once (flag wave), finalwave once 60t later; no wave_started siren",
            _audio.CueLog.Count(cue => cue == "sfx:awooga.ogg") == 1 &&
            _audio.CueLog.Count(cue => cue == "sfx:siren.ogg") == 1 &&
            _audio.CueLog.Count(cue => cue == "sfx:finalwave.ogg") == 1 &&
            !_audio.CueLog.Contains("wave_started"));
        Check("12 FinalWave ABOVE_UI banner: 0,30 z78 (LevelLayerZ.FinalWaveBanner) one-shot 23f@12fps for 192t, age96 -> frame11.52, hidden after",
            sawFinalWaveBanner && finalWaveBannerPeakAge >= 185 &&
            finalWaveBannerPeakAge < LevelRuntime.FinalWaveBannerDurationTicks &&
            finalWaveBannerFrameAt96 && !_runtime.FinalWaveBannerActive && _runtime.FinalWaveBannerAge > 192 &&
            _finalWaveBanner != null && _finalWaveBanner.Definition != null &&
            _finalWaveBanner.Position == new Vector2(0f, 30f) && _finalWaveBanner.ZIndex == LevelLayerZ.FinalWaveBanner &&
            _finalWaveBanner.CurrentAnimation?.Name == "anim_all" &&
            _finalWaveBanner.CurrentAnimation?.FrameCount == 23 &&
            Math.Abs((_finalWaveBanner.Definition.Fps) - 12f) < 0.01f && !_finalWaveBanner.Visible);
        Check("12 spawned exactly 12 battle zombies: 11 Z_01 + 1 Z_04 flag",
            combatRequests.Count == 12 && normalCount == 11 && flagCount == 1 &&
            combatRequests.All(request => request.Row is >= 1 and <= 3));
        Check("12 final wave order ZOMBIE,ZOMBIE,FLAG,ZOMBIE,ZOMBIE and flag-wave x is +40 (820..859)",
            lastFive.SequenceEqual(new[] { "Z_01", "Z_01", "Z_04", "Z_01", "Z_01" }) &&
            combatRequests.Take(7).All(request => request.WorldX >= 780f && request.WorldX <= 819f) &&
            combatRequests.Skip(7).All(request => request.WorldX >= 820f && request.WorldX <= 859f));
        GD.Print("LEVEL SELFTEST12 r22 wave timing " + string.Join(" ", waveSpawns12.Select(wave =>
            $"[w{wave.Index} z={wave.Zombies} tick={wave.BattleTick} health={wave.Health} " +
            $"threshold={wave.Threshold} countdown={wave.Countdown}/{wave.CountdownStart}]")));
        var wave12CountsOk = waveSpawns12.Count == 6 &&
            waveSpawns12.Select(wave => wave.Index).SequenceEqual(new[] { 0, 1, 2, 3, 4, 5 }) &&
            waveSpawns12.Select(wave => wave.Zombies).SequenceEqual(new[] { 1, 1, 1, 2, 2, 5 });
        var wave12PreFlagOk = waveSpawns12.Count == 6 && _plan.Waves.IsFlagWave(5) && !_plan.Waves.IsFlagWave(4) &&
            waveSpawns12[4] is { Threshold: 0, Countdown: 4500, CountdownStart: 4500, Health: > 0 };
        var wave12NormalOk = waveSpawns12.Count == 6 &&
            new[] { 0, 1, 2, 3, 5 }.All(index => NormalNextWaveCounterOk(waveSpawns12[index].Health,
                waveSpawns12[index].Threshold, waveSpawns12[index].Countdown, waveSpawns12[index].CountdownStart));
        Check("r22-wavetiming 1-2 wave counts [1,1,1,2,2,5] for six waves", wave12CountsOk);
        Check("r22-wavetiming 1-2 after wave5 index4 (next is flag index5): threshold=0 countdown=4500/start=4500",
            wave12PreFlagOk);
        Check("r22-wavetiming 1-2 waves 0..3 and post-flag wave5 index5 use normal threshold/countdown (not 4500/0)",
            wave12NormalOk);
        Check("r23 flag-wave warning text: ADVICE_HUGE_WAVE data key active exactly 750 ticks before final flag wave, then hides",
            sawHugeWarning12 && hugeWarningKey12 == "ADVICE_HUGE_WAVE" &&
            hugeWarningStartCountdown12 == 750 && hugeWarningTicks12 == 750 &&
            hugeWarningLastBattleTick12 - hugeWarningFirstBattleTick12 == 749 &&
            hugeWarningEnded12 && !_runtime.HugeWaveWarningActive &&
            _plan.Waves.IsFlagWave(5) && waveSpawns12.Count == 6 &&
            waveSpawns12[5].BattleTick - hugeWarningFirstBattleTick12 == 750); // r139 Board.cpp falls through at huge==0 -> same-tick SpawnZombieWave
        Check("r23 flag-wave warning keeps hugewave sound at huge==725 (one persistent cue)",
            _runtime.HugeWaveCueCount == 1 && _audio.CueLog.Contains("persistent:hugewave"));
        Check("12 award packet is CHERRY_BOMB and native AwardScreen/pose are live",
            _runtime.LevelAwardSeedId == "CHERRY_BOMB" && AwardSeedId == "CHERRY_BOMB" &&
            _audio.AwardMusicPlayCount >= 1 &&
            _awardPlantPose != null && _awardPlantPose.IsConfigured &&
            _awardPlantPose.Body?.CurrentAnimation?.Name == "anim_idle");
        UpdateAwardScreenVisuals();
        Check("12 Won draws native AwardScreen layers, not a screenshot",
            _awardScreenLayer.Visible && _awardScreenPlantLayer.Visible && _awardButtonGlowLayer.Visible &&
            _awardScreenFadeLayer.Visible && _awardPlantPose!.Visible);
        Check("12 AwardScreen copy names/tooltip for CHERRY_BOMB (EN fallback + live strings)",
            AwardPlantNameFor(_loc, "CHERRY_BOMB") is "樱桃炸弹" or "Cherry Bomb" &&
            AwardDescriptionFor(_loc, "CHERRY_BOMB") is "炸掉一定区域内的所有僵尸" or "Blows up all zombies in an area" &&
            AwardNextLevelLabelFor(_loc) is "下一关！" or "NEXT LEVEL!");

        var beforePersist = UserProfileStore.LoadOrCreate();
        var persisted = PersistLevelCompletion("selftest12-won");
        var afterPersist = UserProfileStore.LoadOrCreate();
        Check("12 Won persists Level3 + Unlocks=[SUNFLOWER,CHERRY_BOMB] + next=1-3",
            persisted && beforePersist.Level == 2 && beforePersist.Unlocks.Contains("SUNFLOWER") &&
            _awardSavedLevel == 3 && _awardNextLevelId == "1-3" && afterPersist.Level == 3 &&
            afterPersist.Unlocks.Contains("SUNFLOWER") && afterPersist.Unlocks.Contains("CHERRY_BOMB") &&
            afterPersist.Unlocks.Count == 2);
        Check("12 NEXT LEVEL routes to now-implemented 1-3 (never a dead button) and stays idempotent",
            LevelSceneRoute.IsImplemented("1-3", _data) && !LevelSceneRoute.IsPendingMigration("1-3", _data) &&
            ResolveLevel("1-3").Id == "1-3" && _runtime.Phase == LevelPhase.Won);
        _GuiInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = AwardPrimaryRect.GetCenter() });
        _GuiInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = AwardPrimaryRect.GetCenter() });
        var afterClick = UserProfileStore.LoadOrCreate();
        Check("12 click on NEXT LEVEL records next=1-3 without duplicating unlocks/level",
            _awardNextLevelRequested && _awardNextLevelId == "1-3" && afterClick.Level == 3 &&
            afterClick.Unlocks.Count(unlock => unlock == "CHERRY_BOMB") == 1 &&
            afterClick.Unlocks.Count(unlock => unlock == "SUNFLOWER") == 1);

        GD.Print($"LEVEL SELFTEST12 done passes={_selftestPasses} failures={_selftestFailures}");
        System.Environment.SetEnvironmentVariable("PVZ_PROFILE_PATH", previousProfile);
        try { File.Delete(selftestProfilePath); } catch { }
        if (!string.IsNullOrEmpty(_selftestGuardProfilePath)) { try { File.Delete(_selftestGuardProfilePath); } catch { } }
        GetTree().Quit(_selftestFailures == 0 ? 0 : 1);
    }

    /// <summary>
    /// r22-chooser2：不依赖关卡 id 的通用选卡策略自测。用真实 LevelScene/LevelRuntime/UserProfileStore 逐档
    /// 验证 unlock-count、原版 first-time、多解锁/去重、边界 cap、Purchases、作弊解锁 1-1 及同屏点击选择。
    /// 运行：Godot --headless --path . -- --level=1-1 --selftest-chooser
    /// </summary>
    private void RunChooserPolicySelfTest()
    {
        GD.Print("LEVEL CHOOSER SELFTEST begin");
        var previousProfile = System.Environment.GetEnvironmentVariable("PVZ_PROFILE_PATH");
        var previousPolicyOverride = _chooserPolicyOverride;
        var tempDirectory = Path.Combine(Path.GetTempPath(), $"pvz-chooser-selftest-{System.Environment.ProcessId}");
        Directory.CreateDirectory(tempDirectory);
        var profileIndex = 0;

        string SeedProfile(string[] unlocks, bool finished = false, int purchases = 0, int level = 1)
        {
            var path = Path.Combine(tempDirectory, $"profile-{++profileIndex}.json");
            var ids = string.Join(",", unlocks.Select(id => $"\"{id}\""));
            File.WriteAllText(path,
                $"{{\"Name\":\"ChooserR22\",\"Language\":\"en\",\"Level\":{level}," +
                $"\"Unlocks\":[{ids}],\"AdventureFinished\":{(finished ? "true" : "false")},\"Purchases\":{purchases}}}");
            System.Environment.SetEnvironmentVariable("PVZ_PROFILE_PATH", path);
            return path;
        }
        void Rebuild(string policyOverride = "")
        {
            _chooserSelection.Clear();
            _pendingResume = null;
            _chooserPolicyOverride = policyOverride;
            RebuildActorsAndRuntime();
        }

        var firstFive = new[] { "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "SNOW_PEA" };
        var firstSix = firstFive.Concat(new[] { "CHOMPER" }).ToArray();
        var firstSeven = firstSix.Concat(new[] { "REPEATER" }).ToArray();
        // firstSeven 是 7 个非初始植物；加 Peashooter 后分别为 10 / 11 张可用。
        var tenAvailable = firstSeven.Concat(new[] { "PUFF_SHROOM", "SUN_SHROOM" }).ToArray();
        var elevenAvailable = tenAvailable.Concat(new[] { "FUME_SHROOM" }).ToArray();

        // ---- built-in default + data cleanup + fresh 1-1 / 1-2 auto-bring-all ----
        Check("r22 policy default is unlock-count; data has no static 1-1/1-2 chooser.enabled",
            SeedChooserPolicy.ResolvePolicy(null, null, null) == SeedChooserPolicyKind.UnlockCount &&
            _definition.Chooser == null && _data.GetLevel(2).Definition.Chooser == null);
        SeedProfile(Array.Empty<string>());
        Rebuild();
        Check("r22 unlock-count fresh 1-1: available=1<=cap6 auto [PEASHOOTER], no chooser",
            _runtime.ChooserDecision is
            {
                Policy: SeedChooserPolicyKind.UnlockCount, ShowChooser: false, AvailableCount: 1,
                EffectiveCapacity: 6, Required: 0, Purchases: 0, RetailSeedsAvailable: 1,
            } &&
            _runtime.AutoCardSeedIds.SequenceEqual(new[] { "PEASHOOTER" }) && !_runtime.ChooserEnabled);
        _runtime.SeekTo(_runtime.IntroEndTick);
        Check("r22 unlock-count fresh 1-1 runtime bypasses Chooser phase",
            _runtime.Phase == LevelPhase.LawnLay &&
            !_runtime.PhaseLog.Any(line => line.Contains(":Chooser:", StringComparison.Ordinal)));
        _runtime.SeekTo(_runtime.BattleStartTick + 10);
        Check("r22 unlock-count fresh 1-1 battle actually auto-carries one PEASHOOTER card",
            _runtime.Phase == LevelPhase.Battle && _runtime.BattleCards.Count == 1 &&
            _runtime.BattleCards[0].SeedId == "PEASHOOTER");

        var fresh12 = new SeedChooserProfile { Unlocks = new[] { "SUNFLOWER" }, Level = 2 };
        var decision12 = SeedChooserPolicy.Evaluate(_data, _data.GetLevel(2).Definition, fresh12);
        Check("r22 unlock-count fresh 1-2: available=2<=cap6 auto [PEASHOOTER,SUNFLOWER], no chooser",
            decision12.Policy == SeedChooserPolicyKind.UnlockCount && !decision12.ShowChooser &&
            decision12.AvailableCount == 2 && decision12.EffectiveCapacity == 6 &&
            decision12.AutoSeeds.SequenceEqual(new[] { "PEASHOOTER", "SUNFLOWER" }) &&
            decision12.Pool.SequenceEqual(new[] { "PEASHOOTER", "SUNFLOWER" }));

        // ---- unlock-count boundary: available == cap auto all; > cap chooser ----
        SeedProfile(firstFive);
        Rebuild();
        Check("r22 unlock-count boundary cap6: available=6==cap auto all 6, no chooser",
            _runtime.ChooserDecision is
            {
                Policy: SeedChooserPolicyKind.UnlockCount, ShowChooser: false, AvailableCount: 6,
                EffectiveCapacity: 6, Required: 0,
            } &&
            _runtime.AutoCardSeedIds.Count == 6 && _runtime.AutoCardSeedIds[0] == "PEASHOOTER" &&
            _runtime.AutoCardSeedIds[^1] == "SNOW_PEA" && !_runtime.ChooserEnabled);
        _runtime.SeekTo(_runtime.IntroEndTick);
        Check("r22 boundary cap6 fresh runtime skips Chooser", _runtime.Phase != LevelPhase.Chooser);

        // ---- cheat 1-1: 7 available > 6 -> same generic SeedChooser; click 6 + Let's Rock ----
        SeedProfile(firstSix);
        Rebuild();
        Check("r22 cheat-unlocks 1-1: available=7>cap6 -> SeedChooser required6 pool7, no auto cards",
            _runtime.ChooserDecision is
            {
                Policy: SeedChooserPolicyKind.UnlockCount, ShowChooser: true, AvailableCount: 7,
                EffectiveCapacity: 6, Required: 6, AutoSeeds.Count: 0,
            } &&
            _runtime.ChooserEnabled && _runtime.AutoCardSeedIds.Count == 0 &&
            _runtime.ChooserPoolSeedIds.SequenceEqual(new[]
            {
                "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "SNOW_PEA", "CHOMPER",
            }));
        _runtime.SeekTo(_runtime.IntroEndTick);
        Check("r22 cheat-unlocks 1-1 enters the common SeedChooser phase after Intro",
            _runtime.Phase == LevelPhase.Chooser && ChooserPool().Count == 7 && RequiredChooserCount() == 6);
        EnsureChooserState();
        Check("r40 chooser opens in 25-tick slide-in from y=516; input is ignored until it lands",
            _chooserUiPhase == ChooserUiPhase.SlidingIn && _chooserAgeTicks == 0 &&
            !HandleChooserClick(ChooserSlotCenterForTest(0)) && _chooserSelection.Count == 0);
        AdvanceChooserForTest(6);
        Check("r40 chooser slide-in uses the double-smoothstep EASE_IN_OUT curve",
            Math.Abs(ChooserPanelOffsetY() - SeedChooserLayout.AnimateCurve(0, 25, 6, 516f, 0f)) < 0.01f &&
            ChooserPanelOffsetY() > 0f && ChooserPanelOffsetY() < 516f && _chooserUiPhase == ChooserUiPhase.SlidingIn);
        AdvanceChooserForTest(SeedChooserLayout.SlideTicks - 6);
        Check("r40 interactive chooser: 8-column grid seed0=(22,128), seed1=(75,128), seed7=(393,128); Start disabled",
            _chooserUiPhase == ChooserUiPhase.Interactive && _chooserSeeds.Count == 7 && !_chooserSevenRows &&
            SeedChooserLayout.GridSlotCount(_chooserSevenRows) == 40 &&
            _chooserSeeds[0].X == 22 && _chooserSeeds[0].Y == 128 && _chooserSeeds[1].X == 75 &&
            _chooserSeeds[6].X == 340 && ChooserSeedSlotRect(7, false).Position == new Vector2(393, 128) &&
            !ChooserStartEnabled && _chooserSeedsInBank == 0);
        var disabledStartClick = HandleChooserClick(ChooserStartCenterForTest());
        Check("r40 Let's Rock is disabled until the bank is full; clicking it does nothing",
            disabledStartClick && _runtime.Phase == LevelPhase.Chooser && _chooserSelection.Count == 0);
        var tapsBeforePick = _audio.CueLog.Count(cue => cue == "sfx:tap.ogg");
        var pick0 = HandleChooserClick(ChooserSlotCenterForTest(0));
        Check("r40 click seed0: FLYING_TO_BANK 25 ticks to (85,8) [chooser bank x=0], bank 1/6, SOUND_TAP, order recorded",
            pick0 && _chooserSeeds[0].State == ChooserSeedState.FlyingToBank && _chooserSeeds[0].EndX == 85 &&
            _chooserSeeds[0].EndY == 8 && _chooserSeeds[0].TimeEndMotion == 50 && _chooserSeedsInBank == 1 &&
            _chooserSeedsInFlight == 1 && _chooserSelection.SequenceEqual(new[] { "PEASHOOTER" }) &&
            _audio.CueLog.Count(cue => cue == "sfx:tap.ogg") == tapsBeforePick + 1 &&
            _runtime.Phase == LevelPhase.Chooser);
        AdvanceChooserForTest(12);
        Check("r40 flying seed is mid-curve between its cell and the bank slot (no instant snap)",
            _chooserSeeds[0].State == ChooserSeedState.FlyingToBank &&
            _chooserSeeds[0].X == SeedChooserLayout.AnimateCurveInt(0, 25, 12, 22, 85) &&
            _chooserSeeds[0].Y == SeedChooserLayout.AnimateCurveInt(0, 25, 12, 128, 8));
        AdvanceChooserForTest(13);
        Check("r40 seed lands in bank slot 0 at (85,8) on tick 25; r97 Start now enabled with 1/6",
            _chooserSeeds[0].State == ChooserSeedState.InBank && _chooserSeeds[0].X == 85 &&
            _chooserSeeds[0].Y == 8 && _chooserSeeds[0].SeedIndexInBank == 0 && _chooserSeedsInFlight == 0 &&
            ChooserStartEnabled);
        var cancelClick = HandleChooserClick(new Vector2(85 + 25, 8 + 35));
        Check("r40 click the seed in the bank cancels it -> FLYING_TO_CHOOSER 25 ticks, bank 0/6",
            cancelClick && _chooserSeeds[0].State == ChooserSeedState.FlyingToChooser && _chooserSeedsInBank == 0 &&
            _chooserSeeds[0].EndX == 22 && _chooserSeeds[0].EndY == 128 && _chooserSelection.Count == 0);
        AdvanceChooserForTest(25);
        Check("r40 cancelled seed lands back in its original cell",
            _chooserSeeds[0].State == ChooserSeedState.InChooser && _chooserSeeds[0].X == 22 && _chooserSeeds[0].Y == 128);
        // Pick 3, then cancel slot 0: slots 1/2 slide left for 15 ticks, the cancelled seed flies home for 25.
        for (var i = 0; i < 3; i++) HandleChooserClick(ChooserSlotCenterForTest(i));
        AdvanceChooserForTest(25);
        var bankAfter3 = _chooserSeeds[0].State == ChooserSeedState.InBank &&
            _chooserSeeds[1].State == ChooserSeedState.InBank && _chooserSeeds[2].State == ChooserSeedState.InBank &&
            _chooserSeeds[0].SeedIndexInBank == 0 && _chooserSeeds[1].SeedIndexInBank == 1 &&
            _chooserSeeds[2].SeedIndexInBank == 2;
        var cancelFirst = HandleChooserClick(new Vector2(85 + 25, 8 + 35));
        var shiftStarted = _chooserSeeds[0].State == ChooserSeedState.FlyingToChooser &&
            _chooserSeeds[1].State == ChooserSeedState.FlyingToBank && _chooserSeeds[1].SeedIndexInBank == 0 &&
            _chooserSeeds[1].EndX == 85 && _chooserSeeds[2].SeedIndexInBank == 1 && _chooserSeeds[2].EndX == 144;
        AdvanceChooserForTest(15);
        var shifted = _chooserSeeds[1].State == ChooserSeedState.InBank && _chooserSeeds[1].X == 85 &&
            _chooserSeeds[2].State == ChooserSeedState.InBank && _chooserSeeds[2].X == 144 &&
            _chooserSeeds[0].State == ChooserSeedState.FlyingToChooser && _chooserSeedsInBank == 2 &&
            _chooserSelection.SequenceEqual(new[] { "SUNFLOWER", "CHERRY_BOMB" });
        AdvanceChooserForTest(10);
        var cancelLanded = _chooserSeeds[0].State == ChooserSeedState.InChooser && _chooserSeeds[0].X == 22 &&
            _chooserSeedsInFlight == 0 && _chooserSelection.SequenceEqual(new[] { "SUNFLOWER", "CHERRY_BOMB" });
        Check("r40 cancel in the middle: later bank seeds shift left in 15 ticks, clicked seed returns in 25 ticks, order kept",
            bankAfter3 && cancelFirst && shiftStarted && shifted && cancelLanded);
        // Fresh runtime so the full-bank pick order test starts from an empty bank.
        SeedProfile(firstSix);
        Rebuild();
        _runtime.SeekTo(_runtime.IntroEndTick);
        SettleChooserForTest();
        var clickOk = true;
        for (var i = 0; i < 6; i++)
            clickOk &= HandleChooserClick(ChooserSlotCenterForTest(i));
        var cappedAtSix = _chooserSelection.Count == 6;
        var extraClick = HandleChooserClick(ChooserSlotCenterForTest(6));
        Check("r22 cheat 1-1 SeedChooser accepts 6 picks and caps selection at required=6 (7th click ignored)",
            clickOk && cappedAtSix && extraClick && _chooserSelection.Count == 6 &&
            !_chooserSelection.Contains("CHOMPER") && _runtime.Phase == LevelPhase.Chooser);
        var sixInBank = _chooserSeedsInBank == 6 && _chooserSeedsInFlight == 0 &&
            Enumerable.Range(0, 6).All(i => _chooserSeeds[i].State == ChooserSeedState.InBank &&
                _chooserSeeds[i].SeedIndexInBank == i && _chooserSeeds[i].X == SeedChooserLayout.BankPacketX(i, 6) &&
                _chooserSeeds[i].Y == 8);
        Check("r40 full bank enables Let's Rock (bank 6/6); the ignored 7th click lands all flights first",
            ChooserStartEnabled && sixInBank);
        var expectedPicks = new[] { "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "SNOW_PEA" };
        var confirmed = HandleChooserClick(ChooserStartCenterForTest());
        Check("r22 cheat 1-1 Let's Rock confirms 6 picks into LawnLay; in-flight seeds land first",
            confirmed && _runtime.Phase == LevelPhase.LawnLay && _chooserSeedsInFlight == 0 &&
            _runtime.ChooserSelected.SequenceEqual(expectedPicks));
        Check("r41 confirmed chooser holds the panel at the CutScene checkpoint (4250..4500) before its slide-off",
            _chooserUiPhase == ChooserUiPhase.SlidingOut && ChooserPanelOffsetY() == 0f);
        AdvanceChooserForTest(SeedChooserLayout.SlideTicks);
        Check("r41 panel stays fully visible during the 25-tick cutscene hold before sliding",
            _chooserUiPhase == ChooserUiPhase.SlidingOut && ChooserPanelOffsetY() == 0f);
        AdvanceChooserForTest(SeedChooserLayout.SlideTicks);
        Check("r40 chooser slide-out finished -> UI hidden while the runtime continues LawnLay -> Battle",
            _chooserUiPhase == ChooserUiPhase.None && !IsChooserUiVisible);
        _runtime.SeekTo(_runtime.BattleStartTick + 10);
        Check("r22 cheat 1-1 battle cards are exactly the 6 chosen seeds (no auto 7th card)",
            _runtime.Phase == LevelPhase.Battle && _runtime.BattleCards.Count == 6 &&
            _runtime.BattleCards.Select(card => card.SeedId).SequenceEqual(expectedPicks));
        // Esc/Menu opens the same in-game Options page while the chooser is waiting for input.
        SeedProfile(firstSix);
        Rebuild();
        _runtime.SeekTo(_runtime.IntroEndTick);
        SettleChooserForTest();
        var menuOpened = HandleChooserClick(ChooserMenuCenterForTest());
        var menuPaused = menuOpened && _paused && !_pauseDialog && _runtime.Phase == LevelPhase.Chooser &&
            _chooserUiPhase == ChooserUiPhase.Interactive;
        var ageBeforePause = _chooserAgeTicks;
        UpdateChooserClock(0.5);
        var frozenWhilePaused = _chooserAgeTicks == ageBeforePause && _chooserSeedsInBank == 0;
        SetPaused(false);
        var menuResumed = !_paused && _runtime.Phase == LevelPhase.Chooser && _chooserUiPhase == ChooserUiPhase.Interactive;
        Check("r40 chooser Menu button opens the Options page, freezes chooser time, and resumes to the chooser",
            menuPaused && frozenWhilePaused && menuResumed);

        // ---- multi unlocks: duplicates/case/non-plant tokens ignored; ordered by seedIndex ----
        var messy = new[]
        {
            "sunflower", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "SNOW_PEA",
            "CHOMPER", "REPEATER", "MINIGAMES", "SLOT_UPGRADE", "WALLNUT", "PEASHOOTER",
        };
        var messyDecision = SeedChooserPolicy.Evaluate(_data, _definition,
            new SeedChooserProfile { Unlocks = messy, Level = 1 });
        Check("r22 multi-unlock dedupe: 8 valid available (junk/dupes ignored), >cap6 chooser required6",
            messyDecision.ShowChooser && messyDecision.AvailableCount == 8 && messyDecision.Required == 6 &&
            messyDecision.Pool.SequenceEqual(new[]
            {
                "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "SNOW_PEA",
                "CHOMPER", "REPEATER",
            }));


        // ---- 全部 49 种：原版 8 列 x 6 行 (48 格) + Imitater 按钮；池与策略语义不变 ----
        var all49 = _data.Plants.OrderBy(plant => plant.SeedIndex).Select(plant => plant.Id).ToArray();
        var all49Decision = SeedChooserPolicy.Evaluate(_data, _definition,
            new SeedChooserProfile { Unlocks = all49, Level = 1 });
        var all49Indices = all49Decision.Pool.Select(id => _data.Plants.First(p => p.Id == id).SeedIndex).ToList();
        var all49SevenRows = SeedChooserLayout.Has7Rows(false, all49);
        var all49Rects = all49Indices.Select(index => SeedChooserLayout.ChooserRectFor(index, all49SevenRows)).ToList();
        Check("r40 all49 unlocked: 49 pool seeds map to unique native chooser slots (48 grid + Imitater 464,515)",
            all49Decision.ShowChooser && all49Decision.AvailableCount == 49 && all49Decision.Required == 6 &&
            all49Decision.Pool.SequenceEqual(all49) && all49SevenRows && all49Rects.Count == 49 &&
            all49Rects.All(rect => rect.X >= 0 && rect.Right <= 800 && rect.Y >= 0 && rect.Bottom <= 600) &&
            all49Rects.Select(rect => (rect.X, rect.Y)).Distinct().Count() == 49 &&
            all49Rects[48] == SeedChooserLayout.ImitaterButton);
        SeedProfile(all49);
        Rebuild();
        _runtime.SeekTo(_runtime.IntroEndTick);
        SettleChooserForTest();
        var lastPoolId = _runtime.ChooserPoolSeedIds.Count == 49 ? _runtime.ChooserPoolSeedIds[48] : string.Empty;
        var lastCellClick = _runtime.Phase == LevelPhase.Chooser && _chooserSevenRows &&
            _chooserSeeds.Count == 49 && _chooserHasImitater && _chooserUiPhase == ChooserUiPhase.Interactive &&
            HandleChooserClick(ChooserSlotCenterForTest(48));
        Check("r40 all49 runtime: 6-row chooser (48 grid cells + Imitater button); clicking (464,515) selects IMITATER",
            _runtime.Phase == LevelPhase.Chooser && _runtime.ChooserPoolSeedIds.Count == 49 &&
            RequiredChooserCount() == 6 && lastCellClick &&
            _chooserSelection.SequenceEqual(new[] { lastPoolId }) && lastPoolId == "IMITATER" &&
            _chooserSeeds[48].State == ChooserSeedState.FlyingToBank && _chooserSeeds[48].EndX == 85);

        // ---- r97: a non-empty subset may start; capacity slots stay laid out in battle ----
        SeedProfile(firstSix);
        Rebuild();
        _runtime.SeekTo(_runtime.IntroEndTick);
        SettleChooserForTest();
        var partialPick = HandleChooserClick(ChooserSlotCenterForTest(1));
        var partialReady = partialPick && _chooserSeedsInBank == 1 && ChooserStartEnabled &&
            _chooserSelection.SequenceEqual(new[] { "SUNFLOWER" });
        var partialConfirm = HandleChooserClick(ChooserStartCenterForTest());
        Check("r97 chooser: 1 of 6 banked enables Let's Rock and confirms only that subset",
            partialReady && partialConfirm && _runtime.Phase == LevelPhase.LawnLay &&
            _runtime.ChooserSelected.SequenceEqual(new[] { "SUNFLOWER" }));
        Check("r97 after partial confirm: HUD keeps chooser capacity 6 slots for 1 chosen card",
            BankSlotCount() == 6 && ActiveCards().Count == 1);
        _runtime.SeekTo(_runtime.BattleStartTick + 10);
        Check("r97 battle with 1 chosen seed: 1 real BattleCard but the 6-slot bank layout remains",
            _runtime.Phase == LevelPhase.Battle && _runtime.BattleCards.Count == 1 &&
            _runtime.BattleCards[0].SeedId == "SUNFLOWER" && BankSlotCount() == 6);

        // ---- purchases: effective cap = min(data capacity 10, 6 + Purchases) ----
        var p1Path = SeedProfile(firstSix, purchases: 1);
        var storedP1 = UserProfileStore.LoadOrCreate();
        Check("r22 profile Purchases round-trips from JSON (1) and is not confused with Unlocks",
            UserProfileStore.ProfilePath == p1Path && storedP1.Purchases == 1 && storedP1.Unlocks.Count == 6);
        Rebuild();
        Check("r22 cap boundary with Purchases=1: available=7==cap7 auto all 7, no chooser",
            _runtime.ChooserDecision is
            {
                Policy: SeedChooserPolicyKind.UnlockCount, ShowChooser: false, AvailableCount: 7,
                EffectiveCapacity: 7, Required: 0, Purchases: 1, AutoSeeds.Count: 7,
            } && _runtime.AutoCardSeedIds.SequenceEqual(_runtime.ChooserDecision.Pool) &&
            !_runtime.ChooserEnabled);

        SeedProfile(firstSeven, purchases: 1);
        Rebuild();
        Check("r22 Purchases=1 available=8>cap7: chooser required7 pool8",
            _runtime.ChooserDecision is
            {
                Policy: SeedChooserPolicyKind.UnlockCount, ShowChooser: true, AvailableCount: 8,
                EffectiveCapacity: 7, Required: 7, Purchases: 1, AutoSeeds.Count: 0,
            } && _runtime.ChooserEnabled && _runtime.ChooserRequiredCount == 7);

        var p4 = SeedChooserPolicy.Evaluate(_data, _definition,
            new SeedChooserProfile { Unlocks = tenAvailable, Purchases = 4, Level = 1 });
        Check("r22 Purchases=4 boundary: available=10==cap10 auto all 10, no chooser",
            !p4.ShowChooser && p4.EffectiveCapacity == 10 && p4.AvailableCount == 10 &&
            p4.Required == 0 && p4.AutoSeeds.Count == 10);
        var p4Over = SeedChooserPolicy.Evaluate(_data, _definition,
            new SeedChooserProfile { Unlocks = elevenAvailable, Purchases = 4, Level = 1 });
        var p99 = SeedChooserPolicy.Evaluate(_data, _definition,
            new SeedChooserProfile { Unlocks = elevenAvailable, Purchases = 99, Level = 1 });
        Check("r22 Purchases=4 available=11>cap10: chooser required10; purchases clamp at capacity10",
            p4Over.ShowChooser && p4Over.EffectiveCapacity == 10 && p4Over.Required == 10 && p4Over.Pool.Count == 11 &&
            p99.EffectiveCapacity == 10 && p99.ShowChooser && p99.Required == 10);

        // ---- retail-original first-time policy (switchable; separate from product default) ----
        SeedProfile(firstSix);
        Rebuild("first-time");
        Check("r22 first-time mode on unfinished 1-1 ignores 7-unlock count: no chooser, auto only retail GetSeedsAvailable(1)=1",
            _runtime.ChooserDecision is
            {
                Policy: SeedChooserPolicyKind.FirstTime, ShowChooser: false, AvailableCount: 7,
                EffectiveCapacity: 6, Required: 0, RetailSeedsAvailable: 1, AutoSeeds.Count: 1,
            } && _runtime.AutoCardSeedIds.SequenceEqual(new[] { "PEASHOOTER" }) && !_runtime.ChooserEnabled);
        _runtime.SeekTo(_runtime.IntroEndTick);
        Check("r22 first-time mode fresh 1-1 runtime skips Chooser", _runtime.Phase != LevelPhase.Chooser);

        var firstTimeLevel8 = SeedChooserPolicy.Evaluate(_data, _data.GetLevel(8).Definition,
            new SeedChooserProfile { Unlocks = firstSix, Purchases = 1, Level = 8 },
            SeedChooserPolicyKind.FirstTime);
        var unlockCountLevel8 = SeedChooserPolicy.Evaluate(_data, _data.GetLevel(8).Definition,
            new SeedChooserProfile { Unlocks = firstSix, Purchases = 1, Level = 8 },
            SeedChooserPolicyKind.UnlockCount);
        Check("r22 first-time vs unlock-count at level index8 with purchases=1: retail still chooses 7 of 7, default auto-brings",
            firstTimeLevel8.Policy == SeedChooserPolicyKind.FirstTime && firstTimeLevel8.ShowChooser &&
            firstTimeLevel8.AvailableCount == 7 && firstTimeLevel8.EffectiveCapacity == 7 &&
            firstTimeLevel8.Required == 7 && firstTimeLevel8.RetailSeedsAvailable == 7 &&
            !unlockCountLevel8.ShowChooser && unlockCountLevel8.AutoSeeds.Count == 7);

        var ftAuto8 = SeedChooserPolicy.Evaluate(_data, _definition,
            new SeedChooserProfile { Unlocks = firstSix, Level = 8 },
            SeedChooserPolicyKind.FirstTime);
        Check("r22 first-time first-pass level1..7 auto fills mNumPackets=GetSeedsAvailable(profile.Level=8)=7 capped at cap6 -> first6",
            !ftAuto8.ShowChooser && ftAuto8.RetailSeedsAvailable == 7 && ftAuto8.AutoSeeds.Count == 6 &&
            ftAuto8.AutoSeeds.SequenceEqual(new[]
            {
                "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "SNOW_PEA",
            }));

        SeedProfile(firstSix, finished: true, level: 50);
        Rebuild("first-time");
        Check("r22 first-time mode finished adventure replay 1-1: SeedChooser required6 pool7",
            _runtime.ChooserDecision is
            {
                Policy: SeedChooserPolicyKind.FirstTime, ShowChooser: true, AvailableCount: 7,
                EffectiveCapacity: 6, Required: 6, RetailSeedsAvailable: 49, AutoSeeds.Count: 0,
            } && _runtime.ChooserEnabled);
        _runtime.SeekTo(_runtime.IntroEndTick);
        Check("r22 first-time replay 1-1 runtime enters the same SeedChooser phase",
            _runtime.Phase == LevelPhase.Chooser && ChooserPool().Count == 7 && RequiredChooserCount() == 6);

        // ---- retail GetSeedsAvailable formula + precedence (data/global/CLI) ----
        var retailChecks = new (int Level, int Expected)[]
        {
            (1, 1), (2, 2), (3, 3), (4, 4), (5, 4), (6, 5), (7, 6), (8, 7), (11, 9), (50, 40),
        };
        var retailOk = retailChecks.All(pair =>
            SeedChooserPolicy.RetailSeedsAvailable(new SeedChooserProfile { Level = pair.Level }) == pair.Expected);
        Check("r22 retail GetSeedsAvailable formula: L1..8=[1..7 with L5=4], L11=9, L50=40, finished=49",
            retailOk && SeedChooserPolicy.RetailSeedsAvailable(new SeedChooserProfile
            { AdventureFinished = true, Level = 3 }) == 49);
        Check("r22 policy precedence: CLI > data chooser.policy > env PVZ_CHOOSER_POLICY > default unlock-count",
            SeedChooserPolicy.ResolvePolicy(null, null, null) == SeedChooserPolicyKind.UnlockCount &&
            SeedChooserPolicy.ResolvePolicy(null, null, "first-time") == SeedChooserPolicyKind.FirstTime &&
            SeedChooserPolicy.ResolvePolicy("first-time", null, "unlock-count") == SeedChooserPolicyKind.FirstTime &&
            SeedChooserPolicy.ResolvePolicy("first-time", "unlock-count", "first-time") == SeedChooserPolicyKind.UnlockCount);

        // ================= r123 “重选上次卡牌”: profile persistence + animated replay =================
        var r123Profile = SeedProfile(firstSix); // 7 valid unlocks -> chooser pool 7, required 6
        Rebuild();
        _runtime.SeekTo(_runtime.IntroEndTick);
        SettleChooserForTest();
        var r123Fresh = _chooserUiPhase == ChooserUiPhase.Interactive && _chooserLastPicks.Count == 0 &&
            !ChooserReselectEnabled && _chooserSelection.Count == 0;
        var r123NoHistoryClick = HandleChooserClick(ChooserReselectRectForTest().GetCenter());
        Check("r123 no history: Reselect is disabled, click is consumed, nothing is picked, no crash",
            r123Fresh && r123NoHistoryClick && _chooserSelection.Count == 0 && _chooserSeedsInBank == 0 &&
            _runtime.Phase == LevelPhase.Chooser && !_chooserReselectActive);

        // Manually bank 3 cards (indices 5,1,3): the exact bank order must be saved by Let's Rock.
        foreach (var seedIndex in new[] { 5, 1, 3 })
            HandleChooserClick(ChooserSlotCenterForTest(seedIndex));
        AdvanceChooserForTest(SeedChooserLayout.FlightTicks);
        var r123ExpectedManual = new[] { "SNOW_PEA", "SUNFLOWER", "WALL_NUT" };
        var r123ManualOk = _chooserSelection.SequenceEqual(r123ExpectedManual) && _chooserSeedsInBank == 3 &&
            _chooserSeedsInFlight == 0 && ChooserStartEnabled && !ChooserReselectEnabled; // no history yet
        var r123Confirmed = HandleChooserClick(ChooserStartCenterForTest());
        var r123Stored = UserProfileStore.LoadOrCreate().LastSeedChoice ?? new List<string>();
        Check("r123 Let's Rock persists the exact bank order to the profile JSON on disk",
            r123ManualOk && r123Confirmed && _runtime.Phase == LevelPhase.LawnLay &&
            r123Stored.SequenceEqual(r123ExpectedManual) && _chooserLastPicks.SequenceEqual(r123ExpectedManual) &&
            File.ReadAllText(r123Profile).Contains("LastSeedChoice"));

        // Reopen the same profile/level with an empty bank: history is loaded from disk.
        Rebuild();
        _runtime.SeekTo(_runtime.IntroEndTick);
        SettleChooserForTest();
        Check("r123 reopened chooser loads saved history and enables Reselect (fresh empty bank)",
            _chooserUiPhase == ChooserUiPhase.Interactive && _chooserLastPicks.SequenceEqual(r123ExpectedManual) &&
            ChooserReselectEnabled && _chooserSelection.Count == 0 && _chooserSeedsInBank == 0);

        var r123Age = _chooserAgeTicks;
        var r123Taps = _audio.CueLog.Count(cue => cue == "sfx:tap.ogg");
        var r123Click = HandleChooserClick(ChooserReselectRectForTest().GetCenter());
        var r123First = ChooserFindSeedById("SNOW_PEA")!;
        var r123Second = ChooserFindSeedById("SUNFLOWER")!;
        Check("r123 click launches the first saved card through the ordinary flying ChooserPickSeed state",
            r123Click && _chooserReselectActive && r123First.State == ChooserSeedState.FlyingToBank &&
            r123First.SeedIndexInBank == 0 && r123First.EndX == SeedChooserLayout.BankPacketX(0, 6) &&
            r123First.EndY == 8 && r123First.TimeStartMotion == r123Age &&
            r123First.TimeEndMotion == r123Age + SeedChooserLayout.FlightTicks &&
            _chooserSeedsInBank == 1 && _chooserSeedsInFlight == 1 &&
            _chooserSelection.SequenceEqual(new[] { "SNOW_PEA" }) && r123Second.State == ChooserSeedState.InChooser &&
            _audio.CueLog.Count(cue => cue == "sfx:tap.ogg") == r123Taps + 2);

        AdvanceChooserForTest(5);
        var r123MidX = SeedChooserLayout.AnimateCurveInt(r123Age, r123Age + 25, r123Age + 5, r123First.StartX, 85);
        var r123MidY = SeedChooserLayout.AnimateCurveInt(r123Age, r123Age + 25, r123Age + 5, r123First.StartY, 8);
        Check("r123 tick+5: first card is mid EASE_IN_OUT flight; second not launched before the 10-tick stagger",
            r123First.State == ChooserSeedState.FlyingToBank && r123First.X == r123MidX && r123First.Y == r123MidY &&
            r123MidX != r123First.StartX && r123MidX != 85 && r123Second.State == ChooserSeedState.InChooser &&
            _chooserSeedsInFlight == 1 && _chooserSeedsInBank == 1);

        var r123BeforeReentry = _chooserSelection.Count;
        var r123StartBlocked = HandleChooserClick(ChooserStartCenterForTest());
        var r123SeedBlocked = HandleChooserClick(ChooserSlotCenterForTest(0));
        var r123ReselectBlocked = HandleChooserClick(ChooserReselectRectForTest().GetCenter());
        var r123MenuBlocked = HandleChooserClick(ChooserMenuCenterForTest());
        var r123KeyBlocked = !OpenChooserMenuFromKey();
        Check("r123 during flight: Start, seed toggle, repeated Reselect, Menu click and Esc are all swallowed",
            r123StartBlocked && r123SeedBlocked && r123ReselectBlocked && r123MenuBlocked && r123KeyBlocked &&
            !_paused && _runtime.Phase == LevelPhase.Chooser && _chooserUiPhase == ChooserUiPhase.Interactive &&
            _chooserReselectActive && _chooserReselectPlanned == 3 && _chooserReselectLaunched == 1 &&
            _chooserSelection.Count == r123BeforeReentry && _chooserSeedsInFlight == 1 && _chooserSeedsInBank == 1 &&
            r123First.State == ChooserSeedState.FlyingToBank && r123Second.State == ChooserSeedState.InChooser);

        AdvanceChooserForTest(5);
        Check("r123 tick+10: second saved card launches in its own 25-tick flight; slots/bank increment",
            r123Second.State == ChooserSeedState.FlyingToBank && r123Second.SeedIndexInBank == 1 &&
            r123Second.TimeStartMotion == r123Age + 10 && r123Second.TimeEndMotion == r123Age + 35 &&
            r123Second.EndX == SeedChooserLayout.BankPacketX(1, 6) && r123First.State == ChooserSeedState.FlyingToBank &&
            _chooserSeedsInFlight == 2 && _chooserSeedsInBank == 2 && _chooserReselectActive);

        AdvanceChooserForTest(55);
        var r123BankOk = true;
        for (var slot = 0; slot < 3; slot++)
        {
            var seed = ChooserFindSeedById(r123ExpectedManual[slot])!;
            r123BankOk &= seed.State == ChooserSeedState.InBank && seed.SeedIndexInBank == slot &&
                seed.X == SeedChooserLayout.BankPacketX(slot, 6) && seed.Y == 8;
        }
        Check("r123 all three saved cards land in bank order; sequencer ends; Start on, Reselect off",
            r123BankOk && _chooserSelection.SequenceEqual(r123ExpectedManual) && _chooserSeedsInBank == 3 &&
            _chooserSeedsInFlight == 0 && !_chooserReselectActive && ChooserStartEnabled && !ChooserReselectEnabled &&
            _chooserUiPhase == ChooserUiPhase.Interactive);

        var r123Confirm2 = HandleChooserClick(ChooserStartCenterForTest());
        var r123Stored2 = UserProfileStore.LoadOrCreate().LastSeedChoice ?? new List<string>();
        Check("r123 after animated replay Let's Rock confirms the replayed picks and keeps them saved",
            r123Confirm2 && _runtime.Phase == LevelPhase.LawnLay &&
            _runtime.ChooserSelected.SequenceEqual(r123ExpectedManual) && r123Stored2.SequenceEqual(r123ExpectedManual));

        // An auto-carried level (no chooser, no Let's Rock) must never write or erase the memory.
        var r123AutoProfile = SeedProfile(new[] { "SUNFLOWER" });
        Rebuild();
        _runtime.SeekTo(_runtime.IntroEndTick);
        Check("r123 auto-carried level without a chooser leaves LastSeedChoice absent/untouched",
            _runtime.Phase != LevelPhase.Chooser && _runtime.AutoCardSeedIds.Count == 2 &&
            UserProfileStore.LoadOrCreate().LastSeedChoice == null &&
            !File.ReadAllText(r123AutoProfile).Contains("LastSeedChoice"));

        // r123 resume interaction: restored chooser picks are already chosen; Reselect tops up only the missing saved cards.
        SeedProfile(firstSix);
        Rebuild();
        _runtime.SeekTo(_runtime.IntroEndTick);
        SettleChooserForTest();
        foreach (var seedIndex in new[] { 5, 1, 3 }) HandleChooserClick(ChooserSlotCenterForTest(seedIndex));
        AdvanceChooserForTest(SeedChooserLayout.FlightTicks);
        HandleChooserClick(ChooserStartCenterForTest()); // saves [SNOW_PEA,SUNFLOWER,WALL_NUT]
        Rebuild();
        _runtime.SeekTo(_runtime.IntroEndTick);
        SettleChooserForTest();
        RestoreChooserSelection(new[] { "WALL_NUT", "PEASHOOTER" }); // what a chooser-phase mid-level resume restores
        var r123ResumeBefore = _chooserSeedsInBank == 2 && _chooserSelection.SequenceEqual(new[] { "WALL_NUT", "PEASHOOTER" }) &&
            ChooserReselectEnabled;
        HandleChooserClick(ChooserReselectRectForTest().GetCenter());
        AdvanceChooserForTest(200);
        Check("r123 resumed chooser: restored picks stay; Reselect only tops up missing saved cards in saved order",
            r123ResumeBefore && _chooserSelection.SequenceEqual(new[] { "WALL_NUT", "PEASHOOTER", "SNOW_PEA", "SUNFLOWER" }) &&
            _chooserSeedsInBank == 4 && _chooserSeedsInFlight == 0 && !_chooserReselectActive && !ChooserReselectEnabled);

        GD.Print($"LEVEL CHOOSER SELFTEST done passes={_selftestPasses} failures={_selftestFailures}");
        System.Environment.SetEnvironmentVariable("PVZ_PROFILE_PATH", previousProfile);
        _chooserPolicyOverride = previousPolicyOverride;
        try { Directory.Delete(tempDirectory, true); } catch { }
        if (!string.IsNullOrEmpty(_selftestGuardProfilePath)) { try { File.Delete(_selftestGuardProfilePath); } catch { } }
        GetTree().Quit(_selftestFailures == 0 ? 0 : 1);
    }


    private void RunSelfTest()
    {
        if (_selfTestModeUnlock)
        {
            RunModeUnlockSelfTest();
            return;
        }
        // v1.1.3 v113-bowlingplants: dedicated WNB suite (nuts are real P_xx plant actors).
        // v1.1.6 V116-save: the two standalone WNB mini-games instead run the resume
        // round-trip suite (adventure 1-5 keeps the plant-entity suite).
        if (_runtime != null && _runtime.WallnutBowlingActive)
        {
            if (string.Equals(_definition.Id, MiniGameCatalog.WallnutBowlingLevelId, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(_definition.Id, MiniGameCatalog.WallnutBowling2LevelId, StringComparison.OrdinalIgnoreCase))
                RunWallnutBowlingResumeV116SelfTest();
            else
                RunWallnutBowlingPlantsV113SelfTest();
            return;
        }
        // v1.0.28 I,Zombie: dedicated suite in LevelScene.IZombie.SelfTests.cs.
        if (IZombieNameKey(_definition.Id).Length > 0)
        {
            RunIZombieSelfTest();
            RunIZombieBrainHealthV1110RuntimeChecks(); // v1.1.10 v1110-brain: IZ brain health readout real-runtime checks
            return;
        }
        // v1.1.6 V116-save: survival end-to-end resume replay suite (counter==1 checkpoint,
        // repick Chooser + carry/ChooserSelection, stage>0 Battle, final stage, bad-state reject).
        if (_runtime != null && _runtime.IsSurvivalMode)
        {
            RunSurvivalResumeV116SelfTest();
            return;
        }
        if (_selfTestChooser)
        {
            RunChooserPolicySelfTest();
            return;
        }
        if (string.Equals(_definition.Id, "1-2", StringComparison.Ordinal))
        {
            RunSelfTest12();
            return;
        }
        // v1.1.9 v119-poolice: real 4-1 night fog/pool runtime suite (frozen lake water at the water edge).
        if (string.Equals(_definition.Id, "4-1", StringComparison.Ordinal))
        {
            RunPoolIceV119SelfTest();
            return;
        }
        if (!string.Equals(_definition.Id, "1-1", StringComparison.Ordinal))
        {
            GD.Print($"LEVEL SELFTEST SKIP: no bespoke selftest suite for {_definition.Id}; use real gameplay acceptance");
            GetTree().Quit(0);
            return;
        }
        GD.Print("LEVEL SELFTEST begin");
        // Never touch the player's real user://profile.json while exercising NEXT LEVEL.
        var selftestProfileBefore = System.Environment.GetEnvironmentVariable("PVZ_PROFILE_PATH");
        var selftestProfilePath = Path.Combine(Path.GetTempPath(), $"pvz-level-selftest-{System.Environment.ProcessId}.json");
        try { if (File.Exists(selftestProfilePath)) File.Delete(selftestProfilePath); } catch { }
        System.Environment.SetEnvironmentVariable("PVZ_PROFILE_PATH", selftestProfilePath);
        // Policy snapshot is read when the runtime is built; rebuild with the fresh isolated profile.
        RebuildActorsAndRuntime();
        Check("definition is schema v3", _definition.SchemaVersion == 3);
        Check("1-1 intro/lawn/chooser/ready sections present",
            _definition.Intro != null && _definition.Lawn != null &&
            _definition.Chooser == null && _definition.ReadySetPlant != null);
        Check("1-1 is a normal adventure level with the 1051 level1 tutorial data (v1.0.23)",
            _definition.Type == "adventure" &&
            _definition.Tutorial is { Enabled: true, Kind: "level1", InitialState: 1 } tutorial11 &&
            tutorial11.PlantsToComplete == 2 && tutorial11.BlockSpawningStates.SequenceEqual(new[] { 1, 2, 3 }) &&
            tutorial11.Entries.Any(entry => entry.State == 1 && entry.AdviceKey == "ADVICE_CLICK_SEED_PACKET" && entry.MessageStyle == "TutorialLevel1Stay" && entry.ArrowSlot == 0) &&
            tutorial11.Entries.Any(entry => entry.State == 3 && entry.AdviceKey == "ADVICE_PLANTED_PEASHOOTER" && entry.SunCountdownTicks == 200) &&
            tutorial11.Entries.Any(entry => entry.State == 4 && entry.AdviceKey == "ADVICE_ZOMBIE_ONSLAUGHT" && entry.ZombieCountdownTicks == 100 && entry.ZombieCountdownStartTicks == 100) &&
            tutorial11.TimerAdvice is { AdviceKey: "ADVICE_CLICK_PEASHOOTER", ArrowSlot: 0 });
        Check("1-1 fresh profile: unlock-count auto-brings Peashooter and skips chooser",
            _runtime.ChooserDecision is
            {
                Policy: SeedChooserPolicyKind.UnlockCount, ShowChooser: false, AvailableCount: 1,
                EffectiveCapacity: 6, Required: 0, Purchases: 0,
            } &&
            _runtime.AutoCardSeedIds.SequenceEqual(new[] { "PEASHOOTER" }) && !_runtime.ChooserEnabled);
        Check("initial phase is Intro", _runtime.Phase == LevelPhase.Intro);
        Check("preview actors spawned", _runtime.PreviewSpawned && _runtime.PreviewHandles.Count == 5);
        Check("preview actors use Z_01", _runtime.PreviewHandles.All(handle => handle.ActorId == "Z_01"));
        Check("preview actors AI disabled", _runtime.PreviewHandles.All(handle => !handle.AiEnabled));
        var previewNow = ActivePreviewActors();
        var previewIdleNames = previewNow.Select(actor => actor.State.IdleAnimation).ToList();
        var previewIdleRangesOk = previewNow.All(actor =>
        {
            var state = actor.State;
            var idle = state.Definition.Idle;
            if (idle == null || !state.IdleChosen || actor.Sprite?.Body?.CurrentAnimation?.Name != state.IdleAnimation)
                return false;
            var isVariant = state.IdleAnimation == idle.VariantAnimation;
            var min = isVariant ? idle.VariantRateMin : idle.AnimationRateMin;
            var max = isVariant ? idle.VariantRateMax : idle.AnimationRateMax;
            return state.IdleRateFps >= min - 1e-3f && state.IdleRateFps <= max + 1e-3f &&
                   state.IdleStartNormalized >= 0f && state.IdleStartNormalized <= idle.StartTimeMax;
        });
        Check("preview 5 idle rolls include both anim_idle and anim_idle2 (seed 20261213; per-slot fallback streams)",
            previewNow.Count == 5 && previewIdleNames.Contains("anim_idle") &&
            previewIdleNames.Contains("anim_idle2") && previewIdleRangesOk);
        Check("preview actor streams are independent per level/slot",
            Enumerable.Range(0, 5).Select(slot => LevelRuntime.PreviewActorSeed(20261213u, 1, slot)).Distinct().Count() == 5 &&
            LevelRuntime.PreviewActorSeed(20261213u, 1, 0) != LevelRuntime.PreviewActorSeed(20261213u, 2, 0) &&
            LevelRuntime.PreviewActorSeed(20261213u, 1, 0) == LevelRuntime.PreviewActorSeed(20261213u, 1, 0));
        Check("preview 5x5 slots distinct", _runtime.StreetSlots.Select(slot => (slot.Column, slot.Row)).Distinct().Count() == 5);
        Check("preview hides mustache/tongue/cone/pail",
            _bridge.SpawnRequests.All(request =>
                request.HideTracks.Contains("Zombie_mustache") &&
                request.HideTracks.Contains("anim_tongue") &&
                request.HideTracks.Contains("anim_cone") &&
                request.HideTracks.Contains("anim_bucket")));
        Check("preview music from track start",
            _audio.LastMusicTrack == "chooseyourseeds" &&
            Math.Abs(_audio.LastMusicStartAt) < 1e-9 &&
            Math.Abs(_audio.LastMusicLoopOffset - 3.598844) < 1e-6);

        var camera = new LevelSceneMath.CameraTrack(_definition.Intro!.Camera.Keyframes, _definition.Intro.Camera.Easing);
        Check("camera source path -220 -> 380 -> 0",
            Math.Abs(camera.Evaluate(0) + 220) < 0.01f &&
            Math.Abs(camera.Evaluate(1500) + 220) < 0.01f &&
            Math.Abs(camera.Evaluate(3500) - 380) < 0.01f &&
            Math.Abs(camera.Evaluate(4500) - 380) < 0.01f &&
            Math.Abs(camera.Evaluate(6000)) < 0.01f);
        Check("camera speeds 0.30 / -0.2533 px per tick with 1000t street hold",
            Math.Abs(camera.AverageSpeed(1500, 3500) - 0.30f) < 0.0001f &&
            Math.Abs(camera.AverageSpeed(4500, 6000) + 380f / 1500f) < 0.0001f &&
            Math.Abs(camera.Speed(2500) - 0.45f) < 0.0001f &&
            Math.Abs(camera.Evaluate(3500) - camera.Evaluate(4500)) < 0.01f);
        Check("intro/sod source timeline 6000",
            _runtime.IntroEndTick == 6000 && _runtime.SodStartTick == 6000);

        Check("sod particles render above SodRoll",
            LevelSceneMath.SodRenderZ("top", 1) > LevelSceneMath.SodRenderZ("top", 0) &&
            _definition.Lawn!.Particles.All(particle =>
                particle.Order > (_definition.Lawn.SodRoll?.Order ?? int.MinValue)));
        Check("mower shadow anchor x-7/y+47",
            LevelSceneMath.MowerShadowAnchor(10f, 300f) == (3f, 347f));
        Check("mower idle cached +6/+19 scale 0.85",
            LevelSceneMath.MowerIdleDrawAnchor(10f, 300f) == (16f, 319f) &&
            Math.Abs(LevelSceneMath.MowerIdleScale - 0.85f) < 1e-6);
        Check("sun money flash is 70 ticks, red windows counter%20<10",
            !SunMoneyFlashOn(70) && SunMoneyFlashOn(69) && SunMoneyFlashOn(60) &&
            !SunMoneyFlashOn(59) && SunMoneyFlashOn(49) && !SunMoneyFlashOn(39) &&
            SunMoneyFlashOn(29) && !SunMoneyFlashOn(19) && SunMoneyFlashOn(9) &&
            !SunMoneyFlashOn(0));
        Check("1-1 card packet is composed at runtime (no baked packet map) at source screen x=95",
            _definition.Ui!.CardPackets.Count == 0 &&
            SeedPacketX(0, 1) == 95 && SeedPacketY == 8 &&
            _packetRenderer.IsReady("PEASHOOTER") &&
            _packetRenderer.CachedArt["PEASHOOTER"].BodyDefinition == "PeaShooterSingle" &&
            _packetRenderer.FindCost("PEASHOOTER") == 100);

        _runtime.TriggerHugeWave();
        Check("hugewave cue persistent recorded", _audio.CueLog.Contains("persistent:hugewave") && _runtime.HugeWaveCueCount == 1);

        _runtime.SeekTo(7000);
        Check("lawn lay phase after intro", _runtime.Phase == LevelPhase.LawnLay);
        Check("sod progress 50% at tick 7000", Math.Abs(_runtime.SodProgress - 0.5f) < 0.001f);
        Check("mower row2 enters at tick 8200", Math.Abs(_runtime.MowerStartTick(2) - 8200f) < 0.5f);
        Check("SodRoll visible while rolling", _runtime.SodRollVisible);
        Check("seed bank still hidden during sod", _runtime.SeedBankSlideOffsetY < -1f);
        Check("mower hidden during sod", !_runtime.IsMowerVisible(2));
        Check("1-1 first-run has no READY cue: preview music stop at 6550/200 is immediate (not held)",
            _runtime.PreviewMusicFaded && !_audio.PreviewStopPending && !_audio.PreviewMusicHeld &&
            _audio.DeferredPreviewStops == 0 && _audio.StopMusicCount == 1);

        // Source CutScene mower intro = 250 timeline ms = 25 updates (not 100 updates):
        // row2 starts 8200, so at +120 ms it is 12/25 through the double smoothstep.
        _runtime.SeekTo(8320);
        Check("mower rolling in follows source EASE_IN_OUT (250 ms, 25 updates)",
            _runtime.MowerPhaseFor(2) == MowerPhase.Intro &&
            _runtime.IsMowerVisible(2) && _runtime.MowerX(2) < -96f && _runtime.MowerX(2) > -98f);
        _runtime.SeekTo(8450);
        Check("seed bank slid in", Math.Abs(_runtime.SeedBankSlideOffsetY) < 0.01f);
        Check("mower idle at -21 after 250 ms roll-in (8200 -> 8450)",
            _runtime.MowerPhaseFor(2) == MowerPhase.Idle &&
            Math.Abs(_runtime.MowerX(2) + 21f) < 0.01f);
        Check("sod complete", Math.Abs(_runtime.SodProgress - 1f) < 0.001f);

        Check("story label resolves", !string.IsNullOrWhiteSpace(_runtime.HouseLabel));
        Check("1-1 ReadySetPlant data kept for replay, gated off in first-time adventure (1051 mReady=0)",
            _definition.ReadySetPlant is { Enabled: true, FirstAdventureEnabled: false } readyOverride &&
            readyOverride.X == 400 && readyOverride.Y == 324 && !_runtime.ReadySetPlantEnabled &&
            LevelRuntime.IsReadySetPlantActive(readyOverride, firstTimeAdventure: true) == false &&
            LevelRuntime.IsReadySetPlantActive(readyOverride, firstTimeAdventure: false));
        Check("ready banner has no subtitle text (single language art only)",
            string.IsNullOrEmpty(_definition.ReadySetPlant!.TextZh) &&
            string.IsNullOrEmpty(_definition.ReadySetPlant.TextEn));
        Check("ready banner assets present",
            _assets.Texture(_definition.ReadySetPlant!.BannerReady) != null &&
            _assets.Texture(_definition.ReadySetPlant.BannerSet) != null &&
            _assets.Texture(_definition.ReadySetPlant.BannerPlant) != null);
        Check("CN ready art present (汉化版美术)",
            _assets.Texture("locale/cn_shared/reanim/StartReady.png") != null &&
            _assets.Texture("locale/cn_shared/reanim/StartSet.png") != null &&
            _assets.Texture("locale/cn_shared/reanim/StartPlant.png") != null);

        _runtime.SeekTo(_runtime.ReadySetPlantStartTick);
        Check("1-1 first-run no READY phase: Battle starts exactly at 8550 with tutorial state1 at mainCounter 1",
            _runtime.Phase == LevelPhase.Battle && _runtime.TimelineTick == 8550 && _runtime.BattleStartTick == 8550 &&
            _runtime.BattleTick == 1 && _runtime.TutorialState == 1 && _runtime.TutorialStarted &&
            _runtime.BoardAdviceKey == "ADVICE_CLICK_SEED_PACKET" &&
            !_runtime.ReadySetPlantEnabled && !_runtime.ReadyBannerVisible);
        Check("1-1 first-run READY banner/cue never shown; preview stop not held",
            !_audio.CueLog.Any(cue => cue.Contains("readysetplant", StringComparison.OrdinalIgnoreCase)) &&
            !_audio.PreviewStopPending && !_audio.PreviewMusicHeld && _audio.DeferredPreviewStops == 0);
        _runtime.SeekTo(_runtime.BattleStartTick + 100);
        Check("battle phase", _runtime.Phase == LevelPhase.Battle);
        Check("1-1 original tutorial state 1 at mainCounter 1: CLICK_SEED_PACKET via shared BoardAdvice (y400 h110) + packet 0 flash + arrow",
            _runtime.TutorialState == 1 && _runtime.TutorialStarted &&
            _runtime.BoardAdviceKey == "ADVICE_CLICK_SEED_PACKET" &&
            _runtime.BoardAdviceMessageStyle == BoardAdviceStyle.TutorialLevel1Stay &&
            _runtime.BoardAdviceTicksRemaining > 0 &&
            _runtime.TutorialFlashCardSlot == 0 && _runtime.TutorialArrowVisible && _runtime.TutorialArrowSlot == 0 &&
            _definition.Presentation?.HintBand == null);
        Check("phase log Intro->LawnLay->Battle (no ReadySetPlant in first-run 1-1)",
            _runtime.PhaseLog.Any(line => line.Contains(":Intro:", StringComparison.Ordinal)) &&
            _runtime.PhaseLog.Any(line => line.Contains(":LawnLay:", StringComparison.Ordinal)) &&
            _runtime.PhaseLog.Any(line => line.Contains(":Battle:", StringComparison.Ordinal)) &&
            _runtime.PhaseLog.Count(line => line.Contains(":ReadySetPlant:", StringComparison.Ordinal)) == 0);
        Check("preview actors removed at battle start (source)", _runtime.PreviewRemoved && _bridge.ActiveCount == 0);
        Check("battle music started from data", _runtime.BattleMusicStarted &&
            _audio.LastMusicTrack == _definition.Music.Track &&
            Math.Abs(_audio.LastMusicLoopOffset - _definition.Music.LoopOffsetSeconds) < 1e-6);
        Check("preview music faded at source tick", _runtime.PreviewMusicFaded);
        Check("1-1 single card uses source screen x=95", CardArtRect(0).Position == new Vector2(95, 8));
        Check("10-slot source x 89..548", SeedPacketX(0, 10) == 89 && SeedPacketX(9, 10) == 548);
        Check("menu button source rect", MenuRect.Position == new Vector2(681, 0) && MenuRect.Size.X == 117);
        Check("wave meter hidden before first zombie", !IsFlagMeterVisible());
        Check("sod particle texture loaded", _sodParticles.Texture != null);
        Check("wave meter uses original assets",
            _assets.Texture("FlagMeter.png") != null &&
            _assets.Texture("FlagMeterParts.png") != null &&
            _assets.TextureLocalized("FlagMeterLevelProgress.png") != null);
        _runtime.TriggerHugeWave();
        Check("hugewave crosses seasons/phases", _runtime.HugeWaveCueCount == 2 && _audio.PersistentSfxCount >= 2);
        _runtime.CollectSun(25);
        Check("sun collect produces no +25/particles",
            _runtime.SunCollectedCount == 1 && _runtime.SunFloatingTextCount == 0 &&
            _runtime.SunParticleBurstCount == 0 &&
            !LevelSceneMath.SunCollect.SpawnsFloatingPlus25 &&
            !LevelSceneMath.SunCollect.SpawnsParticles);

        Check("battle card from seedBank", _runtime.BattleCards.Count == 1 &&
            _runtime.BattleCards[0].SeedId == "PEASHOOTER" &&
            _runtime.BattleCards[0].ActorId == "P_01" &&
            _runtime.BattleCards[0].Cost == 100);
        _runtime.AutoDemo = true;
        _runtime.SeekTo(_runtime.BattleStartTick + 4000);
        Check("battle plants two P_01 actors", _runtime.PlantsPlaced >= 2 &&
            _bridge is IActorCombatBridge combatBridge &&
            combatBridge.SnapshotActors().Count(snapshot => snapshot.IsPlant && snapshot.IsAlive) >= 2);
        Check("battle first Z_01 wave spawned", _runtime.WaveIndex >= 1 &&
            _bridge.SpawnRequests.Any(request => request.ActorId == "Z_01" && !request.IsPreview));
        Check("1-1 tutorial completed (state 4) after two peashooters; no legacy hint band loop",
            _runtime.TutorialState == 4 && _runtime.TutorialDone &&
            _definition.Presentation?.HintBand == null);
        Check("wave meter visible after first wave", IsFlagMeterVisible());
        Check("battle projectile/damage events reached host",
            _runtime.ActorEvents.Any(sceneEvent => sceneEvent.Kind == "Damaged" || sceneEvent.Kind == "Died"));
        Check("sun collection still has no +25/particles",
            _runtime.SunCollectedCount > 1 && _runtime.SunFloatingTextCount == 0 &&
            _runtime.SunParticleBurstCount == 0);
        var sunBefore = _runtime.Sun;
        _runtime.SpawnSun(25, 400f, 200f);
        Check("sun click starts flight without adding",
            _runtime.CollectSunAt(new Vector2(400f, 200f)) && _runtime.Sun == sunBefore &&
            _runtime.Suns.Any(sun => sun.Collected));
        Check("sun flight target is the SeedBank sun icon",
            _runtime.SunCollectTarget == new Vector2(45f, 30f) &&
            _runtime.SunCollectTarget != new Vector2(15f, 0f));
        for (var i = 0; i < 120 && _runtime.Sun == sunBefore; i++)
            _runtime.Step();
        Check("sun arrives then adds money", _runtime.Sun >= sunBefore + 25);

        Check("mower shadow is source top-left cel rect",
            MowerShadowRect(10f, 300f, 0f) == new Rect2(3f, 347f, MowerShadowWidth, MowerShadowHeight));
        Check("mower z interleaves by row: above same-row zombie, below next-row actors and HUD",
            _mowerLayer.ZIndex == 5 && _hudLayer.ZIndex > 5 + RowBandZ.Mower(4) &&
            _mowerNodes.Count > 0 && _mowerNodes.All(pair =>
                pair.Value.GetParent() == _mowerLayer &&
                pair.Value.ZIndex == RowBandZ.Mower(pair.Key) &&
                5 + pair.Value.ZIndex > 5 + RowBandZ.DancerArm(pair.Key) &&
                5 + pair.Value.ZIndex < 5 + RowBandZ.Plant(pair.Key + 1)));
        Check("v1.0.12 mower shadow shares the mower row band above plants/zombies and before the body",
            _mowerShadowLayers.Length == BoardGeometry.MaxRows && _mowerShadowLayers.All(layer =>
            {
                var row = Array.IndexOf(_mowerShadowLayers, layer);
                return layer.ZIndex == 5 + RowBandZ.Mower(row) && layer.GetParent() == this && layer.Visible &&
                    layer.ZIndex > 5 + RowBandZ.DancerArm(row) &&
                    layer.ZIndex > 5 + RowBandZ.Projectile(row) &&
                    layer.ZIndex < 5 + RowBandZ.Plant(row + 1);
            }));
        Check("selected packet uses full cooldown dark, no outline",
            CardDarkHeight(selected: true, cooldownTicks: 0, rechargeTicks: 0) == SeedPacketHeight &&
            CardDarkHeight(selected: false, cooldownTicks: 750, rechargeTicks: 750) == SeedPacketHeight &&
            Math.Abs(CardDarkHeight(selected: false, cooldownTicks: 375, rechargeTicks: 750) - 36f) < 0.01f);
        // r6: the pause/restart/options UI is drawn only from the native assets-r6 pack
        // (r6_native_ui.json). The old screenshot cutouts pause_panel*.png / pause_dialog.png
        // are no longer referenced by this scene.
        Check("native Options panel + widget assets present (no screenshot cutout)",
            _assets.Texture("options_panel_cn.png") != null && _assets.Texture("options_panel_en.png") != null &&
            _assets.Texture("options_sliderslot.png") != null && _assets.Texture("options_sliderknob2.png") != null &&
            _assets.Texture("options_checkbox0.png") != null && _assets.Texture("options_checkbox1.png") != null &&
            _assets.Texture("button_left.png") != null && _assets.Texture("button_middle.png") != null &&
            _assets.Texture("button_right.png") != null && _assets.Texture("button_down_left.png") != null &&
            _assets.Texture("options_backtogamebutton0.png") != null &&
            _assets.Texture("options_backtogamebutton2.png") != null);
        Check("native LawnDialog 13 tiles + header + inset fonts present",
            _assets.Texture("dialog_header.png") != null && _assets.Texture("dialog_topleft.png") != null &&
            _assets.Texture("dialog_topmiddle.png") != null && _assets.Texture("dialog_topright.png") != null &&
            _assets.Texture("dialog_centerleft.png") != null && _assets.Texture("dialog_centermiddle.png") != null &&
            _assets.Texture("dialog_centerright.png") != null && _assets.Texture("dialog_bottomleft.png") != null &&
            _assets.Texture("dialog_bottommiddle.png") != null && _assets.Texture("dialog_bottomright.png") != null &&
            _assets.Font("DwarvenTodcraft24") != null && _assets.Font("DwarvenTodcraft18GreenInset") != null &&
            _assets.Font("DwarvenTodcraft18BrightGreenInset") != null);
        Check("GAME PAUSED source rect 413x418 @ (193,91)",
            PauseDialogRect == new Rect2(193, 91, 413, 418) &&
            PauseDialogButtonRect == new Rect2(243, 427, 301, 46));
        Check("Restart confirm uses the native LawnDialog box (not the pause box)",
            RestartConfirmDialogRect == new Rect2(193, 146, 413, 310) &&
            ConfirmRestartYesRect == new Rect2(224, 374, 163, 46) &&
            ConfirmRestartNoRect == new Rect2(400, 374, 163, 46));
        Check("native Options widgets use source screen rects",
            OptionsMusicSliderRect == new Rect2(387, 167, 135, 40) &&
            OptionsSfxSliderRect == new Rect2(387, 194, 135, 40) &&
            OptionsAccelerationCheckRect == new Rect2(471, 226, 46, 45) &&
            OptionsFullscreenCheckRect == new Rect2(472, 257, 46, 45));
        var pauseZombieDefinition = _pauseDialogZombie?.Definition;
        var pauseZombieAnimation = _pauseDialogZombie?.CurrentAnimation;
        Check("pause dialog uses original Zombie_paper/Z_06 anim_idle 0..24 25f @12fps (not Z_01)",
            _pauseDialogZombie != null && pauseZombieDefinition != null && pauseZombieAnimation != null &&
            string.Equals(pauseZombieDefinition.Name, "Zombie_paper", StringComparison.OrdinalIgnoreCase) &&
            Math.Abs(pauseZombieDefinition.Fps - 12f) < 1e-4f &&
            pauseZombieAnimation.Name == "anim_idle" &&
            pauseZombieAnimation.StartFrame == 0 && pauseZombieAnimation.EndFrame == 24 &&
            pauseZombieAnimation.FrameCount == 25 &&
            pauseZombieDefinition.MissingImageSymbols.Count == 0 &&
            pauseZombieDefinition.FindTrack("Zombie_paper_paper") != null &&
            pauseZombieDefinition.FindTrack("Zombie_paper_hands") != null &&
            Math.Abs(_pauseDialogZombie.Speed - 1f) < 1e-4f &&
            !_pauseDialogZombie.AutoAdvance && !_pauseDialogZombie.Visible &&
            _pauseDialogZombie.HiddenTracks.Count == 0 &&
            _pauseDialogZombie.Tint == Colors.White && _pauseDialogZombie.Opacity == 1f &&
            _pauseDialogZombie.Modulate == Colors.White && _pauseDialogZombie.SelfModulate == Colors.White &&
            _pauseDialogZombie.Position == PauseDialogZombieOrigin &&
            _pauseDialogZombie.Scale == new Vector2(1f, 1f) &&
            _pauseDialogZombie.ZIndex == 0 &&
            PauseDialogZombieOrigin == new Vector2(337f, 220f));
        Check("ESC menu source button rects (r106: Restart/MainMenu/MoreSettings stacked above original Back)",
            PauseRestartRect == new Rect2(295, 303, 209, 46) &&
            PauseMainMenuRect == new Rect2(295, 342, 209, 46) &&
            PauseMoreSettingsRect == new Rect2(295, 381, 209, 46) &&
            PauseBackToGameRect == new Rect2(218, 432, 360, 100));
        Check("no VIEW_ALMANAC in 1-1 tombstone (source CanShowAlmanac false)",
            !IsAlmanacSlotVisible);
        var tickBeforePause = _runtime.Tick;
        SetPaused(true, dialog: true);
        AdvanceRuntime(1.0);
        Check("Space GAME PAUSED freezes all entity updates",
            _runtime.Tick == tickBeforePause && _paused && _pauseDialog && GetTree().Paused &&
            ProcessMode == ProcessModeEnum.Always);
        // source-r7b §6.2: DoPauseDialog creates a fresh ReanimationWidget on every open;
        // AddReanimation picks fixed anim_idle, LOOP, mAnimTime=0 and mAnimRate=definition
        // fps (12). Board::Update early-returns while paused, but this widget's clock is
        // the dialog's: LevelScene._Process calls Advance(delta); AutoAdvance stays false.
        Check("pause dialog opens at mAnimTime=0 (anim_idle frame 0)",
            _pauseDialogZombie != null && _pauseDialogZombie.Visible && _pauseDialogZombie.IsPlaying &&
            _pauseDialogZombie.Cursor == 0f && _pauseDialogZombie.CurrentGlobalFrame == 0 &&
            _pauseDialogZombie.CurrentAnimation?.Name == "anim_idle" &&
            _pauseDialogZombie.Speed == 1f);
        var zombieCursorAtOpen = _pauseDialogZombie?.Cursor ?? -1f;
        UpdatePauseDialogZombie(0.5);
        var zombieCursorAfter = _pauseDialogZombie?.Cursor ?? -1f;
        // mAnimTime = 0.5*12/25 = 0.24; frame time = mAnimTime*(25-1) = 5.76.
        var expectedHalfSecondCursor = 0.5f * 12f * 24f / 25f;
        Check("GAME PAUSED dialog Zombie_paper anim_idle runs @12fps on the dialog clock while board frozen",
            _pauseDialogZombie != null && _pauseDialogZombie.Visible &&
            _pauseDialogZombie.CurrentAnimation?.Name == "anim_idle" &&
            Math.Abs(zombieCursorAtOpen) < 1e-5f &&
            Math.Abs(zombieCursorAfter - expectedHalfSecondCursor) < 0.01f &&
            _pauseDialogZombie.CurrentGlobalFrame == 5 &&
            _runtime.Tick == tickBeforePause);
        UpdatePauseDialogZombie(25.0 / 12.0);
        Check("Zombie_paper idle loops 25 frames @12fps (25/12 s period)",
            _pauseDialogZombie != null &&
            Math.Abs(_pauseDialogZombie.Cursor - zombieCursorAfter) < 0.02f);
        SetPaused(false);
        Check("resume clears tree pause", !GetTree().Paused && _runtime.Tick == tickBeforePause);
        var zombieCursorAtClose = _pauseDialogZombie?.Cursor ?? -1f;
        UpdatePauseDialogZombie(0.5);
        Check("GAME PAUSED dialog zombie clock stops when the dialog is closed",
            _pauseDialogZombie != null && _pauseDialogZombie.Cursor == zombieCursorAtClose &&
            !_pauseDialogZombie.Visible);
        // Fixed-widget rule: no LoadReanim roll for the pause dialog and no anim_idle2.
        // Every fresh Space open must replay the same anim_idle from mAnimTime=0.
        var fixedIdleOnEveryOpen = true;
        for (var i = 0; i < 16; i++)
        {
            SetPaused(true, dialog: true);
            fixedIdleOnEveryOpen &= _pauseDialogZombie != null &&
                _pauseDialogZombie.CurrentAnimation?.Name == "anim_idle" &&
                _pauseDialogZombie.Definition?.Name == "Zombie_paper" &&
                _pauseDialogZombie.Cursor == 0f && _pauseDialogZombie.Speed == 1f;
            UpdatePauseDialogZombie(0.5);
            fixedIdleOnEveryOpen &= _pauseDialogZombie != null &&
                Math.Abs(_pauseDialogZombie.Cursor - expectedHalfSecondCursor) < 0.01f;
            SetPaused(false);
        }
        Check("pause dialog reopens always restart fixed Zombie_paper/anim_idle at mAnimTime=0",
            fixedIdleOnEveryOpen);
        SetPaused(true, dialog: false);
        Check("ESC Menu pause opens the options tombstone", _paused && !_pauseDialog && GetTree().Paused);
        // Options widgets: sliders drive the shared Music/Sfx buses and persist; checkboxes
        // toggle + persist. Snapshot and restore the user's real settings afterwards.
        var savedMusic = MenuSettings.MusicVolume;
        var savedSfx = MenuSettings.SfxVolume;
        var saved3D = MenuSettings.Acceleration3D;
        var savedFull = MenuSettings.FullScreen;
        // The click/drag fixtures below assume a known knob position (default 0.55 / 0.70).
        // A real user://menu_settings.cfg may restore any SFX value (e.g. 0.584 puts the knob
        // under the fixed x+67.5 bar click, turning it into a drag). Start from deterministic
        // test values without changing any assertion or the persisted user settings, which
        // are restored at the end of this block.
        ApplySliderSetting(0, 0.55f);
        ApplySliderSetting(1, 0.70f);
        var musicBus = AudioServer.GetBusIndex(new StringName("Music"));
        var sfxBus = AudioServer.GetBusIndex(new StringName("Sfx"));
        var musicTrackClick = new Vector2(OptionsMusicSliderRect.Position.X + 20f, OptionsMusicSliderRect.Position.Y + 20f);
        HandlePausePress(musicTrackClick);
        HandlePauseRelease(musicTrackClick);
        Check("Options Music slider track click sets x/135 and the Music bus follows",
            musicBus >= 0 && Math.Abs(MenuSettings.MusicVolume - 20f / 135f) < 0.005f &&
            Math.Abs(AudioServer.GetBusVolumeDb(musicBus) - 20f * MathF.Log10(MenuSettings.MusicVolume)) < 0.05f);
        var knobX0 = Mathf.FloorToInt(MenuSettings.MusicVolume * (OptionsSliderWidth - OptionsSliderKnobWidth));
        var knobGrab = new Vector2(OptionsMusicSliderRect.Position.X + knobX0 + 4f, OptionsMusicSliderRect.Position.Y + 10f);
        HandlePausePress(knobGrab);
        var knobDrag = new Vector2(OptionsMusicSliderRect.Position.X + 4f + 0.8f * (OptionsSliderWidth - OptionsSliderKnobWidth),
            OptionsMusicSliderRect.Position.Y + 10f);
        HandlePausePointerMove(knobDrag);
        HandlePauseRelease(knobDrag);
        Check("Options Music slider drag uses (x-relX)/113",
            Math.Abs(MenuSettings.MusicVolume - 0.8f) < 0.005f &&
            Math.Abs(AudioServer.GetBusVolumeDb(musicBus) - 20f * MathF.Log10(0.8f)) < 0.05f);
        var sfxTrackClick = new Vector2(OptionsSfxSliderRect.Position.X + 67.5f, OptionsSfxSliderRect.Position.Y + 20f);
        HandlePausePress(sfxTrackClick);
        HandlePauseRelease(sfxTrackClick);
        Check("Options Sound FX slider sets SfxVolume and the Sfx bus follows",
            sfxBus >= 0 && Math.Abs(MenuSettings.SfxVolume - 0.5f) < 0.01f &&
            Math.Abs(AudioServer.GetBusVolumeDb(sfxBus) - 20f * MathF.Log10(MenuSettings.SfxVolume)) < 0.05f);
        HandlePauseClick(OptionsAccelerationCheckRect.GetCenter());
        Check("Options 3D Acceleration checkbox toggles and saves",
            MenuSettings.Acceleration3D == !saved3D);
        HandlePauseClick(OptionsAccelerationCheckRect.GetCenter());
        HandlePauseClick(OptionsFullscreenCheckRect.GetCenter());
        Check("Options Full Screen checkbox toggles and saves", MenuSettings.FullScreen == !savedFull);
        HandlePauseClick(OptionsFullscreenCheckRect.GetCenter());
        Check("Options checkboxes toggle back",
            MenuSettings.Acceleration3D == saved3D && MenuSettings.FullScreen == savedFull);
        var persisted = new ConfigFile();
        var persistedError = persisted.Load("user://menu_settings.cfg");
        Check("Options values persist to user://menu_settings.cfg",
            persistedError == Error.Ok &&
            Math.Abs((float)persisted.GetValue("audio", "music", -1.0).AsDouble() - 0.8f) < 0.005f &&
            Math.Abs((float)persisted.GetValue("audio", "sfx", -1.0).AsDouble() - 0.5f) < 0.02f &&
            persisted.GetValue("video", "acceleration3d", !saved3D).AsBool() == saved3D &&
            persisted.GetValue("video", "fullscreen", !savedFull).AsBool() == savedFull);
        ApplySliderSetting(0, savedMusic);
        ApplySliderSetting(1, savedSfx);
        MenuSettings.Acceleration3D = saved3D;
        MenuSettings.FullScreen = savedFull;
        PersistMenuSettings();
        Check("Options settings restored after selftest",
            Math.Abs(MenuSettings.MusicVolume - savedMusic) < 1e-5f &&
            Math.Abs(MenuSettings.SfxVolume - savedSfx) < 1e-5f);
        HandlePauseClick(PauseRestartRect.GetCenter());
        Check("RESTART opens the source confirmation", _paused && _confirmRestart && !_pauseDialog);
        HandlePauseClick(ConfirmRestartNoRect.GetCenter());
        Check("confirm CANCEL closes confirmation and stays paused", _paused && !_confirmRestart);
        SetPaused(false);

        // r6: seed packet cursor ghost + lawn cell planting preview (CursorObject /
        // CursorPreview, DrawSeedType cached pose = body anim_idle + head anim_head_idle).
        _runtime.CollectSun(100);
        Check("seed packet selection lifts a plant cursor ghost", _runtime.SelectBattleCard(0) &&
            _runtime.SelectedCard == 0);
        UpdatePlantCursorPreview(new Vector2(360f, 330f));
        Check("plant cursor ghost uses CursorObject offsets and the P_01 idle pose",
            _plantCursorGhost != null && _plantCursorGhost.Visible && _plantCursorGhost.IsConfigured &&
            _plantCursorGhost.Position == new Vector2(360f - 35f, 330f - 60f) &&
            _plantCursorGhost.Body?.CurrentAnimation?.Name == "anim_idle" &&
            _plantCursorGhost.Head?.CurrentAnimation?.Name == "anim_head_idle");
        Check("planting preview shows the translucent plant on a free playable cell",
            _plantGridPreview != null && _plantGridPreview.Visible &&
            _plantGridPreview.Position == new Vector2(360f, 280f) &&
            Math.Abs(_plantGridPreview.Tint.A - 100f / 255f) < 0.001f &&
            _runtime.CanPlantSelectedAt(4, 2) && !_runtime.CanPlantSelectedAt(1, 2));
        UpdatePlantCursorPreview(new Vector2(160f, 330f));
        Check("planting preview hides on an occupied cell while the ghost remains",
            _plantGridPreview != null && !_plantGridPreview.Visible && _plantCursorGhost!.Visible);
        UpdatePlantCursorPreview(new Vector2(360f, 520f));
        Check("planting preview hides on a non-playable row",
            _plantGridPreview != null && !_plantGridPreview.Visible && _plantCursorGhost!.Visible);
        _runtime.CancelBattleSelection();
        UpdatePlantCursorPreview(new Vector2(360f, 330f));
        Check("plant cursor ghost and grid preview hide when the selection is cleared",
            _plantCursorGhost != null && !_plantCursorGhost.Visible &&
            _plantGridPreview != null && !_plantGridPreview.Visible);

        Check("1-1 reward seed is SUNFLOWER",
            _definition.Reward?.Seeds.FirstOrDefault() == "SUNFLOWER");
        Check("level award drops at the last zombie", _runtime.StartLevelAwardForTest(400f, 240f) &&
            _runtime.LevelAwardActive && _runtime.LevelAwardSeedId == "SUNFLOWER");
        for (var i = 0; i < 300 && !_runtime.LevelAwardLanded; i++)
            _runtime.Step();
        Check("level award lands on the lawn", _runtime.LevelAwardLanded && !_runtime.LevelAwardCollecting);
        // ---- r12: native PARTICLE_SEED_PACKET (SeedPacket.xml) on the landed reward packet ----
        var r12Arrow = _assets.Texture("DownArrow.png");
        var r12SeedGlow = _assets.Texture("SeedPacketGlow.png");
        Check("r12 SeedPacket particle assets: DownArrow 32x26, SeedPacketGlow 120x145",
            r12Arrow != null && r12Arrow.GetSize() == new Vector2(32, 26) &&
            r12SeedGlow != null && r12SeedGlow.GetSize() == new Vector2(120, 145));
        Check("r12 SeedPacket particle live when landed & not collecting; origin = packet top-left + (25, -25)",
            SeedPacketPickupParticleVisible && _runtime.LevelAwardActive && _runtime.LevelAwardLanded &&
            _runtime.LevelAwardLandedTicks == 0 &&
            SeedPacketPickupOrigin(_runtime.LevelAwardX, _runtime.LevelAwardY) ==
                new Vector2(_runtime.LevelAwardX + 25f, _runtime.LevelAwardY - 25f));
        Check("r12 SeedPacket DownArrow bob: 0→10→0 over 40-tick loop, EASE_IN_OUT_WEAK S(t)=3t²−2t³, tint(1,.9,.4)",
            SeedPacketArrowDurationTicks == 40 && SeedPacketGlowDurationTicks == 100 &&
            SeedPacketArrowBobOffset(0) == 0f && SeedPacketArrowBobOffset(39) == 0f &&
            SeedPacketArrowBobOffset(40) == 0f && SeedPacketArrowBobOffset(45) == SeedPacketArrowBobOffset(5) &&
            Math.Abs(SeedPacketArrowBobOffset(5) - 1.63523f) < 0.002f &&
            Math.Abs(SeedPacketArrowBobOffset(10) - 5.19227f) < 0.002f &&
            Math.Abs(SeedPacketArrowBobOffset(19) - 9.98061f) < 0.005f &&
            SeedPacketArrowBobOffset(5) < SeedPacketArrowBobOffset(10) &&
            SeedPacketArrowBobOffset(10) < SeedPacketArrowBobOffset(19) &&
            SeedPacketArrowBobOffset(30) < SeedPacketArrowBobOffset(20) &&
            SeedPacketArrowBobOffset(39) < SeedPacketArrowBobOffset(30) &&
            SeedPacketArrowTint == new Color(1f, 0.9f, 0.4f, 1f));
        var r24ShovelReward = new LevelRewardDefinition { Kind = "shovel" };
        var r24SeedReward = new LevelRewardDefinition { Kind = "seed", SeedId = "WALL_NUT", Seeds = { "WALL_NUT" } };
        var r24ShovelOrigin = LevelAwardPickupOrigin(100f, 200f, r24ShovelReward);
        var r24AwardGlow = _assets.Texture("AwardPickupGlow.png");
        var r118TrophyReward = new LevelRewardDefinition { Kind = "trophy" };
        var r118GoldReward = MiniGameChallengeRules.BuildAwardReward(MiniGameChallengeRules.GoldSunflower);
        var r118TrophyOrigin = LevelAwardPickupOrigin(100f, 200f, r118TrophyReward);
        var r118GoldOrigin = LevelAwardPickupOrigin(100f, 200f, r118GoldReward);
        Check("r24 AwardPickupArrow (0x5c) data: shovel→award_pickup_arrow, anchor coin+(40,−20), glow centre +(40,+42)",
            r24ShovelReward.EffectiveDropPickupEffect == "award_pickup_arrow" &&
            r24ShovelOrigin == new Vector2(140f, 180f) &&
            r24ShovelOrigin + new Vector2(0f, AwardPickupGlowOffsetY) == new Vector2(140f, 242f) &&
            r24SeedReward.EffectiveDropPickupEffect == "seed_packet" &&
            r24SeedReward.EffectiveDropPickupOffsetX == 25f && r24SeedReward.EffectiveDropPickupOffsetY == -25f &&
            r118TrophyReward.EffectiveDropPickupEffect == "award_pickup_arrow");
        Check("r118 1051 COIN_TROPHY: drop 166x136@.5 centre +(41.5,36.5), collect +(41.5,31.5), pickup origin +(43.5,-28.5), glow centre +(43.5,+33.5)",
            r118TrophyReward.EffectiveDropScale == 0.5f &&
            r118TrophyReward.EffectiveDropOffsetX == 41.5f && r118TrophyReward.EffectiveDropOffsetY == 36.5f &&
            r118TrophyReward.EffectiveDropCollectCenterX == 41.5f && r118TrophyReward.EffectiveDropCollectCenterY == 31.5f &&
            r118TrophyReward.EffectiveDropPickupOffsetX == 43.5f && r118TrophyReward.EffectiveDropPickupOffsetY == -28.5f &&
            r118TrophyOrigin == new Vector2(143.5f, 171.5f) &&
            r118TrophyOrigin + new Vector2(0f, AwardPickupGlowOffsetY) == new Vector2(143.5f, 233.5f));
        Check("r118 1051 COIN_AWARD_GOLD_SUNFLOWER: cel1 157x269@.6 centre +(73.5,134.5), pickup +(72.5,34.5), glow +(72.5,96.5), collect +(78.5,134.5)",
            r118GoldReward.DropTexture == "Sunflower_trophy.png" && r118GoldReward.DropTextureCelCount == 2 && r118GoldReward.DropTextureCel == 1 &&
            r118GoldReward.EffectiveDropScale == 0.6f &&
            r118GoldReward.EffectiveDropOffsetX == 73.5f && r118GoldReward.EffectiveDropOffsetY == 134.5f &&
            r118GoldReward.EffectiveDropPickupEffect == "award_pickup_arrow" &&
            r118GoldReward.EffectiveDropPickupOffsetX == 72.5f && r118GoldReward.EffectiveDropPickupOffsetY == 34.5f &&
            r118GoldReward.EffectiveDropCollectCenterX == 78.5f && r118GoldReward.EffectiveDropCollectCenterY == 134.5f &&
            r118GoldOrigin == new Vector2(172.5f, 234.5f) &&
            r118GoldOrigin + new Vector2(0f, AwardPickupGlowOffsetY) == new Vector2(172.5f, 296.5f));
        // r123: complete 1051 Coin::Draw drop-body/pickup/collect audit. At mScale==1
        // TodDrawImageCelCenterScaledF takes the DrawImageF(top-left) branch; scale!=1 centres.
        // EffectiveDropOffset* is the VISUAL CENTRE for this port's always-centred DrawAward.
        var r123Catalog = LevelLoader.Load();
        var r123Cases = new (string Name, LevelRewardDefinition Reward, string Texture, float Scale, float OffsetX, float OffsetY, float PickupX, float PickupY, float CollectX, float CollectY)[]
        {
            ("seed", r123Catalog.Find("1-1")!.Reward!, "", 1f, 25f, 35f, 25f, -25f, 25f, 35f),
            ("shovel", r123Catalog.Find("1-4")!.Reward!, "Shovel_hi_res.png", 0.5f, 38f, 42.5f, 40f, -20f, 40f, 40f),
            ("note", r123Catalog.Find("1-9")!.Reward!, "ZombieNoteSmall.png", 1f, 39f, 26f, 39f, -34f, 39f, 26f),
            ("almanac", r123Catalog.Find("2-4")!.Reward!, "Almanac.png", 1f, 40f, 40f, 40f, -20f, 40f, 40f),
            ("carkeys", r123Catalog.Find("3-4")!.Reward!, "CarKeys.png", 1f, 40f, 40f, 40f, -20f, 40f, 40f),
            ("taco", r123Catalog.Find("4-4")!.Reward!, "Taco.png", 1f, 40f, 40f, 40f, -20f, 40f, 40f),
            ("watering_can", r123Catalog.Find("5-4")!.Reward!, "WateringCan.png", 1f, 40f, 40f, 40f, -20f, 40f, 40f),
            ("silver_sunflower", r123Catalog.Find("5-10")!.Reward!, "Sunflower_trophy.png", 0.6f, 73.5f, 134.5f, 72.5f, 34.5f, 78.5f, 134.5f),
            ("trophy", MiniGameChallengeRules.BuildAwardReward(MiniGameChallengeRules.Trophy), "trophy_hi_res.png", 0.5f, 41.5f, 36.5f, 43.5f, -28.5f, 41.5f, 31.5f),
            ("gold_sunflower", MiniGameChallengeRules.BuildAwardReward(MiniGameChallengeRules.GoldSunflower), "Sunflower_trophy.png", 0.6f, 73.5f, 134.5f, 72.5f, 34.5f, 78.5f, 134.5f),
            ("money_bag", MiniGameChallengeRules.BuildAwardReward(MiniGameChallengeRules.MoneyBag), "moneybag_hi_res.png", 0.5f, 45.5f, 46.5f, 47.5f, -23f, 45.5f, 39f),
        };
        foreach (var c in r123Cases)
        {
            var rr = c.Reward;
            var ok = rr.EffectiveDropTexture == c.Texture && rr.EffectiveDropScale == c.Scale &&
                rr.EffectiveDropOffsetX == c.OffsetX && rr.EffectiveDropOffsetY == c.OffsetY &&
                rr.EffectiveDropPickupOffsetX == c.PickupX && rr.EffectiveDropPickupOffsetY == c.PickupY &&
                rr.EffectiveDropCollectCenterX == c.CollectX && rr.EffectiveDropCollectCenterY == c.CollectY &&
                rr.EffectiveDropPickupEffect == (c.Name == "seed" ? "seed_packet" : "award_pickup_arrow");
            Check("r123 drop audit " + c.Name + ": bodyCentre=(" + c.OffsetX + "," + c.OffsetY + ") pickup=(" + c.PickupX + "," + c.PickupY + ") collect=(" + c.CollectX + "," + c.CollectY + ")" +
                $" [actual tex={rr.EffectiveDropTexture} scale={rr.EffectiveDropScale} center=({rr.EffectiveDropOffsetX},{rr.EffectiveDropOffsetY}) pickup=({rr.EffectiveDropPickupOffsetX},{rr.EffectiveDropPickupOffsetY}) effect={rr.EffectiveDropPickupEffect} collect=({rr.EffectiveDropCollectCenterX},{rr.EffectiveDropCollectCenterY})]", ok);
        }
        var r123Almanac = r123Catalog.Find("2-4")!.Reward!;
        var r123AlmanacTex = _assets.TextureLocalized(r123Almanac.EffectiveDropTexture);
        var r123AlmanacW = (float)(r123AlmanacTex?.GetWidth() ?? 80); var r123AlmanacH = (float)(r123AlmanacTex?.GetHeight() ?? 80);
        var r123AlmanacRect = new Rect2(100f + r123Almanac.EffectiveDropOffsetX - r123AlmanacW * r123Almanac.EffectiveDropScale * 0.5f,
            200f + r123Almanac.EffectiveDropOffsetY - r123AlmanacH * r123Almanac.EffectiveDropScale * 0.5f,
            r123AlmanacW * r123Almanac.EffectiveDropScale, r123AlmanacH * r123Almanac.EffectiveDropScale);
        Check("r123 2-4 almanac scale==1 top-left equivalence: coin(100,200)+40 centre => drawn rect (100,200,80,80), not shifted (-40,-40)",
            r123AlmanacTex != null && r123Almanac.EffectiveDropScale == 1f && r123AlmanacRect == new Rect2(100f, 200f, 80f, 80f) &&
            r123Almanac.EffectiveDropPickupOffsetX == 40f && r123Almanac.EffectiveDropPickupOffsetY == -20f &&
            r123Almanac.EffectiveDropCollectCenterX == 40f && r123Almanac.EffectiveDropCollectCenterY == 40f);
        // r125: credits closing-note page (5-10 first-clear redirect + replay). 1051 AwardScreen.cpp
        // 210-220 draws the opaque white-on-black credits matte over the paper; 333-335 fades paper pages to black.
        var r125CreditsReward = r123Catalog.Find("5-10")!.Boss?.ReplayReward;
        Check("r125 5-10 replayReward is the credits note (kind=note, noteId=credits)",
            r125CreditsReward != null && IsAwardCreditsReward(r125CreditsReward));
        var r125EnRaw = _assets.Texture("Credits_ZombieNote.png");
        var r125EnImg = r125EnRaw?.GetImage();
        if (r125EnImg != null) r125EnImg.Convert(Image.Format.Rgba8);
        var r125EnSrc = r125EnImg?.GetData() ?? Array.Empty<byte>();
        var r125EnInk = CreditsMatteToBlackInk(r125EnRaw, out var r125EnConverted);
        var r125EnInkImg = r125EnInk?.GetImage();
        if (r125EnInkImg != null) r125EnInkImg.Convert(Image.Format.Rgba8);
        var r125EnInkData = r125EnInkImg?.GetData() ?? Array.Empty<byte>();
        var r125EnMapOk = r125EnSrc.Length >= 4 && r125EnSrc.Length == r125EnInkData.Length;
        var r125EnMid = 0; var r125EnWhite = 0; var r125EnOpaqueBlack = 0;
        for (var i = 0; i + 3 < r125EnSrc.Length && r125EnMapOk; i += 4)
        {
            var coverage = Math.Max(r125EnSrc[i], Math.Max(r125EnSrc[i + 1], r125EnSrc[i + 2]));
            if (r125EnInkData[i] != 0 || r125EnInkData[i + 1] != 0 || r125EnInkData[i + 2] != 0 || r125EnInkData[i + 3] != coverage)
                r125EnMapOk = false;
            if (coverage > 0 && coverage < 255) r125EnMid++;
            if (coverage == 255) r125EnWhite++;
            if (coverage == 0 && r125EnInkData[i + 3] == 255) r125EnOpaqueBlack++;
        }
        Check("r125 EN opaque Credits_ZombieNote (537x359) matte -> black ink alpha=coverage, antialias kept, no opaque black field",
            r125EnRaw != null && r125EnImg != null && r125EnImg.GetWidth() == 537 && r125EnImg.GetHeight() == 359 &&
            r125EnConverted && r125EnMapOk && r125EnMid > 1000 && r125EnWhite > 10000 && r125EnOpaqueBlack == 0);
        var r125CnRawImage = new Image();
        var r125CnLoaded = r125CnRawImage.Load(Path.Combine(_assets.AssetRoot, "locale", "cn_shared", "images", "Credits_ZombieNote.png")) == Error.Ok &&
            !r125CnRawImage.IsEmpty();
        if (r125CnLoaded) r125CnRawImage.Convert(Image.Format.Rgba8);
        Texture2D? r125CnRaw = r125CnLoaded ? ImageTexture.CreateFromImage(r125CnRawImage) : null;
        var r125CnInk = CreditsMatteToBlackInk(r125CnRaw, out var r125CnConverted);
        var r125CnInkImg = r125CnInk?.GetImage();
        if (r125CnInkImg != null) r125CnInkImg.Convert(Image.Format.Rgba8);
        var r125CnSrc = r125CnLoaded ? r125CnRawImage.GetData() : Array.Empty<byte>();
        var r125CnInkData = r125CnInkImg?.GetData() ?? Array.Empty<byte>();
        var r125CnMapOk = r125CnSrc.Length >= 4 && r125CnSrc.Length == r125CnInkData.Length;
        var r125CnMid = 0; var r125CnZero = 0; var r125CnWhite = 0; var r125CnOpaqueBlack = 0;
        for (var i = 0; i + 3 < r125CnSrc.Length && r125CnMapOk; i += 4)
        {
            var coverage = Math.Max(r125CnSrc[i], Math.Max(r125CnSrc[i + 1], r125CnSrc[i + 2]));
            if (r125CnInkData[i] != 0 || r125CnInkData[i + 1] != 0 || r125CnInkData[i + 2] != 0 || r125CnInkData[i + 3] != coverage)
                r125CnMapOk = false;
            if (coverage == 0) r125CnZero++;
            if (coverage > 0 && coverage < 255) r125CnMid++;
            if (coverage == 255) r125CnWhite++;
            if (coverage == 0 && r125CnInkData[i + 3] == 255) r125CnOpaqueBlack++;
        }
        Check("r125 CN opaque RGB Credits_ZombieNote matte -> black ink alpha=coverage, antialias kept, no opaque black field",
            r125CnRaw != null && r125CnConverted && r125CnMapOk && r125CnZero > 150000 && r125CnMid > 5000 && r125CnWhite > 1000 && r125CnOpaqueBlack == 0);
        var r125NotesUntouched = true;
        for (var n = 1; n <= 4; n++)
        {
            var raw = _assets.Texture("ZombieNote" + n + ".png");
            if (raw == null) { r125NotesUntouched = false; break; }
            var convertedInk = CreditsMatteToBlackInk(raw, out var wasMatte);
            var alphaImage = raw.GetImage();
            if (alphaImage == null) { r125NotesUntouched = false; break; }
            alphaImage.Convert(Image.Format.Rgba8);
            var alphaData = alphaImage.GetData();
            var hasTransparency = false;
            for (var i = 3; i < alphaData.Length; i += 4) if (alphaData[i] < 255) { hasTransparency = true; break; }
            if (wasMatte || !ReferenceEquals(convertedInk, raw) || !hasTransparency) { r125NotesUntouched = false; break; }
        }
        Check("r125 ordinary ZombieNote1..4 alpha-ink textures stay untouched (no matte conversion)", r125NotesUntouched);
        Check("r125 IsAwardCreditsReward is true only for noteId=credits",
            IsAwardCreditsReward(new LevelRewardDefinition { Kind = "note", NoteId = "credits" }) &&
            !IsAwardCreditsReward(new LevelRewardDefinition { Kind = "note", NoteId = "note1" }) &&
            !IsAwardCreditsReward(new LevelRewardDefinition { Kind = "note" }));
        var r125Button = AwardPrimaryRectFor(r125CreditsReward);
        var r125Art = AwardCreditsButtonArtRect(r125Button);
        var r125Shade43 = AwardCreditsShadeSpan(0f);
        var r125Shade169 = AwardCreditsShadeSpan(133.33333f);
        Check("r125 credits GameButton: Resize 325,505 then IsPaperNote mY+=20 => hit (325,525,190x73), art (323,533,59x61), EN label baseline 572, down shift (1,1)",
            r125Button == new Rect2(325f, 525f, 190f, 73f) && r125Art == new Rect2(323f, 533f, 59f, 61f) &&
            AwardCreditsButtonLabelBaselineY(r125Button) == 572f && AwardCreditsButtonDownShift(true) == new Vector2(1f, 1f) &&
            AwardCreditsButtonDownShift(false) == Vector2.Zero &&
            r125Button.HasPoint(r125Art.GetCenter()) && r125Button.HasPoint(r125Button.GetCenter()));
        Check("r125 credits shade band: 4:3 (0,525,800x75) unchanged; 16:9 offset 133.333 -> (-133.333,525,1066.667x75) full span",
            r125Shade43 == new Rect2(0f, 525f, 800f, 75f) &&
            MathF.Abs(r125Shade169.Position.X + 133.33333f) < 0.001f && r125Shade169.Position.Y == 525f &&
            MathF.Abs(r125Shade169.Size.X - 1066.66666f) < 0.001f && r125Shade169.Size.Y == 75f &&
            r125Shade169.Position.X <= -133.33333f && r125Shade169.End.X >= 933.33333f);
        Check("r125 credits paper/ink/button keep original 800x600 coords (content centred 1:1 in 16:9)",
            AwardCreditsInkRect == new Rect2(149f, 103f, 475f, 325f) &&
            r125Button == new Rect2(325f, 525f, 190f, 73f));
        Check("r125 MAIN MENU visibility: credits note keeps it at finished Level=1 (1051 else-if); non-credits aLevel==1, note1, and unfinished<=3 hide it",
            !AwardMainMenuHiddenFor(1, true, r125CreditsReward) && AwardMainMenuHiddenFor(1, true, r123Catalog.Find("1-9")!.Reward!) &&
            AwardMainMenuHiddenFor(1, true, new LevelRewardDefinition { Kind = "trophy" }) &&
            AwardMainMenuHiddenFor(1, true, null) && AwardMainMenuHiddenFor(2, false, r125CreditsReward) &&
            AwardMainMenuHiddenFor(3, false, null) && !AwardMainMenuHiddenFor(4, false, r125CreditsReward) &&
            !AwardMainMenuHiddenFor(42, false, null));
        Check("r125 AwardScreen paper-note fade is black (credits + ZombieNote1..4), non-paper stays white",
            AwardScreenFadeFill(r125CreditsReward, 0.5f) == new Color(0f, 0f, 0f, 0.5f) &&
            AwardScreenFadeFill(r123Catalog.Find("1-9")!.Reward!, 1f) == new Color(0f, 0f, 0f, 1f) &&
            AwardScreenFadeFill(new LevelRewardDefinition { Kind = "trophy" }, 0.5f) == new Color(1f, 1f, 1f, 0.5f) &&
            AwardScreenFadeFill(null, 1f) == new Color(1f, 1f, 1f, 1f));

        // r128: v1.0.28 Zen Garden runtime removal. The old pure rules/save fields stay readable,
        // but no coin/drop, ENDLESS puzzle award, 5-4 unlock, Zen tutorial or router entry may run.
        var r128Catalog = r123Catalog;
        var r128Level54 = r128Catalog.Find("5-4")!;
        var r128WaterCan = r128Level54.Reward!;
        Check("r128 5-4 keeps Watering Can drop/award art but its reward grants no unlockIds and next is 5-5",
            r128WaterCan.EffectiveKind == "watering_can" && r128WaterCan.GetUnlockIds().Count == 0 &&
            r128WaterCan.EffectiveDropTexture == "WateringCan.png" && r128WaterCan.EffectiveAwardArt == "WateringCan.png" &&
            r128Level54.NextLevel == "5-5");
        Check("r128 no level reward in the catalog grants WATERING_CAN; ordinary 1-1 SUNFLOWER / 1-4 SHOVEL unlocks remain",
            r128Catalog.Levels.All(level => !(level.Reward?.GetUnlockIds().Any(id => string.Equals(id, "WATERING_CAN", StringComparison.OrdinalIgnoreCase)) ?? false)) &&
            r128Catalog.Find("1-1")!.Reward!.GetUnlockIds().Contains("SUNFLOWER") &&
            r128Catalog.Find("1-4")!.Reward!.GetUnlockIds().Contains("SHOVEL"));
        var r128Finished45 = new UserProfile { Level = 45, AdventureFinished = true };
        var r128Unfinished45 = new UserProfile { Level = 45 };
        var r128LegacyZen = new UserProfile { Id = 7, Level = 45, AdventureFinished = true, VasebreakerPottedPlants = 3, VasebreakerChocolateCount = 2,
            ZenGarden = new ZenGardenState { Plants = new List<ZenPottedPlant> { new() } },
            StorePurchases = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { ["CHOCOLATE"] = 1001, ["STINKY"] = 1 } };
        var r128LegacyZenRef = r128LegacyZen.ZenGarden;
        var r128OldCount = ZenGardenAccessRules.NumPottedPlants(r128LegacyZen);
        Check("r128 ZenGardenAccessRules closes Selector/Award/tutorial/needs for finished45, unfinished45 and level44 while old-state count stays readable",
            !ZenGardenAccessRules.CanShowZenGarden(r128Finished45) && !ZenGardenAccessRules.CanShowZenGarden(r128Unfinished45) &&
            !ZenGardenAccessRules.CanShowZenGarden(new UserProfile { Level = 44 }) &&
            !ZenGardenAccessRules.ShouldDoZenTutorial(r128Unfinished45) &&
            !ZenGardenAccessRules.ShouldAwardContinueGoToZenTutorial(r128Finished45) &&
            !ZenGardenAccessRules.ShouldAwardContinueGoToZenTutorial(r128Unfinished45) &&
            !ZenGardenAccessRules.PlantsNeedWater(r128LegacyZen, null!) && r128OldCount == 1);
        ZenGardenRouter.ClearPending();
        var r128ZenOk = ZenGardenRouter.EnterZenGarden("selftest", tutorial: true, source: "selftest");
        var r128TreeOk = ZenGardenRouter.EnterTreeOfWisdom("selftest", fromZen: true, source: "selftest");
        ZenGardenRouter.ArmZen("selftest", tutorial: true, source: "selftest");
        Check("r128 ZenGardenRouter refuses Zen/ToW/Arm entry and clears pending; Boot also refuses both scene paths",
            !r128ZenOk && !r128TreeOk && ZenGardenRouter.PendingZen == null && ZenGardenRouter.PendingTree == null &&
            ZenGardenRouter.IsDisabledScenePath("res://src/Scenes/ZenGardenScene.tscn") &&
            ZenGardenRouter.IsDisabledScenePath("res://src/Scenes/TreeOfWisdomScene.tscn") &&
            !ZenGardenRouter.IsDisabledScenePath("res://src/Scenes/TitleScene.tscn"));
        var r128Mig = ZenGardenMigration.Apply(r128LegacyZen);
        var r128NoLegacy = new UserProfile { Id = 9, Level = 10, VasebreakerPottedPlants = 2, VasebreakerChocolateCount = 1 };
        var r128NoLegacyMig = ZenGardenMigration.Apply(r128NoLegacy);
        Check("r128 old Zen save load is a strict no-op: state identity/legacy counters/StorePurchases preserved; no new state for legacy profile",
            !r128Mig.Migrated && !r128Mig.StateCreated && !r128Mig.ClearLegacyCounters && !r128Mig.StorePurchasesChanged &&
            ReferenceEquals(r128LegacyZen.ZenGarden, r128LegacyZenRef) && r128LegacyZen.ZenGarden!.Plants.Count == 1 &&
            r128LegacyZen.VasebreakerPottedPlants == 3 && r128LegacyZen.VasebreakerChocolateCount == 2 &&
            r128LegacyZen.StorePurchases["CHOCOLATE"] == 1001 && !ZenGardenProfiles.Normalize(r128LegacyZen).Changed &&
            !r128NoLegacyMig.StateCreated && r128NoLegacy.ZenGarden == null && r128NoLegacy.VasebreakerPottedPlants == 2 &&
            r128NoLegacy.VasebreakerChocolateCount == 1);
        var r128FreshProfile = new UserProfile { Id = 11 };
        var r128Spec = ZenGardenRules.CreatePotted("SUNFLOWER", new Mt19937(123u));
        var r128AddIndex = ZenGardenProfiles.AddPottedPlantToMain(r128FreshProfile, r128Spec, new Mt19937(456u));
        var r128ChocRes = ZenGardenProfiles.AddChocolate(r128LegacyZen);
        Check("r128 Zen inventory adapters never create ZenGarden or add plant/chocolate: AddPotted=-1, no new state, chocolate raw unchanged",
            r128AddIndex == -1 && r128FreshProfile.ZenGarden == null &&
            r128ChocRes.RawBefore == 1001 && r128ChocRes.RawAfter == 1001 && !r128ChocRes.ShowsAdvice &&
            r128LegacyZen.StorePurchases["CHOCOLATE"] == 1001 && r128LegacyZen.StorePurchases["STINKY"] == 1);
        Check("r128 all four Zen reward coin kinds are refused by the AddCoin factory gate; ordinary money and mode-unlock presents remain allowed",
            LevelRuntime.IsZenRewardCoinSuppressed(CoinKind.PresentPlant) &&
            LevelRuntime.IsZenRewardCoinSuppressed(CoinKind.Chocolate) &&
            LevelRuntime.IsZenRewardCoinSuppressed(CoinKind.AwardPresent) &&
            LevelRuntime.IsZenRewardCoinSuppressed(CoinKind.AwardChocolate) &&
            !LevelRuntime.IsZenRewardCoinSuppressed(CoinKind.Silver) && !LevelRuntime.IsZenRewardCoinSuppressed(CoinKind.Gold) &&
            !LevelRuntime.IsZenRewardCoinSuppressed(CoinKind.Diamond) && !LevelRuntime.IsZenRewardCoinSuppressed(CoinKind.AwardMoneyBag) &&
            !LevelRuntime.IsZenRewardCoinSuppressed(CoinKind.PresentMinigames) && !LevelRuntime.IsZenRewardCoinSuppressed(CoinKind.PresentPuzzleMode));
        var r128LootGold = CoinRules.ResolveDropLootPiece(new CoinDropRequest(1, 96, PottedPlantChance: 24, ChocolateChance: 96));
        var r128LootSilver = CoinRules.ResolveDropLootPiece(new CoinDropRequest(1, 1000, PottedPlantChance: 24, ChocolateChance: 96));
        Check("r128 former Zen bands keep original C/D offsets: hit0/30 = Present/Chocolate suppressed; hit96 still Gold, hit1000 still Silver",
            CoinRules.ResolveDropLootPiece(new CoinDropRequest(1, 0, PottedPlantChance: 24, ChocolateChance: 96)) == CoinDropOutcome.PresentPlant &&
            CoinRules.ResolveDropLootPiece(new CoinDropRequest(1, 30, PottedPlantChance: 24, ChocolateChance: 96)) == CoinDropOutcome.Chocolate &&
            r128LootGold == CoinDropOutcome.Gold && r128LootSilver == CoinDropOutcome.Silver &&
            LevelRuntime.IsZenLootOutcomeSuppressed(CoinDropOutcome.PresentPlant) &&
            LevelRuntime.IsZenLootOutcomeSuppressed(CoinDropOutcome.Chocolate) &&
            !LevelRuntime.IsZenLootOutcomeSuppressed(CoinDropOutcome.Gold) && !LevelRuntime.IsZenLootOutcomeSuppressed(CoinDropOutcome.Silver) &&
            !LevelRuntime.IsZenLootOutcomeSuppressed(CoinDropOutcome.Diamond) && !LevelRuntime.IsZenLootOutcomeSuppressed(CoinDropOutcome.SunBurst) &&
            !LevelRuntime.IsZenLootOutcomeSuppressed(CoinDropOutcome.None));
        Check("r128 ScaryPotter ENDLESS awards keep Rand(100) bands but never Zen: rolls 0/14/15/29 -> AwardMoneyBag, 30/99 -> AwardBagDiamond",
            LevelRuntime.ResolveScaryPotterEndlessAwardKind(0) == CoinKind.AwardMoneyBag &&
            LevelRuntime.ResolveScaryPotterEndlessAwardKind(14) == CoinKind.AwardMoneyBag &&
            LevelRuntime.ResolveScaryPotterEndlessAwardKind(15) == CoinKind.AwardMoneyBag &&
            LevelRuntime.ResolveScaryPotterEndlessAwardKind(29) == CoinKind.AwardMoneyBag &&
            LevelRuntime.ResolveScaryPotterEndlessAwardKind(30) == CoinKind.AwardBagDiamond &&
            LevelRuntime.ResolveScaryPotterEndlessAwardKind(99) == CoinKind.AwardBagDiamond);
        // V128-40: 1051 AwardScreen constructor checks !IsAdventureMode before aLevel labels.
        var r128MainMenuLabel = _loc.Text("MAIN_MENU_BUTTON", _loc.IsChinese ? "主菜单" : "MAIN MENU");
        var r128ContinueLabel = _loc.Text("CONTINUE_BUTTON", _loc.IsChinese ? "继续" : "Continue");
        var r128NextLabel = _loc.Text("NEXT_LEVEL_BUTTON", _loc.IsChinese ? "下一关！" : "NEXT LEVEL!");
        var r128PspReward = r128Catalog.Find("P-SP-1")!.Reward!;
        Check("r128 V128-40 P-SP/non-adventure AwardScreen primary is MAIN_MENU_BUTTON (never NEXT_LEVEL); adventure Level=1 CONTINUE and normal NEXT_LEVEL stay",
            r128PspReward.EffectiveKind == "trophy" &&
            AwardPrimaryLabelFor(_loc, r128PspReward, false, 1) == r128MainMenuLabel &&
            AwardPrimaryLabelFor(_loc, r128PspReward, false, 45) == r128MainMenuLabel &&
            AwardPrimaryLabelFor(_loc, new LevelRewardDefinition { Kind = "seed", AwardButtonLabelKey = "VIEW_ALMANAC_BUTTON" }, false, 1) == r128MainMenuLabel &&
            AwardPrimaryLabelFor(_loc, new LevelRewardDefinition { Kind = "seed" }, true, 1) == r128ContinueLabel &&
            AwardPrimaryLabelFor(_loc, new LevelRewardDefinition { Kind = "seed" }, true, 2) == r128NextLabel &&
            AwardPrimaryLabelFor(_loc, new LevelRewardDefinition { Kind = "seed" }, null, 1) == r128NextLabel);

        var r24ShovelWidth = 116f * r24ShovelReward.EffectiveDropScale;
        var r24ShovelHeight = 125f * r24ShovelReward.EffectiveDropScale;
        var r24ShovelLeft = r24ShovelReward.EffectiveDropOffsetX - r24ShovelWidth * 0.5f;
        var r24ShovelTop = r24ShovelReward.EffectiveDropOffsetY - r24ShovelHeight * 0.5f;
        Check("r24 COIN_SHOVEL drop alignment: hi_res×.5 rect +(9,11.25) 58×62.5, centre +(38,42.5) vs glow +(40,42) → (+2,−0.5)",
            r24ShovelReward.EffectiveDropTexture == "Shovel_hi_res.png" &&
            r24ShovelReward.EffectiveDropScale == 0.5f &&
            r24ShovelWidth == 58f && r24ShovelHeight == 62.5f &&
            r24ShovelLeft == 9f && r24ShovelTop == 11.25f &&
            r24ShovelReward.EffectiveDropOffsetX == 38f && r24ShovelReward.EffectiveDropOffsetY == 42.5f &&
            r24SeedReward.EffectiveDropOffsetX == 25f && r24SeedReward.EffectiveDropOffsetY == 35f &&
            r24SeedReward.EffectiveDropScale == 1f);
        Check("r24 AwardPickupArrow assets/emitters: AwardPickupGlow 176x176 loop100 offsetY62 then DownArrow 32x26 loop40 tint(1,.9,.4)",
            r24AwardGlow != null && r24AwardGlow.GetSize() == new Vector2(176, 176) &&
            r12Arrow != null && r12Arrow.GetSize() == new Vector2(32, 26) &&
            AwardPickupGlowDurationTicks == 100 && AwardPickupArrowDurationTicks == 40 &&
            AwardPickupGlowDurationTicks == SeedPacketGlowDurationTicks &&
            AwardPickupArrowDurationTicks == SeedPacketArrowDurationTicks && AwardPickupGlowOffsetY == 62f);
        // User rule: the victory packet must not lock input. Click a sun while the
        // packet is active; the click must collect the sun (not return early).
        _runtime.SpawnSun(25, 300f, 500f);
        var awardBefore = _runtime.LevelAwardCollecting;
        HandleBattleClick(new Vector2(300f, 500f));
        Check("award packet does not lock sun/plant input",
            !awardBefore && _runtime.Suns.Any(sun => sun.Collected));
        Check("level award can be clicked/collected", _runtime.CollectLevelAward() &&
            _runtime.LevelAwardCollecting);
        Check("r12 SeedPacket arrow/glow detaches on Collect (collecting draws only Award.xml pickup)",
            !SeedPacketPickupParticleVisible && _runtime.LevelAwardCollecting);
        Check("r24 landing pickup attachment visibility is shared: hidden on Collect",
            !LevelAwardPickupEffectVisible && _runtime.LevelAwardCollecting &&
            _runtime.Phase == LevelPhase.Battle);
        UpdateAwardParticles();
        Check("award pickup spawns STARBURST + AwardRay particles",
            _awardParticles != null && _awardEffectStarted &&
            _assets.Texture("Star40.png") != null && _assets.Texture("AwardRays_star.png") != null &&
            _assets.Texture("AwardRays1.png") != null && _assets.Texture("AwardRays2.png") != null);
        var r80NoteReward = new LevelRewardDefinition { Kind = "note" };
        var r80TrophyReward = r118TrophyReward;
        Check("Award/Glow/Flash system centre is the collect logical centre: seed +(25,35), note +(39,26), COIN_TROPHY +(41.5,31.5), gold sunflower +(78.5,134.5), shovel +(40,40)",
            LevelAwardCollectCenter(100f, 200f, r24SeedReward) == new Vector2(125f, 235f) &&
            LevelAwardCollectCenter(350f, 100f, r24SeedReward) == new Vector2(375f, 135f) &&
            LevelAwardCollectCenter(100f, 200f, r24ShovelReward) == new Vector2(140f, 240f) &&
            LevelAwardCollectCenter(100f, 200f, r80NoteReward) == new Vector2(139f, 226f) &&
            LevelAwardCollectCenter(100f, 200f, r80TrophyReward) == new Vector2(141.5f, 231.5f) &&
            LevelAwardCollectCenter(100f, 200f, r118GoldReward) == new Vector2(178.5f, 334.5f) &&
            LevelAwardCollectCenter(100f, 200f, null) == new Vector2(125f, 235f) &&
            r24ShovelReward.EffectiveDropCollectCenterX == 40f && r24ShovelReward.EffectiveDropCollectCenterY == 40f &&
            r24SeedReward.EffectiveDropCollectCenterX == 25f && r24SeedReward.EffectiveDropCollectCenterY == 35f &&
            r80TrophyReward.EffectiveDropCollectCenterX == 41.5f && r80TrophyReward.EffectiveDropCollectCenterY == 31.5f);
        Check("r118 GetFlashingColor(age,75): 0→255, 37→55, 74→255, 75→255, 112→55; body modulates gray while uncollected and stays white when collecting",
            AwardFlashingGray(0) == 255 && AwardFlashingGray(37) == 55 && AwardFlashingGray(74) == 255 &&
            AwardFlashingGray(75) == 255 && AwardFlashingGray(112) == 55 &&
            AwardDropBodyModulate(_runtime, r118TrophyReward) == new Color(255f / 255f, 255f / 255f, 255f / 255f, 1f));
        // ---- r7 mower: CURVE_BOUNCE_SLOW_MIDDLE -> squash -> recovered speed ----
        RebuildActorsAndRuntime();
        _runtime.SeekTo(_runtime.BattleStartTick + 10);
        Check("fresh battle runtime for mower r7 checks",
            _runtime.Phase == LevelPhase.Battle && _runtime.MowerPhaseFor(2) == MowerPhase.Idle &&
            MathF.Abs(_runtime.MowerX(2) + 21f) < 0.01f && _runtime.MowerKills(2) == 0);
        Check("mower CURVE_BOUNCE_SLOW_MIDDLE samples (3.33 -> 1 -> 3.33 over chomp 50..0)",
            MathF.Abs(LevelRuntime.MowerBounceSlowMiddleSpeed(0) - 3.33f) < 1e-4f &&
            MathF.Abs(LevelRuntime.MowerBounceSlowMiddleSpeed(25) - 1f) < 1e-4f &&
            MathF.Abs(LevelRuntime.MowerBounceSlowMiddleSpeed(24) - 1.0037f) < 1e-3f &&
            MathF.Abs(LevelRuntime.MowerBounceSlowMiddleSpeed(49) - 3.1473f) < 1e-3f &&
            LevelRuntime.MowerBounceSlowMiddleSpeed(24) < LevelRuntime.MowerBounceSlowMiddleSpeed(15) &&
            LevelRuntime.MowerBounceSlowMiddleSpeed(15) < LevelRuntime.MowerBounceSlowMiddleSpeed(5));
        var spawnedMowerVictim = _runtime.SpawnZombieAtForTest("Z_01", 70f, 2);
        var mowerVictim = _entityLayer.GetChildren().OfType<Actor>()
            .FirstOrDefault(a => GodotObject.IsInstanceValid(a) && !a.IsQueuedForDeletion() &&
                                  a.State.IsZombie && a.State.IsAlive && a.State.Row == 2);
        var mowerHit = false;
        var mowerGuard = 0;
        while (!mowerHit && mowerGuard++ < 1200)
        {
            _runtime.Step();
            mowerHit = _runtime.MowerKills(2) > 0;
        }
        Check("mower first contact uses Rect(mowerX,mY,50,80) vs zombie box (36,0,42,115) overlap >0",
            spawnedMowerVictim && mowerHit && mowerVictim != null &&
            mowerVictim.State.X < -7f && mowerVictim.State.X > -8.2f);
        Check("mower first contact tick: StartMower + chomp=25 -> decremented 24, speed 1.0037, X moves once",
            spawnedMowerVictim && mowerHit && _runtime.MowerRunTicks(2) == 1 &&
            _runtime.MowerChompTicks(2) == 24 &&
            MathF.Abs(_runtime.MowerLastSpeed(2) - 1.0037f) < 0.001f &&
            MathF.Abs(_runtime.MowerX(2) - (-21f + _runtime.MowerLastSpeed(2))) < 0.001f);
        Check("mower wheel reanim: rate70 mFrameCount17 REANIM_LOOP span16 -> tick1 mAnimTime .041176468/cursor .6588235",
            MathF.Abs(_runtime.MowerAnimTime(2) - 0.041176468f) < 1e-6f &&
            MathF.Abs(_runtime.MowerAnimFrame(2) - 0.6588235f) < 1e-5f);
        Check("mower Mower-damage starts LawnMoweredZombie squash on the hit tick (no normal death)",
            mowerVictim != null && mowerVictim.State.MowerSquashStarted && !mowerVictim.State.DeathStarted &&
            !mowerVictim.State.IsAlive && mowerVictim.State.Phase == ActorPhase.Dying &&
            mowerVictim.State.MowerSquashTicks == 0);
        var recoverMonotonic = true;
        var prevMowerSpeed = _runtime.MowerLastSpeed(2);
        for (var i = 0; i < 23; i++)
        {
            _runtime.Step();
            var speedNow = _runtime.MowerLastSpeed(2);
            recoverMonotonic &= speedNow > prevMowerSpeed + 1e-5f;
            prevMowerSpeed = speedNow;
        }
        Check("mower eases back along the curve for 25 ticks after the hit (no flat 1.0 crawl / snap)",
            recoverMonotonic && _runtime.MowerChompTicks(2) == 1 &&
            MathF.Abs(prevMowerSpeed - 3.1473f) < 0.004f);
        var cursorAtRun24 = _runtime.MowerAnimFrame(2);
        _runtime.Step();
        var expectedMowerX = -21f;
        for (var chomp = 24; chomp >= 0; chomp--)
            expectedMowerX += LevelRuntime.MowerBounceSlowMiddleSpeed(chomp);
        Check("mower speed is restored to 3.33 when chomp reaches 0",
            _runtime.MowerChompTicks(2) == 0 &&
            MathF.Abs(_runtime.MowerLastSpeed(2) - 3.33f) < 1e-4f &&
            MathF.Abs(_runtime.MowerX(2) - expectedMowerX) < 0.01f);
        Check("mower wheel reanim wraps at mAnimTime 1 (tick24 cursor 15.811758, tick25 cursor .470581 not .5)",
            MathF.Abs(cursorAtRun24 - 15.811758f) < 1e-4f &&
            MathF.Abs(_runtime.MowerAnimFrame(2) - 0.47058105f) < 1e-4f &&
            MathF.Abs(_runtime.MowerAnimTime(2) - 0.029411316f) < 1e-5f);
        // source-r13: the MowDown overlay has mIsAttachment=false. Board::Update's
        // EffectSystem::Update auto-updates every non-attachment reanim at tick start, and
        // Zombie::UpdateReanim (0x52C310) updates it again at tick end => 2 overlay
        // Reanimation::Update calls per tick. T+1..T+50 = 100 calls -> mAnimTime .99999934,
        // cursor 6.9999953 (<7); the 101st call at the START of T+51 sets mLoopCount=1 and
        // the same tick's UpdateMowered runs DropHead -> DropArm -> DieWithLoot (T+51).
        var squashAt24 = mowerVictim != null && mowerVictim.State.MowerSquashTicks == 24 &&
            mowerVictim.State.MowerSquashUpdates == 48 &&
            MathF.Abs(mowerVictim.State.MowerAnimTime - 0.48f) < 0.001f &&
            MathF.Abs(mowerVictim.State.MowerSquashFrame - 0.48f * 7f) < 0.01f;
        Check("LawnMoweredZombie overlay is updated twice per tick (T+24 = 48 calls, animTime .48)",
            squashAt24);
        for (var i = 0; i < 26; i++)
            _runtime.Step(); // T+50: 100 update calls
        var squashAt50 = mowerVictim != null && GodotObject.IsInstanceValid(mowerVictim) &&
            mowerVictim.State.MowerSquashTicks == 50 && mowerVictim.State.MowerSquashUpdates == 100 &&
            !mowerVictim.State.RemoveRequested && !mowerVictim.State.HeadDropped && !mowerVictim.State.ArmDropped &&
            MathF.Abs(mowerVictim.State.MowerAnimTime - 0.99999934f) < 1e-6f &&
            mowerVictim.State.MowerSquashFrame > 6.999f && mowerVictim.State.MowerSquashFrame < 7f;
        Check("LawnMoweredZombie at T+50: 100 updates, mAnimTime .99999934, frame<7, actor alive",
            squashAt50);
        _runtime.Step(); // T+51: 101st update at tick start sets loopCount=1; UpdateMowered cleans up
        var squashGone = mowerVictim == null || !GodotObject.IsInstanceValid(mowerVictim) ||
                         (mowerVictim.State.MowerSquashTicks == 51 && mowerVictim.State.MowerSquashUpdates == 101 &&
                          mowerVictim.State.RemoveRequested && mowerVictim.State.HeadDropped &&
                          mowerVictim.State.ArmDropped && mowerVictim.State.MowerAnimTime == 1f &&
                          mowerVictim.State.MowerSquashFrame == 7f);
        Check("LawnMoweredZombie at T+51 runs DropHead/DropArm->DieWithLoot and the bridge removes the actor",
            squashGone && squashAt50);

        // A second overlap while already TRIGGERED sets chomp=50: tick1 49 -> 3.1473,
        // tick25 reaches 1.0, tick50 recovers to 3.33 (no flat crawl, no instant snap).
        RebuildActorsAndRuntime();
        _runtime.SeekTo(_runtime.BattleStartTick + 10);
        var twoOverlapsSpawned = _runtime.SpawnZombieAtForTest("Z_01", -10f, 2) &&
                                 _runtime.SpawnZombieAtForTest("Z_01", -30f, 2);
        _runtime.Step();
        Check("mower already-TRIGGERED recontact: both zombies mowed, chomp=50 -> 49, speed 3.1473",
            twoOverlapsSpawned && _runtime.MowerKills(2) == 2 && _runtime.MowerChompTicks(2) == 49 &&
            MathF.Abs(_runtime.MowerLastSpeed(2) - 3.1473f) < 0.001f && _runtime.MowerRunTicks(2) == 1);
        for (var i = 0; i < 24; i++)
            _runtime.Step();
        Check("mower chomp=50 recontact decelerates to the minimum 1.0 at tick 25",
            _runtime.MowerChompTicks(2) == 25 && MathF.Abs(_runtime.MowerLastSpeed(2) - 1f) < 1e-4f);
        for (var i = 0; i < 25; i++)
            _runtime.Step();
        Check("mower chomp=50 recontact recovers to 3.33 at tick 50",
            _runtime.MowerChompTicks(2) == 0 && MathF.Abs(_runtime.MowerLastSpeed(2) - 3.33f) < 1e-4f);

        // ---- r7 house-entry / ZombiesWon cutscene (real frozen actor + door masks) ----
        RebuildActorsAndRuntime();
        _runtime.SeekTo(_runtime.BattleStartTick + 10);
        var houseAudioStart = _audio.CueLog.Count;
        Check("fresh battle runtime for ZombiesWon cutscene", _runtime.Phase == LevelPhase.Battle &&
            !_houseDoorTopLayer.Visible);
        Check("day-lawn GameOver door bottom/top masks are in the runtime bundle",
            _assets.Texture("background1_gameover_interior_overlay.png")?.GetSize() == new Vector2(70, 195) &&
            _assets.Texture("background1_gameover_mask.png")?.GetSize() == new Vector2(47, 248));
        Check("house-entry real zombie spawned at board edge (mower spent)",
            _runtime.SpawnHouseEntryZombieForTest(-99f, 2) && _runtime.HouseEntryHandle == 0);
        var edgeGuard = 0;
        while (!_runtime.HouseEntryActive && edgeGuard++ < 30)
            _runtime.Step();
        UpdateHouseEntryZombie();
        var houseActor = _runtime.HouseEntryHandle != 0 && _houseEntryActor != null && GodotObject.IsInstanceValid(_houseEntryActor)
            ? _houseEntryActor
            : (_runtime.HouseEntryHandle != 0 ? FindHouseEntryActor(_runtime.HouseEntryHandle) : null);
        Check("real zombie crossing x<=-100 starts WalkIntoHouse (actor kept, not replaced by a copy)",
            _runtime.HouseEntryActive && _runtime.HouseEntryHandle != 0 && houseActor != null &&
            _runtime.HouseEntryStartX <= -100f && _runtime.HouseEntryStartX > -101f &&
            _houseEntryActor == houseActor && houseActor.GetParent() == _houseEntryClip &&
            _runtime.BoardShiftX == 0f && _runtime.HouseEntryTicks == 0 && _houseDoorTopLayer.Visible);
        Check("WalkIntoHouse forces row2/y290 (source mPosY)/HouseEntryZombieSlot (above row2 plant, below ordinary row2 zombie), clips x<-123 and hides before ShowZombieWalking",
            houseActor != null && houseActor.State.Row == 2 && houseActor.State.Y == 290f &&
            houseActor.ZIndex == RowBandZ.At(2, RowBandZ.HouseEntryZombieSlot) && !houseActor.Visible && _houseEntryClip.ClipContents &&
            _houseEntryClip.Position == new Vector2(-123f, 0f) &&
            _houseEntryClip.Size == new Vector2(800f, 600f) &&
            _houseDoorTopLayer.GetParent() == _entityRoot && _houseDoorTopLayer.ZIndex == RowBandZ.Grave(3) + 2);
        while (_runtime.HouseEntryTicks < 1500 && _runtime.HouseEntryActive && _runtime.HouseEntryTicks < 20000)
            _runtime.Step();
        UpdateHouseEntryZombie();
        (float X, int Frame, float Cursor) expectedHidden = houseActor?.State.Definition.Walk is { } walkHidden
            ? AdvanceHouseEntryGait(walkHidden, _houseEntryWalkAnimation, _houseEntryWalkStartFrame,
                _houseEntryWalkStartCursor, _houseEntryWalkStartX, _houseEntryWalkRate, 150, 0)
            : default;
        Check("cutscene holds at 1500 ms before pan and zombie stays hidden",
            _runtime.HouseEntryTicks == 1500 && _runtime.BoardShiftX == 0f &&
            houseActor != null && !houseActor.Visible &&
            Math.Abs(houseActor.State.X - _houseEntryWalkStartX) < 0.0001f &&
            houseActor.State.WalkFrame == expectedHidden.Frame &&
            Math.Abs(houseActor.State.WalkFrameCursor - expectedHidden.Cursor) < 0.001f &&
            (houseActor.State.WalkFrame != _houseEntryWalkStartFrame ||
             Math.Abs(houseActor.State.WalkFrameCursor - _houseEntryWalkStartCursor) > 0.001f));
        Check("r8 E: hidden 1500 ms advances the walk gait clock without moving X",
            houseActor != null && houseActor.State.WalkFrame == expectedHidden.Frame &&
            Math.Abs(houseActor.State.WalkFrameCursor - expectedHidden.Cursor) < 0.001f &&
            Math.Abs(houseActor.State.X - _houseEntryWalkStartX) < 0.0001f);
        _runtime.Step(); // 1510 ms: first ShowZombieWalking && UpdateZombieWalking tick
        UpdateHouseEntryZombie();
        (float X, int Frame, float Cursor) expectedFirst = houseActor?.State.Definition.Walk is { } walkFirst
            ? AdvanceHouseEntryGait(walkFirst, _houseEntryWalkAnimation, _houseEntryWalkStartFrame,
                _houseEntryWalkStartCursor, _houseEntryWalkStartX, _houseEntryWalkRate, 151, 1)
            : default;
        (float X, int Frame, float Cursor) oldFrozenClockFirst = houseActor?.State.Definition.Walk is { } walkOld
            ? AdvanceHouseEntryGait(walkOld, _houseEntryWalkAnimation, _houseEntryWalkStartFrame,
                _houseEntryWalkStartCursor, _houseEntryWalkStartX, _houseEntryWalkRate, 1, 1)
            : default;
        Check("r8 E: 1510 ms carrier phase is 151 animation ticks (not the old frozen 1-tick phase)",
            (expectedFirst.Frame != oldFrozenClockFirst.Frame ||
             Math.Abs(expectedFirst.Cursor - oldFrozenClockFirst.Cursor) > 0.001f) &&
            Math.Abs(expectedFirst.X - oldFrozenClockFirst.X) > 0.0001f);
        Check("1510 ms: ShowZombieWalking shows the real anim_walk/_ground tick from the carried frame",
            houseActor != null && houseActor.Visible && _houseEntryWalkAnimation is "anim_walk" or "anim_walk2" &&
            houseActor.Sprite?.Body?.CurrentAnimation?.Name == _houseEntryWalkAnimation &&
            Math.Abs(houseActor.State.X - expectedFirst.X) < 0.001f &&
            houseActor.State.WalkFrame == expectedFirst.Frame &&
            Math.Abs(houseActor.State.WalkFrameCursor - expectedFirst.Cursor) < 0.001f &&
            // With the carried 151-tick gait phase the first moving tick's _ground delta is ~0,
            // so X is allowed to stay at startX here; later ticks (2500ms check) must walk left.
            houseActor.State.X <= _houseEntryWalkStartX + 0.0001f &&
            Math.Abs(houseActor.Position.X + _houseEntryClip.Position.X - houseActor.State.X) < 0.001f &&
            houseActor.ZIndex == RowBandZ.At(2, RowBandZ.HouseEntryZombieSlot));
        while (_runtime.HouseEntryTicks < 2500 && _runtime.HouseEntryActive && _runtime.HouseEntryTicks < 20000)
            _runtime.Step();
        ApplyBoardShift(_runtime.BoardShiftX);
        UpdateHouseEntryZombie();
        (float X, int Frame, float Cursor) expectedMid = houseActor?.State.Definition.Walk is { } walkMid
            ? AdvanceHouseEntryGait(walkMid, _houseEntryWalkAnimation, _houseEntryWalkStartFrame,
                _houseEntryWalkStartCursor, _houseEntryWalkStartX, _houseEntryWalkRate, 250, 100)
            : default;
        Check("house-entry board pan mid = 110px (double smoothstep)",
            _runtime.HouseEntryTicks == 2500 && Math.Abs(_runtime.BoardShiftX - 110f) < 0.01f);
        Check("WalkIntoHouse keeps anim_walk on row 2 at y=290 (source mPosY unchanged, R163), walks via _ground from startX",
            houseActor != null && houseActor.Visible && _houseEntryWalkAnimation is "anim_walk" or "anim_walk2" &&
            houseActor.Sprite?.Body?.CurrentAnimation?.Name == _houseEntryWalkAnimation &&
            Math.Abs(houseActor.State.X - expectedMid.X) < 0.001f &&
            houseActor.State.WalkFrame == expectedMid.Frame &&
            Math.Abs(houseActor.State.WalkFrameCursor - expectedMid.Cursor) < 0.001f &&
            expectedMid.X < _houseEntryWalkStartX - 1f && houseActor.State.Row == 2 && houseActor.State.Y == 290f &&
            houseActor.ZIndex == RowBandZ.At(2, RowBandZ.HouseEntryZombieSlot) && houseActor.Position.Y == 290f &&
            Math.Abs(houseActor.Position.X + _houseEntryClip.Position.X - houseActor.State.X) < 0.001f);
        var shadowSource = _houseShadowLayer?.Source;
        var shadowFiltered = shadowSource != null && _houseShadowOriginalSource != null && houseActor != null &&
            !shadowSource().Any(item => item.Kind == GroundShadowKind.Zombie &&
                Math.Abs(item.X - houseActor.State.Definition.GroundShadowWorldX(houseActor.State.X)) < 0.02f &&
                Math.Abs(item.Y - houseActor.State.Definition.GroundShadowWorldY(houseActor.State.Y)) < 0.02f);
        Check("cutscene shadow source excludes only the walk-in zombie (removed once it is clipped)",
            shadowFiltered);
        while (_runtime.HouseEntryTicks < 3500 && _runtime.HouseEntryActive && _runtime.HouseEntryTicks < 20000)
            _runtime.Step();
        UpdateHouseEntryZombie();
        Check("house-entry board shift reaches 220 at 3500 ms; clipped actor x is board-relative",
            _runtime.BoardShiftX == 220f && houseActor != null && houseActor.Visible &&
            houseActor.State.X < -123f);
        // source-r8 (machine code 0x43c476..0x43c62b): the two chomps are strict
        // mCutsceneTime == 6000-900 (5100) and == 6000-400 (5600), then scream at 6000.
        // The old 5775/5900 numbers were Ghidra int* pointer-arithmetic element counts.
        while (_runtime.HouseEntryTicks < 5090 && _runtime.HouseEntryActive && _runtime.HouseEntryTicks < 20000)
            _runtime.Step();
        var cuesBeforeChomp = _audio.CueLog.Skip(houseAudioStart).ToList();
        Check("house entry: t=0 StartZombiesWon played losemusic once; no chomp/scream before 5100",
            _runtime.HouseEntryTicks == 5090 && _runtime.HouseEntryChompCount == 0 &&
            !_runtime.HouseEntryScreamPlayed && !_runtime.HouseEntryScreenLayer &&
            cuesBeforeChomp.Count(cue => cue == "lose") == 1 &&
            cuesBeforeChomp.Count(cue => cue == "chomp") == 0 &&
            cuesBeforeChomp.Count(cue => cue == "scream") == 0);
        _runtime.Step(); // 5100
        var cuesAtFirstChomp = _audio.CueLog.Skip(houseAudioStart).ToList();
        Check("first FOLEY_CHOMP fires at exactly 5100 ms (chomp cue #1 of 2)",
            _runtime.HouseEntryTicks == 5100 && _runtime.HouseEntryChompCount == 1 &&
            cuesAtFirstChomp.Count(cue => cue == "chomp") == 1 &&
            cuesAtFirstChomp.Count(cue => cue == "scream") == 0 &&
            _runtime.HouseEntryReanimFrame == -1);
        while (_runtime.HouseEntryTicks < 5590 && _runtime.HouseEntryActive && _runtime.HouseEntryTicks < 20000)
            _runtime.Step();
        Check("no second chomp during 5110..5590 (only one chomp so far)",
            _runtime.HouseEntryTicks == 5590 && _runtime.HouseEntryChompCount == 1 &&
            _audio.CueLog.Skip(houseAudioStart).Count(cue => cue == "chomp") == 1);
        _runtime.Step(); // 5600
        var cuesAfterSecondChomp = _audio.CueLog.Skip(houseAudioStart).ToList();
        Check("second FOLEY_CHOMP fires at exactly 5600 ms (chomp cue #2 of 2)",
            _runtime.HouseEntryTicks == 5600 && _runtime.HouseEntryChompCount == 2 &&
            cuesAfterSecondChomp.Count(cue => cue == "chomp") == 2 &&
            cuesAfterSecondChomp.Count(cue => cue == "scream") == 0 &&
            !_runtime.HouseEntryScreamPlayed);
        while (_runtime.HouseEntryTicks < 5990 && _runtime.HouseEntryActive && _runtime.HouseEntryTicks < 20000)
            _runtime.Step();
        Check("scream is still pending at 5990 ms (strict ==6000 guard)",
            _runtime.HouseEntryTicks == 5990 && _runtime.HouseEntryChompCount == 2 &&
            !_runtime.HouseEntryScreamPlayed &&
            _audio.CueLog.Skip(houseAudioStart).Count(cue => cue == "scream") == 0);
        _runtime.Step(); // 6000
        ApplyBoardShift(_runtime.BoardShiftX);
        UpdateZombiesWonCutscene();
        var houseCues = _audio.CueLog.Skip(houseAudioStart).ToList();
        var firstChompCue = houseCues.IndexOf("chomp");
        var secondChompCue = houseCues.LastIndexOf("chomp");
        Check("6000 ms ZombiesWon reanim starts at (-220,0) + scream",
            _runtime.HouseEntryScreamPlayed && _runtime.HouseEntryReanimFrame == 0 &&
            _zombiesWonReanim != null && _zombiesWonReanim.Visible &&
            _zombiesWonReanim.CurrentAnimation?.Name == "ZombiesWonFull" && _cutsceneDarkLayer.Visible &&
            _zombiesWonReanim.Position == new Vector2(-220f, 0f) &&
            _zombiesWonLayer.Position == new Vector2(220f, 0f));
        var r13ScaleAt6000 = _zombiesWonReanim?.GetTrackTransform("ZombiesWon")
            .BasisXform(new Vector2(1f, 0f)).Length() ?? 0f;
        Check("r13 ZombiesWon t=6000 same-tick update: cursor 0.115, linearly interpolated sx 0.027235",
            _zombiesWonReanim != null && MathF.Abs(_zombiesWonReanim.Cursor - 0.115f) < 0.0001f &&
            MathF.Abs(r13ScaleAt6000 - 0.027235f) < 0.0001f);
        Check("house-entry audio once each: lose@0 -> chomp@5100 -> chomp@5600 -> scream@6000",
            houseCues.Count(cue => cue == "lose") == 1 &&
            houseCues.Count(cue => cue == "chomp") == 2 &&
            houseCues.Count(cue => cue == "scream") == 1 &&
            houseCues.IndexOf("lose") < firstChompCue && firstChompCue < secondChompCue &&
            secondChompCue < houseCues.IndexOf("scream"));
        // 100 Hz source updates: n=1..95 give distinct fractional sx values; n=96 reaches
        // frame 11 / sx=1.0, and the remaining ticks hold it. The old integer 12 Hz frame
        // index produced only 12 distinct scales (0.017, 0.106, ..., 1.0).
        var r13DistinctScales = new HashSet<int> { (int)MathF.Round(r13ScaleAt6000 * 1_000_000f) };
        var r13PreviousScale = r13ScaleAt6000;
        var r13Monotonic = true;
        while (_runtime.HouseEntryTicks < 7000 && _runtime.HouseEntryActive && _runtime.HouseEntryTicks < 20000)
        {
            _runtime.Step();
            UpdateZombiesWonCutscene();
            var r13Scale = _zombiesWonReanim?.GetTrackTransform("ZombiesWon")
                .BasisXform(new Vector2(1f, 0f)).Length() ?? 0f;
            if (r13Scale + 0.00001f < r13PreviousScale)
                r13Monotonic = false;
            r13PreviousScale = r13Scale;
            r13DistinctScales.Add((int)MathF.Round(r13Scale * 1_000_000f));
        }
        ApplyBoardShift(_runtime.BoardShiftX);
        UpdateZombiesWonCutscene();
        Check("7000 ms shake on, reanim frame 12, fullscreen dark alpha is one 50% quad",
            _runtime.HouseEntryShakeActive && _runtime.HouseEntryReanimFrame == 12 &&
            MathF.Abs(ZombiesWonDarkAlpha(7000) - 0.5f) < 1e-4f);
        var r13ScaleAt7000 = _zombiesWonReanim?.GetTrackTransform("ZombiesWon")
            .BasisXform(new Vector2(1f, 0f)).Length() ?? 0f;
        Check("r13 source clock n=.01*12/24 per 100Hz tick, span23: cursor 11.615 at 7000ms, 96 distinct scales, monotonic sx=1.0",
            _zombiesWonReanim != null && MathF.Abs(_zombiesWonReanim.Cursor - 11.615f) < 0.001f &&
            r13Monotonic && r13DistinctScales.Count == 96 && MathF.Abs(r13ScaleAt7000 - 1f) < 0.0001f);
        while (_runtime.HouseEntryTicks < 8000 && _runtime.HouseEntryActive && _runtime.HouseEntryTicks < 20000)
            _runtime.Step();
        ApplyBoardShift(_runtime.BoardShiftX);
        UpdateZombiesWonCutscene();
        var greenTrack = _zombiesWonReanim?.GetTrackTransform("ZombiesWon");
        var greenCenterX = (_zombiesWonLayer.Position.X + (_zombiesWonReanim?.Position.X ?? 0f) +
                            (greenTrack?.Origin.X ?? 0f) + 275f);
        var greenCenterY = ((_zombiesWonReanim?.Position.Y ?? 0f) + (greenTrack?.Origin.Y ?? 0f) + 242.5f);
        Check("8000 ms shake off, reanim holds final image frame 23",
            !_runtime.HouseEntryShakeActive && _runtime.HouseEntryReanimFrame == 23 &&
            _runtime.Phase == LevelPhase.Battle && _runtime.HouseEntryActive &&
            _zombiesWonReanim != null && _zombiesWonReanim.IsTrackVisibleNow("ZombiesWon") &&
            MathF.Abs(_zombiesWonReanim.Cursor - 23f) < 0.0001f);
        Check("native 僵尸吃掉了你的脑子 green text is screen-centred (404.9, 301.9)",
            Math.Abs(greenCenterX - 404.9f) < 0.6f && Math.Abs(greenCenterY - 301.9f) < 0.6f);
        while (_runtime.HouseEntryTicks < 11000 && _runtime.HouseEntryActive && _runtime.HouseEntryTicks < 20000)
            _runtime.Step();
        ApplyBoardShift(_runtime.BoardShiftX);
        UpdateZombiesWonCutscene();
        UpdateHouseEntryZombie();
        Check("11000 ms -> anim_screen frame24 hides ZombiesWon text, keeps dark layer, shows GameOverDialog",
            _runtime.Phase == LevelPhase.Lost && !_runtime.HouseEntryActive &&
            _runtime.HouseEntryScreenShown && _gameOverLayer.Visible && _zombiesWonReanim != null &&
            _zombiesWonReanim.Visible && _zombiesWonReanim.CurrentAnimation?.Name == "anim_screen" &&
            _zombiesWonReanim.CurrentGlobalFrame == 24 && !_zombiesWonReanim.IsTrackVisibleNow("ZombiesWon") &&
            _cutsceneDarkLayer.Visible && MathF.Abs(ZombiesWonDarkAlpha(11000) - 0.5f) < 1e-4f &&
            _houseDoorTopLayer.Visible && houseActor != null && !houseActor.Visible &&
            _zombiesWonLayer.Position == new Vector2(220f, 0f));
        Check("GameOverDialog native geometry 320x254 @ (240,173) + buttons",
            GameOverDialogRect == new Rect2(240, 173, 320, 254) &&
            GameOverTryAgainRect == new Rect2(289, 347, 209, 46) &&
            GameOverMenuRect == new Rect2(635, -10, 163, 46));
        var gameOverTitle = (_loc.Text("GAME_OVER", _loc.IsChinese ? "游戏结束" : "GAME OVER") ?? "").Trim();
        // v1.1.8 v118-fonts: GameOverDialog is a 1051 LawnDialog; its header follows the same
        // B31/v1.1.7 rule as the pause/quit dialogs (CN cn24b at 24/26, 10px left of centre;
        // EN DwarvenTodcraft24 centred). Assert the real drawn header recipe, not a stale
        // cn36-at-1.0 centred assumption.
        var gameOverFont = _loc.IsChinese
            ? _assets.Font("cn24b") ?? _loc.HintFont ?? _fontSmall
            : _assets.Font("DwarvenTodcraft24") ?? _fontSmall;
        var gameOverScale = _loc.IsChinese ? 24f / 26f : 1f;
        var gameOverShiftX = _loc.IsChinese ? 10f : 0f;
        var gameOverInk = gameOverFont?.InkBounds(gameOverTitle, gameOverScale) ?? default;
        var gameOverInkCenterX = GameOverDialogRect.GetCenter().X - gameOverShiftX -
            (gameOverFont?.Measure(gameOverTitle, gameOverScale) ?? 0f) * 0.5f +
            (gameOverInk.Left + gameOverInk.Right) * 0.5f;
        Check("GameOver title ink follows the 1051 LawnDialog header rule (CN cn24b 24/26 shifted 10px left; EN centred; <=1px)",
            gameOverFont != null &&
            MathF.Abs(gameOverInkCenterX - (GameOverDialogRect.GetCenter().X - gameOverShiftX)) <= 1f);

        // ---- r8 Zombie::CheckForBoardEdge (0x52b280): mHasHead gate ----
        // A headless zombie does not call Board::ZombiesWon; at mX <= edge+70 (-30 for
        // Z_01) it takes TakeDamage(1800, 9). Z_01 splits at body health < 270/3 = 90.
        RebuildActorsAndRuntime();
        _runtime.SeekTo(_runtime.BattleStartTick + 10);
        Check("headless gate: fresh battle runtime spawns real Z_01 at x=-10 (row2 mower spent)",
            _runtime.SpawnHouseEntryZombieForTest(-10f, 2));
        var headlessCombat = _bridge as IActorCombatBridge;
        var headlessHandle = headlessCombat?.SnapshotActors().FirstOrDefault(s => s.IsZombie && s.IsAlive).Handle ?? 0;
        var headlessDamaged = headlessCombat != null &&
            !headlessCombat.ApplyDamageToActor(headlessHandle, 190, DamageKind.Normal);
        var headlessSnap = headlessCombat?.SnapshotActors().FirstOrDefault(s => s.Handle == headlessHandle) ?? default;
        Check("headless gate: Z_01 at 80/270 health is alive with HeadDropped event recorded",
            headlessHandle != 0 && headlessDamaged && headlessSnap.IsAlive && headlessSnap.Health == 80 &&
            _runtime.ActorEvents.Any(e => e.Kind == "HeadDropped" && e.ActorId == headlessHandle));
        var headlessLastAliveX = float.NaN;
        var headlessGuard = 0;
        while (headlessGuard++ < 300 && _runtime.Phase == LevelPhase.Battle && !_runtime.HouseEntryActive)
        {
            var snap = headlessCombat?.SnapshotActors().FirstOrDefault(s => s.Handle == headlessHandle) ?? default;
            if (!snap.IsAlive)
                break;
            headlessLastAliveX = snap.X;
            _runtime.Step();
        }
        var headlessAfter = headlessCombat?.SnapshotActors().FirstOrDefault(s => s.Handle == headlessHandle) ?? default;
        Check("headless gate: headless zombie never triggers ZombiesWon; TakeDamage(1800) at edge+70 kills it",
            !_runtime.HouseEntryActive && _runtime.Phase == LevelPhase.Battle && _runtime.HouseEntryHandle == 0 &&
            _runtime.HouseEntryChompCount == 0 && !headlessAfter.IsAlive &&
            headlessLastAliveX > -30f && headlessLastAliveX <= -29.5f &&
            _runtime.ActorEvents.Any(e => e.Kind == "Died" && e.ActorId == headlessHandle));

        // =====================================================================
        // r8b-level-gaps (task r8b-level-gaps): P0/P1/P2 acceptance
        // =====================================================================

        // ---- r8 C1: sky sun parameters (Board::UpdateSunSpawn / Coin from sky) ----
        RebuildActorsAndRuntime();
        _runtime.AutoDemo = false;
        _runtime.DevSkipTutorial(); // system test: sky sun is tutorial-independent
        _runtime.SeekTo(_runtime.BattleStartTick + 10);
        var r8bSkyInitialCountdown = _runtime.SkySunCountdown + 10;
        var r8bSkySpawns = new List<(float X, float Y, float TargetY, int Countdown)>();
        var r8bSkyGuard = 0;
        while (r8bSkySpawns.Count < 3 && r8bSkyGuard++ < 5000 && _runtime.Phase == LevelPhase.Battle)
        {
            var r8bSkyBefore = _runtime.SkySunsFallen;
            _runtime.Step();
            if (_runtime.SkySunsFallen > r8bSkyBefore)
            {
                var r8bFreshSun = _runtime.Suns.Where(s => s.Falling && s.Value == 25)
                    .OrderByDescending(s => s.Id).FirstOrDefault();
                r8bSkySpawns.Add((r8bFreshSun.X, r8bFreshSun.Y, r8bFreshSun.TargetY, _runtime.SkySunCountdown));
            }
        }
        Check("C1 sky sun: initial countdown RandRangeInt(425,700) and three sky suns spawned in battle",
            r8bSkyInitialCountdown is >= 425 and <= 700 && r8bSkySpawns.Count == 3);
        var r8bSkyGeometryOk = r8bSkySpawns.Count == 3;
        var r8bSkyCountdownOk = r8bSkySpawns.Count == 3;
        for (var i = 0; i < r8bSkySpawns.Count; i++)
        {
            var s = r8bSkySpawns[i];
            var n = i + 1;
            var lower = Math.Min(950, 425 + n * 10);
            r8bSkyGeometryOk &= s.X >= 100f && s.X <= 649f && MathF.Abs(s.X - MathF.Round(s.X)) < 1e-4f &&
                                s.Y == 60f &&
                                s.TargetY >= 300f && s.TargetY <= 549f &&
                                MathF.Abs(s.TargetY - MathF.Round(s.TargetY)) < 1e-4f;
            r8bSkyCountdownOk &= s.Countdown >= lower && s.Countdown <= lower + 274;
        }
        Check("C1 sky sun: spawn x=100..649, y=60, targetY=300..549 (integers, no row dependence)",
            r8bSkyGeometryOk);
        Check("C1 sky sun: next countdown = min(950,425+n*10)+Rand(275), n=1..3",
            r8bSkyCountdownOk);

        // ---- r8 D / A / I: win music once, native AwardScreen, NEXT LEVEL persistence ----
        if (File.Exists(selftestProfilePath))
            File.Delete(selftestProfilePath);
        var r8bCleanProfile = UserProfileStore.LoadOrCreate();
        Check("r8b selftest profile is isolated from real user://profile.json",
            string.Equals(UserProfileStore.ProfilePath, selftestProfilePath, StringComparison.OrdinalIgnoreCase) &&
            r8bCleanProfile.Level == 1 && r8bCleanProfile.Unlocks.Count == 0);

        var r8bBack = _assets.Texture("AwardScreen_Back.jpg");
        var r8bLarge = _assets.Texture("SeedPacket_Larger.png");
        var r8bPlantSheet = _assets.Texture("packet_plants.png");
        var r8bSeedSheet = _assets.Texture("seeds.png");
        var r8bGlow = _assets.Texture("AwardGlow.png");
        Check("A native AwardScreen r6 assets present: Back 800x600, packet sheets, buttons, fonts",
            r8bBack != null && r8bBack.GetSize() == new Vector2(800, 600) &&
            r8bLarge != null && r8bLarge.GetSize() == new Vector2(100, 140) &&
            r8bPlantSheet != null && r8bPlantSheet.GetSize() == new Vector2(650, 70) &&
            r8bSeedSheet != null && r8bSeedSheet.GetSize() == new Vector2(450, 70) &&
            _assets.Texture("SeedChooser_Button.png")?.GetSize() == new Vector2(156, 42) &&
            _assets.Texture("SeedChooser_Button_Glow.png")?.GetSize() == new Vector2(156, 42) &&
            _assets.Texture("SeedChooser_Button_Disabled.png")?.GetSize() == new Vector2(156, 42) &&
            _assets.Font("DwarvenTodcraft24") != null && _assets.Font("DwarvenTodcraft18Yellow") != null &&
            _assets.Font("DwarvenTodcraft15") != null && _assets.Font("BrianneTod16") != null &&
            _assets.Font("Pico129") != null && _assets.Font("cn36") != null && _assets.Font("cn19") != null &&
            _assets.Font("cn15") != null);
        Check("A AwardScreen source geometry: title/name/tooltip/2x packet/button",
            AwardPrimaryRect == new Rect2(324, 500, 156, 42) &&
            AwardPacketRect == new Rect2(350, 129, 100, 140) &&
            AwardDescriptionRect == new Rect2(285, 360, 230, 90) &&
            AwardPlantOrigin == new Vector2(360f, 147f) && AwardScreenFadeTicks == 180);
        Check("A 1-1 data has no screenshot fields; nextLevel=1-2 and reward SUNFLOWER",
            string.IsNullOrEmpty(_definition.Presentation?.VictoryArt) &&
            string.IsNullOrEmpty(_definition.Presentation?.GameOverArt) &&
            _definition.NextLevel == "1-2" &&
            _definition.Reward?.Seeds.SequenceEqual(new[] { "SUNFLOWER" }) == true);
        var r8bVictoryRemaining =
            ProjectSettings.GlobalizePath("res://assets_local/generated/startup_slice/images/victory_1_1.png");
        var r8bVictoryBattleAll =
            ProjectSettings.GlobalizePath("res://assets_local/generated/battle_all/images/victory_1_1.png");
        var r8bVictoryBattle11 =
            ProjectSettings.GlobalizePath("res://assets_local/generated/battle_1_1/images/victory_1_1.png");
        var r8bVictoryImportedDir = ProjectSettings.GlobalizePath("res://.godot/imported");
        var r8bVictoryImported = Directory.Exists(r8bVictoryImportedDir) &&
            Directory.EnumerateFiles(r8bVictoryImportedDir, "victory_1_1.png*").Any();
        Check("A victory_1_1.png copies + import cache deleted; Texture() cannot load it",
            !File.Exists(r8bVictoryRemaining) && !File.Exists(r8bVictoryBattleAll) &&
            !File.Exists(r8bVictoryBattle11) && !r8bVictoryImported &&
            _assets.Texture("victory_1_1.png") == null);

        RebuildActorsAndRuntime();
        _runtime.AutoDemo = false;
        _runtime.SeekTo(_runtime.BattleStartTick + 10);
        Check("A/Battle: AwardScreen layers + real SunFlower pose stay hidden before Won",
            !_awardScreenLayer.Visible && !_awardScreenPlantLayer.Visible && !_awardButtonGlowLayer.Visible &&
            !_awardScreenFadeLayer.Visible && _awardPlantPose != null && _awardPlantPose.IsConfigured &&
            !_awardPlantPose.Visible && _awardPlantPose.Body?.CurrentAnimation?.Name == "anim_idle" &&
            _awardPlantPose.Position == AwardPlantOrigin);

        var r18AwardMusicBefore = _audio.AwardMusicPlayCount;
        var r8bWinCueStart = _audio.CueLog.Count;
        var r8bAwardStarted = _runtime.StartLevelAwardForTest(400f, 240f);
        var r8bAwardCollected = _runtime.CollectLevelAward();
        var r8bWinCues = _audio.CueLog.Skip(r8bWinCueStart).ToList();
        Check("D winmusic: StartWinMusic plays PlayCue(win) once; no extra sfx:winmusic.ogg",
            r8bAwardStarted && r8bAwardCollected &&
            r8bWinCues.Count(cue => cue == "win") == 1 &&
            r8bWinCues.Count(cue => cue == "sfx:winmusic.ogg") == 0);

        // r8 I: AwardGlow/AwardFlash1..4 (Award.xml) become live with the pickup particle system.
        var r8bAccelerationBefore = MenuSettings.Acceleration3D;
        MenuSettings.Acceleration3D = true;
        UpdateAwardParticles();
        var r8bParticleStartTick = _runtime.Tick;
        MenuSettings.Acceleration3D = r8bAccelerationBefore;
        Check("I AwardGlow: AwardGlow.png 32x32 and glow/flash emitters armed at pickup",
            _awardParticles != null && _awardParticles.RaysEnabled && r8bGlow != null &&
            r8bGlow.GetSize() == new Vector2(32, 32) &&
            _awardParticles.StarCount == 50 && _awardParticles.RayCount == 32 &&
            !_awardParticles.GlowAliveAt(r8bParticleStartTick) &&
            _awardParticles.ActiveFlashCountAt(r8bParticleStartTick) == 1);
        Check("I AwardGlow: systemAge 270..1499 only (spawnMinActive 1 at t>0.18 of dur 1500)",
            !_awardParticles!.GlowAliveAt(r8bParticleStartTick + 269) &&
            _awardParticles.GlowAliveAt(r8bParticleStartTick + 270) &&
            _awardParticles.GlowAliveAt(r8bParticleStartTick + 1499) &&
            !_awardParticles.GlowAliveAt(r8bParticleStartTick + 1500));
        Check("I AwardFlash1..4: births 0/80/120/160, durations 30/40/40/40 (one or zero alive as specified)",
            _awardParticles.ActiveFlashCountAt(r8bParticleStartTick + 0) == 1 &&
            _awardParticles.ActiveFlashCountAt(r8bParticleStartTick + 29) == 1 &&
            _awardParticles.ActiveFlashCountAt(r8bParticleStartTick + 30) == 0 &&
            _awardParticles.ActiveFlashCountAt(r8bParticleStartTick + 79) == 0 &&
            _awardParticles.ActiveFlashCountAt(r8bParticleStartTick + 80) == 1 &&
            _awardParticles.ActiveFlashCountAt(r8bParticleStartTick + 119) == 1 &&
            _awardParticles.ActiveFlashCountAt(r8bParticleStartTick + 120) == 1 &&
            _awardParticles.ActiveFlashCountAt(r8bParticleStartTick + 159) == 1 &&
            _awardParticles.ActiveFlashCountAt(r8bParticleStartTick + 160) == 1 &&
            _awardParticles.ActiveFlashCountAt(r8bParticleStartTick + 199) == 1 &&
            _awardParticles.ActiveFlashCountAt(r8bParticleStartTick + 200) == 0);

        // ---- r12: native Board::DrawFadeOut is WHITE on normal levels (was black) ----
        var r12FadeLayerWired = _awardFadeLayer != null && _awardFadeLayer.DrawAction == DrawAwardFade &&
            _awardFadeLayer.ZIndex >= _awardStarsLayer.ZIndex && _awardFadeLayer.ZIndex < _awardScreenLayer.ZIndex &&
            _awardFadeLayer.GetIndex() > _awardStarsLayer.GetIndex() &&
            _awardFadeLayer.GetIndex() < _awardScreenLayer.GetIndex();
        for (var r12Step = 0; r12Step < 399; r12Step++)
            _runtime.Step();
        var r12FadeAt399 = _runtime.LevelAwardFadeAlpha;
        _runtime.Step(); // collect tick 400: fade starts
        var r12FadeAt400 = _runtime.LevelAwardFadeAlpha;
        for (var r12Step = 0; r12Step < 100; r12Step++)
            _runtime.Step(); // collect tick 500: half way
        var r12FadeAt500 = _runtime.LevelAwardFadeAlpha;
        var r12FadeColor500 = LevelAwardFadeColor(r12FadeAt500);
        Check("r12 board fade: DrawFadeOut is WHITE for 1-1, linear alpha 0→0.5→1 over collect ticks 400..600",
            r12FadeLayerWired && _runtime.Phase == LevelPhase.Battle &&
            r12FadeAt399 == 0f && r12FadeAt400 == 0f &&
            Math.Abs(r12FadeAt500 - 0.5f) < 0.0001f &&
            r12FadeColor500 == new Color(1f, 1f, 1f, 0.5f) &&
            LevelAwardFadeColor(1f) == new Color(1f, 1f, 1f, 1f));
        Check("R156 board fade: every award (even note data with Fade=black, e.g. 4-9) brightens to WHITE",
            _definition.Reward is { EffectiveFade: "white" } && !_definition.Reward.IsBlackFade &&
            !new LevelRewardDefinition { Fade = "white" }.IsBlackFade &&
            new LevelRewardDefinition { Fade = "black" }.IsBlackFade &&
            LevelAwardFadeColor(0.5f) == new Color(1f, 1f, 1f, 0.5f) &&
            LevelAwardFadeColor(1f) == new Color(1f, 1f, 1f, 1f));

        var r8bWonGuard = 0;
        Check("r18 AwardScreen music waits for the AwardScreen, not the packet pickup",
            _runtime.Phase == LevelPhase.Battle && _runtime.AwardScreenTicks == 0 &&
            _audio.AwardMusicPlayCount == r18AwardMusicBefore &&
            _audio.LastMusicTrack != LevelAudioBridge.AwardMusicTrack);
        while (_runtime.Phase == LevelPhase.Battle && r8bWonGuard++ < 800)
            _runtime.Step();
        UpdateAwardScreenVisuals();
        Check("A AwardScreen reaches Won after the 600-tick award flight; no extra winmusic launch at completion",
            _runtime.Phase == LevelPhase.Won && _runtime.AwardScreenTicks == 0 &&
            _audio.CueLog.Skip(r8bWinCueStart).Count(cue => cue == "win") == 1 &&
            _audio.CueLog.Skip(r8bWinCueStart).Count(cue => cue == "sfx:winmusic.ogg") == 0);
        var r18Director = PVZGodotZP.UI.Audio.AudioDirector.Instance;
        var r18AwardState = r18Director?.CurrentMusic;
        Check("r18 normal AwardScreen starts original zen_garden once on Won at full volume, looping from 0",
            _audio.AwardMusicPlayCount == r18AwardMusicBefore + 1 &&
            _audio.LastMusicTrack == LevelAudioBridge.AwardMusicTrack &&
            Math.Abs(_audio.LastMusicStartAt) < 1e-9 && Math.Abs(_audio.LastMusicLoopOffset) < 1e-9 &&
            r18Director != null && r18Director.IsMusicPlaying && r18AwardState != null &&
            r18AwardState.Track == LevelAudioBridge.AwardMusicTrack && r18AwardState.VolumeDb == 0f &&
            r18AwardState.FadeSeconds == 0f && r18AwardState.Loop &&
            Math.Abs(r18AwardState.LoopOffsetSeconds) < 1e-9);
        Check("A Won draws native AwardScreen layers (background/text/packet/button), never victory screenshot",
            _awardScreenLayer.Visible && _awardScreenPlantLayer.Visible && _awardButtonGlowLayer.Visible &&
            _awardScreenFadeLayer.Visible && _awardPlantPose != null && _awardPlantPose.Visible &&
            _awardPlantPose.Body?.CurrentAnimation?.Name == "anim_idle" &&
            _awardPlantPose.Position == AwardPlantOrigin && _overlayLayer.DrawAction != null);
        _runtime.Step();
        UpdateAwardScreenVisuals();
        var r8bFadeAt1 = _awardScreenFadeLayer.Visible && _runtime.AwardScreenTicks == 1;
        for (var i = 0; i < 179; i++)
            _runtime.Step();
        UpdateAwardScreenVisuals();
        Check("A AwardScreen fade: white overlay 180 updates (visible tick1, gone at 180, buttons usable)",
            r8bFadeAt1 && _runtime.AwardScreenTicks == 180 && !_awardScreenFadeLayer.Visible &&
            _awardScreenLayer.Visible && _awardButtonGlowLayer.Visible);

        // Localized live copy: both native EN and CN (LawnStrings.json) through LevelLocalization.
        var r8bLocBefore = System.Environment.GetEnvironmentVariable("PVZ_PROFILE_PATH");
        var r8bEnProfilePath = selftestProfilePath + ".en.json";
        var r8bZhProfilePath = selftestProfilePath + ".zh.json";
        File.WriteAllText(r8bEnProfilePath, "{\"Name\":\"Player\",\"Language\":\"en\",\"Level\":1,\"Unlocks\":[]}");
        File.WriteAllText(r8bZhProfilePath, "{\"Name\":\"Player\",\"Language\":\"zh-Hans\",\"Level\":1,\"Unlocks\":[]}");
        System.Environment.SetEnvironmentVariable("PVZ_PROFILE_PATH", r8bEnProfilePath);
        var r8bEnLoc = new LevelLocalization(_assets);
        System.Environment.SetEnvironmentVariable("PVZ_PROFILE_PATH", r8bZhProfilePath);
        var r8bZhLoc = new LevelLocalization(_assets);
        System.Environment.SetEnvironmentVariable("PVZ_PROFILE_PATH", r8bLocBefore ?? selftestProfilePath);
        try { File.Delete(r8bEnProfilePath); File.Delete(r8bZhProfilePath); } catch { }
        Check("A CN/EN AwardScreen live copy: title, Sunflower, tooltip, NEXT LEVEL! (native strings)",
            !r8bEnLoc.IsChinese && r8bZhLoc.IsChinese &&
            AwardTitleFor(r8bEnLoc) == "YOU GOT A NEW PLANT!" &&
            AwardTitleFor(r8bZhLoc) == "你得到一株新植物！" &&
            AwardPlantNameFor(r8bEnLoc, "SUNFLOWER") == "Sunflower" &&
            AwardPlantNameFor(r8bZhLoc, "SUNFLOWER") == "向日葵" &&
            AwardDescriptionFor(r8bEnLoc, "SUNFLOWER") == "Gives you additional sun" &&
            AwardDescriptionFor(r8bZhLoc, "SUNFLOWER") == "提供你额外的阳光" &&
            AwardNextLevelLabelFor(r8bEnLoc) == "NEXT LEVEL!" &&
            AwardNextLevelLabelFor(r8bZhLoc) == "下一关！");
        // v1.0.24 i18n-level: all seven preview zombie display names used by the chooser
        // tooltip (and any houseLabel/survival.nameKey that references them). Six plant-head
        // names are 补译 (CN V2 has no table entry); REDEYE_GARGANTUAR maps to the official
        // CN V2 [REDEYED_GARGANTUAR] = 暴走伽刚特尔. EN stays on its pre-existing fallback.
        var r1024ZombieNames = new (string Key, string Zh, string En)[]
        {
            ("ZOMBIE_PEA_HEAD", "豌豆射手僵尸", "Zombie Pea Head"),
            ("ZOMBIE_WALLNUT_HEAD", "坚果墙僵尸", "Zombie Wallnut Head"),
            ("ZOMBIE_JALAPENO_HEAD", "火爆辣椒僵尸", "Zombie Jalapeno Head"),
            ("ZOMBIE_GATLING_HEAD", "机枪射手僵尸", "Zombie Gatling Head"),
            ("ZOMBIE_SQUASH_HEAD", "窝瓜僵尸", "Zombie Squash Head"),
            ("ZOMBIE_TALLNUT_HEAD", "高坚果僵尸", "Zombie Tallnut Head"),
            ("REDEYE_GARGANTUAR", "暴走伽刚特尔", "Redeye Gargantuar"),
        };
        Check("v1.0.24 CN preview zombie names: 6 plant-head 补译 + official 暴走伽刚特尔",
            r1024ZombieNames.All(entry =>
                r8bZhLoc.Text(entry.Key, ChooserHumanizeToken(entry.Key)) == entry.Zh) &&
            r8bZhLoc.Text("REDEYED_GARGANTUAR", string.Empty) == "暴走伽刚特尔");
        Check("v1.0.24 EN preview zombie names stay unchanged (humanized fallback)",
            r1024ZombieNames.All(entry =>
                r8bEnLoc.Text(entry.Key, ChooserHumanizeToken(entry.Key)) == entry.En));
        Check("Award copy is generic: any SeedId resolves via LawnStrings; trophy title from Reward.Kind",
            AwardPlantNameFor(r8bEnLoc, "WALL_NUT") == "Wall-nut" &&
            // v1.1.0 V110-71/72: cn_shared LawnStrings now carries the CN_V2 raw value 坚果墙.
            AwardPlantNameFor(r8bZhLoc, "WALL_NUT") == "坚果墙" &&
            AwardDescriptionFor(r8bEnLoc, "WALL_NUT") == "Blocks off zombies and protects your other plants" &&
            AwardDescriptionFor(r8bZhLoc, "WALL_NUT") == "阻碍僵尸前进, 并保护你其他的植物" &&
            AwardTitleFor(r8bEnLoc, new LevelRewardDefinition { Kind = "trophy" }) == "You got a Trophy!" &&
            // CN_V2 raw [GOT_TROPHY] = " 你得到了一座奖杯！" (leading padding space is part of the value).
            AwardTitleFor(r8bZhLoc, new LevelRewardDefinition { Kind = "trophy" }) == " 你得到了一座奖杯！" &&
            new LevelRewardDefinition { Kind = "trophy" }.EffectiveAwardTitleKey == "GOT_TROPHY" &&
            new LevelRewardDefinition { Kind = "trophy" }.EffectiveAwardMusic == "zen_garden" &&
            new LevelRewardDefinition { Kind = "trophy" }.EffectiveFade == "white" &&
            new LevelRewardDefinition { Kind = "note" }.EffectiveFade == "black" &&
            new LevelRewardDefinition { Kind = "note" }.EffectiveAwardMusic == string.Empty &&
            new LevelRewardDefinition { Seeds = { "WALL_NUT" } }.EffectiveAwardMusic == "zen_garden");

        var r8bOutsideCuesBefore = _audio.CueLog.Count;
        _GuiInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = new Vector2(10f, 10f) });
        var r8bProfileAfterOutside = UserProfileStore.LoadOrCreate();
        Check("A clicking outside NEXT LEVEL! does not save/route or advance profile",
            !_awardNextLevelRequested && !_awardCompletionPersisted && !_awardSaveFailed &&
            r8bProfileAfterOutside.Level == 1 && r8bProfileAfterOutside.Unlocks.Count == 0 &&
            _audio.CueLog.Count == r8bOutsideCuesBefore);

        // r15: source-r12 §2.2 — UpdatePlayerProfileForFinishingLevel runs in
        // CheckForGameEnd as soon as the board completes, before AwardScreen/NEXT LEVEL.
        // _Process calls this same helper when it observes Won; selftest drives
        // _runtime.Step directly, so invoke it explicitly here.
        var r15WonPersistOk = PersistLevelCompletion("selftest-won");
        var r15WonProfile = UserProfileStore.LoadOrCreate();
        Check("r15 Won persists Level 2 + SUNFLOWER + next=1-2 before any NEXT LEVEL click",
            r15WonPersistOk && _awardCompletionPersisted && !_awardNextLevelRequested &&
            _awardSavedLevel == 2 && _awardNextLevelId == "1-2" &&
            r15WonProfile.Level == 2 && r15WonProfile.Unlocks.Contains("SUNFLOWER"));

        var r8bClickCuesBefore = _audio.CueLog.Count;
        var r18LeaveStopBefore = _audio.StopMusicCount;
        // Exercise the real _GuiInput Won branch: MouseDown = tap only, MouseUp inside = activate.
        _GuiInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = AwardPrimaryRect.GetCenter() });
        var r8bPressActivated = _awardNextLevelRequested;
        _GuiInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = AwardPrimaryRect.GetCenter() });
        var r8bPersistedProfile = UserProfileStore.LoadOrCreate();
        var r8bRawProfile = File.Exists(selftestProfilePath) ? File.ReadAllText(selftestProfilePath) : string.Empty;
        var r8bClickCues = _audio.CueLog.Skip(r8bClickCuesBefore).ToList();
        Check("A NEXT LEVEL click routes the Won-persisted Level 2 + SUNFLOWER completion to nextLevel=1-2",
            !r8bPressActivated && _awardNextLevelRequested && _awardCompletionPersisted && !_awardSaveFailed &&
            _awardSavedLevel == 2 && _awardNextLevelId == "1-2" &&
            r8bPersistedProfile.Level == 2 && r8bPersistedProfile.Unlocks.Contains("SUNFLOWER") &&
            r8bRawProfile.Contains("SUNFLOWER") && r8bRawProfile.Contains("\"Level\"") &&
            r8bClickCues.Count(cue => cue == "sfx:tap.ogg") == 1);
        Check("r18 leaving AwardScreen stops its Zen Garden music (CurrentMusic cleared once)",
            _audio.StopMusicCount == r18LeaveStopBefore + 1 &&
            r18Director != null && r18Director.CurrentMusic == null && !r18Director.IsMusicPlaying);
        HandleAwardScreenClick(AwardPrimaryRect.GetCenter());
        var r8bRepeatProfile = UserProfileStore.LoadOrCreate();
        Check("A NEXT LEVEL is idempotent: repeated click does not duplicate unlock or restart save",
            r8bRepeatProfile.Level == 2 && r8bRepeatProfile.Unlocks.Count(unlock => unlock == "SUNFLOWER") == 1 &&
            _audio.CueLog.Skip(r8bClickCuesBefore).Count(cue => cue == "sfx:tap.ogg") == 1 &&
            _audio.StopMusicCount == r18LeaveStopBefore + 1);
        Check("A nextLevel 1-2 resolves to the implemented LevelScene route (1-1 Award never a dead button)",
            LevelSceneRoute.IsImplemented(_awardNextLevelId, _data) && !LevelSceneRoute.IsPendingMigration(_awardNextLevelId, _data) &&
            ResolveLevel(_awardNextLevelId).Id == "1-2" &&
            _runtime.Phase == LevelPhase.Won);
        Check("1-3..1-10 are implemented after 1-2; 1-11 stays pending migration",
            LevelSceneRoute.IsImplemented("1-3", _data) && !LevelSceneRoute.IsPendingMigration("1-3", _data) &&
            LevelSceneRoute.IsImplemented("1-4", _data) && !LevelSceneRoute.IsPendingMigration("1-4", _data) &&
            LevelSceneRoute.IsImplemented("1-5", _data) && LevelSceneRoute.IsImplemented("1-10", _data) &&
            LevelSceneRoute.IsPendingMigration("1-11", _data) && !LevelSceneRoute.IsImplemented("1-11", _data) &&
            ResolveLevel("1-3").Id == "1-3");

        // Keyboard activation (AwardScreen::KeyDown): fresh clean profile/runtime, Enter at Won.
        if (File.Exists(selftestProfilePath))
            File.Delete(selftestProfilePath);
        var r8bKeyCleanProfile = UserProfileStore.LoadOrCreate();
        RebuildActorsAndRuntime();
        _runtime.AutoDemo = false;
        _runtime.SeekTo(_runtime.BattleStartTick + 10);
        var r8bKeyStart = _runtime.StartLevelAwardForTest(400f, 240f) && _runtime.CollectLevelAward();
        var r8bKeyGuard = 0;
        while (_runtime.Phase == LevelPhase.Battle && r8bKeyGuard++ < 800)
            _runtime.Step();
        var r8bKeyReady = r8bKeyCleanProfile.Level == 1 && r8bKeyCleanProfile.Unlocks.Count == 0 &&
            r8bKeyStart && _runtime.Phase == LevelPhase.Won && !_awardNextLevelRequested;
        var r8bEnterKey = new InputEventKey { Keycode = Key.Enter, Pressed = true };
        _UnhandledKeyInput(r8bEnterKey);
        var r8bKeyProfile = UserProfileStore.LoadOrCreate();
        Check("A Enter on AwardScreen activates NEXT LEVEL (keyboard) and persists Level 2 + SUNFLOWER + next=1-2",
            r8bKeyReady && _awardNextLevelRequested && _awardCompletionPersisted && _awardSavedLevel == 2 &&
            _awardNextLevelId == "1-2" && r8bKeyProfile.Level == 2 &&
            r8bKeyProfile.Unlocks.Contains("SUNFLOWER"));

        // ---- r8 F: mower READY must skip an alive zombie with mHasHead==0; Running still mows it ----
        RebuildActorsAndRuntime();
        _runtime.AutoDemo = false;
        _runtime.SeekTo(_runtime.BattleStartTick + 10);
        var r8bMowerCombat = _bridge as IActorCombatBridge;
        Check("F mower: fresh battle row2 mower READY at x=-21", _runtime.Phase == LevelPhase.Battle &&
            _runtime.MowerPhaseFor(2) == MowerPhase.Idle && MathF.Abs(_runtime.MowerX(2) + 21f) < 0.01f);
        var r8bFHeadlessSpawned = _runtime.SpawnZombieAtForTest("Z_01", -10f, 2);
        var r8bFHeadless = r8bFHeadlessSpawned && r8bMowerCombat != null
            ? r8bMowerCombat.SnapshotActors().FirstOrDefault(s => s.IsZombie && s.IsAlive && s.Row == 2).Handle
            : 0;
        if (r8bFHeadless != 0 && r8bMowerCombat != null)
            r8bMowerCombat.ApplyDamageToActor(r8bFHeadless, 190, DamageKind.Normal);
        var r8bFSnapBefore = r8bMowerCombat?.SnapshotActors().FirstOrDefault(s => s.Handle == r8bFHeadless) ?? default;
        Check("F mower: ActorSnapshot.HeadDropped exposed (Z_01 at 80/270 is alive, head gone, overlapping READY mower)",
            r8bFHeadless != 0 && r8bFSnapBefore.IsAlive && r8bFSnapBefore.Health == 80 &&
            r8bFSnapBefore.HeadDropped && r8bFSnapBefore.X + 36f < _runtime.MowerX(2) + 50f);
        _runtime.Step();
        var r8bFSnapAfterSkip = r8bMowerCombat?.SnapshotActors().FirstOrDefault(s => s.Handle == r8bFHeadless) ?? default;
        Check("F mower: READY skips HeadDropped living zombie (mower stays Idle, zombie keeps walking, no HouseEntry)",
            _runtime.MowerPhaseFor(2) == MowerPhase.Idle && _runtime.MowerKills(2) == 0 &&
            r8bFSnapAfterSkip.IsAlive && r8bFSnapAfterSkip.X < r8bFSnapBefore.X && !_runtime.HouseEntryActive);
        var r8bFHeadedSpawned = _runtime.SpawnZombieAtForTest("Z_01", -10f, 2);
        _runtime.Step();
        var r8bFHeadlessAfterMow = r8bMowerCombat?.SnapshotActors().FirstOrDefault(s => s.Handle == r8bFHeadless) ?? default;
        Check("F mower: once Running, MowZombie still mows the headless zombie (state2 has no hasHead gate)",
            r8bFHeadedSpawned && _runtime.MowerPhaseFor(2) == MowerPhase.Running &&
            _runtime.MowerKills(2) == 2 && !r8bFHeadlessAfterMow.IsAlive &&
            _audio.CueLog.Skip(0).Any(cue => cue == "mower"));

        // ---- r8 G: PARTICLE_PLANTING (Planting.xml) on TryPlant at cell+(41,74) ----
        RebuildActorsAndRuntime();
        _runtime.AutoDemo = false;
        _runtime.SeekTo(_runtime.BattleStartTick + 10);
        var r8bPlantCuesBefore = _audio.CueLog.Count;
        var r8bPlantSunBefore = _runtime.Sun;
        var r8bPlantOk = _runtime.TryPlant(0, 2, 2);
        var r8bPlantParticles = _runtime.PlantingParticles;
        var r8bPlantItems0 = r8bPlantParticles.RenderItems.ToList();
        Check("G planting: TryPlant keeps plant_placed cue and spends 100 sun",
            r8bPlantOk && _runtime.Sun == r8bPlantSunBefore - 100 &&
            _audio.CueLog.Skip(r8bPlantCuesBefore).Contains("plant_placed"));
        Check("G planting: PARTICLE_PLANTING emits at GridToPixel(2,2)+(41,74)=(241,354), 8 particles/30 ticks",
            r8bPlantParticles.LastSpawnX == 241f && r8bPlantParticles.LastSpawnY == 354f &&
            r8bPlantParticles.LastSpawnRow == 2 && r8bPlantParticles.SpawnedEffects == 1 &&
            r8bPlantParticles.ActiveEffects == 1 && r8bPlantParticles.ActiveParticles == 8 &&
            r8bPlantParticles.TotalParticlesSpawned == 8 &&
            PlantingParticleSystem.SystemDurationTicks == 30 && PlantingParticleSystem.ParticleDurationTicks == 30 &&
            PlantingParticleSystem.ParticlesPerEffect == 8);
        Check("G planting: first draw is t=0 after constructor Update: 8 dirt cels from dirtsmall.png (40x40, row0, random cel)",
            r8bPlantItems0.Count == 8 &&
            r8bPlantItems0.All(s => s.Texture == "dirtsmall.png" && s.CelX >= 0 && s.CelX < 320 &&
                s.CelX % 40 == 0 && s.CelY == 0 && s.CelWidth == 40 && s.CelHeight == 40 &&
                s.Alpha == 1f && s.Scale >= 0.7f && s.Scale <= 0.9f &&
                MathF.Abs(s.X - 241f) < 6f && MathF.Abs(s.Y - 354f) < 6f));
        Check("G planting: particle draw layer installed (RENDER_LAYER_TOP analogue, dirtsmall texture)",
            _plantingParticleLayer != null && _plantingParticleLayer.GetParent() == _entityRoot &&
            _plantingParticleLayer.ZIndex == LevelLayerZ.TopParticleLocal && _plantingParticleLayer.Source != null &&
            _plantingParticleLayer.TextureResolver?.Invoke("dirtsmall.png") != null);

        _runtime.Step(); // effect age 1
        var r8bPlantItems1 = r8bPlantParticles.RenderItems.ToList();
        Check("G planting: one 100Hz tick advances positions once, random fixed cel and scale stay constant",
            r8bPlantParticles.ActiveEffects == 1 && r8bPlantItems1.Count == 8 &&
            (r8bPlantItems1[0].X != r8bPlantItems0[0].X || r8bPlantItems1[0].Y != r8bPlantItems0[0].Y) &&
            r8bPlantItems1[0].CelX == r8bPlantItems0[0].CelX &&
            r8bPlantItems1[0].Scale == r8bPlantItems0[0].Scale &&
            r8bPlantItems1[0].Alpha == 1f);
        for (var i = 0; i < 23; i++)
            _runtime.Step(); // age 24
        var r8bPlantItems24 = r8bPlantParticles.RenderItems.ToList();
        Check("G planting: system alpha stays 1 through systemAge 24 (t=24/29 < .85)",
            r8bPlantParticles.ActiveEffects == 1 && r8bPlantItems24.Count == 8 &&
            r8bPlantItems24.All(s => s.Alpha == 1f));
        _runtime.Step(); // age 25: fade begins linearly .85 -> 1
        var r8bPlantItems25 = r8bPlantParticles.RenderItems.ToList();
        var r8bPlantExpected25 = 1f - ((25f / 29f) - 0.85f) / 0.15f;
        Check("G planting: systemAlpha fades linearly after t=.85 (age25 alpha .91954)",
            r8bPlantParticles.ActiveEffects == 1 && r8bPlantItems25.Count == 8 &&
            r8bPlantItems25.All(s => MathF.Abs(s.Alpha - r8bPlantExpected25) < 1e-4f));
        for (var i = 0; i < 4; i++)
            _runtime.Step(); // ages 26..29
        Check("G planting: at systemAge 29 (t=1, alpha 0) no drawable items remain but system is still held until next tick",
            r8bPlantParticles.ActiveEffects == 1 && r8bPlantParticles.ActiveParticles == 8 &&
            r8bPlantParticles.RenderItems.Count == 0 && r8bPlantParticles.SpawnedEffects == 1);
        _runtime.Step(); // age 30: system retires
        Check("G planting: retired on the 30th update (0 effects / 0 particles / 0 render items)",
            r8bPlantParticles.SpawnedEffects == 1 && r8bPlantParticles.ActiveEffects == 0 &&
            r8bPlantParticles.ActiveParticles == 0 && r8bPlantParticles.RenderItems.Count == 0);

        RebuildActorsAndRuntime();
        _runtime.AutoDemo = false;
        _runtime.SeekTo(_runtime.BattleStartTick + 10);
        var r8bReplayPlanted = _runtime.TryPlant(0, 2, 2);
        var r8bPlantReplayItems = _runtime.PlantingParticles.RenderItems.ToList();
        Check("G planting: deterministic independent stream (fresh runtime same tick => identical 8 render items)",
            r8bReplayPlanted && r8bPlantReplayItems.Count == 8 && r8bPlantItems0.SequenceEqual(r8bPlantReplayItems));


        // ---- r9: REANIM_READYSETPLANT true per-frame reanim (fps12 / 22 frames) ----
        static bool r9Near(float a, float b, float eps = 0.01f) => MathF.Abs(a - b) <= eps;
        var r9ReadyDef = _definition.ReadySetPlant!;
        var r9ReadyEn = _assets.Texture(r9ReadyDef.BannerReady);
        var r9ReadyCn = _assets.Texture("locale/cn_shared/reanim/" + r9ReadyDef.BannerReady);
        var r9Pose0 = ReadyBannerPoseAt(r9ReadyDef, 0);
        var r9Rect0 = new Rect2(new Vector2(r9ReadyDef.X, r9ReadyDef.Y) + r9Pose0.Offset,
            new Vector2(300f, 133f) * r9Pose0.Scale);
        Check("r9 ready f0: StartReady at (252.8,260.3) 300x133 scale 1.00",
            r9Pose0.Visible && r9Pose0.BannerName == r9ReadyDef.BannerReady &&
            r9Near(r9Pose0.Offset.X, -147.2f) && r9Near(r9Pose0.Offset.Y, -63.7f) && r9Near(r9Pose0.Scale, 1f) &&
            r9Near(r9Rect0.Position.X, 252.8f) && r9Near(r9Rect0.Position.Y, 260.3f) &&
            r9Near(r9Rect0.Size.X, 300f) && r9Near(r9Rect0.Size.Y, 133f));
        // Local 1.0.0.1051 tick sampling: 100Hz, float32 mAnimTime += 12*0.01/22, GetFrameTime
        // pos = animTime*(22-1), with disappearing-frame truncation (source-r9 0x471BC0/0x472D90).
        var r9Pose40 = ReadyBannerPoseAt(r9ReadyDef, 40); // n=4, pos .4582, Ready frames 0->1
        Check("r9 ready tick4 (40ms): pos0.4582 -> (-148.5287,-64.4789) s1.00916",
            r9Pose40.Visible && r9Pose40.BannerName == r9ReadyDef.BannerReady &&
            r9Near(r9Pose40.Offset.X, -148.5287f) && r9Near(r9Pose40.Offset.Y, -64.4789f) &&
            r9Near(r9Pose40.Scale, 1.00916f, 0.0002f));
        var r9Pose250 = ReadyBannerPoseAt(r9ReadyDef, 250); // n=25, pos 2.8636 before2
        var r9Rect250 = new Rect2(new Vector2(r9ReadyDef.X, r9ReadyDef.Y) + r9Pose250.Offset,
            new Vector2(300f, 133f) * r9Pose250.Scale);
        Check("r9 ready tick25 (250ms): pos2.8636 -> (244.395,255.532) 317.18x140.62 s1.05727",
            r9Pose250.Visible && r9Pose250.BannerName == r9ReadyDef.BannerReady &&
            r9Near(r9Pose250.Scale, 1.05727f, 0.0002f) &&
            r9Near(r9Rect250.Position.X, 244.395f, 0.02f) && r9Near(r9Rect250.Position.Y, 255.532f, 0.02f) &&
            r9Near(r9Rect250.Size.X, 317.182f, 0.05f) && r9Near(r9Rect250.Size.Y, 140.617f, 0.05f));
        var r9Pose430 = ReadyBannerPoseAt(r9ReadyDef, 430); // n=43, pos 4.9255 last visible Ready tick
        var r9Pose440 = ReadyBannerPoseAt(r9ReadyDef, 440); // n=44, pos 5.040: before=5 ->6 blank
        var r9Pose500 = ReadyBannerPoseAt(r9ReadyDef, 500); // n=50, pos 5.727 still truncated
        var r9Pose520 = ReadyBannerPoseAt(r9ReadyDef, 520); // n=52, pos 5.956 still truncated
        Check("r9 ready tick43 (430ms, pos4.9255) is last visible; ticks44/50/52 (440/500/520ms) truncated hidden",
            r9Pose430.Visible && r9Pose430.BannerName == r9ReadyDef.BannerReady &&
            r9Near(r9Pose430.Offset.X, -161.6838f, 0.02f) && r9Near(r9Pose430.Scale, 1.09851f, 0.0002f) &&
            !r9Pose440.Visible && !r9Pose500.Visible && !r9Pose520.Visible);
        var r9Pose530 = ReadyBannerPoseAt(r9ReadyDef, 530); // n=53, pos 6.0709 Set f6 first visible
        Check("r9 set tick53 (530ms): pos6.0709 -> StartSet (-150.5127,-63.4135) s1.00142 (not at 500ms)",
            r9Pose530.Visible && r9Pose530.BannerName == r9ReadyDef.BannerSet &&
            r9Near(r9Pose530.Offset.X, -150.5127f, 0.02f) && r9Near(r9Pose530.Offset.Y, -63.4135f, 0.02f) &&
            r9Near(r9Pose530.Scale, 1.00142f, 0.0002f));
        var r9Pose750 = ReadyBannerPoseAt(r9ReadyDef, 750); // n=75, pos 8.5909 before8 frac.5909
        Check("r9 set tick75 (750ms): pos8.5909 -> (-158.0727,-67.6045) s1.05182",
            r9Pose750.Visible && r9Pose750.BannerName == r9ReadyDef.BannerSet &&
            r9Near(r9Pose750.Scale, 1.05182f, 0.0003f) &&
            r9Near(r9Pose750.Offset.X, -158.0727f, 0.02f) && r9Near(r9Pose750.Offset.Y, -67.6045f, 0.02f));
        var r9Pose960 = ReadyBannerPoseAt(r9ReadyDef, 960); // n=96, pos 10.9964 last visible Set tick
        var r9Pose970 = ReadyBannerPoseAt(r9ReadyDef, 970); // n=97, pos 11.1109 before11 ->12 blank
        var r9Pose1040 = ReadyBannerPoseAt(r9ReadyDef, 1040); // n=104, pos 11.9127 still truncated
        Check("r9 set tick96 (960ms, pos10.9964) last visible s1.09993; ticks97/104 (970/1040ms) truncated hidden",
            r9Pose960.Visible && r9Pose960.BannerName == r9ReadyDef.BannerSet &&
            r9Near(r9Pose960.Scale, 1.09993f, 0.0002f) &&
            r9Near(r9Pose960.Offset.X, -165.3887f, 0.02f) && !r9Pose970.Visible && !r9Pose1040.Visible);
        var r9Pose1050 = ReadyBannerPoseAt(r9ReadyDef, 1050); // n=105, pos12.0273 Plant f12 first visible
        var r9Pose1800 = ReadyBannerPoseAt(r9ReadyDef, 1800);
        Check("r9 plant tick105..180 (1050..1800ms): StartPlant f12..21 (207.1,232.6) 390x172.9 s1.30",
            r9Pose1050.Visible && r9Pose1050.BannerName == r9ReadyDef.BannerPlant &&
            r9Near(r9Pose1050.Offset.X, -192.9f) && r9Near(r9Pose1050.Offset.Y, -91.4f) &&
            r9Near(r9Pose1050.Scale, 1.30f) && r9Near(r9ReadyDef.X + r9Pose1050.Offset.X, 207.1f) &&
            r9Near(r9ReadyDef.Y + r9Pose1050.Offset.Y, 232.6f) &&
            r9Near(300f * r9Pose1050.Scale, 390f) && r9Near(133f * r9Pose1050.Scale, 172.9f) &&
            r9Pose1800.Visible && r9Pose1800.Scale == r9Pose1050.Scale &&
            r9Pose1800.Offset == r9Pose1050.Offset);
        Check("r9 ready: cutscene banner ends at DurationTicks 1830ms (1830ms and beyond not drawn)",
            !ReadyBannerPoseAt(r9ReadyDef, 1830).Visible && !ReadyBannerPoseAt(r9ReadyDef, 1840).Visible);
        Check("r9 ready: EN/CN 300x133 localized art both exist and are distinct",
            r9ReadyEn != null && r9ReadyCn != null &&
            r9ReadyEn.GetSize() == new Vector2(300, 133) && r9ReadyCn.GetSize() == new Vector2(300, 133) &&
            !ReferenceEquals(r9ReadyEn, r9ReadyCn));

        RebuildActorsAndRuntime();
        _runtime.AutoDemo = false;
        Check("r9 ready runtime: 1051 first-run 1-1 mReady=0 -> not active, BattleStart=LawnEnd=8550; replay keeps 1830 via rule",
            !_runtime.ReadySetPlantEnabled && !_runtime.ReadyBannerVisible &&
            _runtime.BattleStartTick == _runtime.ReadySetPlantStartTick && _runtime.BattleStartTick == 8550 &&
            _runtime.LawnEndTick == 8550 &&
            !LevelRuntime.IsReadySetPlantActive(r9ReadyDef, firstTimeAdventure: true) &&
            LevelRuntime.IsReadySetPlantActive(r9ReadyDef, firstTimeAdventure: false) &&
            LevelRuntime.IsReadySetPlantActive(r9ReadyDef, firstTimeAdventure: false) &&
            ReadyBannerPoseAt(r9ReadyDef, 250).Scale > ReadyBannerPoseAt(r9ReadyDef, 0).Scale &&
            ReadyBannerPoseAt(r9ReadyDef, 1050).BannerName == r9ReadyDef.BannerPlant);
        _runtime.DevSkipTutorial();
        _runtime.SeekTo(_runtime.ReadySetPlantStartTick);
        Check("r9 ready runtime: first-run battle begins at 8550 with BattleTick 1 and no ReadySetPlant phase",
            _runtime.Phase == LevelPhase.Battle && _runtime.TimelineTick == 8550 && _runtime.BattleTick == 1 &&
            _runtime.PhaseLog.Count(line => line.Contains(":ReadySetPlant:", StringComparison.Ordinal)) == 0);

        // ---- r9: FlagMeter continuous Board::mProgressMeterWidth + 25x25 head ----
        RebuildActorsAndRuntime();
        _runtime.AutoDemo = false;
        _runtime.DevSkipTutorial(); // system test: flag meter is tutorial-independent
        _runtime.SeekTo(_runtime.BattleStartTick + 10);
        Check("r9 flag meter: hidden at p=0 before first wave; 1-1 has no flags; 4 waves per flag",
            _runtime.ProgressMeterWidth == 0 && !IsFlagMeterVisible() &&
            !_runtime.ProgressMeterHasFlags && _runtime.ProgressMeterWavesPerFlag == _runtime.WaveCount &&
            _runtime.WaveCount == 4);
        var r9WaveGuard = 0;
        while (_runtime.WaveIndex == 0 && r9WaveGuard++ < 5000)
            _runtime.Step();
        var r9AfterSpawnWidth = _runtime.ProgressMeterWidth;
        Check("r9 flag meter: first wave spawns; meter starts near 0, not at the old 38/150 stair step",
            _runtime.WaveIndex == 1 && r9AfterSpawnWidth >= 0 && r9AfterSpawnWidth <= 2 &&
            r9AfterSpawnWidth != (int)MathF.Floor(150f * _runtime.WaveIndex / _runtime.WaveCount + 0.5f));
        var r9PrevWidth = r9AfterSpawnWidth;
        var r9DistinctWidths = new HashSet<int> { r9PrevWidth };
        var r9StepDeltaOk = true;
        var r9CadenceOk = true;
        var r9At20 = 0;
        var r9At5 = 0;
        var r9Over50 = false;
        var r9Monotonic = true;
        for (var i = 0; i < 900 && _runtime.WaveIndex == 1; i++)
        {
            _runtime.Step();
            var w = _runtime.ProgressMeterWidth;
            if (w < r9PrevWidth)
                r9Monotonic = false;
            if (w - r9PrevWidth > 1)
                r9StepDeltaOk = false;
            if (w > r9PrevWidth)
            {
                if (_runtime.BattleTick % 20 == 0)
                    r9At20++;
                else if (_runtime.BattleTick % 5 == 0)
                    r9At5++;
                else
                    r9CadenceOk = false;
            }
            if (w > 50)
                r9Over50 = true;
            r9DistinctWidths.Add(w);
            r9PrevWidth = w;
        }
        Check("r9 flag meter: continuous 0..50 during wave 1 (distinct>=10, +1 max, monotonic, %20/%5 cadence)",
            r9Monotonic && r9StepDeltaOk && r9CadenceOk && !r9Over50 &&
            r9DistinctWidths.Count >= 10 && r9At20 > 0 && r9PrevWidth > 4 && _runtime.WaveIndex == 1 &&
            r9PrevWidth < (int)MathF.Floor(150f * 1 / 4f + 0.5f));
        Check("r9 flag meter: visible once p>0 (HasProgressMeter), still continuous mid-wave",
            _runtime.ProgressMeterWidth == r9PrevWidth && r9PrevWidth > 0 && IsFlagMeterVisible() &&
            _runtime.ProgressMeterWidth != (int)MathF.Floor(150f * _runtime.WaveIndex / _runtime.WaveCount + 0.5f) - 0 &&
            _runtime.ProgressMeterWidth < 50);
        Check("r9 flag meter geometry: frame 158x27@ (600,575); fill p150 src(8,27,143,27) dst(608,575,143,27)",
            FlagMeterFrameSourceRect == new Rect2(0, 0, 158, 27) && FlagMeterFrameDstRect == new Rect2(600, 575, 158, 27) &&
            FlagMeterClipWidth(0) == 0 && FlagMeterClipWidth(75) == 72 && FlagMeterClipWidth(150) == 143 &&
            FlagMeterFillSourceRect(143) == new Rect2(8, 27, 143, 27) &&
            FlagMeterFillDstRect(143) == new Rect2(608, 575, 143, 27) &&
            FlagMeterPlaqueRect == new Rect2(638, 589, 86, 11));
        Check("r9 flag meter head: full 25x25 cel0 source(0,0,25,25); x=738-headAdvance, y=572; never scaled",
            _assets.Texture("FlagMeterParts.png")?.GetSize() == new Vector2(75, 25) &&
            FlagMeterHeadSourceRect == new Rect2(0, 0, 25, 25) &&
            FlagMeterHeadAdvance(0) == 0 && FlagMeterHeadAdvance(75) == 68 && FlagMeterHeadAdvance(150) == 135 &&
            FlagMeterHeadDstRect(0) == new Rect2(738, 572, 25, 25) &&
            FlagMeterHeadDstRect(135) == new Rect2(603, 572, 25, 25));

        // ---- r9: top-right MENU is the native stone button in both locales ----
        Check("r9 top-right MENU: stone button source rect (681,-10,117,46), 18 GreenInset/Bright fonts",
            TopRightMenuButtonRect == new Rect2(681, -10, 117, 46) &&
            _assets.Font("DwarvenTodcraft18GreenInset") != null &&
            _assets.Font("DwarvenTodcraft18BrightGreenInset") != null &&
            _assets.Texture("button_left.png")?.GetSize() == new Vector2(36, 46) &&
            _assets.Texture("button_middle.png")?.GetSize() == new Vector2(46, 46) &&
            _assets.Texture("button_right.png")?.GetSize() == new Vector2(35, 46) &&
            !string.IsNullOrWhiteSpace(_loc.Text("MENU_BUTTON", "Menu")));

        // ---- r9: house-entry freezes every field animation except the winner ----
        RebuildActorsAndRuntime();
        _runtime.AutoDemo = false;
        _runtime.SeekTo(_runtime.BattleStartTick + 10);
        var r9FreezePlant = _runtime.TryPlant(0, 4, 2);
        var r9PlantActor = _entityLayer.GetChildren().OfType<Actor>()
            .LastOrDefault(actor => GodotObject.IsInstanceValid(actor) && actor.State.IsPlant && actor.State.IsAlive);
        _runtime.SpawnSun(25, 400f, 200f);
        SyncSunViews();
        var r9FreezeSun = _sunViews.Values.FirstOrDefault();
        var r9FreezeLimb = new LimbParticleNode { Name = "R9FreezeLimbProbe" };
        _entityRoot.AddChild(r9FreezeLimb);
        r9FreezeLimb.AddToGroup("zombie_limb_particle");
        var r9FreezeSpawned = _runtime.SpawnHouseEntryZombieForTest(-99f, 2);
        var r9FreezeGuard = 0;
        while (!_runtime.HouseEntryActive && r9FreezeGuard++ < 30)
            _runtime.Step();
        UpdateHouseEntryZombie();
        var r9FreezeWinner = _houseEntryActor;
        var r9FieldActors = _entityLayer.GetChildren().OfType<Actor>()
            .Where(actor => GodotObject.IsInstanceValid(actor)).ToList();
        Check("r9 house entry freeze: non-winner Actors frozen, winner not frozen and still the bound walker",
            r9FreezePlant && r9FreezeSpawned && _runtime.HouseEntryActive && r9FreezeWinner != null &&
            r9PlantActor != null && r9FieldActors.Contains(r9PlantActor) &&
            r9FieldActors.Count >= 1 && r9FieldActors.All(actor => actor.AnimationsFrozen) &&
            !r9FreezeWinner.AnimationsFrozen && ReferenceEquals(r9FreezeWinner, _houseEntryActor) &&
            r9FreezeWinner.GetParent() == _houseEntryClip &&
            r9FreezeWinner.Sprite?.Body != null && !r9FreezeWinner.Sprite.Body.IsFrozen &&
            (r9FreezeWinner.Sprite?.Head == null || !r9FreezeWinner.Sprite.Head.IsFrozen) &&
            (r9FreezeWinner.Sprite?.Companion == null || !r9FreezeWinner.Sprite.Companion.IsFrozen));
        Check("r9 house entry freeze: plant reanim, sun reanim and limb particle auto clocks are frozen",
            r9FreezePlant && r9PlantActor?.Sprite?.Body != null && r9PlantActor.Sprite.Body.IsFrozen &&
            (r9PlantActor.Sprite?.Head == null || r9PlantActor.Sprite.Head.IsFrozen) &&
            (r9PlantActor.Sprite?.Companion == null || r9PlantActor.Sprite.Companion.IsFrozen) &&
            r9FreezeSun != null && r9FreezeSun.IsFrozen && r9FreezeLimb.IsFrozen && _houseAnimationsFrozen);
        r9FreezeLimb.QueueFree();

        // ---- r14: selected-seed drop/cancel feedback + deterministic mid-level resume ----
        RebuildActorsAndRuntime();
        _runtime.AutoDemo = false;
        _runtime.SeekTo(_runtime.BattleStartTick + 10);
        var r14CardPoint = CardArtRect(0).GetCenter();
        // 1-1 starts with 150 sun: enough for the 100-sun packet through the real
        // HandleBattleClick path.
        var r14SunReady = _runtime.Sun >= 100;
        HandleBattleClick(r14CardPoint);
        var r14PickOk = _runtime.SelectedCard == 0;
        var r14CueReclick = _audio.CueLog.Count;
        HandleBattleClick(r14CardPoint);
        var r14ReclickOk = _runtime.SelectedCard < 0 &&
            _audio.CueLog.Skip(r14CueReclick).Contains("drop") &&
            !_audio.CueLog.Skip(r14CueReclick).Contains("card");
        Check("r14 selected seed re-click cancels with FOLEY_DROP tap2.ogg (not seedlift)",
            r14SunReady && r14PickOk && r14ReclickOk);

        HandleBattleClick(r14CardPoint);
        var r14CueBlank = _audio.CueLog.Count;
        HandleBattleClick(new Vector2(760f, 180f));
        Check("r14 blank/non-grid click cancels selected seed with tap2.ogg",
            _runtime.SelectedCard < 0 && _audio.CueLog.Skip(r14CueBlank).Contains("drop"));

        HandleBattleClick(r14CardPoint);
        var r14CueEsc = _audio.CueLog.Count;
        _UnhandledKeyInput(new InputEventKey { Keycode = Key.Escape, Pressed = true });
        Check("r14 ESC cancels selected seed silently and does not open the menu",
            _runtime.SelectedCard < 0 && !_paused &&
            !_audio.CueLog.Skip(r14CueEsc).Contains("drop"));

        HandleBattleClick(r14CardPoint);
        var r15BareCues = _audio.CueLog.Count;
        var r14InvalidGrid = new Vector2(BoardX + CellWidth * 1.5f, BoardY + CellHeight * 1.5f);
        HandleBattleClick(r14InvalidGrid);
        var r15BareCanceled = _runtime.SelectedCard < 0 && _runtime.PlantsPlaced == 0 &&
            _audio.CueLog.Skip(r15BareCues).Contains("drop");
        Check("r15 no-sod in-grid click cancels selected seed with tap2.ogg (no plant)",
            r15BareCanceled);

        HandleBattleClick(r14CardPoint);
        var r14PlantPoint = new Vector2(BoardX + CellWidth * 4.5f, BoardY + CellHeight * 2.5f);
        var r15PlantCues = _audio.CueLog.Count;
        HandleBattleClick(r14PlantPoint);
        var r14Planted = _runtime.PlantsPlaced == 1 && _runtime.SelectedCard < 0;
        Check("r15 legal sod cell still plants the selected seed and does not drop/cancel it",
            r14Planted && _runtime.IsPlantableTerrain(4, 2) &&
            !_audio.CueLog.Skip(r15PlantCues).Contains("drop"));
        // Also exercise a real sky-sun click action in the saved replay stream.
        for (var i = 0; i < 1400 && _runtime.Phase == LevelPhase.Battle; i++)
        {
            var landed = _runtime.Suns.FirstOrDefault(sun => !sun.Collected && !sun.Falling && sun.Value > 0);
            if (landed.Value > 0)
            {
                HandleBattleClick(new Vector2(landed.X, landed.Y));
                break;
            }
            _runtime.Step();
        }
        for (var i = 0; i < 120 && _runtime.Phase == LevelPhase.Battle; i++)
            _runtime.Step();
        var r14CaptureOk = _runtime.TryCaptureMidlevelSnapshot(out var r14Snapshot, out var r14CaptureError);
        var r14Payload = r14CaptureOk ? LevelRuntime.SerializeMidlevelSnapshot(r14Snapshot) : string.Empty;
        var r14Parsed = LevelRuntime.TryParseMidlevelSnapshot(r14Payload, out var r14RoundTrip, out var r14ParseError);
        var r14BeforeActors = ((IActorCombatBridge)_bridge).SnapshotActors()
            .OrderBy(actor => actor.Handle)
            .Select(actor => $"{actor.ActorId}|{actor.IsZombie}|{actor.IsPlant}|{actor.X:F3}|{actor.Y:F3}|{actor.Row}|{actor.Health}|{actor.IsAlive}|{actor.HeadDropped}|{actor.MowerSquashStarted}")
            .ToList();
        var r14BeforeSuns = _runtime.Suns.Select(sun => $"{sun.X:F3}|{sun.Y:F3}|{sun.Value}|{sun.Collected}").ToList();
        var r14BeforeCards = _runtime.BattleCards.Select(card => $"{card.SeedId}|{card.CooldownTicks}|{card.Cost}").ToList();
        Check("r14 snapshot captures Battle tick/sun/plant/actions and JSON round-trips",
            r14CaptureOk && r14Parsed && r14Planted && r14RoundTrip!.TargetTick == _runtime.Tick &&
            r14RoundTrip.Sun == _runtime.Sun && r14RoundTrip.PlantsPlaced == 1 &&
            r14RoundTrip.Actions.Any(action => action.Kind == "sun") &&
            r14RoundTrip.Actions.Any(action => action.Kind == "select") &&
            r14RoundTrip.Actions.Any(action => action.Kind == "plant") &&
            r14RoundTrip.Actions.Any(action => action.Kind == "cancel") &&
            string.IsNullOrEmpty(r14CaptureError) && string.IsNullOrEmpty(r14ParseError));

        RebuildActorsAndRuntime();
        _runtime.AutoDemo = false;
        var r14ReplayError = string.Empty;
        var r14Replayed = false;
        if (r14Parsed)
            r14Replayed = _runtime.ReplayMidlevelSnapshot(r14RoundTrip!, out r14ReplayError);
        var r14AfterActors = ((IActorCombatBridge)_bridge).SnapshotActors()
            .OrderBy(actor => actor.Handle)
            .Select(actor => $"{actor.ActorId}|{actor.IsZombie}|{actor.IsPlant}|{actor.X:F3}|{actor.Y:F3}|{actor.Row}|{actor.Health}|{actor.IsAlive}|{actor.HeadDropped}|{actor.MowerSquashStarted}")
            .ToList();
        var r14AfterSuns = _runtime.Suns.Select(sun => $"{sun.X:F3}|{sun.Y:F3}|{sun.Value}|{sun.Collected}").ToList();
        var r14AfterCards = _runtime.BattleCards.Select(card => $"{card.SeedId}|{card.CooldownTicks}|{card.Cost}").ToList();
        Check("r14 deterministic replay restores tick/sun/cards/suns/actors exactly (audio silent)",
            r14Replayed && _runtime.Tick == r14RoundTrip!.TargetTick &&
            _runtime.BattleTick == r14RoundTrip.BattleTick && _runtime.TimelineTick == r14RoundTrip.TimelineTick &&
            _runtime.Phase == LevelPhase.Battle && _runtime.Sun == r14RoundTrip.Sun &&
            _runtime.PlantsPlaced == r14RoundTrip.PlantsPlaced && _runtime.WaveIndex == r14RoundTrip.WaveIndex &&
            _runtime.SelectedCard == r14RoundTrip.SelectedCard && r14AfterActors.SequenceEqual(r14BeforeActors) &&
            r14AfterSuns.SequenceEqual(r14BeforeSuns) && r14AfterCards.SequenceEqual(r14BeforeCards) &&
            !_runtime.IsReplayingResume && _runtime.ResumeActionCount == r14RoundTrip.Actions.Count &&
            string.IsNullOrEmpty(r14ReplayError));

        _runtime.TryCaptureMidlevelSnapshot(out var r14StoreSnapshot, out _);
        var r14StorePayload = LevelRuntime.SerializeMidlevelSnapshot(r14StoreSnapshot);
        var r14Profile = UserProfileStore.LoadOrCreate();
        UserProfileStore.SaveMidlevelResume(r14Profile, _definition.Id, r14StorePayload);
        var r14Stored = UserProfileStore.LoadMidlevelResume(r14Profile);
        Check("r14 UserProfileStore resume slot round-trips the LevelScene payload",
            r14Stored != null && r14Stored.LevelId == _definition.Id && r14Stored.Payload == r14StorePayload &&
            !string.IsNullOrWhiteSpace(r14Stored.SavedAtUtc));
        UserProfileStore.ClearMidlevelResume(r14Profile);
        Check("r14 UserProfileStore ClearMidlevelResume removes the slot",
            UserProfileStore.LoadMidlevelResume(r14Profile) == null);

        // ---- r15: only bare/non-plantable terrain drops the cursor. An occupied sod cell
        // is a failed planting attempt and must keep the selected seed. Fresh runtime so the
        // deterministic snapshot assertions above are unaffected by the test-only sun.
        RebuildActorsAndRuntime();
        _runtime.AutoDemo = false;
        _runtime.SeekTo(_runtime.BattleStartTick + 10);
        HandleBattleClick(r14CardPoint);
        HandleBattleClick(r14PlantPoint);
        var r15OccupiedPrep = _runtime.PlantsPlaced == 1 && _runtime.SelectedCard < 0;
        _runtime.SpawnSun(100, 400f, 200f);
        _runtime.CollectSunAt(new Vector2(400f, 200f));
        var r15RechargeGuard = 0;
        while ((_runtime.BattleCards[0].CooldownTicks > 0 || _runtime.Sun < _runtime.BattleCards[0].Cost) &&
               _runtime.Phase == LevelPhase.Battle && r15RechargeGuard++ < 900)
            _runtime.Step();
        HandleBattleClick(r14CardPoint);
        var r15OccupiedSelected = _runtime.SelectedCard == 0;
        var r15OccupiedCues = _audio.CueLog.Count;
        HandleBattleClick(r14PlantPoint);
        var r15OccupiedKept = r15OccupiedSelected && _runtime.SelectedCard == 0 &&
            _runtime.PlantsPlaced == 1 && !_audio.CueLog.Skip(r15OccupiedCues).Contains("drop");
        _runtime.CancelBattleSelection();
        Check("r15 occupied sod cell keeps the seed cursor (failed planting is not bare-terrain cancel)",
            r15OccupiedPrep && r15OccupiedKept && _runtime.SelectedCard < 0);

        // ---- r22-wavetiming: real 1-1 end-to-end regression. No flag wave exists here, so every
        // post-spawn segment (including after the final wave) must roll the normal threshold and
        // normal 2500..3099 countdown; the flag-predecessor 4500/threshold-0 branch must not fire.
        RebuildActorsAndRuntime();
        _runtime.AutoDemo = true;
        _runtime.SeekTo(_runtime.BattleStartTick + 10);
        var waveSpawns11 = new List<(int Index, int BattleTick, int Countdown, int CountdownStart, int Threshold, int Health, int Zombies)>();
        var trackedWave11 = _runtime.WaveIndex;
        var wave11Guard = 0;
        while (_runtime.Phase == LevelPhase.Battle && wave11Guard++ < 300000)
        {
            _runtime.Step();
            if (_runtime.WaveIndex == trackedWave11)
                continue;
            // r109: see the 1-2 note above - composition size from the pregenerated table because
            // staggered followers are released (live SpawnRequest) on later ticks.
            waveSpawns11.Add((trackedWave11, _runtime.BattleTick, _runtime.WaveCountdown,
                _runtime.WaveCountdownStart, _runtime.ZombieHealthToNextWave, _runtime.ZombieHealthWaveStart,
                _runtime.WaveZombiePlan[trackedWave11].Count));
            trackedWave11 = _runtime.WaveIndex;
        }
        GD.Print("LEVEL SELFTEST r22 1-1 wave timing " + string.Join(" ", waveSpawns11.Select(wave =>
            $"[w{wave.Index} z={wave.Zombies} tick={wave.BattleTick} health={wave.Health} " +
            $"threshold={wave.Threshold} countdown={wave.Countdown}/{wave.CountdownStart}]")));
        var wave11CountsOk = waveSpawns11.Count == 4 &&
            waveSpawns11.Select(wave => wave.Index).SequenceEqual(new[] { 0, 1, 2, 3 }) &&
            waveSpawns11.Select(wave => wave.Zombies).SequenceEqual(new[] { 1, 1, 1, 2 });
        var wave11NormalOk = waveSpawns11.Count == 4 && waveSpawns11.All(wave =>
            NormalNextWaveCounterOk(wave.Health, wave.Threshold, wave.Countdown, wave.CountdownStart));
        Check("r22-wavetiming 1-1 autoplay full battle: Phase=Won, 4 waves [1,1,1,2], all segments normal (no 4500/0)",
            _runtime.Phase == LevelPhase.Won && _runtime.WaveIndex == 4 && wave11CountsOk && wave11NormalOk);

        // ---- v1.0.26 main-menu silver/gold sunflower trophy (1051 GameSelector + LawnApp) ----
        var r126Records = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in ChallengeMenuCatalog.EntriesFor(ChallengeMenuCatalog.PageMinigames))
            r126Records[entry.LevelId] = 1;
        foreach (var entry in ChallengeMenuCatalog.EntriesFor(ChallengeMenuCatalog.PageSurvival))
            if (!entry.IsEndless) r126Records[entry.LevelId] = entry.Row == 0 ? 5 : 10;
        for (var i = 1; i <= 9; i++) r126Records["P-SP-" + i] = 1;
        // v1.0.28: I,Zombie 1..9 are the final 9 Puzzle cups (Endless never beaten). r126Records
        // models the pre-I,Zombie 39-cup profile; r126FullRecords is all 48.
        var r126FullRecords = new Dictionary<string, int>(r126Records, StringComparer.OrdinalIgnoreCase);
        for (var i = 1; i <= 9; i++) r126FullRecords["izombie-" + i] = 1;
        var r126Full = new UserProfile
        {
            AdventureFinished = true, AdventureClears = 3,
            ChallengeRecords = new Dictionary<string, int>(r126FullRecords, StringComparer.OrdinalIgnoreCase),
        };
        var r126Silver = new UserProfile
        {
            AdventureFinished = true, AdventureClears = 1,
            ChallengeRecords = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase),
        };
        var r126Gold = new UserProfile
        {
            AdventureFinished = true, AdventureClears = 3,
            ChallengeRecords = new Dictionary<string, int>(r126Records, StringComparer.OrdinalIgnoreCase),
        };
        var r126Missing = new UserProfile
        {
            AdventureFinished = true, AdventureClears = 2,
            ChallengeRecords = new Dictionary<string, int>(r126Records, StringComparer.OrdinalIgnoreCase),
        };
        r126Missing.ChallengeRecords.Remove("P-SP-9");
        var r126Unfinished = new UserProfile
        {
            AdventureFinished = false, AdventureClears = 0,
            ChallengeRecords = new Dictionary<string, int>(r126Records, StringComparer.OrdinalIgnoreCase),
        };
        Check("r126/v128 trophy: available=48 (20 mini + 10 survival + 18 Puzzle = 9 SP + 9 IZ); 1051 original 48",
            ChallengeMenuCatalog.TrophiesAvailable() == 48 && ChallengeMenuCatalog.TrophiesAvailable("minigames") == 20 &&
            ChallengeMenuCatalog.TrophiesAvailable("survival") == 10 && ChallengeMenuCatalog.TrophiesAvailable("puzzle") == 18 &&
            ChallengeMenuCatalog.OriginalGoldSunflowerTrophyTotal == 48 &&
            ChallengeMenuCatalog.TrophiesNeedForGoldSunflowerOriginal(r126Records) == 9 &&
            ChallengeMenuCatalog.TrophiesNeedForGoldSunflowerOriginal(r126FullRecords) == 0 &&
            ChallengeMenuCatalog.TrophiesAllPages(r126Records) == 39 &&
            ChallengeMenuCatalog.TrophiesAllPages(r126FullRecords) == 48);
        Check("r126 trophy: unfinished Adventure => no trophy even with every record",
            !MainMenuTrophyRules.HasTrophy(r126Unfinished) && !MainMenuTrophyRules.EarnedGoldTrophy(r126Unfinished) &&
            !ChallengeMenuCatalog.EarnedGoldTrophy(false, r126Records));
        Check("r126/v128 trophy: finished Adventure => silver at 0/38/39; gold only with all 48",
            MainMenuTrophyRules.HasTrophy(r126Silver) && !MainMenuTrophyRules.EarnedGoldTrophy(r126Silver) &&
            MainMenuTrophyRules.HasTrophy(r126Missing) && !MainMenuTrophyRules.EarnedGoldTrophy(r126Missing) &&
            ChallengeMenuCatalog.TrophiesAllPages(r126Missing.ChallengeRecords) == 38 &&
            MainMenuTrophyRules.HasTrophy(r126Gold) && !MainMenuTrophyRules.EarnedGoldTrophy(r126Gold) &&
            MainMenuTrophyRules.HasTrophy(r126Full) && MainMenuTrophyRules.EarnedGoldTrophy(r126Full) &&
            ChallengeMenuCatalog.EarnedGoldTrophy(true, r126FullRecords) &&
            !ChallengeMenuCatalog.EarnedGoldTrophy(true, r126Gold.ChallengeRecords) &&
            ChallengeMenuCatalog.TrophiesNeedForGoldSunflower(r126Records) == 9 &&
            ChallengeMenuCatalog.TrophiesNeedForGoldSunflower(r126Missing.ChallengeRecords) == 10 &&
            ChallengeMenuCatalog.TrophiesNeedForGoldSunflower(r126FullRecords) == 0);
        r126Gold.ChallengeRecords["survival-endless"] = 99;
        r126Gold.ChallengeRecords["P-SP-ENDLESS"] = 7;
        r126Gold.ChallengeRecords["TREE_OF_WISDOM"] = 1;
        r126Gold.ChallengeRecords["UNKNOWN_MODE"] = 1;
        r126Gold.ChallengeRecords["izombie-endless"] = 99;
        r126Gold.ChallengeRecords["izombie-1"] = 0;
        Check("r126/v128 trophy: gold uses only true HasBeatenChallenge records (endless/partial/unknown junk ignored)",
            ChallengeMenuCatalog.TrophiesAllPages(r126Gold.ChallengeRecords) == 39 &&
            !MainMenuTrophyRules.EarnedGoldTrophy(r126Gold));
        Check("r126 trophy: 1051 mFinishedAdventure normalized >=1 and LawnApp::Pluralize count==1 rule",
            MainMenuTrophyRules.AdventureClears(new UserProfile { AdventureFinished = true, AdventureClears = 0 }) == 1 &&
            MainMenuTrophyRules.AdventureClears(r126Gold) == 3 &&
            MainMenuTrophyRules.Pluralize(1, "You've finished \nadventure 1 time!", "You've finished \nadventure {COUNT} times!") == "You've finished \nadventure 1 time!" &&
            MainMenuTrophyRules.Pluralize(2, "You've finished \nadventure 1 time!", "You've finished \nadventure {COUNT} times!") == "You've finished \nadventure 2 times!" &&
            MainMenuTrophyRules.Pluralize(3, "你已经完成1次冒险咯!", "你已经完成{COUNT} 次冒险！") == "你已经完成3 次冒险！");

        RunMiniGameV128SelfTests();
        RunMiniGameV110SelfTests();
        RunSurvivalSelfTests();
        RunAshShakeSelfTests();
        RunAudioPauseSelfTests();
        RunCreditsEscSelfTests();
        RunExtraBalanceSelfTests();
        RunPacketSelfTests();
        RunPurpleSelfTests();
        RunInterpreterSelfTests();
        RunCombatV110SelfTests();
        RunImitaterV110SelfTests(); // v1.1.0 I01/I02/I04/I05
        RunImitaterLineV111SelfTests(); // v1.1.1 chooser alpha=0 RGB edge-bleed
        RunImitaterScrollV112SelfTests(); // v1.1.2 one packet presentation / Let's Rock HUD target
        RunWinterCardV113SelfTests(); // v1.1.3 1051 SeedPacketDrawSeed 13 packet_plants cels at <=1 / cache at >1
        RunCobV113SelfTests(); // v1.1.3 Cob clip single start / COBBIG rotation sign / reticle offset
        RunAnimationFreezeV113SelfTests(); // v1.1.3 V113 chooser/repick presentation freeze (1051 Plant/Zombie Update gate)
        RunPlantZombieTongueV113SelfTests(); // v1.1.3 plant-zombie tongue: 21 mVariant=false hits = 22 types
        RunFirstAidV113SelfTests(); // v1.1.3 FIRSTAID replacement rules + headless real runtime fixture
        RunSlotMachineV113SelfTests(); // v1.1.3 slot text: CN_V2 cn36 x0.5 (EN baseline 91/CN 90) + cn13, wide -O/+O anchors
        RunCattailPreviewV114SelfTests(); // v1.1.4 V114 Cattail preview: 0 target queries/shots outside Battle, resumes in Battle
        RunSaveModesV114SelfTests(); // v1.1.4 V114-save per-mode resume slots + legacy migration
        RunResumeActionsV114SelfTests(); // v1.1.4 V114-save Beghouled/Slot codec + Zombiquarium snapshot/replay
        RunFirstRunProfileV117SelfTests(); // v1.1.7 first-run read-only profile queries + naming-confirm creation
        RunRainV115SelfTests(); // v1.1.5 V115 shared DrawRain/UpdateRain: boardOffset, tiles, near -0.5, wide extras, reanim Z, gate/counter
        RunRainV116SelfTests(); // v1.1.6 V116 rain motion: far Y = curve(0,20,EC%20,-100,0); far/near left+down; 200ms alias
        RunSeedPacketFontV118SelfTests(); // v1.1.8 v118-fonts CN cn12 packet cost metrics + store cn13 anchors
        RunSeedPacketZombieV1110SelfTests(); // v1.1.10 v1110-cards zombie packet canonical 200x210 (no overflow guard at HD)
        RunAdventureReplayAwardV118SelfTests(); // v1.1.8 finished-adventure replay money bag for areas 1-4 + catalog reward rules
        RunIZombieBrainHealthV1110SelfTests(); // v1.1.10 v1110-brain: IZ brain health readout gate/text/style/anchor
        RunIzPlantsV1110SelfTests(); // v1.1.10 v1110-plants: IZ logic + rate-0 hold + brain chew timed events (real iz1/5/7 fixtures)
        RunGargSmashV1123SelfTests(); // v1.2.3 v1123-garg-smash-sfx: IZ Gargantuar brain smash low_groan/squish/thump/shake (real iz1 + non-IZ control fixtures)
        RunActorStateV1125SelfTests(); // v1.2.5 v1125-actor-state: actor/components/ReanimPlayer direct snapshot+restore + evolution
        RunV1125SceneResumeSelfTests(); // v1.2.5 v1125-scene-resume (r165)
        RunResumeStoreV125SelfTests(); // v1.2.5 v1125-runtime-state: independent level_resume.json + legacy migration
        RunFullStateV125SelfTests(); // v1.2.5 v1125-runtime-state: LevelRuntime full-state capture/restore + codec V1/V2
        RunPuzzleTransitionV126SelfTests(); // v1.2.6 v1126-puzzle-transitions (r165): IZ/SP endless stage clear sfx/corpses/top screen flash
        RunLeftPeaterActorV126SelfTests(); // v1.2.6 v1126-leftpeater-actor (r163): LEFTPEATER persistent mirror/bbox/muzzle + puzzle stage-clear bridge sweep
        RunLeftPeaterV126SelfTests(); // v1.2.6 v1126-leftpeater-packet (r95): LEFTPEATER packet mirror/clip/dark + preview transform
        RunMobileResumeV127SelfTests(); // v1.2.7 v1127-mobile-save (r165): paused/back notifications save; IZ/SP endless round-start autosave
        RunZombieCacheFrameV129SelfTests(); // v1.2.9 v1129-zombie-frame-api (r95): cached zombie frame API (200x210, incl. JACK_IN_THE_BOX)
        RunPlanternRevealV129SelfTests(); // v1.2.9 v1129-plantern-reveal (r165): 1051 cached-zombie-frame reveal geometry + sun REANIM_SUN
        RunArmorFoleyV130SelfTests(); // v1.3.0 v130-armor-sfx (r165): 1051 armor impact cue truth table (projectiles x helm/shield) + bowling helmet cue fix
        RunResumePresentationV131SelfTests(); // v1.3.1 v131-resume-generic (r165): resume presentation derived from generic state (no raw node props); tamper-save + all-definition invariants
        RunPriceDisplayV130SelfTests(); // v1.3.0 v130-price-display (r95): live current plant cost on packet faces, imitater, chooser + suffix, real-time data
        RunNumericDisplayV130SelfTests(); // v1.3.0 v130-numeric-display: progress labels + Almanac Cost/Recharge read the runtime constant/data (no display copies)
        GD.Print($"LEVEL SELFTEST done passes={_selftestPasses} failures={_selftestFailures}");
        try { if (File.Exists(selftestProfilePath)) File.Delete(selftestProfilePath); } catch { }
        System.Environment.SetEnvironmentVariable("PVZ_PROFILE_PATH", selftestProfileBefore);
        if (!string.IsNullOrEmpty(_selftestGuardProfilePath)) { try { File.Delete(_selftestGuardProfilePath); } catch { } }
        GetTree().Quit(_selftestFailures == 0 ? 0 : 1);
    }
}
