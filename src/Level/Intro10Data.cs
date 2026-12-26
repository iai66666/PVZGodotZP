using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;

namespace PVZGodotZP.Level;

/// <summary>
/// 1-0 原版固定泳池 diorama 的唯一数据源（src/Data/Intro/1-0.json，schemaVersion 3）。
/// R145: all original 28 plants / 16 zombies are now real actors in exact source
/// CutScene::LoadIntroBoard call order (no deferred leftovers); cutscene endMs hands to
/// ADVENTURE(1-1). No cards/sun/playable mode/free placement.
/// </summary>
public sealed class Intro10Definition
{
    public const string DataPath = "res://src/Data/Intro/1-0.json";

    public int SchemaVersion { get; set; }
    public string Id { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public LevelTerrainDefinition Terrain { get; set; } = new();
    public string Background { get; set; } = string.Empty;
    public Intro10PresentationData Presentation { get; set; } = new();
    public Intro10TimelineData Intro { get; set; } = new();
    public List<Intro10PlantPlacement> Plants { get; set; } = new();
    public List<Intro10ZombiePlacement> Zombies { get; set; } = new();
    public Intro10DeferredData Deferred { get; set; } = new();
    public string NextLevel { get; set; } = string.Empty;
    public Intro10SourceData Source { get; set; } = new();

    public TerrainKind TerrainKind
    {
        get
        {
            if (Enum.TryParse<TerrainKind>(Terrain.Kind, ignoreCase: true, out var kind))
                return kind;
            return Core.TerrainKind.Pool;
        }
    }

    public int Rows => Terrain.Rows > 0 ? Terrain.Rows : BoardGeometry.RowsFor(TerrainKind);

    public static Intro10Definition Load(string? path = null)
    {
        path ??= DataPath;
        string json;
        if (path.StartsWith("res://", StringComparison.OrdinalIgnoreCase))
        {
            if (Godot.FileAccess.FileExists(path))
                json = Godot.FileAccess.GetFileAsString(path);
            else
            {
                var global = ProjectSettings.GlobalizePath(path);
                if (!File.Exists(global))
                    throw new FileNotFoundException("1-0 data missing", path);
                json = File.ReadAllText(global);
            }
        }
        else
        {
            json = File.ReadAllText(path);
        }

        if (string.IsNullOrWhiteSpace(json))
            throw new InvalidDataException("1-0 data is empty: " + path);
        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
        };
        var data = JsonSerializer.Deserialize<Intro10Definition>(json, options)
                   ?? throw new InvalidDataException("1-0 data parse returned null");
        var problems = data.Validate();
        if (problems.Count > 0)
            throw new InvalidDataException("1-0 data invalid: " + string.Join("; ", problems));
        return data;
    }

