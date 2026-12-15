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
/// 1-0 特殊可玩过场的唯一数据源（src/Data/Intro/1-0.json，schemaVersion 2）。
/// 原版 LoadIntroBoard 的 28 株 / 16 只中只实例化已实现的 P_01 / Z_01；其余原版条目保留在 deferred。
/// </summary>
public sealed class Intro10Definition
{
    public const string DataPath = "res://src/Data/Intro/1-0.json";

    public int SchemaVersion { get; set; }
    public string Id { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public LevelTerrainDefinition Terrain { get; set; } = new();
    public int StartingSun { get; set; }
    public string Background { get; set; } = string.Empty;
    public Intro10PresentationData Presentation { get; set; } = new();
    public Intro10TimelineData Intro { get; set; } = new();
    public List<Intro10PlantPlacement> Plants { get; set; } = new();
    public List<Intro10ZombiePlacement> Zombies { get; set; } = new();
    public Intro10DeferredData Deferred { get; set; } = new();
    public Intro10PlayableData Playable { get; set; } = new();
    public string NextLevel { get; set; } = string.Empty;
    public List<string> AllowedZombies { get; set; } = new();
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
        if (SchemaVersion != 2)
            problems.Add($"schemaVersion must be 2 (got {SchemaVersion})");
        if (!string.Equals(Id, "1-0", StringComparison.Ordinal))
            problems.Add($"id must be 1-0 (got '{Id}')");
        if (!string.Equals(Type, "intro", StringComparison.OrdinalIgnoreCase))
            problems.Add($"type must be intro (got '{Type}')");
        if (!Enum.TryParse<TerrainKind>(Terrain.Kind, ignoreCase: true, out var terrain) || terrain != Core.TerrainKind.Pool)
            problems.Add($"terrain.kind must be pool (got '{Terrain.Kind}')");
        if (Rows != 6)
            problems.Add($"1-0 pool board needs 6 rows (got {Rows})");
        if (StartingSun < 0)
            problems.Add("startingSun must be >= 0");
        if (string.IsNullOrWhiteSpace(Background))
            problems.Add("background is required");
        if (Presentation.BackgroundOffsetX != -220)
            problems.Add($"presentation.backgroundOffsetX must be -220 for the measured 1-0 board (got {Presentation.BackgroundOffsetX})");
        if (Plants.Count == 0)
            problems.Add("plants must not be empty");
        if (Zombies.Count == 0)
            problems.Add("zombies must not be empty");

        var seenCells = new HashSet<(int X, int Y)>();
        foreach (var plant in Plants)
        {
            if (!string.Equals(plant.ActorId, "P_01", StringComparison.Ordinal))
                problems.Add($"plant actor '{plant.ActorId}' is not implemented for r15 1-0 (only P_01)");
            if (plant.GridX is < 0 or >= BoardGeometry.Columns || plant.GridY < 0 || plant.GridY >= Rows)
                problems.Add($"plant cell ({plant.GridX},{plant.GridY}) out of bounds");
            if (!seenCells.Add((plant.GridX, plant.GridY)))
                problems.Add($"duplicate plant cell ({plant.GridX},{plant.GridY})");
        }
        foreach (var zombie in Zombies)
        {
            if (!string.Equals(zombie.ActorId, "Z_01", StringComparison.Ordinal))
                problems.Add($"zombie actor '{zombie.ActorId}' is not implemented for r15 1-0 (only Z_01)");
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

        if (Intro.BoardLoadMs < 0)
            problems.Add("intro.boardLoadMs must be >= 0");
        if (Intro.BoardVisibleMs < 0 || Intro.BoardVisibleMs >= Intro.PlayableStartMs)
            problems.Add("intro.boardVisibleMs must be before intro.playableStartMs");
        if (Intro.PanStartMs < 0 || Intro.PanEndMs <= Intro.PanStartMs || Intro.PanEndMs > Intro.PlayableStartMs)
            problems.Add("intro pan range is invalid");
        if (Intro.PlayableStartMs <= 0)
            problems.Add("intro.playableStartMs must be > 0");
        if (Intro.PreUpdateTicks < 0)
            problems.Add("intro.preUpdateTicks must be >= 0");

        if (!Playable.Enabled)
            problems.Add("playable.enabled must be true for the 1-0 special playable cutscene");
        if (Playable.StartMs != Intro.PlayableStartMs)
            problems.Add("playable.startMs must equal intro.playableStartMs");
        if (!string.Equals(Playable.PlantActor, "P_01", StringComparison.Ordinal))
            problems.Add($"playable.plantActor must be P_01 (got '{Playable.PlantActor}')");
        if (!string.Equals(Playable.ZombieActor, "Z_01", StringComparison.Ordinal))
            problems.Add($"playable.zombieActor must be Z_01 (got '{Playable.ZombieActor}')");
        if (Playable.PlantCost < 0 || Playable.ZombieCost < 0)
            problems.Add("playable costs must be >= 0");
        if (Playable.PlantCooldownTicks < 0 || Playable.ZombieCooldownTicks < 0)
            problems.Add("playable cooldowns must be >= 0");
        if (Playable.MaxPlants <= Plants.Count || Playable.MaxPlants > 200)
            problems.Add("playable.maxPlants must allow at least one more plant and stay <= 200");
        if (Playable.MaxZombies <= Zombies.Count || Playable.MaxZombies > 200)
            problems.Add("playable.maxZombies must allow at least one more zombie and stay <= 200");
        if (string.IsNullOrWhiteSpace(NextLevel))
            problems.Add("nextLevel is required");
        if (Presentation.PoolWidth <= 0 || Presentation.PoolHeight <= 0)
            problems.Add("presentation pool size must be positive");
        return problems;
    }

    public int NativePlantCount => Plants.Count + Deferred.Plants.Count;
    public int NativeZombieCount => Zombies.Count + Deferred.Zombies.Count;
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

public sealed class Intro10TimelineData
{
    public int BoardLoadMs { get; set; } = 10;
    public int BoardVisibleMs { get; set; } = 6000;
    public int PreUpdateTicks { get; set; } = 100;
    public int PanStartMs { get; set; } = 6000;
    public int PanEndMs { get; set; } = 12000;
    public float BoardXFrom { get; set; } = 100f;
    public float BoardXTo { get; set; } = -100f;
    public int PlayableStartMs { get; set; } = 12000;
    public int OverlayEndMs { get; set; } = 14100;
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

public sealed class Intro10PlayableData
{
    public bool Enabled { get; set; }
    public int StartMs { get; set; }
    public string PlantActor { get; set; } = "P_01";
    public string ZombieActor { get; set; } = "Z_01";
    public int PlantCost { get; set; } = 100;
    public int ZombieCost { get; set; }
    public int PlantCooldownTicks { get; set; } = 25;
    public int ZombieCooldownTicks { get; set; } = 15;
    public int MaxPlants { get; set; } = 64;
    public int MaxZombies { get; set; } = 48;
    public bool AllowAllRows { get; set; } = true;
}

public sealed class Intro10SourceData
{
    public string Ref { get; set; } = string.Empty;
    public int NativePlants { get; set; }
    public int NativeZombies { get; set; }
    public List<string> ImplementedActors { get; set; } = new();
}
