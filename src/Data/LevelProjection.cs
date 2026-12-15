using PVZGodotZP.Core;

namespace PVZGodotZP.Data;

/// <summary>
/// 把 <see cref="LevelDefinition"/> 投影成旧的 <see cref="LevelDef"/> 平铺记录，
/// 供尚未迁移的表现层/测试继续使用。新代码应直接读 <see cref="LevelPlan"/> / <see cref="LevelDefinition"/>。
/// </summary>
public static class LevelProjection
{
    public static LevelDef ToLevelDef(LevelDefinition definition, IReadOnlyDictionary<string, ZombieDef> zombies)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(zombies);
        if (!definition.IsDefined)
        {
            throw new ArgumentException("level definition is empty (schemaVersion/id missing)", nameof(definition));
        }

        var terrain = LevelInterpreter.ParseTerrainOrThrow(definition.Terrain?.Kind, definition.Id);
        var rows = LevelInterpreter.EffectiveRows(definition.Terrain?.Kind, definition.Terrain?.Rows ?? 0);
        var seedBankMode = definition.SeedBank?.Mode;
        var seedCount = string.Equals(seedBankMode, "chooser", StringComparison.Ordinal)
            ? definition.SeedBank?.Chooser?.Required ?? 0
            : string.Equals(seedBankMode, "conveyor", StringComparison.Ordinal)
                ? Math.Max(1, definition.SeedBank?.Capacity ?? SimConstants.SeedBankCapacity)
                : definition.SeedBank?.Seeds.Count ?? 0;

        var legacy = new LevelDef
        {
            Index = definition.Index,
            Id = definition.Id,
            Area = definition.Area,
            Sub = definition.Sub,
            Background = terrain,
            Rows = rows,
            PlayableRows = definition.Terrain?.PlayableRows.ToList() ?? new List<int>(),
            WaveCount = definition.Waves?.Count ?? 0,
            StartingSun = definition.StartingSun,
            FirstWaveCountdownTicks = definition.Waves?.FirstCountdown ?? 0,
            AvailableSeedCount = seedCount,
            AllowedZombies = definition.AllowedZombies.ToList(),
            Definition = definition,
        };

        if (definition.Waves is not null && string.Equals(definition.Waves.Mode, "script", StringComparison.Ordinal))
        {
            foreach (var wave in definition.Waves.Script)
            {
                var zombiesOfWave = new List<int>(wave.Zombies.Count);
                foreach (var zombieId in wave.Zombies)
                {
                    if (!zombies.TryGetValue(zombieId, out var zombie))
                    {
                        throw new LevelInterpretationException(definition.Id, $"unknown zombie id '{zombieId}'");
                    }

                    zombiesOfWave.Add(zombie.TypeIndex);
                }

                legacy.Waves.Add(new LevelWaveDef
                {
                    CountdownTicks = wave.Countdown,
                    Zombies = zombiesOfWave,
                });
            }
        }

        return legacy;
    }
}
