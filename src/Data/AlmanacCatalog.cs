using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace PVZGodotZP.Data;

/// <summary>r67-almanac: [SUBURBAN ALMANAC] unlock rule data (LawnApp.cpp:2390-2399:
/// CanShowAlmanac = HasFinishedAdventure() || mLevel &gt;= 15; completing 2-4 sets mLevel=15).</summary>
public sealed class AlmanacUnlockDef
{
    public int Level { get; set; } = 15;
    public bool FinishedAdventureAlso { get; set; } = true;
    public string Note { get; set; } = string.Empty;
}

/// <summary>Original AlmanacDialog.cpp coordinates for the 800x600 pages.</summary>
public sealed class AlmanacLayoutDef
{
    public float PlantPositionX { get; set; } = 578f;
    public float PlantPositionY { get; set; } = 140f;
    public float ZombiePositionX { get; set; } = 559f;
    public float ZombiePositionY { get; set; } = 175f;
    public float IndexPlantPositionX { get; set; } = 167f;
    public float IndexPlantPositionY { get; set; } = 255f;
    public float IndexZombiePositionX { get; set; } = 535f;
    public float IndexZombiePositionY { get; set; } = 215f;
    public float GroundPlantX { get; set; } = 521f;
    public float GroundPlantY { get; set; } = 107f;
    public float GroundZombieX { get; set; } = 518f;
    public float GroundZombieY { get; set; } = 110f;
    public float PlantCardX { get; set; } = 459f;
    public float PlantCardY { get; set; } = 86f;
    public float ZombieCardX { get; set; } = 455f;
    public float ZombieCardY { get; set; } = 78f;
    /// <summary>r86: ink-bottom limit for auto-fitted descriptions. Plant text must clear the
    /// Cost/Recharge row at y=520; the zombie purple panel's solid interior ends at y=538
    /// (the frame bevel starts at y=539), so long official EN zombie copy shrinks by <=5%.</summary>
    public float PlantDescriptionFitBottom { get; set; } = 519f;
    public float ZombieDescriptionFitBottom { get; set; } = 539f;
    /// <summary>r91: zh-Hans description typography, measured on the original CN almanac reference
    /// (reference-capture cn_08_almanac_plants.png + docs/FONT_PIPELINE.md §4): cn12/CN V2 font1 is a
    /// 12 px cell but the CN almanac advances 15 px per full line. CN V2 descriptions wrap at 273 px
    /// so all authored line breaks stay intact (max authored line width, 21 full-width glyphs);
    /// the fitted ink column must stay within 260 px from x=485 (20 full-width glyphs, inside the
    /// 267 px tan panel x=482..748). Only these CN values are used for zh-Hans; EN keeps 258 px
    /// wrap and font.LineHeight (BrianneTod12 = 17 px) exactly as r86.</summary>
    public float ZhHansDescriptionLineHeight { get; set; } = 15f;
    public float ZhHansDescriptionWrapWidth { get; set; } = 273f;
    public float ZhHansDescriptionMaxLineWidth { get; set; } = 260f;
}

/// <summary>Second reanim composited into a cached zombie thumbnail (flag pole / Zomboss driver).</summary>
public sealed class AlmanacSecondaryZombieDef
{
    public string Reanim { get; set; } = string.Empty;
    public string Anim { get; set; } = "anim_all";
    public string LiveAnim { get; set; } = "anim_all";
    /// <summary>Position passed to ReanimationInitializeType inside the 200x210 cached frame.</summary>
    public float PosX { get; set; } = 40f;
    public float PosY { get; set; } = 40f;
    public bool DrawBehind { get; set; }
}

/// <summary>One of the 49 Suburban Almanac plants (original SeedType 0..48 order).</summary>
    /// <summary>Almanac live-detail shadow parameter (Plant::DrawShadow/Zombie::DrawShadow).
    /// Offsets are the original PvzpDrawImageCelCenterScaledF draw-parameter deltas from the
    /// live body origin; for non-unit scales the unscaled cel centre is kept at
    /// parameter + cel/2 (ShadowGeometry.CenterScaledTopLeft). r86 product decision: SUN_SHROOM
    /// live uses anim_bigidle and data scale 1.0 (source DrawShadow's BIG branch) instead of the
    /// SMALL 0.5 that sits hidden under that body; gameplay shadow code/data is untouched.</summary>
