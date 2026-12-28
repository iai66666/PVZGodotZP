using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace PVZGodotZP.Core.ZenGarden;

/// <summary>Original PlayerInfo.h PottedPlant::FacingDirection (RIGHT=0, LEFT=1).</summary>
public enum ZenFacing
{
    Right = 0,
    Left = 1,
}

/// <summary>Original GardenType values, including the wheelbarrow holding area.</summary>
public enum GardenKind
{
    Main = 0,
    Mushroom = 1,
    Wheelbarrow = 2,
    Aquarium = 3,
}

/// <summary>Original PottedPlantAge values.</summary>
public enum PottedPlantAge
{
    Sprout = 0,
    Small = 1,
    Medium = 2,
    Full = 3,
}

/// <summary>Original PottedPlantNeed values.</summary>
public enum PottedPlantNeed
{
    None = 0,
    Water = 1,
    Fertilizer = 2,
    BugSpray = 3,
    Phonograph = 4,
}

/// <summary>Original DrawVariation enum (ConstEnums.h:317-337), in numeric order.</summary>
public enum DrawVariation
{
    Normal = 0,
    Imitater = 1,
    MarigoldWhite = 2,
    MarigoldMagenta = 3,
    MarigoldOrange = 4,
    MarigoldPink = 5,
    MarigoldLightBlue = 6,
    MarigoldRed = 7,
    MarigoldBlue = 8,
    MarigoldViolet = 9,
    MarigoldLavender = 10,
    MarigoldYellow = 11,
    MarigoldLightGreen = 12,
    ZenGarden = 13,
    ZenGardenWater = 14,
    SproutNoFlower = 15,
    ImitaterLess = 16,
    Aquarium = 17,
}

/// <summary>TutorialState Zen subset (ConstEnums.h:1186-1191). Off is the non-tutorial value.</summary>
public enum ZenTutorialState
{
    Off = 0,
    PickUpWater = 22,
    WaterPlant = 23,
    KeepWatering = 24,
    VisitStore = 25,
    FertilizePlants = 26,
    Completed = 27,
}

/// <summary>
/// Persistent PottedPlant record. Field names deliberately follow the 1051 data model,
/// while Seed is this port's canonical uppercase plant id (e.g. PEASHOOTER, MARIGOLD).
/// X/Y are GRID coordinates, never screen pixels. Missing/malformed scalars are tolerated
/// by the per-profile JSON options; the validator repairs or removes invalid records.
/// </summary>
public sealed class ZenPottedPlant
{
    [JsonPropertyName("seed")] public string Seed { get; set; } = string.Empty;
    [JsonPropertyName("garden")][JsonConverter(typeof(ZenEnumJsonConverter<GardenKind>))] public GardenKind Garden { get; set; } = GardenKind.Main;
    [JsonPropertyName("x")][JsonConverter(typeof(ZenLenientInt32JsonConverter))] public int X { get; set; }
    [JsonPropertyName("y")][JsonConverter(typeof(ZenLenientInt32JsonConverter))] public int Y { get; set; }
    [JsonPropertyName("facingLeft")][JsonConverter(typeof(ZenLenientBoolJsonConverter))] public bool FacingLeft { get; set; }
    [JsonPropertyName("lastWatered")][JsonConverter(typeof(ZenLenientInt64JsonConverter))] public long LastWatered { get; set; }
    [JsonPropertyName("drawVariation")][JsonConverter(typeof(ZenEnumJsonConverter<DrawVariation>))] public DrawVariation DrawVariation { get; set; } = DrawVariation.Normal;
    [JsonPropertyName("age")][JsonConverter(typeof(ZenEnumJsonConverter<PottedPlantAge>))] public PottedPlantAge Age { get; set; } = PottedPlantAge.Sprout;
    [JsonPropertyName("timesFed")][JsonConverter(typeof(ZenLenientInt32JsonConverter))] public int TimesFed { get; set; }
    [JsonPropertyName("feedingsPerGrow")][JsonConverter(typeof(ZenLenientInt32JsonConverter))] public int FeedingsPerGrow { get; set; }
    [JsonPropertyName("need")][JsonConverter(typeof(ZenEnumJsonConverter<PottedPlantNeed>))] public PottedPlantNeed Need { get; set; } = PottedPlantNeed.None;
    [JsonPropertyName("lastNeedFulfilled")][JsonConverter(typeof(ZenLenientInt64JsonConverter))] public long LastNeedFulfilled { get; set; }
    [JsonPropertyName("lastFertilized")][JsonConverter(typeof(ZenLenientInt64JsonConverter))] public long LastFertilized { get; set; }
    [JsonPropertyName("lastChocolate")][JsonConverter(typeof(ZenLenientInt64JsonConverter))] public long LastChocolate { get; set; }

