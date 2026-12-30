using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Data;

namespace PVZGodotZP.Core;

/// <summary>One I,Zombie seed-packet definition (original SeedType SEED_ZOMBIE_*).
/// ActorId is the port zombie actor id (zombies.json); Cost is Plant::GetCost.</summary>
public sealed record IZombieSeedDef(string SeedId, string ActorId, int Cost);

/// <summary>One IZombiePlacePlantInSquare (Fixed) or IZombiePlacePlants (Random) call, in source order.</summary>
public sealed record IZombiePlantStep(string PlantId, int Count, int Row, int Column = -1, bool Fixed = false);

/// <summary>
/// I,Zombie (Puzzle page CHALLENGE_PAGE_PUZZLE, 1051 Challenge.cpp) pure rules:
/// bank packets (Board.cpp 1425-1539 / GetNumSeedsInBank 8791-8851), plant layouts
/// (Challenge::IZombieInitLevel 4534-4757), weighted grid placement (4471-4531), column
/// limits (CanPlantAt 2456-2478), and the InitZombieWaves / PickZombieWaves RNG that runs
/// before IZombieInitLevel (Challenge::InitZombieWaves 2736-2744, Board::PickZombieWaves
/// 575-795). No Unity/Godot dependency so the rules are headless-testable.
/// </summary>
public static class IZombieRules
{
    public const int StartingSun = 150;
    public const int BrainCount = 5;
    public const int BrainHealth = 70;
    public const int StageClearTicks = 500;
    public const int AwardIntervalStages = 3;
    public const int MaxZombiesInWave = 50;
    public const int FirstWaveCount = 40;

    public static readonly IReadOnlyDictionary<string, IZombieSeedDef> Seeds =
        new Dictionary<string, IZombieSeedDef>(StringComparer.OrdinalIgnoreCase)
        {
            ["ZOMBIE"] = new("ZOMBIE", "ZOMBIE", 50),
            ["FLAG_ZOMBIE"] = new("FLAG_ZOMBIE", "FLAG_ZOMBIE", 50),
            ["CONEHEAD_ZOMBIE"] = new("CONEHEAD_ZOMBIE", "CONEHEAD_ZOMBIE", 75),
            ["POLE_VAULTING_ZOMBIE"] = new("POLE_VAULTING_ZOMBIE", "POLE_VAULTING_ZOMBIE", 75),
            ["BUCKETHEAD_ZOMBIE"] = new("BUCKETHEAD_ZOMBIE", "BUCKETHEAD_ZOMBIE", 125),
            ["LADDER_ZOMBIE"] = new("LADDER_ZOMBIE", "LADDER_ZOMBIE", 150),
            ["DIGGER_ZOMBIE"] = new("DIGGER_ZOMBIE", "DIGGER_ZOMBIE", 125),
            ["BUNGEE_ZOMBIE"] = new("BUNGEE_ZOMBIE", "BUNGEE_ZOMBIE", 125),
            ["FOOTBALL_ZOMBIE"] = new("FOOTBALL_ZOMBIE", "FOOTBALL_ZOMBIE", 175),
            ["BALLOON_ZOMBIE"] = new("BALLOON_ZOMBIE", "BALLOON_ZOMBIE", 150),
            ["SCREEN_DOOR_ZOMBIE"] = new("SCREEN_DOOR_ZOMBIE", "SCREEN_DOOR_ZOMBIE", 100),
            ["ZOMBONI"] = new("ZOMBONI", "ZOMBONI", 175),
            ["POGO_ZOMBIE"] = new("POGO_ZOMBIE", "POGO_ZOMBIE", 200),
            ["DANCING_ZOMBIE"] = new("DANCING_ZOMBIE", "DANCING_ZOMBIE", 350),
            ["GARGANTUAR"] = new("GARGANTUAR", "GARGANTUAR", 300),
            ["IMP"] = new("IMP", "IMP", 50),
        };

