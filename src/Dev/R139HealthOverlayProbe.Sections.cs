using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Combat;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.Dev;

public partial class R139HealthOverlayProbe
{
    private static readonly string[] PicksRowBand = { "PEASHOOTER", "WALL_NUT", "LILY_PAD", "SUNFLOWER", "SNOW_PEA", "REPEATER" };

    private bool Chinese => _language == StartupLanguage.SimplifiedChinese;
    private string Class1 => Chinese ? "一类：" : "Class 1: ";
    private string Class2 => Chinese ? "二类：" : "Class 2: ";

    private static string Flat(string s) => s.Replace("\n", " | ");
    private static string LinesText(string[] lines) => string.Join(" | ", lines);
    private static bool LinesEqual(string[] actual, params string[] expected) => actual.Length == expected.Length && actual.SequenceEqual(expected);
    private static int CountVisibleLabels(LevelScene scene) => AllActorNodes(scene).Count(a => a.HealthOverlay != null && a.HealthOverlay.Visible);
    private static int CountLabelNodes(LevelScene scene) => AllActorNodes(scene).Count(a => a.HealthOverlay != null);
    private static void PauseScene(LevelScene s, bool paused, bool dialog) =>
        typeof(LevelScene).GetMethod("SetPaused", Flags, null, new[] { typeof(bool), typeof(bool) }, null)!.Invoke(s, new object[] { paused, dialog });

    private static Actor SpawnPreview(LevelScene scene, string actorId)
    {
        var rt = Runtime(scene);
        var bridge = (ActorSceneBridge)rt.Bridge;
        var catalog = (ActorCatalog)typeof(ActorSceneBridge).GetField("_catalog", Flags)!.GetValue(bridge)!;
        var library = Fld<LevelAssets>(scene, "_assets").ReanimLibrary!;
        var entityLayer = Fld<Node2D>(scene, "_entityLayer");
        ActorId.TryParse(actorId, out var id);
        return Actor.Spawn(id, catalog, library, 260f, 360f, 1, column: 0, aiEnabled: false, isPreview: true, host: bridge, parent: entityLayer);
    }

    private static (long Handle, ActorInstance? State) PlantAndGet(LevelRuntime rt, string seed, int col, int row)
    {
        var before = Snap(rt).Where(s => s.IsPlant).Select(s => s.Handle).ToHashSet();
        if (!Plant(rt, seed, col, row)) return (0, null);
        var ns = Snap(rt).Where(s => s.IsPlant && !before.Contains(s.Handle) && s.Row == row).OrderByDescending(s => s.Handle).FirstOrDefault();
        if (ns.Handle == 0) return (0, null);
        return (ns.Handle, StateOf(rt, ns.Handle));
    }

    private static Vector2 LabelCenterWorld(HealthOverlayLabel label) => label.Position + label.InkCenterLocal;

    private static bool TrySpriteBoundsWorld(Actor actor, out Rect2 rect)
    {
        if (actor.Sprite != null && actor.Sprite.TryGetCurrentInkBounds(out var b) && b.Size.X > 0.5f && b.Size.Y > 0.5f)
        {
            rect = new Rect2(actor.Position + b.Position, b.Size);
            return true;
        }
        rect = default;
        return false;
    }

    private (bool Ok, string Detail) BodyCenterState(Actor actor)
    {
        var label = actor.HealthOverlay;
        if (label == null || !label.Visible) return (false, "no visible label");
        if (!TrySpriteBoundsWorld(actor, out var bounds)) return (false, "no sprite ink bounds");
        var center = LabelCenterWorld(label);
        var target = bounds.Position + bounds.Size * 0.5f;
        var dist = center.DistanceTo(target);
        var inside = bounds.Grow(0.01f).HasPoint(center);
        return (dist < 0.25f && inside, $"center={center} target={target} dist={dist:0.###} inside={inside} bounds={bounds}");
    }

    private void CheckBodyCenter(string name, Actor actor)
    {
        var s = BodyCenterState(actor);
        Check(name, s.Ok, s.Detail);
    }

