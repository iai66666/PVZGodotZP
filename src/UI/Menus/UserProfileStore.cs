using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Core.ZenGarden;
using PVZGodotZP.Data;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// Mid-level resume slot of one profile. Payload is produced and interpreted by
/// LevelScene only; the store treats it as an opaque string. There is at most one
/// slot per profile (matching the original single saved game per user/mode): a
/// second SaveMidlevelResume replaces it and DeleteProfile removes it with its owner.
/// </summary>
public sealed class MidlevelResume
{
    public string LevelId { get; set; } = string.Empty;
    public string Payload { get; set; } = string.Empty;
    public string SavedAtUtc { get; set; } = string.Empty;

    [JsonIgnore]
    public bool IsValid => !string.IsNullOrWhiteSpace(LevelId) && !string.IsNullOrEmpty(Payload);

    public MidlevelResume Clone() => new()
    {
        LevelId = LevelId,
        Payload = Payload,
        SavedAtUtc = SavedAtUtc,
    };
}

/// <summary>Reads an int that an early r66/dev profile may have stored as a JSON bool
/// (false→0, true→1). Always writes a JSON number.</summary>
public sealed class BoolOrIntJsonConverter : JsonConverter<int>
{
    public override int Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.Number:
                return reader.TryGetInt32(out var number) ? number : throw new JsonException("expected int32");
            case JsonTokenType.True:
                return 1;
            case JsonTokenType.False:
            case JsonTokenType.Null:
                return 0;
            default:
                throw new JsonException($"expected int or bool, got {reader.TokenType}");
        }
    }

    public override void Write(Utf8JsonWriter writer, int value, JsonSerializerOptions options) =>
        writer.WriteNumberValue(value);
}

/// <summary>
/// One player profile (original PlayerInfo summary + details): display name,
/// language, adventure progress and unlocks. Id/UseSeq mirror the original
/// userdata/users.dat roster records; MidlevelResume is this profile's in-progress game.
/// </summary>
public sealed partial class UserProfile
{
    public string Name { get; set; } = "Player";
    public string Language { get; set; } = string.Empty;
    public int Level { get; set; } = 1;
    public List<string> Unlocks { get; set; } = new();
    public bool AdventureFinished { get; set; }

    /// <summary>
    /// R165 Wall-nut rare Yeti (original LawnApp::CanSpawnYetis: AdventureFinished &amp;&amp;
    /// (mFinishedAdventure &gt;= 2 || mLevel &gt;= 40)). Number of times the final boss has been
    /// completed. Old JSON lacks it (0); NormalizeProfile lifts a legacy AdventureFinished=true
    /// profile to at least 1. Each final-boss completion increments it separately from the
    /// AdventureFinished boolean (minigame line owns that write in LevelScene).
    /// </summary>
    public int AdventureClears { get; set; }

    /// <summary>R166: original PlayerInfo::mHasUnlockedMinigames / mHasUnlockedPuzzleMode /
    /// mHasUnlockedSurvivalMode. Fresh profiles start locked (false). The first-time Adventure
    /// 3-2 / 4-6 unlock presents set the first two (Coin::Collect), finishing Adventure opens
    /// all three (GameSelector::SyncProfile HasFinishedAdventure). Legacy R165 Unlocks tokens
    /// (MINIGAMES / PUZZLE / SURVIVAL ...) are promoted by NormalizeProfile.</summary>
    public bool HasUnlockedMinigames { get; set; }
    public bool HasUnlockedPuzzleMode { get; set; }
    public bool HasUnlockedSurvivalMode { get; set; }

    /// <summary>v1.0.21: 原版 PlayerInfo::mHasNewMiniGame / mHasNewScaryPotter / mHasNewSurvival.
    /// 首次得到新奖杯（MiniGame/Survival 还需 AdventureFinished；MiniGame 奖杯数 &lt;= 17；
    /// Survival 奖杯数 != 8,9）时由结算置位并写入存档；打开对应 ChallengeScreen 页签时
    /// 1051 ctor 159-181 读取并清零，用 SetUnlockChallengeIndex 播新解锁动画。旧档缺省 false。
    /// v1.2.1: 另有独立的 PlayerInfo::mHasNewIZombie（I, Zombie 1..9 首通且非 IZ-3 未通冒险时置位，
    /// 1051 LawnApp.cpp 1403-1422；Puzzle 页先看 mHasNewScaryPotter、else if mHasNewIZombie，
    /// ChallengeScreen.cpp 169-181）。旧档 JSON 无此键 → false。</summary>
    public bool HasNewMiniGame { get; set; }
    public bool HasNewScaryPotter { get; set; }
    public bool HasNewSurvival { get; set; }
    public bool HasNewIZombie { get; set; }

    /// <summary>r141: 原版 PlayerInfo::mNeedsMagicTacoReward (+0x340). 4-4 的 COIN_TACO/AwardScreen
    /// 之后保留到下一关入口商店对话（CRAZY_DAVE_603）才清掉并换 1 枚 COIN_DIAMOND。旧档缺省 false。</summary>
    public bool NeedsMagicTacoReward { get; set; }

    /// <summary>r141: 该 flag 的目标关卡序号。原版 GameSelector 检查 mLevel == 35；本工程不写死关卡号，
    /// 而是在 taco 奖励结算时记录下一关 ordinal（= 4-4 的 35）。0 = 旧档/手写 flag，按当前 Level 解释。</summary>
    public int MagicTacoRewardLevel { get; set; }

    /// <summary>
    /// 已购买的卡槽升级档数（原版 PlayerInfo::mPurchases[STORE_ITEM_PACKET_UPGRADE]，正常 0..4）。
    /// SeedChooserPolicy 的有效槽上限 = min(seedBank.capacity, 6 + Purchases)。旧档缺省为 0。
    /// </summary>
    public int Purchases { get; set; }

    /// <summary>
    /// r66 persistent wallet (original PlayerInfo::mCoins): internal coin units, clamped to
    /// 0..99999. Display through CoinRules.GetMoneyString: internal 1/5/100 = $10/$50/$1000.
    /// This is NOT sun money and is independent of Unlocks/Purchases. Old profiles default 0.
    /// </summary>
    public int Coins { get; set; }

    /// <summary>r66 lifetime currency statistic: internal coins credited by pickups/rewards
    /// (never reduced by spending). Must be &gt;= Coins; older saves default to their Coins.</summary>
    public long CoinsEarnedTotal { get; set; }

    /// <summary>r66/r67: original PlayerInfo::mDidntPurchasePacketUpgrade is a cumulative count,
    /// not a bool: Dave's slot upsell dialog does ++ on each NO, keeps selling while &lt; 2 and
    /// stops after the second decline (YES does not reset it). Persisted per profile starting 0.
    /// The converter also accepts an early bool JSON value (false→0, true→1) and writes int.</summary>
    [JsonConverter(typeof(BoolOrIntJsonConverter))]
    public int DidntPurchasePacketUpgrade { get; set; }

