using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using PVZGodotZP.Actors;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r100 validation gate: pure-Core cross-catalog invariants plus deliberate mutations showing
/// that every new check actually fails (and is locatable) when data drifts.
/// </summary>
public class DataCrossValidatorTests
{
    private const string ActorsResource = "PVZGodotZP.Data.actors.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private sealed record Baseline(GameData Data, ActorCatalog Actors, AlmanacCatalog Almanac, CardCatalog Cards);

    private static Baseline LoadBaseline()
    {
        var data = GameDataLoader.LoadEmbedded();
        var actors = ActorCatalog.LoadEmbedded();
        var almanac = AlmanacCatalog.LoadEmbedded();
        var cards = CardCatalog.LoadEmbedded(data);
        return new Baseline(data, actors, almanac, cards);
    }

    private static JsonObject ReadEmbeddedObject(string resourceName)
    {
        var assembly = typeof(ActorCatalog).Assembly;
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"embedded resource '{resourceName}' is missing");
        using var reader = new StreamReader(stream);
        return JsonNode.Parse(reader.ReadToEnd())!.AsObject();
    }

    private static JsonObject ActorNode(JsonObject root, string array, string actorId) =>
        root[array]!.AsArray().Single(node => (string?)node!["actorId"] == actorId)!.AsObject();

    private static JsonObject ComponentNode(JsonObject actor, string type) =>
        actor["components"]!.AsArray().Single(node => (string?)node!["type"] == type)!.AsObject();

    private static ActorCatalog LoadActorsWith(Action<JsonObject> mutate)
    {
        var root = ReadEmbeddedObject(ActorsResource);
        mutate(root);
        return ActorCatalog.FromJson(root.ToJsonString(), "<r100 mutation>");
    }

    private static T Clone<T>(T value) =>
        JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value, JsonOptions), JsonOptions)!;

    private static void AssertIssue(IReadOnlyList<ValidationIssue> issues, string source, string path, string code)
    {
        Assert.True(
            issues.Any(issue => issue.Source == source && issue.Path == path && issue.Code == code),
            $"missing issue {code} at {source}#{path}; got:\n" + string.Join("\n", issues.Select(issue => issue.ToString())));
    }

    // ------------------------------------------------------------------ baseline green

    [Fact]
    public void Baseline_AllCatalogs_CrossValidateCleanly_AndPinCrossCounts()
    {
        var baseline = LoadBaseline();

        // Pinned cross counts requested by the r100 audit: plants / zombies / cards = 49/33/50.
        Assert.Equal(DataCrossValidator.BaselinePlantCount, baseline.Data.Plants.Count);
        Assert.Equal(DataCrossValidator.BaselineZombieCount, baseline.Data.Zombies.Count);
        Assert.Equal(DataCrossValidator.BaselineCardCount, baseline.Cards.Count);
        Assert.Equal(49, baseline.Data.Plants.Count);
        Assert.Equal(33, baseline.Data.Zombies.Count);
        Assert.Equal(50, baseline.Cards.Count);
        Assert.Equal(49, baseline.Actors.Plants.Count);
        Assert.Equal(33, baseline.Actors.Zombies.Count);
        Assert.Equal(82, baseline.Actors.Plants.Count + baseline.Actors.Zombies.Count);
        Assert.Equal(49, baseline.Almanac.Plants.Count);
        Assert.Equal(26, baseline.Almanac.Zombies.Count);
        Assert.Equal(49, baseline.Cards.All.Count(card => card.IsPlant));
        Assert.Equal(1, baseline.Cards.All.Count(card => !card.IsPlant));

        var issues = DataCrossValidator.Validate(baseline.Data, baseline.Actors, baseline.Almanac, baseline.Cards);
        Assert.True(issues.Count == 0, string.Join("\n", issues.Select(issue => issue.ToString())));

        // DataOnly content intentionally exists in pending levels, almanac, card art and store.
        // The baseline being green proves those static/meta references are not rejected; the
        // routed-level gate below is therefore the currently true form of the dataOnly invariant.
        var dataOnlyPlants = baseline.Actors.Plants.Where(a => a.Status == ActorImplementationStatus.DataOnly)
            .Select(a => a.LegacyId).ToHashSet(StringComparer.Ordinal);
        var dataOnlyZombies = baseline.Actors.Zombies.Where(a => a.Status == ActorImplementationStatus.DataOnly)
            .Select(a => a.LegacyId).ToHashSet(StringComparer.Ordinal);
        Assert.Equal(50, baseline.Data.Levels.Count(level => LevelSceneRoute.IsImplemented(level.Definition, baseline.Data))); // W5 M10: final boss routed
        // W5 M9: 5-9 opened with MELON_PULT implemented; only metadata-only 5-10 remains and its chooser pool has no dataOnly plant.
        Assert.DoesNotContain(baseline.Data.Levels.Where(level => !LevelSceneRoute.IsImplemented(level.Definition, baseline.Data)),
            level => level.Definition.SeedBank.Chooser is { } chooser && chooser.Pool.Any(dataOnlyPlants.Contains));
        // R149 P3b: all 49 plants are implemented; no naturally dataOnly plant remains.
        Assert.Empty(dataOnlyPlants);
        Assert.All(baseline.Actors.Plants, p => Assert.Equal(ActorImplementationStatus.Implemented, p.Status));
        // W5 M8: all allowed zombies of the remaining legacy levels are implemented; dataOnly BOSS stays in catalog.
        Assert.DoesNotContain(baseline.Data.Levels.Where(level => !LevelSceneRoute.IsImplemented(level.Definition, baseline.Data)),
            level => level.Definition.AllowedZombies.Any(dataOnlyZombies.Contains));
        Assert.Contains(baseline.Actors.Zombies, z => z.LegacyId == "ZOMBIE_PEA_HEAD" && dataOnlyZombies.Contains(z.LegacyId));
        Assert.All(baseline.Almanac.Plants, plant => Assert.Contains(baseline.Actors.Plants, actor => actor.LegacyId == plant.Id && actor.Status == ActorImplementationStatus.Implemented));
        Assert.Contains(baseline.Almanac.Zombies, zombie => dataOnlyZombies.Contains(zombie.Id));
    }

    [Fact]
    public void Rules_CoverAllKnownComponentTypes_AndEveryShippedParameterKey()
    {
        var known = new HashSet<string>(ActorCatalog.KnownComponentTypes, StringComparer.OrdinalIgnoreCase);
        Assert.Equal(53, known.Count); // R149 P3b: + imitater
        Assert.Equal(known.OrderBy(x => x, StringComparer.OrdinalIgnoreCase),
            ComponentParameterRules.KnownComponentTypes.OrderBy(x => x, StringComparer.OrdinalIgnoreCase));

        var actors = ActorCatalog.LoadEmbedded();
        var usedTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var actor in actors.All)
        {
            foreach (var component in actor.Components)
            {
                Assert.True(ComponentParameterRules.IsKnownComponentType(component.Type),
                    $"{actor.Id}: undeclared component type '{component.Type}'");
                usedTypes.Add(component.Type);
                foreach (var pair in component.Parameters)
                {
                    Assert.True(ComponentParameterRules.TryGetSpec(component.Type, pair.Key, out var spec),
                        $"{actor.Id}.{component.Type}: parameter '{pair.Key}' is missing from ComponentParameterRules");
                    Assert.True(ComponentParameterRules.MatchesKind(pair.Value, spec.Kind),
                        $"{actor.Id}.{component.Type}.{pair.Key}: shipped value {pair.Value.ValueKind} does not match declared kind {spec.Kind}");
                }
            }
        }

        Assert.True(known.SetEquals(usedTypes), "every known component type is exercised by shipped data");
    }

    // ------------------------------------------------------------------- rule mutations

    [Fact]
    public void ComponentParameterRules_Mutation_UnknownKey_IsRejectedForEveryComponentType()
    {
        Assert.Equal(53, ComponentParameterRules.KnownComponentTypes.Count()); // R149 P3b: + imitater
        foreach (var type in ComponentParameterRules.KnownComponentTypes)
        {
            using var document = JsonDocument.Parse("1");
            var definition = new ComponentDefinition
            {
                Type = type,
                Parameters = new Dictionary<string, JsonElement>(StringComparer.Ordinal)
                {
                    ["__r100_unknownParameter"] = document.RootElement.Clone(),
                },
            };

            var errors = ComponentParameterRules.Validate(definition).ToList();
            Assert.True(errors.Any(error => error.Contains("__r100_unknownParameter", StringComparison.Ordinal) &&
                                              error.Contains("unknown parameter", StringComparison.Ordinal)),
                $"component '{type}' accepted an unknown parameter: [{string.Join("; ", errors)}]");
        }
    }

    [Fact]
    public void ComponentParameterRules_Mutation_WrongCaseKey_AndWrongShape_AreRejected()
    {
        var definition = new ComponentDefinition
        {
            Type = "shooter",
            Parameters = new Dictionary<string, JsonElement>(StringComparer.Ordinal)
            {
                // Runtime reads GetInt("launchRate") with an ordinary dictionary lookup: casing matters.
                ["LaunchRate"] = JsonSerializer.SerializeToElement(150),
                ["holdShotAfterRelease"] = JsonSerializer.SerializeToElement("yes"),
            },
        };

        var errors = ComponentParameterRules.Validate(definition).ToList();
        Assert.Contains(errors, error => error.Contains("unknown parameter 'LaunchRate'", StringComparison.Ordinal));
        Assert.Contains(errors, error => error.Contains("holdShotAfterRelease", StringComparison.Ordinal) &&
                                         error.Contains("must be a JSON boolean", StringComparison.Ordinal));
    }

    private static ActorDataException MutateActorsAndExpectFailure(Action<JsonObject> mutate)
    {
        var root = ReadEmbeddedObject(ActorsResource);
        mutate(root);
        return Assert.Throws<ActorDataException>(() => ActorCatalog.FromJson(root.ToJsonString(), "<r100 mutation>"));
    }

    [Fact]
    public void ActorCatalog_Mutation_UnknownParameterKey_Fails()
    {
        var exception = MutateActorsAndExpectFailure(root =>
            ComponentNode(ActorNode(root, "plants", "P_01"), "shooter")["params"]!["launchRateTypo"] = 150);

        Assert.Contains(exception.Errors, error => error.Contains("P_01", StringComparison.Ordinal) &&
                                                  error.Contains("launchRateTypo", StringComparison.Ordinal) &&
                                                  error.Contains("unknown parameter", StringComparison.Ordinal));
        Assert.Contains("r100 mutation", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ActorCatalog_Mutation_UnknownComponentType_Fails()
    {
        var exception = MutateActorsAndExpectFailure(root =>
            ComponentNode(ActorNode(root, "plants", "P_01"), "shooter")["type"] = "shootr");

        Assert.Contains(exception.Errors, error => error.Contains("P_01", StringComparison.Ordinal) &&
                                                  error.Contains("shootr", StringComparison.Ordinal) &&
                                                  error.Contains("unknown component", StringComparison.Ordinal));
    }

    [Fact]
    public void ActorCatalog_Mutation_WrongParameterShape_Fails()
    {
        var exception = MutateActorsAndExpectFailure(root =>
            ComponentNode(ActorNode(root, "plants", "P_01"), "shooter")["params"]!["launchRate"] = "fast");

        Assert.Contains(exception.Errors, error => error.Contains("P_01", StringComparison.Ordinal) &&
                                                  error.Contains("launchRate", StringComparison.Ordinal) &&
                                                  error.Contains("must be a JSON integer", StringComparison.Ordinal));
    }

    [Fact]
    public void ActorCatalog_Mutation_DuplicateAndOutOfRangeLegacyIndex_Fail()
    {
        var duplicate = MutateActorsAndExpectFailure(root =>
            ActorNode(root, "plants", "P_01")["legacyIndex"] = 1);
        Assert.Contains(duplicate.Errors, error => error.Contains("duplicate legacy plant index 1", StringComparison.Ordinal));

        var outOfRange = MutateActorsAndExpectFailure(root =>
            ActorNode(root, "plants", "P_01")["legacyIndex"] = 99);
        Assert.Contains(outOfRange.Errors, error => error.Contains("legacyIndex 99 is outside 0..48", StringComparison.Ordinal));
    }

    [Fact]
    public void ActorCatalog_Mutation_DuplicateLegacyId_Fails()
    {
        var exception = MutateActorsAndExpectFailure(root =>
            ActorNode(root, "plants", "P_02")["legacyId"] = "PEASHOOTER");
        Assert.Contains(exception.Errors, error => error.Contains("duplicate legacyId 'PEASHOOTER'", StringComparison.Ordinal));
    }

    // ------------------------------------------------------------- cross-table mutations

    [Fact]
    public void DataCrossValidator_Mutation_PlantActorIdMismatch_IsLocated()
    {
        var baseline = LoadBaseline();
        baseline.Data.Plants[0].ActorId = "P_49";

        var issues = DataCrossValidator.Validate(baseline.Data, baseline.Actors, baseline.Almanac, baseline.Cards);
        AssertIssue(issues, "plants.json", "$.plants[0].actorId", "plant.actorId.mismatch");
        var issue = issues.Single(item => item.Source == "plants.json" && item.Code == "plant.actorId.mismatch");
        Assert.StartsWith("plants.json#$.plants[0].actorId: [plant.actorId.mismatch] ", issue.ToString(), StringComparison.Ordinal);
        Assert.Contains("P_49", issue.Message, StringComparison.Ordinal);
        Assert.Contains("P_01", issue.Message, StringComparison.Ordinal);
        // CardCatalog was built before the mutation: its actorId link is also cross-checked.
        Assert.Contains(issues, item => item.Source == "cards.json" && item.Code == "card.plant.actorId.mismatch");
    }

    [Fact]
    public void DataCrossValidator_Mutation_PlantHealthAndDamageDrift_IsLocated()
    {
        var baseline = LoadBaseline();
        baseline.Data.Plants[0].Health = 301;

        var issues = DataCrossValidator.Validate(baseline.Data, baseline.Actors, baseline.Almanac, baseline.Cards);
        AssertIssue(issues, "plants.json", "$.plants[0].health", "plant.health.mismatch");
        Assert.Contains(issues, item => item.Code == "plant.health.mismatch" &&
            item.Message.Contains("301", StringComparison.Ordinal) && item.Message.Contains("300", StringComparison.Ordinal));

        // CHERRY_BOMB is one of the three reviewed damage exceptions; the exception is exact,
        // so any other plants.json damage value (here 1 instead of 0) must fail.
        baseline.Data.Plants[2].Damage = 1;
        var damageIssues = DataCrossValidator.Validate(baseline.Data, baseline.Actors, baseline.Almanac, baseline.Cards);
        AssertIssue(damageIssues, "plants.json", "$.plants[2].damage", "plant.damage.mismatch");
    }

    [Fact]
    public void DataCrossValidator_Mutation_PlantProjectileExceptionIsExact()
    {
        var baseline = LoadBaseline();
        // Neither the baseline FUME->NONE nor any other value is accepted once plants.json drifts.
        baseline.Data.Plants[10].Projectile = "PEA";
        var issues = DataCrossValidator.Validate(baseline.Data, baseline.Actors, baseline.Almanac, baseline.Cards);
        AssertIssue(issues, "plants.json", "$.plants[10].projectile", "plant.projectile.mismatch");
    }

    [Fact]
    public void DataCrossValidator_Mutation_ZombieHealthAndArmorDrift_IsLocated()
    {
        var baseline = LoadBaseline();
        baseline.Data.Zombies[0].BodyHealth = 271;
        var coneIndex = Enumerable.Range(0, baseline.Data.Zombies.Count)
            .Single(index => baseline.Data.Zombies[index].Id == "CONEHEAD_ZOMBIE");
        baseline.Data.Zombies[coneIndex].HelmetHealth -= 1;

        var issues = DataCrossValidator.Validate(baseline.Data, baseline.Actors, baseline.Almanac, baseline.Cards);
        AssertIssue(issues, "zombies.json", "$.zombies[0].bodyHealth", "zombie.bodyHealth.mismatch");
        AssertIssue(issues, "zombies.json", $"$.zombies[{coneIndex}].helmetHealth", "zombie.helmetHealth.mismatch");
    }

    [Fact]
    public void DataCrossValidator_Mutation_AlmanacPlantsMismatch_FailsWithLocation()
    {
        var idBaseline = LoadBaseline();
        idBaseline.Almanac.Plants[0].Id = "NOT_A_PLANT";
        var idIssues = DataCrossValidator.Validate(idBaseline.Data, idBaseline.Actors, idBaseline.Almanac, idBaseline.Cards);
        AssertIssue(idIssues, "almanac.json", "$.plants[0].id", "almanac.plant.id.mismatch");
        AssertIssue(idIssues, "almanac.json", "$.plants[0].id", "almanac.plant.actor.mismatch");
        AssertIssue(idIssues, "almanac.json", "$.plants[0].id", "almanac.plant.card.missing");

        var costBaseline = LoadBaseline();
        costBaseline.Almanac.Plants[0].Cost = 999;
        var costIssues = DataCrossValidator.Validate(costBaseline.Data, costBaseline.Actors, costBaseline.Almanac, costBaseline.Cards);
        AssertIssue(costIssues, "almanac.json", "$.plants[0].cost", "almanac.plant.cost.mismatch");
    }

    [Fact]
    public void DataCrossValidator_Mutation_AlmanacZombieMismatch_FailsWithLocation()
    {
        var baseline = LoadBaseline();
        baseline.Almanac.Zombies[1].Id = "NOT_A_ZOMBIE";

        var issues = DataCrossValidator.Validate(baseline.Data, baseline.Actors, baseline.Almanac, baseline.Cards);
        AssertIssue(issues, "almanac.json", "$.zombies[1].id", "almanac.zombie.id.mismatch");
        AssertIssue(issues, "almanac.json", "$.zombies[1].id", "almanac.zombie.actor.mismatch");
    }

    [Fact]
    public void DataCrossValidator_Mutation_ImplementedActorMissingFromLegacyTable_Fails()
    {
        var baseline = LoadBaseline();
        var actors = LoadActorsWith(root => ActorNode(root, "plants", "P_01")["legacyId"] = "MISSING_LEGACY");

        var issues = DataCrossValidator.Validate(baseline.Data, actors, baseline.Almanac, baseline.Cards);
        Assert.Contains(issues, issue => issue.Code == "actor.implemented.unmapped" &&
            issue.Source == "actors.json" && issue.Message.Contains("MISSING_LEGACY", StringComparison.Ordinal));
        AssertIssue(issues, "plants.json", "$.plants[0].id", "plant.legacyId.mismatch");
    }

    [Fact]
    public void DataCrossValidator_Mutation_ImplementedActorMissingRequiredComponent_Fails()
    {
        var baseline = LoadBaseline();
        // WALL_NUT is an implemented plant; an empty component list passes ActorCatalog's own checks.
        var actors = LoadActorsWith(root => ActorNode(root, "plants", "P_04")["components"] = new JsonArray());

        var issues = DataCrossValidator.Validate(baseline.Data, actors, baseline.Almanac, baseline.Cards);
        Assert.Contains(issues, issue => issue.Code == "actor.implemented.healthComponent" &&
            issue.Source == "actors.json" && issue.Message.Contains("P_04", StringComparison.Ordinal));
    }

    [Fact]
    public void DataCrossValidator_Mutation_SwappedActorLegacyIndices_FailsThroughCrossMapping()
    {
        var baseline = LoadBaseline();
        // Both values stay dense/unique, so only a cross-table check can notice that Z_01 now
        // maps to the FLAG_ZOMBIE row (legacyIndex 1) and Z_04 to the ZOMBIE row (legacyIndex 0).
        var actors = LoadActorsWith(root =>
        {
            ActorNode(root, "zombies", "Z_01")["legacyIndex"] = 1;
            ActorNode(root, "zombies", "Z_04")["legacyIndex"] = 0;
        });

        var issues = DataCrossValidator.Validate(baseline.Data, actors, baseline.Almanac, baseline.Cards);
        AssertIssue(issues, "zombies.json", "$.zombies[0].actorId", "zombie.actorId.mismatch");
        AssertIssue(issues, "actors.json", "$.zombies[0].legacyId", "actor.implemented.indexMismatch");
    }

    [Fact]
    public void DataCrossValidator_Mutation_DuplicateAndOutOfRangeLegacyIndices_Fail()
    {
        var baseline = LoadBaseline();

        var duplicatePlant = Clone(baseline.Data.Plants[1]);
        duplicatePlant.SeedIndex = 0;
        duplicatePlant.Id = "SUNFLOWER_DUPLICATE";
        var mutatedPlants = baseline.Data.Plants.Select(plant => ReferenceEquals(plant, baseline.Data.Plants[1]) ? duplicatePlant : plant).ToList();
        var plantDuplicateIssues = DataCrossValidator.ValidateTables(mutatedPlants, baseline.Data.Zombies, baseline.Actors, requireBaselineCounts: false);
        AssertIssue(plantDuplicateIssues, "plants.json", "$.plants[1].seedIndex", "plant.seedIndex.duplicate");

        var outOfRangePlant = Clone(baseline.Data.Plants[0]);
        outOfRangePlant.SeedIndex = 49;
        var rangePlants = baseline.Data.Plants.Select(plant => ReferenceEquals(plant, baseline.Data.Plants[0]) ? outOfRangePlant : plant).ToList();
        var plantRangeIssues = DataCrossValidator.ValidateTables(rangePlants, baseline.Data.Zombies, baseline.Actors, requireBaselineCounts: false);
        AssertIssue(plantRangeIssues, "plants.json", "$.plants[0].seedIndex", "plant.seedIndex.range");

        var duplicateZombie = Clone(baseline.Data.Zombies[1]);
        duplicateZombie.TypeIndex = 0;
        duplicateZombie.Id = "ZOMBIE_DUPLICATE";
        var mutatedZombies = baseline.Data.Zombies.Select(zombie => ReferenceEquals(zombie, baseline.Data.Zombies[1]) ? duplicateZombie : zombie).ToList();
        var zombieDuplicateIssues = DataCrossValidator.ValidateTables(baseline.Data.Plants, mutatedZombies, baseline.Actors, requireBaselineCounts: false);
        AssertIssue(zombieDuplicateIssues, "zombies.json", "$.zombies[1].typeIndex", "zombie.typeIndex.duplicate");

        var outOfRangeZombie = Clone(baseline.Data.Zombies[0]);
        outOfRangeZombie.TypeIndex = 33;
        var rangeZombies = baseline.Data.Zombies.Select(zombie => ReferenceEquals(zombie, baseline.Data.Zombies[0]) ? outOfRangeZombie : zombie).ToList();
        var zombieRangeIssues = DataCrossValidator.ValidateTables(baseline.Data.Plants, rangeZombies, baseline.Actors, requireBaselineCounts: false);
        AssertIssue(zombieRangeIssues, "zombies.json", "$.zombies[0].typeIndex", "zombie.typeIndex.range");
    }

    [Fact]
    public void DataCrossValidator_Mutation_CrossCountMismatch_Fails()
    {
        var baseline = LoadBaseline();
        var shortCards = CardCatalog.Create(baseline.Cards.All.Where(card => card.Id != "PEASHOOTER"));

        var issues = DataCrossValidator.Validate(baseline.Data, baseline.Actors, baseline.Almanac, shortCards);
        AssertIssue(issues, "catalog-counts", "$.cards", "count.baseline.cards");
        Assert.Contains(issues, issue => issue.Code == "count.baseline.cards" &&
            issue.Message.Contains("49", StringComparison.Ordinal) && issue.Message.Contains("50", StringComparison.Ordinal));
        AssertIssue(issues, "cards.json", "$.cards[PEASHOOTER]", "card.plant.missing");
    }

    [Fact]
    public void DataCrossValidator_Mutation_DancerSummoningDataOnlyActor_Fails()
    {
        var baseline = LoadBaseline();
        // Z_09 DANCING_ZOMBIE summons Z_10 BACKUP_DANCER at runtime; Z_11 DUCKY_TUBE_ZOMBIE is dataOnly.
        var actors = LoadActorsWith(root => ActorNode(root, "zombies", "Z_09")["dancer"]!["summonActorId"] = "Z_11");

        var issues = DataCrossValidator.Validate(baseline.Data, actors, baseline.Almanac, baseline.Cards);
        Assert.Contains(issues, issue => issue.Code == "actor.dancer.summon.dataOnly" &&
            issue.Source == "actors.json" && issue.Message.Contains("Z_09", StringComparison.Ordinal) &&
            issue.Message.Contains("Z_11", StringComparison.Ordinal) &&
            issue.Message.Contains("DUCKY_TUBE_ZOMBIE", StringComparison.Ordinal));
    }

    // -------------------------------------------------------------- dataOnly routed gate

    [Fact]
    public void DataCrossValidator_Mutation_RoutedLevelWithDataOnlyPlant_Fails()
    {
        var baseline = LoadBaseline();
        var level = baseline.Data.GetLevel(1);
        // R149 P3b: all shipped plants are implemented; force the IMITATER actor to DataOnly
        // in the test-local catalog to keep exercising the routed-level dataOnly gate.
        baseline.Actors.Get("P_49").Status = ActorImplementationStatus.DataOnly;
        level.Definition.SeedBank.Seeds.Add("IMITATER");

        var issues = DataCrossValidator.Validate(baseline.Data, baseline.Actors, baseline.Almanac, baseline.Cards);
        Assert.Contains(issues, issue => issue.Code == "route.plant.dataOnly" &&
            issue.Source == "levels/1-1.json" && issue.Path == "$.seedBank.seeds[1]" &&
            issue.Message.Contains("IMITATER", StringComparison.Ordinal) &&
            issue.Message.Contains("P_49", StringComparison.Ordinal));
    }

    [Fact]
    public void DataCrossValidator_Mutation_RoutedLevelWithDataOnlyZombie_Fails()
    {
        var baseline = LoadBaseline();
        var level = baseline.Data.GetLevel(1);
        // W5 M8: Z_24 GARGANTUAR and Z_25 IMP are implemented; BOSS has pickWeight0 so use a weighted dataOnly hybrid head (Z_27).
        level.Definition.AllowedZombies.Add("ZOMBIE_PEA_HEAD");

        var issues = DataCrossValidator.Validate(baseline.Data, baseline.Actors, baseline.Almanac, baseline.Cards);
        Assert.Contains(issues, issue => issue.Code == "route.zombie.dataOnly" &&
            issue.Source == "levels/1-1.json" &&
            issue.Message.Contains("ZOMBIE_PEA_HEAD", StringComparison.Ordinal) &&
            issue.Message.Contains("Z_27", StringComparison.Ordinal));
    }
}
