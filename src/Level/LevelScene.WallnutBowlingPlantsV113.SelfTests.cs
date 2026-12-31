using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Presentation.Actors;

namespace PVZGodotZP.Level;

/// <summary>v1.1.3 v113-bowlingplants headless real-runtime suite (run with
/// --scene=res://src/Scenes/LevelScene.tscn --level=1-5 --selftest). Verifies that the
/// Wall-nut Bowling nuts are real 1051 Plant entities (P_04 WALL_NUT, appended P_50
/// EXPLODE_O_NUT / P_51 GIANT_WALLNUT) in the unified plant list, that only ATTACKTYPE_VAULT
/// may target them (pole-vaulter in-place vault; chew/Garg smash/Zamboni/ladder do not), the
/// rolling 1800 collision, EXPLODE 1800 burn radius, GIANT armor bypass / no bounce, the
/// X>800 Die despawn and shovel-driven reverse sync of the mode nut list.</summary>
public sealed partial class LevelScene
{
    private void RunWallnutBowlingPlantsV113SelfTest()
    {
        var runtime = _runtime!;
        if (runtime.Phase != LevelPhase.Battle) runtime.SeekTo(runtime.BattleStartTick + 5);
        runtime.AutoDemo = false;
        var scene = _bridge as ActorSceneBridge;
        var host = _bridge as IActorHost;
        Check("wnb-plants: Wall-nut Bowling battle reached with actor bridge + IActorHost",
            runtime.WallnutBowlingActive && runtime.Phase == LevelPhase.Battle && scene != null && host != null);
        if (scene == null || host == null)
        {
            FinishWnb113SelfTest();
            return;
        }

        // ---- P_50 / P_51 data + unchanged plants/cards counts
        var catalog = ActorCatalog.LoadEmbedded();
        var actorsOk = catalog.Plants.Count == 51 &&
            catalog.TryGetByLegacyId("EXPLODE_O_NUT", out var exDef) && exDef.Id == "P_50" &&
            exDef.LegacyIndex == 49 && exDef.Kind == ActorKind.Plant && exDef.Reanim?.Body == "Wallnut" &&
            catalog.TryGetByLegacyId("GIANT_WALLNUT", out var giDef) && giDef.Id == "P_51" &&
            giDef.LegacyIndex == 50 && giDef.Kind == ActorKind.Plant && giDef.Reanim?.Body == "Wallnut" &&
            catalog.TryGetByLegacyId("WALL_NUT", out var wnDef) && wnDef.Id == "P_04";
        Check("wnb-plants: 1051 gPlantDefs 74-75 EXPLODE_O_NUT=P_50(seed 49) / GIANT_WALLNUT=P_51(seed 50) plant actors (Wallnut reanim); P_04 WALL_NUT and P_01..P_49 unchanged",
            actorsOk);
        Check("wnb-plants: cards stay 67 / plants.json stays 49 (WNB special cards still from cards.json)",
            _packetRenderer.CardCatalog.Count == 67 && _data.Plants.Count == 49);

        // ---- WALL_NUT card -> real Plant actor P_04
        var waitCard = 0;
        while (Wnb113FindCard("WALL_NUT") < 0 && waitCard++ < 600) runtime.Step();
        scene.RemoveAllZombiesNoLoot();
        var placedWall = Wnb113Place("WALL_NUT", 2, 2);
        var nut1 = runtime.BowlingNuts.Count == 1 ? runtime.BowlingNuts[0] : null;
        var plant1 = nut1 is { ActorHandle: > 0 } ? scene.TryGetActorState(nut1.ActorHandle) : null;
        var inList1 = plant1 != null && host.PlantInstances.Any(p => ReferenceEquals(p, plant1));
        var hidden1 = nut1 is { ActorHandle: > 0 } && !Wnb113ActorVisible(scene, nut1.ActorHandle);
        Check("wnb-plants: placing WALL_NUT spawns real Plant actor P_04 (handle > 0, IsPlant/Alive, Row/X sync, in PlantInstances, presentation hidden, HideGroundShadow)",
            placedWall && nut1 is { ActorHandle: > 0 } && plant1 is { IsPlant: true, IsAlive: true } &&
            plant1.Definition.LegacyId == "WALL_NUT" && plant1.Row == 2 &&
            Math.Abs(plant1.X - nut1.X) < 0.01f && inList1 && hidden1 && plant1.HideGroundShadow);
        Check("wnb-plants: wall-nut conveyor card was consumed and the mode keeps its rolling visual (no extra plant bank/state)",
            placedWall && runtime.BowlingNuts.Count == 1 && runtime.SelectedCard < 0);

        // ---- CanTargetPlant matrix (1051 Zombie.cpp 6258-6259)
        var z01h = Wnb113SpawnZombie(scene, "Z_01", nut1!.X + 250f, 2);
        var z05h = Wnb113SpawnZombie(scene, "Z_05", nut1.X + 250f, 2);
        var z24h = Wnb113SpawnZombie(scene, "Z_24", nut1.X + 250f, 2);
        var z13h = Wnb113SpawnZombie(scene, "Z_13", nut1.X + 250f, 2);
        var zombies = new List<ActorInstance?>();
        foreach (var h in new[] { z01h, z05h, z24h, z13h }) zombies.Add(h != 0 ? scene.TryGetActorState(h) : null);
        var plantsNow = host.PlantInstances;
        var nutPlantNow = nut1.ActorHandle != 0 ? scene.TryGetActorState(nut1.ActorHandle) : null;
        var matrixOk = nutPlantNow != null && zombies.All(z => z != null &&
            !PlantStackRules.CanTargetPlant(z, nutPlantNow, ZombiePlantAttackType.Chew, plantsNow, host) &&
            !PlantStackRules.CanTargetPlant(z, nutPlantNow, ZombiePlantAttackType.DriveOver, plantsNow, host) &&
            !PlantStackRules.CanTargetPlant(z, nutPlantNow, ZombiePlantAttackType.Ladder, plantsNow, host) &&
            PlantStackRules.CanTargetPlant(z, nutPlantNow, ZombiePlantAttackType.Vault, plantsNow, host));
        Check("wnb-plants: WNB CanTargetPlant gate: Z_01/Z_05/Z_24/Z_13 Chew/DriveOver/Ladder=false, only VAULT=true", matrixOk);

        // ---- Polevaulter VAULTs the rolling nut in place (jumpDistance = 0)
        scene.RemoveAllZombiesNoLoot();
        var z05h2 = Wnb113SpawnZombie(scene, "Z_05", nut1.X + 30f, 2);
        var z05 = z05h2 != 0 ? scene.TryGetActorState(z05h2) : null;
        var enteredVault = false;
        var vaultSpeedZero = false;
        var vaultX = 0f;
        var vaultStable = true;
        var sawAttacking = false;
        for (var i = 0; i < 30 && z05 != null; i++)
        {
            runtime.Step();
            if (z05.Phase == ActorPhase.Attacking) sawAttacking = true;
            if (z05.Phase == ActorPhase.Vaulting)
            {
                enteredVault = true;
                vaultSpeedZero = Math.Abs(z05.VaultSpeed) < 0.0001f;
                vaultX = z05.X;
                break;
            }
        }
        if (enteredVault && z05 != null)
        {
            var guard = 0;
            while (z05.Phase == ActorPhase.Vaulting && guard++ < 500)
            {
                runtime.Step();
                // 1051 Zombie.cpp 1690-1738: during IN_VAULT the X only changes by
                // mVelX = aJumpDistance/duration (0 in WNB) — the port's actor.X -= VaultSpeed
                // must therefore be a no-op while still Vaulting. At jump end (loopCount>0)
                // the source ALWAYS does mPosX -= 150 (also in WNB) -> CompleteVault's
                // LandShiftX moves the landing 150 px left.
                if (z05.Phase == ActorPhase.Vaulting && Math.Abs(z05.X - vaultX) > 0.01f) vaultStable = false;
                if (z05.Phase == ActorPhase.Attacking) sawAttacking = true;
            }
        }
        var landShift = z05?.Definition.Vault?.LandShiftX ?? 0f;
        var landedOk = z05 != null && z05.Vaulted && z05.Phase == ActorPhase.Walking &&
                       Math.Abs(z05.X - (vaultX - landShift)) < 0.01f;
        var nutStillThere = nut1.ActorHandle != 0 && scene.TryGetActorState(nut1.ActorHandle) is { IsAlive: true };
        GD.Print($"WNBVAULT spawn={z05h2} entered={enteredVault} speed={z05?.VaultSpeed:F4} vaultX={vaultX:F2} " +
                 $"x={(z05 != null ? z05.X : -1f):F2} landShift={landShift:F1} phase={z05?.Phase} vaulted={z05?.Vaulted} stable={vaultStable} sawAttacking={sawAttacking} landed={landedOk} nutAlive={nutStillThere}");
        Check("wnb-plants: polevaulter VAULTs a rolling Wall-nut with aJumpDistance=0 (VaultSpeed=0, X constant during IN_VAULT), lands POST_VAULT Walking+Vaulted at X-150 (source 1713 LandShiftX), never Attacking, nut alive",
            z05h2 != 0 && enteredVault && vaultSpeedZero && vaultStable && !sawAttacking && landedOk && nutStillThere);

        // ---- first nut rolls off at X>800 -> plant actor dies with it
        scene.RemoveAllZombiesNoLoot();
        var rolledOff = Wnb113WaitNoNuts(500);
        Check("wnb-plants: WALL_NUT rolls off (X>800) and its Plant actor is removed with the mode nut",
            rolledOff && (nut1.ActorHandle == 0 || scene.TryGetActorState(nut1.ActorHandle) is not { IsAlive: true }));

        // ---- non-VAULT zombies never eat/smash; rolling hit deals 1800
        scene.RemoveAllZombiesNoLoot();
        var placedWall2 = Wnb113EnsureAndPlace("WALL_NUT", 2, 3);
        var nut2 = runtime.BowlingNuts.Count == 1 ? runtime.BowlingNuts[0] : null;
        var baseX2 = nut2?.X ?? 200f;
        var z24h2 = Wnb113SpawnZombie(scene, "Z_24", baseX2 + 20f, 3);
        var z01h2 = Wnb113SpawnZombie(scene, "Z_01", baseX2 + 95f, 3);
        var z24 = z24h2 != 0 ? scene.TryGetActorState(z24h2) : null;
        var z01b = z01h2 != 0 ? scene.TryGetActorState(z01h2) : null;
        var nut2Plant = nut2 is { ActorHandle: > 0 } ? scene.TryGetActorState(nut2.ActorHandle) : null;
        var gargStart = Wnb113Snapshot(scene, z24h2)?.Health ?? 0;
        var gargSmashed = false;
        var normalAttacked = false;
        for (var i = 0; i < 90; i++)
        {
            runtime.Step();
            if (z24 != null && z24.IsAlive && z24.State == GargantuarComponent.StateSmashing) gargSmashed = true;
            if (z01b != null && z01b.IsAlive && z01b.Phase == ActorPhase.Attacking) normalAttacked = true;
        }
        var gargHit = Wnb113Snapshot(scene, z24h2) is { } gs && gs.Health <= gargStart - 1800;
        var nut2Alive = nut2Plant is { IsAlive: true } && nut2Plant.Health == 4000;
        Check("wnb-plants: normal zombie never enters Attacking on a rolling nut; Gargantuar never enters SMASHING; nut actor keeps health 4000",
            placedWall2 && z24h2 != 0 && z01h2 != 0 && !gargSmashed && !normalAttacked && nut2Alive);
        Check("wnb-plants: rolling Wall-nut collision deals 1800 to a Gargantuar (3000 -> 1200)",
            placedWall2 && gargStart == 3000 && gargHit);

        // ---- EXPLODE_O_NUT -> P_50, 1800 burn radius 90, nut + actor removed
        Wnb113WaitNoNuts(700);
        scene.RemoveAllZombiesNoLoot();
        var placedExplode = Wnb113EnsureAndPlace("EXPLODE_O_NUT", 2, 2);
        var nut3 = runtime.BowlingNuts.FirstOrDefault(n => n.Explosive);
        var exPlant = nut3 is { ActorHandle: > 0 } ? scene.TryGetActorState(nut3.ActorHandle) : null;
        var exGargH = nut3 != null ? Wnb113SpawnZombie(scene, "Z_24", nut3.X + 120f, 2) : 0;
        var exGargStart = Wnb113Snapshot(scene, exGargH)?.Health ?? 0;
        var exploded = false;
        var exDrop = 0;
        if (nut3 != null)
        {
            for (var i = 0; i < 160; i++)
            {
                runtime.Step();
                if (Wnb113Snapshot(scene, exGargH) is { } sg0) exDrop = Math.Max(exDrop, exGargStart - sg0.Health);
                if (!runtime.BowlingNuts.Contains(nut3)) { exploded = true; break; }
            }
        }
        var exActorDead = nut3 != null && exploded && scene.TryGetActorState(nut3.ActorHandle) is not { IsAlive: true };
        Check("wnb-plants: EXPLODE_O_NUT is P_50 plant actor; hit explodes (1800 Burn radius 90), removes nut + actor, damages Gargantuar 1800",
            placedExplode && nut3 is { Explosive: true, Giant: false } && exPlant is { IsPlant: true } &&
            exPlant.Definition.LegacyId == "EXPLODE_O_NUT" && exGargH != 0 && exploded && exActorDead && exDrop >= 1800);

        // ---- GIANT_WALLNUT -> P_51, 1800 bypass armor (Buckethead dies), no bounce
        Wnb113WaitNoNuts(800);
        scene.RemoveAllZombiesNoLoot();
        var placedGiant = Wnb113EnsureAndPlace("GIANT_WALLNUT", 2, 2);
        var nut4 = runtime.BowlingNuts.FirstOrDefault(n => n.Giant);
        var giPlant = nut4 is { ActorHandle: > 0 } ? scene.TryGetActorState(nut4.ActorHandle) : null;
        var gh2 = nut4 != null ? Wnb113SpawnZombie(scene, "Z_03", nut4.X + 120f, 2) : 0;
        var bucket = gh2 != 0 ? scene.TryGetActorState(gh2) : null;
        var giantHit = false;
        if (nut4 != null)
        {
            for (var i = 0; i < 140; i++)
            {
                runtime.Step();
                if (bucket != null && (!bucket.IsAlive || bucket.Health < 270)) { giantHit = true; break; }
            }
        }
        var giantStill = nut4 != null && runtime.BowlingNuts.Contains(nut4);
        Check("wnb-plants: GIANT_WALLNUT is P_51 plant actor; hit kills a Buckethead (1800 Normal bypasses armor) and the giant nut keeps rolling (no bounce/removal)",
            placedGiant && nut4 is { Giant: true, Explosive: false } && giPlant is { IsPlant: true } &&
            giPlant.Definition.LegacyId == "GIANT_WALLNUT" && gh2 != 0 && bucket != null && giantHit && giantStill);

        // ---- shovel kills the plant actor -> mode nut + rolling visual removed
        Wnb113WaitNoNuts(800);
        scene.RemoveAllZombiesNoLoot();
        var placedShovelNut = Wnb113EnsureAndPlace("WALL_NUT", 2, 4);
        var nut5 = runtime.BowlingNuts.LastOrDefault();
        var shovelKilled = false;
        if (nut5 != null && runtime.SelectShovel())
        {
            shovelKilled = runtime.TryUseShovelAt(new Vector2(nut5.X + 40f, nut5.Y + 40f));
            if (!shovelKilled && runtime.Bridge is IActorCombatBridge c5)
                shovelKilled = c5.ApplyDamageToActor(nut5.ActorHandle, 1_000_000, DamageKind.Shovel);
        }
        else if (nut5 != null && runtime.Bridge is IActorCombatBridge c6)
        {
            shovelKilled = c6.ApplyDamageToActor(nut5.ActorHandle, 1_000_000, DamageKind.Shovel);
        }
        runtime.Step();
        runtime.Step();
        var shovelSync = nut5 != null && !runtime.BowlingNuts.Contains(nut5) &&
            scene.TryGetActorState(nut5.ActorHandle) is not { IsAlive: true };
        Check("wnb-plants: shovel (or Shovel damage) kills the real plant actor and the mode removes the nut + rolling visual on the next tick",
            placedShovelNut && nut5 != null && shovelKilled && shovelSync);

        FinishWnb113SelfTest();
    }

