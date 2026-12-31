using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Level;

namespace PVZGodotZP.Data;

/// <summary>
/// r100: one locatable cross-catalog validation finding. Source is the data file/table name,
/// Path is the JSON-like location inside it, Code is a stable machine-readable rule id and
/// Message explains the mismatch with the observed values.
/// </summary>
public sealed record ValidationIssue(string Source, string Path, string Code, string Message)
{
    public override string ToString() =>
        string.IsNullOrEmpty(Path) ? $"{Source}: [{Code}] {Message}" : $"{Source}#{Path}: [{Code}] {Message}";
}

public sealed class DataCrossValidationException : Exception
{
    public DataCrossValidationException(IReadOnlyList<ValidationIssue> issues)
        : base(BuildMessage(issues))
    {
        Issues = issues;
    }

    public IReadOnlyList<ValidationIssue> Issues { get; }

    private static string BuildMessage(IReadOnlyList<ValidationIssue> issues)
    {
        var builder = new System.Text.StringBuilder("Cross-catalog data validation failed:");
        foreach (var issue in issues)
            builder.Append(Environment.NewLine).Append("  ").Append(issue);
        return builder.ToString();
    }
}

/// <summary>
/// r100: pure-Core cross-catalog invariants for the four independently validated data tables:
/// plants.json/zombies.json (GameData), actors.json (ActorCatalog), almanac.json and cards.json.
///
/// Scope decisions (baseline data is green, see DataCrossValidatorTests):
///  * almanac plants/zombies must map to the legacy tables, to the actor definitions and to the
///    card identities; almanac is static display data and intentionally still lists dataOnly entries;
///  * the legacy tables and actors must agree on the identity tuple
///    (actorId, legacy id, legacy index, seedIndex/typeIndex) and on the duplicated gameplay
///    numbers. A few reviewed legacy-column differences are allowed explicitly below (damage 0 on
///    instant plants, FUME/PUFF seed-packet projectile shorthand); everything else is a failure;
///  * an Implemented actor must exist in plants.json/zombies.json at its legacy index, carry the
///    fields required for a runtime actor, and agree on health/armor;
///  * a level that is actually routed to LevelScene (LevelSceneRoute.IsImplemented) may only
///    reference Implemented actors from its runtime card/seed and zombie wave routes. Pending
///    (non-routed) levels, meta reward/unlock seeds, almanac, card art and store entries are
///    allowed to mention dataOnly content: those references do not spawn actors. This is the
///    minimal, currently true form of 'dataOnly must not enter a runtime route'; rejecting every
///    dataOnly mention would break the shipped pending-level and almanac/store data;
///  * component types and parameter keys/shapes are checked when the ActorCatalog is supplied
///    (ComponentParameterRules is also used by ActorCatalog itself);
///  * cross counts are pinned to the shipped baseline 49 plants / 33 zombies / 51 cards
///    (plus 49 almanac plants / 26 almanac zombies / 82 actors). Synthetic callers can pass
///    requireBaselineCounts: false while still enforcing cross-table equality.
/// </summary>
public static class DataCrossValidator
{
    public const int BaselinePlantCount = 49;
    public const int BaselineZombieCount = 33;
    /// <summary>49 plant cards + EXPLODE_O_NUT + GIANT_WALLNUT (1051 Plant.cpp:99-100) + the 15
    /// SEED_ZOMBIE_* packet identities + SEED_LEFTPEATER (v1.1.0 I,Zombie/Vasebreaker;
    /// ConstEnums.h enum SeedType, Board.cpp 1453-1539, Challenge.cpp 3971-4080) = 67 cards.</summary>
    public const int BaselineCardCount = 67;
    public const int BaselineAlmanacPlantCount = 49;
    public const int BaselineAlmanacZombieCount = 26;
    public const int BaselineActorCount = BaselinePlantCount + BaselineZombieCount;

    private const string PlantsSource = "plants.json";
    private const string ZombiesSource = "zombies.json";
    private const string ActorsSource = "actors.json";
    private const string AlmanacSource = "almanac.json";
    private const string CardsSource = "cards.json";
    private const string CountsSource = "catalog-counts";