public sealed class AlmanacShadowGeometryDef
{
    public float OffsetX { get; set; }
    public float OffsetY { get; set; }
    public float ScaleX { get; set; } = 1f;
    public float ScaleY { get; set; } = 1f;
}

/// <summary>Extra live-detail layer attached to one track of the body reanimation:
/// BossSetupReanim's driver on Boss_head2 (offset 28,-84, scale 1.2) and the Balloon
/// propeller reanim layer on the hat track (track-only PlayLayer). Data only.</summary>
public sealed class AlmanacLiveLayerDef
{
    public string Reanim { get; set; } = string.Empty;
    public string Anim { get; set; } = string.Empty;
    public string Track { get; set; } = string.Empty;
    public string AttachTrack { get; set; } = string.Empty;
    public int BaseFrame { get; set; }
    public float OffsetX { get; set; }
    public float OffsetY { get; set; }
    public float ScaleX { get; set; } = 1f;
    public float ScaleY { get; set; } = 1f;
    public bool Loop { get; set; } = true;
    public float Speed { get; set; } = 1f;
    /// <summary>r86: inherit the host body playback rate. Shooter heads share the body rate
    /// (Plant.cpp:227-237/244-285 sets both mAnimRate to the same value) instead of running at 12 fps.</summary>
    public bool FollowHostSpeed { get; set; }
}

public sealed class AlmanacPlantDef
{
    public int SeedIndex { get; set; }
    public string Id { get; set; } = string.Empty;
    public string NameKey { get; set; } = string.Empty;
    public string DescriptionKey { get; set; } = string.Empty;
    public int Cost { get; set; }
    public int RechargeTicks { get; set; }

    /// <summary>Reanim definition stem (all 49, including dataOnly plants, are static display data).</summary>
    public string Reanim { get; set; } = string.Empty;
    /// <summary>ReanimatorCache::MakeCachedPlantFrame body clip (anim_idle; PotatoMine anim_armed).</summary>
    public string CacheAnim { get; set; } = "anim_idle";
    /// <summary>Extra cached layers (anim_head_idle*, anim_splitpea_idle) drawn after the body.</summary>
    public List<string> ExtraAnims { get; set; } = new();
    public float CacheAnimTime { get; set; }
    public float CacheOriginX { get; set; } = 20f;
    public float CacheOriginY { get; set; } = 20f;
    public float CacheScaleX { get; set; } = 1f;
    public float CacheScaleY { get; set; } = 1f;
    public List<string> CacheHiddenTracks { get; set; } = new();

    /// <summary>SeedPacket::DrawSeedPacket per-seed card layout (cards.json actorCardArt).</summary>
    public float CardScaleX { get; set; } = 1f;
    public float CardScaleY { get; set; } = 1f;
    public float CardOffsetX { get; set; }
    public float CardOffsetY { get; set; }

    /// <summary>AlmanacDialog::SetupPlant tweaks added to the plant origin (TallNut/CobCannon/...).</summary>
    public float LiveOffsetX { get; set; }
    public float LiveOffsetY { get; set; }