    private async Task LifecycleTextAsync()
    {
        L("=== A: lifecycle, switches, live text/armor updates, style parity, 0.8 font, body-centre placement ===");
        var (scene, rt) = await BootBattleAsync("r141_a_lifecycle", "3-1", 21, Picks31);
        var combat = (IActorCombatBridge)rt.Bridge;
        Check("A default plant switch OFF on fresh LevelScene", scene.PlantHealthDisplayEnabled == false, "PlantHealthDisplayEnabled=" + scene.PlantHealthDisplayEnabled);
        Check("A default zombie switch OFF on fresh LevelScene", scene.ZombieHealthDisplayEnabled == false, "ZombieHealthDisplayEnabled=" + scene.ZombieHealthDisplayEnabled);
        Check("A no health label visible before any toggle", CountVisibleLabels(scene) == 0, "visible=" + CountVisibleLabels(scene));
        Check("A no r139 HealthOverlayLayoutPass node exists", scene.FindChild("HealthOverlayLayoutPass", true, false) == null, "pass=" + scene.FindChild("HealthOverlayLayoutPass", true, false));

        var (ph, ps) = PlantAndGet(rt, "PEASHOOTER", 1, 0);
        Check("A plant PEASHOOTER at (1,0)", ph != 0, "handle=" + ph);
        if (ph == 0) (ph, ps) = ActorAtCell(rt, 1, 0);
        combat.ApplyDamageToActor((int)ph, 100, DamageKind.Normal);
        Check("A peashooter real damage 300 -> 200 (max 300)", ps != null && ps.Health == 200 && ps.MaxHealth == 300, "hp=" + ps?.Health + "/" + ps?.MaxHealth);
        var (ph2, ps2) = PlantAndGet(rt, "PEASHOOTER", 3, 0);
        Check("A second peashooter (3,0) full 300/300", ps2 != null && ps2.Health == 300 && ps2.MaxHealth == 300, "hp=" + ps2?.Health + "/" + ps2?.MaxHealth);

        var (zh, zs) = SpawnAt(scene, rt, "Z_01", 600f, 0); Freeze(rt, zh);
        var (ch, cs) = SpawnAt(scene, rt, "Z_02", 640f, 1); Freeze(rt, ch);
        var (sh, ss) = SpawnAt(scene, rt, "Z_07", 640f, 4); Freeze(rt, sh);
        var (bothH, bothS) = SpawnAt(scene, rt, "Z_01", 640f, 5); Freeze(rt, bothH);
        await Frames(2);
        var pa = ActorNode(scene, ph)!; var pa2 = ActorNode(scene, ph2)!;
        var za = ActorNode(scene, zh)!; var ca = ActorNode(scene, ch)!; var sa = ActorNode(scene, sh)!; var ba = ActorNode(scene, bothH)!;
        Check("A every battle Actor resolved a HealthOverlayLabel via the row-layer host", pa.HealthOverlay != null && pa2.HealthOverlay != null && za.HealthOverlay != null && ca.HealthOverlay != null && sa.HealthOverlay != null && ba.HealthOverlay != null, "labelNodes=" + CountLabelNodes(scene) + " actors=" + AllActorNodes(scene).Count());
        Check("A labels start hidden (Visible=false)", AllActorNodes(scene).Where(a => a.HealthOverlay != null).All(a => !a.HealthOverlay!.Visible));
        Check("A labels are NOT Actor children any more (row-layer nodes own them)", AllActorNodes(scene).Where(a => a.HealthOverlay != null).All(a => a.HealthOverlay!.GetParent() != a), "firstParent=" + pa.HealthOverlay?.GetParent()?.Name);

        MenuSettings.ShowPerformanceStats = true;
        PerformanceDisplay.Instance?.RefreshFromSettings("r139probe");
        await Frames(2);
        var perf = PerformanceDisplay.Instance;
        Check("A FPS/TPS stats readout visible for style parity", perf != null && perf.StatsVisible, "visible=" + perf?.StatsVisible + " font=" + perf?.StatsFontName);
        var wantFont = Chinese ? "cn19" : "DwarvenTodcraft18GreenInset";
        Check("A stats locale/style is the expected locale baseline", perf != null && perf.StatsFontIsChinese == Chinese && perf.StatsFontName == wantFont,
            "locale=" + perf?.StatsLocale + " font=" + perf?.StatsFontName + " chinese=" + perf?.StatsFontIsChinese + " fillOnly=" + perf?.StatsFontIsFillOnly);
        if (Chinese)
            Check("A CN stats fill is CnStatsGreen (0,214,0) and cn19 is not fill-only", perf != null && perf.StatsFillColor == PerformanceStatsView.CnStatsGreen && perf.StatsFontIsFillOnly == false, "fill=" + perf?.StatsFillColor);
        else
            Check("A EN stats uses the stripped green Dwarven face (fillOnly=true, white modulate)", perf != null && perf.StatsFillColor == Colors.White && perf.StatsFontIsFillOnly == true, "fill=" + perf?.StatsFillColor);

        scene.TogglePlantHealthDisplay();
        await Frames(2);
        Check("A TogglePlantHealthDisplay: plant ON, zombie still OFF", scene.PlantHealthDisplayEnabled && !scene.ZombieHealthDisplayEnabled, "plant=" + scene.PlantHealthDisplayEnabled + " zombie=" + scene.ZombieHealthDisplayEnabled);
        Check("A plant toggle shows labels for exactly the 2 plants now, no zombie label", pa.HealthOverlayVisible && pa2.HealthOverlayVisible && !za.HealthOverlayVisible && !ca.HealthOverlayVisible && CountVisibleLabels(scene) == 2,
            "pea1=" + pa.HealthOverlayVisible + " pea2=" + pa2.HealthOverlayVisible + " zombie=" + za.HealthOverlayVisible + " count=" + CountVisibleLabels(scene));
        Check("A peashooter label text is 200/300", pa.HealthOverlay != null && pa.HealthOverlay.DisplayText == "200/300", "text=[" + pa.HealthOverlayText + "]");
        Check("A second peashooter label text is 300/300", pa2.HealthOverlayText == "300/300", "text=[" + pa2.HealthOverlayText + "]");
        var pl = pa.HealthOverlay!;
        Check("A plant labels live in HealthOverlayPlantLayer_0 (z rel 5/effective 10), not under the actor", pl.GetParent()?.Name == "HealthOverlayPlantLayer_0" && EffectiveZ(pl) == HealthOverlayRules.PlantHealthEffectiveZ(0) && pl.ZIndex == 0 && pl.ZAsRelative && EffectiveZ(pl) > EffectiveZ(pa) && EffectiveZ(pl) > EffectiveZ(za),
            "parent=" + pl.GetParent()?.Name + " labelEff=" + EffectiveZ(pl) + " actorEff=" + EffectiveZ(pa) + " zombieEff=" + EffectiveZ(za));
        Check("A plant label uses the same face/locale as FPS/TPS", perf != null && pl.FontName == perf.StatsFontName && pl.Locale == perf.StatsLocale, "label=" + pl.FontName + "/" + pl.Locale + " stats=" + perf?.StatsFontName + "/" + perf?.StatsLocale);
        Check("A plant label fill matches FPS/TPS (same family/colour); glyph scale is one size smaller 0.8x, outline stays 1 logical px", perf != null && pl.FillColor == perf.StatsFillColor && pl.IsFillOnlyFont == perf.StatsFontIsFillOnly && pl.OutlinePixelsLogical == 1 && MathF.Abs(pl.FontScaleLogical - 0.8f) < 0.0001f && pl.FontScaleLogical < 1f,
            "labelFill=" + pl.FillColor + " statsFill=" + perf?.StatsFillColor + " fillOnly=" + pl.IsFillOnlyFont + " scale=" + pl.FontScaleLogical + " outline=" + pl.OutlinePixelsLogical);
        var wantStep = Chinese ? 19.2f : 24f;
        Check("A scaled line metrics: " + wantFont + " lineStep=" + wantStep + " (0.8x of stats line advance)", pl.FontName == wantFont && MathF.Abs(pl.LineStepLogical - wantStep) < 0.001f, "font=" + pl.FontName + " lineStep=" + pl.LineStepLogical);
        var unscaledInk = pl.Style!.PlantFont!.InkBounds(pl.DisplayText, 1f);
        var unscaledInkH = unscaledInk.Bottom - unscaledInk.Top;
        var expectedBlockH = unscaledInkH * 0.8f + 2f;
        Check("A single-line block height exactly equals 0.8x the unscaled glyph ink height + 2 logical px outline, and is smaller than the stats-size block", MathF.Abs(pl.LocalInkRect.Size.Y - expectedBlockH) < 0.05f && pl.LocalInkRect.Size.Y < unscaledInkH + 2f && pl.LocalInkRect.Size.Y > 9f, $"ink={pl.LocalInkRect} unscaledInkH={unscaledInkH:0.###} expected={expectedBlockH:0.###}");
        CheckBodyCenter("A peashooter label block is centred ON the peashooter ink bounds centre", pa);
        await CaptureAsync("style_plant_on");

        scene.TogglePlantHealthDisplay();
        await Frames(2);
        Check("A second TogglePlantHealthDisplay closes all plant labels", !scene.PlantHealthDisplayEnabled && CountVisibleLabels(scene) == 0 && !pa.HealthOverlayVisible && !pa2.HealthOverlayVisible,
            "plant=" + scene.PlantHealthDisplayEnabled + " visible=" + CountVisibleLabels(scene));

        scene.ToggleZombieHealthDisplay();
        await Frames(2);
        Check("A ToggleZombieHealthDisplay independently ON: only the 4 zombies show", scene.ZombieHealthDisplayEnabled && !scene.PlantHealthDisplayEnabled && CountVisibleLabels(scene) == 4 && !pa.HealthOverlayVisible && za.HealthOverlayVisible && ca.HealthOverlayVisible && sa.HealthOverlayVisible && ba.HealthOverlayVisible,
            "zombie=" + scene.ZombieHealthDisplayEnabled + " visible=" + CountVisibleLabels(scene));
        Check("A normal Z_01 label is 270/270", za.HealthOverlayText == "270/270", "text=[" + za.HealthOverlayText + "]");
        Check("A Z_01 body state 270/270, no armor", zs != null && zs.BodyHealth == 270 && zs.BodyMaxHealth == 270 && zs.HelmetHealth == 0 && zs.ShieldHealth == 0, "body=" + zs?.BodyHealth + "/" + zs?.BodyMaxHealth);
        var coneExpected = new[] { Class1 + "370/370", "270/270" };
        Check("A conehead Z_02 shows class1 helmet 370/370 then body 270/270", LinesEqual(ca.HealthOverlay!.Lines, coneExpected), "lines=[" + LinesText(ca.HealthOverlay!.Lines) + "] state=" + cs?.HelmetHealth + "/" + cs?.HelmetMaxHealth + " body=" + cs?.BodyHealth + "/" + cs?.BodyMaxHealth);
        Check("A conehead state really has HelmetMax=370 Helmet=370, Shield=0", cs != null && cs.HelmetHealth == 370 && cs.HelmetMaxHealth == 370 && cs.ShieldHealth == 0 && cs.ShieldMaxHealth == 0);
        var shieldExpected = new[] { Class2 + (ss?.ShieldHealth ?? 0) + "/" + (ss?.ShieldMaxHealth ?? 0), "270/270" };
        Check("A shield-door Z_07 shows real class2 shield then body", ss != null && ss.ShieldMaxHealth > 0 && LinesEqual(sa.HealthOverlay!.Lines, shieldExpected), "lines=[" + LinesText(sa.HealthOverlay!.Lines) + "] state shield=" + ss?.ShieldHealth + "/" + ss?.ShieldMaxHealth + " helm=" + ss?.HelmetHealth + "/" + ss?.HelmetMaxHealth);
        var zl = za.HealthOverlay!;
        Check("A zombie labels live in HealthOverlayZombieLayer_row (above the plant layer), same face/outline but 0.8x size", zl.GetParent()?.Name == "HealthOverlayZombieLayer_0" && EffectiveZ(zl) == HealthOverlayRules.ZombieHealthEffectiveZ(0) && EffectiveZ(zl) == HealthOverlayRules.PlantHealthEffectiveZ(0) + (RowBandZ.ZombieHealthLayerOffset - RowBandZ.PlantHealthLayerOffset) && perf != null && zl.FontName == perf.StatsFontName && zl.IsFillOnlyFont == perf.StatsFontIsFillOnly && zl.OutlinePixelsLogical == 1 && MathF.Abs(zl.FontScaleLogical - 0.8f) < 0.0001f && MathF.Abs(zl.LineStepLogical - wantStep) < 0.001f,
            "parent=" + zl.GetParent()?.Name + " labelEff=" + EffectiveZ(zl) + " plantLayerEff=" + HealthOverlayRules.PlantHealthEffectiveZ(0) + " font=" + zl.FontName + " fillOnly=" + zl.IsFillOnlyFont + " scale=" + zl.FontScaleLogical + " outline=" + zl.OutlinePixelsLogical);
        Check("A zombie fill is pure red in CN / red-recoloured same page in EN (never the green stats fill)", Chinese ? zl.FillColor == HealthOverlayStyle.ZombieRed && zl.FillColor != pl.FillColor : zl.IsFillOnlyFont && zl.FillColor == Colors.White && zl.FillColor == perf?.StatsFillColor, "zombieFill=" + zl.FillColor + " plantFill=" + pl.FillColor + " fillOnly=" + zl.IsFillOnlyFont);
        CheckBodyCenter("A normal zombie label block is centred ON the zombie ink bounds centre (not above the head)", za);
        CheckBodyCenter("A conehead 2-line label block is centred ON the conehead ink bounds centre", ca);

        // synthetic both-armor zombie from a real Z_01: public ActorInstance armor state.
        bothS!.HelmetMaxHealth = 120; bothS.HelmetHealth = 120; bothS.HelmetType = 1;
        bothS.ShieldMaxHealth = 220; bothS.ShieldHealth = 220; bothS.ShieldType = 1;
        await Frames(2);
        var bothExpected = new[] { Class2 + "220/220", Class1 + "120/120", "270/270" };
        Check("A both armor: class2 line first, class1 second, body last", LinesEqual(ba.HealthOverlay!.Lines, bothExpected), "lines=[" + LinesText(ba.HealthOverlay!.Lines) + "]");
        Check("A both-armor block is 3 lines and taller than one line, still 0.8x glyphs", ba.HealthOverlay.LineCount == 3 && ba.HealthOverlay.LocalInkRect.Size.Y > zl.LocalInkRect.Size.Y && MathF.Abs(ba.HealthOverlay.LineStepLogical - wantStep) < 0.001f, "height3=" + ba.HealthOverlay.LocalInkRect.Size.Y + " height1=" + zl.LocalInkRect.Size.Y + " step=" + ba.HealthOverlay.LineStepLogical);
        CheckBodyCenter("A both-armor 3-line block as one unit is centred ON the zombie ink bounds centre", ba);
        Check("A all labels of this LevelScene share the same HealthOverlayStyle instance", referenceEqualStyle(pa.HealthOverlay!, za.HealthOverlay!, ba.HealthOverlay!), "shared=" + ReferenceEquals(za.HealthOverlay!.Style, pa.HealthOverlay!.Style));

        scene.TogglePlantHealthDisplay();
        await Frames(2);
        Check("A independent switches: adding plant ON keeps zombie ON", scene.PlantHealthDisplayEnabled && scene.ZombieHealthDisplayEnabled && pa.HealthOverlayVisible && za.HealthOverlayVisible && CountVisibleLabels(scene) == 6, "visible=" + CountVisibleLabels(scene));
        Check("A all visible labels still sit in their own row/kind layers", AllActorNodes(scene).Where(a => a.HealthOverlay != null && a.HealthOverlay.Visible).All(a => a.HealthOverlay!.GetParent()?.Name == (a.State.IsZombie ? HealthOverlayRules.ZombieHealthLayerName(a.Row) : HealthOverlayRules.PlantHealthLayerName(a.Row))));
        await CaptureAsync("style_both_on");

        var absorbed = combat.ApplyShieldOnlyDamage((int)bothH, 50);
        await Frames(2);
        Check("A shield 220 -> 170 live update; helmet/body unchanged", absorbed == 50 && bothS.ShieldHealth == 170 && bothS.HelmetHealth == 120 && bothS.BodyHealth == 270 && LinesEqual(ba.HealthOverlay!.Lines, Class2 + "170/220", Class1 + "120/120", "270/270"), "absorbed=" + absorbed + " lines=[" + LinesText(ba.HealthOverlay!.Lines) + "]");
        var absorbedHelm = combat.ApplyHelmetOnlyDamage((int)bothH, 20);
        await Frames(2);
        Check("A helmet 120 -> 100 live update, shield stays 170", absorbedHelm == 20 && bothS.HelmetHealth == 100 && bothS.ShieldHealth == 170 && LinesEqual(ba.HealthOverlay!.Lines, Class2 + "170/220", Class1 + "100/120", "270/270"), "absorbedHelm=" + absorbedHelm + " lines=[" + LinesText(ba.HealthOverlay!.Lines) + "]");
        combat.ApplyDamageToActor((int)bothH, 170, DamageKind.Normal);
        await Frames(2);
        Check("A shield consumed to 0: class2 line disappears, class1+body remain", bothS.ShieldHealth == 0 && bothS.HelmetHealth == 100 && bothS.BodyHealth == 270 && LinesEqual(ba.HealthOverlay!.Lines, Class1 + "100/120", "270/270"), "state=" + bothS.ShieldHealth + "/" + bothS.HelmetHealth + "/" + bothS.BodyHealth + " lines=[" + LinesText(ba.HealthOverlay!.Lines) + "]");
        combat.ApplyHelmetOnlyDamage((int)bothH, 999);
        await Frames(2);
        Check("A helmet consumed to 0: only body line remains", bothS.HelmetHealth == 0 && LinesEqual(ba.HealthOverlay!.Lines, "270/270"), "lines=[" + LinesText(ba.HealthOverlay!.Lines) + "]");
        combat.ApplyDamageToActor((int)bothH, 20, DamageKind.Normal);
        await Frames(2);
        Check("A body 270 -> 250 live update: 250/270", bothS.BodyHealth == 250 && ba.HealthOverlay != null && ba.HealthOverlay.DisplayText == "250/270", "body=" + bothS.BodyHealth + " text=[" + ba.HealthOverlayText + "]");
        CheckBodyCenter("A after 3-line -> 1-line updates the block stays centred on the body", ba);
        await CaptureAsync("style_armor_consumed");
        combat.ApplyDamageToActor((int)bothH, 1000, DamageKind.Normal);
        await Frames(2);
        Check("A zombie at 0 body health: IsAlive=false and label hidden", bothS.BodyHealth == 0 && !bothS.IsAlive && ba.HealthOverlay != null && !ba.HealthOverlay.Visible && ba.HealthOverlayText.Length == 0, "health=" + bothS.BodyHealth + " alive=" + bothS.IsAlive + " visible=" + ba.HealthOverlay?.Visible + " text=[" + ba.HealthOverlayText + "]");
        combat.ApplyDamageToActor((int)ph, 1000, DamageKind.Normal);
        await Frames(2);
        Check("A plant at 0 health: label hidden (alive false)", ps != null && ps.Health == 0 && !ps.IsAlive && pa.HealthOverlay != null && !pa.HealthOverlay.Visible, "health=" + ps?.Health + " alive=" + ps?.IsAlive + " labelVisible=" + pa.HealthOverlay?.Visible);
        Check("A remaining live labels count drops by the two dead actors", CountVisibleLabels(scene) == 4, "visible=" + CountVisibleLabels(scene));

        var labelNodesBeforePreview = scene.FindChildren(HealthOverlayRules.NodeName, "", true, false).Count;
        var previewPlant = SpawnPreview(scene, "P_01");
        var previewZombie = SpawnPreview(scene, "Z_01");
        await Frames(2);
        previewPlant.SyncVisualFrame(); previewZombie.SyncVisualFrame();
        Check("A preview plant has no health label node and adds none to the row layers", previewPlant.IsPreview && previewPlant.HealthOverlay == null && scene.FindChildren(HealthOverlayRules.NodeName, "", true, false).Count == labelNodesBeforePreview, "isPreview=" + previewPlant.IsPreview + " labelsBefore=" + labelNodesBeforePreview + " after=" + scene.FindChildren(HealthOverlayRules.NodeName, "", true, false).Count);
        Check("A preview zombie has no health label node", previewZombie.IsPreview && previewZombie.HealthOverlay == null && previewZombie.FindChildren(HealthOverlayRules.NodeName, "", true, false).Count == 0, "isPreview=" + previewZombie.IsPreview + " overlay=" + (previewZombie.HealthOverlay != null));
        previewPlant.QueueFree(); previewZombie.QueueFree();
        await Frames(2);

        PauseScene(scene, true, true);
        await Frames(3);
        Check("A pause entered with tree paused", GetTree().Paused && Fld<bool>(scene, "_paused") && Fld<bool>(scene, "_pauseDialog"), "tree=" + GetTree().Paused + " paused=" + Fld<bool>(scene, "_paused"));
        Check("A labels stay Visible and in-tree while paused", pa2.HealthOverlayVisible && za.HealthOverlayVisible && ca.HealthOverlayVisible && sa.HealthOverlayVisible && pa2.HealthOverlay!.IsVisibleInTree() && za.HealthOverlay!.IsVisibleInTree(), "visibleCount=" + CountVisibleLabels(scene));
        var pauseLayer = Fld<LevelDrawLayer>(scene, "_pauseLayer");
        Check("A pause layer (85) is above every visible row health layer", pauseLayer.ZIndex == LevelLayerZ.Pause && EffectiveZ(pauseLayer) > EffectiveZ(za.HealthOverlay!) && EffectiveZ(pauseLayer) > EffectiveZ(pa2.HealthOverlay!) && EffectiveZ(pauseLayer) > HealthOverlayRules.ZombieHealthEffectiveZ(5), "pauseEff=" + EffectiveZ(pauseLayer) + " zombieLabelEff=" + EffectiveZ(za.HealthOverlay!) + " plantLabelEff=" + EffectiveZ(pa2.HealthOverlay!));
        await CaptureAsync("paused_dialog");
        scene.ToggleZombieHealthDisplay();
        await Frames(2);
        Check("A zombie toggle OFF while paused works immediately (actors do not process): zombie labels hidden, plant still visible, still paused", !scene.ZombieHealthDisplayEnabled && scene.PlantHealthDisplayEnabled && !za.HealthOverlayVisible && !ca.HealthOverlayVisible && pa2.HealthOverlayVisible && GetTree().Paused, "visible=" + CountVisibleLabels(scene));
        scene.ToggleZombieHealthDisplay();
        await Frames(2);
        var coneAfterPause = ca.HealthOverlay != null ? LinesText(ca.HealthOverlay.Lines) : "none";
        Check("A zombie toggle ON while paused restores labels with current text, still paused", scene.ZombieHealthDisplayEnabled && za.HealthOverlayVisible && ca.HealthOverlayVisible && ca.HealthOverlay!.IsVisibleInTree() && LinesEqual(ca.HealthOverlay.Lines, coneExpected) && GetTree().Paused, "cone=[" + coneAfterPause + "] paused=" + GetTree().Paused);
        PauseScene(scene, false, false);
        await Frames(3);
        Check("A resume leaves both toggles ON and labels visible", !GetTree().Paused && scene.PlantHealthDisplayEnabled && scene.ZombieHealthDisplayEnabled && pa2.HealthOverlayVisible && za.HealthOverlayVisible, "paused=" + GetTree().Paused);

        typeof(LevelScene).GetMethod("RebuildActorsAndRuntime", Flags)!.Invoke(scene, null);
        await Frames(4);
        Check("A RebuildActorsAndRuntime resets both switches OFF", !scene.PlantHealthDisplayEnabled && !scene.ZombieHealthDisplayEnabled, "plant=" + scene.PlantHealthDisplayEnabled + " zombie=" + scene.ZombieHealthDisplayEnabled);
        Check("A no visible health label or label node survives a runtime rebuild", CountVisibleLabels(scene) == 0 && scene.FindChildren(HealthOverlayRules.NodeName, "", true, false).Count == 0, "visible=" + CountVisibleLabels(scene) + " nodes=" + scene.FindChildren(HealthOverlayRules.NodeName, "", true, false).Count);

        scene.QueueFree();
        await Frames(4);
    }