    public List<string> Validate()
    {
        var problems = new List<string>();
        if (SchemaVersion != 3)
            problems.Add($"schemaVersion must be 3 (got {SchemaVersion})");
        if (!string.Equals(Id, "1-0", StringComparison.Ordinal))
            problems.Add($"id must be 1-0 (got '{Id}')");
        if (!string.Equals(Type, "intro", StringComparison.OrdinalIgnoreCase))
            problems.Add($"type must be intro (got '{Type}')");
        if (!Enum.TryParse<TerrainKind>(Terrain.Kind, ignoreCase: true, out var terrain) || terrain != Core.TerrainKind.Pool)
            problems.Add($"terrain.kind must be pool (got '{Terrain.Kind}')");
        if (Rows != 6)
            problems.Add($"1-0 pool board needs 6 rows (got {Rows})");
        if (string.IsNullOrWhiteSpace(Background))
            problems.Add("background is required");
        if (Presentation.BackgroundOffsetX != -220)
            problems.Add($"presentation.backgroundOffsetX must be -220 for the measured 1-0 board (got {Presentation.BackgroundOffsetX})");
        if (Presentation.PoolWidth <= 0 || Presentation.PoolHeight <= 0)
            problems.Add("presentation pool size must be positive");
        if (Plants.Count == 0)
            problems.Add("plants must not be empty");
        if (Zombies.Count == 0)
            problems.Add("zombies must not be empty");

        var seenCells = new HashSet<(int X, int Y)>();
        var seenLily = new HashSet<(int X, int Y)>();
        foreach (var plant in Plants)
        {
            var expected = ActorIdForPlantNative(plant.Native);
            if (expected.Length == 0)
                problems.Add($"plant native '{plant.Native}' is not in the 1-0 native map");
            else if (!string.Equals(plant.ActorId, expected, StringComparison.Ordinal))
                problems.Add($"plant native '{plant.Native}' must map to actor '{expected}' (got '{plant.ActorId}')");
            if (plant.GridX is < 0 or >= BoardGeometry.Columns || plant.GridY < 0 || plant.GridY >= Rows)
                problems.Add($"plant cell ({plant.GridX},{plant.GridY}) out of bounds");
            if (string.Equals(plant.Native, "LILYPAD", StringComparison.Ordinal))
            {
                if (!seenLily.Add((plant.GridX, plant.GridY)))
                    problems.Add($"duplicate lilypad cell ({plant.GridX},{plant.GridY})");
            }
            else if (!seenCells.Add((plant.GridX, plant.GridY)))
                problems.Add($"duplicate land plant cell ({plant.GridX},{plant.GridY})");
        }
        foreach (var zombie in Zombies)
        {
            var expected = ActorIdForZombieNative(zombie.Native);
            if (expected.Length == 0)
                problems.Add($"zombie native '{zombie.Native}' is not in the 1-0 native map");
            else if (!string.Equals(zombie.ActorId, expected, StringComparison.Ordinal))
                problems.Add($"zombie native '{zombie.Native}' must map to actor '{expected}' (got '{zombie.ActorId}')");
            if (zombie.Row < 0 || zombie.Row >= Rows)
                problems.Add($"zombie row {zombie.Row} out of bounds");
            if (zombie.X < 0f || zombie.X > 1100f)
                problems.Add($"zombie x {zombie.X} out of bounds");
        }
        foreach (var pending in Deferred.Plants)
        {
            if (string.IsNullOrWhiteSpace(pending.Native) || pending.GridX < 0 || pending.GridX >= BoardGeometry.Columns ||
                pending.GridY < 0 || pending.GridY >= Rows)
                problems.Add($"deferred plant '{pending.Native}' at ({pending.GridX},{pending.GridY}) is invalid");
        }
        foreach (var pending in Deferred.Zombies)
        {
            if (string.IsNullOrWhiteSpace(pending.Native) || pending.Row < 0 || pending.Row >= Rows || pending.X < 0f || pending.X > 1100f)
                problems.Add($"deferred zombie '{pending.Native}' at ({pending.X},{pending.Row}) is invalid");
        }

        if (Plants.Count != 28 || Zombies.Count != 16)
            problems.Add($"full native prelude must be 28 plants / 16 zombies (got {Plants.Count}/{Zombies.Count})");
        if (Deferred.Plants.Count != 0 || Deferred.Zombies.Count != 0)
            problems.Add($"R145 has no deferred native entries (got {Deferred.Plants.Count}/{Deferred.Zombies.Count})");
        if (NativePlantCount != 28 || NativeZombieCount != 16)
            problems.Add($"native source totals must be 28 plants / 16 zombies (got {NativePlantCount}/{NativeZombieCount})");
        if (Source.NativePlants != NativePlantCount || Source.NativeZombies != NativeZombieCount)
            problems.Add("source.nativePlants/nativeZombies must match the active totals");
        if (!Source.Fidelity.StartsWith("full-native", StringComparison.Ordinal))
            problems.Add("source.fidelity must mark the complete native 28/16 board");
        var expectedActors = Plants.Select(p => p.ActorId).Concat(Zombies.Select(z => z.ActorId)).Distinct().OrderBy(x => x).ToArray();
        if (Source.ImplementedActors.Count == 0 || !Source.ImplementedActors.OrderBy(x => x).SequenceEqual(expectedActors))
            problems.Add("source.implementedActors must list every active actor type used by the full 1-0 board");

        // 原版 CutScene::UpdateIntro 精确常量（source-r16 A 级）：mCutsceneTime 每 100Hz Update +10。
        // t==10 LoadIntroBoard(+100 次 Board::Update 预更新，时间仍在 10)；1000-4590 presents；
        // 5500-5900 logo 5->1；pan 5890->11890 (+100 -> -100)；5900 flash；10690 SIREN；
        // 10890->11890 fade to black；>11890 纯黑但继续模拟；13890 PreNewGame(ADVENTURE,false)。
        if (Intro.BoardLoadMs != 10)
            problems.Add($"intro.boardLoadMs must be the original 10 (got {Intro.BoardLoadMs})");
        if (Intro.PreUpdateTicks != 100)
            problems.Add($"intro.preUpdateTicks must be the original 100 (got {Intro.PreUpdateTicks})");
        if (Intro.PresentsStartMs != 1000 || Intro.PresentsFadeInEndMs != 1300 ||
            Intro.PresentsFadeOutStartMs != 4290 || Intro.PresentsFadeOutEndMs != 4590)
            problems.Add("intro presents timing must be original 1000/1300/4290/4590");
        if (Intro.LogoStartMs != 5500 || Intro.LogoEndMs != 5900 || Intro.BoardVisibleMs != 5900 || Intro.FlashMs != 5900)
            problems.Add("intro logo/boardVisible/flash timing must be original 5500/5900/5900/5900");
        if (Intro.PanStartMs != 5890 || Intro.PanEndMs != 11890 || Intro.FadeOutEndMs != 11890)
            problems.Add("intro pan/fadeOutEnd timing must be original 5890/11890/11890");
        if (Intro.SirenMs != 10690 || Intro.FadeOutStartMs != 10890)
            problems.Add("intro siren/fade timing must be original 10690/10890");
        if (Intro.BoardXFrom != 100f || Intro.BoardXTo != -100f)
            problems.Add("intro board pan must be original +100 -> -100");
        if (Intro.EndMs != 13890)
            problems.Add($"intro.endMs must be the original 13890 (got {Intro.EndMs})");
        if (string.IsNullOrWhiteSpace(NextLevel) || !string.Equals(NextLevel, "1-1", StringComparison.Ordinal))
            problems.Add($"nextLevel must be 1-1 (got '{NextLevel}')");
        return problems;
    }