    /// <summary>PlantDrawHeightOffset(board=null) static vertical delta (Plant.cpp:3538-3671).
    /// The live body/shadow origin is layout + liveOffset + this delta; cache cards do not use it.</summary>
    public float DrawHeightOffsetY { get; set; }
    /// <summary>Plant::DrawShadow(board=null) specification; null for the 9 source-excluded types.</summary>
    public AlmanacShadowGeometryDef? LiveShadowGeometry { get; set; }
    /// <summary>r108: Plant::UpdateReanim (Plant.cpp:2740-2854) body overlay scale for the
    /// almanac live detail (board=null). Source: Potato Mine and Instant Coffee use 0.8;
    /// every other almanac plant keeps 1.0. The shadow is NOT scaled by this (Plant::DrawShadow
    /// computes its own scale from the species table).</summary>
    public float LiveScaleX { get; set; } = 1f;
    public float LiveScaleY { get; set; } = 1f;
    /// <summary>r108: Plant::UpdateReanim body-only offset added AFTER PlantDrawHeightOffset
    /// (Potato Mine +12,+12; Instant Coffee +12,+10). It shifts the body overlay only; the
    /// DrawShadow parameter stays (mX+aShadowOffsetX, mY+heightOffset+aShadowOffsetY).</summary>
    public float LiveReanimOffsetX { get; set; }
    public float LiveReanimOffsetY { get; set; }
    /// <summary>PlantInitialize live body clip override (Sun-shroom anim_bigidle); empty = anim_idle fallback.</summary>
    public string LiveAnim { get; set; } = string.Empty;
    /// <summary>r86: explicit live body rate in frames/s. Source Plant.cpp:227/244/265 uses
    /// RandRangeFloat(15,20) for the shooter group; the deterministic almanac value is 18 fps.
    /// 0 = definition default (12 fps) unchanged.</summary>
    public float LiveFps { get; set; }
    /// <summary>r86: live layers attached to body tracks (shooter heads on anim_stem / anim_idle /
    /// anim_head*). ExtraAnims covered by a layer's Anim are not added as independent flat players.</summary>
    public List<AlmanacLiveLayerDef> LiveLayers { get; set; } = new();
    /// <summary>Live-only hidden track prefixes (Kernel-pult Cornpult_butter; not cache-only anim_waterline).</summary>
    public List<string> LiveHiddenTrackPrefixes { get; set; } = new();
    /// <summary>Live attached particle effect name (Plantern LANTERN_SHINE); empty = none.</summary>
    public string LiveParticle { get; set; } = string.Empty;
    /// <summary>Attached particle origin relative to the plant mX/mY (Plantern 40,40).</summary>
    public float LiveParticleOffsetX { get; set; }
    public float LiveParticleOffsetY { get; set; }
    /// <summary>Plant::IsAquatic: PlantDrawHeightOffset floating sine on the live body and shadow.</summary>
    public bool Aquatic { get; set; }
    /// <summary>Plant::IsFlying (Instant Coffee): Plant::Draw body-only sine after DrawShadow.</summary>
    public bool Flying { get; set; }

    /// <summary>AlmanacDialog::DrawPlants ground thumbnail: day|night|pool|nightPool|roof.</summary>
    public string Ground { get; set; } = "day";
    public bool Nocturnal { get; set; }
    public bool HasHeadIdle { get; set; }
    /// <summary>Original DrawPlants skips the cost/recharge lines for SEED_IMITATER.</summary>
    public bool HideStats { get; set; }
    /// <summary>Original GetSeedPosition/SEED_IMITATER special cell (20,23) drawn with Almanac_Imitater.png.</summary>
    public bool UseImitaterCell { get; set; }
}

/// <summary>One of the 26 Suburban Almanac zombie windows (original ZombieType 0..25 order).</summary>
public sealed class AlmanacZombieDef
{
    public int TypeIndex { get; set; }
    public string Id { get; set; } = string.Empty;
    public string NameKey { get; set; } = string.Empty;
    public string DescriptionKey { get; set; } = string.Empty;
    public int StartingLevel { get; set; } = 1;
    /// <summary>Board::IsZombieTypeSpawnedOnly: Backup Dancer, Bobsled Team, Imp.</summary>
    public bool SpawnOnly { get; set; }