    private static bool referenceEqualStyle(HealthOverlayLabel a, HealthOverlayLabel b, HealthOverlayLabel c) =>
        ReferenceEquals(a.Style, b.Style) && ReferenceEquals(a.Style, c.Style) && a.Style != null;

    private async Task LayerStructureAsync()
    {
        L("=== B: r141 dedicated row health layers; structure, row0..5 z table, body-centre labels, real-window pixel proof ===");
        var (scene, rt) = await BootBattleAsync("r141_b_rowband", "3-1", 21, PicksRowBand);
        Check("B fresh LevelScene defaults OFF", !scene.PlantHealthDisplayEnabled && !scene.ZombieHealthDisplayEnabled, "plant=" + scene.PlantHealthDisplayEnabled + " zombie=" + scene.ZombieHealthDisplayEnabled);
        var wallH = new long[6]; var zH = new long[6]; var lilyH = new long[6];
        for (var r = 0; r < 6; r++)
        {
            if (rt.Layout.IsWaterRow(r))
            {
                var (lh, ls) = PlantAndGet(rt, "LILY_PAD", 1, r);
                Check($"B water row{r}: real LILY_PAD at (1,{r})", lh != 0, "handle=" + lh);
                lilyH[r] = lh;
            }
            var (wh, ws) = PlantAndGet(rt, "WALL_NUT", 1, r);
            Check($"B row{r}: real WALL_NUT at (1,{r}) (on LILY_PAD for water rows)", wh != 0, "handle=" + wh);
            wallH[r] = wh;
            var (zh, zs) = SpawnAt(scene, rt, "Z_01", 520f + r * 18f, r);
            Freeze(rt, zh);
            Check($"B row{r}: real Z_01 spawned at x={520 + r * 18} and frozen", zh != 0, "handle=" + zh);
            zH[r] = zh;
        }
        var (peaH, peaS) = PlantAndGet(rt, "PEASHOOTER", 3, 1);
        Check("B row1: real PEASHOOTER at (3,1) for plant-layer own-cover/overlap checks", peaH != 0, "handle=" + peaH);
        await Frames(2);
        var z0S = StateOf(rt, zH[0]);
        if (z0S != null) { z0S.HelmetMaxHealth = 120; z0S.HelmetHealth = 120; z0S.HelmetType = 1; z0S.ShieldMaxHealth = 220; z0S.ShieldHealth = 220; z0S.ShieldType = 1; }
        await Frames(2);
        scene.TogglePlantHealthDisplay(); scene.ToggleZombieHealthDisplay();
        await Frames(3);
        var zAct = zH.Select(h => ActorNode(scene, h)!).ToArray();
        var wallAct = wallH.Select(h => ActorNode(scene, h)!).ToArray();
        var peaAct = ActorNode(scene, peaH)!;
        var entityRoot = Fld<Node2D>(scene, "_entityRoot");
        var plantLayers = new Node2D[6]; var zombieLayers = new Node2D[6];
        for (var r = 0; r < 6; r++)
        {
            plantLayers[r] = (Node2D)scene.FindChild(HealthOverlayRules.PlantHealthLayerName(r), true, false)!;
            zombieLayers[r] = (Node2D)scene.FindChild(HealthOverlayRules.ZombieHealthLayerName(r), true, false)!;
        }
        Check("B exactly 12 health row layer nodes exist: 6 HealthOverlayPlantLayer_r + 6 HealthOverlayZombieLayer_r",
            scene.FindChildren(HealthOverlayRules.PlantHealthLayerPrefix + "*", "", true, false).Count == 6 && scene.FindChildren(HealthOverlayRules.ZombieHealthLayerPrefix + "*", "", true, false).Count == 6 && plantLayers.All(x => x != null) && zombieLayers.All(x => x != null),
            "plant=" + scene.FindChildren(HealthOverlayRules.PlantHealthLayerPrefix + "*", "", true, false).Count + " zombie=" + scene.FindChildren(HealthOverlayRules.ZombieHealthLayerPrefix + "*", "", true, false).Count);
        Check("B r139 HealthOverlayLayoutPass node is gone (no dodge/shift pass)", scene.FindChild("HealthOverlayLayoutPass", true, false) == null);

        for (var r = 0; r < 6; r++)
        {
            var pLayer = plantLayers[r]; var zLayer = zombieLayers[r];
            var pEff = EffectiveZ(pLayer); var zEff = EffectiveZ(zLayer); var rowBase = 5 + RowBandZ.Plant(r);
            var layerShape = pLayer != null && zLayer != null && pLayer.Name == HealthOverlayRules.PlantHealthLayerName(r) && zLayer.Name == HealthOverlayRules.ZombieHealthLayerName(r) &&
                             pLayer.GetParent() == entityRoot && zLayer.GetParent() == entityRoot && pLayer.ZIndex == RowBandZ.PlantHealth(r) && zLayer.ZIndex == RowBandZ.ZombieHealth(r) &&
                             pLayer.ZAsRelative && zLayer.ZAsRelative && pLayer.Position == Vector2.Zero && zLayer.Position == Vector2.Zero && pLayer.Visible && zLayer.Visible;
            var relative = pEff == 5 + RowBandZ.PlantHealth(r) && zEff == 5 + RowBandZ.ZombieHealth(r) && zEff == pEff + (RowBandZ.ZombieHealthLayerOffset - RowBandZ.PlantHealthLayerOffset) &&
                           pEff > rowBase + RowBandZ.ParticleSlot && pEff > rowBase + RowBandZ.DustSlot && pEff > rowBase + RowBandZ.MowerSlot && pEff > rowBase + RowBandZ.ProjectileSlot && pEff > rowBase + RowBandZ.HighestActorSlot &&
                           zEff < 5 + RowBandZ.Ice(r + 1) && zEff < 5 + RowBandZ.Plant(r + 1) && zEff < 5 + RowBandZ.ZombieBody(r + 1) && zEff < 5 + RowBandZ.Projectile(r + 1) && zEff < rowBase + RowBandZ.HighestRowOffset;
            var topRow = r < 5 || (pEff == 5 + RowBandZ.PlantHealth(5) && zEff == 5 + RowBandZ.ZombieHealth(5) && zEff < LevelLayerZ.HighestBoardZ && zEff < LevelLayerZ.CursorPreview && zEff < LevelLayerZ.TopUi && zEff < LevelLayerZ.Pause);
            Check($"B row{r}: plantHP layer rel={RowBandZ.PlantHealth(r)} eff={pEff}; zombieHP layer rel={RowBandZ.ZombieHealth(r)} eff={zEff} (zombie above plant); both above same-row core/effects (up to dust RowBandZ.DustSlot); below next row ice RowBandZ.Ice(r+1) and next row core and own highest RowBandZ.HighestRowOffset",
                layerShape && relative && topRow, $"parent={pLayer?.GetParent()?.Name} rel=({pLayer?.ZIndex},{zLayer?.ZIndex}) eff=({pEff},{zEff}) rowBase={rowBase}");
        }

        var hitLayers = Fld<ProjectileParticleLayer[]>(scene, "_hitParticleRowLayers");
        var graveLayers = Fld<ParticleStateLayer[]>(scene, "_graveRiseParticleLayers");
        var projCtl = Fld<LevelProjectileLayer>(scene, "_projectileLayer");
        var mowers = Fld<Dictionary<int, ReanimPlayer>>(scene, "_mowerNodes");
        var hud = Fld<LevelDrawLayer>(scene, "_hudLayer");
        var previewLayer = Fld<Node2D>(scene, "_plantPreviewLayer");
        var pauseLayer = Fld<LevelDrawLayer>(scene, "_pauseLayer");
        var bandsOk = true; var bandsBad = "";
        for (var r = 0; r < 6; r++)
        {
            var hitEff = EffectiveZ(hitLayers[r]); var projEff = EffectiveZ(projCtl.RowLayers[r]); var mowerEff = EffectiveZ(mowers[r]); var graveEff = EffectiveZ(graveLayers[r]);
            var pEff = EffectiveZ(plantLayers[r]); var zEff = EffectiveZ(zombieLayers[r]);
            if (!(hitEff == 5 + RowBandZ.HitParticle(r) && projEff == 5 + RowBandZ.Projectile(r) && mowerEff == 5 + RowBandZ.Mower(r) && graveEff == 5 + RowBandZ.Particle(r) && pEff > graveEff && pEff > hitEff && pEff > projEff && pEff > mowerEff && zEff > pEff))
            { bandsOk = false; bandsBad += $"[row{r} hit={hitEff} proj={projEff} mower={mowerEff} grave={graveEff} pHP={pEff} zHP={zEff}]"; }
        }
        Check("B existing layer bands after RowBandZ stride100 hold for all rows: hit eff=5+HitParticle45, projectile eff=5+Projectile50, mower eff=5+Mower60, grave-rise eff=5+Particle70; health layers sit ABOVE them (plant 5+PlantHealth80, zombie 5+ZombieHealth82)", bandsOk, bandsBad.Length == 0 ? "6/6 row bands intact" : bandsBad);
        Check("B R17 seam: HighestBoardZ590 TopParticle=CursorPreview591 Fog593 AboveFog594 HUD/TopUi595 pause derived; row5 health eff585/587 below all", LevelLayerZ.HighestBoardZ == 590 && LevelLayerZ.TopParticle == 591 && LevelLayerZ.CursorPreview == LevelLayerZ.TopParticle && LevelLayerZ.Fog == 593 && LevelLayerZ.AboveFog == 594 && LevelLayerZ.TopUi == 595 && EffectiveZ(previewLayer) == 591 && EffectiveZ(hud) == 595 && EffectiveZ(pauseLayer) == LevelLayerZ.Pause && HealthOverlayRules.PlantHealthEffectiveZ(5) == 585 && HealthOverlayRules.ZombieHealthEffectiveZ(5) == 587, $"preview={EffectiveZ(previewLayer)} hud={EffectiveZ(hud)} pause={EffectiveZ(pauseLayer)}");

        var all = AllActorNodes(scene).ToList();
        var labelsOk = true; var labelsBad = ""; var centresOk = true; var centresBad = ""; var fontOk = true; var fontBad = "";
        var wantStep = Chinese ? 19.2f : 24f;
        foreach (var actor in all)
        {
            var label = actor.HealthOverlay;
            if (label == null) { labelsOk = false; labelsBad += $"[{actor.Name} null]"; continue; }
            var layer = actor.State.IsZombie ? zombieLayers[actor.Row] : plantLayers[actor.Row];
            var eff = EffectiveZ(label);
            var ok = label.GetParent() == layer && label.GetParent() != actor && layer.ZIndex == (actor.State.IsZombie ? RowBandZ.ZombieHealth(actor.Row) : RowBandZ.PlantHealth(actor.Row)) &&
                     eff == EffectiveZ(layer) && eff == (actor.State.IsZombie ? HealthOverlayRules.ZombieHealthEffectiveZ(actor.Row) : HealthOverlayRules.PlantHealthEffectiveZ(actor.Row)) &&
                     label.ZIndex == 0 && label.ZAsRelative && label.Visible && label.IsVisibleInTree();
            if (!ok) { labelsOk = false; labelsBad += $"[{actor.Name} parent={label.GetParent()?.Name} eff={eff} z={label.ZIndex}]"; }
            var center = BodyCenterState(actor);
            if (!center.Ok) { centresOk = false; centresBad += $"[{actor.Name}: {center.Detail}]"; }
            var fok = MathF.Abs(label.FontScaleLogical - 0.8f) < 0.0001f && label.OutlinePixelsLogical == 1 && MathF.Abs(label.LineStepLogical - wantStep) < 0.001f;
            if (!fok) { fontOk = false; fontBad += $"[{actor.Name} scale={label.FontScaleLogical} outline={label.OutlinePixelsLogical} step={label.LineStepLogical}]"; }
        }
        Check("B every live actor (15: 9 plants incl LILY_PAD/WALL_NUT/PEASHOOTER + 6 zombies) has its label in the correct row/kind layer; label eff==layer eff (RowBandZ plant80+row*100 / zombie82+row*100); all visible", all.Count == 15 && labelsOk, "actors=" + all.Count + " " + labelsBad);
        Check("B all 15 label blocks are centred exactly on their sprite visible ink-bounds centre (0.25 px tolerance) and that centre lies inside the body ink rect (not above the head)", centresOk, centresOk ? "15/15 on-body centre" : centresBad);
        Check("B all 15 labels use 0.8x scaled glyphs, 1 logical px outline, scaled line step " + wantStep, fontOk, fontBad);
        CheckBodyCenter("B row0 both-armor zombie label (3 lines) is on the body centre like the one-line labels", zAct[0]);
        CheckBodyCenter("B row4 PEASHOOTER plant label is on the body centre", peaAct);
        Check("B row0 has a 3-line both-armor zombie label while row1 zombie is 1 line: multiline blocks centre as a unit", zAct[0].HealthOverlay!.LineCount == 3 && zAct[1].HealthOverlay!.LineCount == 1 && zAct[0].HealthOverlay.LocalInkRect.Size.Y > zAct[1].HealthOverlay.LocalInkRect.Size.Y);
        await CaptureAsync("layers_on");

        // Pixel oracle uses probe-only Visible toggles + label position moves; freeze actors first.
        _pixelScene = scene;
        foreach (var actor in AllActorNodes(scene)) actor.SetProcess(false);
        await Frames(2);
        // same-row: choose row0 (3-line HP on top row) and row5 (last row). Below covers all rows 0..4.
        foreach (var r in new[] { 0, 5 })
        {
            var target = zAct[r].HealthOverlay!;
            var s1 = await CoverTestAsync($"r141_above_own_zombie_row{r}", zAct[r].Sprite!, target, $"row{r}:zombieHP>zombie");
            CheckAbove($"C PIXELS row{r}: zombie health text (layer eff {EffectiveZ(target)}) is ABOVE its own same-row zombie sprite (eff {EffectiveZ(zAct[r])})", s1);
            MoveLabelCenterTo(zAct[r], SpriteBoundsCenter(wallAct[r]));
            var s2 = await CoverTestAsync($"r141_above_same_row_plant_row{r}", wallAct[r].Sprite!, target, $"row{r}:zombieHP>plant");
            CheckAbove($"C PIXELS row{r}: zombie health text is ABOVE the same-row WALL_NUT sprite (eff {EffectiveZ(wallAct[r])})", s2);
            var proj = RequestProjectile(rt, "PEA", 300f, r);
            await Frames(2);
            var bulletCenter = new Vector2(proj.X + 14f, proj.Y + 14f);
            MoveLabelCenterTo(zAct[r], bulletCenter);
            var s3 = await CoverTestAsync($"r141_above_same_row_projectile_row{r}", projCtl.RowLayers[r], target, $"row{r}:zombieHP>projectile");
            CheckAbove($"C PIXELS row{r}: zombie health text is ABOVE the same-row real PEA drawn by ProjectileLayerRow_{r} (eff {EffectiveZ(projCtl.RowLayers[r])})", s3);
        }
        var peaLbl = peaAct.HealthOverlay!;
        var sp = await CoverTestAsync("r141_above_plant_hp_own_peashooter", peaAct.Sprite!, peaLbl, "plantHP>ownPlant");
        CheckAbove("C PIXELS: plant HP row layer text (eff 285) is ABOVE its own PEASHOOTER sprite (eff 205)", sp);
        MoveLabelCenterTo(peaAct, SpriteBoundsCenter(zAct[1]));
        var spz = await CoverTestAsync("r141_above_plant_hp_over_same_row_zombie", zAct[1].Sprite!, peaLbl, "plantHP>sameRowZombie");
        CheckAbove("C PIXELS: plant HP text is ABOVE the same-row zombie sprite (plant layer eff 285 > zombie eff 215)", spz);
        // next-row blockers: EVERY row 0..4 against real next-row plant, zombie and projectile.
        for (var r = 0; r < 5; r++)
        {
            var target = zAct[r].HealthOverlay!;
            MoveLabelCenterTo(zAct[r], SpriteBoundsCenter(wallAct[r + 1]));
            var b1 = await CoverTestAsync($"r141_below_next_row_plant_{r}_to_{r + 1}", wallAct[r + 1].Sprite!, target, $"row{r}HP<nextPlant");
            CheckBelow($"C PIXELS row{r}->{r + 1}: row{r} health text (eff {EffectiveZ(target)}) is BELOW the next-row WALL_NUT sprite (eff {EffectiveZ(wallAct[r + 1])})", b1);
            MoveLabelCenterTo(zAct[r], SpriteBoundsCenter(zAct[r + 1]));
            var b2 = await CoverTestAsync($"r141_below_next_row_zombie_{r}_to_{r + 1}", zAct[r + 1].Sprite!, target, $"row{r}HP<nextZombie");
            CheckBelow($"C PIXELS row{r}->{r + 1}: row{r} health text is BELOW the next-row zombie sprite (eff {EffectiveZ(zAct[r + 1])})", b2);
            var p = RequestProjectile(rt, "PEA", 410f, r + 1);
            await Frames(2);
            MoveLabelCenterTo(zAct[r], new Vector2(p.X + 14f, p.Y + 14f));
            var b3 = await CoverTestAsync($"r141_below_next_row_projectile_{r}_to_{r + 1}", projCtl.RowLayers[r + 1], target, $"row{r}HP<nextProjectile");
            CheckBelow($"C PIXELS row{r}->{r + 1}: row{r} health text is BELOW the next-row real PEA layer ProjectileLayerRow_{r + 1} (eff {EffectiveZ(projCtl.RowLayers[r + 1])})", b3);
        }
        Check("C row5 has no next row: row5 health layers 585/587 remain below CursorPreview 592/HUD 594 (structural checks above) and below none of absent row6; row0..4 next-row pixels all checked", !HealthOverlayRules.HasNextRow(5));
        _pixelScene = null;
        scene.QueueFree();
        await Frames(4);
    }