    public int NativePlantCount => Plants.Count + Deferred.Plants.Count;
    public int NativeZombieCount => Zombies.Count + Deferred.Zombies.Count;

    /// <summary>R145: source 1-0 native SeedType names -> implemented actor definitions.</summary>
    public static string ActorIdForPlantNative(string native) => native switch
    {
        "PEASHOOTER" => "P_01",
        "SUNFLOWER" => "P_02",
        "LILYPAD" => "P_17",
        "THREEPEATER" => "P_19",
        "SPIKEWEED" => "P_22",
        "TORCHWOOD" => "P_23",
        _ => string.Empty,
    };

    public static string ActorIdForZombieNative(string native) => native switch
    {
        "NORMAL" => "Z_01",
        "TRAFFIC_CONE" => "Z_02",
        "PAIL" => "Z_03",
        "FOOTBALL" => "Z_08",
        "SNORKEL" => "Z_12",
        "CATAPULT" => "Z_23",
        _ => string.Empty,
    };
}

public sealed class Intro10PresentationData
{
    public string Background { get; set; } = string.Empty;
    public int BackgroundOffsetX { get; set; } = -220;
    public int BackgroundOffsetY { get; set; }
    public string PoolImage { get; set; } = string.Empty;
    public float PoolX { get; set; } = 27f;
    public float PoolY { get; set; } = 282f;
    public int PoolWidth { get; set; } = 720;
    public int PoolHeight { get; set; } = 159;
}

/// <summary>
/// 原版 CutScene::UpdateIntro / DrawIntro 的精确时间轴（source-r16 A 级零售常量）。
/// mCutsceneTime 以 10ms 为单位：100Hz 每次逻辑 Update 加 10（13890 = 13.89s = 1389 次 Update）。
/// 全部来自原版，不是参考录屏 remap。
/// </summary>
public sealed class Intro10TimelineData
{
    /// <summary>t==10：LoadIntroBoard（28/16 固定表 + 100 次 Board::Update 预更新，时间停在 10）。</summary>
    public int BoardLoadMs { get; set; } = 10;
    public int PreUpdateTicks { get; set; } = 100;
    public int PresentsStartMs { get; set; } = 1000;
    public int PresentsFadeInEndMs { get; set; } = 1300;
    public int PresentsFadeOutStartMs { get; set; } = 4290;
    public int PresentsFadeOutEndMs { get; set; } = 4590;
    public int LogoStartMs { get; set; } = 5500;
    public int LogoEndMs { get; set; } = 5900;
    /// <summary>t&gt;5890 起画面不再是纯黑；5900 是第一个非黑/有棋盘与 flash 的采样点。</summary>
    public int BoardVisibleMs { get; set; } = 5900;
    public int FlashMs { get; set; } = 5900;
    public int PanStartMs { get; set; } = 5890;
    public int PanEndMs { get; set; } = 11890;
    public int SirenMs { get; set; } = 10690;
    public int FadeOutStartMs { get; set; } = 10890;
    public int FadeOutEndMs { get; set; } = 11890;
    public float BoardXFrom { get; set; } = 100f;
    public float BoardXTo { get; set; } = -100f;
    /// <summary>CutScene TimeIntro_End：13890 → PreNewGame(GAMEMODE_ADVENTURE,false)，新开 1-1。</summary>
    public int EndMs { get; set; } = 13890;
}

public sealed class Intro10PlantPlacement
{
    public string ActorId { get; set; } = "P_01";
    public string Native { get; set; } = "PEASHOOTER";
    public int GridX { get; set; }
    public int GridY { get; set; }
}

public sealed class Intro10ZombiePlacement
{
    public string ActorId { get; set; } = "Z_01";
    public string Native { get; set; } = "NORMAL";
    public float X { get; set; }
    public int Row { get; set; }
}

public sealed class Intro10DeferredData
{
    public List<Intro10DeferredPlant> Plants { get; set; } = new();
    public List<Intro10DeferredZombie> Zombies { get; set; } = new();
}

public sealed class Intro10DeferredPlant
{
    public string Native { get; set; } = string.Empty;
    public int GridX { get; set; }
    public int GridY { get; set; }
}

public sealed class Intro10DeferredZombie
{
    public string Native { get; set; } = string.Empty;
    public float X { get; set; }
    public int Row { get; set; }
}

public sealed class Intro10SourceData
{
    public string Ref { get; set; } = string.Empty;
    public int NativePlants { get; set; }
    public int NativeZombies { get; set; }
    public List<string> ImplementedActors { get; set; } = new();
    /// <summary>R145: complete native 28/16 board; all actors instantiate in source order.</summary>
    public string Fidelity { get; set; } = "full-native";
}
