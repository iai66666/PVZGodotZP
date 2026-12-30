namespace PVZGodotZP.Core.ZenGarden;

/// <summary>
/// v1.0.28: Zen Garden runtime is removed from gameplay. The old pure rules, scene files and
/// save fields remain source-compatible/readable, but no runtime path may generate Zen loot,
/// mutate profile.ZenGarden, grant Watering Can/Zen functionality, or enter ZenGardenScene /
/// TreeOfWisdomScene. Keep this single gate false; do not scatter feature checks.
/// </summary>
public static class ZenGardenFeatureGate
{
    /// <summary>False = Zen Garden runtime, loot, entry routes and profile writes are disabled.
    /// A property (not const) keeps the old gated branches compilable and warning-free while
    /// still always returning false at runtime.</summary>
    public static bool RuntimeEnabled => false;
}