    private static Vector2 SpriteBoundsCenter(Actor actor)
    {
        if (actor.Sprite != null && actor.Sprite.TryGetCurrentInkBounds(out var b) && b.Size.X > 0.5f && b.Size.Y > 0.5f)
            return actor.Position + b.Position + b.Size * 0.5f;
        throw new InvalidOperationException("no ink bounds for " + actor.Name);
    }

    private static void MoveLabelCenterTo(Actor actor, Vector2 worldCenter)
    {
        var label = actor.HealthOverlay!;
        label.Position = worldCenter - label.InkCenterLocal;
    }

    private readonly record struct CoverStat(int Overlap, int Visible, int Hidden, int CoverPixels, int LabelFootprint, double StrengthRatio);
    private LevelScene? _pixelScene;

    private async Task<CoverStat> CoverTestAsync(string name, CanvasItem cover, HealthOverlayLabel label, string kind)
    {
        var scene = _pixelScene ?? throw new InvalidOperationException("pixel scene not set");
        var allLabels = AllActorNodes(scene).Select(a => a.HealthOverlay).Where(l => l != null).Cast<HealthOverlayLabel>().ToList();
        var savedOther = allLabels.Where(l => !ReferenceEquals(l, label)).ToDictionary(l => l, l => l.Visible);
        foreach (var l in savedOther.Keys) l.Visible = false;
        var originalCoverVisible = cover.Visible;
        var originalLabelVisible = label.Visible;
        cover.Visible = false; label.Visible = false; await Frames(1); var baseImg = await CaptureAsync(name + "_base");
        cover.Visible = true; await Frames(1); var coverImg = await CaptureAsync(name + "_cover");
        cover.Visible = false; label.Visible = true; await Frames(1); var labelImg = await CaptureAsync(name + "_label");
        cover.Visible = true; await Frames(1); var bothImg = await CaptureAsync(name + "_both");
        cover.Visible = originalCoverVisible; label.Visible = originalLabelVisible;
        foreach (var pair in savedOther) pair.Key.Visible = pair.Value;
        await Frames(1);
        foreach (var img in new[] { baseImg, coverImg, labelImg, bothImg })
            if (img.GetFormat() != Image.Format.Rgba8) img.Convert(Image.Format.Rgba8);
        var w = baseImg.GetWidth(); var h = baseImg.GetHeight();
        var a = baseImg.GetData(); var c = coverImg.GetData(); var labBytes = labelImg.GetData(); var b = bothImg.GetData();
        // r43: the persistent bottom-left FPS/TPS readout is still visible in the captured frame even though
        // MenuSettings.ShowPerformanceStats=false was logged; its changing digits pollute whole-frame diffs.
        // It is not a cover or a health label: exclude only that physical ROI (wide 1280x720 ink x<=90,y>=648;
        // mask x<200,y>=600). At 4:3 the screenshot is h=600, so the mask is empty and that oracle is unchanged.
        bool IsPerfHudPixel(int byteOffset)
        {
            var pixel = byteOffset >> 2;
            var px = pixel % w;
            var py = pixel / w;
            return px < 200 && py >= 600;
        }
        int MaxDelta(byte[] x, byte[] y, int i)
        {
            var d = Math.Abs(x[i] - y[i]);
            d = Math.Max(d, Math.Abs(x[i + 1] - y[i + 1]));
            d = Math.Max(d, Math.Abs(x[i + 2] - y[i + 2]));
            d = Math.Max(d, Math.Abs(x[i + 3] - y[i + 3]));
            return d;
        }
        int overlap = 0, visible = 0, hidden = 0, coverPixels = 0, footprint = 0;
        long bothDeltaSum = 0, labelDeltaSum = 0;
        for (var i = 0; i < a.Length; i += 4)
        {
            if (IsPerfHudPixel(i)) continue;
            var coverPaints = MaxDelta(c, a, i) > 2;
            var labelPaints = MaxDelta(labBytes, a, i) > 2;
            if (coverPaints) coverPixels++;
            if (labelPaints) footprint++;
            if (coverPaints && labelPaints)
            {
                overlap++;
                if (MaxDelta(b, c, i) > 2) visible++; else hidden++;
                for (var k = 0; k < 3; k++)
                {
                    bothDeltaSum += Math.Abs(b[i + k] - c[i + k]);
                    labelDeltaSum += Math.Abs(labBytes[i + k] - a[i + k]);
                }
            }
        }
        var strengthRatio = (double)bothDeltaSum / Math.Max(1L, labelDeltaSum);
        var stat = new CoverStat(overlap, visible, hidden, coverPixels, footprint, strengthRatio);
        var strengthText = strengthRatio.ToString("0.###", CultureInfo.InvariantCulture);
        _statLines.Add(string.Join("\t", _tag, name, kind, overlap, visible, hidden, coverPixels, footprint, strengthText));
        L($"C stat {name} kind={kind} overlap={overlap} labelVisibleOnCover={visible} hiddenByCover={hidden} coverPixels={coverPixels} labelFootprint={footprint} strengthRatio={strengthText} image={w}x{h}");
        return stat;
    }