    /// <summary>Board.cpp 1425-1539: exact packet order per level.</summary>
    public static IReadOnlyList<string> BankSeedIds(string levelId)
    {
        switch (Normalize(levelId))
        {
            case "izombie-1": return new[] { "ZOMBIE", "BUCKETHEAD_ZOMBIE", "FOOTBALL_ZOMBIE" };
            case "izombie-2": return new[] { "ZOMBIE", "SCREEN_DOOR_ZOMBIE", "BUCKETHEAD_ZOMBIE" };
            case "izombie-3": return new[] { "ZOMBIE", "BUCKETHEAD_ZOMBIE", "DIGGER_ZOMBIE" };
            case "izombie-4": return new[] { "ZOMBIE", "BUCKETHEAD_ZOMBIE", "LADDER_ZOMBIE" };
            case "izombie-5": return new[] { "ZOMBIE", "BUCKETHEAD_ZOMBIE", "BUNGEE_ZOMBIE", "BALLOON_ZOMBIE" };
            case "izombie-6": return new[] { "ZOMBIE", "POLE_VAULTING_ZOMBIE", "BUCKETHEAD_ZOMBIE", "GARGANTUAR" };
            case "izombie-7": return new[] { "ZOMBIE", "POLE_VAULTING_ZOMBIE", "BUCKETHEAD_ZOMBIE", "DANCING_ZOMBIE" };
            case "izombie-8": return new[] { "IMP", "CONEHEAD_ZOMBIE", "BUCKETHEAD_ZOMBIE", "BUNGEE_ZOMBIE", "DIGGER_ZOMBIE", "LADDER_ZOMBIE" };
            case "izombie-9": return new[] { "IMP", "CONEHEAD_ZOMBIE", "POLE_VAULTING_ZOMBIE", "BUCKETHEAD_ZOMBIE", "BUNGEE_ZOMBIE", "DIGGER_ZOMBIE", "LADDER_ZOMBIE", "FOOTBALL_ZOMBIE" };
            case "izombie-endless": return new[] { "IMP", "CONEHEAD_ZOMBIE", "POLE_VAULTING_ZOMBIE", "BUCKETHEAD_ZOMBIE", "BUNGEE_ZOMBIE", "DIGGER_ZOMBIE", "LADDER_ZOMBIE", "FOOTBALL_ZOMBIE", "DANCING_ZOMBIE" };
            default: return Array.Empty<string>();
        }
    }

    /// <summary>Challenge::CanPlantAt 2456-2478: zombie column limit; Bungee is the inverse.</summary>
    public static int ColumnLimit(string levelId)
    {
        switch (Normalize(levelId))
        {
            case "izombie-endless":
            case "izombie-8":
            case "izombie-7":
            case "izombie-6": return 5;
            case "izombie-9": return 6;
            default: return 4; // IZ1..IZ5
        }
    }

    /// <summary>IZombiePlacePlants aColumns 4474-4483 (same as the zombie placement limit).</summary>
    public static int PlantColumns(string levelId) => ColumnLimit(levelId);

    public static string Normalize(string? levelId)
    {
        var id = (levelId ?? string.Empty).Trim().ToLowerInvariant();
        return id;
    }

    public static bool IsEndless(string? levelId) => Normalize(levelId) == "izombie-endless";

    public static int StageNumber(string? levelId)
    {
        var id = Normalize(levelId);
        if (id == "izombie-endless") return 0;
        if (id.StartsWith("izombie-", StringComparison.Ordinal) &&
            int.TryParse(id.AsSpan("izombie-".Length), out var n) && n >= 1 && n <= 9) return n;
        return 0;
    }

    /// <summary>Can a zombie seed be placed at the grid column? Source CanPlantAt: Bungee OK only
    /// left of the red line, every other zombie OK only at/right of it. Board::CanPlantAt then
    /// returns before the plant-occupied check for zombie seeds, so plants never block them.</summary>
    public static bool CanPlaceZombie(string levelId, string seedId, int gridX)
    {
        if (gridX < 0 || gridX >= 9) return false;
        var limit = ColumnLimit(levelId);
        var bungee = string.Equals(seedId, "BUNGEE_ZOMBIE", StringComparison.OrdinalIgnoreCase);
        return bungee ? gridX < limit : gridX >= limit;
    }