    /// <summary>r67-shop: original PlayerInfo::mPurchases[] values for every store item except
    /// the extra-slot tier (kept in <see cref="Purchases"/>). Keys are stable store.json item
    /// ids (POOL_CLEANER, RAKE, FERTILIZER, STINKY_THE_SNAIL, ...). Mixed per-item meaning:
    /// 1 = permanent, RAKE 3 charges, FERTILIZER/BUG_SPRAY 1000+N stock, TREE_FOOD 1000+N,
    /// STINKY Unix seconds, POTTED_MARIGOLD_* local days-since-2000. Old profiles default to
    /// an empty map; unknown keys are preserved for forward compatibility.</summary>
    public Dictionary<string, int> StorePurchases { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>r67-almanac: seed ids the profile has acquired/seen (a persisted acquisition log,
    /// written alongside Unlocks on level rewards and when the Almanac opens a plant entry).
    /// HasSeedType also reads it as an additive source; starter seed is implicit.</summary>
    public List<string> SeenPlants { get; set; } = new();

    /// <summary>r67-almanac: zombie ids defeated at least once (persistent form of the original
    /// session-only gZombieDefeated[]). AlmanacDialog::ZombieIsShown/ZombieHasDescription use it
    /// for the spawn-only trio on its debut level and for the "not encountered yet" description.</summary>
    public List<string> SeenZombies { get; set; } = new();

    /// <summary>
    /// R165 ChallengeScreen records (original PlayerInfo::mChallengeRecords[]). Key = R165
    /// levelId (MG-* / P-SP-* / survival-*). Value = wins for mini-games and Scary Potter
    /// (&gt;=1 = beaten/trophy), flags reached for Survival (normal 5 / hard 10 = beaten;
    /// endless = best streak, never a trophy). Missing or 0 = no record.
    /// </summary>
    public Dictionary<string, int> ChallengeRecords { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>R165 ENDLESS Vasebreaker reward inventory: original COIN_AWARD_PRESENT adds
    /// one potted plant to the Zen Garden. Zen Garden is outside this port's scope, so the
    /// reward is counted here (null = never received, omitted from legacy profile JSON).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? VasebreakerPottedPlants { get; set; }

    /// <summary>R165 ENDLESS Vasebreaker COIN_AWARD_CHOCOLATE count 0..10 (original
    /// mPurchases[STORE_ITEM_CHOCOLATE] = PURCHASE_COUNT_OFFSET + count; null = none/legacy).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? VasebreakerChocolateCount { get; set; }

    /// <summary>
    /// v1.0.8 per-profile Zen Garden (schema 1). Null for an old profile without any legacy
    /// Zen inputs, which is equivalent to an empty garden; runtime mutations allocate lazily.
    /// Legacy Vasebreaker counters are read once by ZenGardenMigration and then cleared.
    /// Deep-copied by Clone, normalized by ZenGardenProfiles.Normalize and reflected by Save.
    /// </summary>
    public ZenGardenState? ZenGarden { get; set; }

    /// <summary>r67-almanac: set once when level completion crosses the Almanac unlock
    /// (2-4 -> Level 15). The main menu opens the Almanac automatically the first time and clears it.</summary>
    public bool AlmanacPopupPending { get; set; }

    /// <summary>Roster id (original PlayerInfo::mId / user{id}.dat). 0 for unmanaged objects.</summary>
    public int Id { get; set; }

    /// <summary>Last-use sequence (original PlayerInfo::mUseSeq); bumped when a profile is selected.</summary>
    public int UseSeq { get; set; }

    /// <summary>
    /// Snapshot loaded with the profile. Persisted changes go through
    /// UserProfileStore.SaveMidlevelResume / ClearMidlevelResume only: Save(profile)
    /// keeps the on-disk slot untouched so a stale copy can never resurrect a cleared resume.
    /// </summary>
    public MidlevelResume? MidlevelResume { get; set; }
    /// <summary>v1.1.4 V114-save: per-mode (per specific non-adventure level) mid-level
    /// resume slots, keyed by the stable level/mode id (1051 GetSavedGameName per GameMode:
    /// every mini-game / puzzle / survival / I,Zombie / Vasebreaker / Endless level owns its
    /// own save and never overwrites another mode). Null for legacy profiles / no non-adventure
    /// save; adventure continues to use the single legacy MidlevelResume slot above.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string, MidlevelResume>? ModeResumes { get; set; }

    /// <summary>
    /// r123 “重选上次卡牌”: the exact ordered seed ids of the last bank confirmed with
    /// Let's Rock. Null/empty = no history (a new or legacy profile). Like MidlevelResume it
    /// is owned by its dedicated store API (UserProfileStore.SaveLastSeedChoice /
    /// LoadLastSeedChoice); Save(profile) preserves the on-disk value and copies it back so a
    /// stale profile snapshot can never roll back or erase the memory. Deleting the profile
    /// removes it with the record.
    /// </summary>
    public List<string>? LastSeedChoice { get; set; }
    /// <summary>R151 D3/F-04: chosen Imitater target seed id for the saved last bank, or null
    /// when unused/legacy. Omitting null keeps old profile JSON unchanged.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LastImitaterTargetId { get; set; }

    internal UserProfile Clone() => new()
    {
        Name = Name,
        Language = Language,
        Level = Level,
        Unlocks = new List<string>(Unlocks ?? new List<string>()),
        AdventureFinished = AdventureFinished,
        AdventureClears = AdventureClears,
        HasUnlockedMinigames = HasUnlockedMinigames,
        HasUnlockedPuzzleMode = HasUnlockedPuzzleMode,
        HasUnlockedSurvivalMode = HasUnlockedSurvivalMode,
        HasNewMiniGame = HasNewMiniGame,
        HasNewScaryPotter = HasNewScaryPotter,
        HasNewSurvival = HasNewSurvival,
        HasNewIZombie = HasNewIZombie,
        NeedsMagicTacoReward = NeedsMagicTacoReward,
        MagicTacoRewardLevel = MagicTacoRewardLevel,
        Purchases = Purchases,
        Coins = Coins,
        CoinsEarnedTotal = CoinsEarnedTotal,
        DidntPurchasePacketUpgrade = DidntPurchasePacketUpgrade,
        StorePurchases = new Dictionary<string, int>(StorePurchases ?? new Dictionary<string, int>(), StringComparer.OrdinalIgnoreCase),
        SeenPlants = new List<string>(SeenPlants ?? new List<string>()),
        SeenZombies = new List<string>(SeenZombies ?? new List<string>()),
        ChallengeRecords = new Dictionary<string, int>(ChallengeRecords ?? new Dictionary<string, int>(), StringComparer.OrdinalIgnoreCase),
        VasebreakerPottedPlants = VasebreakerPottedPlants,
        VasebreakerChocolateCount = VasebreakerChocolateCount,
        ZenGarden = ZenGarden?.DeepClone(),
        AlmanacPopupPending = AlmanacPopupPending,
        Id = Id,
        UseSeq = UseSeq,
        MidlevelResume = MidlevelResume?.Clone(),
        ModeResumes = CloneModeResumeMap(ModeResumes),
        LastSeedChoice = LastSeedChoice == null ? null : new List<string>(LastSeedChoice),
        LastImitaterTargetId = LastImitaterTargetId,
    };

    private static Dictionary<string, MidlevelResume>? CloneModeResumeMap(Dictionary<string, MidlevelResume>? source)
    {
        if (source == null || source.Count == 0)
            return null;
        var copy = new Dictionary<string, MidlevelResume>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in source)
        {
            if (pair.Value is not null)
                copy[pair.Key] = pair.Value.Clone();
        }
        return copy.Count == 0 ? null : copy;
    }
}

/// <summary>Result of validating / applying a player name in the profile roster.</summary>
public enum ProfileNameStatus
{
    Ok,
    EmptyName,
    TooLong,
    InvalidCharacter,
    NameConflict,
    RosterFull,
    NotFound,
}

/// <summary>
/// Persistent user profiles, stored in one JSON roster at UserProfileStore.ProfilePath
/// (default user://profile.json, override PVZ_PROFILE_PATH). The format mirrors the original
/// userdata/users.dat roster (Current user + name/useSeq/id summaries) plus each
/// PlayerInfo's details; a legacy single-profile profile.json is migrated on first load.
///
/// Roster rules restored from the original ProfileMgr/UserDialog:
///   * at most 8 player profiles (the "(Create a New User)" row disappears at 8),
///   * names are unique case-insensitively, 1..12 chars of A-Z a-z 0-9 and spaces,
///     consecutive spaces collapsed and trimmed (NewUserDialog::AllowChar/GetName),
///   * profile ids / use sequences only grow (users.dat mNextProfileId/mNextProfileUseSeq),
///   * deleting the current profile makes the first remaining roster row current
///     (the original list shows the current user at row 0), and with no profiles
///     left the UI opens the create-user dialog,
///   * deleting a profile also deletes its progress data and its in-progress resume.
/// </summary>
public static class UserProfileStore
{
    public const string DefaultProfilePath = "user://profile.json";
    public const int MaxProfiles = 8;
    public const int MaxNameLength = 12;
    private const int DatabaseVersion = 1;

    public static string ProfilePath
    {
        get
        {
            var overridePath = OS.GetEnvironment("PVZ_PROFILE_PATH");
            return string.IsNullOrWhiteSpace(overridePath) ? DefaultProfilePath : overridePath;
        }
    }

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private sealed class ProfileDatabase
    {
        public int Version { get; set; } = DatabaseVersion;
        public string Current { get; set; } = string.Empty;
        public int NextProfileId { get; set; } = 1;
        public int NextUseSeq { get; set; } = 1;
        public List<UserProfile> Profiles { get; set; } = new();
    }

    // ------------------------------------------------------------------ startup entry

    public static UserProfile LoadOrCreate(bool forceNew = false, string? newProfileName = null,
        string? languageOverride = null)
    {
        var path = ProjectSettings.GlobalizePath(ProfilePath);
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);
        // --locale / --startup-locale is a session-only presentation override.
        // It must never be written to the profile: tests used it for one run, and
        // persisting it made the next plain launch think the user had saved that
        // language. Only an OS-detected first-run value or an explicit SetLanguage()
        // call is persisted.
        var sessionLanguage = string.IsNullOrWhiteSpace(languageOverride)
            ? null
            : StartupLanguage.Normalize(languageOverride);
        var detectedLanguage = StartupLanguage.Normalize(StartupLanguage.DetectOsLanguage());

        if (!forceNew && File.Exists(path))
        {
            var database = ReadDatabase(path, out var dirty, out var migrated);
            NormalizeDatabase(database, detectedLanguage, ref dirty);
            // v1.2.5: one-time migration of legacy roster resume fields into the independent
            // level_resume.json; the roster is then rewritten without MidlevelResume/ModeResumes.
            if (MigrateLegacyResumesFromRoster(database))
                dirty = true;
            if (dirty && database.Profiles.Count > 0)
                WriteDatabase(path, database);
            if (database.Profiles.Count > 0)
            {
                var loaded = database.Profiles.First(candidate =>
                    candidate.Name.Equals(database.Current, StringComparison.OrdinalIgnoreCase));
                GD.Print($"PROFILE loaded name={loaded.Name} language={loaded.Language} level={loaded.Level} " +
                         $"unlocks={loaded.Unlocks.Count} path={path} id={loaded.Id} profiles={database.Profiles.Count} " +
                         $"resume={LevelResumeStore.LoadAdventure(loaded)?.LevelId ?? "-"} resumeFile=level_resume");
                if (migrated)
                    GD.Print($"PROFILE migrated legacy single profile name={loaded.Name} profiles=1 path={path}");
                return WithSessionLanguage(loaded, sessionLanguage, path);
            }
            GD.PushWarning($"PROFILE roster empty, creating new: {path}");
        }

        // A fresh roster (explicit --startup-new-profile/--startup-player-name automation,
        // tests, or an unreadable file): exactly one default profile. v1.1.7 first-run UI
        // uses TryLoadCurrent/ProfileExists and the NewUserDialog naming path instead, so
        // this branch is only reached on explicit/test entry or legacy callers.
        var freshName = SanitizeName(string.IsNullOrWhiteSpace(newProfileName) ? "Player" : newProfileName,
            "new profile");
        var profile = new UserProfile
        {
            Name = freshName,
            Language = detectedLanguage,
            Level = 1,
            Unlocks = new List<string>(),
            AdventureFinished = false,
            Id = 1,
            UseSeq = 1,
        };
        var fresh = new ProfileDatabase
        {
            Version = DatabaseVersion,
            Current = freshName,
            NextProfileId = 2,
            NextUseSeq = 2,
            Profiles = new List<UserProfile> { profile },
        };
        var freshDirty = false;
        NormalizeDatabase(fresh, detectedLanguage, ref freshDirty);
        WriteDatabase(path, fresh);
        profile = fresh.Profiles.First(candidate =>
            candidate.Name.Equals(fresh.Current, StringComparison.OrdinalIgnoreCase));
        GD.Print($"PROFILE created name={profile.Name} language={profile.Language} level={profile.Level} path={path} " +
                 $"id={profile.Id} profiles={fresh.Profiles.Count}");
        return WithSessionLanguage(profile, sessionLanguage, path);
    }

    /// <summary>
    /// Applies a command-line language to this run only. When an override is active
    /// the caller gets a copy so a later Save/SetLanguage on the persisted profile
    /// cannot accidentally leak the ephemeral CLI value into profile.json.
    /// </summary>
    private static UserProfile WithSessionLanguage(UserProfile persisted, string? sessionLanguage, string path)
    {
        if (string.IsNullOrEmpty(sessionLanguage) ||
            string.Equals(persisted.Language, sessionLanguage, StringComparison.OrdinalIgnoreCase))
            return persisted.Clone();
        GD.Print($"PROFILE session locale={sessionLanguage} (command-line override; not saved) persisted={persisted.Language} path={path}");
        var copy = persisted.Clone();
        copy.Language = sessionLanguage;
        return copy;
    }

    // ------------------------------------------------------------------ read-only startup queries (v1.1.7 first-run)

    /// <summary>
    /// v1.1.7 first-run: true when a persisted, selectable current profile exists.
    /// Pure read: never creates the file/directory and never writes normalization (legacy
    /// single-profile files are migrated in memory only; a later real Save persists them).
    /// A missing file, empty roster, corrupt JSON or a roster without a usable current
    /// profile returns false, so Title/Selector open NewUserDialog instead of auto-creating
    /// "Player".
    /// </summary>
    public static bool ProfileExists()
    {
        var path = ProjectSettings.GlobalizePath(ProfilePath);
        if (!File.Exists(path))
            return false;
        var database = ReadNormalizedDatabase(path, out _);
        return database.Profiles.Count > 0 && FindByName(database, database.Current) != null;
    }

    /// <summary>
    /// v1.1.7 first-run: non-creating startup read of the current profile. Never writes
    /// (no directory/file creation, no legacy migration, no normalization write) and returns
    /// false when no usable persisted current profile exists. An explicit --locale /
    /// --startup-locale session override is applied to the returned copy only, exactly like
    /// LoadOrCreate's WithSessionLanguage, and can never leak into profile.json.
    /// </summary>
    public static bool TryLoadCurrent(out UserProfile profile, string? languageOverride = null)
    {
        profile = null!;
        var path = ProjectSettings.GlobalizePath(ProfilePath);
        if (!File.Exists(path))
            return false;
        var database = ReadNormalizedDatabase(path, out _);
        var current = FindByName(database, database.Current);
        if (current == null)
            return false;
        var sessionLanguage = string.IsNullOrWhiteSpace(languageOverride)
            ? null
            : StartupLanguage.Normalize(languageOverride);
        profile = WithSessionLanguage(current, sessionLanguage, path);
        return true;
    }

    /// <summary>v1.1.7 first-run convenience wrapper; null when no persisted current profile exists.</summary>
    public static UserProfile? CurrentOrNull(string? languageOverride = null) =>
        TryLoadCurrent(out var profile, languageOverride) ? profile : null;

    /// <summary>
    /// v1.1.7 first-run: language for the title/naming UI when no profile exists yet.
    /// Explicit session override first, otherwise the OS-detected language. Pure computation;
    /// nothing is written to the profile store.
    /// </summary>
    public static string ResolveStartupLanguage(string? languageOverride = null) =>
        string.IsNullOrWhiteSpace(languageOverride)
            ? StartupLanguage.Normalize(StartupLanguage.DetectOsLanguage())
            : StartupLanguage.Normalize(languageOverride);

    /// <summary>Explicit user language choice; the only path that persists a language change.</summary>
    public static void SetLanguage(UserProfile profile, string language)
    {
        profile.Language = StartupLanguage.Normalize(language);
        Save(profile);
    }

    /// <summary>
    /// r66 original PlayerInfo::AddCoins arithmetic: add delta and clamp to 0..99999. Positive
    /// credits increase CoinsEarnedTotal by the amount actually kept in the wallet; spending
    /// (negative delta) only lowers Coins. Callers that spend must check affordability first.
    /// The change is in memory only; call Save(profile) to persist it.
    /// </summary>
    public static int AddCoins(UserProfile profile, int amount)
    {
        if (profile == null)
            throw new ArgumentNullException(nameof(profile));
        var before = CoinRules.ClampWallet(profile.Coins);
        var after = CoinRules.AddClamped(before, amount);
        profile.Coins = after;
        if (after > before)
            profile.CoinsEarnedTotal = Math.Max(0L, profile.CoinsEarnedTotal) + (after - before);
        return after;
    }

    /// <summary>r66 shop/Dave payment entry: returns false without changing the wallet when
    /// coins &lt; cost (or cost is negative). On success subtracts cost with original clamp and
    /// returns true. Does not save; call Save(profile) after the caller's purchase mutations
    /// are complete so wallet and Purchases/state update in one write.</summary>
    public static bool TrySpendCoins(UserProfile profile, int cost)
    {
        if (profile == null)
            throw new ArgumentNullException(nameof(profile));
        if (cost < 0)
            return false;
        if (CoinRules.ClampWallet(profile.Coins) < cost)
            return false;
        AddCoins(profile, -cost);
        return true;
    }

    // ------------------------------------------------------------------ r67-almanac helpers

    /// <summary>Trim/de-dupe a token list in place (case-insensitive, order preserved).
    /// Returns true when anything changed so NormalizeProfile can flag the roster dirty.</summary>
    private static bool NormalizeTokenList(List<string> list)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var cleaned = new List<string>(list.Count);
        foreach (var raw in list)
        {
            var token = raw?.Trim() ?? string.Empty;
            if (token.Length > 0 && seen.Add(token))
                cleaned.Add(token);
        }
        if (cleaned.Count == list.Count)
        {
            var same = true;
            for (var i = 0; i < cleaned.Count; i++)
                if (!string.Equals(cleaned[i], list[i], StringComparison.Ordinal)) { same = false; break; }
            if (same) return false;
        }
        list.Clear();
        list.AddRange(cleaned);
        return true;
    }

