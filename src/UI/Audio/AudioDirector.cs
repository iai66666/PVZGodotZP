using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.UI.Audio;

/// <summary>One optional music stem, played in sync with the main music (levels).</summary>
public sealed class MusicLayerState
{
    public string Track { get; init; } = "";
    public string? Path { get; init; }
    public double LoopOffsetSeconds { get; init; }
    public float VolumeDb { get; init; }
    public bool Loop { get; init; } = true;
}

/// <summary>Scene-independent music request. LoopOffsetSeconds is applied to the stream, StartAtSeconds only on the first Play.</summary>
public sealed class MusicState
{
    public string Track { get; init; } = "";
    public string? Path { get; init; }
    public AudioStream? Stream { get; init; }
    public double LoopOffsetSeconds { get; init; }
    public double StartAtSeconds { get; init; }
    public float VolumeDb { get; init; } = -6f;
    public float FadeSeconds { get; init; } = 1f;
    public bool Loop { get; init; } = true;
    public bool RestartIfSame { get; init; }
    public IReadOnlyList<MusicLayerState> Layers { get; init; } = Array.Empty<MusicLayerState>();
}

/// <summary>
/// Global autoload audio owner: music with crossfade across scenes, persistent SFX,
/// UI clicks and level music layers/burst. Lives in the root so freeing a scene never
/// cuts a sound that is still playing.
/// </summary>
public partial class AudioDirector : Node
{
    public const string MusicBus = "Music";
    public const string SfxBus = "Sfx";
    private const float SilentDb = -80f;
    private const int SfxVoices = 16;
    private const int ClickVoices = 4;

    private static readonly string[] Roots =
    {
        // Level tracks first: "mainmusic" resolves to the 44.1 kHz battle_1_1 copy rather
        // than the 48 kHz startup_slice full mix. Startup-only tracks fall through.
        "res://assets_local/generated/battle_1_1",
        "res://assets_local/generated/battle_all",
        "res://assets_local/generated/startup_slice",
    };

    private static readonly string[] MusicTracks =
    {
        "menu", "title", "waterygraves", "chooseyourseeds", "chooseyourseeds_loop",
        "mainmusic", "nightmusic",
        // r40: original mainmusic.mo3 order segments rendered as loop-only OGGs.
        // loonboon = tune10 order 0xA6 (Wall-nut Bowling battle); conveyer = tune11
        // order 0xD4 (mainline conveyor tune); crazy_dave = tune7 order 0x98 (1-5 intro).
        "loonboon", "conveyer", "crazy_dave",
    };

    // Local PvzpFoley (0x515020 / 0x514fe0 / 0x514f70): every Foley type owns 8 instance
    // slots (FoleyTypeData stride 0xA4 = 8 * 0x14) and a non-looping Foley is suppressed
    // while ANY still-active slot of the same type has (mUpdateCount - startTime) < 10
    // in the 100 Hz update count (not wall-clock milliseconds). See FoleyRules.cs.

    private sealed class CueDef
    {
        public CueDef(string[] files, float volumeDb, float pitchJitter = 0f, float pitchSemitonesUp = 0f,
            bool foley = false, bool foleyPitchBeforeCore = false)
        {
            Files = files;
            VolumeDb = volumeDb;
            PitchJitter = pitchJitter;
            PitchSemitonesUp = pitchSemitonesUp;
            Foley = foley;
            FoleyPitchBeforeCore = foleyPitchBeforeCore;
        }
        public string[] Files { get; }
        public float VolumeDb { get; }
        public float PitchJitter { get; }
        /// <summary>Original PlayFoley: Rand(0..pitchRange) semitones upward; pitch ratio = 2^(steps/12).</summary>
        public float PitchSemitonesUp { get; }
        /// <summary>Original Foley pool semantics: 8 voices + 10-update same-type replay guard (0x514fe0).</summary>
        public bool Foley { get; }
        /// <summary>
        /// r44: PlayFoley wrapper 0x515240 / PlayZombieAppearSound inline path consumes
        /// RandFloat(pitchRange) in the caller BEFORE core 0x515020 guard/slot checks.
        /// PlayFoleyPitch(GROAN/BRAINS, pitch=0) passes an explicit pitch and never draws.
        /// </summary>
        public bool FoleyPitchBeforeCore { get; }
        public List<AudioStreamPlayer> FoleyVoices { get; } = new();
        /// <summary>Per-slot 100 Hz update count captured when that voice started (+0xC in local).</summary>
        public List<int> FoleyStartUpdates { get; } = new();
    }

    private sealed class Fade
    {
        public float From;
        public float To;
        public float Elapsed;
        public float Duration = 1f;
        public bool StopWhenDone;
    }

    /// <summary>
    /// Day-tune burst state machine (PvZ-Portable Music::UpdateMusicBurst, scheme 1).
    /// Melody always plays; hi-hats fade in over 400 ticks; drums are queued after
    /// 100 ticks and hard-switch on the next 32-row tracker mark; ON lasts at least
    /// 800 ticks; with fewer than 4 zombies hi-hats fade out over 800 ticks and the
    /// drums fade out 50 ticks after the next mark. The mark index mirrors the
    /// original "tracker order changed" check, so a burst started at any song
    /// position enters on the same beat as the original.
    /// </summary>
    private sealed class Burst
    {
        public const int StartTicks = 400;
        public const int DrumsQueueTicks = 100;
        public const int OnMinTicks = 800;
        public const int FinishTicks = 800;
        public const int DrumsFadeTicks = 50;
        public const int HugeTicks = 400;

        public int State; // 0 off, 1 starting, 2 on, 3 finishing
        public int Counter;
        public float DrumsVolume;
        public float HihatVolume;
        private int _drumsQueuedMark = -1;
        private int _drumsOffQueuedMark = -1;
        private int _drumsFadeTicks;
        private int _hugeTicks;

        public void Reset()
        {
            State = 0; Counter = 0; DrumsVolume = 0; HihatVolume = 0;
            _drumsQueuedMark = -1; _drumsOffQueuedMark = -1;
            _drumsFadeTicks = 0; _hugeTicks = 0;
        }

        public void TriggerHuge() => _hugeTicks = HugeTicks;

        public void Tick(int zombies, int ticks, int markIndex)
        {
            if (ticks <= 0) return;
            if (_hugeTicks > 0) _hugeTicks = Math.Max(0, _hugeTicks - ticks);
            var trigger = zombies >= 10 || _hugeTicks > 0;
            switch (State)
            {
                case 0:
                    if (trigger) Begin();
                    break;
                case 1:
                    Counter += ticks;
                    HihatVolume = Math.Min(1f, Counter / (float)StartTicks);
                    if (_drumsQueuedMark < 0 && Counter >= DrumsQueueTicks)
                        _drumsQueuedMark = markIndex;
                    if (_drumsQueuedMark >= 0 && markIndex != _drumsQueuedMark)
                        DrumsVolume = 1f;
                    if (Counter >= StartTicks)
                    {
                        State = 2; Counter = 0; HihatVolume = 1f; DrumsVolume = 1f;
                    }
                    break;
                case 2:
                    Counter += ticks;
                    HihatVolume = 1f; DrumsVolume = 1f;
                    if (Counter >= OnMinTicks && zombies < 4 && _hugeTicks == 0)
                    {
                        State = 3; Counter = 0;
                        _drumsOffQueuedMark = markIndex;
                        _drumsFadeTicks = 0;
                    }
                    break;
                case 3:
                    Counter += ticks;
                    HihatVolume = Math.Max(0f, 1f - Counter / (float)FinishTicks);
                    if (_drumsOffQueuedMark >= 0 && markIndex != _drumsOffQueuedMark)
                    {
                        _drumsOffQueuedMark = -1;
                        _drumsFadeTicks = DrumsFadeTicks;
                    }
                    if (_drumsFadeTicks > 0)
                    {
                        _drumsFadeTicks = Math.Max(0, _drumsFadeTicks - ticks);
                        DrumsVolume = _drumsFadeTicks / (float)DrumsFadeTicks;
                    }
                    // Fallback if the stream stopped changing marks: still end the
                    // burst and return the drums to silence instead of leaving them on.
                    if (Counter >= FinishTicks && _drumsFadeTicks == 0 && DrumsVolume > 0f)
                    {
                        _drumsOffQueuedMark = -1;
                        _drumsFadeTicks = DrumsFadeTicks;
                        DrumsVolume = 1f;
                    }
                    if (Counter >= FinishTicks && _drumsFadeTicks == 0)
                    {
                        State = 0; DrumsVolume = 0; HihatVolume = 0;
                    }
                    break;
            }
        }

