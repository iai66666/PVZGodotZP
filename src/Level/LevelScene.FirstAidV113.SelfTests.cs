using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

/// <summary>v1.1.3 task v113-firstaid headless verification: pure 1051 rules, store purchase, and a
/// real 1-1 LevelRuntime fixture (chooser -> Battle, real cards/sun/health/damage) covering
/// purchase / threshold / same-type / bungee / Imitater both ways / PUMPKIN / ColumnLike / hover.
/// Windowed 1x screenshots are PENDING (user desktop test pause); nothing here claims them.</summary>
public partial class LevelScene
{
    private static Vector2 FirstAidCellMouse(int col, int row) =>
        new(BoardX + col * CellWidth + CellWidth * 0.5f, BoardY + row * CellHeight + CellHeight * 0.5f);

    private void RunFirstAidV113SelfTests()
    {
        // ---------------- pure rules ----------------
        var aid = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { ["FIRSTAID"] = 1 };
        Check("v1.1.3 V113-firstaid purchase key: StorePurchases[FIRSTAID]>0 only (null/empty/0 reject; key lookup case-insensitive)",
            FirstAidRules.IsPurchased(aid) &&
            FirstAidRules.IsPurchased(new Dictionary<string, int> { ["firstaid"] = 1 }) &&
            !FirstAidRules.IsPurchased(null) &&
            !FirstAidRules.IsPurchased(new Dictionary<string, int>()) &&
            !FirstAidRules.IsPurchased(new Dictionary<string, int> { ["FIRSTAID"] = 0 }) &&
            !FirstAidRules.IsPurchased(new Dictionary<string, int> { ["FIRST_AID"] = 1 }));
        Check("v1.1.3 V113-firstaid threshold: health < max*2/3 (int) - WALL_NUT/PUMPKIN 4000: 2665 yes/2666 no; TALL_NUT 8000: 5332 yes/5333 no; full health no",
            FirstAidRules.CanReplace(true, "WALL_NUT", "WALL_NUT", 2665, 4000, false) &&
            !FirstAidRules.CanReplace(true, "WALL_NUT", "WALL_NUT", 2666, 4000, false) &&
            FirstAidRules.CanReplace(true, "TALL_NUT", "TALL_NUT", 5332, 8000, false) &&
            !FirstAidRules.CanReplace(true, "TALL_NUT", "TALL_NUT", 5333, 8000, false) &&
            FirstAidRules.CanReplace(true, "PUMPKIN", "PUMPKIN", 2665, 4000, false) &&
            !FirstAidRules.CanReplace(true, "PUMPKIN", "PUMPKIN", 2666, 4000, false) &&
            FirstAidRules.CanReplace(true, "WALL_NUT", "WALL_NUT", 2664, 4000, false) &&
            !FirstAidRules.CanReplace(true, "WALL_NUT", "WALL_NUT", 4000, 4000, false));
        Check("v1.1.3 V113-firstaid rejects not purchased / different type / pumpkin mismatch / bungee grabbed / non-aid seed",
            !FirstAidRules.CanReplace(false, "WALL_NUT", "WALL_NUT", 1000, 4000, false) &&
            !FirstAidRules.CanReplace(true, "WALL_NUT", "TALL_NUT", 1000, 4000, false) &&
            !FirstAidRules.CanReplace(true, "TALL_NUT", "WALL_NUT", 1000, 4000, false) &&
            !FirstAidRules.CanReplace(true, "PUMPKIN", "WALL_NUT", 1000, 4000, false) &&
            !FirstAidRules.CanReplace(true, "WALL_NUT", "PUMPKIN", 1000, 4000, false) &&
            !FirstAidRules.CanReplace(true, "WALL_NUT", "WALL_NUT", 1000, 4000, true) &&
            !FirstAidRules.CanReplace(true, "PEASHOOTER", "PEASHOOTER", 100, 300, false) &&
            !FirstAidRules.CanReplace(true, "WALL_NUT", "WALL_NUT", 100, 0, false));

        // ---------------- store purchase (real StoreRules; same path as StoreScreen ConfirmPurchase) ----------------
        var catalog = StoreCatalog.LoadEmbedded();
        var storeState = new StoreState { Coins = 1000, AdventureFinished = true, Level = 50 };
        var firstAidItem = catalog.Find("FIRSTAID");
        var status = StoreRules.GetStatus(catalog, storeState, firstAidItem, 20000, false);
        var buy = StoreRules.ApplyPurchase(catalog, storeState, "FIRSTAID", 20000, 1, false);
        var buyAgain = StoreRules.ApplyPurchase(catalog, storeState, "FIRSTAID", 20000, 1, false);
        Check("v1.1.3 V113-firstaid store: 200-coin permanent FIRSTAID available after adventure; purchase writes Purchases[FIRSTAID]=1, deducts once, sold out after, not Unlocks",
            firstAidItem is { Kind: StoreItemKind.Permanent, Cost: 200 } &&
            firstAidItem.Availability?.RequiresFinished == true && status == StoreItemStatus.Available &&
            buy.Outcome == StorePurchaseOutcome.Purchased && buy.Cost == 200 && buy.StoredValue == 1 &&
            storeState.Coins == 800 && storeState.Purchases.TryGetValue("FIRSTAID", out var storedFirstAid) && storedFirstAid == 1 &&
            !storeState.Unlocks.Contains("FIRSTAID") &&
            buyAgain.Outcome == StorePurchaseOutcome.SoldOut && storeState.Coins == 800);

        var previousProfile = System.Environment.GetEnvironmentVariable("PVZ_PROFILE_PATH");
        var temp = Path.Combine(Path.GetTempPath(), $"pvz-firstaid-v113-{System.Environment.ProcessId}.json");
        var allUnlocks = _data.Plants.Select(p => p.Id).Append("SHOVEL").Distinct().ToList();
        try
        {
            System.Environment.SetEnvironmentVariable("PVZ_PROFILE_PATH", temp);
            try { if (File.Exists(temp)) File.Delete(temp); } catch { }
            var savedProfile = new UserProfile
            {
                Name = "FirstAidSelftest", Language = "en", Level = 50, AdventureFinished = true,
                Coins = storeState.Coins, Unlocks = allUnlocks.ToList(),
                StorePurchases = new Dictionary<string, int>(storeState.Purchases, StringComparer.OrdinalIgnoreCase),
            };
            UserProfileStore.Save(savedProfile);
            var reloaded = UserProfileStore.LoadOrCreate();
            Check("v1.1.3 V113-firstaid persisted profile: UserProfileStore round-trip keeps StorePurchases[FIRSTAID]=1 (not Unlocks); all test plants unlocked",
                reloaded.StorePurchases.TryGetValue("FIRSTAID", out var persistedAid) && persistedAid == 1 &&
                !reloaded.Unlocks.Contains("FIRSTAID") && FirstAidRules.IsPurchased(reloaded.StorePurchases) &&
                reloaded.Unlocks.Contains("WALL_NUT") && reloaded.Unlocks.Contains("TALL_NUT") &&
                reloaded.Unlocks.Contains("PUMPKIN") && reloaded.Unlocks.Contains("IMITATER"));

            if (_definition.Id != "1-1" || _bridge is not IActorCombatBridge combat || _bridge is not ActorSceneBridge liveBridge)
            {
                Check("v1.1.3 V113-firstaid runtime fixture: 1-1 headless ActorSceneBridge available", false);
                return;
            }

            void WriteProfile(bool purchased)
            {
                var json = new Dictionary<string, object?>
                {
                    ["Name"] = "FirstAidSelftest", ["Language"] = "en", ["Level"] = 50,
                    ["Unlocks"] = allUnlocks, ["AdventureFinished"] = true, ["Purchases"] = 0,
                    ["StorePurchases"] = purchased
                        ? new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { ["FIRSTAID"] = 1 }
                        : new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase),
                };
                File.WriteAllText(temp, JsonSerializer.Serialize(json));
            }

            bool GrantSun(int target)
            {
                var guard = 0;
                while (_runtime.Sun < target && guard++ < 80)
                {
                    _runtime.SpawnSun(1000, 40f, 300f);
                    _runtime.CollectSunAt(new Vector2(40f, 300f));
                    for (var i = 0; i < 30; i++) _runtime.Step();
                }
                return _runtime.Sun >= target;
            }

            bool BuildBattle(bool purchased, string imitaterTarget)
            {
                WriteProfile(purchased);
                _chooserSelection.Clear();
                _pendingResume = null;
                _chooserPolicyOverride = "";
                RebuildActorsAndRuntime();
                _runtime.SeekTo(_runtime.IntroEndTick);
                SettleChooserForTest();
                if (_runtime.Phase != LevelPhase.Chooser)
                {
                    GD.Print($"LEVEL firstaid fixture: no chooser phase={_runtime.Phase}");
                    return false;
                }
                _runtime.ConfirmChooser(new[] { "WALL_NUT", "TALL_NUT", "PUMPKIN", "IMITATER", "PEASHOOTER" }, imitaterTarget);
                var guard = 0;
                while (_runtime.Phase != LevelPhase.Battle && guard++ < 200000) _runtime.Step();
                if (_runtime.Phase != LevelPhase.Battle)
                {
                    GD.Print($"LEVEL firstaid fixture: no battle phase={_runtime.Phase}");
                    return false;
                }
                if (!GrantSun(5000)) { GD.Print($"LEVEL firstaid fixture: sun={_runtime.Sun}"); return false; }
                foreach (var card in _runtime.BattleCards) card.CooldownTicks = 0;
                return true;
            }

            int SlotOf(string seed) => _runtime.BattleCards.ToList()
                .FindIndex(c => string.Equals(c.SeedId, seed, StringComparison.OrdinalIgnoreCase));
            bool SelectCard(string seed)
            {
                var slot = SlotOf(seed);
                if (slot < 0) return false;
                _runtime.BattleCards[slot].CooldownTicks = 0;
                _runtime.CancelBattleSelection(false);
                return _runtime.SelectBattleCard(slot);
            }
            ActorSnapshot? FindPlantAt(int col, int row, bool pumpkinSlot)
            {
                var x = (float)BoardGeometry.GridToPixelX(col);
                foreach (var s in combat.SnapshotActors())
                {
                    if (!s.IsPlant || !s.IsAlive || s.Row != row || MathF.Abs(s.X - x) >= 30f) continue;
                    if (s.IsPumpkinPlant != pumpkinSlot || s.IsBasePlant) continue;
                    return s;
                }
                return null;
            }
            bool Alive(int handle) =>
                combat.SnapshotActors().Any(s => s.Handle == handle && s.IsPlant && s.IsAlive);
            bool PlantFresh(string seed, int col, int row, out ActorSnapshot? planted, bool pumpkinSlot = false)
            {
                planted = null;
                var slot = SlotOf(seed);
                if (slot < 0) return false;
                if (!SelectCard(seed)) return false;
                var can = _runtime.CanPlantSelectedAt(col, row);
                _runtime.CancelBattleSelection(false);
                if (!can || !_runtime.TryPlant(slot, col, row)) return false;
                planted = FindPlantAt(col, row, pumpkinSlot);
                return planted is not null;
            }
            bool Damage(int handle, int amount)
            {
                // ApplyDamageToActor returns whether the target died, not whether damage applied.
                combat.ApplyDamageToActor(handle, amount, DamageKind.Normal);
                return true;
            }
            bool HoverHandle(string seed, int col, int row, int expectedHandle)
            {
                if (!SelectCard(seed)) return false;
                UpdatePlantCursorPreview(FirstAidCellMouse(col, row));
                var got = _firstAidHoverHandle;
                _runtime.CancelBattleSelection(false);
                UpdatePlantCursorPreview(FirstAidCellMouse(col, row));
                return got == expectedHandle && _firstAidHoverHandle == 0;
            }
            bool WaitMorph(int col, int row, out ActorSnapshot? morphed)
            {
                morphed = null;
                for (var i = 0; i < 900; i++)
                {
                    _runtime.Step();
                    var candidate = FindPlantAt(col, row, false);
                    if (candidate is not { } found) continue;
                    var state = liveBridge.TryGetActorState(found.Handle);
                    if (state is { IsImitaterCopy: true } && !string.IsNullOrEmpty(state.ImitaterTargetId))
                    {
                        morphed = found;
                        return true;
                    }
                }
                return false;
            }

            // ================= fixture 1: FIRSTAID purchased, Imitater target WALL_NUT =================
            var built = BuildBattle(true, "WALL_NUT");
            var fixtureOk = built && _runtime.FirstAidPurchased &&
                new[] { "WALL_NUT", "TALL_NUT", "PUMPKIN", "IMITATER", "PEASHOOTER" }.All(s => SlotOf(s) >= 0) &&
                _runtime.BattleCards.First(c => c.SeedId == "IMITATER").ImitaterTargetId == "WALL_NUT";
            Check("v1.1.3 V113-firstaid runtime fixture: real 1-1 runtime reads FIRSTAID from profile.StorePurchases (not Unlocks), Battle cards + IMITATER->WALL_NUT", fixtureOk);
            if (built)
            {
                // --- WALL_NUT happy path: damaged -> CanPlant/OK + hover + replace once ---
                var plantedNut = PlantFresh("WALL_NUT", 0, 2, out var nut0);
                var damaged = plantedNut && nut0 is { } n0 && n0.Health == 4000 && Damage(n0.Handle, 1335);
                var nutAfterDamage = plantedNut ? FindPlantAt(0, 2, false) : null;
                var hoverNut = damaged && HoverHandle("WALL_NUT", 0, 2, nutAfterDamage?.Handle ?? -1);
                var nutSlot = SlotOf("WALL_NUT");
                var nutCard = nutSlot >= 0 ? _runtime.BattleCards[nutSlot] : null;
                var nutSunBefore = _runtime.Sun;
                var nutCost = nutCard is null ? -1 : _runtime.GetPlantingCost(nutCard);
                var nutRecharge = nutCard?.RechargeTicks ?? -1;
                var nutPicked = nutSlot >= 0 && SelectCard("WALL_NUT");
                var nutCan = nutPicked && _runtime.CanPlantSelectedAt(0, 2);
                var nutTry = nutCan && _runtime.TryPlant(nutSlot, 0, 2);
                var newNut = nutTry ? FindPlantAt(0, 2, false) : null;
                var newNutState = newNut is { } nn ? liveBridge.TryGetActorState(nn.Handle) : null;
                Check("v1.1.3 V113-firstaid WALL_NUT damaged(2665<2666): hover handle=old, CanPlant OK; replace kills old, spawns full-health 4000, one sun/card/cooldown",
                    plantedNut && damaged && nutAfterDamage is { Health: 2665 } && hoverNut && nutPicked && nutCan && nutTry &&
                    nut0 is { } oldNut && !Alive(oldNut.Handle) &&
                    newNut is { ActorId: "P_04", Health: 4000 } && newNutState is { MaxHealth: 4000, IsImitaterCopy: false } &&
                    nutCard is not null && _runtime.Sun == nutSunBefore - nutCost && nutCost == 50 &&
                    nutCard.CooldownTicks == nutRecharge && nutRecharge > 0);
                UpdatePlantCursorPreview(FirstAidCellMouse(0, 2));
                Check("v1.1.3 V113-firstaid after replace: held-card hover cleared (old handle dead, _firstAidHoverHandle=0)", _firstAidHoverHandle == 0);

                // --- threshold boundary: 2666 rejected, 2665 accepted; healthy 4000 rejected ---
                var plantedThr = PlantFresh("WALL_NUT", 1, 2, out var thr0);
                var thrHealthy = plantedThr && thr0 is { } t0 && Damage(t0.Handle, 1334);
                var thrAfter1334 = plantedThr ? FindPlantAt(1, 2, false) : null;
                var thrSelect = SelectCard("WALL_NUT");
                var thrCanAt2666 = thrSelect && _runtime.CanPlantSelectedAt(1, 2);
                _runtime.CancelBattleSelection(false);
                var thrHoverAt2666 = HoverHandle("WALL_NUT", 1, 2, 0);
                var thrSunBefore = _runtime.Sun;
                var thrTryReject = _runtime.TryPlant(SlotOf("WALL_NUT"), 1, 2);
                var thrAfterReject = plantedThr ? FindPlantAt(1, 2, false) : null;
                var thrLower = plantedThr && thr0 is { } t0b && Damage(t0b.Handle, 1);
                var thrAfter1335 = plantedThr ? FindPlantAt(1, 2, false) : null;
                var thrSelect2 = SelectCard("WALL_NUT");
                var thrCanAt2665 = thrSelect2 && _runtime.CanPlantSelectedAt(1, 2);
                _runtime.CancelBattleSelection(false);
                var thrHoverAt2665 = HoverHandle("WALL_NUT", 1, 2, thrAfter1335?.Handle ?? -1);
                Check("v1.1.3 V113-firstaid threshold runtime: health 2666 (==max*2/3) rejected/no hover/TryPlant false/sun unchanged; 2665 (<2/3) OK + hover",
                    plantedThr && thrHealthy && thrAfter1334 is { Health: 2666 } && thrSelect && !thrCanAt2666 && thrHoverAt2666 &&
                    !thrTryReject && _runtime.Sun == thrSunBefore && thrAfterReject is { Health: 2666 } &&
                    thrLower && thrAfter1335 is { Health: 2665 } && thrCanAt2665 && thrHoverAt2665);

                // --- different type rejected, same type accepted (both directions) ---
                var plantedWall2 = PlantFresh("WALL_NUT", 2, 2, out var wall2);
                var dmgWall2 = plantedWall2 && wall2 is { } w2 && Damage(w2.Handle, 1335);
                var plantedTall3 = PlantFresh("TALL_NUT", 3, 2, out var tall3);
                var dmgTall3 = plantedTall3 && tall3 is { } tl3 && Damage(tl3.Handle, 3000);
                var wallAfter = FindPlantAt(2, 2, false);
                var tallAfter = FindPlantAt(3, 2, false);
                var crossA = SelectCard("TALL_NUT") && !_runtime.CanPlantSelectedAt(2, 2);
                _runtime.CancelBattleSelection(false);
                var crossB = SelectCard("WALL_NUT") && !_runtime.CanPlantSelectedAt(3, 2);
                _runtime.CancelBattleSelection(false);
                var crossHoverA = HoverHandle("TALL_NUT", 2, 2, 0);
                var crossHoverB = HoverHandle("WALL_NUT", 3, 2, 0);
                var sameTall = SelectCard("TALL_NUT") && _runtime.CanPlantSelectedAt(3, 2);
                _runtime.CancelBattleSelection(false);
                var sameWall = SelectCard("WALL_NUT") && _runtime.CanPlantSelectedAt(2, 2);
                _runtime.CancelBattleSelection(false);
                Check("v1.1.3 V113-firstaid different type rejected (WALL_NUT card on TALL_NUT and vice versa, no hover); same type OK",
                    plantedWall2 && plantedTall3 && dmgWall2 && dmgTall3 && wallAfter is { Health: 2665 } && tallAfter is { Health: 5000 } &&
                    crossA && crossB && crossHoverA && crossHoverB && sameTall && sameWall);

                // --- bungee grabbed rejects, cleared accepts ---
                var plantedBb = PlantFresh("WALL_NUT", 4, 2, out var bb0);
                var dmgBb = plantedBb && bb0 is { } b0 && Damage(b0.Handle, 1335);
                var bbState = bb0 is { } bs ? liveBridge.TryGetActorState(bs.Handle) : null;
                if (bbState is not null) bbState.OnBungeeState = BungeeComponent.GettingGrabbed;
                var bungeeSel = SelectCard("WALL_NUT");
                var bungeeCan = bungeeSel && _runtime.CanPlantSelectedAt(4, 2);
                _runtime.CancelBattleSelection(false);
                var bungeeHover = HoverHandle("WALL_NUT", 4, 2, 0);
                if (bbState is not null) bbState.OnBungeeState = 0;
                var bungeeClearedSel = SelectCard("WALL_NUT");
                var bungeeClearedCan = bungeeClearedSel && _runtime.CanPlantSelectedAt(4, 2);
                _runtime.CancelBattleSelection(false);
                var bungeeClearedHover = HoverHandle("WALL_NUT", 4, 2, bb0?.Handle ?? -1);
                Check("v1.1.3 V113-firstaid bungee grabbed: damaged same-type rejected + no hover; not grabbed -> OK + hover",
                    plantedBb && dmgBb && bb0 is not null && bbState is not null && !bungeeCan && bungeeHover &&
                    bungeeClearedCan && bungeeClearedHover);

                // --- healthy normal: rejected without any damage ---
                var plantedHealthy = PlantFresh("WALL_NUT", 8, 2, out var healthy0);
                var healthySel = SelectCard("WALL_NUT");
                var healthyCan = healthySel && _runtime.CanPlantSelectedAt(8, 2);
                _runtime.CancelBattleSelection(false);
                var healthyHover = HoverHandle("WALL_NUT", 8, 2, 0);
                Check("v1.1.3 V113-firstaid healthy WALL_NUT (4000/4000) not replaceable and no hover",
                    plantedHealthy && healthy0 is { Health: 4000 } && !healthyCan && healthyHover);

                // --- Imitater -> WALL_NUT on a damaged normal WALL_NUT; morph; then normal WALL_NUT on the copied plant ---
                var plantedTarget = PlantFresh("WALL_NUT", 5, 2, out var target0);
                var dmgTarget = plantedTarget && target0 is { } tg0 && Damage(tg0.Handle, 1335);
                var targetSnap = FindPlantAt(5, 2, false);
                var imitSel = SlotOf("IMITATER");
                var imitCard = imitSel >= 0 ? _runtime.BattleCards[imitSel] : null;
                var imitSunBefore = _runtime.Sun;
                var imitCost = imitCard is null ? -1 : _runtime.GetPlantingCost(imitCard);
                var imitRecharge = imitCard?.RechargeTicks ?? -1;
                var imitPicked = SelectCard("IMITATER");
                if (imitPicked) UpdatePlantCursorPreview(FirstAidCellMouse(5, 2));
                var imitCan = imitPicked && _runtime.CanPlantSelectedAt(5, 2);
                var imitHover = _firstAidHoverHandle == (targetSnap?.Handle ?? -1);
                var imitTry = imitPicked && _runtime.TryPlant(imitSel, 5, 2);
                var imitSunAfterTry = _runtime.Sun;
                var imitCooldownAfterTry = imitCard?.CooldownTicks ?? -1;
                var preMorph = imitTry ? FindPlantAt(5, 2, false) : null;
                var preMorphState = preMorph is { } pm ? liveBridge.TryGetActorState(pm.Handle) : null;
                // Before the morph completes the Imitater template is mSeedType=SEED_IMITATER (1051 Plant.cpp 109).
                var preMorphCanNormal = SelectCard("WALL_NUT") && !_runtime.CanPlantSelectedAt(5, 2);
                _runtime.CancelBattleSelection(false);
                var preHoverNormal = HoverHandle("WALL_NUT", 5, 2, 0);
                var morphed = WaitMorph(5, 2, out var copyNut);
                var copyState = copyNut is { } cn ? liveBridge.TryGetActorState(cn.Handle) : null;
                Check("v1.1.3 V113-firstaid Imitater(WALL_NUT) on damaged WALL_NUT: CanPlant/hover OK, replaces old, spawns template that morphs to imitated P_04 full 4000; template not replaceable before morph",
                    plantedTarget && dmgTarget && targetSnap is { Health: 2665 } && imitPicked && imitCan && imitHover && imitTry &&
                    target0 is { } oldTarget && !Alive(oldTarget.Handle) &&
                    preMorph is { ActorId: "P_49" } && preMorphState is { IsImitaterCopy: false } && preMorphCanNormal && preHoverNormal &&
                    morphed && copyNut is { ActorId: "P_04", Health: 4000 } && copyState is { IsImitaterCopy: true, MaxHealth: 4000 } &&
                    copyState.ImitaterTargetId == "WALL_NUT" && imitCard is not null && imitSunAfterTry == imitSunBefore - imitCost &&
                    imitCost == 50 && imitCooldownAfterTry == imitRecharge);
                var copyDmg = copyNut is { } copyRef && Damage(copyRef.Handle, 1500);
                var copyAfterDmg = FindPlantAt(5, 2, false);
                var normalOnCopySel = SelectCard("WALL_NUT");
                if (normalOnCopySel) UpdatePlantCursorPreview(FirstAidCellMouse(5, 2));
                var normalOnCopyCan = normalOnCopySel && _runtime.CanPlantSelectedAt(5, 2);
                var normalOnCopyHover = _firstAidHoverHandle == (copyAfterDmg?.Handle ?? -1);
                var normalOnCopyTry = _runtime.TryPlant(SlotOf("WALL_NUT"), 5, 2);
                var normalReplacement = normalOnCopyTry ? FindPlantAt(5, 2, false) : null;
                var normalReplacementState = normalReplacement is { } nr ? liveBridge.TryGetActorState(nr.Handle) : null;
                Check("v1.1.3 V113-firstaid normal WALL_NUT on damaged imitated WALL_NUT (morphed mSeedType=WALL_NUT): CanPlant/hover OK, replaces with normal full 4000",
                    copyDmg && copyAfterDmg is { Health: 2500 } && normalOnCopySel && normalOnCopyCan && normalOnCopyHover && normalOnCopyTry &&
                    copyNut is { } copyOld && !Alive(copyOld.Handle) &&
                    normalReplacement is { ActorId: "P_04", Health: 4000 } && normalReplacementState is { IsImitaterCopy: false, MaxHealth: 4000 });

                // --- PUMPKIN replacement + WALL_NUT inside a shell ---
                var shellNut = PlantFresh("WALL_NUT", 7, 2, out var shellNut0);
                ActorSnapshot? shell0 = null;
                var shellPlanted = shellNut && PlantFresh("PUMPKIN", 7, 2, out shell0, pumpkinSlot: true);
                var shellDmg = shellPlanted && shell0 is { } sh0 && Damage(sh0.Handle, 1335);
                var shellAfterDmg = shellPlanted ? FindPlantAt(7, 2, true) : null;
                var nutInsideBefore = FindPlantAt(7, 2, false);
                var shellHover = HoverHandle("PUMPKIN", 7, 2, shellAfterDmg?.Handle ?? -1);
                var shellSel = SelectCard("PUMPKIN");
                var shellCan = shellSel && _runtime.CanPlantSelectedAt(7, 2);
                var shellSunBefore = _runtime.Sun;
                var shellCost = shellSel ? _runtime.GetPlantingCost(_runtime.BattleCards[SlotOf("PUMPKIN")]) : -1;
                var shellTry = shellCan && _runtime.TryPlant(SlotOf("PUMPKIN"), 7, 2);
                var shellSunAfterReplace = _runtime.Sun;
                var newShell = shellTry ? FindPlantAt(7, 2, true) : null;
                var newShellState = newShell is { } ns2 ? liveBridge.TryGetActorState(ns2.Handle) : null;
                var nutInsideAfter = FindPlantAt(7, 2, false);
                var insideDmg = nutInsideBefore is { } nib && Damage(nib.Handle, 1335);
                var nutInsideAfterDmg = FindPlantAt(7, 2, false);
                var nutInsideHover = HoverHandle("WALL_NUT", 7, 2, nutInsideAfterDmg?.Handle ?? -1);
                var insideSel = SelectCard("WALL_NUT");
                var insideCan = insideSel && _runtime.CanPlantSelectedAt(7, 2);
                var insideTry = insideCan && _runtime.TryPlant(SlotOf("WALL_NUT"), 7, 2);
                var insideSunAfterReplace = _runtime.Sun;
                var newInside = insideTry ? FindPlantAt(7, 2, false) : null;
                var shellStill = FindPlantAt(7, 2, true);
                Check("v1.1.3 V113-firstaid PUMPKIN damaged replaces itself (old dead, full 4000, one 125 sun/card/cooldown) and the normal plant inside survives; WALL_NUT inside the shell replaces the normal slot only",
                    shellNut && shellPlanted && shellDmg && shellAfterDmg is { Health: 2665 } && nutInsideBefore is not null && shellHover && shellCan && shellTry &&
                    shell0 is { } oldShell && !Alive(oldShell.Handle) && newShell is { ActorId: "P_31", Health: 4000 } && newShellState is { MaxHealth: 4000 } &&
                    shellSunAfterReplace == shellSunBefore - shellCost && shellCost == 125 &&
                    nutInsideAfter is not null &&
                    nutInsideHover && insideCan && insideDmg && insideTry &&
                    nutInsideBefore is { } oldInside && !Alive(oldInside.Handle) && newInside is { ActorId: "P_04", Health: 4000 } &&
                    insideSunAfterReplace == shellSunAfterReplace - 50 && _runtime.Sun == insideSunAfterReplace &&
                    shellStill is { Health: 4000 } && shellStill.Value.Handle == (newShell?.Handle ?? -2));
            }

            // ================= fixture 2: FIRSTAID purchased, Imitater target TALL_NUT =================
            var builtTall = BuildBattle(true, "TALL_NUT");
            if (builtTall)
            {
                var plantedTall = PlantFresh("TALL_NUT", 0, 2, out var tall0);
                var dmgTall = plantedTall && tall0 is { } tt0 && Damage(tt0.Handle, 3000);
                var tallSnap = FindPlantAt(0, 2, false);
                var tallImitHover = HoverHandle("IMITATER", 0, 2, tallSnap?.Handle ?? -1);
                var tallImitSel = SelectCard("IMITATER");
                var tallImitCan = tallImitSel && _runtime.CanPlantSelectedAt(0, 2);
                var tallSunBefore = _runtime.Sun;
                var tallCost = tallImitSel ? _runtime.GetPlantingCost(_runtime.BattleCards[SlotOf("IMITATER")]) : -1;
                var tallRecharge = tallImitSel ? _runtime.BattleCards[SlotOf("IMITATER")].RechargeTicks : -1;
                var tallImitTry = tallImitCan && _runtime.TryPlant(SlotOf("IMITATER"), 0, 2);
                var tallSunAfterTry = _runtime.Sun;
                var tallCooldownAfterTry = tallImitSel ? _runtime.BattleCards[SlotOf("IMITATER")].CooldownTicks : -1;
                var tallMorph = tallImitTry && WaitMorph(0, 2, out _);
                var tallCopySnap = tallMorph ? FindPlantAt(0, 2, false) : null;
                var tallCopyState = tallCopySnap is { } tc ? liveBridge.TryGetActorState(tc.Handle) : null;
                var tallCopyDmg = tallCopySnap is { } tcr && Damage(tcr.Handle, 3000);
                var tallCopyAfter = FindPlantAt(0, 2, false);
                var tallOnCopySel = SelectCard("TALL_NUT");
                if (tallOnCopySel) UpdatePlantCursorPreview(FirstAidCellMouse(0, 2));
                var tallOnCopyCan = tallOnCopySel && _runtime.CanPlantSelectedAt(0, 2);
                var tallOnCopyHover = _firstAidHoverHandle == (tallCopyAfter?.Handle ?? -1);
                var tallOnCopyTry = _runtime.TryPlant(SlotOf("TALL_NUT"), 0, 2);
                var tallFinal = tallOnCopyTry ? FindPlantAt(0, 2, false) : null;
                var tallFinalState = tallFinal is { } tf ? liveBridge.TryGetActorState(tf.Handle) : null;
                Check("v1.1.3 V113-firstaid TALL_NUT + Imitater(TALL_NUT): target effective type works both ways (imitater copy full 8000 -> normal TALL_NUT replaces it full 8000), one 125 sun",
                    plantedTall && dmgTall && tallSnap is { Health: 5000 } && tallImitHover && tallImitSel && tallImitCan && tallImitTry &&
                    tall0 is { } tallOld && !Alive(tallOld.Handle) && tallSunAfterTry == tallSunBefore - tallCost && tallCost == 125 && tallCooldownAfterTry == tallRecharge &&
                    tallMorph && tallCopySnap is { ActorId: "P_24", Health: 8000 } && tallCopyState is { IsImitaterCopy: true, MaxHealth: 8000 } &&
                    tallCopyState.ImitaterTargetId == "TALL_NUT" && tallCopyDmg && tallCopyAfter is { Health: 5000 } &&
                    tallOnCopySel && tallOnCopyCan && tallOnCopyHover && tallOnCopyTry &&
                    tallCopySnap is { } tallCopyOld && !Alive(tallCopyOld.Handle) &&
                    tallFinal is { ActorId: "P_24", Health: 8000 } && tallFinalState is { IsImitaterCopy: false, MaxHealth: 8000 });
            }
            else
            {
                Check("v1.1.3 V113-firstaid runtime fixture Imitater->TALL_NUT", false);
            }

            // ================= fixture 3: FIRSTAID NOT purchased =================
            var builtNo = BuildBattle(false, "WALL_NUT");
            if (builtNo)
            {
                var noNut = PlantFresh("WALL_NUT", 0, 2, out var noNut0);
                var noNutDmg = noNut && noNut0 is { } nn0 && Damage(nn0.Handle, 1335);
                var noNutAfter = FindPlantAt(0, 2, false);
                var noSel = SelectCard("WALL_NUT");
                var noCan = noSel && _runtime.CanPlantSelectedAt(0, 2);
                _runtime.CancelBattleSelection(false);
                var noHover = HoverHandle("WALL_NUT", 0, 2, 0);
                var noSunBefore = _runtime.Sun;
                var noTry = _runtime.TryPlant(SlotOf("WALL_NUT"), 0, 2);
                var noSunAfterReject = _runtime.Sun;
                var noStill = FindPlantAt(0, 2, false);
                var noPumpkin = PlantFresh("PUMPKIN", 1, 2, out var noPumpkin0, pumpkinSlot: true);
                var noSunAfterPumpkinPlant = _runtime.Sun;
                var noPumpkinDmg = noPumpkin && noPumpkin0 is { } np0 && Damage(np0.Handle, 1335);
                var noPumpkinSel = SelectCard("PUMPKIN");
                var noPumpkinCan = noPumpkinSel && _runtime.CanPlantSelectedAt(1, 2);
                _runtime.CancelBattleSelection(false);
                var noPumpkinHover = HoverHandle("PUMPKIN", 1, 2, 0);
                var noPumpkinTry = _runtime.TryPlant(SlotOf("PUMPKIN"), 1, 2);
                var noPumpkinStill = FindPlantAt(1, 2, true);
                Check("v1.1.3 V113-firstaid NOT purchased: damaged WALL_NUT/PUMPKIN CanPlant false, no hover, TryPlant false, sun/card/plant unchanged; _runtime.FirstAidPurchased=false",
                    builtNo && !_runtime.FirstAidPurchased && noNut && noNutDmg && noNutAfter is { Health: 2665 } &&
                    noSel && !noCan && noHover && !noTry && noSunAfterReject == noSunBefore && noStill is { Health: 2665 } &&
                    noPumpkin && noPumpkinDmg && noPumpkinSel && !noPumpkinCan && noPumpkinHover && !noPumpkinTry &&
                    noPumpkin0 is { } noOldPumpkin && noPumpkinStill is { Health: 2665 } && noPumpkinStill.Value.Handle == noOldPumpkin.Handle &&
                    _runtime.Sun == noSunAfterPumpkinPlant && noStill is { } noStillRef && noStillRef.Handle == (noNut0?.Handle ?? -1));
            }
            else
            {
                Check("v1.1.3 V113-firstaid runtime fixture not-purchased", false);
            }

            // ================= fixture 4: ColumnLike + Imitater effective target (real runtime loop) =================
            // 1-1 is the one-row tutorial lawn. For this test only, widen the runtime definition to a
            // five-row sod lawn and enable ColumnLike; restore immediately after the test.
            var savedPlayableRows = _definition.Terrain.PlayableRows;
            var savedUnsoddedRows = _definition.Lawn?.UnsoddedRows;
            var savedSodRows = _definition.Lawn?.SodRows;
            var savedColumnLike = _definition.ColumnLike;
            try
            {
                if (_definition.Lawn is { } lawnDef)
                {
                    var template = lawnDef.SodRows.FirstOrDefault();
                    lawnDef.UnsoddedRows = new List<int>();
                    lawnDef.SodRows = Enumerable.Range(0, 5).Select(r => new LevelSodRowDefinition
                    {
                        Row = r, Static = true, Texture = template?.Texture ?? "sod1row_masked.png",
                        X = template?.X ?? 19, Y = (template?.Y ?? 265) + (r - 2) * 100,
                        Width = template?.Width ?? 771, Height = template?.Height ?? 127,
                    }).ToList();
                }
                _definition.Terrain.PlayableRows = new List<int> { 0, 1, 2, 3, 4 };
                _definition.ColumnLike = null;
                _plan = LevelInterpreter.Interpret(_definition, _data);
                var builtColumn = BuildBattle(true, "WALL_NUT");
                if (builtColumn)
                {
                    var c1 = PlantFresh("WALL_NUT", 7, 1, out var cr1);
                    var c2 = PlantFresh("WALL_NUT", 7, 2, out var cr2);
                    var c3 = PlantFresh("WALL_NUT", 7, 3, out var cr3);
                    var cd1 = c1 && cr1 is { } cr1v && Damage(cr1v.Handle, 1335);
                    var cd2 = c2 && cr2 is { } cr2v && Damage(cr2v.Handle, 1335);
                    // ColumnLike must only be enabled for the replacement click: while enabled, an empty
                    // column is filled in every row by the first planting (1051 3974-3998).
                    _definition.ColumnLike = new LevelColumnLikeDefinition { Enabled = true, InterWaveCountdownTicks = 750 };
                    var colSunBefore = _runtime.Sun;
                    var colSlot = SlotOf("IMITATER");
                    var colCard = colSlot >= 0 ? _runtime.BattleCards[colSlot] : null;
                    var colCost = colCard is null ? -1 : _runtime.GetPlantingCost(colCard);
                    var colRecharge = colCard?.RechargeTicks ?? -1;
                    var colSel = SelectCard("IMITATER");
                    if (colSel) UpdatePlantCursorPreview(FirstAidCellMouse(7, 2));
                    var colHover = _firstAidHoverHandle == (cr2?.Handle ?? -1);
                    var colCan = colSel && _runtime.CanPlantSelectedAt(7, 2);
                    var colTry = colCan && _runtime.TryPlant(colSlot, 7, 2);
                    var colSunAfterTry = _runtime.Sun;
                    var colCooldownAfterTry = colCard?.CooldownTicks ?? -1;
                    var colNew1 = colTry ? FindPlantAt(7, 1, false) : null;
                    var colNew2 = colTry ? FindPlantAt(7, 2, false) : null;
                    var colHealthy = FindPlantAt(7, 3, false);
                    var colPreOk = colNew1 is { ActorId: "P_49" } && colNew2 is { ActorId: "P_49" } &&
                        colHealthy is { Health: 4000 } && colHealthy.Value.Handle == (cr3?.Handle ?? -1);
                    var colMorph1 = colNew1 is not null && WaitMorph(7, 1, out _);
                    var colCopy1 = colMorph1 ? FindPlantAt(7, 1, false) : null;
                    var colMorph2 = colNew2 is not null && WaitMorph(7, 2, out _);
                    var colCopy2 = colMorph2 ? FindPlantAt(7, 2, false) : null;
                    var colCopy1State = colCopy1 is { } cc1 ? liveBridge.TryGetActorState(cc1.Handle) : null;
                    var colCopy2State = colCopy2 is { } cc2 ? liveBridge.TryGetActorState(cc2.Handle) : null;
                    Check("v1.1.3 V113-firstaid ColumnLike + Imitater(WALL_NUT): effective target type replaces the damaged same-type normal plant in the clicked row AND same column other rows; healthy row skipped; one sun/card/cooldown",
                        c1 && c2 && c3 && cd1 && cd2 && colCard is not null && _runtime.ColumnLikeActive && colSel && colHover && colCan && colTry &&
                        cr1 is { } cr1old && !Alive(cr1old.Handle) && cr2 is { } cr2old && !Alive(cr2old.Handle) &&
                        colPreOk && colMorph1 && colMorph2 &&
                        colCopy1 is { Health: 4000 } && colCopy2 is { Health: 4000 } &&
                        colCopy1State is { IsImitaterCopy: true, MaxHealth: 4000 } && colCopy2State is { IsImitaterCopy: true, MaxHealth: 4000 } &&
                        colCopy1State.ImitaterTargetId == "WALL_NUT" && colCopy2State.ImitaterTargetId == "WALL_NUT" &&
                        colSunAfterTry == colSunBefore - colCost && colCost == 50 && colCooldownAfterTry == colRecharge);
                }
                else
                {
                    Check("v1.1.3 V113-firstaid runtime fixture ColumnLike", false);
                }
            }
            finally
            {
                _definition.Terrain.PlayableRows = savedPlayableRows;
                if (_definition.Lawn is { } restoreLawn)
                {
                    restoreLawn.UnsoddedRows = savedUnsoddedRows ?? new List<int>();
                    restoreLawn.SodRows = savedSodRows ?? new List<LevelSodRowDefinition>();
                }
                _definition.ColumnLike = savedColumnLike;
                _plan = LevelInterpreter.Interpret(_definition, _data);
            }
        }
        finally
        {
            System.Environment.SetEnvironmentVariable("PVZ_PROFILE_PATH", previousProfile);
            try { if (File.Exists(temp)) File.Delete(temp); } catch { }
        }
    }
}