    /// <summary>In-memory acquisition log: add an unlocked/seen seed id to SeenPlants.</summary>
    public static bool MarkPlantSeen(UserProfile profile, string? seedId)
    {
        if (profile == null) throw new ArgumentNullException(nameof(profile));
        var token = seedId?.Trim() ?? string.Empty;
        if (token.Length == 0 || AlmanacRules.ContainsToken(profile.SeenPlants, token)) return false;
        profile.SeenPlants.Add(token);
        return true;
    }

    /// <summary>In-memory defeated zombie log: add zombie id to SeenZombies.</summary>
    public static bool MarkZombieSeen(UserProfile profile, string? zombieId)
    {
        if (profile == null) throw new ArgumentNullException(nameof(profile));
        var token = zombieId?.Trim() ?? string.Empty;
        if (token.Length == 0 || AlmanacRules.ContainsToken(profile.SeenZombies, token)) return false;
        profile.SeenZombies.Add(token);
        return true;
    }

    /// <summary>Battle-time hook: a zombie was defeated. Fresh-load + add + Save so the seen set
    /// persists immediately (and cannot resurrect stale wallet/coins from a snapshot). Returns
    /// true when the id was newly added. Any failure is logged and swallowed by the caller.</summary>
    public static bool RecordZombieSeen(string? zombieId)
    {
        var token = zombieId?.Trim() ?? string.Empty;
        if (token.Length == 0) return false;
        var profile = LoadOrCreate();
        if (!MarkZombieSeen(profile, token)) return false;
        Save(profile);
        GD.Print($"ALMANAC seen zombie={token} seen=[{string.Join(",", profile.SeenZombies)}]");
        return true;
    }

