using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

/// <summary>v1.1.9 v119-poolice headless real-runtime suite (4-1 pool, --level=4-1 --selftest).
/// Verifies 1051 Zombie::CheckForPool 6847-6887 + ApplyChill 7461-7479 + HitIceTrap 8349-8365:
/// a real awake night Ice-shroom (production SelectBattleCard + TryPlantSelected -> IceBlastComponent,
/// delay 100 -> BoardIceTrapRequest(300)) freezes the lake. A Z_01 walking from X=700 onto
/// the water-edge predicate (X&lt;680) is frozen: InPool stays false, PoolHeight Normal,
/// IceTrapTicks = the remaining board countdown (not fixed 300), ChilledTicks=2000, speed
/// factor 0.4, no splash/water foley, one FOLEY_FROZEN, no damage. After board + trap expiry
/// it enters the pool normally with one splash. Controls: a zombie already in the pool at
/// the blast gets HitIceTrap's mInPool branch (IceTrapTicks=300, 20 damage, stays InPool),
/// and without any board freeze the same crossing enters/swims with no chill.</summary>
public sealed partial class LevelScene
{
    private int PoolIceCues(string cue)
    {
        var n = 0;
        foreach (var c in _audio.CueLog)
            if (string.Equals(c, cue, StringComparison.Ordinal)) n++;
        return n;
    }

    private static ActorInstance? PoolIceSpawn(LevelRuntime rt, string actorId, float x, int row)
    {
        if (rt.Bridge is not ActorSceneBridge scene) return null;
        var before = new HashSet<int>();
        foreach (var s in scene.SnapshotActors())
            if (s.IsZombie) before.Add(s.Handle);
        if (!rt.SpawnZombieAtForTest(actorId, x, row)) return null;
        foreach (var s in scene.SnapshotActors())
            if (s.IsZombie && !before.Contains(s.Handle)) return scene.TryGetActorState(s.Handle);
        return null;
    }

    private void PoolIceCheck(string name, bool ok, string detail = "")
    {
        Check(name, ok);
        if (detail.Length > 0) GD.Print($"POOLICE {(ok ? "ok" : "fail")} {name} :: {detail}");
    }

    private void FinishPoolIceV119SelfTest()
    {
        GD.Print($"LEVEL POOLICE V119 SELFTEST done passes={_selftestPasses} failures={_selftestFailures}");
        GetTree().Quit(_selftestFailures == 0 ? 0 : 1);
    }