    // Added-label strength over the overlap: full label contribution above cover (observed >=0.553);
    // only alpha bleed-through below cover (observed <=0.373; raw visible pixel count can exceed hidden
    // on small translucent PEA/shadow edges, so StrengthRatio is the decisive statistic).
    private void CheckAbove(string name, CoverStat s) =>
        Check(name, s.Overlap >= 40 && s.Visible > 0 && s.StrengthRatio >= 0.48, $"overlap={s.Overlap} labelVisibleOnCover={s.Visible} hiddenByCover={s.Hidden} strengthRatio={s.StrengthRatio:0.###}");

    private void CheckBelow(string name, CoverStat s) =>
        Check(name, s.Overlap >= 40 && s.StrengthRatio <= 0.42, $"overlap={s.Overlap} labelVisibleOnCover={s.Visible} hiddenByCover={s.Hidden} strengthRatio={s.StrengthRatio:0.###}");

    private static BattleProjectile RequestProjectile(LevelRuntime rt, string id, float x, int row, float speed = 3.33f, int damage = 20)
    {
        var rowY = BoardGeometry.GridToPixelY(0, row, rt.Layout.Terrain);
        var before = rt.Projectiles.Count;
        rt.SpawnProjectile(new ActorProjectileRequest(0, id, x, rowY + 40f, row, speed, damage));
        if (rt.Projectiles.Count != before + 1) throw new InvalidOperationException("projectile request did not append " + id);
        return rt.Projectiles[^1];
    }