    // ------------------------------------------------------------------ profile detail save

    public static void Save(UserProfile profile)
    {
        if (profile == null)
            throw new ArgumentNullException(nameof(profile));
        var path = ProjectSettings.GlobalizePath(ProfilePath);
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);
        var detectedLanguage = StartupLanguage.Normalize(StartupLanguage.DetectOsLanguage());
        var database = ReadDatabaseForWrite(path);
        var dirty = false;

        var incoming = profile.Clone();
        var index = FindRecordIndex(database, profile);
        List<string>? preservedLastSeedChoice;
        string? preservedImitaterTarget;
        if (index >= 0)
        {
            var existing = database.Profiles[index];
            var oldName = existing.Name;
            preservedLastSeedChoice = existing.LastSeedChoice == null ? null : new List<string>(existing.LastSeedChoice);
            preservedImitaterTarget = existing.LastImitaterTargetId;
            incoming.Id = existing.Id;
            incoming.UseSeq = existing.UseSeq;
            // v1.2.5: resume slots live in LevelResumeStore; the roster clone never carries them.
            incoming.MidlevelResume = null;
            incoming.ModeResumes = null;
            incoming.LastSeedChoice = preservedLastSeedChoice;
            incoming.LastImitaterTargetId = preservedImitaterTarget;
            // Save() is not the rename API: never let a duplicate name replace another profile.
            if (database.Profiles.Any(other => !ReferenceEquals(other, existing) &&
                    other.Name.Equals(incoming.Name, StringComparison.OrdinalIgnoreCase)))
            {
                GD.PushWarning($"PROFILE save name conflict '{incoming.Name}' is already used; keeping '{oldName}'");
                incoming.Name = oldName;
            }
            database.Profiles[index] = incoming;
            if (database.Current.Equals(oldName, StringComparison.OrdinalIgnoreCase))
                database.Current = incoming.Name;
        }
        else
        {
            preservedLastSeedChoice = null;
            preservedImitaterTarget = null;
            incoming.Id = database.NextProfileId++;
            incoming.UseSeq = database.NextUseSeq++;
            incoming.MidlevelResume = null;
            incoming.ModeResumes = null;
            incoming.LastSeedChoice = null;
            incoming.LastImitaterTargetId = null;
            database.Profiles.Add(incoming);
            if (database.Profiles.Count == 1 ||
                !database.Profiles.Any(candidate => candidate.Name.Equals(database.Current, StringComparison.OrdinalIgnoreCase)))
                database.Current = incoming.Name;
        }

        NormalizeDatabase(database, detectedLanguage, ref dirty);
        // Migrate any legacy resume fields still present on disk before the roster is rewritten.
        MigrateLegacyResumesFromRoster(database);
        var record = database.Profiles.First(candidate => candidate.Id == incoming.Id);
        WriteDatabase(path, database);