    public string Reanim { get; set; } = string.Empty;
    public string CacheAnim { get; set; } = "anim_idle";
    /// <summary>ReanimationInitializeType position inside the 200x210 cached thumbnail frame.</summary>
    public float CachePosX { get; set; } = 40f;
    public float CachePosY { get; set; } = 40f;
    public List<string> HiddenTracks { get; set; } = new();
    public List<string> CacheHiddenTracks { get; set; } = new();
    /// <summary>ReanimatorCache boss two-pass occlusion: third boss draw additionally hides these tracks.
    /// (ReanimationLawn.cpp:308-311 boss_body1/boss_neck/boss_head2.)</summary>
    public List<string> CacheOccluderHiddenTracks { get; set; } = new();
    /// <summary>AlmanacDialog::DrawZombies window TranslateF delta (screen pixels).</summary>
    public float ThumbDx { get; set; }
    public float ThumbDy { get; set; }
    /// <summary>r80: cached-frame screen-pixel alignment delta for the two no-idle dancers.</summary>
    public float CacheAdjustX { get; set; }
    public float CacheAdjustY { get; set; }
    /// <summary>AlmanacDialog::DrawZombies detail TranslateF delta.</summary>
    public float LiveDx { get; set; }
    public float LiveDy { get; set; }
    public string Ground { get; set; } = "day";
    public bool LiveShadow { get; set; } = true;
    /// <summary>Zombie::DrawShadow(almanac off-board) draw-parameter delta/scale; null = no shadow.</summary>
    public AlmanacShadowGeometryDef? LiveShadowGeometry { get; set; }
    /// <summary>r108: Zombie::UpdateReanim overlay scale (mScaleZombie at almanac init). The two
    /// dancers use 0.8 (Zombie.cpp:654/670); all other almanac zombies keep 1.0.</summary>
    public float LiveScale { get; set; } = 1f;
    /// <summary>r108: Zombie::GetDrawPos (Zombie.cpp:5969-6004 + Bungee branch 6151)
    /// type-specific mImageOffsetX/Y adjustments for the almanac (off-board) state. The body
    /// reanim overlay and the DrawShadow parameter both consume these; the shadow table's
    /// derived offsets already include them, the body pivot needs them explicitly.</summary>
    public float LiveImageOffsetX { get; set; }
    public float LiveImageOffsetY { get; set; }
    /// <summary>r108: aDrawPos.mBodyY = -mAltitude for the almanac (off-board) initial state.
    /// Only Bobsled Team has a non-zero value (-mAltitude = +10). Bungee: 1051 ZombieInitialize
    /// (Zombie.cpp 230-254) sets mAltitude = BUNGEE_ZOMBIE_HEIGHT(3000) + Rand(0..149), but the
    /// almanac zombie has mBoard=null so IsOnBoard() is false -> PHASE_BUNGEE_CUTSCENE and
    /// mPhaseCounter = RandRangeInt(0,200). The first 100Hz Zombie::Update already replaces that
    /// altitude with the off-board cutscene curve mAltitude = TodAnimateCurve(200,0,counter,40,0,
    /// CURVE_SIN_WAVE) (Zombie.cpp 1320-1327), so the drawn mBodyY is -0..-40, never -3000.
    /// v1.1.0 verified: AlmanacOverlay.StartLiveBungeeCutscene / AdvanceLiveBungeeCutscene drive
    /// that same curve inside the same 1051 window clip (AlmanacDialog.cpp 437: clip -42,-51,197,
    /// 187 after BeginDraw(559,175) => screen 517,124,197,187); the fixed start counter 150 is
    /// the 0px (lowest) point of the curve instead of the source random phase - a cosmetic
    /// starting-phase determinism choice, not an unclipped/3000px preview. LiveBodyY = 0 here
    /// is therefore the value actually drawn.</summary>
    public float LiveBodyY { get; set; }
    /// <summary>ZombieInitialize non-board live clip (anim_head_idle for Boss, anim_pogo for Pogo,
    /// anim_armraise for the two dancers); empty keeps the anim_idle → cacheAnim fallback.</summary>
    public string LiveAnim { get; set; } = string.Empty;
    /// <summary>Initial normalized source mAnimTime for LiveAnim (Pogo initialises 1.0 = last frame).</summary>
    public float LiveAnimTime { get; set; }
    /// <summary>Initial PLAY_ONCE_AND_HOLD state (mAnimTime=1.0). Pogo is not frozen forever:
    /// see <see cref="LivePogoBounce"/> — Zombie::Update keeps ticking it after initialisation.</summary>
    public bool LiveAnimHold { get; set; }
    /// <summary>v1.0.13: Zombie::UpdateZombiePogo (Zombie.cpp 1369-1459) off-board bounce clock,
    /// called from Zombie::Update 4257-4260 even for ZOMBIE_WAVE_UI. Every 100 Hz tick:
    /// mPhaseCounter-- (4234-4236); at 7 -> mAnimTime=0, mLoopType=PLAY_ONCE_AND_HOLD
    /// (restart the 40 fps anim_pogo clip); at 0 -> mPhaseCounter=POGO_BOUNCE_TIME=80;
    /// mAltitude=TodAnimateCurveFloat(80,0,counter,9,40+9,CURVE_BOUNCE_SLOW_MIDDLE)
    /// (9..49px, mBodyY=-mAltitude via GetDrawPos). The init-only mAnimTime=1.0 hold without
    /// this clock is the frozen r67 pose the user reported.</summary>
    public bool LivePogoBounce { get; set; }
    /// <summary>v1.0.12: live clip fps when it differs from the reanim definition default.
    /// Bungee anim_drop is played at 24 fps by source PlayZombieReanim (definition fps 12).
    /// 0 = keep definition fps / speed 1.</summary>
    public float LiveAnimFps { get; set; }
    /// <summary>v1.0.12: the original AlmanacDialog::SetupZombie creates an off-board
    /// Zombie (mBoard=null, ZOMBIE_WAVE_UI); IsOnBoard()==false → Zombie.cpp 237-254 starts
    /// PHASE_BUNGEE_CUTSCENE with mPhaseCounter=RandRangeInt(0,200) and anim_drop LOOP.
    /// UpdateZombieBungee 1320-1327 bobs mAltitude=PvzpAnimateCurve(200,0,counter,40,0,SIN_WAVE)
    /// (0..80 px) at 100 Hz. Data flag: AlmanacOverlay applies that altitude to the live body.</summary>
    public bool LiveBungeeCutscene { get; set; }
    /// <summary>Live attached reanimation layers (Boss driver on Boss_head2; Balloon propeller on hat).</summary>
    public List<AlmanacLiveLayerDef> LiveLayers { get; set; } = new();
    /// <summary>Live render-group reassignments for AttachShield (ScreenDoor: anim_screendoor → SHIELD,
    /// Zombie_outerarm_screendoor → OVER_SHIELD); exact track names are the prefix matches.</summary>
    public List<string> LiveShieldTrackPrefixes { get; set; } = new();
    public List<string> LiveOverShieldTrackPrefixes { get; set; } = new();
    /// <summary>Live-only hidden track prefixes (none required by the non-board source path yet).</summary>
    public List<string> LiveHiddenTrackPrefixes { get; set; } = new();
    /// <summary>Yeti-family silhouette rules (ZombieHasSilhouette / CanSpawnYetis).</summary>
    public bool SilhouetteOnly { get; set; }
    public AlmanacSecondaryZombieDef? Secondary { get; set; }
    /// <summary>AlmanacDialog::GetZombiePosition grid (x = col*85+22, y = row*80+86; Boss 2,5).</summary>
    public int GridCol { get; set; }
    public int GridRow { get; set; }
    /// <summary>Original DrawZombies description rect top (372 for Zomboni, otherwise 377).</summary>
    public float DescriptionY { get; set; } = 377f;
}