    private static int MaxRgbaDelta(byte[] x, byte[] y, int i)
    {
        var d = Math.Abs(x[i] - y[i]);
        d = Math.Max(d, Math.Abs(x[i + 1] - y[i + 1]));
        d = Math.Max(d, Math.Abs(x[i + 2] - y[i + 2]));
        d = Math.Max(d, Math.Abs(x[i + 3] - y[i + 3]));
        return d;
    }

    private static int CountChangedPixels(Image aImage, Image bImage)
    {
        if (aImage.GetFormat() != Image.Format.Rgba8) aImage.Convert(Image.Format.Rgba8);
        if (bImage.GetFormat() != Image.Format.Rgba8) bImage.Convert(Image.Format.Rgba8);
        var a = aImage.GetData(); var b = bImage.GetData();
        var n = 0;
        for (var i = 0; i < a.Length; i += 4)
            if (MaxRgbaDelta(a, b, i) > 2) n++;
        return n;
    }

    private async Task<int[]> LabelContributionTestAsync(string name, params HealthOverlayLabel[] group)
    {
        var scene = _pixelScene ?? throw new InvalidOperationException("pixel scene not set");
        var allLabels = AllActorNodes(scene).Select(a => a.HealthOverlay).Where(l => l != null).Cast<HealthOverlayLabel>().ToList();
        var others = allLabels.Where(l => !group.Contains(l)).ToList();
        var savedOther = others.ToDictionary(l => l, l => l.Visible);
        var savedGroup = group.ToDictionary(l => l, l => l.Visible);
        foreach (var l in others) l.Visible = false;
        foreach (var l in group) l.Visible = true;
        await Frames(1);
        var allImg = await CaptureAsync(name + "_all");
        var counts = new List<int>();
        for (var i = 0; i < group.Length; i++)
        {
            group[i].Visible = false;
            await Frames(1);
            var without = await CaptureAsync(name + "_without_" + i);
            group[i].Visible = true;
            await Frames(1);
            var changed = CountChangedPixels(allImg, without);
            counts.Add(changed);
            L($"C label contribution {name} idx={i} changedPixels={changed} text=[{Flat(group[i].DisplayText)}]");
        }
        foreach (var pair in savedOther) pair.Key.Visible = pair.Value;
        foreach (var pair in savedGroup) pair.Key.Visible = pair.Value;
        await Frames(1);
        _labelStatLines.Add(string.Join("\t", _tag, name, "label-contribution", 0, 0, 0, counts.Min(), counts.Max()));
        return counts.ToArray();
    }

