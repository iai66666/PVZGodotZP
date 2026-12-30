using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using PVZGodotZP.Core;

namespace PVZGodotZP.Level;

/// <summary>v1.1.0 Imitater (I01/I02/I04/I05) focused self-tests. Runs last in the LevelScene
/// selftest sequence so the profile/chooser rebuild cannot disturb earlier groups.</summary>
public partial class LevelScene
{
    private void RunImitaterV110SelfTests()
    {
        // I04: SeedPacket.cpp 221-225 / ReanimationLawn.cpp 60-65 filter groups.
        Check("v1.1.0 I04 exactly HYPNOSHROOM/SQUASH/POTATOMINE/GARLIC/LILYPAD use LessWashedOut",
            RuntimeSeedPacketRenderer.IsLessWashedImitaterTarget("HYPNO_SHROOM") &&
            RuntimeSeedPacketRenderer.IsLessWashedImitaterTarget("SQUASH") &&
            RuntimeSeedPacketRenderer.IsLessWashedImitaterTarget("POTATO_MINE") &&
            RuntimeSeedPacketRenderer.IsLessWashedImitaterTarget("GARLIC") &&
            RuntimeSeedPacketRenderer.IsLessWashedImitaterTarget("LILY_PAD") &&
            !RuntimeSeedPacketRenderer.IsLessWashedImitaterTarget("PEASHOOTER") &&
            !RuntimeSeedPacketRenderer.IsLessWashedImitaterTarget("FUME_SHROOM") &&
            !RuntimeSeedPacketRenderer.IsLessWashedImitaterTarget("COB_CANNON"));

        // I02: 1051 LawnDialog::CalcSize twice + SeedChooserScreen.cpp 1032 centering.
        var baseRect = ChooserImitaterDialogRectForTest();
        Check("v1.1.0 I02 ImitaterDialog CalcSize/center = 506x578 at (147,11) on 800x600",
            baseRect == new Rect2(147f, 11f, 506f, 578f) &&
            ChooserImitaterDialogBaseRectForTest() == baseRect &&
            !_chooserImitaterDialogOpen);
        Check("v1.1.0 I02 GetSeedPosition: real 1051 grid 190+51c, 125+71r (BASE_Y 114)",
            ChooserImitaterDialogSeedPositionForTest(0) == new Vector2(190f, 125f) &&
            ChooserImitaterDialogSeedPositionForTest(1) == new Vector2(241f, 125f) &&
            ChooserImitaterDialogSeedPositionForTest(8) == new Vector2(190f, 196f) &&
            ChooserImitaterDialogSeedPositionForTest(39) == new Vector2(547f, 409f));
        if (!_loc.IsChinese)
            Check("v1.1.0 I02 EN header is original 1051 LawnStrings Choose a Seed to Copy",
                ChooserImitaterDialogTitle == "Choose a Seed to Copy");

        // Live chooser: all 49 plants unlocked so the Imitater button and all 40 targets exist.
        var previous = System.Environment.GetEnvironmentVariable("PVZ_PROFILE_PATH");
        var temp = Path.Combine(Path.GetTempPath(), $"pvz-imitater-selftest-{System.Environment.ProcessId}.json");
        try
        {
            var unlocks = _data.Plants.Select(p => p.Id).Append("SHOVEL").Distinct().ToList();
            var profile = new Dictionary<string, object?>
            {
                ["Name"] = "ImitaterSelftest", ["Language"] = "en", ["Level"] = 1,
                ["Unlocks"] = unlocks, ["AdventureFinished"] = false, ["Purchases"] = 0,
            };
            File.WriteAllText(temp, JsonSerializer.Serialize(profile));
            System.Environment.SetEnvironmentVariable("PVZ_PROFILE_PATH", temp);
            _chooserSelection.Clear();
            _pendingResume = null;
            _chooserPolicyOverride = "";
            RebuildActorsAndRuntime();
            _runtime.SeekTo(_runtime.IntroEndTick);
            SettleChooserForTest();
            var imitCenter = new Vector2(489f, 550f);
            var opened = _runtime.Phase == LevelPhase.Chooser && _chooserHasImitater &&
                HandleChooserClick(imitCenter) && _chooserImitaterDialogOpen;
            Check("v1.1.0 I02 Imitater button opens the native LawnDialog modal", opened);
            if (opened)
            {
                Check("v1.1.0 I02 40 targets shown, 8 purple upgrades excluded, 49 seed pool intact",
                    _chooserSeeds.Count(s => s.SeedIndex < 40) == 40 &&
                    _chooserSeeds.Count(s => s.SeedIndex is >= 40 and < 48) == 8 &&
                    _chooserSeeds.Count == 49);
                HandleChooserPointerMove(new Vector2(215f, 160f)); // Peashooter (190,125)+25,35
                var tipRect = ChooserImitaterDialogTooltipRectForTest();
                Check("v1.1.0 I02 tooltip on Peashooter: target layout at seedY+70, no warning",
                    _chooserImitaterDialogHover == "PEASHOOTER" &&
                    tipRect.Size.X > 0f && tipRect.Size.Y > 0f &&
                    _chooserLastTooltipWarningKey.Length == 0 && tipRect.Position.Y == 195f);
                HandleChooserPointerMove(new Vector2(215f, 231f)); // Puff-shroom (190,196)+25,35
                Check("v1.1.0 I02 nocturnal target tooltip warning in day chooser",
                    _chooserImitaterDialogHover == "PUFF_SHROOM" &&
                    _chooserLastTooltipWarningKey == "NOCTURNAL_WARNING" &&
                    _chooserLastTooltipWarningText.Length > 0);
                var escHandled = HandleChooserImitaterDialogKey(Key.Escape);
                Check("v1.1.0 I02 Escape closes the modal and stays in chooser (no menu/pause)",
                    escHandled && !_chooserImitaterDialogOpen && _runtime.Phase == LevelPhase.Chooser);
                HandleChooserClick(imitCenter);
                HandleChooserPointerMove(new Vector2(215f, 160f));
                var picked = _chooserImitaterDialogOpen && HandleChooserClick(new Vector2(215f, 160f));
                var imit = _chooserSeeds.FirstOrDefault(s => s.SeedIndex == 48);
                Check("v1.1.0 I01/I02 picking Peashooter banks Imitater with that target; dialog closes",
                    picked && !_chooserImitaterDialogOpen && imit is not null &&
                    imit.State == ChooserSeedState.FlyingToBank && imit.ImitaterTargetId == "PEASHOOTER" &&
                    _chooserSeedsInBank == 1 && _chooserSelection.Contains("IMITATER"));
            }
        }
        finally
        {
            System.Environment.SetEnvironmentVariable("PVZ_PROFILE_PATH", previous);
            try { if (File.Exists(temp)) File.Delete(temp); } catch { }
        }
    }
}