    private void RunPoolIceV119SelfTest()
    {
        var rt = _runtime!;
        rt.AutoDemo = false;
        var scene = rt.Bridge as ActorSceneBridge;
        PoolIceCheck("pool-ice: 4-1 is a real pool level with the actor bridge",
            _definition.Id == "4-1" && rt.Plan.Terrain == TerrainKind.Fog && scene != null,
            $"level={_definition.Id} terrain={rt.Plan.Terrain}");
        if (scene == null) { FinishPoolIceV119SelfTest(); return; }

        // Isolated --selftest profile: a fresh profile only owns PEASHOOTER, so the real 4-1
        // chooser would not open (policy unlock-count: available 1 <= cap 6). Unlock the plants
        // and mark the adventure finished so the production chooser runs with its real pool
        // (which contains ICE_SHROOM); then rebuild the runtime from that profile.
        var prof = UserProfileStore.LoadOrCreate();
        foreach (var plant in _data.Plants) prof.Unlocks.Add(plant.Id);
        prof.AdventureFinished = true;
        prof.Level = 50;
        UserProfileStore.Save(prof);
        RebuildActorsAndRuntime();
        rt = _runtime!;
        rt.AutoDemo = false;
        scene = rt.Bridge as ActorSceneBridge;
        if (scene == null) { FinishPoolIceV119SelfTest(); return; }

        // ---- Reach Battle through the production flow: Chooser (ICE_SHROOM picked), Dave, ReadySetPlant.
        var guard = 0;
        var choseIce = false;
        while (guard++ < 400000 && rt.Phase is LevelPhase.Intro or LevelPhase.Chooser or LevelPhase.ReadySetPlant or LevelPhase.LawnLay)
        {
            if (rt.Phase == LevelPhase.Chooser)
            {
                var pool = rt.ChooserPoolSeedIds;
                var need = rt.ChooserRequiredCount;
                var picks = pool.Take(Math.Min(need, pool.Count)).ToList();
                if (!picks.Contains("ICE_SHROOM", StringComparer.OrdinalIgnoreCase))
                {
                    if (picks.Count > 0) picks[picks.Count - 1] = "ICE_SHROOM";
                    else picks.Add("ICE_SHROOM");
                }
                choseIce = picks.Contains("ICE_SHROOM", StringComparer.OrdinalIgnoreCase);
                GD.Print($"POOLICE chooser need={need} picks=[{string.Join(",", picks)}] hasIce={choseIce}");
                rt.ConfirmChooser(picks);
                continue;
            }
            rt.DevSkipDaveToIdle();
            rt.Step();
        }
        PoolIceCheck("pool-ice: reaches playable 4-1 Battle via the real chooser/Dave/ReadySetPlant flow with ICE_SHROOM chosen",
            rt.Phase == LevelPhase.Battle && choseIce,
            $"phase={rt.Phase} tick={rt.Tick} battle={rt.BattleTick} choseIce={choseIce} guard={guard}");
        if (rt.Phase != LevelPhase.Battle) { FinishPoolIceV119SelfTest(); return; }

        var iceSlot = -1;
        for (var i = 0; i < rt.BattleCards.Count; i++)
            if (string.Equals(rt.BattleCards[i].SeedId, "ICE_SHROOM", StringComparison.OrdinalIgnoreCase)) { iceSlot = i; break; }
        PoolIceCheck("pool-ice: ICE_SHROOM is in the real seed bank", iceSlot >= 0,
            $"cards=[{string.Join(",", rt.BattleCards.Select(c => c.SeedId))}] tick={rt.Tick}");
        if (iceSlot < 0) { FinishPoolIceV119SelfTest(); return; }

        // ---- Control B: a real Z_01 already swimming in the pool when the Ice-shroom detonates.
        var b = PoolIceSpawn(rt, "Z_01", 420f, 3);
        var bHealth0 = b?.Health ?? 0;
        var bSplash0 = PoolIceCues("foley_zombiesplash");
        var bFrozen0 = PoolIceCues("frozen");
        var bSettled = false;
        if (b != null)
            for (var i = 0; i < 100 && rt.IceTrapCounter == 0; i++)
            {
                rt.Step();
                if (b.InPool && b.PoolHeight == PoolHeight.Normal) { bSettled = true; break; }
            }
        PoolIceCheck("pool-ice: in-pool control zombie entered the liquid pool normally before the blast (InPool, PoolHeight Normal, one splash, no frozen cue)",
            bSettled && PoolIceCues("foley_zombiesplash") == bSplash0 + 1 && PoolIceCues("frozen") == bFrozen0,
            $"inPool={b?.InPool} height={b?.PoolHeight} x={b?.X:F2} boardIce={rt.IceTrapCounter} splash={PoolIceCues("foley_zombiesplash") - bSplash0} frozen={PoolIceCues("frozen") - bFrozen0}");
        if (b == null) { FinishPoolIceV119SelfTest(); return; }
        // Test harness only: 4-1 startingSun is 50 while ICE_SHROOM costs 75. The pick-up and
        // planting still run through the production SelectBattleCard + TryPlantSelected path.
        typeof(LevelRuntime).GetField("_battleSun", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(rt, 1000);
        // Test harness only: a 5000-tick-recharge packet (ICE_SHROOM) starts its first refresh
        // at 3500 dark ticks (SeedPacketRefreshRules.InitialRefreshTicks / SeedPacket.cpp 1132-1146).
        // Skip that idle wait; the pick-up/planting below is the production path.
        rt.BattleCards[iceSlot].CooldownTicks = 0;
        var iceSelected = rt.SelectBattleCard(iceSlot);
        var iceCanPlace40 = iceSelected && rt.CanPlantSelectedAt(4, 0);
        var icePlanted = iceSelected && rt.TryPlantSelected(4, 0);
        if (!icePlanted)
        {
            GD.Print($"POOLICE plant diag selected={iceSelected} can40={iceCanPlace40} selectedCard={rt.SelectedCard} sun={rt.Sun} slot={iceSlot} card={(iceSlot >= 0 ? rt.BattleCards[iceSlot].SeedId : "-")} plantable={(iceSlot >= 0 ? rt.IsPlantableTerrain(4, 0).ToString() : "-")}");
            rt.CancelBattleSelection();
            foreach (var cell in new[] { (2, 1), (4, 4), (0, 0), (6, 5) })
            {
                if (rt.SelectBattleCard(iceSlot) && rt.TryPlantSelected(cell.Item1, cell.Item2)) { icePlanted = true; GD.Print($"POOLICE planted fallback cell={cell}"); break; }
                rt.CancelBattleSelection();
            }
        }
        PoolIceCheck("pool-ice: real ICE_SHROOM planted through SelectBattleCard + TryPlantSelected (production IceBlast actor; board not yet frozen)",
            icePlanted && rt.SelectedCard < 0 && rt.PlantsPlaced == 1 && rt.IceTrapCounter == 0,
            $"selected={iceSelected} can40={iceCanPlace40} planted={icePlanted} plants={rt.PlantsPlaced} boardIce={rt.IceTrapCounter} sun={rt.Sun} tick={rt.Tick}");
        if (!icePlanted) { FinishPoolIceV119SelfTest(); return; }
        IceBlastComponent? iceBlast = null;
        foreach (var snap in scene.SnapshotActors())
        {
            if (!snap.IsPlant) continue;
            if (scene.TryGetActorState(snap.Handle) is { } icePlant && icePlant.GetComponent<IceBlastComponent>() is { } iceComp)
            {
                iceBlast = iceComp;
                break;
            }
        }


        // The production IceBlastComponent sets Board.mIceTrapCounter=300 and HitIceTraps every
        // zombie when its 100-tick delay elapses.
        var detGuard = 0;
        while (rt.IceTrapCounter == 0 && detGuard++ < 400) rt.Step();
        var detTick = rt.Tick;
        var bIceAtBlast = b.IceTrapTicks;
        var bChillAtBlast = b.ChilledTicks;
        var bBlastOk = rt.IceTrapCounter > 0 && b.InPool && b.PoolHeight == PoolHeight.Normal &&
                       b.IceTrapTicks >= IceTrapRules.PoolFreezeTicks - 1 && b.IceTrapTicks <= IceTrapRules.PoolFreezeTicks &&
                       b.ChilledTicks >= IceTrapRules.TrapChillTicks - 1 && b.ChilledTicks <= IceTrapRules.TrapChillTicks &&
                       Math.Abs(b.ChillSpeedFactor - IceTrapRules.ChilledSpeedFactor) < 1e-6f && b.Health == bHealth0 - 20;
        PoolIceCheck("pool-ice: Ice-shroom normal in-pool freeze unchanged (HitIceTrap mInPool branch: IceTrapTicks=300, ApplyChill 2000 x0.4, 20 damage, still InPool)",
            bBlastOk,
            $"boardIce={rt.IceTrapCounter} detTick={detTick} b.inPool={b.InPool} b.poolHeight={b.PoolHeight} b.iceTrap={bIceAtBlast} b.chilled={bChillAtBlast} b.factor={b.ChillSpeedFactor} health={b.Health}/{bHealth0}");
        if (rt.IceTrapCounter <= 0) { FinishPoolIceV119SelfTest(); return; }

        // ---- A: a real Z_01 at X=700 (outside the <680 water-edge predicate) walks left while
        // the board countdown runs. The first tick its X drops below 680 is CheckForPool.
        var a = PoolIceSpawn(rt, "Z_01", 700f, 2);
        var aHealth0 = a?.Health ?? 0;
        var aFrozen0 = PoolIceCues("frozen");
        var aSplash0 = PoolIceCues("foley_zombiesplash");
        var aWater0 = PoolIceCues("plant_water");
        var edgeTick = -1;
        var edgeBoardAfter = -1;
        var edgeX = 0f;
        if (a != null)
            for (var i = 0; i < 400; i++)
            {
                rt.Step();
                if (a.X < 680f) { edgeTick = rt.Tick; edgeBoardAfter = rt.IceTrapCounter; edgeX = a.X; break; }
            }
        var edgeFrozenDelta = PoolIceCues("frozen") - aFrozen0;
        var edgeSplashDelta = PoolIceCues("foley_zombiesplash") - aSplash0;
        var edgeWaterDelta = PoolIceCues("plant_water") - aWater0;
        PoolIceCheck("pool-ice: water-edge frozen branch — InPool stays false, PoolHeight Normal, IceTrapTicks = current board remaining (not fixed 300), ChilledTicks=2000, factor 0.4, no splash/water foley, one frozen foley, no damage",
            a != null && edgeTick >= 0 && edgeBoardAfter > 0 && edgeBoardAfter < IceTrapRules.PoolFreezeTicks &&
            !a!.InPool && a.PoolHeight == PoolHeight.Normal &&
            a.IceTrapTicks == edgeBoardAfter + 1 && a.IceTrapTicks < IceTrapRules.PoolFreezeTicks &&
            a.ChilledTicks == IceTrapRules.TrapChillTicks &&
            Math.Abs(a.ChillSpeedFactor - IceTrapRules.ChilledSpeedFactor) < 1e-6f &&
            edgeFrozenDelta == 1 && edgeSplashDelta == 0 && edgeWaterDelta == 0 && a.Health == aHealth0,
            $"edgeTick={edgeTick} x={edgeX:F2} boardAfter={edgeBoardAfter} a.iceTrap={a?.IceTrapTicks} a.chilled={a?.ChilledTicks} a.factor={a?.ChillSpeedFactor} inPool={a?.InPool} poolHeight={a?.PoolHeight} frozenCue+={edgeFrozenDelta} splash+={edgeSplashDelta} water+={edgeWaterDelta} health={a?.Health}/{aHealth0}");
        if (a == null || edgeTick < 0) { FinishPoolIceV119SelfTest(); return; }

        // ---- While the zombie's own ice trap runs: immobilised at the edge, still outside the pool.
        var edgeFrozenCue = PoolIceCues("frozen");
        var edgeSplashCue = PoolIceCues("foley_zombiesplash");
        var stillAtEdge = true;
        var boardKeepsCounting = true;
        var boardStart = rt.IceTrapCounter;
        for (var i = 0; i < 20 && a.IceTrapTicks > 0; i++)
        {
            var beforeBoard = rt.IceTrapCounter;
            rt.Step();
            if (Math.Abs(a.X - edgeX) > 0.0001f || a.InPool || a.PoolHeight != PoolHeight.Normal) stillAtEdge = false;
            if (beforeBoard > 0 && rt.IceTrapCounter != beforeBoard - 1) boardKeepsCounting = false;
        }
        PoolIceCheck("pool-ice: while frozen at the edge the zombie is immobilised (X constant), still not InPool / PoolHeight Normal, and Board mIceTrapCounter counts down",
            stillAtEdge && boardKeepsCounting && a.ChilledTicks > 0 && rt.IceTrapCounter < boardStart &&
            PoolIceCues("frozen") == edgeFrozenCue && PoolIceCues("foley_zombiesplash") == edgeSplashCue,
            $"x={a.X:F2}/{edgeX:F2} inPool={a.InPool} poolHeight={a.PoolHeight} iceTrap={a.IceTrapTicks} board={rt.IceTrapCounter} still={stillAtEdge} boardDown={boardKeepsCounting} frozenCue+={PoolIceCues("frozen") - edgeFrozenCue} splashCue+={PoolIceCues("foley_zombiesplash") - edgeSplashCue}");

        // ---- The tick that decrements the zombie's trap to 0 runs the walker again; board is 0
        // then, so the normal entry branch (IN_TO_POOL + InPool + PoolSplash(true)) runs.
        var thawSplash0 = PoolIceCues("foley_zombiesplash");
        var thawFrozen0 = PoolIceCues("frozen");
        var thawGuard = 0;
        while (a.IceTrapTicks > 0 && thawGuard++ < 500) rt.Step();
        var thawSplashDelta = PoolIceCues("foley_zombiesplash") - thawSplash0;
        var thawFrozenDelta = PoolIceCues("frozen") - thawFrozen0;
        var enteredAfterThaw = a.IceTrapTicks == 0 && a.InPool && a.PoolHeight == PoolHeight.InToPool && rt.IceTrapCounter == 0;
        PoolIceCheck("pool-ice: after board/trap expiry the thawed chilled zombie takes the normal entry on the next actionable tick — InPool=true, PoolHeight InToPool, one splash foley, no extra frozen cue",
            enteredAfterThaw && thawSplashDelta == 1 && thawFrozenDelta == 0,
            $"iceTrap={a.IceTrapTicks} inPool={a.InPool} poolHeight={a.PoolHeight} board={rt.IceTrapCounter} splash+={thawSplashDelta} frozen+={thawFrozenDelta} x={a.X:F2}");

        var enterX = a.X;
        for (var i = 0; i < 45 && rt.Phase == LevelPhase.Battle; i++) rt.Step();
        PoolIceCheck("pool-ice: after the entry animation the zombie settles to PoolHeight Normal, stays InPool, keeps the 2000-tick chill (factor 0.4) and moves on in the pool",
            a.InPool && a.PoolHeight == PoolHeight.Normal && a.IsAlive && a.ChilledTicks > 0 && a.ChilledTicks < IceTrapRules.TrapChillTicks &&
            Math.Abs(a.ChillSpeedFactor - IceTrapRules.ChilledSpeedFactor) < 1e-6f && a.X < enterX - 0.01f,
            $"inPool={a.InPool} poolHeight={a.PoolHeight} x={a.X:F2}/{enterX:F2} chilled={a.ChilledTicks} factor={a.ChillSpeedFactor} board={rt.IceTrapCounter}");

        // ---- Control B: after its 300-tick freeze it resumes in-pool movement (no splash).
        var bBeforeX = b.X;
        var bThawSplash0 = PoolIceCues("foley_zombiesplash");
        var bGuard = 0;
        while (b.IceTrapTicks > 0 && bGuard++ < 500) rt.Step();
        var bAfterX = b.X;
        for (var i = 0; i < 12; i++) rt.Step();
        PoolIceCheck("pool-ice: in-pool control zombie thaws and keeps moving in the pool (InPool true, PoolHeight Normal, X resumes, no extra splash)",
            b.InPool && b.PoolHeight == PoolHeight.Normal && b.IsAlive && b.X < bAfterX - 0.01f &&
            PoolIceCues("foley_zombiesplash") == bThawSplash0,
            $"b.inPool={b.InPool} b.height={b.PoolHeight} b.x {bBeforeX:F2}->{bAfterX:F2}->{b.X:F2} trap={b.IceTrapTicks} board={rt.IceTrapCounter} splash+={PoolIceCues("foley_zombiesplash") - bThawSplash0}");

        // ---- Control C: no board freeze active (counter 0) — the same crossing enters the pool
        // normally with one splash and no chill/trap.
        var c = PoolIceSpawn(rt, "Z_01", 700f, 2);
        var cSplash0 = PoolIceCues("foley_zombiesplash");
        var cFrozen0 = PoolIceCues("frozen");
        var cEdge = -1;
        if (c != null)
            for (var i = 0; i < 400; i++)
            {
                rt.Step();
                if (c.X < 680f) { cEdge = rt.Tick; break; }
            }
        var cSplashDelta = PoolIceCues("foley_zombiesplash") - cSplash0;
        var cFrozenDelta = PoolIceCues("frozen") - cFrozen0;
        PoolIceCheck("pool-ice: without any board freeze the same water-edge crossing enters the pool normally — InPool=true, PoolHeight InToPool, no chill/trap, one splash foley, no frozen cue",
            c != null && cEdge >= 0 && rt.IceTrapCounter == 0 && c!.InPool && c.PoolHeight == PoolHeight.InToPool &&
            c.IceTrapTicks == 0 && c.ChilledTicks == 0 && cSplashDelta == 1 && cFrozenDelta == 0,
            $"edgeTick={cEdge} board={rt.IceTrapCounter} inPool={c?.InPool} height={c?.PoolHeight} iceTrap={c?.IceTrapTicks} chilled={c?.ChilledTicks} splash+={cSplashDelta} frozen+={cFrozenDelta}");
        if (c != null) for (var i = 0; i < 45; i++) rt.Step();
        PoolIceCheck("pool-ice: the unfrozen control settles to PoolHeight Normal while remaining InPool with no chill",
            c != null && c.InPool && c.PoolHeight == PoolHeight.Normal && c.ChilledTicks == 0,
            $"inPool={c?.InPool} height={c?.PoolHeight} x={c?.X:F2} chilled={c?.ChilledTicks}");

        // ---- v1.1.9 HitIceTrap freeze-duration bounds (CN_V2 Zombie::HitIceTrap 0x5323C0):
        // in-pool -> exactly 300 with no RNG draw; cold -> Rand(101)+300 = [300,400] INCLUSIVE;
        // fresh -> Rand(201)+400 = [400,600] INCLUSIVE. Before this fix the port gave 399/599.
        var host = rt.Bridge as IActorHost;
        PoolIceCheck("pool-ice: production ICE_SHROOM IceBlastComponent exposes source-inclusive freeze bounds (first 400..600, cold 300..400)",
            iceBlast != null && host != null && iceBlast.FirstFreezeMin == 400 && iceBlast.FirstFreezeMaxExclusive == 601 &&
            iceBlast.ColdFreezeMin == 300 && iceBlast.ColdFreezeMaxExclusive == 401,
            $"iceBlast={iceBlast != null} firstMin={iceBlast?.FirstFreezeMin} firstMaxExcl={iceBlast?.FirstFreezeMaxExclusive} coldMin={iceBlast?.ColdFreezeMin} coldMaxExcl={iceBlast?.ColdFreezeMaxExclusive}");
        if (iceBlast != null && host != null)
        {
            static uint PoolIceFindSeed(int min, int maxExclusive, int target)
            {
                for (uint seed = 1; seed < 1_000_000; seed++)
                    if (new Mt19937(seed).NextRange(min, maxExclusive) == target) return seed;
                return 0;
            }
            var seedFirstLo = PoolIceFindSeed(400, 601, 400);
            var seedFirstHi = PoolIceFindSeed(400, 601, 600);
            var seedColdLo = PoolIceFindSeed(300, 401, 300);
            var seedColdHi = PoolIceFindSeed(300, 401, 400);
            PoolIceCheck("pool-ice: deterministic seeds exist for both inclusive freeze bounds (Rand(201)=0/200, Rand(101)=0/100)",
                seedFirstLo != 0 && seedFirstHi != 0 && seedColdLo != 0 && seedColdHi != 0,
                $"seeds fresh400={seedFirstLo} fresh600={seedFirstHi} cold300={seedColdLo} cold400={seedColdHi}");

            var freshLo = PoolIceSpawn(rt, "Z_01", 400f, 0);
            if (freshLo != null)
            {
                var hp0 = freshLo.Health; var pool0 = freshLo.InPool; var chilled0 = freshLo.ChilledTicks;
                var bhLo = new NullActorHost(seedFirstLo);
                iceBlast.HitIceTrap(freshLo, bhLo);
                PoolIceCheck("pool-ice: fresh HitIceTrap lower bound = Rand(201) draw 0 -> 400 (was excluded before the fix)",
                    freshLo.IceTrapTicks == 400 && freshLo.ChilledTicks == 2000 && freshLo.Health == hp0 - 20 && !freshLo.InPool && !pool0 && chilled0 == 0,
                    $"seed={seedFirstLo} iceTrap={freshLo.IceTrapTicks} chilled={freshLo.ChilledTicks} hp={freshLo.Health}/{hp0} inPool={freshLo.InPool}");
            }
            var freshHi = PoolIceSpawn(rt, "Z_01", 400f, 0);
            if (freshHi != null)
            {
                var hp0 = freshHi.Health;
                var bhHi = new NullActorHost(seedFirstHi);
                iceBlast.HitIceTrap(freshHi, bhHi);
                PoolIceCheck("pool-ice: fresh HitIceTrap upper bound = Rand(201) draw 200 -> 600 (port used to top out at 599)",
                    freshHi.IceTrapTicks == 600 && freshHi.ChilledTicks == 2000 && freshHi.Health == hp0 - 20,
                    $"seed={seedFirstHi} iceTrap={freshHi.IceTrapTicks} chilled={freshHi.ChilledTicks} hp={freshHi.Health}/{hp0}");
            }
            var coldLo = PoolIceSpawn(rt, "Z_01", 400f, 0);
            if (coldLo != null)
            {
                coldLo.ChilledTicks = 1;
                var hp0 = coldLo.Health;
                var bhColdLo = new NullActorHost(seedColdLo);
                iceBlast.HitIceTrap(coldLo, bhColdLo);
                PoolIceCheck("pool-ice: cold HitIceTrap lower bound = Rand(101) draw 0 -> 300",
                    coldLo.IceTrapTicks == 300 && coldLo.ChilledTicks == 2000 && coldLo.Health == hp0 - 20,
                    $"seed={seedColdLo} iceTrap={coldLo.IceTrapTicks} chilled={coldLo.ChilledTicks} hp={coldLo.Health}/{hp0}");
            }
            var coldHi = PoolIceSpawn(rt, "Z_01", 400f, 0);
            if (coldHi != null)
            {
                coldHi.ChilledTicks = 1;
                var hp0 = coldHi.Health;
                var bhColdHi = new NullActorHost(seedColdHi);
                iceBlast.HitIceTrap(coldHi, bhColdHi);
                PoolIceCheck("pool-ice: cold HitIceTrap upper bound = Rand(101) draw 100 -> 400 (port used to top out at 399)",
                    coldHi.IceTrapTicks == 400 && coldHi.ChilledTicks == 2000 && coldHi.Health == hp0 - 20,
                    $"seed={seedColdHi} iceTrap={coldHi.IceTrapTicks} chilled={coldHi.ChilledTicks} hp={coldHi.Health}/{hp0}");
            }
            var inPool = PoolIceSpawn(rt, "Z_01", 400f, 3);
            if (inPool != null)
            {
                inPool.InPool = true; inPool.PoolHeight = PoolHeight.Normal;
                var hp0 = inPool.Health;
                var bhPool = new NullActorHost(seedFirstHi);
                var expectedNext = new Mt19937(seedFirstHi).NextUInt31();
                iceBlast.HitIceTrap(inPool, bhPool);
                var actualNext = bhPool.Rng.NextUInt31();
                PoolIceCheck("pool-ice: HitIceTrap mInPool branch is fixed 300 (not 400/600) and consumes no RandRangeInt draw",
                    inPool.IceTrapTicks == 300 && inPool.ChilledTicks == 2000 && inPool.Health == hp0 - 20 && inPool.InPool && actualNext == expectedNext,
                    $"seed={seedFirstHi} iceTrap={inPool.IceTrapTicks} chilled={inPool.ChilledTicks} hp={inPool.Health}/{hp0} inPool={inPool.InPool} rngNext={actualNext}/{expectedNext}");
            }
        }
        FinishPoolIceV119SelfTest();
    }
}