    public static bool IsValidCell(string levelId, string plantId, int col, int row) =>
        col >= 0 && col < PlantColumns(levelId) && row >= 0 && row < 5;

    /// <summary>IZombiePlacePlants candidate array 4498-4519, in source order (row outer,
    /// column inner). "occupied" contains every grid cell that already holds a plant.</summary>
    public static List<(int Column, int Row)> CandidateCells(string levelId, string plantId, int row,
        IReadOnlySet<(int Column, int Row)> occupied)
    {
        var columns = PlantColumns(levelId);
        var minRow = row < 0 ? 0 : row;
        var maxRow = row < 0 ? 4 : row;
        var result = new List<(int, int)>();
        var nutOrTorch = string.Equals(plantId, "WALL_NUT", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(plantId, "TORCHWOOD", StringComparison.OrdinalIgnoreCase);
        for (var r = minRow; r <= maxRow; r++)
        {
            for (var c = 0; c < columns; c++)
            {
                if (occupied.Contains((c, r))) continue;
                if (nutOrTorch && columns - c > 3) continue;
                if (!IsValidCell(levelId, plantId, c, r)) continue;
                // Night lawn, no craters/graves in I,Zombie: Board::CanPlantAt OK for an empty cell.
                result.Add((c, r));
            }
        }
        return result;
    }

    /// <summary>Pure step list for a stage. Non-Endless consumes no RNG (selection happens per
    /// random step during execution); Endless consumes the 1-2 count rolls and formation roll
    /// exactly as IZombieInitLevel 4661-4708 before the first plant.</summary>
    public static List<IZombiePlantStep> BuildSteps(string levelId, int stage, Mt19937 rng)
    {
        var steps = new List<IZombiePlantStep>();
        switch (Normalize(levelId))
        {
            case "izombie-1":
                steps.Add(new("SUNFLOWER", 1, 2, 3, true));
                steps.Add(new("SUNFLOWER", 1, 3, 3, true));
                steps.Add(new("SUNFLOWER", 7, -1));
                steps.Add(new("SQUASH", 3, -1));
                steps.Add(new("PEASHOOTER", 6, -1));
                steps.Add(new("SNOW_PEA", 2, -1));
                break;
            case "izombie-2":
                steps.Add(new("SPIKEWEED", 1, 0, 3, true));
                steps.Add(new("SUNFLOWER", 1, 0, 2, true));
                steps.Add(new("SUNFLOWER", 1, 3, 3, true));
                steps.Add(new("SPIKEWEED", 1, 0));
                steps.Add(new("PEASHOOTER", 1, 0));
                steps.Add(new("SNOW_PEA", 2, 3));
                steps.Add(new("SUNFLOWER", 1, 3));
                steps.Add(new("SUNFLOWER", 4, -1));
                steps.Add(new("SPIKEWEED", 2, -1));
                steps.Add(new("SNOW_PEA", 2, -1));
                steps.Add(new("PEASHOOTER", 4, -1));
                break;
            case "izombie-3":
                steps.Add(new("POTATO_MINE", 1, 0, 3, true));
                steps.Add(new("SUNFLOWER", 1, 0, 2, true));
                steps.Add(new("POTATO_MINE", 1, 2, 2, true));
                steps.Add(new("SUNFLOWER", 1, 4, 2, true));
                steps.Add(new("TORCHWOOD", 1, 3, 3, true));
                steps.Add(new("TORCHWOOD", 2, -1));
                steps.Add(new("SUNFLOWER", 5, -1));
                steps.Add(new("PEASHOOTER", 7, -1));
                steps.Add(new("SPLIT_PEA", 1, -1));
                break;
            case "izombie-4":
                steps.Add(new("WALL_NUT", 1, 0, 3, true));
                steps.Add(new("SUNFLOWER", 1, 0, 2, true));
                steps.Add(new("WALL_NUT", 1, 1, 3, true));
                steps.Add(new("WALL_NUT", 1, 2, 3, true));
                steps.Add(new("SUNFLOWER", 1, 2, 2, true));
                steps.Add(new("WALL_NUT", 1, 3, 3, true));
                steps.Add(new("WALL_NUT", 1, 4, 3, true));
                steps.Add(new("SUNFLOWER", 1, 4, 2, true));
                steps.Add(new("PEASHOOTER", 1, 0));
                steps.Add(new("SNOW_PEA", 1, 1));
                steps.Add(new("FUME_SHROOM", 2, 2));
                steps.Add(new("SNOW_PEA", 1, 3));
                steps.Add(new("PEASHOOTER", 1, 4));
                steps.Add(new("PEASHOOTER", 2, -1));
                steps.Add(new("SUNFLOWER", 4, -1));
                break;
            case "izombie-5":
                steps.Add(new("SUNFLOWER", 1, 2, 3, true));
                steps.Add(new("SUNFLOWER", 1, 3, 3, true));
                steps.Add(new("CACTUS", 1, 1));
                steps.Add(new("CACTUS", 1, 4));
                steps.Add(new("MAGNET_SHROOM", 1, -1));
                steps.Add(new("SUNFLOWER", 5, -1));
                steps.Add(new("PEASHOOTER", 8, -1));
                steps.Add(new("SNOW_PEA", 2, -1));
                break;
            case "izombie-6":
                steps.Add(new("GARLIC", 1, 1, 4, true));
                steps.Add(new("GARLIC", 1, 3, 4, true));
                steps.Add(new("SUNFLOWER", 3, 1));
                steps.Add(new("SUNFLOWER", 3, 3));
                steps.Add(new("TORCHWOOD", 2, -1));
                steps.Add(new("SUNFLOWER", 2, -1));
                steps.Add(new("SPIKEWEED", 3, -1));
                steps.Add(new("SNOW_PEA", 1, -1));
                steps.Add(new("PEASHOOTER", 5, -1));
                steps.Add(new("SQUASH", 2, -1));
                steps.Add(new("KERNEL_PULT", 2, -1));
                break;
            case "izombie-7":
                steps.Add(new("SUNFLOWER", 1, 2, 4, true));
                steps.Add(new("SUNFLOWER", 1, 4, 4, true));
                steps.Add(new("SUNFLOWER", 6, -1));
                steps.Add(new("POTATO_MINE", 9, -1));
                steps.Add(new("CHOMPER", 8, -1));
                break;
            case "izombie-8":
                steps.Add(new("WALL_NUT", 3, -1));
                steps.Add(new("MAGNET_SHROOM", 2, -1));
                steps.Add(new("PEASHOOTER", 8, -1));
                steps.Add(new("SQUASH", 2, -1));
                steps.Add(new("POTATO_MINE", 2, -1));
                steps.Add(new("SUNFLOWER", 8, -1));
                break;
            case "izombie-9":
                steps.Add(new("TALL_NUT", 1, 1, 5, true));
                steps.Add(new("TORCHWOOD", 1, 3, 5, true));
                steps.Add(new("POTATO_MINE", 4, 0));
                steps.Add(new("SUNFLOWER", 2, 0));
                steps.Add(new("SUNFLOWER", 2, 1));
                steps.Add(new("THREEPEATER", 1, 1));
                steps.Add(new("SNOW_PEA", 1, 1));
                steps.Add(new("SPLIT_PEA", 1, 1));
                steps.Add(new("CHOMPER", 3, 2));
                steps.Add(new("SUNFLOWER", 2, 2));
                steps.Add(new("SQUASH", 1, 2));
                steps.Add(new("PEASHOOTER", 3, 3));
                steps.Add(new("SUNFLOWER", 2, 3));
                steps.Add(new("SUNFLOWER", 1, 4));
                steps.Add(new("FUME_SHROOM", 1, 4));
                steps.Add(new("SCAREDY_SHROOM", 1, 4));
                steps.Add(new("STARFRUIT", 1, 4));
                steps.Add(new("SPLIT_PEA", 1, 4));
                steps.Add(new("MAGNET_SHROOM", 1, 4));
                break;
            case "izombie-endless":
                {
                    var formationHit = rng.NextRange(0, 5); // RandRangeInt(0,4)
                    var puff = rng.NextRange(Math.Clamp(2 + stage / 3, 2, 4), Math.Clamp(3 + stage / 2, 2, 6) + 1);
                    if (stage == 0) puff = 0;
                    else if (stage == 1) puff = 1;
                    else if (stage >= 10)
                        puff = rng.NextRange(Math.Clamp(2 + stage / 3, 2, 5), Math.Clamp(3 + stage / 2, 2, 7) + 1);
                    var sunflowers = 8 - puff;
                    if (sunflowers > 0) steps.Add(new("SUNFLOWER", sunflowers, -1));
                    if (puff > 0) steps.Add(new("PUFF_SHROOM", puff, -1));
                    if (formationHit == 0 && stage >= 1)
                    {
                        switch (rng.NextRange(0, 5))
                        {
                            case 0:
                                steps.Add(new("SNOW_PEA", 9, -1)); steps.Add(new("SPLIT_PEA", 4, -1)); steps.Add(new("REPEATER", 4, -1));
                                break;
                            case 1:
                                steps.Add(new("POTATO_MINE", 9, -1)); steps.Add(new("CHOMPER", 8, -1));
                                break;
                            case 2:
                                steps.Add(new("SPIKEWEED", 9, -1)); steps.Add(new("STARFRUIT", 8, -1));
                                break;
                            case 3:
                                steps.Add(new("FUME_SHROOM", 9, -1)); steps.Add(new("MAGNET_SHROOM", 8, -1));
                                break;
                            default:
                                steps.Add(new("SCAREDY_SHROOM", 12, -1)); steps.Add(new("SUNFLOWER", 5, -1));
                                break;
                        }
                    }
                    else
                    {
                        switch (rng.NextRange(0, 6))
                        {
                            case 0:
                            case 1:
                            case 2:
                                steps.Add(new("WALL_NUT", 1, -1)); steps.Add(new("TORCHWOOD", 1, -1));
                                steps.Add(new("POTATO_MINE", 1, -1)); steps.Add(new("CHOMPER", 2, -1));
                                steps.Add(new("PEASHOOTER", 1, -1)); steps.Add(new("SPLIT_PEA", 1, -1));
                                steps.Add(new("KERNEL_PULT", 1, -1)); steps.Add(new("THREEPEATER", 1, -1));
                                steps.Add(new("SNOW_PEA", 1, -1)); steps.Add(new("SQUASH", 1, -1));
                                steps.Add(new("FUME_SHROOM", 1, -1)); steps.Add(new("UMBRELLA_LEAF", 1, -1));
                                steps.Add(new("STARFRUIT", 1, -1)); steps.Add(new("MAGNET_SHROOM", 1, -1));
                                steps.Add(new("SPIKEWEED", 2, -1));
                                break;
                            case 3:
                            case 4:
                                steps.Add(new("TORCHWOOD", 1, -1)); steps.Add(new("SPLIT_PEA", 3, -1));
                                steps.Add(new("REPEATER", 1, -1)); steps.Add(new("KERNEL_PULT", 3, -1));
                                steps.Add(new("THREEPEATER", 1, -1)); steps.Add(new("SNOW_PEA", 3, -1));
                                steps.Add(new("UMBRELLA_LEAF", 1, -1)); steps.Add(new("MAGNET_SHROOM", 1, -1));
                                steps.Add(new("SPIKEWEED", 3, -1));
                                break;
                            default:
                                steps.Add(new("POTATO_MINE", 4, -1)); steps.Add(new("CHOMPER", 3, -1));
                                steps.Add(new("SQUASH", 3, -1)); steps.Add(new("FUME_SHROOM", 4, -1));
                                steps.Add(new("SPIKEWEED", 3, -1));
                                break;
                        }
                    }
                    break;
                }
        }
        return steps;
    }

    /// <summary>
    /// 1051 RNG parity for the 40 waves PickZombieWaves builds before Challenge::InitLevel
    /// calls IZombieInitLevel (Challenge.cpp 2736-2744 + Board.cpp 575-795):
    /// allowed = NORMAL(0), CONE(2), PAIL(4), plus YETI(19) when CanSpawnYetis; 40 waves;
    /// points = wave/3+1; flag waves 9/19/29/39 first PutZombieInWave min(points,8) NORMALs,
    /// then points = int(points*2.5f), then one FLAG; then weighted picks while points &gt; 0
    /// and count &lt; MAX_ZOMBIES_IN_WAVE with the FirstAllowedWave/Value gates. The composed
    /// wave table itself is never spawned in I,Zombie; only the shared RNG state matters.
    /// </summary>
    public static void AdvancePickZombieWavesRng(Mt19937 rng, GameData data, bool canSpawnYetis)
    {
        ArgumentNullException.ThrowIfNull(rng);
        ArgumentNullException.ThrowIfNull(data);
        var defs = new Dictionary<int, ZombieDef>();
        foreach (var z in data.Zombies) defs[z.TypeIndex] = z;
        int[] allowed = canSpawnYetis ? new[] { 0, 2, 4, 19 } : new[] { 0, 2, 4 };
        foreach (var typeIndex in allowed)
            if (!defs.ContainsKey(typeIndex))
                throw new InvalidOperationException($"IZombie PickZombieWaves needs zombie typeIndex {typeIndex}");
        for (var wave = 0; wave < FirstWaveCount; wave++)
        {
            var points = wave / 3 + 1;
            var count = 0;
            if (wave % 10 == 9)
            {
                var plain = Math.Min(points, 8);
                points = (int)(points * 2.5f);
                count += plain;
                points -= plain; // NORMAL value = 1
                count += 1;
                points -= defs[1].Value; // FLAG value = 1
            }
            while (points > 0 && count < MaxZombiesInWave)
            {
                var total = 0;
                foreach (var t in allowed)
                {
                    var def = defs[t];
                    if (def.PickWeight > 0 && def.FirstAllowedWave <= wave + 1 && def.Value <= points)
                        total += def.PickWeight;
                }
                if (total <= 0) break;
                var roll = rng.NextBelow(total);
                var picked = -1;
                foreach (var t in allowed)
                {
                    var def = defs[t];
                    if (def.PickWeight <= 0 || def.FirstAllowedWave > wave + 1 || def.Value > points)
                        continue;
                    roll -= def.PickWeight;
                    if (roll < 0) { picked = t; break; }
                }
                if (picked < 0) break;
                points -= defs[picked].Value;
                count++;
            }
        }
    }

    /// <summary>Random plant-group selection (TodPickFromWeightedGridArray over equal weights with
    /// previously picked cells set to weight 0): one NextBelow(remaining) draw per pick.</summary>
    public static int PickIndex(Mt19937 rng, int remaining)
    {
        if (remaining <= 0) return -1;
        return rng.NextBelow(remaining);
    }

    /// <summary>PuzzleIsAwardStage 4182-4189: ENDLESS I,Zombie drops an award every 3rd
    /// zero-based stage (mSurvivalStage % 3 == 0).</summary>
    public static bool IsEndlessAwardStage(int stage) => stage % AwardIntervalStages == 0;

    /// <summary>IZombieGetBrainTarget geometry approximation: attack rect x = mX + attackOffset
    /// must be &lt;= 20. Offsets: Pole Vaulter pre-vault 50, Balloon +25, generic 20 (Zombie.cpp
    /// 131-132 / 320-324 / 1625 mappings).</summary>
    public static bool BrainInReach(string? actorId, float x)
    {
        var offset = actorId switch
        {
            "POLE_VAULTING_ZOMBIE" => 50f,
            "BALLOON_ZOMBIE" => 45f,
            _ => 20f,
        };
        return x + offset <= 20f;
    }
}
