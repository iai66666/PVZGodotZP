using PVZGodotZP.Core;

namespace PVZGodotZP.Data;

/// <summary>
/// 关卡 schema 校验：结构/取值范围（<see cref="ValidateStructure"/>）、目录级一致性
/// （<see cref="ValidateCatalog"/>）与跨表引用（<see cref="ValidateReferences"/>）。
/// 所有错误都带「来源#JSON路径」，可直接定位到文件与字段。
/// </summary>
public static class LevelValidator
{
    private const int MaxTickValue = 10_000_000;
    private const int FirstV3SchemaVersion = 3;

    public static void ValidateStructure(LevelDefinition? definition, string source, List<LevelProblem> problems)
    {
        if (definition is null)
        {
            problems.Add(new LevelProblem(source, "$", "level definition is null"));
            return;
        }

        if (!Array.Exists(LevelDefinition.SupportedSchemaVersions,
                version => version == definition.SchemaVersion))
        {
            problems.Add(new LevelProblem(source, "$.schemaVersion",
                $"unsupported schemaVersion {definition.SchemaVersion}; expected one of " +
                $"{string.Join(",", LevelDefinition.SupportedSchemaVersions)} (see docs/LEVEL_FORMAT.md)"));
        }

        if (definition.Index < 1)
        {
            problems.Add(new LevelProblem(source, "$.index", "index must be >= 1"));
        }

        if (string.IsNullOrWhiteSpace(definition.Id))
        {
            problems.Add(new LevelProblem(source, "$.id", "id must not be empty"));
        }

        if (definition.Area < 0)
        {
            problems.Add(new LevelProblem(source, "$.area", "area must be >= 0"));
        }

        if (definition.Sub < 1)
        {
            problems.Add(new LevelProblem(source, "$.sub", "sub must be >= 1"));
        }

        if (definition.FirstCountdownReplay is < 0 or > MaxTickValue)
        {
            problems.Add(new LevelProblem(source, "$.firstCountdownReplay",
                $"firstCountdownReplay {definition.FirstCountdownReplay} outside 0..{MaxTickValue}"));
        }

        if (!LevelVocab.Contains(LevelVocab.LevelTypes, definition.Type))
        {
            problems.Add(new LevelProblem(source, "$.type",
                $"unknown level type '{definition.Type}'; known: {LevelVocab.Allowed(LevelVocab.LevelTypes)} " +
                "(register a new mode in LevelVocab.LevelTypes and add a handler)"));
        }

        if (!string.IsNullOrEmpty(definition.Handler) && !LevelVocab.Contains(LevelVocab.LevelTypes, definition.Handler))
        {
            problems.Add(new LevelProblem(source, "$.handler",
                $"unknown handler '{definition.Handler}'; known: {LevelVocab.Allowed(LevelVocab.LevelTypes)}"));
        }

        if (definition.StartingSun is < 0 or > 9999)
        {
            problems.Add(new LevelProblem(source, "$.startingSun",
                $"startingSun {definition.StartingSun} outside 0..9999"));
        }

        var rows = ValidateTerrain(definition, source, problems);
        ValidateGraves(definition, source, rows, problems);
        ValidateSeedBank(definition, source, problems);
        ValidateAllowedZombies(definition, source, problems);
        ValidateWaves(definition, source, problems);
        ValidateTutorial(definition, source, problems);
        ValidateSpecialEvents(definition, source, rows, problems);
        ValidateReward(definition, source, problems);
        ValidateMusic(definition, source, problems);
        ValidateUi(definition, source, problems);
        ValidatePresentation(definition, source, rows, problems);
        ValidateV3(definition, source, rows, problems);
        ValidateDave(definition, source, problems);
        ValidateFog(definition, source, problems);
        ValidateStormyNight(definition, source, problems);
    }

    /// <summary>
    /// r141 4-10 Stormy Night: an explicit stormyNight block is the per-level switch for the
    /// Challenge storm state machine / DrawWeather / no-BGM battle. enabled=true needs the
    /// source combination background-4 terrain (kind=fog) with StageHasFog disabled, the
    /// conveyor seed bank (HasConveyorBeltSeedBank) and empty battle music (StopAllMusic).
    /// </summary>
    private static void ValidateStormyNight(LevelDefinition definition, string source, List<LevelProblem> problems)
    {
        var stormy = definition.StormyNight;
        if (stormy is null)
            return;
        if (definition.SchemaVersion < FirstV3SchemaVersion)
            problems.Add(new LevelProblem(source, "$.stormyNight", "stormyNight requires schemaVersion >= 3"));
        if (!stormy.Enabled)
            return;
        if (!string.Equals(definition.Terrain?.Kind, "fog", StringComparison.Ordinal))
            problems.Add(new LevelProblem(source, "$.stormyNight.enabled",
                "stormyNight.enabled=true requires terrain.kind=\"fog\" (Stormy Night uses background 4)"));
        if (definition.Fog is null || definition.Fog.Enabled)
            problems.Add(new LevelProblem(source, "$.stormyNight.enabled",
                "stormyNight.enabled=true requires fog.enabled=false (Board::StageHasFog excludes Stormy Night)"));
        if (definition.SeedBank is null || !string.Equals(definition.SeedBank.Mode, "conveyor", StringComparison.Ordinal))
            problems.Add(new LevelProblem(source, "$.stormyNight.enabled",
                "stormyNight.enabled=true requires seedBank.mode=conveyor (HasConveyorBeltSeedBank)"));
        if (definition.Waves is null || !string.Equals(definition.Waves.Mode, "points", StringComparison.Ordinal))
            problems.Add(new LevelProblem(source, "$.waves.mode", "stormyNight requires waves.mode=points"));
        if (!string.IsNullOrWhiteSpace(definition.Music?.Track))
            problems.Add(new LevelProblem(source, "$.music.track",
                "stormyNight battle music must be empty (Music.cpp StopAllMusic)"));
        if (definition.Completion is { FinishesAdventure: true })
            problems.Add(new LevelProblem(source, "$.completion.finishesAdventure",
                "a Stormy Night level is not the adventure finale (FINAL_LEVEL=50 owns the trophy; 4-10 is level 40)"));
    }

    /// <summary>
    /// r141 fog block (LevelDefinition.Fog): v3 field; enabled=true only on terrain.kind=fog
    /// (Board::StageHasFog); leftColumn 0..8 required when enabled (Board::LeftFogColumn);
    /// optional rollInTick 0..MaxTickValue. A v3 level with terrain.kind=fog must declare the
    /// block explicitly so StageHasFog is data (4-10 Stormy Night: enabled=false), never guessed
    /// from terrain alone. Legacy v2 fog-terrain levels (not routed) are left untouched.
    /// </summary>
    private static void ValidateFog(LevelDefinition definition, string source, List<LevelProblem> problems)
    {
        var fog = definition.Fog;
        var terrainIsFog = string.Equals(definition.Terrain?.Kind, "fog", StringComparison.Ordinal);
        if (fog is null)
        {
            if (definition.SchemaVersion >= FirstV3SchemaVersion && terrainIsFog)
            {
                problems.Add(new LevelProblem(source, "$.fog",
                    "terrain.kind=\"fog\" requires an explicit fog block: enabled=true for StageHasFog levels or enabled=false for Stormy Night"));
            }
            return;
        }

        if (definition.SchemaVersion < FirstV3SchemaVersion)
        {
            problems.Add(new LevelProblem(source, "$.fog", "fog requires schemaVersion >= 3"));
        }

        if (fog.Enabled)
        {
            if (!terrainIsFog)
            {
                problems.Add(new LevelProblem(source, "$.fog.enabled",
                    "fog.enabled=true requires terrain.kind=\"fog\" (Board::StageHasFog: background 4 only)"));
            }
            if (fog.LeftColumn is < 0 or >= BoardGeometry.Columns)
            {
                problems.Add(new LevelProblem(source, "$.fog.leftColumn",
                    $"leftColumn {fog.LeftColumn} outside 0..{BoardGeometry.Columns - 1} (required when fog.enabled=true; Board::LeftFogColumn)"));
            }
        }
        else if (fog.LeftColumn != -1 && fog.LeftColumn is < 0 or >= BoardGeometry.Columns)
        {
            problems.Add(new LevelProblem(source, "$.fog.leftColumn",
                $"leftColumn {fog.LeftColumn} outside 0..{BoardGeometry.Columns - 1}"));
        }

        if (fog.RollInTick is < 0 or > MaxTickValue)
        {
            problems.Add(new LevelProblem(source, "$.fog.rollInTick",
                $"rollInTick {fog.RollInTick} outside 0..{MaxTickValue}"));
        }

        if (fog.FogTimeTicks is < -MaxTickValue or > MaxTickValue)
        {
            problems.Add(new LevelProblem(source, "$.fog.fogTimeTicks",
                $"fogTimeTicks {fog.FogTimeTicks} outside -{MaxTickValue}..{MaxTickValue}"));
        }
    }

    public static void ValidateCatalog(LevelCatalog catalog, List<LevelProblem> problems)
    {
        if (catalog.Levels.Count == 0)
        {
            // Do not pile a generic catalog error on top of the concrete parse/validation
            // problem that caused every file to be rejected.
            if (problems.Count == 0)
            {
                problems.Add(new LevelProblem("<catalog>", "$", "at least one level is required"));
            }

            return;
        }

        var ids = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var level in catalog.Levels)
        {
            if (string.IsNullOrEmpty(level.Id))
            {
                continue;
            }

            if (ids.TryGetValue(level.Id, out var otherIndex))
            {
                problems.Add(new LevelProblem(catalog.Sources[level.Index], "$.id",
                    $"duplicate level id '{level.Id}' also used by index {otherIndex}"));
            }
            else
            {
                ids[level.Id] = level.Index;
            }
        }

