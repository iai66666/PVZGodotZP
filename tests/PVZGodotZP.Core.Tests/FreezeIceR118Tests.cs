using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>r118 ice/freeze audit tests (GOTY PvZ-Portable source evidence): the
/// CanBeChilled / CanBeFrozen matrix over all 14 implemented zombies (Zamboni and a bobsled
/// team that still owns its sled can never be chilled; grave/dancer rising, mind control, dead
/// excluded; vault / dolphin into pool / in jump / snorkel into pool / bobsled crashing cannot
/// be frozen), the in-pool 300-tick HitIceTrap countdown (no RandRangeInt draw), the 300-tick
/// board IceTrap counter requested by IceZombies, and the final-wave pool-rise data.</summary>
public class FreezeIceR118Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();
    private static GameData Data => GameDataLoader.LoadEmbedded();

    private sealed class Host : IActorHost
    {
        public int Tick { get; set; }
        public bool IsNight { get; set; } = true;
        public Mt19937 Rng { get; } = new(0x118u);
        public List<ActorInstance> Zombies { get; } = new();
        public List<ActorEvent> Events { get; } = new();
        public List<string> Cues { get; } = new();
        public HashSet<int> WaterRows { get; } = new();
        public int BoardIceTicks { get; set; }
        public List<int> BoardIceRequests { get; } = new();
        public IReadOnlyList<ActorInstance> ZombieInstances => Zombies;
        public float GetRowY(int row) => 240f + row * 100f;
        public bool IsWaterRow(int row) => WaterRows.Contains(row);
        public int RowCount => 6;
        public ActorInstance? FindActor(long handle) => Zombies.FirstOrDefault(z => z.Handle == handle && z.IsAlive);
        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public void ReportActorEvent(in ActorEvent evt) => Events.Add(evt);
        public void PlayCue(string cue) => Cues.Add(cue);
        public void BoardIceTrapRequest(int ticks) { BoardIceRequests.Add(ticks); BoardIceTicks = ticks; }
        public int BoardIceTrapTicks => BoardIceTicks;
        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction) { }
        public void SunRequest(ActorInstance source, int value, float x, float y) { }
        public void ChompRequest(ActorInstance source, ActorTarget target) { }
        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind)
        {
            if (Zombies.FirstOrDefault(z => z.Handle == target.Handle) is { } victim)
                ActorSimulation.ApplyDamage(victim, damage, kind, this);
        }
        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }
        public void ExplosionRequest(ActorInstance source, in ExplosionSpec spec) { }
    }

    private static ActorInstance Spawn(Host host, string id, long handle, float x, int row,
        long relatedLeaderHandle = 0, int summonSlot = -1)
    {
        var definition = Catalog.Get(id);
        var actor = ActorSimulation.Spawn(Catalog, definition, handle, x, host.GetRowY(row), row, 0, true, host,
            relatedLeaderHandle: relatedLeaderHandle, summonSlot: summonSlot);
        host.Zombies.Add(actor);
        return actor;
    }

    private static readonly string[] All14 =
    {
        "Z_01", "Z_02", "Z_03", "Z_04", "Z_05", "Z_06", "Z_07", "Z_08", "Z_09", "Z_10",
        "Z_12", "Z_13", "Z_14", "Z_15",
    };

    [Fact]
    public void CanBeChilled_CanBeFrozen_Matrix_All14_MatchesSource()
    {
        var host = new Host();
        long handle = 1000;
        var byId = new Dictionary<string, ActorInstance>();
        foreach (var id in All14)
            byId[id] = Spawn(host, id, handle++, 500f, 0);

        foreach (var id in All14)
        {
            var z = byId[id];
            var expectedChill = id is not ("Z_13" or "Z_14");
            Assert.Equal(expectedChill, IceTrapRules.CanBeChilled(z));
            Assert.Equal(expectedChill, IceTrapRules.CanBeFrozen(z));
        }

        // Z_14 with sled: BobsledSlot 0 (GetBobsledPosition != -1) -> CanBeChilled false.
        var bobsled = byId["Z_14"];
        Assert.True(bobsled.IsBobsledTeamWithSled);
        Assert.False(IceTrapRules.CanBeChilled(bobsled));
        Assert.False(IceTrapRules.CanBeFrozen(bobsled));
        // after the crash countdown all four are independent ordinary walkers: slot -1, Walkers.
        bobsled.BobsledSlot = -1;
        bobsled.BobsledState = (int)BobsledPhase.Walkers;
        Assert.False(bobsled.IsBobsledTeamWithSled);
        Assert.True(IceTrapRules.CanBeChilled(bobsled));
        Assert.True(IceTrapRules.CanBeFrozen(bobsled));

        // Z_13 Zamboni: ZombieTypeCanGoInPool irrelevant; CanBeChilled returns false for ZAMBONI.
        var zamboni = byId["Z_13"];
        Assert.False(IceTrapRules.CanBeChilled(zamboni));
        zamboni.Phase = ActorPhase.Vaulting; // still not chilleable (CanBeChilled gate first)
        Assert.False(IceTrapRules.CanBeFrozen(zamboni));
        zamboni.Phase = ActorPhase.Walking;

        // Z_05 POLEVAULTER_IN_VAULT: chilleable (ApplyChill happens) but not freezable.
        var vault = byId["Z_05"];
        vault.Phase = ActorPhase.Vaulting;
        Assert.True(IceTrapRules.CanBeChilled(vault));
        Assert.False(IceTrapRules.CanBeFrozen(vault));
        vault.Phase = ActorPhase.Walking;
        Assert.True(IceTrapRules.CanBeFrozen(vault));

        // Z_15 DOLPHIN_RIDER: INTO_POOL and IN_JUMP cannot be frozen, RIDING can; all chilleable.
        var dolphin = byId["Z_15"];
        dolphin.Phase = ActorPhase.DolphinIntoPool;
        Assert.True(IceTrapRules.CanBeChilled(dolphin)); Assert.False(IceTrapRules.CanBeFrozen(dolphin));
        dolphin.Phase = ActorPhase.DolphinInJump;
        Assert.True(IceTrapRules.CanBeChilled(dolphin)); Assert.False(IceTrapRules.CanBeFrozen(dolphin));
        dolphin.Phase = ActorPhase.DolphinRiding;
        Assert.True(IceTrapRules.CanBeFrozen(dolphin));
        dolphin.Phase = ActorPhase.Walking;
        // altitude -40..0 while OUT_OF_POOL on a dolphin rider is NOT a chill/freeze exclusion.
        dolphin.Altitude = -20f;
        Assert.True(IceTrapRules.CanBeChilled(dolphin));
        Assert.True(IceTrapRules.CanBeFrozen(dolphin));
        dolphin.Altitude = 0f;

        // Z_12 SNORKEL_INTO_POOL (Phase EnteringPool): chilleable, not freezable; submerged is.
        var snorkel = byId["Z_12"];
        snorkel.Phase = ActorPhase.EnteringPool;
        Assert.True(IceTrapRules.CanBeChilled(snorkel)); Assert.False(IceTrapRules.CanBeFrozen(snorkel));
        snorkel.Phase = ActorPhase.Submerged;
        Assert.True(IceTrapRules.CanBeFrozen(snorkel));

        // PHASE_RISING_FROM_GRAVE / PHASE_DANCER_RISING: not even chilleable.
        var riser = byId["Z_02"];
        riser.BeginGraveRise(150);
        Assert.False(IceTrapRules.CanBeChilled(riser));
        Assert.False(IceTrapRules.CanBeFrozen(riser));
        riser.EndGraveRise();
        Assert.True(IceTrapRules.CanBeChilled(riser));
        var backup = byId["Z_10"];
        backup.BeginGraveRise(150);
        Assert.False(IceTrapRules.CanBeChilled(backup));
        backup.EndGraveRise();

        // Mind controlled and dead zombies are excluded (source CanBeChilled early returns).
        var charmed = byId["Z_01"];
        Assert.True(ActorSimulation.StartMindControlled(charmed, host));
        Assert.True(charmed.MindControlled);
        Assert.False(IceTrapRules.CanBeChilled(charmed));
        Assert.False(IceTrapRules.CanBeFrozen(charmed));
        Assert.True(IceTrapRules.CanBeChilled(byId["Z_02"]));

        // Data flag: only Z_01..Z_04 may ever be mInPool via CheckForPool; snorkel/dolphin own dirs.
        Assert.True(byId["Z_01"].Definition.CanGoInPool);
        Assert.True(byId["Z_02"].Definition.CanGoInPool);
        Assert.True(byId["Z_03"].Definition.CanGoInPool);
        Assert.True(byId["Z_04"].Definition.CanGoInPool);
        foreach (var id in new[] { "Z_05", "Z_06", "Z_07", "Z_08", "Z_09", "Z_10", "Z_13", "Z_14" })
            Assert.False(byId[id].Definition.CanGoInPool, id);
    }

    [Fact]
    public void R62_Bungee_CanBeFrozen_OnlyAtBottom_CanBeChilledAllGameplayPhases()
    {
        var host = new Host();
        var bungee = Spawn(host, "Z_21", 4242, 440f, 2);
        Assert.True(bungee.IsBungeeZombie);
        // Source Zombie.cpp 8065-8086: CanBeChilled has no Bungee phase veto; only AtBottom freezes.
        bungee.BungeePhase = BungeeComponent.Diving;
        Assert.True(IceTrapRules.CanBeChilled(bungee)); Assert.False(IceTrapRules.CanBeFrozen(bungee));
        bungee.BungeePhase = BungeeComponent.AtBottom;
        Assert.True(IceTrapRules.CanBeChilled(bungee)); Assert.True(IceTrapRules.CanBeFrozen(bungee));
        bungee.BungeePhase = BungeeComponent.Grabbing;
        Assert.True(IceTrapRules.CanBeChilled(bungee)); Assert.False(IceTrapRules.CanBeFrozen(bungee));
        bungee.BungeePhase = BungeeComponent.Rising;
        Assert.False(IceTrapRules.CanBeFrozen(bungee));
    }

    private static int R64FloatSourceStepsAfterEntry(int k)
    {
        // Source Reanimator.h: `float mAnimTime; constexpr const double SECONDS_PER_UPDATE = 0.01f;`
        // and Reanimator.cpp:434: mAnimTime = (float)((double)mAnimTime + SECONDS_PER_UPDATE*mAnimRate/frames).
        float t = 0f;
        for (var i = 0; i < k; i++) t = (float)((double)t + (double)0.01f * 24f / 15f);
        var stepsAfterEntry = k - 1;
        while (t < 1.0f)
        {
            t = (float)((double)t + (double)0.01f * 12f / 15f);
            stepsAfterEntry++;
        }
        return stepsAfterEntry + 1; // UpdateZombieBungee reads mLoopCount on the following tick
    }

    [Fact]
    public void R64_BungeeFloatProgress_MixedWarmToChilled_AllK1To63_MatchFloat32Source()
    {
        var expected = new Dictionary<int, int> { [49] = 76, [50] = 76, [51] = 75, [55] = 71, [60] = 66, [62] = 64, [63] = 63 };
        long handle = 0x6400;
        for (var k = 1; k <= 63; k++)
        {
            var host = new Host();
            var b = Spawn(host, "Z_21", handle++, 440f, 2);
            b.BungeePhase = BungeeComponent.AtBottom; b.BungeeTargetCol = 8; b.BungeeTargetPlantHandle = 0;
            b.BungeeRelatedHandle = 0; b.Row = 2; b.X = 440f; b.Altitude = 0f; b.StateTimer = 0;
            b.BungeeAnimElapsed = 0; b.ChilledTicks = 0; b.IceTrapTicks = 0;
            host.Tick++; ActorSimulation.Step(b, host); // entry tick = first warm update
            Assert.Equal(BungeeComponent.Grabbing, b.BungeePhase);
            for (var i = 1; i < k; i++) { host.Tick++; ActorSimulation.Step(b, host); }
            Assert.Equal(BungeeComponent.Grabbing, b.BungeePhase);
            Assert.True(ActorSimulation.ApplyChill(b, 1000, 0.4f));
            var stepsAfterEntry = k - 1;
            var guard = 0;
            while (b.BungeePhase == BungeeComponent.Grabbing && guard++ < 300)
            {
                host.Tick++; ActorSimulation.Step(b, host); stepsAfterEntry++;
            }
            Assert.Equal(BungeeComponent.Rising, b.BungeePhase);
            Assert.Equal(R64FloatSourceStepsAfterEntry(k), stepsAfterEntry);
            if (expected.TryGetValue(k, out var explicitExpected)) Assert.Equal(explicitExpected, stepsAfterEntry);
        }
        // Pure warm (no chill): entry update =1, 63 total updates; UpdateZombieBungee sees loopCount on T63.
        {
            var host = new Host(); var b = Spawn(host, "Z_21", handle++, 440f, 2);
            b.BungeePhase = BungeeComponent.AtBottom; b.BungeeTargetCol = 8; b.BungeeTargetPlantHandle = 0;
            b.BungeeRelatedHandle = 0; b.Row = 2; b.X = 440f; b.Altitude = 0f; b.StateTimer = 0;
            b.BungeeAnimElapsed = 0; b.ChilledTicks = 0; b.IceTrapTicks = 0;
            host.Tick++; ActorSimulation.Step(b, host);
            Assert.Equal(BungeeComponent.Grabbing, b.BungeePhase);
            var steps = 0;
            while (b.BungeePhase == BungeeComponent.Grabbing && steps++ < 300) { host.Tick++; ActorSimulation.Step(b, host); }
            Assert.Equal(BungeeComponent.Rising, b.BungeePhase);
            Assert.Equal(63, steps);
        }
        // Pure chilled entry (chill active before AtBottom->Grabbing): entry is 12fps already;
        // 125 updates incl. entry reach >=1, lift observed on the following tick.
        {
            var host = new Host(); var b = Spawn(host, "Z_21", handle++, 440f, 2);
            b.BungeePhase = BungeeComponent.AtBottom; b.BungeeTargetCol = 8; b.BungeeTargetPlantHandle = 0;
            b.BungeeRelatedHandle = 0; b.Row = 2; b.X = 440f; b.Altitude = 0f; b.StateTimer = 0;
            b.BungeeAnimElapsed = 0; b.ChilledTicks = 0; b.IceTrapTicks = 0;
            Assert.True(ActorSimulation.ApplyChill(b, 1000, 0.4f));
            host.Tick++; ActorSimulation.Step(b, host);
            Assert.Equal(BungeeComponent.Grabbing, b.BungeePhase);
            var steps = 0;
            while (b.BungeePhase == BungeeComponent.Grabbing && steps++ < 300) { host.Tick++; ActorSimulation.Step(b, host); }
            Assert.Equal(BungeeComponent.Rising, b.BungeePhase);
            Assert.Equal(125, steps);
        }
    }

    private static float R66LoopSourceStep(float p, float rate, int frames)
    {
        p = (float)((double)p + (double)0.01f * rate / frames);
        while (p >= 1.0f) p -= 1.0f;
        return p;
    }

    [Fact]
    public void R66_BungeeLoopWrap_Warm124_ChilledFromLanding248_Full299Oracle_AndDropLoop()
    {
        (ActorInstance Actor, Host Host) LandingAtBottom()
        {
            var host = new Host();
            var b = Spawn(host, "Z_21", 6600, 440f, 2);
            b.BungeePhase = BungeeComponent.Diving; b.BungeeTargetCol = 8; b.BungeeTargetPlantHandle = 0;
            b.BungeeRelatedHandle = 0; b.Row = 2; b.X = 440f; b.Altitude = 8f; b.StateTimer = 0;
            b.BungeeAnimElapsed = 0; b.ChilledTicks = 0; b.IceTrapTicks = 0;
            host.Tick++; ActorSimulation.Step(b, host);
            Assert.Equal(BungeeComponent.AtBottom, b.BungeePhase);
            return (b, host);
        }
        var entryIdle = R66LoopSourceStep(0.5f, 24f, 20);
        Assert.True(entryIdle > 0.5119f && entryIdle < 0.5121f);
        // A. warm AtBottom: after T0, 299 further 100Hz updates; tick124 is the boundary that naive floor got wrong.
        {
            var (b, host) = LandingAtBottom();
            Assert.Equal(entryIdle, b.BungeeAnimProgress);
            var src = entryIdle;
            for (var i = 1; i <= 299; i++)
            {
                host.Tick++; ActorSimulation.Step(b, host);
                src = R66LoopSourceStep(src, 24f, 20);
                Assert.Equal(src, b.BungeeAnimProgress);
                if (i == 124) Assert.InRange(b.BungeeAnimProgress, 0f, 0.00001f);
            }
            Assert.Equal(1, b.StateTimer); Assert.Equal(BungeeComponent.AtBottom, b.BungeePhase);
        }
        // B. chilled from landing: T0 is warm .512; ApplyChill then 299 chilled updates; t248 source just below1 (frame18), not wrapped small.
        {
            var (b, host) = LandingAtBottom();
            Assert.True(ActorSimulation.ApplyChill(b, 1000, 0.4f));
            Assert.Equal(entryIdle, b.BungeeAnimProgress);
            var src = entryIdle;
            for (var i = 1; i <= 299; i++)
            {
                host.Tick++; ActorSimulation.Step(b, host);
                src = R66LoopSourceStep(src, 12f, 20);
                Assert.Equal(src, b.BungeeAnimProgress);
                if (i == 248) Assert.InRange(b.BungeeAnimProgress, 0.9999f, 1.0f);
            }
            Assert.Equal(1, b.StateTimer); Assert.True(b.ChilledTicks > 0); Assert.Equal(BungeeComponent.AtBottom, b.BungeePhase);
        }
        // C. Diving no-cargo anim_drop is also REANIM_LOOP: float add→while subtract1 each tick (150 updates, still diving).
        {
            var host = new Host(); var b = Spawn(host, "Z_21", 6601, 440f, 2);
            b.BungeePhase = BungeeComponent.Diving; b.BungeeRelatedHandle = 0; b.Altitude = 3000f; b.StateTimer = 0;
            b.BungeeAnimElapsed = 0; b.ChilledTicks = 0; b.IceTrapTicks = 0;
            var src = 0f;
            for (var i = 0; i < 150; i++)
            {
                host.Tick++; ActorSimulation.Step(b, host);
                src = R66LoopSourceStep(src, 24f, 9);
                Assert.Equal(src, b.BungeeAnimProgress);
            }
            Assert.True(b.BungeePhase is BungeeComponent.Diving or BungeeComponent.DivingScreaming);
        }
        // D. ONCE_AND_HOLD Grabbing/Rising do not wrap; the source clamp keeps mAnimTime at 1.0f after loopCount.
        {
            var host = new Host(); var b = Spawn(host, "Z_21", 6602, 440f, 2);
            b.BungeePhase = BungeeComponent.Grabbing; b.BungeeTargetPlantHandle = 0; b.BungeeAnimProgress = 0.99f; b.StateTimer = 1000;
            host.Tick++; ActorSimulation.Step(b, host);
            Assert.Equal(1.0f, b.BungeeAnimProgress);
            Assert.Equal(BungeeComponent.Grabbing, b.BungeePhase);
            host.Tick++; ActorSimulation.Step(b, host);
            Assert.Equal(BungeeComponent.Rising, b.BungeePhase);
        }
    }

    [Fact]
    public void R69_PlantUpdateAbilities_OnBungeeStateGate_FreezesShooterAndFlowerPot_RestoresWhenReleased()
    {
        var host = new Host();
        var cabbage = Spawn(host, "P_33", 0x6901, 40f, 2);
        var pot = Spawn(host, "P_34", 0x6902, 120f, 2);
        Assert.True(cabbage.IsPlant && pot.IsPlant);
        cabbage.AttackCooldown = 10; cabbage.ShotActive = false; cabbage.ShotTick = 0; cabbage.ShotReleasePending = false;
        var shotsBefore = cabbage.ShotsFired;
        pot.State = FlowerPotComponent.InvulnerableState; pot.StateTimer = 50;
        foreach (var held in new[] { BungeeComponent.GettingGrabbed, BungeeComponent.RisingWithBungee })
        {
            cabbage.OnBungeeState = held; pot.OnBungeeState = held;
            for (var i = 0; i < 5; i++) { host.Tick++; ActorSimulation.Step(cabbage, host); host.Tick++; ActorSimulation.Step(pot, host); }
            Assert.Equal(10, cabbage.AttackCooldown);
            Assert.Equal(shotsBefore, cabbage.ShotsFired);
            Assert.False(cabbage.ShotActive);
            Assert.Equal(50, pot.StateTimer);
            Assert.Equal(FlowerPotComponent.InvulnerableState, pot.State);
        }
        cabbage.OnBungeeState = BungeeComponent.NotOnBungee; pot.OnBungeeState = BungeeComponent.NotOnBungee;
        host.Tick++; ActorSimulation.Step(cabbage, host);
        host.Tick++; ActorSimulation.Step(pot, host);
        Assert.Equal(9, cabbage.AttackCooldown);
        Assert.Equal(49, pot.StateTimer);
    }

    [Fact]
    public void R69_ChomperAndPotatoMine_BungeeTargetColumnExceptions_MatchSource()
    {
        var host = new Host();
        // R71: never set Column manually — production card spawning leaves Column=0; the
        // Bungee exceptions must use the X-derived PlantStackRules.CellColumn (mPlantCol).
        var chomper = Spawn(host, "P_07", 0x6911, 120f, 2);
        var mine = Spawn(host, "P_05", 0x6912, 120f, 3);
        Assert.Equal(0, chomper.Column); Assert.Equal(1, PlantStackRules.CellColumn(chomper));
        Assert.Equal(0, mine.Column); Assert.Equal(1, PlantStackRules.CellColumn(mine));
        var bungee = Spawn(host, "Z_21", 0x6913, 120f, 2);
        Assert.True(bungee.IsBungeeZombie);
        // Plant.cpp 4839-4841: Chomper skips Bungee only when targeting this Chomper's column.
        bungee.BungeeTargetCol = 1;
        Assert.True(PogoComponent.ChomperSkipsTarget(chomper, bungee));
        bungee.BungeeTargetCol = 0;
        Assert.False(PogoComponent.ChomperSkipsTarget(chomper, bungee));
        // Plant.cpp 4864-4867: Potato Mine skips Bungee when targeting a different column.
        Assert.True(PogoComponent.PotatoMineSkipsTarget(mine, bungee));
        bungee.BungeeTargetCol = 1;
        Assert.False(PogoComponent.PotatoMineSkipsTarget(mine, bungee));
        // Empty-column sentinel must behave like 'not this plant column' for both rules.
        bungee.BungeeTargetCol = -1;
        Assert.False(PogoComponent.ChomperSkipsTarget(chomper, bungee));
        Assert.True(PogoComponent.PotatoMineSkipsTarget(mine, bungee));
    }

    [Fact]
    public void R71_BloverPreGateDisappearCountdown_ContinuesWhileHeld_AbilityTimerFrozen()
    {
        var host = new Host();
        var b = Spawn(host, "P_28", 0x7101, 120f, 1);
        Assert.Equal(1, PlantStackRules.CellColumn(b));
        b.State = BloverComponent.StateDoingSpecial; b.StateTimer = 17; b.SquishDisappearCountdown = 3;
        b.OnBungeeState = BungeeComponent.GettingGrabbed;
        for (var i = 0; i < 3; i++)
        {
            host.Tick++; ActorSimulation.Step(b, host);
            Assert.Equal(2 - i, b.SquishDisappearCountdown);
            Assert.Equal(17, b.StateTimer);
            Assert.False(b.RemoveRequested);
        }
        host.Tick++; ActorSimulation.Step(b, host);
        Assert.Equal(-1, b.SquishDisappearCountdown);
        Assert.Equal(17, b.StateTimer);
        Assert.True(b.RemoveRequested);
    }

    [Fact]
    public void IceBlast_InPoolZombies_Get300Ticks_OrdinaryUsesPosition_AndBoardCounterIs300()
    {
        var host = new Host();
        host.WaterRows.Add(2); host.WaterRows.Add(3);
        var snorkel = Spawn(host, "Z_12", 1, 500f, 2);
        snorkel.InPool = true; snorkel.SnorkelPhase = SnorkelPhase.WalkingInPool; snorkel.Phase = ActorPhase.Submerged;
        var dolphin = Spawn(host, "Z_15", 2, 500f, 3);
        dolphin.InPool = true; dolphin.DolphinPhase = DolphinRiderPhase.Riding; dolphin.Phase = ActorPhase.DolphinRiding;
        var inPoolNormal = Spawn(host, "Z_01", 3, 500f, 2);
        var outOfPoolNormal = Spawn(host, "Z_01", 4, 500f, 0);
        var zamboni = Spawn(host, "Z_13", 5, 500f, 1);
        var bobsled = Spawn(host, "Z_14", 6, 500f, 1);
        var ice = Spawn(host, "P_15", 7, 120f, 2);
        for (var t = 0; t < 100; t++)
        {
            host.Tick++;
            foreach (var a in new[] { snorkel, dolphin, inPoolNormal, outOfPoolNormal, zamboni, bobsled })
                ActorSimulation.Step(a, host);
            ActorSimulation.Step(ice, host);
        }
        Assert.False(ice.IsAlive);
        // GOTY Plant::IceZombies: board mIceTrapCounter = 300 requested once per blast.
        Assert.Equal(new[] { 300 }, host.BoardIceRequests.ToArray());
        Assert.Equal(300, host.BoardIceTicks);
        // in-pool: exactly 300, no RandRangeInt draw (in-pool branch precedes the random ones).
        Assert.Equal(300, snorkel.IceTrapTicks);
        Assert.Equal(300, dolphin.IceTrapTicks);
        Assert.Equal(300, inPoolNormal.IceTrapTicks);
        Assert.Equal(2000, snorkel.ChilledTicks);
        Assert.Equal(2000, inPoolNormal.ChilledTicks);
        // fresh out-of-pool zombie: RandRangeInt(400,600).
        Assert.InRange(outOfPoolNormal.IceTrapTicks, 400, 599);
        // ZAMBONI and a sled-owning bobsled team never chill/freeze at all.
        Assert.Equal(0, zamboni.IceTrapTicks); Assert.Equal(0, zamboni.ChilledTicks);
        Assert.Equal(0, bobsled.IceTrapTicks); Assert.Equal(0, bobsled.ChilledTicks);
        Assert.Equal(zamboni.MaxHealth, zamboni.Health);
        Assert.Equal(bobsled.MaxHealth, bobsled.Health); // IceZombies TakeDamage(20) not applied
        // Z_14 with sled: source CanBeChilled false -> ApplyChill and HitIceTrap return at the top.
        Assert.True(IceTrapRules.CanBeChilled(bobsled) == false);
    }

    [Fact]
    public void FrozenDancer_TimerWalkFrameAndX_Hold_ThenResumeOnTheThawTick()
    {
        var host = new Host();
        var dancer = Spawn(host, "Z_09", 1, 520f, 0);
        for (var t = 0; t < 30; t++) { host.Tick++; ActorSimulation.Step(dancer, host); }
        Assert.Equal(DancerComponent.StateDancingIn, dancer.State);
        Assert.True(dancer.StateTimer > 0);
        dancer.IceTrapTicks = 12;
        var x0 = dancer.X; var timer0 = dancer.StateTimer; var frame0 = dancer.WalkFrame; var local0 = dancer.WalkLocalFrame;
        for (var i = 0; i < 11; i++) { host.Tick++; ActorSimulation.Step(dancer, host); }
        Assert.Equal(1, dancer.IceTrapTicks);
        Assert.Equal(x0, dancer.X);
        Assert.Equal(timer0, dancer.StateTimer);
        Assert.Equal(frame0, dancer.WalkFrame);
        Assert.Equal(local0, dancer.WalkLocalFrame);
        // The 12th tick decrements to 0 first (UpdatePlaying), then UpdateActions runs this same tick.
        host.Tick++; ActorSimulation.Step(dancer, host);
        Assert.Equal(0, dancer.IceTrapTicks);
        Assert.Equal(timer0 - 1, dancer.StateTimer);
        Assert.NotEqual(x0, dancer.X);
        Assert.Contains(host.Events, e => e.Type == ActorEventType.IceTrapReleased && e.ActorHandle == dancer.Handle);
    }

    [Fact]
    public void FrozenDancerPreTick_HoldsSnapTimer_NewspaperGaspTimer_BackupRiseTimer()
    {
        var host = new Host();
        var dancer = Spawn(host, "Z_09", 1, 520f, 0);
        dancer.IceTrapTicks = 5;
        dancer.State = DancerComponent.StateSnapping; dancer.StateTimer = 2;
        var x0 = dancer.X;
        for (var i = 0; i < 4; i++) { host.Tick++; ActorSimulation.Step(dancer, host); }
        Assert.Equal(1, dancer.IceTrapTicks);
        Assert.Equal(2, dancer.StateTimer);
        Assert.Equal(x0, dancer.X);
        Assert.Equal(DancerComponent.StateSnapping, dancer.State);
        host.Tick++; ActorSimulation.Step(dancer, host); // counter 1 -> 0: PreTick runs this tick
        Assert.Equal(1, dancer.StateTimer);
        dancer.IceTrapTicks = 5; dancer.StateTimer = 2;

        var paper = Spawn(host, "Z_06", 2, 520f, 0);
        paper.State = 1; // NewspaperComponent.StateMaddending
        paper.StateTimer = 33;
        paper.IceTrapTicks = 5;
        for (var i = 0; i < 4; i++) { host.Tick++; ActorSimulation.Step(paper, host); }
        Assert.Equal(33, paper.StateTimer);
        Assert.Equal(1, paper.State);
        host.Tick++; ActorSimulation.Step(paper, host); // 5th: counter 0 -> PreTick resumes this tick
        Assert.Equal(32, paper.StateTimer);

        var leader = Spawn(host, "Z_09", 3, 600f, 0);
        var backup = Spawn(host, "Z_10", 4, 520f, 0, relatedLeaderHandle: leader.Handle, summonSlot: 0);
        Assert.Equal(BackupDancerComponent.StateRising, backup.State);
        backup.IceTrapTicks = 3;
        var alt0 = backup.Altitude;
        for (var i = 0; i < 2; i++) { host.Tick++; ActorSimulation.Step(backup, host); }
        Assert.Equal(alt0, backup.Altitude);
        Assert.Equal(1, backup.IceTrapTicks);
        host.Tick++; ActorSimulation.Step(backup, host); // counter 0: rise resumes on this tick
        Assert.NotEqual(alt0, backup.Altitude);
    }

    [Fact]
    public void PoolRise_Data_CountsAndCandidateWeights_ForAllTenPoolLevels()
    {
        var data = Data;
        var expected = new Dictionary<int, int> { [21] = 2, [22] = 2, [23] = 3, [24] = 3, [25] = 3, [26] = 3, [27] = 3, [28] = 3, [29] = 3, [30] = 3 };
        foreach (var pair in expected)
        {
            var plan = LevelInterpreter.Interpret(data.GetLevelDefinition(pair.Key), data);
            Assert.Equal(pair.Value, plan.PoolRiseCount);
            Assert.True(plan.PoolRiseZombies.Count >= 2, pair.Key.ToString());
            Assert.Equal(SimCombat.ZombieNormal, plan.PoolRiseZombies[0].TypeIndex);
            Assert.Equal(4000, plan.PoolRiseZombies[0].Weight);
            Assert.Equal(SimCombat.ZombieCone, plan.PoolRiseZombies[1].TypeIndex);
            Assert.Equal(4000, plan.PoolRiseZombies[1].Weight);
        }
        // Source PickGraveRisingZombieType zeroes the PAIL weight when BUCKETHEAD is not in the
        // level allowedZombies list. 3-1/3-3/3-5/3-6/3-8 do not allow it -> 2 candidates;
        // 3-2/3-4/3-7/3-9/3-10 do -> 3 candidates (weight 3000 from the Z_03 data pickWeight).
        foreach (var index in new[] { 21, 23, 25, 26, 28 })
            Assert.Equal(2, LevelInterpreter.Interpret(data.GetLevelDefinition(index), data).PoolRiseZombies.Count);
        foreach (var index in new[] { 22, 24, 27, 29, 30 })
        {
            var p = LevelInterpreter.Interpret(data.GetLevelDefinition(index), data);
            Assert.Equal(3, p.PoolRiseZombies.Count);
            Assert.Equal(SimCombat.ZombieBucket, p.PoolRiseZombies[2].TypeIndex);
            Assert.Equal(3000, p.PoolRiseZombies[2].Weight);
        }
        // 3-10: NORMAL 4000, CONE 4000, PAIL 3000.
        var p30 = LevelInterpreter.Interpret(data.GetLevelDefinition(30), data);
        Assert.Equal(3, p30.PoolRiseCount);
        Assert.Equal(new[] { 0, 2, 4 }, p30.PoolRiseZombies.Select(c => c.TypeIndex).ToArray());
        Assert.Equal(new[] { 4000, 4000, 3000 }, p30.PoolRiseZombies.Select(c => c.Weight).ToArray());
        // Non-pool levels carry no poolRise data.
        Assert.Equal(0, LevelInterpreter.Interpret(data.GetLevelDefinition(1), data).PoolRiseCount);
        Assert.Equal(0, LevelInterpreter.Interpret(data.GetLevelDefinition(11), data).PoolRiseCount);
    }

    [Fact]
    public void GraveRise_PoolCurve_MatchesUpdateZombieRiseFromGravePoolBranch()
    {
        var host = new Host(); host.WaterRows.Add(2);
        var z = Spawn(host, "Z_01", 1, 500f, 2);
        z.BeginPoolGraveRise(GraveRiseRules.PoolRiseTicks);
        Assert.Equal(-150f, z.Altitude);
        Assert.True(z.InPool); Assert.True(z.PoolGraveRise); Assert.True(z.GraveRising);
        Assert.False(IceTrapRules.CanBeChilled(z));
        z.AdvanceGraveRise();
        Assert.Equal(GraveRiseRules.PoolAltitudeForCounter(49), z.Altitude);
        Assert.Equal(121f + z.Altitude, z.GraveRiseClipBottomLocal);
        for (var i = 0; i < 49; i++) z.AdvanceGraveRise();
        Assert.Equal(-40f, z.Altitude);
        Assert.False(z.GraveRising); Assert.False(z.PoolGraveRise); Assert.True(z.InPool);
    }
}