        private void Begin()
        {
            State = 1; Counter = 0; HihatVolume = 0; DrumsVolume = 0;
            _drumsQueuedMark = -1; _drumsOffQueuedMark = -1; _drumsFadeTicks = 0;
        }
    }

    private static readonly Dictionary<string, CueDef> Cues = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ready"] = new(new[] { "readysetplant.ogg" }, -5f),
        ["plant_placed"] = new(new[] { "plant.ogg", "plant2.ogg" }, -6f, 0.02f),
        ["shoot"] = new(new[] { "throw.ogg", "throw2.ogg" }, -13f, 0.03f),
        ["hit"] = new(new[] { "splat.ogg", "splat2.ogg", "splat3.ogg" }, -15f, 0.08f),
        // r43/R42A2-02 zombie ambient Foley (local table 0x69fad0, 1.0.0.1051):
        //  0xB  FOLEY_GROAN      groan/groan2..groan6 (6), pitchRange 0, flags 0. Ordinary
        //                        zombies use UpdatePlaying PlayFoleyPitch(GROAN, 0) → no jitter.
        //  0xC  FOLEY_BRAINS     groan..groan6 + sukhbir4..6 (9), pitchRange 0. Played for the
        //                        20% tongue variant (mVariant) of non-Gargantuar zombies, selected
        //                        in UpdatePlaying before the ordinary GROAN pool.
        //  0x46 FOLEY_LOW_GROAN  lowgroan/lowgroan2 (2), pitchRange 2.0 (0..2 semitones up).
        //                        Only ZOMBIE_GARGANTUAR (type 0x17) via PlayFoley, not Redeye 0x20.
        //  0x10 ZAMBONI, 0x33 DOLPHIN_APPEARS, 0x3C BALLOONINFLATE: PlayZombieAppearSound on
        //  on-board Initialize (Zamboni 5.0 / Dolphin 0 / Balloon 10.0 pitchRange).
        // Volume (r44 / R43A-03, verified in local PlayFoleyPitch 0x515020 + portable
        // PvzpFoley.cpp:281-291): original Foley has NO per-type gain for flags=0 rows;
        // only the global SFX volume applies (no pan, USES_MUSIC_VOLUME not set). The
        // old -11/-9 dB project trims are removed: player VolumeDb=0, Sfx bus owns volume.
        //
        // r44 shared-RNG draw shapes (FoleyRules.cs; board RNG + 100 Hz update count are
        // supplied by LevelRuntime -> LevelAudioBridge.PlayCueWithBoardRandom):
        //  GROAN/BRAINS: PlayFoleyPitch(cue,0) → accepted core consumes Rand(6)/Rand(9).
        //  LOW_GROAN: PlayFoley wrapper → RandFloat(2.0) BEFORE core, then Rand(2).
        //  ZAMBONI/DOLPHIN/BALLOON via appear inline → RandFloat(5.0)/none/RandFloat(10.0)
        //  BEFORE core, then Rand(1). Pitch tokens are spent even if core drops the voice.
        ["zombie_groan"] = new(new[] { "groan.ogg", "groan2.ogg", "groan3.ogg", "groan4.ogg", "groan5.ogg", "groan6.ogg" },
            0f, 0f, 0f, foley: true),
        ["zombie_brains"] = new(new[] { "groan.ogg", "groan2.ogg", "groan3.ogg", "groan4.ogg", "groan5.ogg", "groan6.ogg",
            "sukhbir4.ogg", "sukhbir5.ogg", "sukhbir6.ogg" }, 0f, 0f, 0f, foley: true),
        ["zombie_low_groan"] = new(new[] { "lowgroan.ogg", "lowgroan2.ogg" }, 0f, 0f, 2f,
            foley: true, foleyPitchBeforeCore: true),
        ["zombie_appear_zamboni"] = new(new[] { "zamboni.ogg" }, 0f, 0f, 5f,
            foley: true, foleyPitchBeforeCore: true),
        ["zombie_appear_dolphin"] = new(new[] { "dolphin_appears.ogg" }, 0f, 0f, 0f,
            foley: true, foleyPitchBeforeCore: true),
        ["zombie_appear_balloon"] = new(new[] { "ballooninflate.ogg" }, 0f, 0f, 10f,
            foley: true, foleyPitchBeforeCore: true),
        ["zombie_died"] = new(new[] { "limbs_pop.ogg" }, -8f, 0.04f),
        // Zombie::UpdateDeath @0x5336b0 -> FOLEY_ZOMBIE_FALLING: the body-hits-ground
        // foley at normalized death time .77 (anim_death) / .71 (anim_death2).
        // Original foley entry 0x1c: zombie_falling_1/2 two variants, pitchRange 10.
        ["zombie_falling"] = new(new[] { "zombie_falling_1.ogg", "zombie_falling_2.ogg" }, -8f, 0.08f),
        // LawnMower::MowZombie @0x458540 plays FOLEY_SPLAT (id 1) BEFORE MowDown:
        // splat/splat2/splat3 three variants, pitchRange 10. Existing mower balance -4dB.
        // LevelRuntime.MowZombie must call this before ApplyDamageToActor(..., Mower).
        ["mower_splat"] = new(new[] { "splat.ogg", "splat2.ogg", "splat3.ogg" }, -4f, 0.08f),
        // r8b: Zombie::EatPlant health<=0 -> PlaySample(SOUND_GULP) (GOTY Zombie.cpp:7117).
        ["gulp"] = new(new[] { "gulp.ogg" }, -7f),
        ["sun_collected"] = new(new[] { "points.ogg" }, -9f, 0.03f),
        ["coin_collected"] = new(new[] { "coin.ogg" }, -9f, 0.03f),
        ["puff"] = new(new[] { "puff.ogg" }, -12f, 0.03f),
        // r40 Snow Pea: Plant::Fire 0x466e00 calls FOLEY_THROW(3) then
        // FOLEY_SNOW_PEA_SPARKLES(0x1b) for seed 5; both are 0..10 pitch jitter.
        // Screenshot/audio probe verifies the actual OGG files decode from startup_slice.
        ["snow_pea_sparkles"] = new(new[] { "snow_pea_sparkles.ogg" }, -11f, 0.10f),
        // Zombie::ApplyChill 0x530950: FOLEY_FROZEN(0x12), pitch range 0, only when the
        // old mChilledCounter == 0. 1000 ticks at 100 Hz; refresh uses max(remaining).
        ["frozen"] = new(new[] { "frozen.ogg" }, -6f),
        // r9: Zombie::AnimateChewSound 0x52B940 -> FOLEY_CHOMP(id 5); random chomp/chomp2,
        // source pitch range is 0 (no pitch jitter). Eating timed events are driven by the actor.
        ["chomp"] = new(new[] { "chomp.ogg", "chomp2.ogg" }, -7f),
        // r41 Chomper: local 1.0.0.1051 Plant::UpdateChomper 0x4613e5..0x461427 calls
        // PlayFoley(foley=0x3d=61) at the 70-tick bite commit. Local FoleyType 61 =
        // FOLEY_BIGCHOMP -> SOUND_BIGCHOMP = bigchomp.ogg (r6_en/en/sounds, 11680 B), NOT
        // FOLEY_CHOMP/chomp.ogg. PvZ-Portable PvzpFoley.cpp:94 pitchRange -2.0 (≈±2% here).
        // No swallow/gulp sound exists in UpdateChomper; gulp belongs to zombie-eats-plant.
        ["bigchomp"] = new(new[] { "bigchomp.ogg" }, -6f, 0.02f),
        // r41 Chomper heavy-target branch: local 0x4614d7 PlayFoley(foley=1) = FOLEY_SPLAT
        // (splat/splat2/splat3), followed by TakeDamage(40) for Gargantuar/Redeye/Boss.
        ["splat"] = new(new[] { "splat.ogg", "splat2.ogg", "splat3.ogg" }, -4f, 0.08f),
        // r24: EN 1.0.0.1051 Foley table (PvzpFoley.cpp:88-98): FOLEY_CHERRYBOMB -> cherrybomb.ogg
        // (pitchRange 0); FOLEY_REVERSE_EXPLOSION -> reverse_explosion.ogg (0); FOLEY_JUICY -> juicy.ogg
        // (pitchRange 2.0 -> +-2%, same scale as other cues); FOLEY_CHOMP_SOFT -> chompsoft.ogg
        // (pitchRange 4.0 -> +-4%). Played by FuseExplosionComponent (fuseCue/detonationCues) and by
        // WalkerComponent via the chewed plant's chewFeedback.soundCue (Wall-nut).
        ["cherrybomb"] = new(new[] { "cherrybomb.ogg" }, -3f),
        ["reverse_explosion"] = new(new[] { "reverse_explosion.ogg" }, -5f),
        ["juicy"] = new(new[] { "juicy.ogg" }, -8f, 0.02f),
        ["chomp_soft"] = new(new[] { "chompsoft.ogg" }, -7f, 0.04f),
        // r39: potato mine (source-13-14.md §6.3): rise plays FOLEY_DIRT_RISE (dirt_rise.ogg);
        // DoSpecial seed4 plays PlaySample(SOUND_POTATO_MINE) (potato_mine.ogg from the EN pack).
        ["dirt_rise"] = new(new[] { "dirt_rise.ogg" }, -6f),
        ["potato_mine"] = new(new[] { "potato_mine.ogg" }, -3f),
        // r39: Wall-nut Bowling foley (source-15-110.md §2.2): bowling.ogg (roll),
        // bowlingimpact.ogg (normal hit), bowlingimpact2.ogg (Explode-o-nut explosion),
        // plastichit.ogg (cone/football/digger helmet hit). Assets copied into startup_slice/sounds.
        ["bowling"] = new(new[] { "bowling.ogg" }, -7f),
        ["bowlingimpact"] = new(new[] { "bowlingimpact.ogg" }, -5f),
        ["bowlingimpact2"] = new(new[] { "bowlingimpact2.ogg" }, -4f),
        // r41-armor: local 1.0.0.1051 FOLEY_PLASTIC_HIT (0x3A) = SOUND_PLASTICHIT +
        // SOUND_PLASTICHIT2, pitchRange 5 (GOTY PvzpFoley.cpp:91; local call sites 0x46df93 /
        // 0x46d71b-family). Both OGGs are in startup_slice/sounds (EN main.pak verified).
        ["plastichit"] = new(new[] { "plastichit.ogg", "plastichit2.ogg" }, -5f, 0.05f),
        // r41-armor: local FOLEY_SHIELD_HIT (0x2E) = SOUND_SHIELDHIT + SOUND_SHIELDHIT2,
        // pitchRange 10 (GOTY PvzpFoley.cpp:79). Engine/armor hit sites: 0x46df2b pail helm
        // (also 0x530c50 door/ladder TakeShieldDamage; 0x5313a5 zamboni/boss body).
        ["shield_hit"] = new(new[] { "shieldhit.ogg", "shieldhit2.ogg" }, -5f, 0.10f),
        ["scream"] = new(new[] { "scream.ogg" }, -3f),
        ["newspaper_rip"] = new(new[] { "newspaper_rip.ogg" }, -7f),
        ["mower"] = new(new[] { "lawnmower.ogg" }, -4f),
        ["wave_started"] = new(new[] { "siren.ogg" }, -13f),
        ["huge_wave"] = new(new[] { "hugewave.ogg" }, -8f),
        ["win"] = new(new[] { "winmusic.ogg" }, -3f),
        ["lose"] = new(new[] { "losemusic.ogg" }, -4f),
        ["card"] = new(new[] { "seedlift.ogg" }, -8f),
        ["shovel"] = new(new[] { "shovel.ogg" }, -6f),
        // r40: FOLEY_USE_SHOVEL (PvzpFoley.cpp) uses SOUND_PLANT2 with zero pitch range.
        ["use_shovel"] = new(new[] { "plant2.ogg" }, -6f),
        ["pause"] = new(new[] { "pause.ogg" }, -7f),
        ["button"] = new(new[] { "buttonclick.ogg" }, -8f),
        ["finalfanfare"] = new(new[] { "finalfanfare.ogg" }, -3f),
    };

    public static AudioDirector? Instance { get; private set; }

    public MusicState? CurrentMusic => _state;
    public bool IsMusicPlaying => _music is { Playing: true };
    public bool IsMusicPaused => _musicPaused;
    public double MusicPositionSeconds => _music?.GetPlaybackPosition() ?? 0d;
    public int LoadedCueCount => Cues.Count;

    // r44 observability: the outcome of the most recent Foley request (diagnostics/probe).
    public string LastFoleyCue { get; private set; } = string.Empty;
    public string LastFoleyFile { get; private set; } = string.Empty;
    public bool LastFoleyPitchDrawn { get; private set; }
    public float LastFoleyPitchSemitones { get; private set; }
    public bool LastFoleyVariantDrawn { get; private set; }
    public int LastFoleyVariant { get; private set; } = -1;
    public bool LastFoleyStarted { get; private set; }
    public int LastFoleyUpdateCount { get; private set; }

    private AudioStreamPlayer _musicA = null!;
    private AudioStreamPlayer _musicB = null!;
    private AudioStreamPlayer? _music;
    private MusicState? _state;
    private readonly Dictionary<AudioStreamPlayer, Fade> _fades = new();
    private readonly Dictionary<string, AudioStreamPlayer> _layers = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<AudioStreamPlayer> _sfx = new();
    private readonly List<AudioStreamPlayer> _clicks = new();
    private readonly Dictionary<string, AudioStreamPlayer> _persistent = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, AudioStream> _streams = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _assetRoots = new();
    private readonly HashSet<string> _missingSfxWarned = new(StringComparer.OrdinalIgnoreCase);
    private static readonly bool AudioVerbose = OS.GetEnvironment("PVZ_AUDIO_DEBUG") == "1";
    private static readonly bool AllowFullMixFallback = OS.GetEnvironment("PVZ_ALLOW_FULLMIX_FALLBACK") == "1";
    private static readonly string[] DayLayerNames = { "melody", "drums", "hihats" };
    private static readonly string[] NightLayerNames = { "melody", "drums" };
    // 32-row marks of the original mainmusic day tune, measured from the MO3
    // (work/pvz_research/audio-music-layers/bgm_layers.json). The original
    // Music::UpdateMusicBurst switches the drums on a tracker order change; these
    // are those order changes mapped onto the rendered 44.1 kHz stems.
    private static readonly double[] DayMarkSeconds =
    {
        0, 2.083991, 4.167982, 6.251973, 8.341769, 10.42576, 12.509751, 14.593741,
        16.683537, 18.767528, 20.851519, 22.93551, 25.025306, 27.109297, 29.193288,
        31.277279, 33.367075, 35.451066, 37.535057, 39.619048, 41.708844, 43.792834,
        45.876825, 47.960816, 50.050612, 52.134603, 54.218594, 56.302585, 58.392381,
        60.476372, 62.560363, 64.644354, 66.73415, 68.818141, 70.902132, 72.986122,
        75.075918, 77.159909, 79.2439, 81.327891, 83.417687, 85.501678, 87.585669,
        89.66966, 91.759456, 93.843447, 95.927438, 98.011429, 100.101224, 102.185215,
        104.269206, 106.353197, 108.442993, 110.526984, 112.610975, 114.694966,
        116.784762, 118.868753, 120.952744, 123.036735, 125.126531, 127.210522,
        129.294512, 131.378503, 133.468299, 135.55229, 137.636281, 139.720272,
        141.810068, 143.894059, 145.97805, 148.062041, 150.151837, 152.235828,
        154.319819, 156.40381, 158.493605, 160.577596, 162.661587, 164.745578,
        166.835374, 168.919365, 171.003356, 173.087347, 175.177143, 177.261134,
        179.345125, 181.429116, 183.518912, 185.602902, 187.686893,
    };
    private readonly Burst _burst = new();
    // Non-Foley cue approximations keep the historical private Godot RNG (other cues stay
    // untouched by r44). Foley rows NEVER use this generator: they consume the shared
    // board Mt19937 through PlayCueWithBoardRandom.
    private readonly RandomNumberGenerator _rng = new();
    // Only for direct AudioDirector.PlayCue(...) Foley calls outside any level board (e.g.
    // standalone tools). The production LevelRuntime path binds its shared board RNG and
    // 100 Hz Tick through LevelAudioBridge, so this detached generator is never used there.
    private readonly Mt19937 _detachedFoleyRng = new(0x51EE5u);
    private int _detachedFoleyUpdateCount;
    private int _sfxCursor;
    private int _clickCursor;
    private AudioStream? _clickStream;
    private bool _uiClickWarned;
    // In-level pause (GetTree().Paused) freezes only the music streams. SFX
    // voices are intentionally left alone so the pause click and any menu
    // feedback keep playing. StreamPaused preserves the song clock, so
    // unpausing resumes at the exact position instead of restarting/muting.
    private bool _musicPaused;

    public override void _Ready()
    {
        Instance = this;
        Name = "AudioDirector";
        ProcessMode = ProcessModeEnum.Always;
        _rng.Seed = 0x51EE5;
        EnsureBuses();
        ApplyMenuVolumes();

        _musicA = MakePlayer("MusicA", MusicBus);
        _musicB = MakePlayer("MusicB", MusicBus);
        for (var i = 0; i < SfxVoices; i++) _sfx.Add(MakePlayer("SfxVoice" + i, SfxBus));
        for (var i = 0; i < ClickVoices; i++) _clicks.Add(MakePlayer("UiClick" + i, SfxBus));
        _clickStream = LoadSfxStream("buttonclick.ogg");

        var musicIndex = AudioServer.GetBusIndex(new StringName(MusicBus));
        var sfxIndex = AudioServer.GetBusIndex(new StringName(SfxBus));
        GD.Print($"[AUDIO] AudioDirector ready busMusic={musicIndex}({AudioServer.GetBusVolumeDb(musicIndex):F1}dB) " +
                 $"busSfx={sfxIndex}({AudioServer.GetBusVolumeDb(sfxIndex):F1}dB) click={_clickStream != null}");
    }

    public override void _Process(double delta)
    {
        SyncTreePause();
        if (_fades.Count == 0) return;
        List<AudioStreamPlayer>? done = null;
        foreach (var pair in _fades)
        {
            var player = pair.Key;
            var fade = pair.Value;
            if (!GodotObject.IsInstanceValid(player))
            {
                (done ??= new List<AudioStreamPlayer>()).Add(player);
                continue;
            }
            fade.Elapsed += (float)delta;
            var t = fade.Duration <= 0.0001f ? 1f : Mathf.Min(1f, fade.Elapsed / fade.Duration);
            var linear = Mathf.Lerp(fade.From, fade.To, t);
            player.VolumeDb = LinearToDb(linear);
            if (t >= 1f)
            {
                if (fade.StopWhenDone) player.Stop();
                (done ??= new List<AudioStreamPlayer>()).Add(player);
            }
        }
        if (done == null) return;
        foreach (var player in done) _fades.Remove(player);
    }

    // ---------------------------------------------------------------- music

    public void PlayMusic(MusicState state)
    {
        // Level tracks carry burst layers; route the generic entry (used by the
        // LevelAudioBridge) through the layered setup unless the caller supplied a stream.
        if (state.Stream == null && state.Path == null && state.Layers.Count == 0 &&
            (state.Track.Equals("mainmusic", StringComparison.OrdinalIgnoreCase) ||
             state.Track.Equals("nightmusic", StringComparison.OrdinalIgnoreCase)))
        {
            PlayLevelMusicTrack(state.Track, state.LoopOffsetSeconds, state.VolumeDb, state.FadeSeconds);
            return;
        }

        var stream = state.Stream ?? LoadMusicStream(state.Track, state.Path);
        if (stream == null)
        {
            GD.PushWarning($"[AUDIO] missing music: track={state.Track} path={state.Path} " +
                           $"roots={string.Join(" | ", _assetRoots)}");
            return;
        }
        ApplyLoop(stream, state);

        if (_state != null && !state.RestartIfSame && _music != null &&
            (_music.Playing || _music.StreamPaused) &&
            string.Equals(_state.Track, state.Track, StringComparison.OrdinalIgnoreCase) &&
            Math.Abs(_state.LoopOffsetSeconds - state.LoopOffsetSeconds) < 0.0001)
        {
            _state = state;
            FadeTo(_music, Mathf.DbToLinear(state.VolumeDb), state.FadeSeconds);
            return;
        }

        var next = ReferenceEquals(_music, _musicA) ? _musicB : _musicA;
        if (_fades.ContainsKey(next))
        {
            next.Stop();
            _fades.Remove(next);
        }
        if (_music != null && _music != next)
            FadeTo(_music, 0f, state.FadeSeconds, stopWhenDone: true);

        GD.Print($"[AUDIO] music start track={state.Track} loopOffset={state.LoopOffsetSeconds:F6} " +
                 $"startAt={state.StartAtSeconds:F2} vol={state.VolumeDb:F1}dB fade={state.FadeSeconds:F2}s " +
                 $"layers={state.Layers.Count}");
        _music = next;
        _music.Stream = stream;
        _music.VolumeDb = SilentDb;
        _music.Play((float)state.StartAtSeconds);
        _music.StreamPaused = _musicPaused;
        FadeTo(_music, Mathf.DbToLinear(state.VolumeDb), state.FadeSeconds);
        _state = state;
        StartLayers(state);
        _burst.Reset();
    }

    public void PlayMusic(string track, double loopOffsetSeconds = 0, float volumeDb = -6f,
                         float fadeSeconds = 1f, double startAtSeconds = 0)
    {
        PlayMusic(new MusicState
        {
            Track = track,
            LoopOffsetSeconds = loopOffsetSeconds,
            VolumeDb = volumeDb,
            FadeSeconds = fadeSeconds,
            StartAtSeconds = startAtSeconds,
        });
    }

    public void PlayMusicStream(AudioStream stream, string track, double loopOffsetSeconds,
                                float volumeDb, float fadeSeconds, double startAtSeconds = 0)
    {
        PlayMusic(new MusicState
        {
            Track = track,
            Stream = stream,
            LoopOffsetSeconds = loopOffsetSeconds,
            VolumeDb = volumeDb,
            FadeSeconds = fadeSeconds,
            StartAtSeconds = startAtSeconds,
        });
    }

    public void StopMusic(float fadeSeconds = 0.8f)
    {
        if (_music != null)
        {
            // One line so GUI/log runs can tell when the preview tune really ended
            // (position = how far the stream played before the fade).
            GD.Print($"[AUDIO] music stop track={_state?.Track ?? "-"} " +
                     $"pos={MusicPositionSeconds:F2}s fade={fadeSeconds:F2}s");
            FadeTo(_music, 0f, fadeSeconds, stopWhenDone: true);
            _music = null;
        }
        foreach (var layer in _layers.Values)
            FadeTo(layer, 0f, fadeSeconds, stopWhenDone: true);
        _layers.Clear();
        _state = null;
        _burst.Reset();
    }

    /// <summary>
    /// Freezes/resumes only the BGM and its layers via StreamPaused: the song
    /// clock and volume are preserved (no restart, no mute), and SFX voices are
    /// never touched. Idempotent; called by the tree-pause watcher below.
    /// </summary>
    public void PauseMusic(bool paused)
    {
        if (_musicPaused == paused) return;
        _musicPaused = paused;
        if (_music != null && GodotObject.IsInstanceValid(_music)) _music.StreamPaused = paused;
        foreach (var layer in _layers.Values)
            if (GodotObject.IsInstanceValid(layer)) layer.StreamPaused = paused;
        // Crossfade/stop tails still sound after _music/_layers move on; freeze
        // them too so the whole Music bus goes quiet on the pause frame.
        foreach (var fading in _fades.Keys)
            if (GodotObject.IsInstanceValid(fading)) fading.StreamPaused = paused;
        GD.Print($"[AUDIO] music {(paused ? "paused" : "resumed")} " +
                 $"track={_state?.Track ?? "-"} pos={MusicPositionSeconds:F2}s sfx=live");
    }

    /// <summary>
    /// Mirrors the scene-tree pause (in-level ESC menu / GAME PAUSED) onto the
    /// music streams only. The Director is ProcessMode.Always, so this runs
    /// while the tree is paused; SFX players never enter this path.
    /// </summary>
    private void SyncTreePause()
    {
        var paused = GetTree().Paused;
        if (_musicPaused != paused) PauseMusic(paused);
    }

    public void DuckMusic(float targetDb, float fadeSeconds = 0.25f)
    {
        if (_music != null) FadeTo(_music, Mathf.DbToLinear(targetDb), fadeSeconds);
    }

    public void SetLayerVolume(string track, float linear, float fadeSeconds = 0f)
    {
        if (!_layers.TryGetValue(track, out var player) || !GodotObject.IsInstanceValid(player)) return;
        if (fadeSeconds <= 0f)
        {
            _fades.Remove(player);
            player.VolumeDb = LinearToDb(linear);
            return;
        }
        FadeTo(player, linear, fadeSeconds);
    }

    public void TickMusicBurst(int zombiesOnScreen, int ticks, bool paused, bool hugeWave = false)
    {
        if (paused || ticks <= 0) return;
        // Music::UpdateMusicBurst only applies to the layered day/night tunes. Loonboon,
        // Conveyer, Crazy Dave and other single-stream tracks have no drums/hihat stems,
        // so never run the daytime burst state machine for them.
        if (_state == null || !_state.Track.EndsWith("_layers", StringComparison.OrdinalIgnoreCase))
            return;
        if (hugeWave) _burst.TriggerHuge();
        var position = _music is { Playing: true } ? _music.GetPlaybackPosition() : 0d;
        var markIndex = BurstMarkIndex(_state?.Track, position);
        var previous = _burst.State;
        var previousDrums = _burst.DrumsVolume;
        _burst.Tick(zombiesOnScreen, ticks, markIndex);
        if (AudioVerbose && (previous != _burst.State || previousDrums != _burst.DrumsVolume))
            GD.Print($"[AUDIO] burst {previous}->{_burst.State} z={zombiesOnScreen} " +
                     $"pos={position:F2} mark={markIndex} drums={_burst.DrumsVolume:F2} hihats={_burst.HihatVolume:F2}");
        SetLayerVolume("drums", _burst.DrumsVolume, 0f);
        SetLayerVolume("hihats", _burst.HihatVolume, 0f);
    }

    /// <summary>GodotObject.Call-friendly bridge for one-shot music requests (LevelAudioBridge).</summary>
    public void PlayMusicTrack(string track, double loopOffsetSeconds, double startAtSeconds,
                               float volumeDb, float fadeSeconds)
    {
        PlayMusic(new MusicState
        {
            Track = track,
            LoopOffsetSeconds = loopOffsetSeconds,
            StartAtSeconds = startAtSeconds,
            VolumeDb = volumeDb,
            FadeSeconds = fadeSeconds,
        });
    }

    /// <summary>
    /// GodotObject.Call-friendly level BGM entry: mainmusic/nightmusic expand to their
    /// melody (base) + drums/hihats layers found under any registered asset root. The
    /// burst layers always start silent. If the stems are not shipped we refuse the
    /// full-mix fallback: mainmusic.ogg already contains drums, which is exactly the
    /// "drums at 0:00" defect. Set PVZ_ALLOW_FULLMIX_FALLBACK=1 only for diagnostics.
    /// </summary>
    public void PlayLevelMusicTrack(string track, double loopOffsetSeconds, float volumeDb,
                                    float fadeSeconds, string? assetRoot = null, bool layered = true)
    {
        if (layered && IsLayeredLevelTrack(track))
        {
            var night = track.Contains("night", StringComparison.OrdinalIgnoreCase);
            var layerDir = FindLayerDirectory(night, assetRoot);
            var names = night ? NightLayerNames : DayLayerNames;
            var missing = new List<string>();
            AudioStream? baseStream = null;
            if (layerDir == null)
            {
                missing.Add("sounds/" + (night ? "bgm_layers_night" : "bgm_layers"));
            }
            else
            {
                var basePath = Path.Combine(layerDir, "melody.ogg");
                baseStream = File.Exists(basePath) ? LoadStream(basePath) : null;
                if (baseStream == null) missing.Add("melody.ogg");
                foreach (var name in names)
                    if (!File.Exists(Path.Combine(layerDir, name + ".ogg"))) missing.Add(name + ".ogg");
            }
            if (missing.Count > 0 || baseStream == null)
            {
                var roots = string.Join(" | ", LayerRoots(assetRoot));
                GD.PushError($"[AUDIO] layered level music missing: track={track} missing=[{string.Join(",", missing)}] " +
                             $"roots=[{roots}]; refusing full-mix fallback (full mix starts drums at 0:00)");
                if (AllowFullMixFallback)
                {
                    GD.PushWarning($"[AUDIO] PVZ_ALLOW_FULLMIX_FALLBACK=1: explicit full-mix fallback for {track}");
                    PlayLevelMusic(track, loopOffsetSeconds, volumeDb, fadeSeconds, assetRoot);
                }
                return;
            }

            var layers = new List<MusicLayerState>();
            foreach (var name in names)
            {
                if (name == "melody") continue;
                layers.Add(new MusicLayerState
                {
                    Track = name,
                    Path = Path.Combine(layerDir!, name + ".ogg"),
                    LoopOffsetSeconds = loopOffsetSeconds,
                    VolumeDb = SilentDb,
                });
            }
            PlayMusic(new MusicState
            {
                Track = track + "_layers",
                Stream = baseStream,
                LoopOffsetSeconds = loopOffsetSeconds,
                VolumeDb = volumeDb,
                FadeSeconds = fadeSeconds,
                RestartIfSame = true,
                Layers = layers,
            });
            foreach (var layer in layers) SetLayerVolume(layer.Track, 0f, 0f);
            GD.Print($"[AUDIO] level layers track={track} dir={layerDir} " +
                     $"stems={names.Length} drums=0 hihats={(night ? "none" : "0")}");
            return;
        }
        PlayLevelMusic(track, loopOffsetSeconds, volumeDb, fadeSeconds, assetRoot);
    }

    /// <summary>Plays the level BGM (base + optional layers) for a LevelScene. assetRoot is searched before the defaults.</summary>
    public void PlayLevelMusic(string track, double loopOffsetSeconds, float volumeDb = -6f,
                               float fadeSeconds = 1f, string? assetRoot = null,
                               IReadOnlyList<MusicLayerState>? layers = null)
    {
        var path = ResolveMusicPath(track, assetRoot);
        var stream = path == null ? null : LoadMusicStream(track, path);
        if (stream == null)
        {
            GD.PushWarning($"[AUDIO] missing level music: {track}");
            return;
        }
        PlayMusic(new MusicState
        {
            Track = track,
            Stream = stream,
            LoopOffsetSeconds = loopOffsetSeconds,
            VolumeDb = volumeDb,
            FadeSeconds = fadeSeconds,
            Layers = layers ?? Array.Empty<MusicLayerState>(),
        });
    }

    private void StartLayers(MusicState state)
    {
        foreach (var old in _layers.Values)
        {
            FadeTo(old, 0f, 0.25f, stopWhenDone: true);
        }
        _layers.Clear();
        if (state.Layers == null || state.Layers.Count == 0) return;
        foreach (var layer in state.Layers)
        {
            var stream = layer.Path != null ? LoadMusicStream(layer.Track, layer.Path) : LoadMusicStream(layer.Track, null);
            if (stream == null)
            {
                GD.PushError($"[AUDIO] missing layer: {layer.Track} path={layer.Path}");
                continue;
            }
            if (stream is AudioStreamOggVorbis ogg)
            {
                ogg.Loop = layer.Loop;
                ogg.LoopOffset = (float)layer.LoopOffsetSeconds;
            }
            var player = MakePlayer("Layer_" + layer.Track, MusicBus);
            player.Stream = stream;
            player.VolumeDb = layer.VolumeDb;
            player.Play((float)state.StartAtSeconds);
            player.StreamPaused = _musicPaused;
            _layers[layer.Track] = player;
            FadeTo(player, Mathf.DbToLinear(layer.VolumeDb), state.FadeSeconds);
            if (AudioVerbose)
                GD.Print($"[AUDIO] layer start track={layer.Track} path={layer.Path} " +
                         $"vol={layer.VolumeDb:F1}dB startAt={state.StartAtSeconds:F2} " +
                         $"loopOffset={layer.LoopOffsetSeconds:F6}");
        }
    }

    // ---------------------------------------------------------------- sfx

    public void PlaySfx(AudioStream? stream, float volumeDb = 0f, float pitch = 1f)
    {
        if (stream == null) return;
        var player = NextSfxVoice();
        player.Stream = stream;
        player.VolumeDb = volumeDb;
        player.PitchScale = pitch;
        player.Play();
    }

    public void PlaySfx(string id, float volumeDb = 0f, float pitch = 1f)
    {
        var stream = LoadSfxStream(id);
        if (AudioVerbose)
            GD.Print($"[AUDIO] sfx id={id} path={ResolveSfxPath(id)} stream={stream != null} " +
                     $"vol={volumeDb:F1}dB pitch={pitch:F2}");
        PlaySfx(stream, volumeDb, pitch);
    }

    /// <summary>
    /// GodotObject.Call-friendly alias. Godot binds one method per name and the
    /// AudioStream/string PlaySfx overloads are ambiguous through Call; the
    /// LevelAudioBridge must use this unique name so Ready/foley cues are audible.
    /// </summary>
    public void PlaySfxById(string id, float volumeDb = 0f, float pitch = 1f) =>
        PlaySfx(id, volumeDb, pitch);

    /// <summary>GodotObject.Call-friendly alias for the persistent slot (no overload ambiguity).</summary>
    public void PlaySfxPersistentById(string id, float volumeDb = 0f) =>
        PlaySfxPersistent(id, volumeDb);

    public void PlaySfxPersistent(string id, float volumeDb = 0f)
    {
        var stream = LoadSfxStream(id);
        if (AudioVerbose)
            GD.Print($"[AUDIO] persistent id={id} path={ResolveSfxPath(id)} stream={stream != null} vol={volumeDb:F1}dB");
        PlaySfxPersistent(stream, id, volumeDb);
    }

    public void PlaySfxPersistent(AudioStream? stream, string key, float volumeDb = 0f)
    {
        if (stream == null) return;
        if (!_persistent.TryGetValue(key, out var player) || !GodotObject.IsInstanceValid(player))
        {
            player = MakePlayer("Persistent_" + key, SfxBus);
            _persistent[key] = player;
        }
        player.Stream = stream;
        player.VolumeDb = volumeDb;
        player.PitchScale = 1f;
        player.Play();
    }

    public void PlayCue(string cue)
    {
        if (!Cues.TryGetValue(cue, out var def) || def.Files.Length == 0) return;
        if (def.Foley)
        {
            // Direct callers outside a board: isolated deterministic fallback with a
            // one-update-per-call detached clock. Board playback never comes here.
            PlayFoleyCue(cue, def, _detachedFoleyRng, _detachedFoleyUpdateCount++);
            return;
        }
        PlayNonFoleyCue(cue, def);
    }

    /// <summary>
    /// r44 / R43A-02b,c — production LevelRuntime path. Foley cue variant/pitch draws use
    /// the SAME shared board Mt19937 (<paramref name="boardRng"/>) as zombie spawn, groan
    /// chance (Rand(size)) and groan reset (Rand(1000)+500), and the replay guard uses the
    /// board's 100 Hz update count (<paramref name="updateCount"/>, LevelRuntime.Tick).
    /// Non-Foley cue approximations are deliberately untouched (still PlayCue / private RNG).
    /// </summary>
    public void PlayCueWithBoardRandom(string cue, Mt19937 boardRng, int updateCount)
    {
        ArgumentNullException.ThrowIfNull(boardRng);
        if (!Cues.TryGetValue(cue, out var def) || def.Files.Length == 0) return;
        if (!def.Foley)
        {
            PlayNonFoleyCue(cue, def);
            return;
        }
        PlayFoleyCue(cue, def, boardRng, updateCount);
    }

    private void PlayNonFoleyCue(string cue, CueDef def)
    {
        var file = def.Files[_rng.RandiRange(0, def.Files.Length - 1)];
        var stream = LoadSfxStream(file);
        if (stream == null) return;
        var pitch = def.PitchJitter > 0f ? 1f + _rng.RandfRange(-def.PitchJitter, def.PitchJitter) : 1f;
        if (AudioVerbose)
            GD.Print($"[AUDIO] cue={cue} file={file} stream={stream != null} vol={def.VolumeDb:F1}dB");
        if (cue is "huge_wave" or "win" or "lose" or "finalfanfare")
            PlaySfxPersistent(stream, cue, def.VolumeDb);
        else
            PlaySfx(stream, def.VolumeDb, pitch);
    }

    /// <summary>
    /// Original PvzpFoley::PlayFoley / PlayFoleyPitch (local 0x515240 / 0x515020 / 0x514fe0),
    /// implemented through the pure FoleyRules.Plan oracle:
    ///  1. caller-side pitch for PlayFoley wrapper rows (pitchRange != 0): RandFloat(range)
    ///     is consumed BEFORE core, even if the core then rejects the request;
    ///  2. core releases finished instances, then HasFoleyPlayedTooRecently scans all 8
    ///     slots of this Foley type: any active slot with (updateCount - startTime) &lt; 10
    ///     (signed 100 Hz update-count difference) suppresses this non-loop request;
    ///  3. pick the first free slot out of 8; all 8 live → drop without touching the RNG;
    ///  4. one shared Rand(candidate count) = Rand(6/9/2/1) at 0x515188 selects the file;
    ///     DONT_REPEAT is 0 for all six zombie rows so every listed file is a candidate;
    ///  5. pitch ratio = powf(1.0594630943592953, semitones) (SDLSoundInstance.AdjustPitch);
    ///     PlayFoleyPitch(GROAN/BRAINS, pitch=0) passes zero → no pitch shift/draw.
    /// Volume: original Foley has no per-type gain; the six rows are 0 dB on the global Sfx
    /// bus and the original -11/-9 dB project trims are gone.
    /// </summary>
    private void PlayFoleyCue(string cue, CueDef def, Mt19937 rng, int updateCount)
    {
        var voices = def.FoleyVoices;
        var starts = def.FoleyStartUpdates;
        var slotCount = Math.Min(voices.Count, FoleyRules.VoiceLimit);
        var states = new List<FoleyVoiceState>(slotCount);
        for (var i = 0; i < slotCount; i++)
        {
            var candidate = voices[i];
            var active = GodotObject.IsInstanceValid(candidate) && candidate.Playing;
            states.Add(new FoleyVoiceState(active, i < starts.Count ? starts[i] : 0));
        }

        var attempt = FoleyRules.Plan(rng, updateCount, states, def.Files.Length, def.PitchSemitonesUp,
            def.FoleyPitchBeforeCore);
        LastFoleyCue = cue;
        LastFoleyUpdateCount = updateCount;
        LastFoleyPitchDrawn = attempt.PitchDrawn;
        LastFoleyPitchSemitones = attempt.PitchDrawn ? attempt.PitchSemitones : 0f;
        LastFoleyVariantDrawn = attempt.VariantDrawn;
        LastFoleyVariant = attempt.VariantIndex;
        LastFoleyFile = string.Empty;
        LastFoleyStarted = false;
        if (!attempt.Accepted)
            return;

        var slot = attempt.SlotIndex;
        AudioStreamPlayer? voice = null;
        if (slot < voices.Count && GodotObject.IsInstanceValid(voices[slot]))
            voice = voices[slot];
        if (voice is null)
        {
            voice = MakePlayer($"Foley_{cue}_{slot}", SfxBus);
            if (slot < voices.Count) voices[slot] = voice;
            else voices.Add(voice);
        }
        while (starts.Count <= slot)
            starts.Add(int.MinValue);

        var file = def.Files[attempt.VariantIndex];
        LastFoleyFile = file;
        var stream = LoadSfxStream(file);
        if (stream is null)
            return; // original consumed Rand(N) before GetSoundInstance returned null

        var pitch = attempt.PitchDrawn ? FoleyRules.PitchScale(attempt.PitchSemitones) : 1f;
        if (AudioVerbose)
            GD.Print($"[AUDIO] foley cue={cue} variant={attempt.VariantIndex} file={file} pitch={pitch:F3} vol={def.VolumeDb:F1}dB update={updateCount}");
        voice.Stream = stream;
        voice.VolumeDb = def.VolumeDb;
        voice.PitchScale = pitch;
        voice.Play();
        starts[slot] = updateCount;
        LastFoleyStarted = true;
    }

    public void PlayUiClick()
    {
        // The real asset root is registered after autoload _Ready (MenuAssets/LevelAssets);
        // retry lazily so the first click after a scene switch is audible.
        _clickStream ??= LoadSfxStream("buttonclick.ogg");
        if (_clickStream == null)
        {
            if (!_uiClickWarned)
            {
                _uiClickWarned = true;
                GD.PushWarning("[AUDIO] buttonclick.ogg not found; UI clicks silent");
            }
            return;
        }
        var player = _clicks[_clickCursor];
        _clickCursor = (_clickCursor + 1) % _clicks.Count;
        player.Stream = _clickStream;
        player.VolumeDb = 0f;
        player.PitchScale = 1f;
        player.Play();
        GD.Print("[AUDIO] ui click");
    }

    public void StopSfx(string key)
    {
        if (_persistent.TryGetValue(key, out var player) && GodotObject.IsInstanceValid(player))
            player.Stop();
    }

    public void StopAllSfx(float fadeSeconds = 0)
    {
        foreach (var player in _sfx) player.Stop();
        foreach (var player in _clicks) player.Stop();
        foreach (var player in _persistent.Values) player.Stop();
    }

    // ---------------------------------------------------------------- volumes/buses

    public static void EnsureBuses()
    {
        EnsureBus(MusicBus);
        EnsureBus(SfxBus);
    }

    private static void EnsureBus(string bus)
    {
        if (AudioServer.GetBusIndex(new StringName(bus)) >= 0) return;
        AudioServer.AddBus();
        AudioServer.SetBusName(AudioServer.BusCount - 1, new StringName(bus));
    }

    public void ApplyMenuVolumes()
    {
        try
        {
            MenuSettings.EnsureLoaded();
            ApplyBusVolumes(MenuSettings.MusicVolume, MenuSettings.SfxVolume);
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[AUDIO] menu volume read failed: {ex.Message}");
        }
    }

    public void ApplyBusVolumes(float musicLinear, float sfxLinear)
    {
        SetBusVolume(MusicBus, musicLinear);
        SetBusVolume(SfxBus, sfxLinear);
    }

    public static void SetBusVolume(string bus, float linear)
    {
        var index = AudioServer.GetBusIndex(new StringName(bus));
        if (index < 0) return;
        var silence = linear <= 0.0001f;
        AudioServer.SetBusMute(index, silence);
        AudioServer.SetBusVolumeDb(index, silence ? SilentDb : 20f * MathF.Log10(linear));
    }

    // ---------------------------------------------------------------- helpers

    private AudioStreamPlayer MakePlayer(string name, string bus)
    {
        var player = new AudioStreamPlayer
        {
            Name = name,
            Bus = new StringName(bus),
            ProcessMode = ProcessModeEnum.Always,
        };
        AddChild(player);
        return player;
    }

    private AudioStreamPlayer NextSfxVoice()
    {
        foreach (var player in _sfx)
            if (!player.Playing) return player;
        var fallback = _sfx[_sfxCursor];
        _sfxCursor = (_sfxCursor + 1) % _sfx.Count;
        return fallback;
    }

    private void FadeTo(AudioStreamPlayer player, float toLinear, float seconds, bool stopWhenDone = false)
    {
        if (!GodotObject.IsInstanceValid(player)) return;
        if (seconds <= 0.0001f)
        {
            _fades.Remove(player);
            player.VolumeDb = LinearToDb(toLinear);
            if (stopWhenDone) player.Stop();
            return;
        }
        var from = player.VolumeDb <= SilentDb + 0.01f ? 0f : Mathf.DbToLinear(player.VolumeDb);
        _fades[player] = new Fade
        {
            From = from,
            To = Mathf.Max(0f, toLinear),
            Duration = seconds,
            StopWhenDone = stopWhenDone,
        };
        player.VolumeDb = LinearToDb(from);
    }

    private static float LinearToDb(float linear) =>
        linear <= 0.0001f ? SilentDb : Mathf.LinearToDb(linear);

    private static void ApplyLoop(AudioStream stream, MusicState state)
    {
        if (stream is not AudioStreamOggVorbis ogg) return;
        ogg.Loop = state.Loop;
        ogg.LoopOffset = (float)state.LoopOffsetSeconds;
    }

    private static string ToAbsolute(string path)
    {
        if (path.StartsWith("res://", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("user://", StringComparison.OrdinalIgnoreCase))
            return ProjectSettings.GlobalizePath(path);
        if (Path.IsPathRooted(path)) return Path.GetFullPath(path);
        return Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), path));
    }

    /// <summary>
    /// Registers the runtime asset root used by MenuAssets/StartupAssets/LevelAssets.
    /// The exported r12 build keeps every sound under a single startup_slice root, so
    /// hard-coded res://assets_local paths miss it entirely. Also adds existing sibling
    /// roots (battle_1_1 / battle_all) for the editor layout.
    /// </summary>
    public void RegisterAssetRoot(string? root)
    {
        if (string.IsNullOrWhiteSpace(root)) return;
        var full = ToAbsolute(root!);
        if (!Directory.Exists(full))
        {
            GD.PushWarning($"[AUDIO] asset root missing: {full}");
            return;
        }
        var changed = AddRoot(full);
        var parent = Path.GetDirectoryName(full);
        if (parent != null)
        {
            foreach (var sibling in new[] { "battle_1_1", "battle_all", "startup_slice" })
            {
                var path = Path.Combine(parent, sibling);
                if (Directory.Exists(path)) changed |= AddRoot(path);
            }
        }
        if (changed)
            GD.Print($"[AUDIO] asset roots: {string.Join(" | ", _assetRoots)}");
    }

    private bool AddRoot(string root)
    {
        if (_assetRoots.Contains(root, StringComparer.OrdinalIgnoreCase)) return false;
        _assetRoots.Add(root);
        return true;
    }

    private static bool IsLayeredLevelTrack(string track) =>
        track.Equals("mainmusic", StringComparison.OrdinalIgnoreCase) ||
        track.Equals("nightmusic", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Finds sounds/bgm_layers (day) or sounds/bgm_layers_night (night) under any
    /// registered root, not just a root literally named battle_all. Release builds
    /// keep everything in startup_slice, so the old suffix check silently fell back
    /// to the full mainmusic mix (which has drums from 0:00).
    /// </summary>
    private string? FindLayerDirectory(bool night, string? preferredRoot)
    {
        var sub = night ? "bgm_layers_night" : "bgm_layers";
        foreach (var root in LayerRoots(preferredRoot))
        {
            var dir = Path.Combine(root, "sounds", sub);
            if (Directory.Exists(dir) && File.Exists(Path.Combine(dir, "melody.ogg"))) return dir;
        }
        return null;
    }

    private List<string> LayerRoots(string? preferredRoot)
    {
        var roots = new List<string>();
        AddCandidate(roots, preferredRoot);
        foreach (var root in RootList()) AddCandidate(roots, root);
        roots.Sort((a, b) => LayerRootRank(a).CompareTo(LayerRootRank(b)));
        return roots;
    }

    private static int LayerRootRank(string root)
    {
        if (root.EndsWith("battle_all", StringComparison.OrdinalIgnoreCase)) return 0;
        if (root.EndsWith("startup_slice", StringComparison.OrdinalIgnoreCase)) return 1;
        if (root.EndsWith("battle_1_1", StringComparison.OrdinalIgnoreCase)) return 2;
        return 3;
    }

    private static int BurstMarkIndex(string? track, double position)
    {
        if (track != null && track.StartsWith("mainmusic", StringComparison.OrdinalIgnoreCase))
        {
            // Some Godot builds keep counting past the stream end instead of
            // reporting the looped position; map back onto the 50.05..189.775 loop.
            if (position > 189.775261d)
                position = 50.050635d + (position - 50.050635d) % 139.724626d;
            return DayMarkIndex(position);
        }
        return (int)Math.Floor(Math.Max(0d, position) / 2.084d);
    }

    private static int DayMarkIndex(double seconds)
    {
        if (seconds <= DayMarkSeconds[0]) return 0;
        var low = 0;
        var high = DayMarkSeconds.Length - 1;
        while (low < high)
        {
            var mid = (low + high + 1) / 2;
            if (DayMarkSeconds[mid] <= seconds) low = mid;
            else high = mid - 1;
        }
        return low;
    }

    public string? ResolveMusicPath(string track, string? preferredRoot = null)
    {
        if (!string.IsNullOrWhiteSpace(preferredRoot))
        {
            var found = TryMusicUnder(ToAbsolute(preferredRoot!), track);
            if (found != null) return found;
        }
        var roots = RootList();
        if (track.StartsWith("mainmusic", StringComparison.OrdinalIgnoreCase))
            roots.Sort((a, b) => RootRank(a).CompareTo(RootRank(b)));
        foreach (var root in roots)
        {
            var found = TryMusicUnder(root, track);
            if (found != null) return found;
        }
        return null;
    }

    private static string? TryMusicUnder(string root, string track)
    {
        foreach (var sub in new[] { "bgm", "bgm_layers", "bgm_layers_night" })
        {
            var path = Path.Combine(root, "sounds", sub, track + ".ogg");
            if (File.Exists(path)) return path;
        }
        return null;
    }

    private static void AddCandidate(List<string> roots, string? root)
    {
        if (string.IsNullOrWhiteSpace(root)) return;
        var abs = ToAbsolute(root!);
        if (!roots.Contains(abs, StringComparer.OrdinalIgnoreCase)) roots.Add(abs);
    }

    private static int RootRank(string root)
    {
        if (root.EndsWith("battle_1_1", StringComparison.OrdinalIgnoreCase)) return 0;
        if (root.EndsWith("battle_all", StringComparison.OrdinalIgnoreCase)) return 1;
        if (root.EndsWith("startup_slice", StringComparison.OrdinalIgnoreCase)) return 2;
        return 3;
    }

    private List<string> RootList()
    {
        var roots = new List<string>();
        foreach (var root in _assetRoots) AddCandidate(roots, root);
        // A registered runtime root is authoritative (export builds keep all sounds in
        // startup_slice and do not ship res://assets_local defaults).
        if (roots.Count == 0)
            foreach (var root in Roots) AddCandidate(roots, root);
        return roots;
    }

    public string? ResolveSfxPath(string id)
    {
        var file = id.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase) ? id : id + ".ogg";
        var roots = RootList();
        foreach (var root in roots)
        {
            foreach (var sub in new[] { "sounds", Path.Combine("sounds", "menu"), Path.Combine("sounds", "bgm") })
            {
                var path = Path.Combine(root, sub, file);
                if (File.Exists(path)) return path;
            }
        }
        return null;
    }

    private AudioStream? LoadMusicStream(string track, string? path)
    {
        var full = path;
        if (string.IsNullOrWhiteSpace(full))
            full = ResolveMusicPath(track);
        if (string.IsNullOrWhiteSpace(full)) return null;
        var stream = LoadStream(full);
        if (stream != null)
            GD.Print($"[AUDIO] music file track={track} path={full}");
        return stream;
    }

    private AudioStream? LoadSfxStream(string id)
    {
        var path = ResolveSfxPath(id);
        if (path == null)
        {
            if (_missingSfxWarned.Add(id))
                GD.PushWarning($"[AUDIO] missing sfx: {id} roots={string.Join(" | ", _assetRoots)}");
            return null;
        }
        return LoadStream(path);
    }

    private AudioStream? LoadStream(string path)
    {
        var key = path;
        if (_streams.TryGetValue(key, out var cached) && GodotObject.IsInstanceValid(cached)) return cached;
        try
        {
            var full = ToAbsolute(path);
            var stream = AudioStreamOggVorbis.LoadFromFile(full);
            if (stream == null) return null;
            _streams[key] = stream;
            return stream;
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[AUDIO] load failed {path}: {ex.Message}");
            return null;
        }
    }
}