    private async Task<(int Overlap, int CloserUpper, int CloserLower)> LabelAboveLabelAsync(string name, HealthOverlayLabel upper, HealthOverlayLabel lower)
    {
        var scene = _pixelScene ?? throw new InvalidOperationException("pixel scene not set");
        var allLabels = AllActorNodes(scene).Select(a => a.HealthOverlay).Where(l => l != null).Cast<HealthOverlayLabel>().ToList();
        var others = allLabels.Where(l => !ReferenceEquals(l, upper) && !ReferenceEquals(l, lower)).ToList();
        var savedOther = others.ToDictionary(l => l, l => l.Visible);
        var savedUpper = upper.Visible; var savedLower = lower.Visible;
        foreach (var l in others) l.Visible = false;
        upper.Visible = false; lower.Visible = false; await Frames(1); var baseImg = await CaptureAsync(name + "_base");
        upper.Visible = true; lower.Visible = false; await Frames(1); var upperImg = await CaptureAsync(name + "_upperOnly");
        upper.Visible = false; lower.Visible = true; await Frames(1); var lowerImg = await CaptureAsync(name + "_lowerOnly");
        upper.Visible = true; lower.Visible = true; await Frames(1); var bothImg = await CaptureAsync(name + "_both");
        upper.Visible = savedUpper; lower.Visible = savedLower;
        foreach (var pair in savedOther) pair.Key.Visible = pair.Value;
        await Frames(1);
        foreach (var img in new[] { baseImg, upperImg, lowerImg, bothImg })
            if (img.GetFormat() != Image.Format.Rgba8) img.Convert(Image.Format.Rgba8);
        var a = baseImg.GetData(); var u = upperImg.GetData(); var lowBytes = lowerImg.GetData(); var b = bothImg.GetData();
        int overlap = 0, closerUpper = 0, closerLower = 0;
        for (var i = 0; i < a.Length; i += 4)
        {
            var upperPaints = MaxRgbaDelta(u, a, i) > 2;
            var lowerPaints = MaxRgbaDelta(lowBytes, a, i) > 2;
            if (!upperPaints || !lowerPaints) continue;
            overlap++;
            var du = MaxRgbaDelta(b, u, i);
            var dl = MaxRgbaDelta(b, lowBytes, i);
            if (du < dl) closerUpper++; else if (dl < du) closerLower++;
        }
        _labelStatLines.Add(string.Join("\t", _tag, name, "label-over-label", overlap, closerUpper, closerLower, 0, 0));
        L($"C label-over-label {name} overlap={overlap} closerToUpper={closerUpper} closerToLower={closerLower} upperParent={upper.GetParent()?.Name} lowerParent={lower.GetParent()?.Name}");
        return (overlap, closerUpper, closerLower);
    }

    private async Task PixelOcclusionAsync()
    {
        L("=== C: r141 label overlap is preserved; same-row zombie text over plant text; three overlapping zombie labels all draw ===");
        L("C oracle mask: CoverTest excludes dynamic FPS/TPS pixels x<200 && y>=600 (wide h=720); 4:3 h=600 is unaffected; z/thresholds unchanged");
        MenuSettings.ShowPerformanceStats = false;
        PerformanceDisplay.Instance?.RefreshFromSettings("r141-probe-pixel-isolation");
        await Frames(2);
        var (scene, rt) = await BootBattleAsync("r141_c_labels", "3-1", 21, Picks31);
        _pixelScene = scene;
        var (peaH, peaS) = PlantAndGet(rt, "PEASHOOTER", 1, 4);
        Check("C plant PEASHOOTER at (1,4)", peaH != 0);
        var (wallH, wallS) = PlantAndGet(rt, "WALL_NUT", 5, 4);
        Check("C plant WALL_NUT at (5,4)", wallH != 0);
        SetProp(peaS!, "Health", 270);
        var (zAH, zAS) = SpawnAt(scene, rt, "Z_01", 600f, 4); Freeze(rt, zAH);
        var (zBH, zBS) = SpawnAt(scene, rt, "Z_01", 600f, 4); Freeze(rt, zBH);
        var (zCH, zCS) = SpawnAt(scene, rt, "Z_01", 600f, 4); Freeze(rt, zCH);
        await Frames(2);
        zBS!.HelmetMaxHealth = 120; zBS.HelmetHealth = 120; zBS.HelmetType = 1;
        zCS!.HelmetMaxHealth = 120; zCS.HelmetHealth = 120; zCS.HelmetType = 1;
        zCS.ShieldMaxHealth = 220; zCS.ShieldHealth = 220; zCS.ShieldType = 1;
        await Frames(2);
        scene.TogglePlantHealthDisplay(); scene.ToggleZombieHealthDisplay();
        await Frames(3);
        var peaAct = ActorNode(scene, peaH)!; var wallAct = ActorNode(scene, wallH)!;
        var zA = ActorNode(scene, zAH)!; var zB = ActorNode(scene, zBH)!; var zC = ActorNode(scene, zCH)!;
        var lA = zA.HealthOverlay!; var lB = zB.HealthOverlay!; var lC = zC.HealthOverlay!;
        Check("C three overlapping row4 zombies: labels are 1/2/3 lines: 270/270; helmet+body; both+helmet+body",
            LinesEqual(lA.Lines, "270/270") && LinesEqual(lB.Lines, Class1 + "120/120", "270/270") && LinesEqual(lC.Lines, Class2 + "220/220", Class1 + "120/120", "270/270"),
            "A=[" + LinesText(lA.Lines) + "] B=[" + LinesText(lB.Lines) + "] C=[" + LinesText(lC.Lines) + "]");
        Check("C all three zombie labels + two plant labels are visible; zombie labels share HealthOverlayZombieLayer_4 eff487, plant labels share HealthOverlayPlantLayer_4 eff485", CountVisibleLabels(scene) == 5 && lA.Visible && lB.Visible && lC.Visible && peaAct.HealthOverlay!.Visible && wallAct.HealthOverlay!.Visible && lA.GetParent()?.Name == "HealthOverlayZombieLayer_4" && lB.GetParent() == lA.GetParent() && lC.GetParent() == lA.GetParent() && peaAct.HealthOverlay!.GetParent()?.Name == "HealthOverlayPlantLayer_4" && wallAct.HealthOverlay!.GetParent() == peaAct.HealthOverlay!.GetParent() && EffectiveZ(lA) == HealthOverlayRules.ZombieHealthEffectiveZ(4) && EffectiveZ(lB) == HealthOverlayRules.ZombieHealthEffectiveZ(4) && EffectiveZ(lC) == HealthOverlayRules.ZombieHealthEffectiveZ(4) && EffectiveZ(peaAct.HealthOverlay!) == HealthOverlayRules.PlantHealthEffectiveZ(4) && EffectiveZ(wallAct.HealthOverlay!) == HealthOverlayRules.PlantHealthEffectiveZ(4),
            "visible=" + CountVisibleLabels(scene) + " zLayers=" + lA.GetParent()?.Name + "/" + lB.GetParent()?.Name + "/" + lC.GetParent()?.Name + " effs=" + EffectiveZ(lA) + "/" + EffectiveZ(lB) + "/" + EffectiveZ(lC) + "/" + EffectiveZ(peaAct.HealthOverlay!) + "/" + EffectiveZ(wallAct.HealthOverlay!));
        var rA = new Rect2(lA.Position + lA.LocalInkRect.Position, lA.LocalInkRect.Size);
        var rB = new Rect2(lB.Position + lB.LocalInkRect.Position, lB.LocalInkRect.Size);
        var rC = new Rect2(lC.Position + lC.LocalInkRect.Position, lC.LocalInkRect.Size);
        static bool RectOverlap(Rect2 a, Rect2 b) => MathF.Min(a.End.X, b.End.X) > MathF.Max(a.Position.X, b.Position.X) && MathF.Min(a.End.Y, b.End.Y) > MathF.Max(a.Position.Y, b.Position.Y);
        Check("C three same-type same-x overlapping zombies have natural label centres within 12 px (animation phase) and all three natural ink rectangles overlap pairwise (no probe moving yet)", LabelCenterWorld(lA).DistanceTo(LabelCenterWorld(lB)) < 12f && LabelCenterWorld(lA).DistanceTo(LabelCenterWorld(lC)) < 12f && RectOverlap(rA, rB) && RectOverlap(rA, rC) && RectOverlap(rB, rC), $"A={LabelCenterWorld(lA)} B={LabelCenterWorld(lB)} C={LabelCenterWorld(lC)} rectA={rA} rectB={rB} rectC={rC}");
        CheckBodyCenter("C row4 zombie A label on body centre", zA);
        CheckBodyCenter("C row4 zombie B (2 lines) label on body centre", zB);
        CheckBodyCenter("C row4 zombie C (3 lines) label on body centre", zC);
        CheckBodyCenter("C row4 peashooter label on body centre (270/300)", peaAct);
        Check("C peashooter label text 270/300 and WALL_NUT 4000/4000", peaAct.HealthOverlayText == "270/300" && wallAct.HealthOverlayText == "4000/4000", "pea=[" + peaAct.HealthOverlayText + "] wall=[" + wallAct.HealthOverlayText + "]");

        foreach (var actor in AllActorNodes(scene)) actor.SetProcess(false);
        await Frames(2);
        Check("C all 3 overlapping zombie label nodes still Visible after frozen frames (none skipped/hidden by any layout pass)", lA.Visible && lB.Visible && lC.Visible && lA.IsVisibleInTree() && lB.IsVisibleInTree() && lC.IsVisibleInTree() && CountVisibleLabels(scene) == 5, "visible=" + CountVisibleLabels(scene));

        var counts = await LabelContributionTestAsync("c_three_overlapping_zombie_labels", lA, lB, lC);
        Check("C PIXELS: three overlapping same-row zombie labels ALL contribute visible pixels when all are drawn (hiding each one changes the composite); overlap is preserved, none is skipped", counts.Length == 3 && counts.All(c => c > 0), "contributionPixels=[" + string.Join(",", counts) + "]");
        await Frames(4);
        Check("C all three overlapping zombie labels still visible and in-tree after extra frames (no timer/layout removes them)", lA.Visible && lB.Visible && lC.Visible && lA.IsVisibleInTree() && lB.IsVisibleInTree() && lC.IsVisibleInTree() && CountVisibleLabels(scene) == 5, "visible=" + CountVisibleLabels(scene));

        MoveLabelCenterTo(peaAct, LabelCenterWorld(lA));
        var lo = await LabelAboveLabelAsync("c_zombie_label_over_plant_label_row4", lA, peaAct.HealthOverlay!);
        Check("C PIXELS: same-row zombie health text (layer eff 487) is drawn ABOVE same-row plant health text (layer eff 485) where they overlap; both stay present", lo.Overlap >= 20 && lo.CloserUpper > lo.CloserLower && lo.CloserUpper * 2 >= lo.Overlap && EffectiveZ(lA) == EffectiveZ(peaAct.HealthOverlay!) + (RowBandZ.ZombieHealthLayerOffset - RowBandZ.PlantHealthLayerOffset), $"overlap={lo.Overlap} closerToZombieUpper={lo.CloserUpper} closerToPlantLower={lo.CloserLower}");

        MoveLabelCenterTo(wallAct, LabelCenterWorld(peaAct.HealthOverlay!));
        var pCounts = await LabelContributionTestAsync("c_two_overlapping_plant_labels", peaAct.HealthOverlay!, wallAct.HealthOverlay!);
        Check("C PIXELS: two overlapping plant-layer labels (different widths 270/300 and 4000/4000) both draw; hiding either changes the composite", pCounts.Length == 2 && pCounts.All(c => c > 0), "contributionPixels=[" + string.Join(",", pCounts) + "]");
        Check("C all 5 labels (3 zombies + 2 plants) remain visible at the end, directly overlapping where probe placed them", CountVisibleLabels(scene) == 5 && lA.IsVisibleInTree() && lB.IsVisibleInTree() && lC.IsVisibleInTree() && peaAct.HealthOverlay!.IsVisibleInTree() && wallAct.HealthOverlay!.IsVisibleInTree(), "visible=" + CountVisibleLabels(scene));
        _pixelScene = null;
        scene.QueueFree();
        await Frames(4);
    }