/// <summary>Embedded r67-almanac.json: layout/order/name keys/costs/recharges/reanim mapping for
/// every Almanac entry. Loaded by the UI and by Core tests; no level or actor-id branches live
/// in production code (all per-entry exceptions are explicit data fields).</summary>
public sealed class AlmanacCatalog
{
    public const string ResourceName = "PVZGodotZP.Data.almanac.json";
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };
    private static AlmanacCatalog? _embedded;
    private Dictionary<int, AlmanacPlantDef>? _plantsBySeed;
    private Dictionary<string, AlmanacPlantDef>? _plantsById;
    private Dictionary<int, AlmanacZombieDef>? _zombiesByType;
    private Dictionary<string, AlmanacZombieDef>? _zombiesById;

    public int SchemaVersion { get; set; } = 1;
    public string VersionProfile { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public AlmanacUnlockDef Unlock { get; set; } = new();
    public string StarterSeedId { get; set; } = "PEASHOOTER";
    public string IndexPlantId { get; set; } = "SUNFLOWER";
    public int IndexZombieType { get; set; }
    public AlmanacLayoutDef Layout { get; set; } = new();
    public List<AlmanacPlantDef> Plants { get; set; } = new();
    public List<AlmanacZombieDef> Zombies { get; set; } = new();

    public static AlmanacCatalog Embedded => _embedded ??= LoadEmbedded();

    public static AlmanacCatalog LoadEmbedded()
    {
        var assembly = typeof(AlmanacCatalog).Assembly;
        using var stream = assembly.GetManifestResourceStream(ResourceName)
                           ?? throw new InvalidDataException("embedded almanac catalog missing: " + ResourceName);
        using var reader = new StreamReader(stream);
        return Parse(reader.ReadToEnd());
    }

    public static AlmanacCatalog LoadFromFile(string path) => Parse(File.ReadAllText(path));

    public static AlmanacCatalog Parse(string json)
    {
        var catalog = JsonSerializer.Deserialize<AlmanacCatalog>(json, Options)
                      ?? throw new InvalidDataException("empty almanac catalog");
        catalog.Validate();
        return catalog;
    }

    public void Validate()
    {
        if (Plants.Count != 49)
            throw new InvalidDataException($"almanac catalog must contain 49 plants, got {Plants.Count}");
        if (Zombies.Count != 26)
            throw new InvalidDataException($"almanac catalog must contain 26 zombies, got {Zombies.Count}");
        for (var i = 0; i < Plants.Count; i++)
        {
            var p = Plants[i];
            if (p.SeedIndex != i)
                throw new InvalidDataException($"almanac plant order mismatch at {i}: seedIndex={p.SeedIndex}");
            if (string.IsNullOrWhiteSpace(p.Reanim) || string.IsNullOrWhiteSpace(p.NameKey))
                throw new InvalidDataException($"almanac plant {p.Id} is missing reanim/nameKey");
        }
        for (var i = 0; i < Zombies.Count; i++)
        {
            var z = Zombies[i];
            if (z.TypeIndex != i)
                throw new InvalidDataException($"almanac zombie order mismatch at {i}: typeIndex={z.TypeIndex}");
            if (string.IsNullOrWhiteSpace(z.Reanim) || string.IsNullOrWhiteSpace(z.NameKey))
                throw new InvalidDataException($"almanac zombie {z.Id} is missing reanim/nameKey");
        }
        _plantsBySeed = Plants.ToDictionary(p => p.SeedIndex);
        _plantsById = Plants.GroupBy(p => p.Id, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        _zombiesByType = Zombies.ToDictionary(z => z.TypeIndex);
        _zombiesById = Zombies.GroupBy(z => z.Id, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
    }

    public AlmanacPlantDef? GetPlant(int seedIndex) =>
        (_plantsBySeed ?? Plants.ToDictionary(p => p.SeedIndex)).TryGetValue(seedIndex, out var plant) ? plant : null;

    public AlmanacPlantDef? FindPlant(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        if (_plantsById == null) Validate();
        return _plantsById!.TryGetValue(id.Trim(), out var plant) ? plant : null;
    }

    public AlmanacZombieDef? GetZombie(int typeIndex) =>
        (_zombiesByType ?? Zombies.ToDictionary(z => z.TypeIndex)).TryGetValue(typeIndex, out var zombie) ? zombie : null;

    public AlmanacZombieDef? FindZombie(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        if (_zombiesById == null) Validate();
        return _zombiesById!.TryGetValue(id.Trim(), out var zombie) ? zombie : null;
    }
}
