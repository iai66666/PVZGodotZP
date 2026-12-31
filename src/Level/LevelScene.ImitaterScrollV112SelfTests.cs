using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;

namespace PVZGodotZP.Level;

/// <summary>v1.1.2 Imitater card-packet consistency: pure resolver rules and the HUD card
/// source during Let's Rock LawnLay / ReadySetPlant / Battle.</summary>
public partial class LevelScene
{
    private void RunImitaterScrollV112SelfTests()
    {
        // ---- pure resolver: one identity/target/filter/cel/cost/price decision table ----
        var catalog = _packetRenderer.CardCatalog;
        if (catalog.TryGet("IMITATER", out var imitater) && catalog.TryGet("SUNFLOWER", out var sunflower) &&
            catalog.TryGet("WALL_NUT", out var wallnut) && catalog.TryGet("PEASHOOTER", out var peashooter) &&
            catalog.TryGet("HYPNO_SHROOM", out var hypno))
        {
            var sun1 = SeedPacketPresentation.ResolveIdentity(imitater, "SUNFLOWER", catalog);
            var sun2 = SeedPacketPresentation.ResolveIdentity(imitater, "SUNFLOWER", catalog);
            Check("v1.1.2 resolver deterministic: same input -> same face",
                sun1.BaseIdentity.Id == sun2.BaseIdentity.Id && sun1.ArtIdentity.Id == sun2.ArtIdentity.Id &&
                sun1.ImitationTarget?.Id == sun2.ImitationTarget?.Id && sun1.Filter == sun2.Filter &&
                sun1.PacketBackgroundCel == sun2.PacketBackgroundCel && sun1.DisplayCost == sun2.DisplayCost &&
                sun1.ShowPrice == sun2.ShowPrice);
            Check("v1.1.2 resolver Imitater->SUNFLOWER: target art, WashedOut, gray cel 0, target cost 50",
                sun1.BaseIdentity.Id == "IMITATER" && sun1.ArtIdentity.Id == "SUNFLOWER" &&
                sun1.ImitationTarget?.Id == "SUNFLOWER" && sun1.Filter == SeedPacketFilterKind.WashedOut &&
                sun1.PacketBackgroundCel == 0 && sun1.DisplayCost == 50 && sun1.ShowPrice);
            var wall = SeedPacketPresentation.ResolveIdentity(imitater, "WALL_NUT", catalog);
            var pea = SeedPacketPresentation.ResolveIdentity(imitater, "PEASHOOTER", catalog);
            Check("v1.1.2 resolver per-target art/cost: WALL_NUT 50, PEASHOOTER 100",
                wall.ArtIdentity.Id == "WALL_NUT" && wall.DisplayCost == 50 && wall.Filter == SeedPacketFilterKind.WashedOut &&
                pea.ArtIdentity.Id == "PEASHOOTER" && pea.DisplayCost == 100 && pea.Filter == SeedPacketFilterKind.WashedOut &&
                sun1.ImitationTarget?.Id != wall.ImitationTarget?.Id && wall.ImitationTarget?.Id != pea.ImitationTarget?.Id);
            var less = SeedPacketPresentation.ResolveIdentity(imitater, "HYPNO_SHROOM", catalog);
            Check("v1.1.2 resolver LessWashedOut for HYPNO_SHROOM target",
                less.ArtIdentity.Id == "HYPNO_SHROOM" && less.Filter == SeedPacketFilterKind.LessWashedOut &&
                less.PacketBackgroundCel == 0);
            var noTarget = SeedPacketPresentation.ResolveIdentity(imitater, string.Empty, catalog);
            var selfTarget = SeedPacketPresentation.ResolveIdentity(imitater, "IMITATER", catalog);
            var invalidTarget = SeedPacketPresentation.ResolveIdentity(imitater, "NOT_A_CARD", catalog);
            Check("v1.1.2 resolver Imitater without/invalid target stays Imitater, no wash, cel 0",
                noTarget.ArtIdentity.Id == "IMITATER" && noTarget.ImitationTarget == null &&
                noTarget.Filter == SeedPacketFilterKind.None && noTarget.PacketBackgroundCel == 0 &&
                selfTarget.ArtIdentity.Id == "IMITATER" && selfTarget.ImitationTarget == null &&
                invalidTarget.ArtIdentity.Id == "IMITATER" && invalidTarget.ImitationTarget == null);
            var plain = SeedPacketPresentation.Resolve(catalog, "WALL_NUT");
            Check("v1.1.2 resolver non-Imitater: canonical art, no filter, normal cel 2, own cost 50",
                plain is { } p && p.ArtIdentity.Id == "WALL_NUT" && p.ImitationTarget == null &&
                p.Filter == SeedPacketFilterKind.None && p.PacketBackgroundCel == 2 && p.DisplayCost == 50 &&
                p.ArtIdentity.Id == wallnut.Id && p.BaseIdentity.Id == "WALL_NUT");
            var overridden = SeedPacketPresentation.Resolve(catalog, "IMITATER", "SUNFLOWER", 777, false);
            Check("v1.1.2 resolver costOverride/ShowPriceOverride are the only position knobs",
                overridden is { } o && o.ArtIdentity.Id == "SUNFLOWER" && o.DisplayCost == 777 && !o.ShowPrice &&
                o.PacketBackgroundCel == 0 && o.Filter == SeedPacketFilterKind.WashedOut);
            var special = SeedPacketPresentation.Resolve(catalog, "BEGHOULED_SHUFFLE");
            var zq = SeedPacketPresentation.Resolve(catalog, "ZOMBIQUARIUM_SNORKEL");
            var zq2 = SeedPacketPresentation.Resolve(catalog, "ZOMBIQUARIUM_TROPHY");
            Check("v1.1.2 resolver centralized special cards (Beghouled 3/4, ZQ 7/8, no illustration)",
                special is { } sp && sp.BaseIdentity.ArtKind == CardArtKind.None && sp.PacketBackgroundCel == 4 &&
                zq is { } z1 && z1.BaseIdentity.ArtKind == CardArtKind.None && z1.PacketBackgroundCel == 7 && z1.DisplayCost == 100 &&
                zq2 is { } z2 && z2.BaseIdentity.ArtKind == CardArtKind.None && z2.PacketBackgroundCel == 8 && z2.DisplayCost == 1000);
            // Actor-catalog cost is live data (the renderer passes FindCost as liveCost).
            var live = SeedPacketPresentation.ResolveIdentity(imitater, "SUNFLOWER", catalog, null, null, id => 123);
            Check("v1.1.2 resolver live cost callback wins over identity.Cost", live.DisplayCost == 123);
        }
        else Check("v1.1.2 resolver catalog contains required plant cards", false);

        // ---- HUD card source: Let's Rock LawnLay / ReadySetPlant / Battle carry the same target ----
        var previous = System.Environment.GetEnvironmentVariable("PVZ_PROFILE_PATH");
        var temp = Path.Combine(Path.GetTempPath(), $"pvz-imitater-scroll-selftest-{System.Environment.ProcessId}.json");
        try
        {
            var unlocks = _data.Plants.Select(p => p.Id).Append("SHOVEL").Distinct().ToList();
            var profile = new Dictionary<string, object?>
            {
                ["Name"] = "ImitaterScrollSelftest", ["Language"] = "en", ["Level"] = 50,
                ["Unlocks"] = unlocks, ["AdventureFinished"] = true, ["Purchases"] = 0,
            };
            File.WriteAllText(temp, JsonSerializer.Serialize(profile));
            System.Environment.SetEnvironmentVariable("PVZ_PROFILE_PATH", temp);
            foreach (var (target, expectedCost) in new[]
                     { ("SUNFLOWER", 50), ("WALL_NUT", 50), ("PEASHOOTER", 100) })
            {
                _chooserSelection.Clear();
                _pendingResume = null;
                _chooserPolicyOverride = "";
                RebuildActorsAndRuntime();
                _runtime.SeekTo(_runtime.IntroEndTick);
                SettleChooserForTest();
                if (_runtime.Phase != LevelPhase.Chooser)
                {
                    Check($"v1.1.2 {target}: chooser exists after IntroEnd (phase={_runtime.Phase})", false);
                    continue;
                }
                _runtime.ConfirmChooser(new[] { "PEASHOOTER", "SUNFLOWER", "WALL_NUT", "CHERRY_BOMB", "IMITATER" }, target);
                var lawnLay = _runtime.Phase == LevelPhase.LawnLay;
                var lawnStates = CurrentCardHudStates();
                var lawnImit = lawnStates.FirstOrDefault(s => s.SeedId == "IMITATER");
                var lawnOthers = lawnStates.Where(s => s.SeedId != "IMITATER").ToList();
                Check($"v1.1.2 {target}: LawnLay CardHudState has target + target cost {expectedCost}",
                    lawnLay && lawnImit.SeedId == "IMITATER" && lawnImit.ImitaterTargetId == target &&
                    lawnImit.Cost == expectedCost && lawnStates.Count == 5 &&
                    lawnOthers.All(s => s.ImitaterTargetId.Length == 0) &&
                    lawnStates.Any(s => s.SeedId == "SUNFLOWER" && s.Cost == 50) &&
                    lawnStates.Any(s => s.SeedId == "PEASHOOTER" && s.Cost == 100) &&
                    lawnStates.All(s => s.SelectIndex >= 0));
                var guard = 0;
                while (_runtime.Phase == LevelPhase.LawnLay && guard++ < 200000) _runtime.Step();
                var ready = _runtime.Phase == LevelPhase.ReadySetPlant;
                var readyStates = CurrentCardHudStates();
                var readyImit = readyStates.FirstOrDefault(s => s.SeedId == "IMITATER");
                Check($"v1.1.2 {target}: ReadySetPlant keeps target + target cost {expectedCost}",
                    ready && readyImit.SeedId == "IMITATER" && readyImit.ImitaterTargetId == target &&
                    readyImit.Cost == expectedCost && readyStates.Count == 5 &&
                    readyStates.All(s => s.SelectIndex >= 0));
                guard = 0;
                while (_runtime.Phase != LevelPhase.Battle && guard++ < 200000) _runtime.Step();
                var battleStates = CurrentCardHudStates();
                var battleImit = battleStates.FirstOrDefault(s => s.SeedId == "IMITATER");
                var battleCard = _runtime.BattleCards.FirstOrDefault(c => c.SeedId == "IMITATER");
                Check($"v1.1.2 {target}: Battle source is the same target/cost as LawnLay/Ready",
                    _runtime.Phase == LevelPhase.Battle && battleCard != null &&
                    battleImit.ImitaterTargetId == target && battleImit.Cost == battleCard!.Cost &&
                    battleImit.ImitaterTargetId == battleCard.ImitaterTargetId &&
                    battleCard.ImitaterTargetId == target && battleCard.Cost == expectedCost);
            }
        }
        finally
        {
            System.Environment.SetEnvironmentVariable("PVZ_PROFILE_PATH", previous);
            try { if (File.Exists(temp)) File.Delete(temp); } catch { }
        }
    }
}