    private void FinishWnb113SelfTest()
    {
        GD.Print($"LEVEL WNBPLANTS SELFTEST done passes={_selftestPasses} failures={_selftestFailures}");
        GetTree().Quit(_selftestFailures == 0 ? 0 : 1);
    }

    private void Wnb113Step(int count)
    {
        for (var i = 0; i < count; i++) _runtime!.Step();
    }

    private int Wnb113FindCard(string cardId)
    {
        for (var i = 0; i < _runtime!.BattleCards.Count; i++)
            if (string.Equals(_runtime.BattleCards[i].CardId, cardId, StringComparison.OrdinalIgnoreCase))
                return i;
        return -1;
    }

    private bool Wnb113Place(string cardId, int gridX, int gridY)
    {
        var slot = Wnb113FindCard(cardId);
        if (slot < 0) return false;
        if (!_runtime!.SelectBattleCard(slot)) return false;
        return _runtime.TryPlantSelected(gridX, gridY);
    }

    private bool Wnb113EnsureAndPlace(string cardId, int gridX, int gridY)
    {
        if (Wnb113FindCard(cardId) < 0 && !_runtime!.WallnutBowlingGrantCardForTest(cardId)) return false;
        return Wnb113Place(cardId, gridX, gridY);
    }

    private static ActorSnapshot? Wnb113Snapshot(ActorSceneBridge scene, int handle)
    {
        foreach (var s in scene.SnapshotActors())
            if (s.Handle == handle) return s;
        return null;
    }

    private int Wnb113SpawnZombie(ActorSceneBridge scene, string actorId, float x, int row)
    {
        var before = new HashSet<int>();
        foreach (var s in scene.SnapshotActors())
            if (s.IsZombie) before.Add(s.Handle);
        if (!_runtime!.SpawnZombieAtForTest(actorId, x, row)) return 0;
        foreach (var s in scene.SnapshotActors())
            if (s.IsZombie && !before.Contains(s.Handle)) return s.Handle;
        return 0;
    }

    /// <summary>Evidence of the hidden plant actor's presentation: _actors[handle].Visible.</summary>
    private static bool Wnb113ActorVisible(ActorSceneBridge scene, int handle)
    {
        var field = typeof(ActorSceneBridge).GetField("_actors", BindingFlags.Instance | BindingFlags.NonPublic);
        if (field?.GetValue(scene) is Dictionary<long, Actor> actors && actors.TryGetValue(handle, out var actor))
            return actor.Visible;
        return true;
    }

    private bool Wnb113WaitNoNuts(int maxTicks)
    {
        for (var i = 0; i < maxTicks && _runtime!.BowlingNuts.Count > 0; i++) _runtime.Step();
        return _runtime!.BowlingNuts.Count == 0;
    }
}