        foreach (var level in catalog.Levels)
        {
            if (!string.IsNullOrEmpty(level.NextLevel) && !catalog.IndexById.ContainsKey(level.NextLevel))
            {
                problems.Add(new LevelProblem(catalog.Sources[level.Index], "$.nextLevel",
                    $"nextLevel '{level.NextLevel}' does not exist in the loaded catalog"));
            }
        }
    }

    public static void ValidateReferences(
        LevelDefinition definition,
        string source,
        IReadOnlyDictionary<string, PlantDef> plants,
        IReadOnlyDictionary<string, ZombieDef> zombies,
        IReadOnlySet<string> levelIds,
        List<LevelProblem> problems)
    {
        if (definition.SeedBank is not null)
        {
            // v1.0.28 I,Zombie: the packet types are original SEED_ZOMBIE_* ids resolved by
            // IZombieRules.BankSeedIds (Board.cpp 1425-1539), not plant seeds from plants.json.
            var izombieBank = string.Equals((definition.MinigameMode ?? string.Empty).Trim(),
                "izombie", StringComparison.OrdinalIgnoreCase);
            for (var i = 0; i < definition.SeedBank.Seeds.Count && !izombieBank; i++)
            {
                CheckPlant(definition.SeedBank.Seeds[i], $"$.seedBank.seeds[{i}]", source, plants, problems);
            }

            if (definition.SeedBank.Chooser is not null)
            {
                for (var i = 0; i < definition.SeedBank.Chooser.Pool.Count; i++)
                {
                    CheckPlant(definition.SeedBank.Chooser.Pool[i], $"$.seedBank.chooser.pool[{i}]", source, plants, problems);
                }
            }
        }

        if (definition.Chooser is not null)
        {
            for (var i = 0; i < definition.Chooser.Pool.Count; i++)
            {
                CheckPlant(definition.Chooser.Pool[i], $"$.chooser.pool[{i}]", source, plants, problems);
            }
        }

        for (var i = 0; i < definition.AllowedZombies.Count; i++)
        {
            var id = definition.AllowedZombies[i];
            if (!zombies.TryGetValue(id, out var zombie))
            {
                problems.Add(new LevelProblem(source, $"$.allowedZombies[{i}]", $"unknown zombie id '{id}'"));
            }
            else if (zombie.PickWeight <= 0)
            {
                problems.Add(new LevelProblem(source, $"$.allowedZombies[{i}]",
                    $"zombie '{id}' has pickWeight 0 and cannot be drawn by the point generator (use waves.script for scripted spawns)"));
            }
        }

        if (definition.Waves is not null)
        {
            for (var i = 0; i < definition.Waves.Script.Count; i++)
            {
                var wave = definition.Waves.Script[i];
                for (var j = 0; j < wave.Zombies.Count; j++)
                {
                    var id = wave.Zombies[j];
                    if (!zombies.ContainsKey(id))
                    {
                        problems.Add(new LevelProblem(source, $"$.waves.script[{i}].zombies[{j}]", $"unknown zombie id '{id}'"));
                    }
                }
            }

            if (definition.Waves.Points is not null)
            {
                var points = definition.Waves.Points;
                CheckZombie(points.FlagPlainZombie, "$.waves.points.flagPlainZombie", source, zombies, problems);
                CheckZombie(points.FlagZombie, "$.waves.points.flagZombie", source, zombies, problems);
                CheckZombie(points.Introduction?.Zombie, "$.waves.points.introduction.zombie", source, zombies, problems);

                for (var i = 0; i < points.Budgets.Count; i++)
                {
                    var budget = points.Budgets[i];
                    var path = $"$.waves.points.budgets[{budget.Index}]";
                    CheckZombie(budget.IntroZombie, path + ".introZombie", source, zombies, problems);
                    for (var j = 0; j < budget.ForcedZombies.Count; j++)
                    {
                        CheckZombie(budget.ForcedZombies[j], $"{path}.forcedZombies[{j}]", source, zombies, problems);
                    }

                    for (var j = 0; j < budget.MissingZombies.Count; j++)
                    {
                        CheckZombie(budget.MissingZombies[j], $"{path}.missingZombies[{j}]", source, zombies, problems);
                    }
                }
            }
        }

        for (var i = 0; i < definition.SpecialEvents.Count; i++)
        {
            var specialEvent = definition.SpecialEvents[i];
            if (string.Equals(specialEvent.Type, "spawnZombie", StringComparison.Ordinal))
            {
                CheckZombie(specialEvent.Zombie, $"$.specialEvents[{i}].zombie", source, zombies, problems);
            }
        }

        if (definition.Reward is not null)
        {
            for (var i = 0; i < definition.Reward.Seeds.Count; i++)
            {
                CheckPlant(definition.Reward.Seeds[i], $"$.reward.seeds[{i}]", source, plants, problems);
            }
            if (!string.IsNullOrWhiteSpace(definition.Reward.SeedId))
            {
                CheckPlant(definition.Reward.SeedId, "$.reward.seedId", source, plants, problems);
            }
        }

        if (definition.WhackAZombie is { } whack && whack.AllowedZombies is not null)
        {
            for (var i = 0; i < whack.AllowedZombies.Count; i++)
            {
                var id = whack.AllowedZombies[i];
                if (string.IsNullOrWhiteSpace(id) || !zombies.ContainsKey(id))
                    problems.Add(new LevelProblem(source, $"$.whackAZombie.allowedZombies[{i}]", $"unknown zombie id '{id}'"));
            }
        }

        if (definition.ScaryPotter?.Stages is { } scaryStages)
        {
            for (var stageIndex = 0; stageIndex < scaryStages.Count; stageIndex++)
            {
                var groups = scaryStages[stageIndex]?.Pots;
                if (groups is null) continue;
                for (var groupIndex = 0; groupIndex < groups.Count; groupIndex++)
                {
                    var group = groups[groupIndex];
                    if (group is null) continue;
                    var path = $"$.scaryPotter.stages[{stageIndex}].pots[{groupIndex}]";
                    var kind = (group.Kind ?? string.Empty).Trim().ToLowerInvariant();
                    if (kind == "seed" && (!plants.ContainsKey(group.SeedId) || string.IsNullOrWhiteSpace(group.SeedId))
                        && !string.Equals(group.SeedId, "LEFTPEATER", StringComparison.OrdinalIgnoreCase))
                        problems.Add(new LevelProblem(source, path + ".seedId", $"unknown seed id '{group.SeedId}'"));
                    else if (kind == "zombie" && (!zombies.ContainsKey(group.ZombieId) || string.IsNullOrWhiteSpace(group.ZombieId)))
                        problems.Add(new LevelProblem(source, path + ".zombieId", $"unknown zombie id '{group.ZombieId}'"));
                }
            }
        }

        if (definition.Ui is not null)
        {
            var index = 0;
            foreach (var key in definition.Ui.CardPackets.Keys)
            {
                CheckPlant(key, $"$.ui.cardPackets[{index}]", source, plants, problems);
                index++;
            }
        }

        if (!string.IsNullOrEmpty(definition.NextLevel) && !levelIds.Contains(definition.NextLevel))
        {
            problems.Add(new LevelProblem(source, "$.nextLevel",
                $"nextLevel '{definition.NextLevel}' does not exist"));
        }
    }

    private static int ValidateTerrain(LevelDefinition definition, string source, List<LevelProblem> problems)
    {
        if (definition.Terrain is null)
        {
            problems.Add(new LevelProblem(source, "$.terrain", "terrain is required"));
            return BoardGeometry.MaxRows;
        }

        var known = LevelInterpreter.TryParseTerrain(definition.Terrain.Kind, out var terrain);
        if (!known)
        {
            problems.Add(new LevelProblem(source, "$.terrain.kind",
                $"unknown terrain kind '{definition.Terrain.Kind}'; known: {LevelVocab.Allowed(LevelVocab.TerrainKinds)}"));
        }

        if (definition.Terrain.Rows is < 0 or > BoardGeometry.MaxRows)
        {
            problems.Add(new LevelProblem(source, "$.terrain.rows",
                $"rows {definition.Terrain.Rows} outside 0..{BoardGeometry.MaxRows} (0 = derive from kind)"));
        }

        var rows = LevelInterpreter.EffectiveRows(definition.Terrain.Kind, definition.Terrain.Rows);
        var seen = new HashSet<int>();
        for (var i = 0; i < definition.Terrain.PlayableRows.Count; i++)
        {
            var row = definition.Terrain.PlayableRows[i];
            if (row < 0 || row >= rows)
            {
                problems.Add(new LevelProblem(source, $"$.terrain.playableRows[{i}]",
                    $"row {row} outside 0..{rows - 1}"));
            }
            else if (!seen.Add(row))
            {
                problems.Add(new LevelProblem(source, $"$.terrain.playableRows[{i}]", $"duplicate playable row {row}"));
            }
        }

        return rows;
    }

    private static void ValidateGraves(LevelDefinition definition, string source, int rows, List<LevelProblem> problems)
    {
        if (definition.Graves is null)
        {
            return;
        }

        if (definition.Graves.RevealTicks is < 0 or > 2000)
        {
            problems.Add(new LevelProblem(source, "$.graves.revealTicks",
                $"revealTicks {definition.Graves.RevealTicks} outside 0..2000"));
        }

        if (definition.Graves.Columns.Count == 0)
        {
            problems.Add(new LevelProblem(source, "$.graves.columns", "must not be empty when graves is present"));
            return;
        }

        var perColumn = new Dictionary<int, int>();
        for (var i = 0; i < definition.Graves.Columns.Count; i++)
        {
            var site = definition.Graves.Columns[i];
            var path = $"$.graves.columns[{i}]";
            if (site.Column < 0 || site.Column >= BoardGeometry.Columns)
            {
                problems.Add(new LevelProblem(source, path + ".column",
                    $"column {site.Column} outside 0..{BoardGeometry.Columns - 1}"));
            }

            if (site.Count is < 1 or > 50)
            {
                problems.Add(new LevelProblem(source, path + ".count", $"count {site.Count} outside 1..50"));
            }

            if (site.CounterRandomRange is < 0 or > 1000)
            {
                problems.Add(new LevelProblem(source, path + ".counterRandomRange",
                    $"counterRandomRange {site.CounterRandomRange} outside 0..1000"));
            }

            var column = site.Column;
            perColumn.TryGetValue(column, out var existing);
            perColumn[column] = existing + site.Count;
        }

        foreach (var pair in perColumn)
        {
            if (pair.Value > rows)
            {
                problems.Add(new LevelProblem(source, "$.graves.columns",
                    $"column {pair.Key} requests {pair.Value} gravestones but the board has only {rows} rows"));
            }
        }
    }

    private static void ValidateSeedBank(LevelDefinition definition, string source, List<LevelProblem> problems)
    {
        if (definition.SeedBank is null)
        {
            problems.Add(new LevelProblem(source, "$.seedBank", "seedBank is required"));
            return;
        }

        var bank = definition.SeedBank;
        if (!LevelVocab.Contains(LevelVocab.SeedBankModes, bank.Mode))
        {
            problems.Add(new LevelProblem(source, "$.seedBank.mode",
                $"unknown seed bank mode '{bank.Mode}'; known: {LevelVocab.Allowed(LevelVocab.SeedBankModes)}"));
        }

        if (bank.Capacity is < 1 or > SimConstants.SeedBankCapacity)
        {
            problems.Add(new LevelProblem(source, "$.seedBank.capacity",
                $"capacity {bank.Capacity} outside 1..{SimConstants.SeedBankCapacity}"));
        }

        if (string.Equals(bank.Mode, "conveyor", StringComparison.Ordinal))
        {
            if (bank.Chooser is not null)
                problems.Add(new LevelProblem(source, "$.seedBank.chooser", "only valid when seedBank.mode=chooser"));
            // conveyor mode supplies its own dynamic cards (Conveyor pool); static seeds are not required.
            return;
        }

        var capacity = Math.Clamp(bank.Capacity, 1, SimConstants.SeedBankCapacity);
        if (string.Equals(bank.Mode, "chooser", StringComparison.Ordinal))
        {
            if (bank.Seeds.Count > 0)
            {
                problems.Add(new LevelProblem(source, "$.seedBank.seeds",
                    "chooser mode uses seedBank.chooser.pool; seedBank.seeds is only for locked/auto"));
            }

            if (bank.Chooser is null)
            {
                problems.Add(new LevelProblem(source, "$.seedBank.chooser", "required when seedBank.mode=chooser"));
                return;
            }

            if (bank.Chooser.Required < 1 || bank.Chooser.Required > capacity)
            {
                problems.Add(new LevelProblem(source, "$.seedBank.chooser.required",
                    $"required {bank.Chooser.Required} outside 1..{capacity}"));
            }

            CheckUniqueStrings(bank.Chooser.Pool, "$.seedBank.chooser.pool", source, problems);
            if (bank.Chooser.Pool.Count > 0 && bank.Chooser.Required > bank.Chooser.Pool.Count)
            {
                problems.Add(new LevelProblem(source, "$.seedBank.chooser.required",
                    $"required {bank.Chooser.Required} exceeds chooser pool size {bank.Chooser.Pool.Count}"));
            }

            return;
        }

        if (bank.Chooser is not null)
        {
            problems.Add(new LevelProblem(source, "$.seedBank.chooser", "only valid when seedBank.mode=chooser"));
        }

        // v1.0.28 I,Zombie: the zombie packet bank is generated by the mode (IZombieRules), so
        // the JSON seedBank carries only the slot capacity and no plant seeds.
        var izombieMode = string.Equals((definition.MinigameMode ?? string.Empty).Trim(),
            "izombie", StringComparison.OrdinalIgnoreCase);
        if (bank.Seeds.Count == 0 && !izombieMode)
        {
            problems.Add(new LevelProblem(source, "$.seedBank.seeds", "at least one seed id is required for locked/auto mode"));
        }

        if (bank.Seeds.Count > capacity)
        {
            problems.Add(new LevelProblem(source, "$.seedBank.seeds",
                $"seeds count {bank.Seeds.Count} exceeds capacity {capacity}"));
        }

        CheckUniqueStrings(bank.Seeds, "$.seedBank.seeds", source, problems);
    }

    private static void ValidateAllowedZombies(LevelDefinition definition, string source, List<LevelProblem> problems)
    {
        CheckUniqueStrings(definition.AllowedZombies, "$.allowedZombies", source, problems);
    }

    private static void ValidateWaves(LevelDefinition definition, string source, List<LevelProblem> problems)
    {
        if (definition.Waves is null)
        {
            problems.Add(new LevelProblem(source, "$.waves", "waves is required"));
            return;
        }

        var waves = definition.Waves;
        if (!LevelVocab.Contains(LevelVocab.WaveModes, waves.Mode))
        {
            problems.Add(new LevelProblem(source, "$.waves.mode",
                $"unknown wave mode '{waves.Mode}'; known: {LevelVocab.Allowed(LevelVocab.WaveModes)}"));
        }

        if (waves.Count is < 1 or > SimConstants.MaxZombieWaves)
        {
            problems.Add(new LevelProblem(source, "$.waves.count",
                $"count {waves.Count} outside 1..{SimConstants.MaxZombieWaves}"));
        }

        if (waves.FirstCountdown is < 0 or > MaxTickValue)
        {
            problems.Add(new LevelProblem(source, "$.waves.firstCountdown",
                $"firstCountdown {waves.FirstCountdown} outside 0..{MaxTickValue}"));
        }



        if (waves.HugeWave is null)
        {
            problems.Add(new LevelProblem(source, "$.waves.hugeWave", "must not be null"));
        }
        else
        {
            if (waves.HugeWave.WarningTicks is < 0 or > MaxTickValue)
            {
                problems.Add(new LevelProblem(source, "$.waves.hugeWave.warningTicks",
                    $"warningTicks {waves.HugeWave.WarningTicks} outside 0..{MaxTickValue}"));
            }
            if (waves.HugeWave.TriggerAtCountdown is < 0 or > 100_000)
            {
                problems.Add(new LevelProblem(source, "$.waves.hugeWave.triggerAtCountdown",
                    $"triggerAtCountdown {waves.HugeWave.TriggerAtCountdown} outside 0..100000"));
            }
            ValidateHugeWaveWarningKey(waves.HugeWave.WarningTextKey, "$.waves.hugeWave.warningTextKey", source, problems);
        }

        ValidateHealthAdvance(waves.HealthAdvance, "$.waves.healthAdvance", source, problems);

        if (string.Equals(waves.Mode, "script", StringComparison.Ordinal))
        {
            if (waves.Points is not null)
            {
                problems.Add(new LevelProblem(source, "$.waves.points", "only valid when waves.mode=points"));
            }

            if (waves.Script.Count != waves.Count)
            {
                problems.Add(new LevelProblem(source, "$.waves.script",
                    $"script has {waves.Script.Count} waves but waves.count is {waves.Count}"));
            }

            if (waves.Script.Count > 0 && waves.Script[0].Countdown != waves.FirstCountdown)
            {
                problems.Add(new LevelProblem(source, "$.waves.script[0].countdown",
                    $"first script wave countdown {waves.Script[0].Countdown} must equal waves.firstCountdown {waves.FirstCountdown}"));
            }

            for (var i = 0; i < waves.Script.Count; i++)
            {
                var wave = waves.Script[i];
                if (wave.Countdown is < 0 or > MaxTickValue)
                {
                    problems.Add(new LevelProblem(source, $"$.waves.script[{i}].countdown",
                        $"countdown {wave.Countdown} outside 0..{MaxTickValue}"));
                }

                if (wave.Zombies.Count > SimConstants.MaxZombiesInWave)
                {
                    problems.Add(new LevelProblem(source, $"$.waves.script[{i}].zombies",
                        $"{wave.Zombies.Count} zombies exceeds the {SimConstants.MaxZombiesInWave} per-wave limit"));
                }

                for (var j = 0; j < wave.Zombies.Count; j++)
                {
                    if (string.IsNullOrWhiteSpace(wave.Zombies[j]))
                    {
                        problems.Add(new LevelProblem(source, $"$.waves.script[{i}].zombies[{j}]", "zombie id must not be empty"));
                    }
                }
            }

            return;
        }

        if (string.Equals(waves.Mode, "points", StringComparison.Ordinal))
        {
            if (waves.Script.Count > 0)
            {
                problems.Add(new LevelProblem(source, "$.waves.script", "only valid when waves.mode=script"));
            }

            if (waves.Points is null)
            {
                problems.Add(new LevelProblem(source, "$.waves.points", "required when waves.mode=points"));
                return;
            }

            ValidatePoints(definition, waves, source, problems);
        }
    }

    private static void ValidatePoints(LevelDefinition definition, LevelWavesDefinition waves, string source, List<LevelProblem> problems)
    {
        var points = waves.Points!;
        if (points.BasePoints is < 1 or > 100)
        {
            problems.Add(new LevelProblem(source, "$.waves.points.basePoints", $"basePoints {points.BasePoints} outside 1..100"));
        }

        if (points.PointsEveryWaves is < 1 or > 100)
        {
            problems.Add(new LevelProblem(source, "$.waves.points.pointsEveryWaves",
                $"pointsEveryWaves {points.PointsEveryWaves} outside 1..100"));
        }

        if (points.PointsStep is < 0 or > 100)
        {
            problems.Add(new LevelProblem(source, "$.waves.points.pointsStep", $"pointsStep {points.PointsStep} outside 0..100"));
        }

        if (points.MaxZombiesPerWave is < 1 or > SimConstants.MaxZombiesInWave)
        {
            problems.Add(new LevelProblem(source, "$.waves.points.maxZombiesPerWave",
                $"maxZombiesPerWave {points.MaxZombiesPerWave} outside 1..{SimConstants.MaxZombiesInWave}"));
        }

        if (points.FlagWaveEvery is < 0 or > 100)
        {
            problems.Add(new LevelProblem(source, "$.waves.points.flagWaveEvery",
                $"flagWaveEvery {points.FlagWaveEvery} outside 0..100"));
        }

        if (points.FlagPointMultiplier is < 1 or > 10)
        {
            problems.Add(new LevelProblem(source, "$.waves.points.flagPointMultiplier",
                $"flagPointMultiplier {points.FlagPointMultiplier} outside 1..10"));
        }

        if (points.FlagPlainZombieCap is < 0 or > SimConstants.MaxZombiesInWave)
        {
            problems.Add(new LevelProblem(source, "$.waves.points.flagPlainZombieCap",
                $"flagPlainZombieCap {points.FlagPlainZombieCap} outside 0..{SimConstants.MaxZombiesInWave}"));
        }

        if (points.FlagPlainZombieCap > 0 && string.IsNullOrWhiteSpace(points.FlagPlainZombie))
        {
            problems.Add(new LevelProblem(source, "$.waves.points.flagPlainZombie",
                "required when flagPlainZombieCap > 0"));
        }

        var seenFlags = new HashSet<int>();
        for (var i = 0; i < points.FlagWaves.Count; i++)
        {
            var index = points.FlagWaves[i];
            if (index < 0 || index >= waves.Count)
            {
                problems.Add(new LevelProblem(source, $"$.waves.points.flagWaves[{i}]",
                    $"flag wave index {index} outside 0..{waves.Count - 1}"));
            }
            else if (!seenFlags.Add(index))
            {
                problems.Add(new LevelProblem(source, $"$.waves.points.flagWaves[{i}]", $"duplicate flag wave index {index}"));
            }
        }

        foreach (var pair in points.PointsByWave)
        {
            if (!int.TryParse(pair.Key, out var waveIndex))
            {
                problems.Add(new LevelProblem(source, $"$.waves.points.pointsByWave['{pair.Key}']",
                    "key must be a wave index (0-based integer)"));
                continue;
            }

            if (waveIndex < 0 || waveIndex >= waves.Count)
            {
                problems.Add(new LevelProblem(source, $"$.waves.points.pointsByWave['{pair.Key}']",
                    $"wave index {waveIndex} outside 0..{waves.Count - 1}"));
            }

            if (pair.Value is < 0 or > 1000)
            {
                problems.Add(new LevelProblem(source, $"$.waves.points.pointsByWave['{pair.Key}']",
                    $"points {pair.Value} outside 0..1000"));
            }
        }

        if (points.Countdown is null)
        {
            problems.Add(new LevelProblem(source, "$.waves.points.countdown", "must not be null"));
        }
        else
        {
            if (points.Countdown.Normal is < 0 or > MaxTickValue)
            {
                problems.Add(new LevelProblem(source, "$.waves.points.countdown.normal",
                    $"normal {points.Countdown.Normal} outside 0..{MaxTickValue}"));
            }

            if (points.Countdown.RandomRange is < 0 or > MaxTickValue)
            {
                problems.Add(new LevelProblem(source, "$.waves.points.countdown.randomRange",
                    $"randomRange {points.Countdown.RandomRange} outside 0..{MaxTickValue}"));
            }

            if (points.Countdown.AfterFlag is < 0 or > MaxTickValue)
            {
                problems.Add(new LevelProblem(source, "$.waves.points.countdown.afterFlag",
                    $"afterFlag {points.Countdown.AfterFlag} outside 0..{MaxTickValue}"));
            }
        }

        if (points.Introduction is null)
        {
            problems.Add(new LevelProblem(source, "$.waves.points.introduction", "must not be null"));
        }

        if (!LevelVocab.Contains(LevelVocab.ZombiePoolStrategies, points.ZombiePool))
        {
            problems.Add(new LevelProblem(source, "$.waves.points.zombiePool",
                $"unknown pool strategy '{points.ZombiePool}'; known: {LevelVocab.Allowed(LevelVocab.ZombiePoolStrategies)}"));
        }

        if (string.Equals(points.ZombiePool, "allowedZombies", StringComparison.Ordinal) &&
            definition.AllowedZombies.Count == 0)
        {
            problems.Add(new LevelProblem(source, "$.waves.points.zombiePool",
                "pool strategy allowedZombies requires a non-empty allowedZombies list; " +
                "use \"autoByStartingLevel\" for levels that have no explicit list yet"));
        }

        if (points.PointMultiplier is < 0.1 or > 100)
        {
            problems.Add(new LevelProblem(source, "$.waves.points.pointMultiplier",
                $"pointMultiplier {points.PointMultiplier} outside 0.1..100"));
        }

        ValidateBudgets(waves, source, problems);
    }

    private static void ValidateBudgets(LevelWavesDefinition waves, string source, List<LevelProblem> problems)
    {
        var points = waves.Points!;
        if (points.Budgets.Count == 0)
        {
            return;
        }

        if (points.Budgets.Count != waves.Count)
        {
            problems.Add(new LevelProblem(source, "$.waves.points.budgets",
                $"budgets has {points.Budgets.Count} entries but waves.count is {waves.Count}"));
        }

        var seen = new HashSet<int>();
        foreach (var budget in points.Budgets)
        {
            var path = $"$.waves.points.budgets[{budget.Index}]";
            if (budget.Index < 0 || budget.Index >= waves.Count)
            {
                problems.Add(new LevelProblem(source, path + ".index",
                    $"index {budget.Index} outside 0..{waves.Count - 1}"));
            }
            else if (!seen.Add(budget.Index))
            {
                problems.Add(new LevelProblem(source, path + ".index", $"duplicate budget index {budget.Index}"));
            }

            if (budget.BasePoints is < 0 or > 1000)
            {
                problems.Add(new LevelProblem(source, path + ".basePoints", $"basePoints {budget.BasePoints} outside 0..1000"));
            }

            if (budget.PlainNormals is < 0 or > SimConstants.MaxZombiesInWave)
            {
                problems.Add(new LevelProblem(source, path + ".plainNormals",
                    $"plainNormals {budget.PlainNormals} outside 0..{SimConstants.MaxZombiesInWave}"));
            }

            // pointsAfterFlag / pointsAfterMultiplier / pointsAfterMissing are the reverse-engineered
            // accounting trace: they may go negative when forced cost exceeds the budget (e.g. 1-8
            // final wave). Only spendBudget (the operative value) must be non-negative.
            if (budget.PointsAfterFlag is < -1_000_000 or > 1_000_000)
            {
                problems.Add(new LevelProblem(source, path + ".pointsAfterFlag",
                    $"pointsAfterFlag {budget.PointsAfterFlag} outside -1000000..1000000"));
            }

            if (budget.PointMultiplier is < 0.1 or > 100)
            {
                problems.Add(new LevelProblem(source, path + ".pointMultiplier",
                    $"pointMultiplier {budget.PointMultiplier} outside 0.1..100"));
            }

            if (budget.PointsAfterMultiplier is < -1_000_000 or > 1_000_000)
            {
                problems.Add(new LevelProblem(source, path + ".pointsAfterMultiplier",
                    $"pointsAfterMultiplier {budget.PointsAfterMultiplier} outside -1000000..1000000"));
            }

            if (budget.PointsAfterMissing is < -1_000_000 or > 1_000_000)
            {
                problems.Add(new LevelProblem(source, path + ".pointsAfterMissing",
                    $"pointsAfterMissing {budget.PointsAfterMissing} outside -1000000..1000000"));
            }

            if (budget.SpendBudget is < 0 or > 1_000_000)
            {
                problems.Add(new LevelProblem(source, path + ".spendBudget",
                    $"spendBudget {budget.SpendBudget} outside 0..1000000"));
            }

            if (budget.ForcedZombies.Count > SimConstants.MaxZombiesInWave ||
                budget.MissingZombies.Count > SimConstants.MaxZombiesInWave)
            {
                problems.Add(new LevelProblem(source, path,
                    $"forced+missing zombies exceed the {SimConstants.MaxZombiesInWave} per-wave limit"));
            }

            CheckEntries(budget.ForcedZombies, path + ".forcedZombies", source, problems);
            CheckEntries(budget.MissingZombies, path + ".missingZombies", source, problems);

            var expectedFlag = ResolveExpectedFlag(points, budget.Index);
            if (expectedFlag.HasValue && expectedFlag.Value != budget.IsFlag)
            {
                problems.Add(new LevelProblem(source, path + ".isFlag",
                    $"isFlag {budget.IsFlag} disagrees with flagWaves/flagWaveEvery (expected {expectedFlag.Value})"));
            }
        }
    }

    private static bool? ResolveExpectedFlag(LevelPointRulesDefinition points, int waveIndex)
    {
        if (points.FlagWaves.Count > 0)
        {
            return points.FlagWaves.Contains(waveIndex);
        }

        if (points.FlagWaveEvery > 0)
        {
            return waveIndex % points.FlagWaveEvery == points.FlagWaveEvery - 1;
        }

        return null;
    }

    private static void CheckEntries(List<string> values, string path, string source, List<LevelProblem> problems)
    {
        for (var i = 0; i < values.Count; i++)
        {
            if (string.IsNullOrWhiteSpace(values[i]))
            {
                problems.Add(new LevelProblem(source, $"{path}[{i}]", "zombie id must not be empty"));
            }
        }
    }

    private static void ValidateHugeWaveWarningKey(string? key, string path, string source, List<LevelProblem> problems)
    {
        if (string.IsNullOrEmpty(key))
            return; // empty = explicitly no warning text
        var valid = key.Length <= 64 && key[0] is >= 'A' and <= 'Z';
        if (valid)
        {
            foreach (var ch in key)
            {
                if (ch is >= 'A' and <= 'Z' or >= '0' and <= '9' or '_')
                    continue;
                valid = false;
                break;
            }
        }
        if (!valid)
        {
            problems.Add(new LevelProblem(source, path,
                $"warningTextKey '{key}' must be 1..64 chars of A-Z, 0-9, _ (starting with a letter), or empty to disable"));
        }
    }

    private static void ValidateHealthAdvance(
        LevelHealthAdvanceDefinition? health,
        string path,
        string source,
        List<LevelProblem> problems)
    {
        if (health is null)
        {
            problems.Add(new LevelProblem(source, path, "must not be null"));
            return;
        }

        if (health.MinFraction is < 0 or > 1)
        {
            problems.Add(new LevelProblem(source, path + ".minFraction", $"minFraction {health.MinFraction} outside 0..1"));
        }

        if (health.MaxFraction is < 0 or > 1)
        {
            problems.Add(new LevelProblem(source, path + ".maxFraction", $"maxFraction {health.MaxFraction} outside 0..1"));
        }

        if (health.MinFraction > health.MaxFraction)
        {
            problems.Add(new LevelProblem(source, path + ".minFraction", "minFraction must be <= maxFraction"));
        }

        if (health.FloorCountdown is < 0 or > MaxTickValue)
        {
            problems.Add(new LevelProblem(source, path + ".floorCountdown",
                $"floorCountdown {health.FloorCountdown} outside 0..{MaxTickValue}"));
        }

        if (health.MinElapsedTicks is < 0 or > MaxTickValue)
        {
            problems.Add(new LevelProblem(source, path + ".minElapsedTicks",
                $"minElapsedTicks {health.MinElapsedTicks} outside 0..{MaxTickValue}"));
        }
    }

    private static void ValidateTutorial(LevelDefinition definition, string source, List<LevelProblem> problems)
    {
        if (definition.Tutorial is null)
        {
            return;
        }

        if (definition.Tutorial.RequiredPlants is < 0 or > 10)
        {
            problems.Add(new LevelProblem(source, "$.tutorial.requiredPlants",
                $"requiredPlants {definition.Tutorial.RequiredPlants} outside 0..10"));
        }

        var blockStates = new HashSet<int>();
        for (var i = 0; i < definition.Tutorial.BlockSpawningStates.Count; i++)
        {
            var state = definition.Tutorial.BlockSpawningStates[i];
            if (state is < 0 or > 255)
            {
                problems.Add(new LevelProblem(source, $"$.tutorial.blockSpawningStates[{i}]",
                    $"state {state} outside 0..255"));
            }
            else if (!blockStates.Add(state))
            {
                problems.Add(new LevelProblem(source, $"$.tutorial.blockSpawningStates[{i}]",
                    $"duplicate state {state}"));
            }
        }

        for (var i = 0; i < definition.Tutorial.Steps.Count; i++)
        {
            var step = definition.Tutorial.Steps[i];
            var path = $"$.tutorial.steps[{i}]";

            if (step.State is < 0 or > 255)
            {
                problems.Add(new LevelProblem(source, path + ".state", $"state {step.State} outside 0..255"));
            }

            if (step.OnEnter is not null)
            {
                CheckOptionalTick(step.OnEnter.SunCountdownTicks, path + ".onEnter.sunCountdownTicks", source, problems);
                CheckOptionalTick(step.OnEnter.ZombieCountdownTicks, path + ".onEnter.zombieCountdownTicks", source, problems);
                CheckOptionalTick(step.OnEnter.ZombieCountdownStartTicks, path + ".onEnter.zombieCountdownStartTicks", source, problems);
            }
            if (!LevelVocab.Contains(LevelVocab.TutorialTriggers, step.Trigger))
            {
                problems.Add(new LevelProblem(source, path + ".trigger",
                    $"unknown trigger '{step.Trigger}'; known: {LevelVocab.Allowed(LevelVocab.TutorialTriggers)}"));
            }

            if (!LevelVocab.Contains(LevelVocab.TutorialActions, step.Action))
            {
                problems.Add(new LevelProblem(source, path + ".action",
                    $"unknown action '{step.Action}'; known: {LevelVocab.Allowed(LevelVocab.TutorialActions)}"));
            }

            if (!LevelVocab.Contains(LevelVocab.TutorialHighlights, step.Highlight))
            {
                problems.Add(new LevelProblem(source, path + ".highlight",
                    $"unknown highlight '{step.Highlight}'; known: <empty>, {LevelVocab.Allowed(LevelVocab.TutorialHighlights)}"));
            }

            if (string.Equals(step.Trigger, "tick", StringComparison.Ordinal) && step.AtTick < 0)
            {
                problems.Add(new LevelProblem(source, path + ".atTick", "required when trigger=tick"));
            }

            if (step.AtTick >= 0 && step.AtTick > MaxTickValue)
            {
                problems.Add(new LevelProblem(source, path + ".atTick", $"atTick {step.AtTick} outside 0..{MaxTickValue}"));
            }

            if (string.Equals(step.Trigger, "waveStarted", StringComparison.Ordinal) && definition.Waves is not null &&
                (step.AtWave < 0 || step.AtWave >= definition.Waves.Count))
            {
                problems.Add(new LevelProblem(source, path + ".atWave",
                    $"atWave {step.AtWave} outside 0..{definition.Waves.Count - 1}"));
            }

        }
    }

    private static void CheckOptionalTick(int? value, string path, string source, List<LevelProblem> problems)
    {
        if (value is < 0 or > MaxTickValue)
        {
            problems.Add(new LevelProblem(source, path, $"tick value {value} outside 0..{MaxTickValue}"));
        }
    }

    private static void ValidateSpecialEvents(
        LevelDefinition definition,
        string source,
        int rows,
        List<LevelProblem> problems)
    {
        for (var i = 0; i < definition.SpecialEvents.Count; i++)
        {
            var specialEvent = definition.SpecialEvents[i];
            var path = $"$.specialEvents[{i}]";
            if (!LevelVocab.Contains(LevelVocab.SpecialEventTypes, specialEvent.Type))
            {
                problems.Add(new LevelProblem(source, path + ".type",
                    $"unknown event type '{specialEvent.Type}'; known: {LevelVocab.Allowed(LevelVocab.SpecialEventTypes)}"));
                continue;
            }

            if (specialEvent.AtTick < 0 && specialEvent.AtWave < 0)
            {
                problems.Add(new LevelProblem(source, path, "needs atTick >= 0 or atWave >= 0"));
            }

            if (specialEvent.AtTick > MaxTickValue)
            {
                problems.Add(new LevelProblem(source, path + ".atTick", $"atTick {specialEvent.AtTick} outside 0..{MaxTickValue}"));
            }

            if (specialEvent.AtWave >= 0 && definition.Waves is not null && specialEvent.AtWave >= definition.Waves.Count)
            {
                problems.Add(new LevelProblem(source, path + ".atWave",
                    $"atWave {specialEvent.AtWave} outside 0..{definition.Waves.Count - 1}"));
            }

            switch (specialEvent.Type)
            {
                case "spawnZombie":
                    if (string.IsNullOrWhiteSpace(specialEvent.Zombie))
                    {
                        problems.Add(new LevelProblem(source, path + ".zombie", "required for spawnZombie"));
                    }

                    if (specialEvent.Count is < 1 or > SimConstants.MaxZombiesInWave)
                    {
                        problems.Add(new LevelProblem(source, path + ".count",
                            $"count {specialEvent.Count} outside 1..{SimConstants.MaxZombiesInWave}"));
                    }

                    if (specialEvent.Row < -1 || specialEvent.Row >= rows)
                    {
                        problems.Add(new LevelProblem(source, path + ".row",
                            $"row {specialEvent.Row} outside -1..{rows - 1}"));
                    }

                    break;
                case "hint":
                    if (string.IsNullOrWhiteSpace(specialEvent.Text))
                    {
                        problems.Add(new LevelProblem(source, path + ".text", "required for hint"));
                    }

                    break;
                case "grantSun":
                    if (specialEvent.Value is < 1 or > 10_000)
                    {
                        problems.Add(new LevelProblem(source, path + ".value",
                            $"value {specialEvent.Value} outside 1..10000"));
                    }

                    break;
                case "playSound":
                    if (string.IsNullOrWhiteSpace(specialEvent.Sound))
                    {
                        problems.Add(new LevelProblem(source, path + ".sound", "required for playSound"));
                    }

                    break;
            }
        }
    }

    private static void ValidateReward(LevelDefinition definition, string source, List<LevelProblem> problems)
    {
        if (definition.Reward is null)
        {
            return;
        }

        var reward = definition.Reward;
        CheckUniqueStrings(reward.Seeds, "$.reward.seeds", source, problems);
        CheckUniqueStrings(reward.UnlockIds, "$.reward.unlockIds", source, problems);
        if (reward.Money is < 0 or > 999_999)
        {
            problems.Add(new LevelProblem(source, "$.reward.money",
                $"money {reward.Money} outside 0..999999"));
        }

        var kind = reward.EffectiveKind;
        if (!LevelVocab.Contains(LevelVocab.RewardKinds, kind))
        {
            problems.Add(new LevelProblem(source, "$.reward.kind",
                $"unknown reward kind '{reward.Kind}'; known: {LevelVocab.Allowed(LevelVocab.RewardKinds)}"));
        }

        if (!string.IsNullOrWhiteSpace(reward.Fade) &&
            !LevelVocab.Contains(LevelVocab.RewardFades, reward.Fade.Trim().ToLowerInvariant()))
        {
            problems.Add(new LevelProblem(source, "$.reward.fade",
                $"unknown reward fade '{reward.Fade}'; known: {LevelVocab.Allowed(LevelVocab.RewardFades)}"));
        }

        if (!string.IsNullOrWhiteSpace(reward.DropPickupEffect) &&
            !LevelVocab.Contains(LevelVocab.RewardPickupEffects, reward.DropPickupEffect.Trim().ToLowerInvariant()))
        {
            problems.Add(new LevelProblem(source, "$.reward.dropPickupEffect",
                $"unknown reward pickup effect '{reward.DropPickupEffect}'; known: {LevelVocab.Allowed(LevelVocab.RewardPickupEffects)}"));
        }

        if (!string.IsNullOrWhiteSpace(reward.SeedId) &&
            !reward.Seeds.Any(seed => string.Equals(seed, reward.SeedId.Trim(), StringComparison.Ordinal)))
        {
            problems.Add(new LevelProblem(source, "$.reward.seedId",
                "seedId must be one of reward.seeds"));
        }

        if (kind == "seed" && string.IsNullOrWhiteSpace(reward.EffectiveSeedId))
        {
            problems.Add(new LevelProblem(source, "$.reward.seeds",
                "at least one seed is required for reward.kind='seed'"));
        }

        if (kind == "note" && string.IsNullOrWhiteSpace(reward.DropTexture))
        {
            problems.Add(new LevelProblem(source, "$.reward.dropTexture",
                "dropTexture is required for reward.kind='note'"));
        }

        if (kind == "almanac" && string.IsNullOrWhiteSpace(reward.EffectiveDropTexture))
        {
            problems.Add(new LevelProblem(source, "$.reward.dropTexture",
                "dropTexture is required for reward.kind='almanac'"));
        }

        if (!string.IsNullOrWhiteSpace(reward.AwardAction) &&
            !LevelVocab.Contains(LevelVocab.RewardActions, reward.AwardAction.Trim()))
        {
            problems.Add(new LevelProblem(source, "$.reward.awardAction",
                $"unknown reward awardAction '{reward.AwardAction}'; known: {LevelVocab.Allowed(LevelVocab.RewardActions)}"));
        }

        if (reward.AwardStoreIntro is { } storeIntro && storeIntro is < 0 or > 10_000)
        {
            problems.Add(new LevelProblem(source, "$.reward.awardStoreIntro",
                $"awardStoreIntro {storeIntro} outside 0..10000"));
        }

        if (reward.AwardStoreIntro != null &&
            !string.Equals(reward.EffectiveAwardAction, "openStore", StringComparison.Ordinal))
        {
            problems.Add(new LevelProblem(source, "$.reward.awardStoreIntro",
                "awardStoreIntro is only used with awardAction='openStore'"));
        }

        if (kind == "taco")
        {
            // 4-4 Taco: COIN_TACO + AwardScreen page + the store 601 -> 603 diamond. It is not a
            // seed packet and never adds plant unlocks (Zombie::TrySpawnLevelAward COIN_TACO).
            if (reward.Seeds.Count > 0)
                problems.Add(new LevelProblem(source, "$.reward.seeds",
                    "seeds must be empty for reward.kind='taco' (the taco is not a seed packet)"));
            if (!string.Equals(reward.EffectiveAwardAction, "openStore", StringComparison.Ordinal))
                problems.Add(new LevelProblem(source, "$.reward.awardAction",
                    "reward.kind='taco' requires awardAction='openStore' (after the AwardScreen the store intro redeems the taco)"));
            if (reward.EffectiveAwardStoreIntro != TacoRewardRules.StoreIntroDialog)
                problems.Add(new LevelProblem(source, "$.reward.awardStoreIntro",
                    $"reward.kind='taco' requires awardStoreIntro {TacoRewardRules.StoreIntroDialog} (CRAZY_DAVE_601..606; 603 redeems)"));
        }

        if (reward.DropScale is { } dropScale && (!float.IsFinite(dropScale) || dropScale <= 0f || dropScale > 4f))
        {
            problems.Add(new LevelProblem(source, "$.reward.dropScale",
                $"dropScale {dropScale} outside 0..4 (must be > 0)"));
        }

        if (reward.DropTextureCelCount is { } dropTextureCelCount)
        {
            if (dropTextureCelCount is < 1 or > 64)
                problems.Add(new LevelProblem(source, "$.reward.dropTextureCelCount",
                    $"dropTextureCelCount {dropTextureCelCount} outside 1..64"));
            else if (reward.DropTextureCel < 0 || reward.DropTextureCel >= dropTextureCelCount)
                problems.Add(new LevelProblem(source, "$.reward.dropTextureCel",
                    $"dropTextureCel {reward.DropTextureCel} outside 0..{dropTextureCelCount - 1}"));
        }
        else if (reward.DropTextureCel != 0)
        {
            problems.Add(new LevelProblem(source, "$.reward.dropTextureCel",
                "dropTextureCel requires dropTextureCelCount > 1"));
        }

        if (reward.DropOffsetX is { } dropOffsetX && (!float.IsFinite(dropOffsetX) || dropOffsetX is < -10_000f or > 10_000f))
        {
            problems.Add(new LevelProblem(source, "$.reward.dropOffsetX",
                $"dropOffsetX {dropOffsetX} outside -10000..10000"));
        }

        if (reward.DropOffsetY is { } dropOffsetY && (!float.IsFinite(dropOffsetY) || dropOffsetY is < -10_000f or > 10_000f))
        {
            problems.Add(new LevelProblem(source, "$.reward.dropOffsetY",
                $"dropOffsetY {dropOffsetY} outside -10000..10000"));
        }

        if (reward.DropPickupOffsetX is { } dropPickupOffsetX && (!float.IsFinite(dropPickupOffsetX) || dropPickupOffsetX is < -10_000f or > 10_000f))
        {
            problems.Add(new LevelProblem(source, "$.reward.dropPickupOffsetX",
                $"dropPickupOffsetX {dropPickupOffsetX} outside -10000..10000"));
        }

        if (reward.DropPickupOffsetY is { } dropPickupOffsetY && (!float.IsFinite(dropPickupOffsetY) || dropPickupOffsetY is < -10_000f or > 10_000f))
        {
            problems.Add(new LevelProblem(source, "$.reward.dropPickupOffsetY",
                $"dropPickupOffsetY {dropPickupOffsetY} outside -10000..10000"));
        }

        if (reward.AwardArtX is { } awardArtX && (!float.IsFinite(awardArtX) || awardArtX is < -10_000f or > 10_000f))
        {
            problems.Add(new LevelProblem(source, "$.reward.awardArtX",
                $"awardArtX {awardArtX} outside -10000..10000"));
        }

        if (reward.AwardArtY is { } awardArtY && (!float.IsFinite(awardArtY) || awardArtY is < -10_000f or > 10_000f))
        {
            problems.Add(new LevelProblem(source, "$.reward.awardArtY",
                $"awardArtY {awardArtY} outside -10000..10000"));
        }

        if (reward.AwardArtScale is { } awardArtScale && (!float.IsFinite(awardArtScale) || awardArtScale <= 0f || awardArtScale > 4f))
        {
            problems.Add(new LevelProblem(source, "$.reward.awardArtScale",
                $"awardArtScale {awardArtScale} outside 0..4 (must be > 0)"));
        }

        if (reward.AwardArtCelCount is { } awardArtCelCount)
        {
            if (awardArtCelCount is < 1 or > 64)
                problems.Add(new LevelProblem(source, "$.reward.awardArtCelCount",
                    $"awardArtCelCount {awardArtCelCount} outside 1..64"));
            else if (reward.AwardArtCel < 0 || reward.AwardArtCel >= awardArtCelCount)
                problems.Add(new LevelProblem(source, "$.reward.awardArtCel",
                    $"awardArtCel {reward.AwardArtCel} outside 0..{awardArtCelCount - 1}"));
        }
        else if (reward.AwardArtCel != 0)
        {
            problems.Add(new LevelProblem(source, "$.reward.awardArtCel",
                "awardArtCel requires awardArtCelCount > 1"));
        }

        // Generic paper-note AwardScreen geometry (no level-id rules: every note config is validated the same way).
        if (reward.AwardButtonOffsetY is { } awardButtonOffsetY &&
            (!float.IsFinite(awardButtonOffsetY) || awardButtonOffsetY is < -10_000f or > 10_000f))
        {
            problems.Add(new LevelProblem(source, "$.reward.awardButtonOffsetY",
                $"awardButtonOffsetY {awardButtonOffsetY} outside -10000..10000"));
        }
        foreach (var (field, value) in new (string Field, float? Value)[]
                 {
                     ("noteBackgroundX", reward.NoteBackgroundX), ("noteBackgroundY", reward.NoteBackgroundY),
                     ("notePaperX", reward.NotePaperX), ("notePaperY", reward.NotePaperY),
                     ("noteTextX", reward.NoteTextX), ("noteTextY", reward.NoteTextY),
                 })
        {
            if (value is { } position && (!float.IsFinite(position) || position is < -10_000f or > 10_000f))
                problems.Add(new LevelProblem(source, "$.reward." + field, $"{field} {position} outside -10000..10000"));
        }
        foreach (var (field, value) in new (string Field, float? Value)[]
                 {
                     ("noteBackgroundWidth", reward.NoteBackgroundWidth), ("noteBackgroundHeight", reward.NoteBackgroundHeight),
                 })
        {
            if (value is { } size && (!float.IsFinite(size) || size <= 0f || size > 10_000f))
                problems.Add(new LevelProblem(source, "$.reward." + field, $"{field} {size} outside 0..10000 (must be > 0)"));
        }
    }

    private static void ValidateMusic(LevelDefinition definition, string source, List<LevelProblem> problems)
    {
        if (definition.Music is null)
        {
            problems.Add(new LevelProblem(source, "$.music", "must not be null"));
            return;
        }

        if (string.IsNullOrWhiteSpace(definition.Music.Track))
        {
            // r141 4-10: Stormy Night plays no battle BGM (Music::StartGameMusic -> StopAllMusic),
            // so its data carries an explicitly empty track; all other levels still require one.
            if (definition.StormyNight is not { Enabled: true })
                problems.Add(new LevelProblem(source, "$.music.track", "track must not be empty"));
        }

        if (definition.Music.LoopOffsetSeconds is < 0 or > 86_400)
        {
            problems.Add(new LevelProblem(source, "$.music.loopOffsetSeconds",
                $"loopOffsetSeconds {definition.Music.LoopOffsetSeconds} outside 0..86400"));
        }

        if (definition.Music.VolumeDb is < -80 or > 24)
        {
            problems.Add(new LevelProblem(source, "$.music.volumeDb",
                $"volumeDb {definition.Music.VolumeDb} outside -80..24"));
        }
    }

    private static void ValidateUi(LevelDefinition definition, string source, List<LevelProblem> problems)
    {
        if (definition.Ui is null)
        {
            problems.Add(new LevelProblem(source, "$.ui", "must not be null"));
            return;
        }

        foreach (var pair in definition.Ui.CardPackets)
        {
            var path = $"$.ui.cardPackets['{pair.Key}']";
            if (string.IsNullOrWhiteSpace(pair.Key))
            {
                problems.Add(new LevelProblem(source, path, "seed id must not be empty"));
            }

            if (string.IsNullOrWhiteSpace(pair.Value))
            {
                problems.Add(new LevelProblem(source, path, "texture file must not be empty"));
            }
        }
    }

    private static void ValidatePresentation(
        LevelDefinition definition,
        string source,
        int rows,
        List<LevelProblem> problems)
    {
        if (definition.Presentation is null)
        {
            problems.Add(new LevelProblem(source, "$.presentation", "must not be null"));
            return;
        }

        var presentation = definition.Presentation;
        if (presentation.BackgroundOffsetX is < -10_000 or > 10_000)
        {
            problems.Add(new LevelProblem(source, "$.presentation.backgroundOffsetX",
                $"backgroundOffsetX {presentation.BackgroundOffsetX} outside -10000..10000"));
        }

        if (presentation.BackgroundOffsetY is < -10_000 or > 10_000)
        {
            problems.Add(new LevelProblem(source, "$.presentation.backgroundOffsetY",
                $"backgroundOffsetY {presentation.BackgroundOffsetY} outside -10000..10000"));
        }

        for (var i = 0; i < presentation.SodRows.Count; i++)
        {
            var sod = presentation.SodRows[i];
            var path = $"$.presentation.sodRows[{i}]";
            if (sod.Row < 0 || sod.Row >= rows)
            {
                problems.Add(new LevelProblem(source, path + ".row", $"row {sod.Row} outside 0..{rows - 1}"));
            }

            if (string.IsNullOrWhiteSpace(sod.Texture))
            {
                problems.Add(new LevelProblem(source, path + ".texture", "texture must not be empty"));
            }
        }

        if (presentation.HintBand is not null)
        {
            if (presentation.HintBand.Y is < -1000 or > 1000)
            {
                problems.Add(new LevelProblem(source, "$.presentation.hintBand.y",
                    $"y {presentation.HintBand.Y} outside -1000..1000"));
            }

            if (presentation.HintBand.Height is < 0 or > 1000)
            {
                problems.Add(new LevelProblem(source, "$.presentation.hintBand.height",
                    $"height {presentation.HintBand.Height} outside 0..1000"));
            }
        }

        if (!LevelVocab.Contains(LevelVocab.FlagMeterModes, presentation.FlagMeter))
        {
            problems.Add(new LevelProblem(source, "$.presentation.flagMeter",
                $"unknown flagMeter mode '{presentation.FlagMeter}'; known: {LevelVocab.Allowed(LevelVocab.FlagMeterModes)}"));
        }
    }

    private static void CheckUniqueStrings(
        List<string> values,
        string path,
        string source,
        List<LevelProblem> problems)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < values.Count; i++)
        {
            var value = values[i];
            if (string.IsNullOrWhiteSpace(value))
            {
                problems.Add(new LevelProblem(source, $"{path}[{i}]", "value must not be empty"));
                continue;
            }

            if (!seen.Add(value))
            {
                problems.Add(new LevelProblem(source, $"{path}[{i}]", $"duplicate value '{value}'"));
            }
        }
    }

    private static void ValidateV3(
        LevelDefinition definition,
        string source,
        int rows,
        List<LevelProblem> problems)
    {
        if (definition.SchemaVersion < FirstV3SchemaVersion)
        {
            // v3-only blocks live on the shared LevelDefinition model, so a v2 file could carry
            // them. Do not skip validation because of the old early return: reject the version
            // mismatch explicitly and still validate every present block for field-level errors.
            if (definition.Background is not null)
                problems.Add(new LevelProblem(source, "$.background", "background requires schemaVersion >= 3"));
            if (definition.Intro is not null)
                problems.Add(new LevelProblem(source, "$.intro", "intro requires schemaVersion >= 3"));
            if (definition.Lawn is not null)
                problems.Add(new LevelProblem(source, "$.lawn", "lawn requires schemaVersion >= 3"));
            if (definition.Chooser is not null)
                problems.Add(new LevelProblem(source, "$.chooser", "chooser requires schemaVersion >= 3"));
            if (definition.ReadySetPlant is not null)
                problems.Add(new LevelProblem(source, "$.readySetPlant", "readySetPlant requires schemaVersion >= 3"));
            if (definition.Completion is not null)
                problems.Add(new LevelProblem(source, "$.completion", "completion requires schemaVersion >= 3"));
            if (definition.Capabilities is not null)
                problems.Add(new LevelProblem(source, "$.capabilities", "capabilities requires schemaVersion >= 3"));
        }

        if (definition.Background is { } background)
        {
            if (string.IsNullOrWhiteSpace(background.Texture))
            {
                problems.Add(new LevelProblem(source, "$.background.texture",
                    "texture must not be empty when background is present"));
            }

            if (background.OffsetX is < -10_000 or > 10_000)
            {
                problems.Add(new LevelProblem(source, "$.background.offsetX",
                    $"offsetX {background.OffsetX} outside -10000..10000"));
            }

            if (background.OffsetY is < -10_000 or > 10_000)
            {
                problems.Add(new LevelProblem(source, "$.background.offsetY",
                    $"offsetY {background.OffsetY} outside -10000..10000"));
            }
        }

        if (definition.Intro is { } intro)
        {
            ValidateIntro(intro, source, problems);
        }

        if (definition.Lawn is { } lawn)
        {
            ValidateLawn(lawn, definition, source, rows, problems);
        }

        ValidateModes(definition, source, problems);

        if (definition.Chooser is { } chooser)
        {
            if (!string.IsNullOrWhiteSpace(chooser.Policy) &&
                !LevelVocab.Contains(LevelVocab.ChooserPolicies, chooser.Policy))
            {
                problems.Add(new LevelProblem(source, "$.chooser.policy",
                    $"unknown chooser policy '{chooser.Policy}'; known: {LevelVocab.Allowed(LevelVocab.ChooserPolicies)}"));
            }

            if (chooser.Required is < 0 or > 10)
            {
                problems.Add(new LevelProblem(source, "$.chooser.required",
                    $"required {chooser.Required} outside 0..10"));
            }

            CheckUniqueStrings(chooser.Pool, "$.chooser.pool", source, problems);
            if (!string.IsNullOrWhiteSpace(chooser.Music) &&
                !chooser.Music.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase) &&
                chooser.Music.Contains(' '))
            {
                problems.Add(new LevelProblem(source, "$.chooser.music",
                    "music must be a track id or .ogg file name"));
            }
        }

        if (definition.ReadySetPlant is { } ready)
        {
            if (ready.Enabled && ready.DurationTicks is <= 0 or > MaxTickValue)
            {
                problems.Add(new LevelProblem(source, "$.readySetPlant.durationTicks",
                    $"durationTicks {ready.DurationTicks} outside 1..{MaxTickValue}"));
            }

            if (ready.Enabled && string.IsNullOrWhiteSpace(ready.Cue))
            {
                problems.Add(new LevelProblem(source, "$.readySetPlant.cue",
                    "cue must not be empty when readySetPlant.enabled=true"));
            }
        }
    }

    private static void ValidateIntro(
        LevelIntroDefinition intro,
        string source,
        List<LevelProblem> problems)
    {
        if (intro.Camera is null)
        {
            problems.Add(new LevelProblem(source, "$.intro.camera", "must not be null"));
            return;
        }

        if (!LevelVocab.Contains(LevelVocab.CameraEasings, intro.Camera.Easing))
        {
            problems.Add(new LevelProblem(source, "$.intro.camera.easing",
                $"unknown easing '{intro.Camera.Easing}'; known: {LevelVocab.Allowed(LevelVocab.CameraEasings)}"));
        }

        var keyframes = intro.Camera.Keyframes;
        if (keyframes.Count < 2)
        {
            problems.Add(new LevelProblem(source, "$.intro.camera.keyframes",
                "at least two keyframes are required"));
        }

        for (var i = 0; i < keyframes.Count; i++)
        {
            var frame = keyframes[i];
            var path = $"$.intro.camera.keyframes[{i}]";
            if (frame.Tick is < 0 or > MaxTickValue)
            {
                problems.Add(new LevelProblem(source, path + ".tick",
                    $"tick {frame.Tick} outside 0..{MaxTickValue}"));
            }

            if (i == 0 && frame.Tick != 0)
            {
                problems.Add(new LevelProblem(source, path + ".tick",
                    "the first camera keyframe must start at tick 0"));
            }

            if (i > 0 && frame.Tick <= keyframes[i - 1].Tick)
            {
                problems.Add(new LevelProblem(source, path + ".tick",
                    $"tick {frame.Tick} must be greater than the previous keyframe {keyframes[i - 1].Tick}"));
            }

            if (float.IsNaN(frame.X) || frame.X is < -10_000 or > 10_000)
            {
                problems.Add(new LevelProblem(source, path + ".x",
                    $"x {frame.X} outside -10000..10000"));
            }
        }

        if (intro.DurationTicks is < 0 or > MaxTickValue)
        {
            problems.Add(new LevelProblem(source, "$.intro.durationTicks",
                $"durationTicks {intro.DurationTicks} outside 0..{MaxTickValue}"));
        }

        if (intro.StreetZombies is { } street)
        {
            if (street.Capacity is < 1 or > StreetPreviewInterpreter.MaxPreviewCapacity)
            {
                problems.Add(new LevelProblem(source, "$.intro.streetZombies.capacity",
                    $"capacity {street.Capacity} outside 1..{StreetPreviewInterpreter.MaxPreviewCapacity}"));
            }

            if (street.Types is { Count: > 0 })
            {
                CheckUniqueStrings(street.Types, "$.intro.streetZombies.types", source, problems);
                if (street.Count is not null)
                {
                    problems.Add(new LevelProblem(source, "$.intro.streetZombies.count",
                        "count override cannot be combined with types (multi-type previews derive per-type counts from the wave table)"));
                }
            }
            else if (string.IsNullOrWhiteSpace(street.Type))
            {
                problems.Add(new LevelProblem(source, "$.intro.streetZombies.type",
                    "type must not be empty"));
            }

            if (street.Count is { } explicitCount && explicitCount is < 0 or > 10)
            {
                problems.Add(new LevelProblem(source, "$.intro.streetZombies.count",
                    $"count {explicitCount} outside 0..10 (original preview capacity)"));
            }

            if (street.GridColumns is < 1 or > 5 || street.GridRows is < 1 or > 5)
            {
                problems.Add(new LevelProblem(source, "$.intro.streetZombies.grid",
                    "gridColumns/gridRows must be 1..5 (original 5x5 street grid)"));
            }

            if (street.Count is { } requestedCount &&
                street.GridColumns is >= 1 and <= 5 && street.GridRows is >= 1 and <= 5 &&
                requestedCount > LevelSceneMath.StreetGridCellCount(street.GridColumns, street.GridRows))
            {
                problems.Add(new LevelProblem(source, "$.intro.streetZombies.count",
                    "count exceeds the grid cell count"));
            }

            if (street.OriginX is < -10_000 or > 10_000 || street.OriginY is < -10_000 or > 10_000)
            {
                problems.Add(new LevelProblem(source, "$.intro.streetZombies.origin",
                    "originX/originY outside -10000..10000"));
            }

            if (street.StepX is < 0 or > 1000 || street.StepY is < 0 or > 1000)
            {
                problems.Add(new LevelProblem(source, "$.intro.streetZombies.step",
                    "stepX/stepY outside 0..1000"));
            }

            if (street.JitterOffsetX is < -1000 or > 1000 || street.JitterOffsetY is < -1000 or > 1000)
            {
                problems.Add(new LevelProblem(source, "$.intro.streetZombies.jitterOffset",
                    "jitterOffsetX/jitterOffsetY outside -1000..1000"));
            }

            if (street.JitterX is < 0 or > 1000 || street.JitterY is < 0 or > 1000)
            {
                problems.Add(new LevelProblem(source, "$.intro.streetZombies.jitter",
                    "jitterX/jitterY outside 0..1000"));
            }

            if (string.IsNullOrWhiteSpace(street.IdleAnimation))
            {
                problems.Add(new LevelProblem(source, "$.intro.streetZombies.idleAnimation",
                    "idleAnimation must not be empty"));
            }

            CheckUniqueStrings(street.HideTracks, "$.intro.streetZombies.hideTracks", source, problems);
        }

        if (intro.HouseLabel is { } label)
        {
            if (label.X is < 0 or > 800 || label.Y is < 0 or > 600)
            {
                problems.Add(new LevelProblem(source, "$.intro.houseLabel",
                    "x/y outside the 800x600 logical canvas"));
            }

            if (label.FadeOutTick is < 0 or > MaxTickValue ||
                label.FadeDurationTicks is < 0 or > MaxTickValue)
            {
                problems.Add(new LevelProblem(source, "$.intro.houseLabel",
                    "fadeOutTick/fadeDurationTicks outside 0..MaxTickValue"));
            }
        }

        if (intro.Music is { } music)
        {
            if (string.IsNullOrWhiteSpace(music.Track))
            {
                problems.Add(new LevelProblem(source, "$.intro.music.track", "track must not be empty"));
            }

            if (music.Track.Contains(' ') ||
                music.Track.StartsWith("res://", StringComparison.OrdinalIgnoreCase))
            {
                problems.Add(new LevelProblem(source, "$.intro.music.track",
                    "track must be a track id (chooseyourseeds) or an .ogg file name"));
            }

            if (music.LoopOffsetSeconds is < 0 or > 86_400)
            {
                problems.Add(new LevelProblem(source, "$.intro.music.loopOffsetSeconds",
                    $"loopOffsetSeconds {music.LoopOffsetSeconds} outside 0..86400"));
            }

            if (music.FadeInTicks is < 0 or > MaxTickValue ||
                music.FadeOutTicks is < 0 or > MaxTickValue ||
                music.FadeOutStartTick is < -1 or > MaxTickValue)
            {
                problems.Add(new LevelProblem(source, "$.intro.music.fade",
                    "fadeInTicks/fadeOutTicks must be 0..MaxTickValue and fadeOutStartTick -1..MaxTickValue"));
            }
        }

        if (string.IsNullOrWhiteSpace(intro.HugeWaveSound) ||
            !intro.HugeWaveSound.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase))
        {
            problems.Add(new LevelProblem(source, "$.intro.hugeWaveSound",
                "hugeWaveSound must be an .ogg file name"));
        }

        if (string.IsNullOrWhiteSpace(intro.SirenSound) ||
            !intro.SirenSound.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase))
        {
            problems.Add(new LevelProblem(source, "$.intro.sirenSound",
                "sirenSound must be an .ogg file name"));
        }
    }

    private static readonly HashSet<string> DaveHookTriggers = new(StringComparer.OrdinalIgnoreCase) { "enter", "advance" };

    /// <summary>r67: structural validation of the optional Dave script / tutorial / upsell data.
    /// Default null stays valid for every existing level (1-1/1-2/2-10 exemption).</summary>
    private static void ValidateDave(LevelDefinition definition, string source, List<LevelProblem> problems)
    {
        var dave = definition.Dave;
        if (dave is null)
            return;
        if (definition.SchemaVersion < FirstV3SchemaVersion)
            problems.Add(new LevelProblem(source, "$.dave", "dave requires schemaVersion >= 3"));
        var tutorialIds = new HashSet<string>(StringComparer.Ordinal);
        if (dave.ShovelTutorial is { } shovel)
        {
            if (string.IsNullOrWhiteSpace(shovel.Id))
                problems.Add(new LevelProblem(source, "$.dave.shovelTutorial.id", "id must not be empty"));
            else
                tutorialIds.Add(shovel.Id);
            if (shovel.PickupState <= 0 || shovel.DigState <= 0 || shovel.KeepDiggingState <= 0 || shovel.CompletedState <= 0)
                problems.Add(new LevelProblem(source, "$.dave.shovelTutorial.states", "tutorial state numbers must be positive"));
            if (shovel.RewindTimelineTick is < 0 or > MaxTickValue)
                problems.Add(new LevelProblem(source, "$.dave.shovelTutorial.rewindTimelineTick", "rewind tick outside 0..MaxTickValue"));
            if (string.IsNullOrWhiteSpace(shovel.TargetSeedId))
                problems.Add(new LevelProblem(source, "$.dave.shovelTutorial.targetSeedId", "targetSeedId must not be empty"));
            foreach (var (key, value) in new[] { ("pickupAdviceKey", shovel.PickupAdviceKey), ("digAdviceKey", shovel.DigAdviceKey), ("keepDiggingAdviceKey", shovel.KeepDiggingAdviceKey) })
                if (string.IsNullOrWhiteSpace(value))
                    problems.Add(new LevelProblem(source, "$.dave.shovelTutorial." + key, "advice key must not be empty"));
        }
        var offerIds = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < dave.UpgradeOffers.Count; i++)
        {
            var offer = dave.UpgradeOffers[i];
            var path = "$.dave.upgradeOffers[" + i + "]";
            if (string.IsNullOrWhiteSpace(offer.Id))
                problems.Add(new LevelProblem(source, path + ".id", "id must not be empty"));
            else if (!offerIds.Add(offer.Id))
                problems.Add(new LevelProblem(source, path + ".id", "duplicate offer id '" + offer.Id + "'"));
            if (offer.CostTier is < 0 or > 3)
                problems.Add(new LevelProblem(source, path + ".costTier", "costTier outside 0..3"));
            if (offer.YesKey is <= 0 or > 9999 || offer.NoKey is <= 0 or > 9999)
                problems.Add(new LevelProblem(source, path + ".yesKey/noKey", "dialogue keys outside 1..9999"));
        }
        for (var i = 0; i < dave.Variants.Count; i++)
        {
            var variant = dave.Variants[i];
            var path = "$.dave.variants[" + i + "]";
            if (variant.StartKey is <= 0 or > 9999)
                problems.Add(new LevelProblem(source, path + ".startKey", "startKey outside 1..9999"));
            if (variant.When is { } when)
            {
                if (when.PurchasesEquals is < 0 or > 4)
                    problems.Add(new LevelProblem(source, path + ".when.purchasesEquals", "purchasesEquals outside 0..4"));
                if (when.MinCoins is < 0 or > 99999)
                    problems.Add(new LevelProblem(source, path + ".when.minCoins", "minCoins outside 0..99999"));
                if (when.MaxDeclines is < 0)
                    problems.Add(new LevelProblem(source, path + ".when.maxDeclines", "maxDeclines must be >= 0"));
            }
            foreach (var action in variant.OnStart)
                ValidateDaveAction(action, path + ".onStart", source, problems, tutorialIds, offerIds);
            for (var h = 0; h < variant.Hooks.Count; h++)
            {
                var hook = variant.Hooks[h];
                var hpath = path + ".hooks[" + h + "]";
                if (hook.Key is <= 0 or > 9999)
                    problems.Add(new LevelProblem(source, hpath + ".key", "dialogue key outside 1..9999"));
                if (!DaveHookTriggers.Contains(hook.Trigger ?? string.Empty))
                    problems.Add(new LevelProblem(source, hpath + ".trigger", "trigger must be enter or advance"));
                foreach (var action in hook.Actions)
                    ValidateDaveAction(action, hpath + ".actions", source, problems, tutorialIds, offerIds);
            }
            for (var p = 0; p < variant.Preseed.Count; p++)
            {
                var plant = variant.Preseed[p];
                var ppath = path + ".preseed[" + p + "]";
                if (string.IsNullOrWhiteSpace(plant.SeedId))
                    problems.Add(new LevelProblem(source, ppath + ".seedId", "seedId must not be empty"));
                if (plant.Column is < 0 or >= 9 || plant.Row is < 0 or >= 6)
                    problems.Add(new LevelProblem(source, ppath, "preseed cell outside 9x6 board"));
            }
        }
        if (dave.MoreSun is { } more)
        {
            if (more.SlotIndex is < 0 or >= 10)
                problems.Add(new LevelProblem(source, "$.dave.moreSun.slotIndex", "slotIndex outside 0..9"));
            if (more.MinWaveExclusive is < 0 or > 100)
                problems.Add(new LevelProblem(source, "$.dave.moreSun.minWaveExclusive", "minWaveExclusive outside 0..100"));
            if (more.TargetCount is < 1 or > 10 || more.TriggerBelowCount is < 0 or > 10)
                problems.Add(new LevelProblem(source, "$.dave.moreSun.counts", "sunflower trigger/target counts outside range"));
            if (more.TimerTicks is < 0 or > MaxTickValue)
                problems.Add(new LevelProblem(source, "$.dave.moreSun.timerTicks", "timerTicks outside 0..MaxTickValue"));
            foreach (var (key, value) in new[] { ("startAdviceKey", more.StartAdviceKey), ("finishedAdviceKey", more.FinishedAdviceKey), ("arrowTexture", more.ArrowTexture) })
                if (string.IsNullOrWhiteSpace(value))
                    problems.Add(new LevelProblem(source, "$.dave.moreSun." + key, "value must not be empty"));
            if (string.IsNullOrWhiteSpace(more.SeedId))
                problems.Add(new LevelProblem(source, "$.dave.moreSun.seedId", "seedId must not be empty"));
        }
        if (dave.ShovelTutorial is { } st && dave.Variants.Count > 0)
        {
            var hasBegin = dave.Variants.Any(v => v.OnStart.Any(a => a == "beginTutorial:" + st.Id) ||
                v.Hooks.Any(h => h.Actions.Any(a => a == "beginTutorial:" + st.Id)));
            var hasResume = dave.Variants.Any(v => v.When?.AfterEvent == "tutorialCompleted:" + st.Id);
            if (!hasBegin)
                problems.Add(new LevelProblem(source, "$.dave.shovelTutorial", "no hook begins this tutorial"));
            if (!hasResume)
                problems.Add(new LevelProblem(source, "$.dave.shovelTutorial", "no variant resumes after tutorialCompleted:" + st.Id));
        }
    }

    private static void ValidateDaveAction(string action, string path, string source, List<LevelProblem> problems,
        HashSet<string> tutorialIds, HashSet<string> offerIds)
    {
        if (action is "showBowlingLine" or "enableGraves" or "leave")
            return;
        if (action.StartsWith("beginTutorial:", StringComparison.Ordinal))
        {
            if (!tutorialIds.Contains(action["beginTutorial:".Length..]))
                problems.Add(new LevelProblem(source, path, "unknown tutorial id in '" + action + "'"));
            return;
        }
        if (action.StartsWith("offerUpgrade:", StringComparison.Ordinal))
        {
            if (!offerIds.Contains(action["offerUpgrade:".Length..]))
                problems.Add(new LevelProblem(source, path, "unknown offer id in '" + action + "'"));
            return;
        }
        problems.Add(new LevelProblem(source, path, "unknown Dave action '" + action + "'"));
    }

    private static void ValidateModes(LevelDefinition definition, string source, List<LevelProblem> problems)
    {
        var minigameMode = (definition.MinigameMode ?? string.Empty).Trim().ToLowerInvariant();
        if (definition.IsMinigame)
        {
            if (!LevelVocab.Contains(LevelVocab.MinigameModes, minigameMode))
                problems.Add(new LevelProblem(source, "$.minigameMode",
                    $"unknown minigameMode '{definition.MinigameMode}'; known: {LevelVocab.Allowed(LevelVocab.MinigameModes)}"));
        }
        else if (minigameMode.Length > 0)
        {
            problems.Add(new LevelProblem(source, "$.minigameMode", "minigameMode requires isMinigame=true"));
        }

        if (definition.WallnutBowling is { } bowling)
        {
            if (!bowling.Enabled)
                problems.Add(new LevelProblem(source, "$.wallnutBowling.enabled", "disabled wallnutBowling block is not supported"));
            CheckUniqueInts(bowling.AllowedColumns, "$.wallnutBowling.allowedColumns", source, problems);
            foreach (var column in bowling.AllowedColumns)
            {
                if (column < 0 || column >= BoardGeometry.Columns)
                    problems.Add(new LevelProblem(source, "$.wallnutBowling.allowedColumns",
                        $"column {column} outside 0..{BoardGeometry.Columns - 1}"));
            }
            if (string.IsNullOrWhiteSpace(bowling.StripeTexture))
                problems.Add(new LevelProblem(source, "$.wallnutBowling.stripeTexture", "stripeTexture must not be empty"));
            if (string.IsNullOrWhiteSpace(bowling.RollReanim))
                problems.Add(new LevelProblem(source, "$.wallnutBowling.rollReanim", "rollReanim must not be empty"));
            if (string.IsNullOrWhiteSpace(bowling.RollLayer))
                problems.Add(new LevelProblem(source, "$.wallnutBowling.rollLayer", "rollLayer must not be empty"));
            if (!float.IsFinite(bowling.MinAnimRate) || !float.IsFinite(bowling.MaxAnimRate) ||
                bowling.MinAnimRate <= 0f || bowling.MaxAnimRate < bowling.MinAnimRate)
                problems.Add(new LevelProblem(source, "$.wallnutBowling.minAnimRate/maxAnimRate",
                    "anim rates must be finite, > 0 and maxAnimRate >= minAnimRate"));
            if (string.IsNullOrWhiteSpace(bowling.ShadowTexture))
                problems.Add(new LevelProblem(source, "$.wallnutBowling.shadowTexture", "shadowTexture must not be empty"));
        }

        var whack = definition.WhackAZombie;
        if (minigameMode == "whack_a_zombie")
        {
            if (whack is null)
                problems.Add(new LevelProblem(source, "$.whackAZombie", "required when minigameMode=whack_a_zombie"));
            else
                ValidateWhackAZombie(definition, whack, source, problems);
        }
        else if (whack is not null)
        {
            problems.Add(new LevelProblem(source, "$.whackAZombie", "only valid when minigameMode=whack_a_zombie"));
        }

        var little = definition.LittleTrouble;
        if (minigameMode == "little_trouble")
        {
            if (little is null)
                problems.Add(new LevelProblem(source, "$.littleTrouble", "required when minigameMode=little_trouble"));
            else
                ValidateLittleTrouble(definition, little, source, problems);
        }
        else if (little is not null)
        {
            problems.Add(new LevelProblem(source, "$.littleTrouble", "only valid when minigameMode=little_trouble"));
        }

        var scary = definition.ScaryPotter;
        if (minigameMode == "scary_potter")
        {
            if (scary is null)
                problems.Add(new LevelProblem(source, "$.scaryPotter", "required when minigameMode=scary_potter"));
            else
                ValidateScaryPotter(definition, scary, source, problems);
        }
        else if (scary is not null)
        {
            problems.Add(new LevelProblem(source, "$.scaryPotter", "only valid when minigameMode=scary_potter"));
        }

        // v1.0.21 LAST_STAND block (MiniGames row15) must accompany minigameMode=last_stand.
        if (minigameMode == "last_stand")
        {
            if (definition.LastStand is not { Enabled: true } lastStand)
                problems.Add(new LevelProblem(source, "$.lastStand", "required when minigameMode=last_stand"));
            else
            {
                if (lastStand.Stages < 1 || lastStand.Stages > 99)
                    problems.Add(new LevelProblem(source, "$.lastStand.stages", "must be in 1..99"));
                if (lastStand.WavesPerStage is < 1 or > 99)
                    problems.Add(new LevelProblem(source, "$.lastStand.wavesPerStage", "must be in 1..99"));
                if (lastStand.StartingSun < 0)
                    problems.Add(new LevelProblem(source, "$.lastStand.startingSun", "must be non-negative"));
                if (lastStand.AllowedZombies.Count == 0)
                    problems.Add(new LevelProblem(source, "$.lastStand.allowedZombies", "must not be empty"));
            }
        }
        else if (definition.LastStand is not null)
        {
            problems.Add(new LevelProblem(source, "$.lastStand", "only valid when minigameMode=last_stand"));
        }

        var conveyorMode = (definition.ConveyorMode ?? string.Empty).Trim().ToLowerInvariant();
        if (conveyorMode.Length == 0)
        {
            if (definition.Conveyor is { Enabled: true })
                problems.Add(new LevelProblem(source, "$.conveyorMode", "conveyor.enabled requires a known conveyorMode"));
            return;
        }
        if (!LevelVocab.Contains(LevelVocab.ConveyorModes, conveyorMode))
        {
            problems.Add(new LevelProblem(source, "$.conveyorMode",
                $"unknown conveyorMode '{definition.ConveyorMode}'; known: {LevelVocab.Allowed(LevelVocab.ConveyorModes)}"));
            return;
        }
        if (definition.Conveyor is not { } conveyor)
        {
            problems.Add(new LevelProblem(source, "$.conveyor", "required when conveyorMode is set"));
            return;
        }
        if (!conveyor.Enabled)
            problems.Add(new LevelProblem(source, "$.conveyor.enabled", "must be true when conveyorMode is set"));
        if (conveyor.SlotCapacity is < 1 or > SimConstants.SeedBankCapacity)
            problems.Add(new LevelProblem(source, "$.conveyor.slotCapacity",
                $"slotCapacity {conveyor.SlotCapacity} outside 1..{SimConstants.SeedBankCapacity}"));
        if (conveyor.StartCountdownTicks is < 0 or > MaxTickValue)
            problems.Add(new LevelProblem(source, "$.conveyor.startCountdownTicks", "startCountdownTicks outside 0..MaxTickValue"));
        if (!double.IsFinite(conveyor.SpeedMultiplier) || conveyor.SpeedMultiplier <= 0 || conveyor.SpeedMultiplier > 100)
            problems.Add(new LevelProblem(source, "$.conveyor.speedMultiplier", "speedMultiplier must be in 0..100"));
        if (conveyor.SlideTicksPerPixel is < 1 or > MaxTickValue)
            problems.Add(new LevelProblem(source, "$.conveyor.slideTicksPerPixel", "slideTicksPerPixel outside 1..MaxTickValue"));
        var intervals = conveyor.SpawnIntervalTicks?.ByOnBeltCount ?? new List<LevelConveyorIntervalRuleDefinition>();
        if (intervals.Count == 0)
            problems.Add(new LevelProblem(source, "$.conveyor.spawnIntervalTicks.byOnBeltCount", "at least one interval rule is required"));
        for (var i = 0; i < intervals.Count; i++)
        {
            if (intervals[i].Max < 1 || intervals[i].Ticks < 1 || intervals[i].Ticks > MaxTickValue)
                problems.Add(new LevelProblem(source, $"$.conveyor.spawnIntervalTicks.byOnBeltCount[{i}]",
                    "max and ticks must be positive (ticks <= MaxTickValue)"));
        }
        if (conveyor.Pool is null || conveyor.Pool.Count == 0)
        {
            problems.Add(new LevelProblem(source, "$.conveyor.pool", "at least one pool entry is required"));
        }
        else
        {
            var seenCards = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var totalWeight = 0;
            for (var i = 0; i < conveyor.Pool.Count; i++)
            {
                var entry = conveyor.Pool[i];
                var path = $"$.conveyor.pool[{i}]";
                if (string.IsNullOrWhiteSpace(entry.CardId))
                {
                    problems.Add(new LevelProblem(source, path + ".cardId", "cardId must not be empty"));
                    continue;
                }
                if (!CardCatalog.TryResolve(entry.CardId, out var identity))
                    problems.Add(new LevelProblem(source, path + ".cardId", $"unknown cardId '{entry.CardId}'"));
                else if (!seenCards.Add(identity.Id))
                    problems.Add(new LevelProblem(source, path + ".cardId", $"duplicate cardId '{identity.Id}'"));
                if (entry.Weight <= 0)
                    problems.Add(new LevelProblem(source, path + ".weight", $"weight {entry.Weight} must be > 0"));
                if (entry.RequiresUncoveredGraves && (definition.Graves is null || definition.Graves.Columns.Count == 0))
                    problems.Add(new LevelProblem(source, path + ".requiresUncoveredGraves",
                        "requiresUncoveredGraves needs a non-empty graves block"));
                if (entry.CountWeightRamp is { } ramp)
                {
                    if (ramp.MaxCount <= ramp.MinCount || ramp.MinCount < 0 || ramp.MaxCount > 1_000_000)
                        problems.Add(new LevelProblem(source, path + ".countWeightRamp",
                            "expected 0 <= minCount < maxCount <= 1000000"));
                    if (ramp.EndWeight < 1 || ramp.EndWeight > entry.Weight)
                        problems.Add(new LevelProblem(source, path + ".countWeightRamp.endWeight",
                            "endWeight must be in 1..weight"));
                }
                totalWeight += Math.Max(0, entry.Weight);
            }
            if (totalWeight <= 0)
                problems.Add(new LevelProblem(source, "$.conveyor.pool", "pool total weight must be > 0"));
        }
        for (var i = 0; i < conveyor.InitialCards.Count; i++)
        {
            if (!CardCatalog.TryResolve(conveyor.InitialCards[i], out _))
                problems.Add(new LevelProblem(source, $"$.conveyor.initialCards[{i}]",
                    $"unknown cardId '{conveyor.InitialCards[i]}'"));
        }
        if (conveyor.InitialCards.Count > conveyor.SlotCapacity)
            problems.Add(new LevelProblem(source, "$.conveyor.initialCards", "initialCards exceeds slotCapacity"));
        if (conveyor.CrowdWeightRule is { } crowd)
        {
            if (crowd.MinCountFor5 < 1 || crowd.MinCountFor1 < crowd.MinCountFor5)
                problems.Add(new LevelProblem(source, "$.conveyor.crowdWeightRule",
                    "expected 1 <= minCountFor5 <= minCountFor1"));
        }
    }

    private static void ValidateLittleTrouble(
        LevelDefinition definition,
        LevelLittleTroubleDefinition lt,
        string source,
        List<LevelProblem> problems)
    {
        if (!lt.Enabled)
            problems.Add(new LevelProblem(source, "$.littleTrouble.enabled", "must be true when minigameMode=little_trouble"));
        if (!float.IsFinite(lt.ZombieScale) || lt.ZombieScale <= 0f || lt.ZombieScale > 1f)
            problems.Add(new LevelProblem(source, "$.littleTrouble.zombieScale", "zombieScale must be finite and in (0, 1]"));
        if (lt.HealthDivisor is < 1 or > 1000)
            problems.Add(new LevelProblem(source, "$.littleTrouble.healthDivisor", "healthDivisor outside 1..1000"));
        if (lt.InterWaveCountdownTicks is < 1 or > MaxTickValue)
            problems.Add(new LevelProblem(source, "$.littleTrouble.interWaveCountdownTicks", "interWaveCountdownTicks outside 1..MaxTickValue"));
        if (lt.LootSkipDenominator is < 0 or > 1000)
            problems.Add(new LevelProblem(source, "$.littleTrouble.lootSkipDenominator", "lootSkipDenominator outside 0..1000"));
        if (!float.IsFinite(lt.GroanPitchMin) || !float.IsFinite(lt.GroanPitchMax) ||
            lt.GroanPitchMin < 0f || lt.GroanPitchMax < lt.GroanPitchMin || lt.GroanPitchMax > 200f)
            problems.Add(new LevelProblem(source, "$.littleTrouble.groanPitchMin/groanPitchMax",
                "expected finite 0 <= groanPitchMin <= groanPitchMax <= 200"));
        // Original LittleTrouble is always a conveyor-belt level (Board::HasConveyorBeltSeedBank 8634).
        if (definition.SeedBank is null || !string.Equals(definition.SeedBank.Mode, "conveyor", StringComparison.Ordinal))
            problems.Add(new LevelProblem(source, "$.seedBank.mode", "little_trouble requires seedBank.mode=conveyor"));
        if (!string.Equals(definition.ConveyorMode, "weighted_pool", StringComparison.Ordinal))
            problems.Add(new LevelProblem(source, "$.conveyorMode", "little_trouble requires conveyorMode=weighted_pool"));
        if (definition.Waves is { } waves && (waves.Mode != "points" || waves.Points is null))
            problems.Add(new LevelProblem(source, "$.waves.mode", "little_trouble requires waves.mode=points"));
    }

    /// <summary>
    /// r141 4-5 Scary Potter block. Source Challenge::ScaryPotterPopulate 3457-3596 builds a
    /// 9x5 weighted grid (MAX_GRID_SIZE_Y - 1), disables left columns per stage, then places the
    /// declared pots in group order and finally turns N seed pots into GRIDITEM_STATE_SCARY_POT_LEAF.
    /// Adventure 4-5 has three stages (15/20/25 pots) and no SCARYPOT_SUN group; the fixed
    /// one-card seed bank is CHERRYBOMB (Board.cpp 1518-1522 / GetNumSeedsInBank 8642-8647) and
    /// its seedBank mY stays off-screen because mSunMoney is always 0 (Challenge::Update 1925-1935).
    /// </summary>
    private static void ValidateScaryPotter(
        LevelDefinition definition,
        LevelScaryPotterDefinition scary,
        string source,
        List<LevelProblem> problems)
    {
        if (!scary.Enabled)
            problems.Add(new LevelProblem(source, "$.scaryPotter.enabled", "must be true when minigameMode=scary_potter"));
        if (string.IsNullOrWhiteSpace(scary.HammerReanim))
            problems.Add(new LevelProblem(source, "$.scaryPotter.hammerReanim", "must not be empty (REANIM_HAMMER)"));
        if (string.IsNullOrWhiteSpace(scary.HammerAnimation))
            problems.Add(new LevelProblem(source, "$.scaryPotter.hammerAnimation", "must not be empty (EN 1.0.0.1051 layer anim_open_pot)"));
        if (!float.IsFinite(scary.HammerAnimRate) || scary.HammerAnimRate <= 0f || scary.HammerAnimRate > 1000f)
            problems.Add(new LevelProblem(source, "$.scaryPotter.hammerAnimRate", "hammerAnimRate must be finite and in (0,1000]"));
        if (string.IsNullOrWhiteSpace(scary.InitialAdviceKey))
            problems.Add(new LevelProblem(source, "$.scaryPotter.initialAdviceKey", "must not be empty"));
        if (string.IsNullOrWhiteSpace(scary.DestroyAdviceKey))
            problems.Add(new LevelProblem(source, "$.scaryPotter.destroyAdviceKey", "must not be empty"));
        var expectedStages = scary.PuzzleMode ? 1 : 3;
        if (scary.Stages is null || scary.Stages.Count != expectedStages)
            problems.Add(new LevelProblem(source, "$.scaryPotter.stages",
                scary.PuzzleMode
                    ? "puzzle Vasebreaker has one stage template (ENDLESS scales this base stage)"
                    : "adventure 4-5 has exactly three stages (mSurvivalStage 0..2; IsFinalScaryPotterStage == 2)"));
        if (scary.Endless is { } endlessRules)
        {
            if (!scary.PuzzleMode) problems.Add(new LevelProblem(source, "$.scaryPotter.endless", "only valid with scaryPotter.puzzleMode=true"));
            if (!endlessRules.Enabled) problems.Add(new LevelProblem(source, "$.scaryPotter.endless.enabled", "must be true when present"));
            if (endlessRules.AwardEveryStages < 1 || endlessRules.AwardEveryStages > 1000)
                problems.Add(new LevelProblem(source, "$.scaryPotter.endless.awardEveryStages", "expected 1..1000"));
            if (endlessRules.ExtraGargantuarsEveryStages < 1 || endlessRules.ExtraGargantuarsEveryStages > 1000)
                problems.Add(new LevelProblem(source, "$.scaryPotter.endless.extraGargantuarsEveryStages", "expected 1..1000"));
            if (endlessRules.MaxExtraGargantuars < 0 || endlessRules.MaxExtraGargantuars > 100)
                problems.Add(new LevelProblem(source, "$.scaryPotter.endless.maxExtraGargantuars", "expected 0..100"));
            if (string.IsNullOrWhiteSpace(endlessRules.DiminishingZombieId) || string.IsNullOrWhiteSpace(endlessRules.GrowingZombieId))
                problems.Add(new LevelProblem(source, "$.scaryPotter.endless", "diminishingZombieId/growingZombieId must not be empty"));
        }
        if (scary.Stages is null)
            return;

        for (var stageIndex = 0; stageIndex < scary.Stages.Count; stageIndex++)
        {
            var stage = scary.Stages[stageIndex];
            var path = $"$.scaryPotter.stages[{stageIndex}]";
            if (stage is null)
            {
                problems.Add(new LevelProblem(source, path, "stage must not be null"));
                continue;
            }
            var disabled = new HashSet<int>();
            foreach (var column in stage.DisabledColumns)
            {
                if (column < 0 || column >= BoardGeometry.Columns)
                    problems.Add(new LevelProblem(source, path + ".disabledColumns", $"column {column} outside 0..{BoardGeometry.Columns - 1}"));
                else if (!disabled.Add(column))
                    problems.Add(new LevelProblem(source, path + ".disabledColumns", $"duplicate column {column}"));
            }
            var availableCells = (BoardGeometry.Columns - disabled.Count) * VasebreakerRules.PotRows;
            var totalPots = 0;
            var seedPots = 0;
            for (var groupIndex = 0; groupIndex < stage.Pots.Count; groupIndex++)
            {
                var group = stage.Pots[groupIndex];
                var groupPath = $"{path}.pots[{groupIndex}]";
                if (group is null)
                {
                    problems.Add(new LevelProblem(source, groupPath, "pot group must not be null"));
                    continue;
                }
                var kind = (group.Kind ?? string.Empty).Trim().ToLowerInvariant();
                if (kind is not ("seed" or "zombie" or "sun"))
                {
                    problems.Add(new LevelProblem(source, groupPath + ".kind", $"unknown pot kind '{group.Kind}' (known: seed, zombie, sun)"));
                    continue;
                }
                if (kind == "sun" && !scary.PuzzleMode)
                    problems.Add(new LevelProblem(source, groupPath + ".kind", "adventure 4-5 has only seed/zombie pots; SUN is a Puzzle Vasebreaker (ENDLESS) pot"));
                if (group.Count < 1 || group.Count > VasebreakerRules.GridCellCount)
                    problems.Add(new LevelProblem(source, groupPath + ".count", $"count {group.Count} outside 1..{VasebreakerRules.GridCellCount}"));
                if (kind == "seed")
                {
                    if (string.IsNullOrWhiteSpace(group.SeedId))
                        problems.Add(new LevelProblem(source, groupPath + ".seedId", "seedId must not be empty for a seed pot"));
                    if (group.Count > 0) seedPots += group.Count;
                }
                else if (kind == "zombie")
                {
                    if (string.IsNullOrWhiteSpace(group.ZombieId))
                        problems.Add(new LevelProblem(source, groupPath + ".zombieId", "zombieId must not be empty for a zombie pot"));
                    if (!string.IsNullOrWhiteSpace(group.SeedId))
                        problems.Add(new LevelProblem(source, groupPath + ".seedId", "seedId is only valid for kind=seed"));
                }
                else if (!string.IsNullOrWhiteSpace(group.SeedId) || !string.IsNullOrWhiteSpace(group.ZombieId))
                {
                    problems.Add(new LevelProblem(source, groupPath, "sun pots take no seedId/zombieId"));
                }
                if (group.Count > 0) totalPots += group.Count;
            }
            if (totalPots <= 0)
                problems.Add(new LevelProblem(source, path + ".pots", "stage must contain at least one pot"));
            if (totalPots > availableCells)
                problems.Add(new LevelProblem(source, path + ".pots",
                    $"{totalPots} pots do not fit {availableCells} cells after disabling {disabled.Count} column(s) (9x5 pot grid)"));
            if (stage.LeafDisguises < 0 || stage.LeafDisguises > seedPots)
                problems.Add(new LevelProblem(source, path + ".leafDisguises",
                    $"leafDisguises {stage.LeafDisguises} outside 0..{seedPots} (only SCARYPOT_SEED pots can become LEAF)"));
        }

        // Board.cpp 8642-8647: GetNumSeedsInBank() returns 1 for ScaryPotter; InitLevel 1518-1522
        // sets that packet to CHERRYBOMB. The bank stays hidden: CutScene never slides it down and
        // Challenge::Update 1925-1935 needs sun>0, impossible in 4-5 (startingSun 0, no SUN pots).
        if (definition.SeedBank is null || definition.SeedBank.Mode != "locked" || definition.SeedBank.Capacity != 1 ||
            definition.SeedBank.Seeds is null || definition.SeedBank.Seeds.Count != 1 ||
            !string.Equals(definition.SeedBank.Seeds[0], "CHERRY_BOMB", StringComparison.Ordinal))
            problems.Add(new LevelProblem(source, "$.seedBank",
                "scary_potter requires the hidden fixed seed bank: mode=locked, capacity=1, seeds=[CHERRY_BOMB]"));
        if (definition.Waves is { } waves && waves.Script.Count > 0)
        {
            // Vasebreaker spawns only from pots. Puzzle levels use a single empty script wave as
            // a no-RNG wave-table carrier (zero countdown, zero zombies); any real script wave
            // is still rejected for every Scary Potter level.
            var hasAnyScriptZombie = false;
            for (var i = 0; i < waves.Script.Count; i++) if (waves.Script[i].Zombies.Count > 0) hasAnyScriptZombie = true;
            if (!scary.PuzzleMode || hasAnyScriptZombie)
                problems.Add(new LevelProblem(source, "$.waves.script", "scary_potter must not declare normal script waves (Puzzle carrier may only be an empty script wave)"));
        }
    }

    private static void ValidateWhackAZombie(
        LevelDefinition definition,
        LevelWhackAZombieDefinition whack,
        string source,
        List<LevelProblem> problems)
    {
        if (!whack.Enabled)
            problems.Add(new LevelProblem(source, "$.whackAZombie.enabled", "must be true when minigameMode=whack_a_zombie"));

        var rows = LevelInterpreter.EffectiveRows(definition.Terrain?.Kind, definition.Terrain?.Rows ?? 0);
        var maxCells = BoardGeometry.Columns * rows;
        if (whack.InitialGraves is < 0 || whack.InitialGraves > maxCells)
            problems.Add(new LevelProblem(source, "$.whackAZombie.initialGraves", $"initialGraves {whack.InitialGraves} outside 0..{maxCells}"));
        if (whack.MinimumGraves is < 0 || whack.MinimumGraves > maxCells)
            problems.Add(new LevelProblem(source, "$.whackAZombie.minimumGraves", $"minimumGraves {whack.MinimumGraves} outside 0..{maxCells}"));
        if (whack.MinimumGraves > whack.InitialGraves)
            problems.Add(new LevelProblem(source, "$.whackAZombie.minimumGraves", "minimumGraves must not exceed initialGraves"));
        if (whack.GraveRefillCountdown is < 0 or > MaxTickValue)
            problems.Add(new LevelProblem(source, "$.whackAZombie.graveRefillCountdown", $"graveRefillCountdown {whack.GraveRefillCountdown} outside 0..{MaxTickValue}"));
        if (whack.GraveColumnMin < 0 || whack.GraveColumnMin >= BoardGeometry.Columns ||
            whack.GraveColumnMax < 0 || whack.GraveColumnMax >= BoardGeometry.Columns ||
            whack.GraveColumnMin > whack.GraveColumnMax)
            problems.Add(new LevelProblem(source, "$.whackAZombie.graveColumnMin/graveColumnMax", $"expected 0 <= graveColumnMin <= graveColumnMax <= {BoardGeometry.Columns - 1}"));
        if (whack.GraveRowMin < 0 || whack.GraveRowMin >= rows || whack.GraveRowMax < 0 || whack.GraveRowMax >= rows ||
            whack.GraveRowMin > whack.GraveRowMax)
            problems.Add(new LevelProblem(source, "$.whackAZombie.graveRowMin/graveRowMax", $"expected 0 <= graveRowMin <= graveRowMax <= {rows - 1}"));
        if (whack.OccupiedCellWeight <= 0 || whack.OccupiedCellWeight > 1_000_000)
            problems.Add(new LevelProblem(source, "$.whackAZombie.occupiedCellWeight", "occupiedCellWeight outside 1..1000000"));
        if (whack.EmptyCellWeight <= 0 || whack.EmptyCellWeight > 1_000_000)
            problems.Add(new LevelProblem(source, "$.whackAZombie.emptyCellWeight", "emptyCellWeight outside 1..1000000"));
        if (whack.WaveCount is < 1 or > SimConstants.MaxZombieWaves)
            problems.Add(new LevelProblem(source, "$.whackAZombie.waveCount", $"waveCount {whack.WaveCount} outside 1..{SimConstants.MaxZombieWaves}"));
        if (whack.FirstWaveCountdown is < 0 or > MaxTickValue)
            problems.Add(new LevelProblem(source, "$.whackAZombie.firstWaveCountdown", $"firstWaveCountdown {whack.FirstWaveCountdown} outside 0..{MaxTickValue}"));
        if (whack.WaveIntervalTicks is < 1 or > MaxTickValue)
            problems.Add(new LevelProblem(source, "$.whackAZombie.waveIntervalTicks", $"waveIntervalTicks {whack.WaveIntervalTicks} outside 1..{MaxTickValue}"));
        if (whack.GraveRefillCountdown > whack.WaveIntervalTicks)
            problems.Add(new LevelProblem(source, "$.whackAZombie.graveRefillCountdown", "graveRefillCountdown must not exceed waveIntervalTicks"));

        if (whack.AllowedZombies is null || whack.AllowedZombies.Count == 0)
            problems.Add(new LevelProblem(source, "$.whackAZombie.allowedZombies", "at least one zombie id is required"));
        else
            CheckUniqueStrings(whack.AllowedZombies, "$.whackAZombie.allowedZombies", source, problems);

        if (whack.Hammer is null)
        {
            problems.Add(new LevelProblem(source, "$.whackAZombie.hammer", "must not be null"));
        }
        else
        {
            if (!float.IsFinite(whack.Hammer.Radius) || whack.Hammer.Radius <= 0f || whack.Hammer.Radius > 10_000f)
                problems.Add(new LevelProblem(source, "$.whackAZombie.hammer.radius", "radius must be finite and in 0..10000"));
            if (!float.IsFinite(whack.Hammer.CenterYOffset) || whack.Hammer.CenterYOffset is < -10_000f or > 10_000f)
                problems.Add(new LevelProblem(source, "$.whackAZombie.hammer.centerYOffset", "centerYOffset must be finite and in -10000..10000"));
            if (whack.Hammer.HelmetDamage is < 1 or > 1_000_000)
                problems.Add(new LevelProblem(source, "$.whackAZombie.hammer.helmetDamage", "helmetDamage must be in 1..1000000"));
        }

        if (whack.FinalWaveCount is < 1 or > SimConstants.MaxZombiesInWave)
            problems.Add(new LevelProblem(source, "$.whackAZombie.finalWaveCount", $"finalWaveCount {whack.FinalWaveCount} outside 1..{SimConstants.MaxZombiesInWave}"));
        if (!double.IsFinite(whack.FinalWaveMaxSpeed) || whack.FinalWaveMaxSpeed <= 0 || whack.FinalWaveMaxSpeed > 100)
            problems.Add(new LevelProblem(source, "$.whackAZombie.finalWaveMaxSpeed", "finalWaveMaxSpeed must be finite and in 0..100"));

        ValidateWhackChance(whack.DoubleChance, "$.whackAZombie.doubleChance", source, problems);
        ValidateWhackChance(whack.TripleChance, "$.whackAZombie.tripleChance", source, problems);
        ValidateWhackChance(whack.PailChance, "$.whackAZombie.pailChance", source, problems);
        ValidateWhackChance(whack.ConeChance, "$.whackAZombie.coneChance", source, problems);

        if (whack.SpawnCounterStart is null || whack.SpawnCounterEnd is null ||
            whack.SpawnCounterStart.Count != 2 || whack.SpawnCounterEnd.Count != 2)
        {
            problems.Add(new LevelProblem(source, "$.whackAZombie.spawnCounterStart/spawnCounterEnd", "must each contain exactly 2 curve endpoint values"));
        }
        else
        {
            for (var i = 0; i < 2; i++)
            {
                if (whack.SpawnCounterStart[i] is < 0 or > MaxTickValue)
                    problems.Add(new LevelProblem(source, $"$.whackAZombie.spawnCounterStart[{i}]", "value outside 0..MaxTickValue"));
                if (whack.SpawnCounterEnd[i] is < 0 or > MaxTickValue)
                    problems.Add(new LevelProblem(source, $"$.whackAZombie.spawnCounterEnd[{i}]", "value outside 0..MaxTickValue"));
                if (whack.SpawnCounterStart[i] > whack.SpawnCounterEnd[i])
                    problems.Add(new LevelProblem(source, $"$.whackAZombie.spawnCounterStart[{i}]", "start must not exceed end"));
            }
        }

        if (whack.MaxSpeedCurve is null || whack.MaxSpeedCurve.Count != 2)
        {
            problems.Add(new LevelProblem(source, "$.whackAZombie.maxSpeedCurve", "must contain exactly 2 curve endpoint values"));
        }
        else
        {
            if (!double.IsFinite(whack.MaxSpeedCurve[0]) || !double.IsFinite(whack.MaxSpeedCurve[1]) ||
                whack.MaxSpeedCurve[0] <= 0 || whack.MaxSpeedCurve[1] < whack.MaxSpeedCurve[0] || whack.MaxSpeedCurve[1] > 100)
                problems.Add(new LevelProblem(source, "$.whackAZombie.maxSpeedCurve", "expected finite speeds 0 < start <= end <= 100"));
        }

        if (definition.SeedBank is not null && !string.Equals(definition.SeedBank.Mode, "locked", StringComparison.Ordinal))
            problems.Add(new LevelProblem(source, "$.seedBank.mode", "whack_a_zombie requires fixed seedBank.mode=locked"));

        if (definition.Waves is { } waves)
        {
            if (waves.Count != whack.WaveCount)
                problems.Add(new LevelProblem(source, "$.whackAZombie.waveCount", $"waveCount {whack.WaveCount} must equal waves.count {waves.Count}"));
            if (waves.FirstCountdown != whack.FirstWaveCountdown)
                problems.Add(new LevelProblem(source, "$.whackAZombie.firstWaveCountdown", $"firstWaveCountdown {whack.FirstWaveCountdown} must equal waves.firstCountdown {waves.FirstCountdown}"));
            if (waves.Script.Count > 0)
                problems.Add(new LevelProblem(source, "$.waves.script", "whack_a_zombie must not declare normal script waves"));
            if (waves.Mode != "points" || waves.Points is null || waves.Points.Budgets.Count > 0)
                problems.Add(new LevelProblem(source, "$.waves.points.budgets", "whack_a_zombie requires waves.mode=points as a countdown carrier with empty points.budgets"));
            else if (waves.Points.FlagWaves.Count > 0 || waves.Points.FlagWaveEvery != 0)
                problems.Add(new LevelProblem(source, "$.waves.points", "whack_a_zombie carrier waves must not declare flag waves"));
        }
    }

    private static void ValidateWhackChance(List<int>? values, string path, string source, List<LevelProblem> problems)
    {
        if (values is null)
        {
            problems.Add(new LevelProblem(source, path, "must not be null"));
            return;
        }
        if (values.Count != 6)
            problems.Add(new LevelProblem(source, path, $"must have 6 phase entries (found {values.Count})"));
        for (var i = 0; i < values.Count; i++)
        {
            if (values[i] is < 0 or > 100)
                problems.Add(new LevelProblem(source, $"{path}[{i}]", $"chance {values[i]} outside 0..100"));
        }
    }

    private static void ValidateLawn(
        LevelLawnDefinition lawn,
        LevelDefinition definition,
        string source,
        int rows,
        List<LevelProblem> problems)
    {
        var sodded = new HashSet<int>();
        foreach (var row in lawn.UnsoddedRows)
        {
            if (row < 0 || row >= rows)
            {
                problems.Add(new LevelProblem(source, "$.lawn.unsoddedRows",
                    $"row {row} outside 0..{rows - 1}"));
            }
        }

        CheckUniqueInts(lawn.UnsoddedRows, "$.lawn.unsoddedRows", source, problems);

        for (var i = 0; i < lawn.SodRows.Count; i++)
        {
            var sod = lawn.SodRows[i];
            var path = $"$.lawn.sodRows[{i}]";
            if (sod.Row < 0 || sod.Row >= rows)
            {
                problems.Add(new LevelProblem(source, path + ".row",
                    $"row {sod.Row} outside 0..{rows - 1}"));
            }
            else if (!sodded.Add(sod.Row))
            {
                problems.Add(new LevelProblem(source, path + ".row",
                    $"row {sod.Row} appears more than once"));
            }

            if (string.IsNullOrWhiteSpace(sod.Texture))
            {
                problems.Add(new LevelProblem(source, path + ".texture", "texture must not be empty"));
            }

            if (sod.X is < -10_000 or > 10_000 || sod.Y is < -10_000 or > 10_000)
            {
                problems.Add(new LevelProblem(source, path,
                    "x/y outside -10000..10000"));
            }

            if (sod.Width is < 0 or > 10_000 || sod.Height is < 0 or > 10_000)
            {
                problems.Add(new LevelProblem(source, path,
                    "width/height must be 0 (natural) or <= 10000"));
            }
        }

        foreach (var unsodded in lawn.UnsoddedRows)
        {
            if (sodded.Contains(unsodded))
            {
                problems.Add(new LevelProblem(source, "$.lawn",
                    $"row {unsodded} is both unsodded and sodded"));
            }
        }

        // r141: optional explicit mower rows (4-5 mLevel35 special: 6 mowers on a 5-row night board).
        if (lawn.MowerRows is { Count: > 0 } mowerRows)
        {
            var seenMowerRows = new HashSet<int>();
            foreach (var mowerRow in mowerRows)
            {
                if (mowerRow < 0 || mowerRow >= BoardGeometry.MaxRows)
                    problems.Add(new LevelProblem(source, "$.lawn.mowerRows",
                        $"mower row {mowerRow} outside 0..{BoardGeometry.MaxRows - 1}"));
                else if (!seenMowerRows.Add(mowerRow))
                    problems.Add(new LevelProblem(source, "$.lawn.mowerRows", $"duplicate mower row {mowerRow}"));
            }
        }

        if (lawn.SodRows.Count > 0)
        {
            // A playable row is sodded by a sodRows strip OR it becomes grass through a
            // lawn.reveals window (1-4 first-time background1 covers all five rows while
            // the static sod3row only supplies the middle three). Generic geometry check.
            var terrain = Enum.TryParse<TerrainKind>(definition.Terrain?.Kind ?? "day", true, out var parsed)
                ? parsed : TerrainKind.Day;
            var leftEdge = BoardGeometry.GridToPixelX(0);
            var rightEdge = BoardGeometry.GridToPixelX(BoardGeometry.Columns - 1) + BoardGeometry.ColumnWidth;
            foreach (var playable in definition.Terrain?.PlayableRows ?? new List<int>())
            {
                if (sodded.Contains(playable))
                    continue;
                var top = BoardGeometry.GridToPixelY(0, playable, terrain);
                var bottom = playable + 1 < rows
                    ? BoardGeometry.GridToPixelY(0, playable + 1, terrain)
                    : top + (terrain is TerrainKind.Pool or TerrainKind.Fog ? BoardGeometry.RowHeightPool : BoardGeometry.RowHeightNormal);
                var coveredByReveal = lawn.Reveals.Any(reveal =>
                    reveal.SourceWidth > 0 && reveal.SourceHeight > 0 &&
                    reveal.X <= leftEdge && reveal.X + reveal.SourceWidth >= rightEdge &&
                    reveal.Y <= top && reveal.Y + reveal.SourceHeight >= bottom);
                if (!coveredByReveal)
                {
                    problems.Add(new LevelProblem(source, "$.lawn.sodRows",
                        $"playable row {playable} has no sod row"));
                }
            }
        }

        if (lawn.MowerEntryTicks is < 0 or > MaxTickValue)
        {
            problems.Add(new LevelProblem(source, "$.lawn.mowerEntryTicks",
                $"mowerEntryTicks {lawn.MowerEntryTicks} outside 0..{MaxTickValue}"));
        }

        for (var i = 0; i < lawn.Reveals.Count; i++)
        {
            var reveal = lawn.Reveals[i];
            var path = $"$.lawn.reveals[{i}]";
            if (string.IsNullOrWhiteSpace(reveal.Texture))
                problems.Add(new LevelProblem(source, path + ".texture", "texture must not be empty"));
            if (reveal.X is < -10_000 or > 10_000 || reveal.Y is < -10_000 or > 10_000)
                problems.Add(new LevelProblem(source, path, "x/y outside -10000..10000"));
            if (reveal.SourceX is < 0 or > 10_000 || reveal.SourceY is < 0 or > 10_000)
                problems.Add(new LevelProblem(source, path, "sourceX/sourceY outside 0..10000"));
            if (reveal.SourceWidth is <= 0 or > 10_000 || reveal.SourceHeight is <= 0 or > 10_000)
                problems.Add(new LevelProblem(source, path, "sourceWidth/sourceHeight must be 1..10000"));
        }

        if (lawn.SodRoll is { } sodRoll)
        {
            if (sodRoll.StartTick is < 0 or > MaxTickValue ||
                sodRoll.EndTick is <= 0 or > MaxTickValue ||
                sodRoll.EndTick <= sodRoll.StartTick)
            {
                problems.Add(new LevelProblem(source, "$.lawn.sodRoll",
                    "startTick/endTick must satisfy 0 <= startTick < endTick <= MaxTickValue"));
            }

            if (string.IsNullOrWhiteSpace(sodRoll.Reanim))
            {
                problems.Add(new LevelProblem(source, "$.lawn.sodRoll.reanim",
                    "reanim must not be empty"));
            }

            if (!LevelVocab.Contains(LevelVocab.RenderLayerNames, sodRoll.Layer))
            {
                problems.Add(new LevelProblem(source, "$.lawn.sodRoll.layer",
                    $"unknown layer '{sodRoll.Layer}'; known: {LevelVocab.Allowed(LevelVocab.RenderLayerNames)}"));
            }

            if (sodRoll.Foley is not "" && !sodRoll.Foley.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase))
            {
                problems.Add(new LevelProblem(source, "$.lawn.sodRoll.foley",
                    "foley must be an .ogg file name"));
            }
        }

        for (var i = 0; i < lawn.ExtraSodRolls.Count; i++)
        {
            var extra = lawn.ExtraSodRolls[i];
            var path = $"$.lawn.extraSodRolls[{i}]";
            if (extra.StartTick is < 0 or > MaxTickValue ||
                extra.EndTick is <= 0 or > MaxTickValue ||
                extra.EndTick <= extra.StartTick)
            {
                problems.Add(new LevelProblem(source, path,
                    "startTick/endTick must satisfy 0 <= startTick < endTick <= MaxTickValue"));
            }

            if (string.IsNullOrWhiteSpace(extra.Reanim))
            {
                problems.Add(new LevelProblem(source, path + ".reanim", "reanim must not be empty"));
            }

            if (!LevelVocab.Contains(LevelVocab.RenderLayerNames, extra.Layer))
            {
                problems.Add(new LevelProblem(source, path + ".layer",
                    $"unknown layer '{extra.Layer}'; known: {LevelVocab.Allowed(LevelVocab.RenderLayerNames)}"));
            }

            if (extra.Foley is not "" && !extra.Foley.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase))
            {
                problems.Add(new LevelProblem(source, path + ".foley", "foley must be an .ogg file name"));
            }
        }

        for (var i = 0; i < lawn.Particles.Count; i++)
        {
            var particle = lawn.Particles[i];
            var path = $"$.lawn.particles[{i}]";
            if (string.IsNullOrWhiteSpace(particle.Effect))
            {
                problems.Add(new LevelProblem(source, path + ".effect", "effect must not be empty"));
            }

            if (!LevelVocab.Contains(LevelVocab.RenderLayerNames, particle.Layer))
            {
                problems.Add(new LevelProblem(source, path + ".layer",
                    $"unknown layer '{particle.Layer}'; known: {LevelVocab.Allowed(LevelVocab.RenderLayerNames)}"));
            }
        }

        // Original 1-1 layering: reanim order 0, particle order 1 on RENDER_LAYER_TOP.
        // Extra SodRolls share the same order (1-2: two rolls on RENDER_LAYER_TOP).
        if (lawn.SodRoll is { } roll)
        {
            var maxRollOrder = roll.Order;
            foreach (var extra in lawn.ExtraSodRolls)
                maxRollOrder = Math.Max(maxRollOrder, extra.Order);
            foreach (var particle in lawn.Particles)
            {
                if (string.Equals(particle.Layer, roll.Layer, StringComparison.Ordinal) &&
                    particle.Order <= maxRollOrder)
                {
                    problems.Add(new LevelProblem(source, "$.lawn.particles",
                        "sod particles must render after the SodRoll (order > sodRoll.order)"));
                }
            }
        }
    }

    private static void CheckUniqueInts(
        List<int> values,
        string path,
        string source,
        List<LevelProblem> problems)
    {
        var seen = new HashSet<int>();
        for (var i = 0; i < values.Count; i++)
        {
            if (!seen.Add(values[i]))
            {
                problems.Add(new LevelProblem(source, $"{path}[{i}]",
                    $"duplicate value {values[i]}"));
            }
        }
    }

    private static void CheckPlant(
        string id,
        string path,
        string source,
        IReadOnlyDictionary<string, PlantDef> plants,
        List<LevelProblem> problems)
    {
        if (!plants.ContainsKey(id))
        {
            problems.Add(new LevelProblem(source, path, $"unknown seed id '{id}'"));
        }
    }

    private static void CheckZombie(
        string? id,
        string path,
        string source,
        IReadOnlyDictionary<string, ZombieDef> zombies,
        List<LevelProblem> problems)
    {
        if (!string.IsNullOrEmpty(id) && !zombies.ContainsKey(id))
        {
            problems.Add(new LevelProblem(source, path, $"unknown zombie id '{id}'"));
        }
    }
}
