using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>r123 “重选上次卡牌”: pure selection rules (saved order, live pool validation, no duplicates, cap).</summary>
public class SeedChooserMemoryTests
{
    private static readonly string[] Pool =
    {
        "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "SNOW_PEA",
        "CHOMPER", "REPEATER", "PUFF_SHROOM", "SUN_SHROOM", "FUME_SHROOM",
    };

    [Fact]
    public void No_History_Or_Empty_Pool_Plans_Nothing()
    {
        Assert.Empty(SeedChooserMemory.Normalize(null));
        Assert.Empty(SeedChooserMemory.Normalize(Array.Empty<string>()));
        Assert.Empty(SeedChooserMemory.PlanReselect(null, Pool, Array.Empty<string>(), 6));
        Assert.Empty(SeedChooserMemory.PlanReselect(Array.Empty<string>(), Pool, Array.Empty<string>(), 6));
        Assert.Empty(SeedChooserMemory.PlanReselect(new[] { "PEASHOOTER" }, Array.Empty<string>(), Array.Empty<string>(), 6));
        Assert.Empty(SeedChooserMemory.PlanReselect(new[] { "PEASHOOTER" }, Pool, Array.Empty<string>(), 0));
    }

    [Fact]
    public void Six_Saved_Picks_Replay_In_Exact_Saved_Bank_Order()
    {
        var saved = new[] { "SNOW_PEA", "PEASHOOTER", "CHOMPER", "SUNFLOWER", "WALL_NUT", "CHERRY_BOMB" };
        var plan = SeedChooserMemory.PlanReselect(saved, Pool, Array.Empty<string>(), 6);
        Assert.Equal(saved, plan);
    }

    [Fact]
    public void Duplicate_And_Empty_Saved_Tokens_Normalize_To_One_Pick()
    {
        var saved = new[] { " sunflower ", "SUNFLOWER", "", "  ", "WALL_NUT", "wall_nut", "CHOMPER" };
        Assert.Equal(new[] { "sunflower", "WALL_NUT", "CHOMPER" }, SeedChooserMemory.Normalize(saved));
        Assert.Equal(new[] { "sunflower", "WALL_NUT", "CHOMPER" },
            SeedChooserMemory.PlanReselect(saved, Pool, Array.Empty<string>(), 6));
    }

    [Fact]
    public void Saved_List_Is_Capped_At_Ten_And_Ten_Card_History_Respects_A_Six_Card_Bank()
    {
        Assert.Equal(11, Pool.Length);
        var normalized = SeedChooserMemory.Normalize(Pool);
        Assert.Equal(10, normalized.Count);
        Assert.Equal(Pool.Take(10), normalized);
        Assert.Equal(Pool.Take(6), SeedChooserMemory.PlanReselect(Pool, Pool, Array.Empty<string>(), 6));
        Assert.Equal(Pool.Take(10), SeedChooserMemory.PlanReselect(Pool, Pool, Array.Empty<string>(), 10));
        Assert.Equal(new[] { Pool[0] },
            SeedChooserMemory.PlanReselect(new[] { Pool[0] }, Pool, Array.Empty<string>(), 10));
    }

    [Fact]
    public void Cards_No_Longer_In_The_Current_Pool_Are_Skipped_Not_Replaced()
    {
        // A previous level saved PUFF_SHROOM + SUN_SHROOM; this level's configured pool excludes them.
        var saved = new[] { "SUNFLOWER", "PUFF_SHROOM", "SNOW_PEA", "SUN_SHROOM", "CHOMPER", "WALL_NUT", "POTATO_MINE" };
        var narrowedPool = new[] { "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "SNOW_PEA", "CHOMPER" };
        var plan = SeedChooserMemory.PlanReselect(saved, narrowedPool, Array.Empty<string>(), 6);
        Assert.Equal(new[] { "SUNFLOWER", "SNOW_PEA", "CHOMPER", "WALL_NUT", "POTATO_MINE" }, plan);
        Assert.Equal(5, plan.Count); // no arbitrary filler card invented; the sixth slot stays for the player
        // If the whole history became illegal, Reselect is a no-op (button stays disabled).
        Assert.Empty(SeedChooserMemory.PlanReselect(new[] { "PUFF_SHROOM", "SUN_SHROOM" }, narrowedPool,
            Array.Empty<string>(), 6));
    }

    [Fact]
    public void Already_Banked_Or_In_Flight_Cards_Are_Not_Duplicated()
    {
        var saved = new[] { "PEASHOOTER", "SUNFLOWER", "WALL_NUT", "CHOMPER", "SNOW_PEA", "POTATO_MINE" };
        var chosen = new[] { "PEASHOOTER", "sunflower" }; // slot 0 + slot 1 (case-insensitive like the store)
        Assert.Equal(new[] { "WALL_NUT", "CHOMPER", "SNOW_PEA", "POTATO_MINE" },
            SeedChooserMemory.PlanReselect(saved, Pool, chosen, 6));
        // Manual picks that were not in the saved history keep their slots and consume capacity.
        var manual = new[] { "REPEATER", "PEASHOOTER", "SUNFLOWER", "WALL_NUT" };
        Assert.Equal(new[] { "CHOMPER", "SNOW_PEA" },
            SeedChooserMemory.PlanReselect(saved, Pool, manual, 6));
        Assert.Empty(SeedChooserMemory.PlanReselect(saved, Pool, manual, 4));
    }

    [Fact]
    public void Existing_Selection_Only_Counts_Cards_That_Are_Still_In_The_Pool()
    {
        // Defensive: stale/junk ids in the current selection are not counted as bank slots.
        var saved = new[] { "PEASHOOTER", "SUNFLOWER", "WALL_NUT", "CHOMPER", "SNOW_PEA", "POTATO_MINE" };
        var plan = SeedChooserMemory.PlanReselect(saved, Pool, new[] { "NOT_A_SEED" }, 6);
        Assert.Equal(saved, plan);
    }

    [Fact]
    public void Fewer_Saved_Than_Required_Does_Not_Invent_Cards()
    {
        var saved = new[] { "SUNFLOWER", "WALL_NUT", "CHOMPER" };
        var plan = SeedChooserMemory.PlanReselect(saved, Pool, Array.Empty<string>(), 6);
        Assert.Equal(saved, plan);
        Assert.Equal(3, plan.Count);
        // A maxed 10-slot profile with a 6-card history (slots changed) adds only those six.
        var six = new[] { "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "SNOW_PEA" };
        Assert.Equal(six, SeedChooserMemory.PlanReselect(six, Pool, Array.Empty<string>(), 10));
    }

    [Fact]
    public void Normalize_Keeps_Unknown_Saved_Ids_And_The_Live_Pool_Is_The_Gate()
    {
        // Normalize is storage-only: saved ids are kept (trimmed); the live pool rejects them later.
        Assert.Equal(new[] { "PEASHOOTER", "OLD_LOCKED_SEED" },
            SeedChooserMemory.Normalize(new[] { "PEASHOOTER", "OLD_LOCKED_SEED" }));
        Assert.Equal(new[] { "PEASHOOTER" },
            SeedChooserMemory.PlanReselect(new[] { "PEASHOOTER", "OLD_LOCKED_SEED" }, Pool,
                Array.Empty<string>(), 6));
    }
}