        // Reflect normalization back into the caller's object without changing its identity.
        profile.Name = record.Name;
        profile.Language = record.Language;
        profile.Level = record.Level;
        profile.Unlocks = new List<string>(record.Unlocks);
        profile.AdventureFinished = record.AdventureFinished;
        profile.AdventureClears = record.AdventureClears;
        profile.HasUnlockedMinigames = record.HasUnlockedMinigames;
        profile.HasUnlockedPuzzleMode = record.HasUnlockedPuzzleMode;
        profile.HasUnlockedSurvivalMode = record.HasUnlockedSurvivalMode;
        profile.HasNewMiniGame = record.HasNewMiniGame;
        profile.HasNewScaryPotter = record.HasNewScaryPotter;
        profile.HasNewSurvival = record.HasNewSurvival;
        profile.HasNewIZombie = record.HasNewIZombie;
        profile.NeedsMagicTacoReward = record.NeedsMagicTacoReward;
        profile.MagicTacoRewardLevel = record.MagicTacoRewardLevel;
        profile.Purchases = record.Purchases;
        profile.Coins = record.Coins;
        profile.CoinsEarnedTotal = record.CoinsEarnedTotal;
        profile.DidntPurchasePacketUpgrade = record.DidntPurchasePacketUpgrade;
        profile.StorePurchases = new Dictionary<string, int>(record.StorePurchases, StringComparer.OrdinalIgnoreCase);
        profile.SeenPlants = new List<string>(record.SeenPlants);
        profile.SeenZombies = new List<string>(record.SeenZombies);
        profile.ChallengeRecords = new Dictionary<string, int>(record.ChallengeRecords, StringComparer.OrdinalIgnoreCase);
        profile.VasebreakerPottedPlants = record.VasebreakerPottedPlants;
        profile.VasebreakerChocolateCount = record.VasebreakerChocolateCount;
        profile.ZenGarden = record.ZenGarden?.DeepClone();
        profile.AlmanacPopupPending = record.AlmanacPopupPending;
        profile.Id = record.Id;
        profile.UseSeq = record.UseSeq;
        // v1.2.5: resume slots are not part of the roster; Save() never touches level_resume.json.
        profile.MidlevelResume = null;
        profile.ModeResumes = null;
        profile.LastSeedChoice = record.LastSeedChoice == null ? null : new List<string>(record.LastSeedChoice);
        profile.LastImitaterTargetId = record.LastImitaterTargetId;
        GD.Print($"PROFILE saved name={profile.Name} language={profile.Language} level={profile.Level} " +
                 $"unlocks={profile.Unlocks.Count} path={path} profiles={database.Profiles.Count}");
    }

    // ------------------------------------------------------------------ roster queries / switching

    /// <summary>All player profiles, sorted by name case-insensitively like ProfileMgr's std::map.</summary>
    public static IReadOnlyList<UserProfile> GetProfiles()
    {
        var path = ProjectSettings.GlobalizePath(ProfilePath);
        var database = ReadNormalizedDatabase(path, out var dirty);
        if (dirty && database.Profiles.Count > 0)
            WriteDatabase(path, database);
        return database.Profiles.Select(candidate => candidate.Clone()).ToList();
    }

    /// <summary>The remembered user (original registry "CurUser"); null when the roster is empty.</summary>
    public static UserProfile? GetCurrentProfile()
    {
        var path = ProjectSettings.GlobalizePath(ProfilePath);
        var database = ReadNormalizedDatabase(path, out var dirty);
        if (dirty && database.Profiles.Count > 0)
            WriteDatabase(path, database);
        var current = FindByName(database, database.Current);
        return current?.Clone();
    }

    public static UserProfile? FindProfile(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return null;
        var database = ReadNormalizedDatabase(ProjectSettings.GlobalizePath(ProfilePath), out _);
        return FindByName(database, name!)?.Clone();
    }

    /// <summary>Player selected in the "Who are you?" list: becomes Current, like ProfileMgr::GetProfile.</summary>
    public static UserProfile? SwitchProfile(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return null;
        var path = ProjectSettings.GlobalizePath(ProfilePath);
        var database = ReadNormalizedDatabase(path, out var dirty);
        var selected = FindByName(database, name!);
        if (selected == null)
            return null;
        selected.UseSeq = database.NextUseSeq++;
        database.Current = selected.Name;
        WriteDatabase(path, database);
        GD.Print($"PROFILE switched name={selected.Name} level={selected.Level} profiles={database.Profiles.Count} path={path}");
        return selected.Clone();
    }

    // ------------------------------------------------------------------ create / rename / delete (UserDialog)

    /// <summary>
    /// Original NewUserDialog::GetName: collapse consecutive spaces, drop leading spaces
    /// and one trailing space. Input filters in the dialog already restrict characters.
    /// </summary>
    public static string NormalizeNewUserName(string? raw)
    {
        if (string.IsNullOrEmpty(raw))
            return string.Empty;
        var builder = new StringBuilder(raw.Length);
        var last = ' ';
        foreach (var character in raw)
        {
            if (character != ' ')
                builder.Append(character);
            else if (last != ' ')
                builder.Append(' ');
            last = character;
        }
        if (builder.Length > 0 && builder[builder.Length - 1] == ' ')
            builder.Length--;
        return builder.ToString();
    }

    /// <summary>Validates a name for NewUserDialog (always against the persisted roster).</summary>
    public static ProfileNameStatus ValidateNewUserName(string? rawName, out string normalized, string? ignoreName = null)
    {
        normalized = NormalizeNewUserName(rawName);
        if (normalized.Length == 0)
            return ProfileNameStatus.EmptyName;
        if (normalized.Length > MaxNameLength)
            return ProfileNameStatus.TooLong;
        foreach (var character in normalized)
        {
            var alphanumeric = character >= 'A' && character <= 'Z' ||
                               character >= 'a' && character <= 'z' ||
                               character >= '0' && character <= '9';
            if (!alphanumeric && character != ' ')
                return ProfileNameStatus.InvalidCharacter;
        }
        var database = ReadNormalizedDatabase(ProjectSettings.GlobalizePath(ProfilePath), out _);
        foreach (var profile in database.Profiles)
        {
            if (!string.IsNullOrEmpty(ignoreName) &&
                profile.Name.Equals(ignoreName, StringComparison.OrdinalIgnoreCase))
                continue;
            if (profile.Name.Equals(normalized, StringComparison.OrdinalIgnoreCase))
                return ProfileNameStatus.NameConflict;
        }
        return ProfileNameStatus.Ok;
    }

    /// <summary>Creates and selects a new profile; returns null unless the name is accepted.</summary>
    public static UserProfile? CreateProfile(string? rawName) =>
        TryCreateProfile(rawName, out var created) == ProfileNameStatus.Ok ? created : null;

    public static ProfileNameStatus TryCreateProfile(string? rawName, out UserProfile? created)
    {
        created = null;
        var status = ValidateNewUserName(rawName, out var normalized);
        if (status != ProfileNameStatus.Ok)
            return status;
        var path = ProjectSettings.GlobalizePath(ProfilePath);
        var database = ReadNormalizedDatabase(path, out var dirty);
        if (database.Profiles.Count >= MaxProfiles)
            return ProfileNameStatus.RosterFull;
        // Language is a presentation setting of this installation (the original game has
        // no per-user language): a new profile keeps the language currently in use so the
        // selector, LevelScene and the new profile never disagree until the next launch.
        var inheritedLanguage = FindByName(database, database.Current)?.Language;
        var detectedLanguage = StartupLanguage.Normalize(
            string.IsNullOrWhiteSpace(inheritedLanguage) ? StartupLanguage.DetectOsLanguage() : inheritedLanguage);
        var profile = new UserProfile
        {
            Name = normalized,
            Language = detectedLanguage,
            Level = 1,
            Unlocks = new List<string>(),
            AdventureFinished = false,
            Id = database.NextProfileId++,
            UseSeq = database.NextUseSeq++,
        };
        database.Profiles.Add(profile);
        database.Current = profile.Name;
        NormalizeDatabase(database, detectedLanguage, ref dirty);
        var record = database.Profiles.First(candidate => candidate.Id == profile.Id);
        WriteDatabase(path, database);
        created = record.Clone();
        GD.Print($"PROFILE created name={record.Name} language={record.Language} level={record.Level} path={path} " +
                 $"id={record.Id} profiles={database.Profiles.Count}");
        return ProfileNameStatus.Ok;
    }

    /// <summary>NewUserDialog in rename mode: keeps the record (progress, resume, id) and updates Current.</summary>
    public static bool TryRenameProfile(string oldName, string? rawNewName, out ProfileNameStatus status)
    {
        var path = ProjectSettings.GlobalizePath(ProfilePath);
        var database = ReadNormalizedDatabase(path, out var dirty);
        var existing = FindByName(database, oldName);
        if (existing == null)
        {
            status = ProfileNameStatus.NotFound;
            return false;
        }
        status = ValidateNewUserName(rawNewName, out var normalized, existing.Name);
        if (status != ProfileNameStatus.Ok)
            return false;
        if (string.Equals(existing.Name, normalized, StringComparison.Ordinal))
            return true;
        var previousName = existing.Name;
        existing.Name = normalized;
        if (database.Current.Equals(previousName, StringComparison.OrdinalIgnoreCase))
            database.Current = normalized;
        database.Profiles.Sort(CompareProfiles);
        WriteDatabase(path, database);
        // v1.2.5: keep the independent resume slot bound to the same profile id, refresh its name.
        LevelResumeStore.RenameProfile(existing.Id, previousName, normalized);
        GD.Print($"PROFILE renamed old={previousName} new={normalized} path={path}");
        return true;
    }

    /// <summary>
    /// Permanently removes a profile (and, with the record, its progress, unlocks and
    /// mid-level resume). Removing the current profile makes the first remaining roster
    /// profile current (the original dialog's row 0 after deletion); Current becomes
    /// empty when no profile is left.
    /// </summary>
    public static bool DeleteProfile(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return false;
        var path = ProjectSettings.GlobalizePath(ProfilePath);
        var database = ReadNormalizedDatabase(path, out var dirty);
        var index = database.Profiles.FindIndex(candidate =>
            candidate.Name.Equals(name!, StringComparison.OrdinalIgnoreCase));
        if (index < 0)
            return false;
        var removed = database.Profiles[index];
        var wasCurrent = database.Current.Equals(removed.Name, StringComparison.OrdinalIgnoreCase);
        database.Profiles.RemoveAt(index);
        if (wasCurrent)
        {
            // UserDialog lists the current player first: deleting row 0 removes it and the
            // dialog selects the new row 0, i.e. the first remaining (alphabetical) profile.
            database.Current = database.Profiles.Count == 0 ? string.Empty : database.Profiles[0].Name;
        }
        WriteDatabase(path, database);
        // v1.2.5: the profile's resume slots live in the independent resume file; remove them too.
        LevelResumeStore.RemoveProfile(removed.Id, removed.Name);
        GD.Print($"PROFILE deleted name={removed.Name} id={removed.Id} wasCurrent={wasCurrent} " +
                 $"remaining={database.Profiles.Count} current={(string.IsNullOrEmpty(database.Current) ? "-" : database.Current)} " +
                 $"path={path}");
        return true;
    }

    // ------------------------------------------------------------------ mid-level resume API (level-r14)
    // v1.2.5 v1125-runtime-state: resume slots moved out of the profile roster into the
    // independent LevelResumeStore (level_resume.json). Public signatures and semantics of
    // these wrappers are unchanged for every caller; legacy roster fields are migrated once
    // (EnsureLegacyResumesMigrated) and users.dat is rewritten without MidlevelResume/ModeResumes.

    /// <summary>Current mid-level resume of this profile, or null when there is none.</summary>
    public static MidlevelResume? LoadMidlevelResume(UserProfile profile)
    {
        if (profile == null)
            throw new ArgumentNullException(nameof(profile));
        EnsureLegacyResumesMigrated();
        // Read-only: legacy in-memory fields are only populated by Save/Clear or legacy migration.
        return LevelResumeStore.LoadAdventure(profile);
    }

    /// <summary>
    /// Writes / replaces this profile's single adventure resume slot in the independent resume
    /// file and returns the stored slot (also assigned to profile.MidlevelResume).
    /// </summary>
    public static MidlevelResume SaveMidlevelResume(UserProfile profile, string levelId, string payload)
    {
        if (profile == null)
            throw new ArgumentNullException(nameof(profile));
        if (string.IsNullOrWhiteSpace(levelId))
            throw new ArgumentException("resume levelId must not be empty", nameof(levelId));
        if (string.IsNullOrEmpty(payload))
            throw new ArgumentException("resume payload must not be empty", nameof(payload));
        EnsureLegacyResumesMigrated();
        var stored = LevelResumeStore.SaveAdventure(profile, levelId, payload);
        profile.MidlevelResume = stored.Clone();
        return stored;
    }

    /// <summary>Clears this profile's adventure resume slot (independent resume file only).</summary>
    public static void ClearMidlevelResume(UserProfile profile)
    {
        if (profile == null)
            throw new ArgumentNullException(nameof(profile));
        EnsureLegacyResumesMigrated();
        LevelResumeStore.ClearAdventure(profile);
        profile.MidlevelResume = null;
    }

    // ------------------------------------------------------------------ v1.1.4 V114-save per-mode resume API

    private static Dictionary<string, MidlevelResume>? CloneModeResumeMap(Dictionary<string, MidlevelResume>? source)
    {
        if (source == null || source.Count == 0)
            return null;
        var copy = new Dictionary<string, MidlevelResume>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in source)
        {
            if (pair.Value is not null)
                copy[pair.Key] = pair.Value.Clone();
        }
        return copy.Count == 0 ? null : copy;
    }

    /// <summary>v1.1.4 V114-save: the mid-level resume slot of one specific mode/level slot in
    /// the independent resume file. A single adventure slot saved for the same level id is
    /// still returned as this mode's slot (legacy view) and is migrated on the next
    /// SaveModeResume/ClearModeResume.</summary>
    public static MidlevelResume? LoadModeResume(UserProfile profile, string modeKey)
    {
        if (profile == null)
            throw new ArgumentNullException(nameof(profile));
        var key = (modeKey ?? string.Empty).Trim();
        if (key.Length == 0)
            return null;
        EnsureLegacyResumesMigrated();
        // Read-only: the independent store is the source of truth; do not populate legacy fields.
        return LevelResumeStore.LoadMode(profile, key);
    }

    /// <summary>v1.1.4 V114-save: writes/replaces the resume slot of one mode key in the
    /// independent resume file without touching any other mode's slot. A single adventure slot
    /// for the same level id is migrated (removed) in the same write.</summary>
    public static MidlevelResume SaveModeResume(UserProfile profile, string modeKey, string payload)
    {
        if (profile == null)
            throw new ArgumentNullException(nameof(profile));
        var key = (modeKey ?? string.Empty).Trim();
        if (key.Length == 0)
            throw new ArgumentException("resume modeKey must not be empty", nameof(modeKey));
        if (string.IsNullOrEmpty(payload))
            throw new ArgumentException("resume payload must not be empty", nameof(payload));
        EnsureLegacyResumesMigrated();
        var stored = LevelResumeStore.SaveMode(profile, key, payload);
        profile.ModeResumes ??= new Dictionary<string, MidlevelResume>(StringComparer.OrdinalIgnoreCase);
        profile.ModeResumes[key] = stored.Clone();
        if (profile.MidlevelResume != null &&
            string.Equals(profile.MidlevelResume.LevelId, key, StringComparison.OrdinalIgnoreCase))
            profile.MidlevelResume = null;
        return stored;
    }

    /// <summary>v1.1.4 V114-save: clears only the given mode key's resume slot (and any single
    /// adventure slot that belongs to the same level); other modes are untouched.</summary>
    public static void ClearModeResume(UserProfile profile, string modeKey)
    {
        if (profile == null)
            throw new ArgumentNullException(nameof(profile));
        var key = (modeKey ?? string.Empty).Trim();
        if (key.Length == 0)
            return;
        EnsureLegacyResumesMigrated();
        LevelResumeStore.ClearMode(profile, key);
        profile.ModeResumes?.Remove(key);
        if (profile.MidlevelResume != null &&
            string.Equals(profile.MidlevelResume.LevelId, key, StringComparison.OrdinalIgnoreCase))
            profile.MidlevelResume = null;
    }

    // ------------------------------------------------------------------ r123 last seed choice API

    /// <summary>
    /// r123 “重选上次卡牌”: the saved confirmed bank order for this profile (new list;
    /// empty when nothing was saved yet). Reads the normalized roster from disk, so a fresh
    /// LevelScene/profile reopen sees the last Let's Rock of any earlier scene.
    /// </summary>
    public static List<string> LoadLastSeedChoice(UserProfile profile)
    {
        if (profile == null)
            throw new ArgumentNullException(nameof(profile));
        var path = ProjectSettings.GlobalizePath(ProfilePath);
        var database = ReadNormalizedDatabase(path, out var dirty);
        if (dirty && database.Profiles.Count > 0)
            WriteDatabase(path, database);
        var record = FindRecord(database, profile);
        return record?.LastSeedChoice is { Count: > 0 } picks
            ? new List<string>(picks)
            : new List<string>();
    }

    /// <summary>R151 D3: chosen target for the saved IMITATER, if any (empty for legacy).</summary>
    public static string LoadLastSeedChoiceTarget(UserProfile profile)
    {
        if (profile == null) throw new ArgumentNullException(nameof(profile));
        var path = ProjectSettings.GlobalizePath(ProfilePath);
        var database = ReadNormalizedDatabase(path, out var dirty);
        if (dirty && database.Profiles.Count > 0) WriteDatabase(path, database);
        var record = FindRecord(database, profile);
        return record?.LastSeedChoice is { Count: > 0 } picks && picks.Contains("IMITATER", StringComparer.OrdinalIgnoreCase)
            ? (record.LastImitaterTargetId ?? string.Empty).Trim() : string.Empty;
    }

    /// <summary>
    /// Persists the exact ordered cards confirmed by Let's Rock as this profile's last seed
    /// choice and returns the normalized copy now on disk. Empty selections are rejected:
    /// Let's Rock cannot be confirmed with an empty bank, and a no-op confirm must never
    /// erase a valid history. Unknown/duplicate ids are trimmed + de-duped in Core.
    /// </summary>
    public static List<string> SaveLastSeedChoice(UserProfile profile, IReadOnlyList<string> picks,
        string? imitaterTargetId = null)
    {
        if (profile == null)
            throw new ArgumentNullException(nameof(profile));
        if (picks == null)
            throw new ArgumentNullException(nameof(picks));
        var cleaned = SeedChooserMemory.Normalize(picks);
        if (cleaned.Count == 0)
            throw new ArgumentException("last seed choice must not be empty", nameof(picks));
        var path = ProjectSettings.GlobalizePath(ProfilePath);
        var database = ReadNormalizedDatabase(path, out var dirty);
        var record = FindRecord(database, profile);
        if (record == null)
            throw new InvalidOperationException($"PROFILE last seed choice save: profile '{profile.Name}' is not in the roster");
        record.LastSeedChoice = cleaned;
        // R151 D3: only meaningful when IMITATER is actually saved in the bank; legacy/null
        // otherwise so old profiles and non-Imitater banks keep byte-compatible JSON.
        var cleanedTarget = cleaned.Contains("IMITATER", StringComparer.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(imitaterTargetId) ? imitaterTargetId.Trim().ToUpperInvariant() : null;
        record.LastImitaterTargetId = cleanedTarget;
        WriteDatabase(path, database);
        profile.LastSeedChoice = new List<string>(cleaned);
        profile.LastImitaterTargetId = cleanedTarget;
        GD.Print($"PROFILE lastSeedChoice saved name={record.Name} picks=[{string.Join(",", cleaned)}] imitaterTarget={cleanedTarget ?? "-"} path={path}");
        return new List<string>(cleaned);
    }

    // ------------------------------------------------------------------ names

    /// <summary>Player names are ASCII only; invalid values become the fixed English name.</summary>
    public static string SanitizeName(string? raw, string context)
    {
        var original = raw?.Trim() ?? string.Empty;
        var hasAlphanumeric = false;
        var valid = original.Length > 0;
        foreach (var character in original)
        {
            if (character >= 'A' && character <= 'Z' ||
                character >= 'a' && character <= 'z' ||
                character >= '0' && character <= '9')
            {
                hasAlphanumeric = true;
                continue;
            }
            if (character == ' ' || character == '_' || character == '-')
                continue;
            valid = false;
            break;
        }
        if (valid && hasAlphanumeric)
            return original;
        if (!string.Equals(original, "Player", StringComparison.Ordinal))
            GD.PushWarning($"PROFILE {context} name '{original}' is not ASCII-safe; using Player");
        return "Player";
    }

    // ------------------------------------------------------------------ persistence helpers

    /// <summary>v1.2.5 v1125-runtime-state: mid-level resume slots are persisted only by
    /// LevelResumeStore (level_resume.json). The roster never writes MidlevelResume/ModeResumes
    /// keys again; the legacy in-memory properties are kept only so an old roster can be read
    /// and migrated once (MigrateLegacyResumesFromRoster).</summary>
    private static string Serialize(ProfileDatabase database)
    {
        var sanitized = new ProfileDatabase
        {
            Version = database.Version,
            Current = database.Current,
            NextProfileId = database.NextProfileId,
            NextUseSeq = database.NextUseSeq,
            Profiles = database.Profiles.Select(record =>
            {
                var copy = record.Clone();
                copy.MidlevelResume = null;
                copy.ModeResumes = null;
                return copy;
            }).ToList(),
        };
        return JsonSerializer.Serialize(sanitized, Options);
    }

    /// <summary>v1.2.5 v1125-runtime-state: copies any legacy MidlevelResume/ModeResumes fields
    /// found in a roster read from disk into LevelResumeStore, then clears them from every
    /// in-memory record. Returns true when the roster must be rewritten without those keys.
    /// Existing slots in the new resume file are newer and are never overwritten.</summary>
    private static bool MigrateLegacyResumesFromRoster(ProfileDatabase database)
    {
        var found = false;
        foreach (var record in database.Profiles)
        {
            if (record == null) continue;
            var adventure = record.MidlevelResume;
            var modes = CloneModeResumeMap(record.ModeResumes);
            if (adventure == null && (modes == null || modes.Count == 0)) continue;
            found = true;
            LevelResumeStore.MigrateLegacy(record.Id, record.Name, adventure, modes);
            record.MidlevelResume = null;
            record.ModeResumes = null;
        }
        return found;
    }

    /// <summary>Resume APIs migrate any legacy roster fields once before touching the store.</summary>
    private static void EnsureLegacyResumesMigrated()
    {
        var path = ProjectSettings.GlobalizePath(ProfilePath);
        if (!File.Exists(path)) return;
        try
        {
            var text = File.ReadAllText(path);
            if (text.IndexOf("\"MidlevelResume\"", StringComparison.OrdinalIgnoreCase) < 0 &&
                text.IndexOf("\"ModeResumes\"", StringComparison.OrdinalIgnoreCase) < 0)
                return;
        }
        catch
        {
            return;
        }
        var database = ReadNormalizedDatabase(path, out _);
        if (MigrateLegacyResumesFromRoster(database))
            WriteDatabase(path, database);
    }

    private static void WriteDatabase(string path, ProfileDatabase database)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);
        var json = Serialize(database);
        var temporary = path + ".tmp";
        File.WriteAllText(temporary, json);
        File.Move(temporary, path, overwrite: true);
    }

    private static ProfileDatabase ReadNormalizedDatabase(string path, out bool dirty)
    {
        var database = ReadDatabase(path, out dirty, out _);
        NormalizeDatabase(database, StartupLanguage.Normalize(StartupLanguage.DetectOsLanguage()), ref dirty);
        return database;
    }

    private static ProfileDatabase ReadDatabaseForWrite(string path)
    {
        return ReadDatabase(path, out _, out _);
    }

    /// <summary>Reads the roster (or migrates a legacy single-profile file). Never throws.</summary>
    private static ProfileDatabase ReadDatabase(string path, out bool dirty, out bool migratedLegacy)
    {
        dirty = false;
        migratedLegacy = false;
        if (!File.Exists(path))
            return new ProfileDatabase();
        try
        {
            var text = File.ReadAllText(path);
            using var document = JsonDocument.Parse(text);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                throw new JsonException("profile root is not a JSON object");
            var isRoster = false;
            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (property.Name.Equals("Profiles", StringComparison.OrdinalIgnoreCase))
                {
                    isRoster = true;
                    break;
                }
            }
            if (isRoster)
            {
                var database = JsonSerializer.Deserialize<ProfileDatabase>(text, Options) ?? new ProfileDatabase();
                database.Profiles ??= new List<UserProfile>();
                return database;
            }
            // Legacy single-profile profile.json {Name, Language, Level, Unlocks, AdventureFinished}.
            var legacy = JsonSerializer.Deserialize<UserProfile>(text, Options) ?? new UserProfile();
            dirty = true;
            migratedLegacy = true;
            return new ProfileDatabase
            {
                Version = DatabaseVersion,
                Current = legacy.Name,
                NextProfileId = 1,
                NextUseSeq = 1,
                Profiles = new List<UserProfile> { legacy },
            };
        }
        catch (Exception exception)
        {
            GD.PushWarning($"PROFILE invalid, treating roster as empty: {exception.Message}");
            return new ProfileDatabase();
        }
    }

    private static void NormalizeDatabase(ProfileDatabase database, string detectedLanguage, ref bool changed)
    {
        if (database.Version != DatabaseVersion)
        {
            database.Version = DatabaseVersion;
            changed = true;
        }
        if (database.Profiles == null)
        {
            database.Profiles = new List<UserProfile>();
            changed = true;
        }

        var unique = new List<UserProfile>();
        var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var profile in database.Profiles)
        {
            if (profile == null)
            {
                changed = true;
                continue;
            }
            NormalizeProfile(profile, detectedLanguage, ref changed);
            if (!seenNames.Add(profile.Name))
            {
                GD.PushWarning($"PROFILE duplicate name '{profile.Name}' in roster ignored");
                changed = true;
                continue;
            }
            unique.Add(profile);
        }
        if (unique.Count != database.Profiles.Count)
            changed = true;
        // std::map<std::string, PlayerInfo, StringLessNoCase>: alphabetical roster order.
        unique.Sort(CompareProfiles);
        for (var i = 0; i < unique.Count; i++)
        {
            if (!ReferenceEquals(unique[i], database.Profiles[i]))
            {
                changed = true;
                break;
            }
        }
        database.Profiles = unique;

        var maximumId = 0;
        var maximumSeq = 0;
        var usedIds = new HashSet<int>();
        var usedSeq = new HashSet<int>();
        foreach (var profile in database.Profiles)
        {
            if (profile.Id > 0 && usedIds.Add(profile.Id))
                maximumId = Math.Max(maximumId, profile.Id);
            else
            {
                profile.Id = 0;
                changed = true;
            }
            if (profile.UseSeq > 0 && usedSeq.Add(profile.UseSeq))
                maximumSeq = Math.Max(maximumSeq, profile.UseSeq);
            else
            {
                profile.UseSeq = 0;
                changed = true;
            }
        }
        foreach (var profile in database.Profiles)
        {
            if (profile.Id == 0)
            {
                profile.Id = ++maximumId;
                changed = true;
            }
            if (profile.UseSeq == 0)
            {
                profile.UseSeq = ++maximumSeq;
                changed = true;
            }
        }
        if (database.NextProfileId <= maximumId)
        {
            database.NextProfileId = maximumId + 1;
            changed = true;
        }
        if (database.NextUseSeq <= maximumSeq)
        {
            database.NextUseSeq = maximumSeq + 1;
            changed = true;
        }

        // v1.0.8 Zen Garden: ids are final above, so the one-time legacy RNG seed can include
        // the stable profile id. A non-null ZenGarden is the migration sentinel; state repair
        // is a separate pure pass and does not touch any non-Zen profile field.
        foreach (var profile in database.Profiles)
        {
            var migration = ZenGardenMigration.Apply(profile);
            if (migration.StateCreated || migration.ClearLegacyCounters || migration.StorePurchasesChanged)
                changed = true;
            var zenReport = ZenGardenProfiles.Normalize(profile);
            if (zenReport.Changed)
                changed = true;
            if (zenReport.Diagnostics.Count > 0)
            {
                GD.PushWarning($"ZENGARDEN normalized profile={profile.Name} {zenReport.Summary}");
                foreach (var diagnostic in zenReport.Diagnostics)
                    GD.PushWarning($"ZENGARDEN {diagnostic}");
            }
        }

        if (database.Profiles.Count == 0)
        {
            if (!string.IsNullOrEmpty(database.Current))
            {
                database.Current = string.Empty;
                changed = true;
            }
        }
        else
        {
            var current = FindByName(database, database.Current);
            if (current == null)
            {
                // Original startup: CurUser missing/unknown -> GetAnyProfile() = first roster entry.
                database.Current = database.Profiles[0].Name;
                changed = true;
            }
            else if (!string.Equals(current.Name, database.Current, StringComparison.Ordinal))
            {
                database.Current = current.Name;
                changed = true;
            }
        }
    }

    private static void NormalizeProfile(UserProfile profile, string detectedLanguage, ref bool changed)
    {
        if (profile.Unlocks == null)
        {
            profile.Unlocks = new List<string>();
            changed = true;
        }
        var language = StartupLanguage.Normalize(
            string.IsNullOrWhiteSpace(profile.Language) ? detectedLanguage : profile.Language);
        if (!string.Equals(language, profile.Language, StringComparison.Ordinal))
        {
            profile.Language = language;
            changed = true;
        }
        var name = SanitizeName(profile.Name, "stored profile");
        if (!string.Equals(name, profile.Name, StringComparison.Ordinal))
        {
            profile.Name = name;
            changed = true;
        }
        var level = Mathf.Clamp(profile.Level, 1, 50);
        if (level != profile.Level)
        {
            profile.Level = level;
            changed = true;
        }
        var purchases = Mathf.Clamp(profile.Purchases, 0, SeedChooserPolicy.MaxPurchasedSlots);
        if (purchases != profile.Purchases)
        {
            profile.Purchases = purchases;
            changed = true;
        }
        var coins = CoinRules.ClampWallet(profile.Coins);
        if (coins != profile.Coins)
        {
            profile.Coins = coins;
            changed = true;
        }
        var earnedTotal = Math.Max(0L, profile.CoinsEarnedTotal);
        if (earnedTotal < coins)
            earnedTotal = coins;
        if (earnedTotal != profile.CoinsEarnedTotal)
        {
            profile.CoinsEarnedTotal = earnedTotal;
            changed = true;
        }
        var declinedUpgrades = Math.Max(0, profile.DidntPurchasePacketUpgrade);
        if (declinedUpgrades != profile.DidntPurchasePacketUpgrade)
        {
            profile.DidntPurchasePacketUpgrade = declinedUpgrades;
            changed = true;
        }
        if (profile.StorePurchases == null)
        {
            profile.StorePurchases = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            changed = true;
        }
        else
        {
            var normalizedStore = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var pair in profile.StorePurchases)
            {
                if (string.IsNullOrWhiteSpace(pair.Key))
                {
                    changed = true;
                    continue;
                }
                var key = pair.Key.Trim().ToUpperInvariant();
                if (!string.Equals(key, pair.Key, StringComparison.Ordinal))
                    changed = true;
                if (pair.Value <= 0)
                {
                    changed = true;
                    continue;
                }
                if (normalizedStore.TryGetValue(key, out var existing) && existing != pair.Value)
                {
                    normalizedStore[key] = Math.Max(existing, pair.Value);
                    changed = true;
                }
                else
                {
                    normalizedStore[key] = pair.Value;
                }
            }
            if (normalizedStore.Count != profile.StorePurchases.Count ||
                normalizedStore.Any(pair => !profile.StorePurchases.TryGetValue(pair.Key, out var raw) || raw != pair.Value))
                changed = true;
            profile.StorePurchases = normalizedStore;
        }
        // R165 rare Yeti counter (LawnApp::CanSpawnYetis). Clamp negatives; an old profile that
        // only has AdventureFinished=true counts as at least one cleared adventure (old JSON
        // lacks AdventureClears -> 0).
        var adventureClears = Math.Max(0, profile.AdventureClears);
        if (profile.AdventureFinished && adventureClears < 1)
            adventureClears = 1;
        if (adventureClears != profile.AdventureClears)
        {
            profile.AdventureClears = adventureClears;
            changed = true;
        }
        // R166 mode unlock flags: promote old R165 Unlocks tokens (MINIGAMES / PUZZLE / SURVIVAL ...)
        // into the dedicated bool flags; fresh profiles stay locked. AdventureFinished is read
        // separately by ModeUnlockRules.IsModeUnlocked (HasFinishedAdventure opens all three).
        if (ModeUnlockRules.PromoteLegacyUnlockTokens(profile))
            changed = true;
        // R165 ChallengeScreen records: null from an older save -> empty map; keys trimmed and
        // case-insensitively merged with max(); negative / zero entries are dropped.
        if (profile.ChallengeRecords == null)
        {
            profile.ChallengeRecords = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            changed = true;
        }
        else
        {
            var normalizedRecords = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var pair in profile.ChallengeRecords)
            {
                if (string.IsNullOrWhiteSpace(pair.Key))
                {
                    changed = true;
                    continue;
                }
                var recordKey = pair.Key.Trim();
                var recordValue = Math.Max(0, pair.Value);
                if (recordValue <= 0)
                {
                    changed = true;
                    continue;
                }
                if (!string.Equals(recordKey, pair.Key, StringComparison.Ordinal))
                    changed = true;
                if (normalizedRecords.TryGetValue(recordKey, out var existingRecord) && existingRecord != recordValue)
                {
                    normalizedRecords[recordKey] = Math.Max(existingRecord, recordValue);
                    changed = true;
                }
                else
                {
                    normalizedRecords[recordKey] = recordValue;
                }
            }
            if (normalizedRecords.Count != profile.ChallengeRecords.Count ||
                normalizedRecords.Any(pair => !profile.ChallengeRecords.TryGetValue(pair.Key, out var rawRecord) || rawRecord != pair.Value))
                changed = true;
            profile.ChallengeRecords = normalizedRecords;
        }
        if (ZenGardenProfiles.EnsureTreeOfWisdomRecordForPurchasedTree(profile)) changed = true;
        // r67-almanac persistent seen sets. Null from legacy JSON -> empty list; trim + de-dupe
        // case-insensitively. Nothing else in the profile (Coins/Unlocks/Purchases) is touched.
        if (profile.SeenPlants == null) { profile.SeenPlants = new List<string>(); changed = true; }
        if (profile.SeenZombies == null) { profile.SeenZombies = new List<string>(); changed = true; }
        if (NormalizeTokenList(profile.SeenPlants)) changed = true;
        if (NormalizeTokenList(profile.SeenZombies)) changed = true;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var cleaned = new List<string>();
        foreach (var unlock in profile.Unlocks)
        {
            if (!string.IsNullOrWhiteSpace(unlock) && seen.Add(unlock))
                cleaned.Add(unlock);
        }
        if (cleaned.Count != profile.Unlocks.Count)
        {
            profile.Unlocks = cleaned;
            changed = true;
        }
        if (profile.MidlevelResume != null && !profile.MidlevelResume.IsValid)
        {
            profile.MidlevelResume = null;
            changed = true;
        }
        else if (profile.MidlevelResume != null)
        {
            var trimmed = profile.MidlevelResume.LevelId.Trim();
            if (!string.Equals(trimmed, profile.MidlevelResume.LevelId, StringComparison.Ordinal))
            {
                profile.MidlevelResume.LevelId = trimmed;
                changed = true;
            }
        }
        if (profile.ModeResumes != null)
        {
            var cleanedModes = new Dictionary<string, MidlevelResume>(StringComparer.OrdinalIgnoreCase);
            foreach (var pair in profile.ModeResumes)
            {
                var key = (pair.Key ?? string.Empty).Trim();
                var slot = pair.Value;
                if (key.Length == 0 || slot == null || !slot.IsValid)
                {
                    changed = true;
                    continue;
                }
                var trimmedLevel = slot.LevelId.Trim();
                if (!string.Equals(trimmedLevel, slot.LevelId, StringComparison.Ordinal))
                {
                    slot.LevelId = trimmedLevel;
                    changed = true;
                }
                if (!string.Equals(trimmedLevel, key, StringComparison.OrdinalIgnoreCase) ||
                    cleanedModes.ContainsKey(key))
                {
                    changed = true;
                    continue;
                }
                cleanedModes[key] = slot;
            }
            if (cleanedModes.Count != profile.ModeResumes.Count)
                changed = true;
            profile.ModeResumes = cleanedModes.Count == 0 ? null : cleanedModes;
        }
        // r141 magic taco flag: a cleared flag carries no target; a raised flag from an old or
        // hand-written save without a target targets the profile's current next level (the
        // original mLevel == 35 check where 35 is data derived from 4-4's next ordinal).
        if (!profile.NeedsMagicTacoReward)
        {
            if (profile.MagicTacoRewardLevel != 0)
            {
                profile.MagicTacoRewardLevel = 0;
                changed = true;
            }
        }
        else if (profile.MagicTacoRewardLevel is <= 0 or > 50)
        {
            profile.MagicTacoRewardLevel = profile.Level;
            changed = true;
        }
        // R151: drop target if history no longer contains an IMITATER or target is whitespace.
        if (profile.LastSeedChoice == null || !profile.LastSeedChoice.Contains("IMITATER", StringComparer.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(profile.LastImitaterTargetId))
        { if (profile.LastImitaterTargetId != null) { profile.LastImitaterTargetId = null; changed = true; } }
        else { var nt = profile.LastImitaterTargetId.Trim().ToUpperInvariant(); if (nt != profile.LastImitaterTargetId) { profile.LastImitaterTargetId = nt; changed = true; } }
        // r123 “重选上次卡牌”: optional list; empty/whitespace-only is the same as no history.
        if (profile.LastSeedChoice != null)
        {
            var normalizedLast = SeedChooserMemory.Normalize(profile.LastSeedChoice);
            if (normalizedLast.Count == 0)
            {
                profile.LastSeedChoice = null;
                changed = true;
            }
            else if (profile.LastSeedChoice.Count != normalizedLast.Count ||
                     !profile.LastSeedChoice.SequenceEqual(normalizedLast, StringComparer.Ordinal))
            {
                profile.LastSeedChoice = normalizedLast;
                changed = true;
            }
        }
    }

    private static int CompareProfiles(UserProfile left, UserProfile right) =>
        StringComparer.OrdinalIgnoreCase.Compare(left.Name, right.Name);

    private static UserProfile? FindByName(ProfileDatabase database, string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return null;
        return database.Profiles.FirstOrDefault(profile =>
            profile.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
    }

    private static int FindRecordIndex(ProfileDatabase database, UserProfile profile)
    {
        if (profile.Id > 0)
        {
            var byId = database.Profiles.FindIndex(candidate => candidate.Id == profile.Id);
            if (byId >= 0)
                return byId;
            return -1;
        }
        return database.Profiles.FindIndex(candidate =>
            candidate.Name.Equals(profile.Name, StringComparison.OrdinalIgnoreCase));
    }

    private static UserProfile? FindRecord(ProfileDatabase database, UserProfile profile)
    {
        var index = FindRecordIndex(database, profile);
        return index >= 0 ? database.Profiles[index] : null;
    }

    // ------------------------------------------------------- R165 ChallengeScreen records

    /// <summary>Read the profile's ChallengeScreen record for a levelId (0 when absent).</summary>
    public static int GetChallengeRecord(UserProfile? profile, string? levelId)
    {
        if (profile?.ChallengeRecords == null || string.IsNullOrWhiteSpace(levelId))
            return 0;
        return ChallengeMenuCatalog.TryGetRecord(profile.ChallengeRecords, levelId, out var value) ? value : 0;
    }

    /// <summary>
    /// R165 mode runtimes: record a ChallengeScreen result on the CURRENT on-disk profile.
    /// Maximum keeps the best (survival flags / endless streak); Add increments (win count).
    /// Loads the latest profile then saves, so a stale caller snapshot cannot clobber other
    /// fields. Returns the resulting stored value.
    /// </summary>
    public static int RecordChallenge(string levelId, int value, ChallengeRecordUpdate update = ChallengeRecordUpdate.Maximum)
    {
        if (string.IsNullOrWhiteSpace(levelId))
            return 0;
        var profile = LoadOrCreate();
        var result = ApplyChallengeRecord(profile, levelId!, value, update);
        Save(profile);
        GD.Print($"PROFILE challenge_record key={levelId} value={result} update={update}");
        return result;
    }

    /// <summary>Same update on an already loaded profile object; caller calls Save(profile).</summary>
    public static int ApplyChallengeRecord(UserProfile profile, string levelId, int value, ChallengeRecordUpdate update = ChallengeRecordUpdate.Maximum)
    {
        if (profile == null) throw new ArgumentNullException(nameof(profile));
        var key = levelId?.Trim() ?? string.Empty;
        if (key.Length == 0) return 0;
        profile.ChallengeRecords ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var current = ChallengeMenuCatalog.TryGetRecord(profile.ChallengeRecords, key, out var existing) ? existing : 0;
        var next = update == ChallengeRecordUpdate.Add ? current + Math.Max(0, value) : Math.Max(current, value);
        next = Math.Max(0, next);
        // Remove differently-cased duplicates so the map has one canonical key.
        var stale = new List<string>();
        foreach (var pair in profile.ChallengeRecords)
            if (!string.Equals(pair.Key, key, StringComparison.Ordinal) && string.Equals(pair.Key, key, StringComparison.OrdinalIgnoreCase))
                stale.Add(pair.Key);
        foreach (var duplicate in stale) profile.ChallengeRecords.Remove(duplicate);
        if (next <= 0) profile.ChallengeRecords.Remove(key);
        else profile.ChallengeRecords[key] = next;
        return next;
    }
}

/// <summary>How RecordChallenge combines the new value with the stored record.</summary>
public enum ChallengeRecordUpdate
{
    Maximum,
    Add,
}