    public ZenPottedPlant Clone() => new()
    {
        Seed = Seed,
        Garden = Garden,
        X = X,
        Y = Y,
        FacingLeft = FacingLeft,
        LastWatered = LastWatered,
        DrawVariation = DrawVariation,
        Age = Age,
        TimesFed = TimesFed,
        FeedingsPerGrow = FeedingsPerGrow,
        Need = Need,
        LastNeedFulfilled = LastNeedFulfilled,
        LastFertilized = LastFertilized,
        LastChocolate = LastChocolate,
    };
}

/// <summary>
/// Per-profile Zen Garden tree. It is nullable on UserProfile: legacy JSON without the
/// tree stays null; a lazily allocated empty state is equivalent to an empty garden.
/// PendingLegacyPlants is compatibility-only overflow minted by legacy migration and is
/// persisted so a save/load cannot lose plants that did not yet fit in the 32 main slots.
/// </summary>
public sealed class ZenGardenState
{
    public const int CurrentSchema = 1;

    [JsonPropertyName("schema")][JsonConverter(typeof(ZenLenientInt32JsonConverter))] public int Schema { get; set; } = CurrentSchema;
    [JsonPropertyName("plants")] public List<ZenPottedPlant> Plants { get; set; } = new();
    [JsonPropertyName("hasSeenStinky")][JsonConverter(typeof(ZenLenientBoolJsonConverter))] public bool HasSeenStinky { get; set; }
    [JsonPropertyName("hasWokenStinky")][JsonConverter(typeof(ZenLenientBoolJsonConverter))] public bool HasWokenStinky { get; set; }
    [JsonPropertyName("lastStinkyChocolateTime")][JsonConverter(typeof(ZenLenientInt64JsonConverter))] public long LastStinkyChocolateTime { get; set; }
    [JsonPropertyName("stinkyPosX")][JsonConverter(typeof(ZenLenientInt32JsonConverter))] public int StinkyPosX { get; set; }
    [JsonPropertyName("stinkyPosY")][JsonConverter(typeof(ZenLenientInt32JsonConverter))] public int StinkyPosY { get; set; }
    [JsonPropertyName("pendingLegacyPlants")] public List<ZenPottedPlant>? PendingLegacyPlants { get; set; }

    public ZenGardenState DeepClone()
    {
        var copy = new ZenGardenState
        {
            Schema = Schema,
            Plants = new List<ZenPottedPlant>((Plants ?? new List<ZenPottedPlant>()).Count),
            HasSeenStinky = HasSeenStinky,
            HasWokenStinky = HasWokenStinky,
            LastStinkyChocolateTime = LastStinkyChocolateTime,
            StinkyPosX = StinkyPosX,
            StinkyPosY = StinkyPosY,
        };
        if (Plants != null)
            foreach (var plant in Plants)
                if (plant != null) copy.Plants.Add(plant.Clone());
        if (PendingLegacyPlants != null)
        {
            copy.PendingLegacyPlants = new List<ZenPottedPlant>(PendingLegacyPlants.Count);
            foreach (var plant in PendingLegacyPlants)
                if (plant != null) copy.PendingLegacyPlants.Add(plant.Clone());
        }
        return copy;
    }
}

/// <summary>Visual care-state subset of PlantState used by UpdatePlantEffectState.</summary>
public enum ZenPlantVisualState
{
    NotReady = 0,
    Watered = 1,
    Needy = 2,
    Happy = 3,
}

/// <summary>
/// Non-persistent values owned by a placed view / ZenGardenRuntime. Keeping them in a
/// mutable state object lets the pure tick rules reproduce the complete PottedPlantUpdate
/// order without adding any of these fields to the save file.
/// </summary>
public sealed class ZenPlantRuntimeState
{
    public int LaunchCounter { get; set; }
    public int StateCountdown { get; set; }
    public bool IsAsleep { get; set; }
    public float BodyAnimRate { get; set; }
    public ZenPlantVisualState? VisualState { get; set; }
}