    /// <summary>
    /// Validates every cross invariant available from GameData + ActorCatalog (and, when
    /// supplied, AlmanacCatalog + CardCatalog), including the routed-level dataOnly gate.
    /// </summary>
    public static IReadOnlyList<ValidationIssue> Validate(
        GameData data,
        ActorCatalog actors,
        AlmanacCatalog? almanac = null,
        CardCatalog? cards = null,
        bool requireBaselineCounts = true)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(actors);
        var issues = new List<ValidationIssue>();
        ValidateTables(data.Plants, data.Zombies, actors, almanac, cards, requireBaselineCounts, issues);
        ValidateRoutedLevels(data, actors, cards, issues);
        return issues;
    }

    /// <summary>
    /// Table-only overload for tools/tests that do not have a GameData instance (it can also
    /// represent duplicate seedIndex/typeIndex lists that the GameData constructor would reject).
    /// It covers identity/index uniqueness, cross-table links, implemented actors, components,
    /// almanac/cards and counts, but not routed-level references.
    /// </summary>
    public static IReadOnlyList<ValidationIssue> ValidateTables(
        IReadOnlyList<PlantDef> plants,
        IReadOnlyList<ZombieDef> zombies,
        ActorCatalog actors,
        AlmanacCatalog? almanac = null,
        CardCatalog? cards = null,
        bool requireBaselineCounts = true)
    {
        ArgumentNullException.ThrowIfNull(plants);
        ArgumentNullException.ThrowIfNull(zombies);
        ArgumentNullException.ThrowIfNull(actors);
        var issues = new List<ValidationIssue>();
        ValidateTables(plants, zombies, actors, almanac, cards, requireBaselineCounts, issues);
        return issues;
    }

    public static void ThrowIfInvalid(IEnumerable<ValidationIssue> issues)
    {
        ArgumentNullException.ThrowIfNull(issues);
        var list = issues as IReadOnlyList<ValidationIssue> ?? issues.ToList();
        if (list.Count > 0)
            throw new DataCrossValidationException(list);
    }

    private static void ValidateTables(
        IReadOnlyList<PlantDef> plants,
        IReadOnlyList<ZombieDef> zombies,
        ActorCatalog actors,
        AlmanacCatalog? almanac,
        CardCatalog? cards,
        bool requireBaselineCounts,
        List<ValidationIssue> issues)
    {
        ValidateCounts(plants, zombies, actors, almanac, cards, requireBaselineCounts, issues);
        ValidateTableIdentities(plants, zombies, issues, out var plantBySeed, out var plantById, out var zombieByType, out var zombieById);
        ValidateActorsAndComponents(actors, issues, out var actorByPlantIndex, out var actorByZombieIndex);
        ValidateImplementedActorMapping(actors, plantById, zombieById, issues);
        ValidatePlantActorLinks(plants, actorByPlantIndex, issues);
        ValidateZombieActorLinks(zombies, actorByZombieIndex, issues);
        ValidateAlmanac(almanac, plants, zombies, plantBySeed, zombieByType, actorByPlantIndex, actorByZombieIndex, cards, issues);
        ValidateCardMappings(plants, plantBySeed, actorByPlantIndex, cards, issues);
    }

    private static void Add(List<ValidationIssue> issues, string source, string path, string code, string message) =>
        issues.Add(new ValidationIssue(source, path, code, message));

    // --------------------------------------------------------------------- counts

    private static void ValidateCounts(
        IReadOnlyList<PlantDef> plants,
        IReadOnlyList<ZombieDef> zombies,
        ActorCatalog actors,
        AlmanacCatalog? almanac,
        CardCatalog? cards,
        bool requireBaselineCounts,
        List<ValidationIssue> issues)
    {
        if (requireBaselineCounts)
        {
            if (plants.Count != BaselinePlantCount)
                Add(issues, CountsSource, "$.plants", "count.baseline.plants",
                    $"plants.json has {plants.Count} plants; the pinned baseline is {BaselinePlantCount}.");
            if (zombies.Count != BaselineZombieCount)
                Add(issues, CountsSource, "$.zombies", "count.baseline.zombies",
                    $"zombies.json has {zombies.Count} zombies; the pinned baseline is {BaselineZombieCount}.");
            if (cards is not null && cards.Count != BaselineCardCount)
                Add(issues, CountsSource, "$.cards", "count.baseline.cards",
        $"CardCatalog has {cards.Count} card identities; the pinned baseline is {BaselineCardCount} (49 plant cards + EXPLODE_O_NUT + GIANT_WALLNUT + 15 SEED_ZOMBIE_* + SEED_LEFTPEATER).");
        }

        // v1.1.3 v113-bowlingplants: EXPLODE_O_NUT (P_50, legacyIndex 49) and GIANT_WALLNUT
        // (P_51, 50) are real 1051 WNB Plant entities (gPlantDefs 74-75) kept out of
        // plants.json/almanac (still 49) and off the seed-bank card table (cards still 67).
        var plantSeedIndexes = new HashSet<int>();
        foreach (var p in plants) plantSeedIndexes.Add(p.SeedIndex);
        var extraPlantActors = actors.Plants.Where(a => !plantSeedIndexes.Contains(a.LegacyIndex)).ToList();
        var wnbExtrasOk = extraPlantActors.Count == 2 &&
            extraPlantActors.Any(a => a.LegacyId == "EXPLODE_O_NUT" && a.LegacyIndex == 49) &&
            extraPlantActors.Any(a => a.LegacyId == "GIANT_WALLNUT" && a.LegacyIndex == 50);
        if (actors.Plants.Count - extraPlantActors.Count != plants.Count || !wnbExtrasOk)
            Add(issues, CountsSource, "$.plants", "count.actors.plants",
                $"plants.json has {plants.Count} plants and actors.json has {actors.Plants.Count} plant actors " +
                "(allowed extras: EXPLODE_O_NUT P_50 legacyIndex 49, GIANT_WALLNUT P_51 legacyIndex 50).");
        if (zombies.Count != actors.Zombies.Count)
            Add(issues, CountsSource, "$.zombies", "count.actors.zombies",
                $"zombies.json has {zombies.Count} zombies but actors.json has {actors.Zombies.Count} zombie actors.");

        if (almanac is null)
            return;

        if (almanac.Plants.Count != BaselineAlmanacPlantCount)
            Add(issues, CountsSource, "$.almanac.plants", "count.baseline.almanacPlants",
                $"almanac.json has {almanac.Plants.Count} plants; the pinned baseline is {BaselineAlmanacPlantCount}.");
        if (almanac.Zombies.Count != BaselineAlmanacZombieCount)
            Add(issues, CountsSource, "$.almanac.zombies", "count.baseline.almanacZombies",
                $"almanac.json has {almanac.Zombies.Count} zombies; the pinned baseline is {BaselineAlmanacZombieCount}.");
        if (almanac.Plants.Count != plants.Count)
            Add(issues, CountsSource, "$.almanac.plants", "count.almanac.plants",
                $"almanac.json has {almanac.Plants.Count} plants but plants.json has {plants.Count}.");
        if (almanac.Zombies.Count > zombies.Count)
            Add(issues, CountsSource, "$.almanac.zombies", "count.almanac.zombies",
                $"almanac.json has {almanac.Zombies.Count} zombies but zombies.json has only {zombies.Count}.");
    }

    // ------------------------------------------------------- legacy table identity

    private static void ValidateTableIdentities(
        IReadOnlyList<PlantDef> plants,
        IReadOnlyList<ZombieDef> zombies,
        List<ValidationIssue> issues,
        out Dictionary<int, PlantDef> plantBySeed,
        out Dictionary<string, PlantDef> plantById,
        out Dictionary<int, ZombieDef> zombieByType,
        out Dictionary<string, ZombieDef> zombieById)
    {
        plantBySeed = new Dictionary<int, PlantDef>();
        plantById = new Dictionary<string, PlantDef>(StringComparer.Ordinal);
        zombieByType = new Dictionary<int, ZombieDef>();
        zombieById = new Dictionary<string, ZombieDef>(StringComparer.Ordinal);
        var plantActorIds = new HashSet<string>(StringComparer.Ordinal);
        var zombieActorIds = new HashSet<string>(StringComparer.Ordinal);

        for (var i = 0; i < plants.Count; i++)
        {
            var plant = plants[i];
            var path = $"$.plants[{i}]";
            if (string.IsNullOrWhiteSpace(plant.Id))
                Add(issues, PlantsSource, path + ".id", "plant.id.empty", $"plants[{i}] has an empty id.");
            else if (!plantById.TryAdd(plant.Id, plant))
                Add(issues, PlantsSource, path + ".id", "plant.id.duplicate", $"plants[{i}]: duplicate plant id '{plant.Id}'.");

            if (plant.SeedIndex < 0 || plant.SeedIndex >= plants.Count)
                Add(issues, PlantsSource, path + ".seedIndex", "plant.seedIndex.range",
                    $"plants[{i}] '{plant.Id}' seedIndex {plant.SeedIndex} is outside 0..{plants.Count - 1}.");
            else if (!plantBySeed.TryAdd(plant.SeedIndex, plant))
                Add(issues, PlantsSource, path + ".seedIndex", "plant.seedIndex.duplicate",
                    $"plants[{i}] '{plant.Id}' repeats seedIndex {plant.SeedIndex}.");

            ValidateActorIdString(plant.ActorId, ActorSeries.Plant, plantActorIds, PlantsSource, path + ".actorId",
                "plant", $"plants[{i}] '{plant.Id}'", issues);
        }

        for (var i = 0; i < zombies.Count; i++)
        {
            var zombie = zombies[i];
            var path = $"$.zombies[{i}]";
            if (string.IsNullOrWhiteSpace(zombie.Id))
                Add(issues, ZombiesSource, path + ".id", "zombie.id.empty", $"zombies[{i}] has an empty id.");
            else if (!zombieById.TryAdd(zombie.Id, zombie))
                Add(issues, ZombiesSource, path + ".id", "zombie.id.duplicate", $"zombies[{i}]: duplicate zombie id '{zombie.Id}'.");

            if (zombie.TypeIndex < 0 || zombie.TypeIndex >= zombies.Count)
                Add(issues, ZombiesSource, path + ".typeIndex", "zombie.typeIndex.range",
                    $"zombies[{i}] '{zombie.Id}' typeIndex {zombie.TypeIndex} is outside 0..{zombies.Count - 1}.");
            else if (!zombieByType.TryAdd(zombie.TypeIndex, zombie))
                Add(issues, ZombiesSource, path + ".typeIndex", "zombie.typeIndex.duplicate",
                    $"zombies[{i}] '{zombie.Id}' repeats typeIndex {zombie.TypeIndex}.");

            ValidateActorIdString(zombie.ActorId, ActorSeries.Zombie, zombieActorIds, ZombiesSource, path + ".actorId",
                "zombie", $"zombies[{i}] '{zombie.Id}'", issues);
        }
    }

    private static void ValidateActorIdString(
        string? actorId,
        ActorSeries expectedSeries,
        HashSet<string> seen,
        string source,
        string path,
        string label,
        string owner,
        List<ValidationIssue> issues)
    {
        if (string.IsNullOrWhiteSpace(actorId))
        {
            Add(issues, source, path, $"{label}.actorId.empty", $"{owner} has an empty actorId.");
            return;
        }

        if (!ActorId.TryParse(actorId, out var parsed) || parsed.Series != expectedSeries)
        {
            Add(issues, source, path, $"{label}.actorId.format",
                $"{owner} actorId '{actorId}' is not a valid {expectedSeries} actor id (P_01/Z_01 style).");
            return;
        }

        if (!seen.Add(actorId))
            Add(issues, source, path, $"{label}.actorId.duplicate",
                $"{owner} actorId '{actorId}' is used by more than one {label}.");
    }

    // ----------------------------------------------------------- actors + components

    private static void ValidateActorsAndComponents(
        ActorCatalog actors,
        List<ValidationIssue> issues,
        out Dictionary<int, ActorDefinition> actorByPlantIndex,
        out Dictionary<int, ActorDefinition> actorByZombieIndex)
    {
        actorByPlantIndex = new Dictionary<int, ActorDefinition>();
        actorByZombieIndex = new Dictionary<int, ActorDefinition>();
        var actorIds = new HashSet<string>(StringComparer.Ordinal);
        var legacyIds = new HashSet<string>(StringComparer.Ordinal);
        ValidateActorList(actors.Plants, ActorKind.Plant, "plants", actorByPlantIndex, actorIds, legacyIds, issues);
        ValidateActorList(actors.Zombies, ActorKind.Zombie, "zombies", actorByZombieIndex, actorIds, legacyIds, issues);
        ValidateActorCrossReferences(actors, issues);
    }

    /// <summary>
    /// Runtime cross-references between actor definitions: the Dancer component spawns its
    /// backup dancer by actor id (IActorHost.SpawnSummonedZombie), so that target is another
    /// runtime route and must resolve to an Implemented zombie. DataOnly targets are rejected.
    /// </summary>
    private static void ValidateActorCrossReferences(ActorCatalog actors, List<ValidationIssue> issues)
    {
        var byId = new Dictionary<string, ActorDefinition>(StringComparer.Ordinal);
        foreach (var actor in actors.Plants.Concat(actors.Zombies))
            byId.TryAdd(actor.Id, actor);

        void CheckSummon(ActorDefinition actor, string path)
        {
            var summon = actor.Dancer?.SummonActorId;
            if (string.IsNullOrWhiteSpace(summon))
                return;
            if (!byId.TryGetValue(summon, out var target))
            {
                Add(issues, ActorsSource, path, "actor.dancer.summon.unmapped",
                    $"{actor.Id} ({actor.LegacyId}) summons unknown actor '{summon}'.");
                return;
            }
            if (target.Kind != ActorKind.Zombie)
                Add(issues, ActorsSource, path, "actor.dancer.summon.kind",
                    $"{actor.Id} ({actor.LegacyId}) summons '{summon}', which is a {target.Kind} actor, not a zombie.");
            else if (target.Status != ActorImplementationStatus.Implemented)
                Add(issues, ActorsSource, path, "actor.dancer.summon.dataOnly",
                    $"{actor.Id} ({actor.LegacyId}) summons {target.Id} ({target.LegacyId}) which is {target.Status}; a runtime summon route requires an Implemented zombie.");
        }

        for (var i = 0; i < actors.Plants.Count; i++)
        {
            var actor = actors.Plants[i];
            if (actor.Dancer is not null)
                CheckSummon(actor, $"$.plants[{i}].dancer.summonActorId");
        }
        for (var i = 0; i < actors.Zombies.Count; i++)
        {
            var actor = actors.Zombies[i];
            if (actor.Dancer is not null)
                CheckSummon(actor, $"$.zombies[{i}].dancer.summonActorId");
        }
    }

    private static void ValidateActorList(
        IReadOnlyList<ActorDefinition> list,
        ActorKind kind,
        string arrayName,
        Dictionary<int, ActorDefinition> byIndex,
        HashSet<string> actorIds,
        HashSet<string> legacyIds,
        List<ValidationIssue> issues)
    {
        var seenIndices = new HashSet<int>();
        for (var i = 0; i < list.Count; i++)
        {
            var actor = list[i];
            var path = $"$.{arrayName}[{i}]";
            var owner = $"actors.json {arrayName}[{i}] '{actor.Id}' ({actor.LegacyId})";

            if (string.IsNullOrWhiteSpace(actor.Id))
                Add(issues, ActorsSource, path + ".actorId", "actor.id.empty", $"{arrayName}[{i}] has an empty actorId.");
            else if (!actorIds.Add(actor.Id))
                Add(issues, ActorsSource, path + ".actorId", "actor.id.duplicate", $"{owner}: duplicate actorId.");

            if (!ActorId.TryParse(actor.Id, out var parsed) || parsed.Series != (kind == ActorKind.Plant ? ActorSeries.Plant : ActorSeries.Zombie))
                Add(issues, ActorsSource, path + ".actorId", "actor.id.format",
                    $"{owner}: actorId is not a valid {kind} actor id.");
            if (actor.Kind != kind)
                Add(issues, ActorsSource, path + ".kind", "actor.kind.mismatch",
                    $"{owner}: kind is {actor.Kind}, expected {kind} for the {arrayName} array.");

            if (string.IsNullOrWhiteSpace(actor.LegacyId))
                Add(issues, ActorsSource, path + ".legacyId", "actor.legacyId.empty", $"{owner}: legacyId must not be empty.");
            else if (!legacyIds.Add(actor.LegacyId))
                Add(issues, ActorsSource, path + ".legacyId", "actor.legacyId.duplicate",
                    $"{owner}: duplicate legacyId '{actor.LegacyId}' across the actor catalog.");

            if (actor.LegacyIndex < 0 || actor.LegacyIndex >= list.Count)
                Add(issues, ActorsSource, path + ".legacyIndex", "actor.legacyIndex.range",
                    $"{owner}: legacyIndex {actor.LegacyIndex} is outside 0..{list.Count - 1}.");
            else
            {
                if (!seenIndices.Add(actor.LegacyIndex))
                    Add(issues, ActorsSource, path + ".legacyIndex", "actor.legacyIndex.duplicate",
                        $"{owner}: duplicate legacyIndex {actor.LegacyIndex}.");
                byIndex.TryAdd(actor.LegacyIndex, actor);
            }

            if (actor.Status == ActorImplementationStatus.Implemented)
                ValidateImplementedActorFields(actor, kind, path, issues);

            ValidateActorComponents(actor, path, issues);
        }

        if (seenIndices.Count != list.Count)
            Add(issues, ActorsSource, $"$.{arrayName}", "actor.legacyIndex.coverage",
                $"{arrayName}: {seenIndices.Count} unique legacyIndex values for {list.Count} actors.");
    }

    private static void ValidateImplementedActorFields(ActorDefinition actor, ActorKind kind, string path, List<ValidationIssue> issues)
    {
        var owner = $"{actor.Id} ({actor.LegacyId})";
        if (string.IsNullOrWhiteSpace(actor.DisplayNameKey))
            Add(issues, ActorsSource, path + ".displayNameKey", "actor.implemented.displayNameKey",
                $"{owner} is implemented but has no displayNameKey.");
        if (actor.Reanim is null)
            Add(issues, ActorsSource, path + ".reanim", "actor.implemented.reanim",
                $"{owner} is implemented but has no reanim visual definition.");
        if (!HasComponent(actor, "health"))
            Add(issues, ActorsSource, path + ".components", "actor.implemented.healthComponent",
                $"{owner} is implemented but has no 'health' component.");
        if (kind == ActorKind.Zombie)
        {
            if (!HasComponent(actor, "walker"))
                Add(issues, ActorsSource, path + ".components", "actor.implemented.walkerComponent",
                    $"{owner} is an implemented zombie but has no 'walker' component.");
            if (actor.VisualRootOffset is null)
                Add(issues, ActorsSource, path + ".visualRootOffset", "actor.implemented.visualRootOffset",
                    $"{owner} is an implemented zombie but has no visualRootOffset.");
        }
    }

    private static bool HasComponent(ActorDefinition actor, string type) =>
        actor.Components is not null &&
        actor.Components.Any(component => component is not null &&
            string.Equals(component.Type, type, StringComparison.OrdinalIgnoreCase));

    private static void ValidateActorComponents(ActorDefinition actor, string actorPath, List<ValidationIssue> issues)
    {
        if (actor.Components is null)
            return;
        var seenTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < actor.Components.Count; i++)
        {
            var component = actor.Components[i];
            var path = $"{actorPath}.components[{i}]";
            if (component is null)
            {
                Add(issues, ActorsSource, path, "component.null", $"{actor.Id}: component entry is null.");
                continue;
            }

            if (string.IsNullOrWhiteSpace(component.Type) || !ComponentParameterRules.IsKnownComponentType(component.Type))
            {
                Add(issues, ActorsSource, path + ".type", "component.type.unknown",
                    $"{actor.Id} ({actor.LegacyId}): unknown component type '{component.Type}'.");
                continue;
            }

            if (!seenTypes.Add(component.Type))
                Add(issues, ActorsSource, path + ".type", "component.type.duplicate",
                    $"{actor.Id} ({actor.LegacyId}): duplicate component '{component.Type}'.");

            if (component.Parameters is null)
                continue;

            foreach (var pair in component.Parameters)
            {
                if (!ComponentParameterRules.TryGetSpec(component.Type, pair.Key, out var spec))
                {
                    Add(issues, ActorsSource, path + ".params." + pair.Key, "component.param.unknown",
                        $"{actor.Id} ({actor.LegacyId}): component '{component.Type}' has unknown parameter '{pair.Key}'.");
                    continue;
                }

                if (!ComponentParameterRules.MatchesKind(pair.Value, spec.Kind))
                {
                    Add(issues, ActorsSource, path + ".params." + pair.Key, "component.param.kind",
                        $"{actor.Id} ({actor.LegacyId}): component '{component.Type}' parameter '{pair.Key}' must be {spec.Kind}, got {pair.Value.ValueKind}.");
                    continue;
                }

                // The per-component nocturnal mirror is legacy (runtime reads ActorDefinition.Nocturnal);
                // if it is still present it must at least agree with the authoritative top-level flag.
                if (spec.Legacy && string.Equals(pair.Key, "nocturnal", StringComparison.Ordinal) &&
                    pair.Value.ValueKind is System.Text.Json.JsonValueKind.True or System.Text.Json.JsonValueKind.False &&
                    pair.Value.GetBoolean() != actor.Nocturnal)
                {
                    Add(issues, ActorsSource, path + ".params.nocturnal", "component.param.nocturnal",
                        $"{actor.Id} ({actor.LegacyId}): legacy component '{component.Type}'.params.nocturnal={pair.Value.GetBoolean()} disagrees with top-level nocturnal={actor.Nocturnal}.");
                }
            }
        }
    }

    /// <summary>
    /// Literal 'an Implemented actor must exist in plants.json/zombies.json' direction: an
    /// implemented actor cannot rely on the legacy-table loop alone, because removing its
    /// legacy-table row (or renaming its legacyId only on the actor side) must fail here too.
    /// </summary>
    private static void ValidateImplementedActorMapping(
        ActorCatalog actors,
        Dictionary<string, PlantDef> plantById,
        Dictionary<string, ZombieDef> zombieById,
        List<ValidationIssue> issues)
    {
        for (var i = 0; i < actors.Plants.Count; i++)
        {
            var actor = actors.Plants[i];
            if (actor.Status != ActorImplementationStatus.Implemented)
                continue;
            var path = $"$.plants[{i}].legacyId";
            if (!plantById.TryGetValue(actor.LegacyId, out var plant))
            {
                // v1.1.3 v113-bowlingplants: WNB-only Plant entities (1051 gPlantDefs 74-75) are
                // carried as P_50/P_51 plant actors without a plants.json seed-bank row.
                if (actor.LegacyId is "EXPLODE_O_NUT" or "GIANT_WALLNUT" &&
                    ((actor.LegacyId == "EXPLODE_O_NUT" && actor.LegacyIndex == 49) ||
                     (actor.LegacyId == "GIANT_WALLNUT" && actor.LegacyIndex == 50)))
                    continue;
                Add(issues, ActorsSource, path, "actor.implemented.unmapped",
                    $"{actor.Id} ({actor.LegacyId}) is implemented but no plants.json plant has id '{actor.LegacyId}'.");
                continue;
            }
            if (plant.SeedIndex != actor.LegacyIndex)
                Add(issues, ActorsSource, path, "actor.implemented.indexMismatch",
                    $"{actor.Id} ({actor.LegacyId}) legacyIndex {actor.LegacyIndex} != plants.json {plant.Id} seedIndex {plant.SeedIndex}.");
            if (!string.Equals(plant.ActorId, actor.Id, StringComparison.Ordinal))
                Add(issues, ActorsSource, path, "actor.implemented.actorIdMismatch",
                    $"{actor.Id} ({actor.LegacyId}) is implemented but plants.json {plant.Id} actorId is '{plant.ActorId}'.");
        }

        for (var i = 0; i < actors.Zombies.Count; i++)
        {
            var actor = actors.Zombies[i];
            if (actor.Status != ActorImplementationStatus.Implemented)
                continue;
            var path = $"$.zombies[{i}].legacyId";
            if (!zombieById.TryGetValue(actor.LegacyId, out var zombie))
            {
                Add(issues, ActorsSource, path, "actor.implemented.unmapped",
                    $"{actor.Id} ({actor.LegacyId}) is implemented but no zombies.json zombie has id '{actor.LegacyId}'.");
                continue;
            }
            if (zombie.TypeIndex != actor.LegacyIndex)
                Add(issues, ActorsSource, path, "actor.implemented.indexMismatch",
                    $"{actor.Id} ({actor.LegacyId}) legacyIndex {actor.LegacyIndex} != zombies.json {zombie.Id} typeIndex {zombie.TypeIndex}.");
            if (!string.Equals(zombie.ActorId, actor.Id, StringComparison.Ordinal))
                Add(issues, ActorsSource, path, "actor.implemented.actorIdMismatch",
                    $"{actor.Id} ({actor.LegacyId}) is implemented but zombies.json {zombie.Id} actorId is '{zombie.ActorId}'.");
        }
    }

    // -------------------------------------------------------------- plant <-> actor

    private static void ValidatePlantActorLinks(
        IReadOnlyList<PlantDef> plants,
        Dictionary<int, ActorDefinition> actorByPlantIndex,
        List<ValidationIssue> issues)
    {
        for (var i = 0; i < plants.Count; i++)
        {
            var plant = plants[i];
            var path = $"$.plants[{i}]";
            if (!actorByPlantIndex.TryGetValue(plant.SeedIndex, out var actor))
            {
                Add(issues, PlantsSource, path + ".actorId", "plant.actor.missing",
                    $"plants[{i}] '{plant.Id}' seedIndex {plant.SeedIndex}: no actors.json plant has legacyIndex {plant.SeedIndex}.");
                continue;
            }

            var owner = $"plants[{i}] '{plant.Id}'";
            if (!string.Equals(actor.Id, plant.ActorId, StringComparison.Ordinal))
                Add(issues, PlantsSource, path + ".actorId", "plant.actorId.mismatch",
                    $"{owner} actorId '{plant.ActorId}' != actor at legacyIndex {plant.SeedIndex} ('{actor.Id}').");
            if (!string.Equals(actor.LegacyId, plant.Id, StringComparison.Ordinal))
                Add(issues, PlantsSource, path + ".id", "plant.legacyId.mismatch",
                    $"{owner} != actors.json plant legacyIndex {plant.SeedIndex} legacyId '{actor.LegacyId}'.");
            if (actor.Kind != ActorKind.Plant)
                Add(issues, PlantsSource, path, "plant.kind.mismatch",
                    $"{owner} maps to actor '{actor.Id}' whose kind is {actor.Kind}.");
            if (actor.Health != plant.Health)
                Add(issues, PlantsSource, path + ".health", "plant.health.mismatch",
                    $"{owner} health {plant.Health} != actor {actor.Id} health {actor.Health}.");
            if (actor.AttackInterval != plant.LaunchRateTicks)
                Add(issues, PlantsSource, path + ".launchRateTicks", "plant.launchRate.mismatch",
                    $"{owner} launchRateTicks {plant.LaunchRateTicks} != actor {actor.Id} attackInterval {actor.AttackInterval}.");
            if (actor.Damage != plant.Damage && !IsAllowedPlantDamageDifference(plant, actor))
                Add(issues, PlantsSource, path + ".damage", "plant.damage.mismatch",
                    $"{owner} damage {plant.Damage} != actor {actor.Id} damage {actor.Damage} (no reviewed exception matches this pair).");
            if (!string.Equals(actor.Projectile, plant.Projectile, StringComparison.Ordinal) &&
                !IsAllowedPlantProjectileDifference(plant, actor))
                Add(issues, PlantsSource, path + ".projectile", "plant.projectile.mismatch",
                    $"{owner} projectile '{plant.Projectile}' != actor {actor.Id} projectile '{actor.Projectile}' (no reviewed exception matches this pair).");
        }
    }

    /// <summary>
    /// Reviewed legacy-column differences (r100 baseline): CHERRY_BOMB/POTATO_MINE/CHOMPER carry
    /// their 1800 area/chomp damage in the component/actor contract while plants.json.damage stays
    /// 0 (it was the direct-shot column); FUME_SHROOM and SCAREDY_SHROOM keep the old seed-packet
    /// shorthand ('FUME'/'PUFF') in plants.json while the actor runtime uses 'NONE'/'SCAREDY_PUFF'.
    /// The exception is exact: any other mismatch (including these ids drifting to other values) fails.
    /// </summary>
    private static bool IsAllowedPlantDamageDifference(PlantDef plant, ActorDefinition actor) =>
        plant.Damage == 0 && actor.Damage == 1800 &&
        plant.Id is "CHERRY_BOMB" or "POTATO_MINE" or "CHOMPER";

    private static bool IsAllowedPlantProjectileDifference(PlantDef plant, ActorDefinition actor) =>
        (plant.Id == "FUME_SHROOM" && plant.Projectile == "FUME" && actor.Projectile == "NONE") ||
        (plant.Id == "SCAREDY_SHROOM" && plant.Projectile == "PUFF" && actor.Projectile == "SCAREDY_PUFF");

    // ------------------------------------------------------------- zombie <-> actor

    private static void ValidateZombieActorLinks(
        IReadOnlyList<ZombieDef> zombies,
        Dictionary<int, ActorDefinition> actorByZombieIndex,
        List<ValidationIssue> issues)
    {
        for (var i = 0; i < zombies.Count; i++)
        {
            var zombie = zombies[i];
            var path = $"$.zombies[{i}]";
            if (!actorByZombieIndex.TryGetValue(zombie.TypeIndex, out var actor))
            {
                Add(issues, ZombiesSource, path + ".actorId", "zombie.actor.missing",
                    $"zombies[{i}] '{zombie.Id}' typeIndex {zombie.TypeIndex}: no actors.json zombie has legacyIndex {zombie.TypeIndex}.");
                continue;
            }

            var owner = $"zombies[{i}] '{zombie.Id}'";
            if (!string.Equals(actor.Id, zombie.ActorId, StringComparison.Ordinal))
                Add(issues, ZombiesSource, path + ".actorId", "zombie.actorId.mismatch",
                    $"{owner} actorId '{zombie.ActorId}' != actor at legacyIndex {zombie.TypeIndex} ('{actor.Id}').");
            if (!string.Equals(actor.LegacyId, zombie.Id, StringComparison.Ordinal))
                Add(issues, ZombiesSource, path + ".id", "zombie.legacyId.mismatch",
                    $"{owner} != actors.json zombie legacyIndex {zombie.TypeIndex} legacyId '{actor.LegacyId}'.");
            if (actor.Kind != ActorKind.Zombie)
                Add(issues, ZombiesSource, path, "zombie.kind.mismatch",
                    $"{owner} maps to actor '{actor.Id}' whose kind is {actor.Kind}.");
            if (actor.Health != zombie.BodyHealth)
                Add(issues, ZombiesSource, path + ".bodyHealth", "zombie.bodyHealth.mismatch",
                    $"{owner} bodyHealth {zombie.BodyHealth} != actor {actor.Id} health {actor.Health}.");

            var armor = actor.Components?.FirstOrDefault(component => component is not null &&
                string.Equals(component.Type, "armor", StringComparison.OrdinalIgnoreCase));
            CompareArmor(zombie, actor, armor, path, ".helmetHealth", zombie.HelmetHealth, armor?.GetInt("helmetHealth", 0) ?? 0, "zombie.helmetHealth.mismatch", issues);
            CompareArmor(zombie, actor, armor, path, ".shieldHealth", zombie.ShieldHealth, armor?.GetInt("shieldHealth", 0) ?? 0, "zombie.shieldHealth.mismatch", issues);
            CompareArmor(zombie, actor, armor, path, ".helmetType", zombie.HelmetType, armor?.GetInt("helmetType", 0) ?? 0, "zombie.helmetType.mismatch", issues);
            CompareArmor(zombie, actor, armor, path, ".shieldType", zombie.ShieldType, armor?.GetInt("shieldType", 0) ?? 0, "zombie.shieldType.mismatch", issues);
        }
    }

    private static void CompareArmor(
        ZombieDef zombie,
        ActorDefinition actor,
        ComponentDefinition? armor,
        string path,
        string field,
        int tableValue,
        int actorValue,
        string code,
        List<ValidationIssue> issues)
    {
        if (tableValue == actorValue)
            return;
        var actorSide = armor is null
            ? $"no armor component (effective 0)"
            : $"actor armor params (effective {actorValue})";
        Add(issues, ZombiesSource, path + field, code,
            $"zombies.json '{zombie.Id}' {field[1..]} {tableValue} != actor {actor.Id} {actorSide}.");
    }

    // ------------------------------------------------------------------- almanac

    private static void ValidateAlmanac(
        AlmanacCatalog? almanac,
        IReadOnlyList<PlantDef> plants,
        IReadOnlyList<ZombieDef> zombies,
        Dictionary<int, PlantDef> plantBySeed,
        Dictionary<int, ZombieDef> zombieByType,
        Dictionary<int, ActorDefinition> actorByPlantIndex,
        Dictionary<int, ActorDefinition> actorByZombieIndex,
        CardCatalog? cards,
        List<ValidationIssue> issues)
    {
        if (almanac is null)
            return;

        var almanacPlantIds = new HashSet<string>(StringComparer.Ordinal);
        var almanacPlantIndices = new HashSet<int>();
        for (var i = 0; i < almanac.Plants.Count; i++)
        {
            var entry = almanac.Plants[i];
            var path = $"$.plants[{i}]";
            var owner = $"almanac.json plants[{i}] '{entry.Id}'";
            if (string.IsNullOrWhiteSpace(entry.Id))
                Add(issues, AlmanacSource, path + ".id", "almanac.plant.id.empty", $"{owner}: empty id.");
            else if (!almanacPlantIds.Add(entry.Id))
                Add(issues, AlmanacSource, path + ".id", "almanac.plant.id.duplicate", $"{owner}: duplicate almanac plant id.");
            if (entry.SeedIndex != i)
                Add(issues, AlmanacSource, path + ".seedIndex", "almanac.plant.seedIndex.order",
                    $"{owner}: seedIndex {entry.SeedIndex} != almanac position {i}.");
            if (!almanacPlantIndices.Add(entry.SeedIndex))
                Add(issues, AlmanacSource, path + ".seedIndex", "almanac.plant.seedIndex.duplicate",
                    $"{owner}: duplicate seedIndex {entry.SeedIndex}.");

            if (!plantBySeed.TryGetValue(entry.SeedIndex, out var plant))
            {
                Add(issues, AlmanacSource, path + ".id", "almanac.plant.unmapped",
                    $"{owner}: no plants.json entry has seedIndex {entry.SeedIndex}.");
            }
            else
            {
                if (!string.Equals(entry.Id, plant.Id, StringComparison.Ordinal))
                    Add(issues, AlmanacSource, path + ".id", "almanac.plant.id.mismatch",
                        $"{owner} != plants.json seedIndex {entry.SeedIndex} id '{plant.Id}'.");
                if (entry.Cost != plant.Cost)
                    Add(issues, AlmanacSource, path + ".cost", "almanac.plant.cost.mismatch",
                        $"{owner} cost {entry.Cost} != plants.json {plant.Id} cost {plant.Cost}.");
                if (entry.RechargeTicks != plant.RechargeTicks)
                    Add(issues, AlmanacSource, path + ".rechargeTicks", "almanac.plant.recharge.mismatch",
                        $"{owner} rechargeTicks {entry.RechargeTicks} != plants.json {plant.Id} rechargeTicks {plant.RechargeTicks}.");
            }

            if (!actorByPlantIndex.TryGetValue(entry.SeedIndex, out var actor))
                Add(issues, AlmanacSource, path + ".id", "almanac.plant.actor.missing",
                    $"{owner}: no actors.json plant has legacyIndex {entry.SeedIndex}.");
            else if (actor.Kind != ActorKind.Plant || actor.LegacyIndex != entry.SeedIndex ||
                     !string.Equals(actor.LegacyId, entry.Id, StringComparison.Ordinal))
                Add(issues, AlmanacSource, path + ".id", "almanac.plant.actor.mismatch",
                    $"{owner}: actors.json plant at legacyIndex {entry.SeedIndex} is '{actor.Id}' legacyId '{actor.LegacyId}'.");

            if (cards is not null)
            {
                if (!cards.TryGet(entry.Id, out var card))
                    Add(issues, AlmanacSource, path + ".id", "almanac.plant.card.missing",
                        $"{owner}: no card identity exists for this almanac plant.");
                else if (!card.IsPlant || card.SeedIndex != entry.SeedIndex ||
                         !string.Equals(card.Id, entry.Id, StringComparison.Ordinal))
                    Add(issues, AlmanacSource, path + ".id", "almanac.plant.card.mismatch",
                        $"{owner}: cards.json/CardCatalog card '{card.Id}' isPlant={card.IsPlant} seedIndex={card.SeedIndex}.");
            }
        }

        foreach (var plant in plants)
        {
            if (!almanacPlantIndices.Contains(plant.SeedIndex))
                Add(issues, AlmanacSource, $"$.plants[{plant.SeedIndex}]", "almanac.plant.missing",
                    $"plants.json '{plant.Id}' (seedIndex {plant.SeedIndex}) has no almanac plant entry.");
        }

        var almanacZombieIds = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < almanac.Zombies.Count; i++)
        {
            var entry = almanac.Zombies[i];
            var path = $"$.zombies[{i}]";
            var owner = $"almanac.json zombies[{i}] '{entry.Id}'";
            if (string.IsNullOrWhiteSpace(entry.Id))
                Add(issues, AlmanacSource, path + ".id", "almanac.zombie.id.empty", $"{owner}: empty id.");
            else if (!almanacZombieIds.Add(entry.Id))
                Add(issues, AlmanacSource, path + ".id", "almanac.zombie.id.duplicate", $"{owner}: duplicate almanac zombie id.");
            if (entry.TypeIndex != i)
                Add(issues, AlmanacSource, path + ".typeIndex", "almanac.zombie.typeIndex.order",
                    $"{owner}: typeIndex {entry.TypeIndex} != almanac position {i}.");

            if (!zombieByType.TryGetValue(entry.TypeIndex, out var zombie))
            {
                Add(issues, AlmanacSource, path + ".id", "almanac.zombie.unmapped",
                    $"{owner}: no zombies.json entry has typeIndex {entry.TypeIndex}.");
            }
            else
            {
                if (!string.Equals(entry.Id, zombie.Id, StringComparison.Ordinal))
                    Add(issues, AlmanacSource, path + ".id", "almanac.zombie.id.mismatch",
                        $"{owner} != zombies.json typeIndex {entry.TypeIndex} id '{zombie.Id}'.");
                if (entry.StartingLevel != zombie.StartingLevel)
                    Add(issues, AlmanacSource, path + ".startingLevel", "almanac.zombie.startingLevel.mismatch",
                        $"{owner} startingLevel {entry.StartingLevel} != zombies.json {zombie.Id} startingLevel {zombie.StartingLevel}.");
            }

            if (!actorByZombieIndex.TryGetValue(entry.TypeIndex, out var actor))
                Add(issues, AlmanacSource, path + ".id", "almanac.zombie.actor.missing",
                    $"{owner}: no actors.json zombie has legacyIndex {entry.TypeIndex}.");
            else if (actor.Kind != ActorKind.Zombie || actor.LegacyIndex != entry.TypeIndex ||
                     !string.Equals(actor.LegacyId, entry.Id, StringComparison.Ordinal))
                Add(issues, AlmanacSource, path + ".id", "almanac.zombie.actor.mismatch",
                    $"{owner}: actors.json zombie at legacyIndex {entry.TypeIndex} is '{actor.Id}' legacyId '{actor.LegacyId}'.");
        }

        // Cross-root almanac pointers: starter seed / index plant / index zombie type.
        if (!plantByIdContains(plants, almanac.StarterSeedId))
            Add(issues, AlmanacSource, "$.starterSeedId", "almanac.starterSeed.unmapped",
                $"almanac starterSeedId '{almanac.StarterSeedId}' is not a plants.json id.");
        if (!plantByIdContains(plants, almanac.IndexPlantId))
            Add(issues, AlmanacSource, "$.indexPlantId", "almanac.indexPlant.unmapped",
                $"almanac indexPlantId '{almanac.IndexPlantId}' is not a plants.json id.");
        if (almanac.IndexZombieType < 0 || almanac.IndexZombieType >= zombies.Count)
            Add(issues, AlmanacSource, "$.indexZombieType", "almanac.indexZombie.range",
                $"almanac indexZombieType {almanac.IndexZombieType} is outside 0..{zombies.Count - 1}.");
    }

    private static bool plantByIdContains(IReadOnlyList<PlantDef> plants, string id) =>
        plants.Any(plant => string.Equals(plant.Id, id, StringComparison.Ordinal));

    // --------------------------------------------------------------------- cards

    private static void ValidateCardMappings(
        IReadOnlyList<PlantDef> plants,
        Dictionary<int, PlantDef> plantBySeed,
        Dictionary<int, ActorDefinition> actorByPlantIndex,
        CardCatalog? cards,
        List<ValidationIssue> issues)
    {
        if (cards is null)
            return;

        var cardBySeed = new Dictionary<int, CardIdentity>();
        var actorBackedCount = 0;
        foreach (var card in cards.All)
        {
            if (card is null || !card.IsPlant)
                continue;
            actorBackedCount++;
            var path = $"$.cards[{card.Id}]";
            if (card.SeedIndex < 0 || !plantBySeed.TryGetValue(card.SeedIndex, out var plant))
            {
                Add(issues, CardsSource, path + ".seedIndex", "card.plant.unmapped",
                    $"plant card '{card.Id}' seedIndex {card.SeedIndex} has no plants.json entry.");
                continue;
            }

            if (!string.Equals(card.Id, plant.Id, StringComparison.Ordinal))
                Add(issues, CardsSource, path + ".id", "card.plant.id.mismatch",
                    $"card '{card.Id}' seedIndex {card.SeedIndex} expects plant id '{plant.Id}'.");
            if (!string.Equals(card.ActorId, plant.ActorId, StringComparison.Ordinal))
                Add(issues, CardsSource, path + ".actorId", "card.plant.actorId.mismatch",
                    $"plant card '{card.Id}' actorId '{card.ActorId}' != plants.json actorId '{plant.ActorId}'.");
            if (!cardBySeed.TryAdd(card.SeedIndex, card))
                Add(issues, CardsSource, path + ".seedIndex", "card.plant.seedIndex.duplicate",
                    $"more than one card claims seedIndex {card.SeedIndex}.");
            if (card.Cost != plant.Cost)
                Add(issues, CardsSource, path + ".cost", "card.plant.cost.mismatch",
                    $"plant card '{card.Id}' cost {card.Cost} != plants.json {plant.Cost}.");
            if (card.RechargeTicks != Math.Max(0, plant.RechargeTicks))
                Add(issues, CardsSource, path + ".rechargeTicks", "card.plant.recharge.mismatch",
                    $"plant card '{card.Id}' rechargeTicks {card.RechargeTicks} != plants.json {Math.Max(0, plant.RechargeTicks)}.");
            if (card.PacketBackgroundCel != plant.PacketBackgroundCel)
                Add(issues, CardsSource, path + ".packetBackgroundCel", "card.plant.packetBackgroundCel.mismatch",
                    $"plant card '{card.Id}' packetBackgroundCel {card.PacketBackgroundCel} != plants.json {plant.PacketBackgroundCel}.");
            if (!card.IsActorBacked)
                Add(issues, CardsSource, path, "card.plant.actorBacked",
                    $"plant card '{card.Id}' is not Actor-backed (artKind={card.ArtKind}, actorId='{card.ActorId}', seedIndex={card.SeedIndex}).");
            if (!actorByPlantIndex.TryGetValue(card.SeedIndex, out var actor))
                Add(issues, CardsSource, path + ".actorId", "card.plant.actor.missing",
                    $"plant card '{card.Id}' seedIndex {card.SeedIndex} has no actors.json plant.");
            else if (!string.Equals(actor.Id, card.ActorId, StringComparison.Ordinal))
                Add(issues, CardsSource, path + ".actorId", "card.plant.actor.mismatch",
                    $"plant card '{card.Id}' actorId '{card.ActorId}' != actor at legacyIndex {card.SeedIndex} ('{actor.Id}').");
        }

        foreach (var plant in plants)
        {
            if (!cardBySeed.ContainsKey(plant.SeedIndex))
                Add(issues, CardsSource, $"$.cards[{plant.Id}]", "card.plant.missing",
                    $"plants.json plant '{plant.Id}' (seedIndex {plant.SeedIndex}) has no plant card identity.");
        }

        if (actorBackedCount != plants.Count)
            Add(issues, CardsSource, "$.cards", "count.cards.plantCards",
                $"CardCatalog has {actorBackedCount} IsPlant card identities for {plants.Count} plants.json plants.");
    }

    // ------------------------------------------------------- routed-level dataOnly gate

    private static void ValidateRoutedLevels(
        GameData data,
        ActorCatalog actors,
        CardCatalog? cards,
        List<ValidationIssue> issues)
    {
        var plantActorByIndex = new Dictionary<int, ActorDefinition>();
        foreach (var actor in actors.Plants)
            plantActorByIndex.TryAdd(actor.LegacyIndex, actor);
        var zombieActorByIndex = new Dictionary<int, ActorDefinition>();
        foreach (var actor in actors.Zombies)
            zombieActorByIndex.TryAdd(actor.LegacyIndex, actor);
        var plantById = new Dictionary<string, PlantDef>(StringComparer.Ordinal);
        foreach (var plant in data.Plants)
            plantById.TryAdd(plant.Id, plant);

        foreach (var level in data.Levels)
        {
            var definition = level.Definition;
            if (definition is null || !LevelSceneRoute.IsImplemented(definition, data))
                continue;

            LevelPlan plan;
            try
            {
                plan = LevelInterpreter.Interpret(definition, data);
            }
            catch (Exception exception)
            {
                Add(issues, $"levels/{level.Id}.json", "$", "route.interpret",
                    $"routed level '{level.Id}' cannot be interpreted: {exception.Message}");
                continue;
            }

            var source = $"levels/{level.Id}.json";
            void RequirePlant(int seedIndex, string path, string reference)
            {
                if (!plantActorByIndex.TryGetValue(seedIndex, out var actor))
                {
                    Add(issues, source, path, "route.plant.unknown",
                        $"routed level '{level.Id}' references '{reference}' (seedIndex {seedIndex}) with no actors.json plant definition.");
                    return;
                }

                if (actor.Status != ActorImplementationStatus.Implemented)
                    Add(issues, source, path, "route.plant.dataOnly",
                        $"routed level '{level.Id}' routes {actor.Id} ({actor.LegacyId}, seedIndex {seedIndex}) which is {actor.Status}; runtime card/seed routes may only use Implemented actors.");
            }

            void RequireSeedCard(string cardId, string path)
            {
                if (plantById.TryGetValue(cardId, out var plant))
                {
                    RequirePlant(plant.SeedIndex, path, cardId);
                    return;
                }

                if (cards is not null && cards.TryGet(cardId, out var identity) && identity.IsPlant)
                    RequirePlant(identity.SeedIndex, path, cardId);
                // Non-actor cards (EXPLODE_O_NUT on the 1-5 Wall-nut Bowling conveyor) have no actor.
            }

            void RequireZombie(int typeIndex, string path, string reference)
            {
                if (typeIndex < 0)
                    return;
                if (!zombieActorByIndex.TryGetValue(typeIndex, out var actor))
                {
                    Add(issues, source, path, "route.zombie.unknown",
                        $"routed level '{level.Id}' references {reference} typeIndex {typeIndex} with no actors.json zombie definition.");
                    return;
                }

                if (actor.Status != ActorImplementationStatus.Implemented)
                    Add(issues, source, path, "route.zombie.dataOnly",
                        $"routed level '{level.Id}' routes {actor.Id} ({actor.LegacyId}, typeIndex {typeIndex}) which is {actor.Status}; runtime wave routes may only use Implemented actors.");
            }

            foreach (var card in plan.Cards)
                RequirePlant(card.SeedIndex, $"$.seedBank.seeds[{card.Slot}]", card.SeedId);
            for (var i = 0; i < plan.ChooserPoolSeedIndices.Count; i++)
            {
                var seedIndex = plan.ChooserPoolSeedIndices[i];
                RequirePlant(seedIndex, $"$.seedBank.chooser.pool[{i}]", $"seedIndex {seedIndex}");
            }

            if (definition.Conveyor is { Enabled: true } conveyor)
            {
                for (var i = 0; i < conveyor.InitialCards.Count; i++)
                    RequireSeedCard(conveyor.InitialCards[i], $"$.conveyor.initialCards[{i}]");
                for (var i = 0; i < conveyor.Pool.Count; i++)
                    RequireSeedCard(conveyor.Pool[i].CardId, $"$.conveyor.pool[{i}].cardId");
            }

            var waves = plan.Waves;
            for (var waveIndex = 0; waveIndex < waves.ScriptWaves.Count; waveIndex++)
            {
                var wave = waves.ScriptWaves[waveIndex];
                for (var z = 0; z < wave.ZombieTypeIndices.Count; z++)
                    RequireZombie(wave.ZombieTypeIndices[z], $"$.waves.script[{waveIndex}].zombies[{z}]", "script zombie");
            }

            if (waves.Points is { } points)
            {
                for (var i = 0; i < points.AllowedZombieTypeIndices.Count; i++)
                    RequireZombie(points.AllowedZombieTypeIndices[i], $"$.allowedZombies[{i}]", $"allowed zombie typeIndex {points.AllowedZombieTypeIndices[i]}");
                RequireZombie(points.FlagPlainZombieTypeIndex, "$.waves.points.flagPlainZombie", "flagPlainZombie");
                RequireZombie(points.FlagZombieTypeIndex, "$.waves.points.flagZombie", "flagZombie");
                RequireZombie(points.IntroducedZombieTypeIndex, "$.waves.points.introduction.zombie", "introduction.zombie");
                foreach (var budget in points.Budgets)
                {
                    var prefix = $"$.waves.points.budgets[{budget.Index}]";
                    RequireZombie(budget.IntroZombieTypeIndex, prefix + ".introZombie", "introZombie");
                    for (var i = 0; i < budget.ForcedZombieTypeIndices.Count; i++)
                        RequireZombie(budget.ForcedZombieTypeIndices[i], $"{prefix}.forcedZombies[{i}]", "forced zombie");
                    for (var i = 0; i < budget.MissingZombieTypeIndices.Count; i++)
                        RequireZombie(budget.MissingZombieTypeIndices[i], $"{prefix}.missingZombies[{i}]", "missing zombie");
                }
            }

            if (plan.WhackAZombie is { } whack)
            {
                for (var i = 0; i < whack.AllowedZombieTypeIndices.Count; i++)
                    RequireZombie(whack.AllowedZombieTypeIndices[i], $"$.whackAZombie.allowedZombies[{i}]", "whack zombie typeIndex");
            }

            for (var i = 0; i < plan.GraveRisingZombies.Count; i++)
                RequireZombie(plan.GraveRisingZombies[i].TypeIndex, $"$.graves.risingZombies[{i}]", "grave rising zombie typeIndex");
        }
    }
}