    private async Task SquashAsync()
    {
        L("=== D: natural SQUASH rise keeps row-layer health text ABOVE the raised plant; label follows body centre ===");
        var (scene, rt) = await BootBattleAsync("r141_d_squash", "3-2", 22, Picks32);
        Check("D SQUASH planted at (4,4)", Plant(rt, "SQUASH", 4, 4));
        var (sqH, sq) = ActorAtCell(rt, 4, 4);
        var (zh, zs) = SpawnAt(scene, rt, "Z_01", 350f, 4); Freeze(rt, zh);
        await Frames(2);
        var sqNode = ActorNode(scene, sqH); var zNode = ActorNode(scene, zh);
        Check("D actor nodes exist; ordinary squash is ZIndex 400/eff405 and target zombie 410/eff415", sqNode != null && zNode != null && sqNode.ZIndex == RowBandZ.Plant(4) && EffectiveZ(sqNode) == 5 + RowBandZ.Plant(4) && zNode.ZIndex == RowBandZ.ZombieBody(4) && EffectiveZ(zNode) == 5 + RowBandZ.ZombieBody(4), "sq=" + sqNode?.ZIndex + " z=" + zNode?.ZIndex);
        scene.TogglePlantHealthDisplay(); scene.ToggleZombieHealthDisplay();
        await Frames(2);
        var label = sqNode!.HealthOverlay!; var zLabel = zNode!.HealthOverlay!;
        Check("D squash label lives in HealthOverlayPlantLayer_4 eff485; zombie label in HealthOverlayZombieLayer_4 eff487; ordinary squash actor is eff405",
            label.Visible && label.GetParent()?.Name == "HealthOverlayPlantLayer_4" && EffectiveZ(label) == HealthOverlayRules.PlantHealthEffectiveZ(4) && HealthOverlayRules.PlantHealthEffectiveZ(4) == 5 + RowBandZ.PlantHealth(4) && EffectiveZ(zLabel) == HealthOverlayRules.ZombieHealthEffectiveZ(4) && zLabel.GetParent()?.Name == "HealthOverlayZombieLayer_4" && EffectiveZ(sqNode) == 5 + RowBandZ.Plant(4),
            "sqLabelParent=" + label.GetParent()?.Name + " eff=" + EffectiveZ(label) + " zLabelEff=" + EffectiveZ(zLabel) + " actorEff=" + EffectiveZ(sqNode));
        CheckBodyCenter("D ordinary squash label centred on squash ink bounds centre", sqNode);
        CheckBodyCenter("D same-row target zombie label centred on its body", zNode!);
        var guard = 0;
        while (sq!.State == SquashComponent.StateNotReady && guard++ < 30) rt.Step();
        guard = 0;
        while (!(sq.State == SquashComponent.StatePreLaunch && sq.StateTimer == 1) && guard++ < 400) rt.Step();
        Check("D PRE_LAUNCH timer1: actor still Z400/eff405; row health layers remain eff485/487 (not tied to actor Z)", sq.State == SquashComponent.StatePreLaunch && sq.StateTimer == 1 && sqNode.ZIndex == RowBandZ.Plant(4) && EffectiveZ(sqNode) == 5 + RowBandZ.Plant(4) && EffectiveZ(label) == HealthOverlayRules.PlantHealthEffectiveZ(4) && EffectiveZ(zLabel) == HealthOverlayRules.ZombieHealthEffectiveZ(4), "state=" + sq.State + " timer=" + sq.StateTimer + " actorZ=" + sqNode.ZIndex + " labelEff=" + EffectiveZ(label));
        await Frames(1);
        CheckBodyCenter("D PRE_LAUNCH squash label on body centre", sqNode);
        rt.Step();
        Check("D natural STATE_SQUASH_RISING timer50: actor rises to Z470/eff475, but health text stays on plantHP row layer eff485 -> still ABOVE the raised squash", sq.State == SquashComponent.StateRising && sq.StateTimer == 50 && sqNode.ZIndex == RowBandZ.Particle(4) && EffectiveZ(sqNode) == 5 + RowBandZ.Particle(4) && EffectiveZ(label) == HealthOverlayRules.PlantHealthEffectiveZ(4) && EffectiveZ(label) > EffectiveZ(sqNode) && label.GetParent()?.Name == "HealthOverlayPlantLayer_4", "state=" + sq.State + " timer=" + sq.StateTimer + " actorZ=" + sqNode.ZIndex + " actorEff=" + EffectiveZ(sqNode) + " labelEff=" + EffectiveZ(label));
        Check("D zombie health text (row4 zombieHP layer eff487) is above the squash plant text (eff485) and above the raised squash actor (eff475)", EffectiveZ(zLabel) == HealthOverlayRules.ZombieHealthEffectiveZ(4) && EffectiveZ(zLabel) > EffectiveZ(label) && EffectiveZ(zLabel) > EffectiveZ(sqNode), $"sqLabel={EffectiveZ(label)} zLabel={EffectiveZ(zLabel)} sqActor={EffectiveZ(sqNode)}");
        await Frames(1);
        CheckBodyCenter("D rising t0 squash label still centred on the moved body ink centre", sqNode);
        var grave = Fld<ParticleStateLayer[]>(scene, "_graveRiseParticleLayers")[4];
        var projRow = Fld<LevelProjectileLayer>(scene, "_projectileLayer").RowLayers[4];
        Check("D same-row grave-rise layer / raised squash band eff475, projectile row layer eff455: both below plantHP eff485/zombieHP eff487; dust75 (eff480) also below plantHP", EffectiveZ(grave) == 5 + RowBandZ.Particle(4) && EffectiveZ(projRow) == 5 + RowBandZ.Projectile(4) && EffectiveZ(label) == HealthOverlayRules.PlantHealthEffectiveZ(4) && EffectiveZ(label) > EffectiveZ(grave) && EffectiveZ(label) > EffectiveZ(projRow) && EffectiveZ(label) > 5 + RowBandZ.Dust(4), $"grave={EffectiveZ(grave)} proj={EffectiveZ(projRow)} plantHP={EffectiveZ(label)}");
        Check("D row4 health layers remain below next row (row5) plant/zombie/projectile (eff505/515/555) and HUD594", EffectiveZ(label) < 5 + RowBandZ.Plant(5) && EffectiveZ(zLabel) < 5 + RowBandZ.Plant(5) && EffectiveZ(zLabel) < LevelLayerZ.HighestBoardZ && EffectiveZ(zLabel) < EffectiveZ(Fld<LevelDrawLayer>(scene, "_hudLayer")), $"plantHP={EffectiveZ(label)} zombieHP={EffectiveZ(zLabel)}");
        await CaptureAsync("squash_rising_t0");
        guard = 0;
        while (sq.State == SquashComponent.StateRising && sq.StateTimer > 20 && guard++ < 100)
        {
            rt.Step();
            if (EffectiveZ(label) != HealthOverlayRules.PlantHealthEffectiveZ(4) || label.GetParent()?.Name != "HealthOverlayPlantLayer_4") Check("D label must stay in plant health layer eff485 every rising tick", false, "timer=" + sq.StateTimer + " eff=" + EffectiveZ(label));
        }
        Check("D rising apex timer20: actor Z470/eff475, label still row layer eff485 above it and body-centre aligned after moving to the jump apex", sq.State == SquashComponent.StateRising && sq.StateTimer == 20 && sqNode.ZIndex == RowBandZ.Particle(4) && EffectiveZ(label) == HealthOverlayRules.PlantHealthEffectiveZ(4) && EffectiveZ(label) > EffectiveZ(sqNode), "state=" + sq.State + " timer=" + sq.StateTimer + " actorZ=" + sqNode.ZIndex + " labelEff=" + EffectiveZ(label) + " pos=" + sqNode.Position);
        CheckBodyCenter("D rising apex squash label centred on the jumping squash ink bounds centre", sqNode);
        await CaptureAsync("squash_rising_apex");
        scene.QueueFree();
        await Frames(4);
    }
}
