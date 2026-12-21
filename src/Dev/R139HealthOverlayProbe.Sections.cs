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
        var catalogField = typeof(ActorSceneBridge).GetField("_catalog", Flags)!;
        var catalog = (ActorCatalog)catalogField.GetValue(bridge)!;
        var library = Fld<LevelAssets>(scene, "_assets").ReanimLibrary!;
        var entityLayer = Fld<Node2D>(scene, "_entityLayer");
        ActorId.TryParse(actorId, out var id);
        return Actor.Spawn(id, catalog, library, 260f, 360f, 1, column: 0, aiEnabled: false, isPreview: true, host: bridge, parent: entityLayer);
    }

    private async Task LifecycleTextAsync()
    {
        L("=== A: lifecycle, switches, live text/armor updates, style parity ===");
        var (scene, rt) = await BootBattleAsync("r139_a_lifecycle", "3-1", 21, Picks31);
        var combat = (IActorCombatBridge)rt.Bridge;
        Check("A default plant switch OFF on fresh LevelScene", scene.PlantHealthDisplayEnabled == false, "PlantHealthDisplayEnabled=" + scene.PlantHealthDisplayEnabled);
        Check("A default zombie switch OFF on fresh LevelScene", scene.ZombieHealthDisplayEnabled == false, "ZombieHealthDisplayEnabled=" + scene.ZombieHealthDisplayEnabled);
        Check("A no health label visible before any toggle", CountVisibleLabels(scene) == 0, "visible=" + CountVisibleLabels(scene));

        Check("A plant PEASHOOTER at (1,0)", Plant(rt, "PEASHOOTER", 1, 0));
        var (ph, ps) = ActorAtCell(rt, 1, 0);
        combat.ApplyDamageToActor((int)ph, 100, DamageKind.Normal);
        Check("A peashooter real damage 300 -> 200 (max 300)", ps != null && ps.Health == 200 && ps.MaxHealth == 300, "hp=" + ps?.Health + "/" + ps?.MaxHealth);
        Check("A plant second PEASHOOTER at (3,0)", Plant(rt, "PEASHOOTER", 3, 0));
        var (ph2, ps2) = ActorAtCell(rt, 3, 0);
        Check("A second peashooter full 300/300", ps2 != null && ps2.Health == 300 && ps2.MaxHealth == 300, "hp=" + ps2?.Health + "/" + ps2?.MaxHealth);

        var (zh, zs) = SpawnAt(scene, rt, "Z_01", 600f, 0);
        Freeze(rt, zh);
        var (ch, cs) = SpawnAt(scene, rt, "Z_02", 640f, 1);
        Freeze(rt, ch);
        var (sh, ss) = SpawnAt(scene, rt, "Z_07", 640f, 4);
        Freeze(rt, sh);
        var (bothH, bothS) = SpawnAt(scene, rt, "Z_01", 640f, 5);
        Freeze(rt, bothH);
        await Frames(2);
        var pa = ActorNode(scene, ph)!;
        var pa2 = ActorNode(scene, ph2)!;
        var za = ActorNode(scene, zh)!;
        var ca = ActorNode(scene, ch)!;
        var sa = ActorNode(scene, sh)!;
        var ba = ActorNode(scene, bothH)!;
        Check("A every battle Actor received a HealthOverlayLabel child (created hidden)", pa.HealthOverlay != null && pa2.HealthOverlay != null && za.HealthOverlay != null && ca.HealthOverlay != null && sa.HealthOverlay != null && ba.HealthOverlay != null,
            "labelNodes=" + CountLabelNodes(scene) + " actors=" + AllActorNodes(scene).Count());
        Check("A labels start hidden (Visible=false)", AllActorNodes(scene).Where(a => a.HealthOverlay != null).All(a => !a.HealthOverlay!.Visible));

        // stats readout for the SAME live locale -> real font/colour parity source.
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
        Check("A plant label uses the same face as FPS/TPS", perf != null && pl.FontName == perf.StatsFontName && pl.Locale == perf.StatsLocale, "label=" + pl.FontName + "/" + pl.Locale + " stats=" + perf?.StatsFontName + "/" + perf?.StatsLocale);
        Check("A plant label fill/outline exactly match FPS/TPS (same font family/size/outline style+colour)", perf != null && pl.FillColor == perf.StatsFillColor && pl.IsFillOnlyFont == perf.StatsFontIsFillOnly && pl.OutlinePixelsLogical == 1 && pl.FontScaleLogical == 1f,
            "labelFill=" + pl.FillColor + " statsFill=" + perf?.StatsFillColor + " fillOnly=" + pl.IsFillOnlyFont + " outline=" + pl.OutlinePixelsLogical);
        Check("A same face name/line metrics expected: " + wantFont, pl.FontName == wantFont && Math.Abs(pl.LineStepLogical - (Chinese ? 24f : 30f)) < 0.001f, "font=" + pl.FontName + " lineStep=" + pl.LineStepLogical);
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
        Check("A zombie label uses the same face/outline as plant and stats", perf != null && zl.FontName == perf.StatsFontName && zl.IsFillOnlyFont == perf.StatsFontIsFillOnly && zl.OutlinePixelsLogical == 1 && zl.FontScaleLogical == 1f, "font=" + zl.FontName + " fillOnly=" + zl.IsFillOnlyFont + " outline=" + zl.OutlinePixelsLogical);
        Check("A zombie fill is pure red in CN / red-recoloured same page in EN (never the green stats fill)", Chinese ? zl.FillColor == HealthOverlayStyle.ZombieRed && zl.FillColor != pl.FillColor : zl.IsFillOnlyFont && zl.FillColor == Colors.White && zl.FillColor == perf?.StatsFillColor, "zombieFill=" + zl.FillColor + " plantFill=" + pl.FillColor + " fillOnly=" + zl.IsFillOnlyFont);

        // synthetic both-armor zombie from a real Z_01: public ActorInstance armor state used by data components.
        bothS!.HelmetMaxHealth = 120; bothS.HelmetHealth = 120; bothS.HelmetType = 1;
        bothS.ShieldMaxHealth = 220; bothS.ShieldHealth = 220; bothS.ShieldType = 1;
        await Frames(2);
        var bothExpected = new[] { Class2 + "220/220", Class1 + "120/120", "270/270" };
        Check("A both armor: class2 line first, class1 second, body last", LinesEqual(ba.HealthOverlay!.Lines, bothExpected), "lines=[" + LinesText(ba.HealthOverlay!.Lines) + "]");
        Check("A both-armor block is 3 lines and taller than one line, centred on same x", ba.HealthOverlay.LineCount == 3 && ba.HealthOverlay.LocalInkRect.Size.Y > zl.LocalInkRect.Size.Y, "height3=" + ba.HealthOverlay.LocalInkRect.Size.Y + " height1=" + zl.LocalInkRect.Size.Y);
        Check("A both-armor labels use the shared style object", ReferenceEquals(za.HealthOverlay!.Style, pa.HealthOverlay!.Style) && ReferenceEquals(za.HealthOverlay.Style, ba.HealthOverlay!.Style) && ReferenceEquals(pa.HealthOverlay.Style, ba.HealthOverlay.Style), "shared=" + ReferenceEquals(pa.HealthOverlay.Style, ba.HealthOverlay.Style));

        scene.TogglePlantHealthDisplay();
        await Frames(2);
        Check("A independent switches: adding plant ON keeps zombie ON", scene.PlantHealthDisplayEnabled && scene.ZombieHealthDisplayEnabled && pa.HealthOverlayVisible && za.HealthOverlayVisible && CountVisibleLabels(scene) == 6, "visible=" + CountVisibleLabels(scene));
        await Frames(2);
        var visLabels = AllActorNodes(scene).Where(a => a.HealthOverlay != null && a.HealthOverlay.Visible).Select(a => (Actor: a, Label: a.HealthOverlay!, Rect: new Rect2(a.Position + a.HealthOverlay!.Position + a.HealthOverlay!.LocalInkRect.Position, a.HealthOverlay!.LocalInkRect.Size))).ToList();
        var collisions = 0;
        var collisionDetail = "";
        for (var i = 0; i < visLabels.Count; i++)
            for (var j = i + 1; j < visLabels.Count; j++)
            {
                var a = visLabels[i].Rect; var b = visLabels[j].Rect;
                var ho = MathF.Min(a.End.X, b.End.X) - MathF.Max(a.Position.X, b.Position.X);
                var vo = MathF.Min(a.End.Y, b.End.Y) - MathF.Max(a.Position.Y, b.Position.Y);
                if (ho > 3f && vo > 1f) { collisions++; collisionDetail += $"[{visLabels[i].Actor.Name} vs {visLabels[j].Actor.Name} ho={ho:0.0} vo={vo:0.0}]"; }
            }
        Check("A layout pass: the 6 visible label blocks never overlap (>3px horizontal and >1px vertical); colliding blocks are staggered downward only", collisions == 0 && visLabels.Count == 6, collisions == 0 ? $"visible={visLabels.Count} pairwiseOverlaps=0" : collisionDetail);
        Check("A layout pass never changed z/parent/tree order: all blocks still last children at ZIndex=0", visLabels.All(v => v.Label.ZIndex == 0 && v.Label.ZAsRelative && ReferenceEquals(v.Label.GetParent(), v.Actor) && v.Label.GetIndex() == v.Actor.GetChildCount() - 1), "checked=" + visLabels.Count);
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
        await CaptureAsync("style_armor_consumed");
        combat.ApplyDamageToActor((int)bothH, 1000, DamageKind.Normal);
        await Frames(2);
        Check("A zombie at 0 body health: IsAlive=false and label hidden", bothS.BodyHealth == 0 && !bothS.IsAlive && ba.HealthOverlay != null && !ba.HealthOverlay.Visible && ba.HealthOverlayText.Length == 0, "health=" + bothS.BodyHealth + " alive=" + bothS.IsAlive + " visible=" + ba.HealthOverlay?.Visible + " text=[" + ba.HealthOverlayText + "]");
        // plant 0 health -> hidden immediately too (one of the two peashooters).
        combat.ApplyDamageToActor((int)ph, 1000, DamageKind.Normal);
        await Frames(2);
        Check("A plant at 0 health: label hidden (alive false)", ps != null && ps.Health == 0 && !ps.IsAlive && pa.HealthOverlay != null && !pa.HealthOverlay.Visible, "health=" + ps?.Health + " alive=" + ps?.IsAlive + " labelVisible=" + pa.HealthOverlay?.Visible);
        Check("A remaining live labels count drops by the two dead actors", CountVisibleLabels(scene) == 4, "visible=" + CountVisibleLabels(scene));

        // previews never get a label node even while both switches are ON and the bridge is the host.
        var previewPlant = SpawnPreview(scene, "P_01");
        var previewZombie = SpawnPreview(scene, "Z_01");
        await Frames(2);
        previewPlant.SyncVisualFrame(); previewZombie.SyncVisualFrame();
        Check("A preview plant has no health label node (non-preview battle actors only)", previewPlant.IsPreview && previewPlant.HealthOverlay == null && previewPlant.FindChildren(HealthOverlayRules.NodeName, "", true, false).Count == 0, "isPreview=" + previewPlant.IsPreview + " overlay=" + (previewPlant.HealthOverlay != null));
        Check("A preview zombie has no health label node", previewZombie.IsPreview && previewZombie.HealthOverlay == null && previewZombie.FindChildren(HealthOverlayRules.NodeName, "", true, false).Count == 0, "isPreview=" + previewZombie.IsPreview + " overlay=" + (previewZombie.HealthOverlay != null));
        previewPlant.QueueFree();
        previewZombie.QueueFree();
        await Frames(2);

        // pause: both switches ON; GAME PAUSED dialog only (pause layer is above every health label).
        PauseScene(scene, true, true);
        await Frames(3);
        Check("A pause entered with tree paused", GetTree().Paused && Fld<bool>(scene, "_paused") && Fld<bool>(scene, "_pauseDialog"), "tree=" + GetTree().Paused + " paused=" + Fld<bool>(scene, "_paused"));
        Check("A labels stay Visible and in-tree while paused", pa2.HealthOverlayVisible && za.HealthOverlayVisible && ca.HealthOverlayVisible && sa.HealthOverlayVisible && pa2.HealthOverlay!.IsVisibleInTree() && za.HealthOverlay!.IsVisibleInTree(), "visibleCount=" + CountVisibleLabels(scene));
        var pauseLayer = Fld<LevelDrawLayer>(scene, "_pauseLayer");
        Check("A pause layer is above every visible label", za.HealthOverlay != null && pauseLayer.ZIndex == LevelLayerZ.Pause && EffectiveZ(pauseLayer) > EffectiveZ(za.HealthOverlay) && EffectiveZ(pauseLayer) > EffectiveZ(pa2.HealthOverlay!), "pauseEff=" + EffectiveZ(pauseLayer) + " zombieLabelEff=" + EffectiveZ(za.HealthOverlay!) + " plantLabelEff=" + EffectiveZ(pa2.HealthOverlay!));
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

        // in-place runtime rebuild = new level lifecycle: both switches reset OFF and old labels gone.
        typeof(LevelScene).GetMethod("RebuildActorsAndRuntime", Flags)!.Invoke(scene, null);
        await Frames(3);
        Check("A RebuildActorsAndRuntime resets both switches OFF", !scene.PlantHealthDisplayEnabled && !scene.ZombieHealthDisplayEnabled, "plant=" + scene.PlantHealthDisplayEnabled + " zombie=" + scene.ZombieHealthDisplayEnabled);
        Check("A no visible health label survives a runtime rebuild", CountVisibleLabels(scene) == 0, "visible=" + CountVisibleLabels(scene));

        scene.QueueFree();
        await Frames(4);
    }


    private static Dictionary<ulong, int> PreorderIndex(Node root)
    {
        var map = new Dictionary<ulong, int>();
        var counter = 0;
        void Visit(Node n)
        {
            map[n.GetInstanceId()] = counter++;
            foreach (Node child in n.GetChildren()) Visit(child);
        }
        Visit(root);
        return map;
    }

    private static void MoveLabelCenterTo(Actor actor, Vector2 worldCenter)
    {
        var label = actor.HealthOverlay!;
        var ink = label.LocalInkRect;
        label.Position = worldCenter - actor.Position - (ink.Position + ink.Size * 0.5f);
    }

    private static Vector2 SpriteBoundsCenter(Actor actor)
    {
        if (actor.Sprite == null || !actor.Sprite.TryGetCurrentInkBounds(out var b))
            throw new InvalidOperationException("no ink bounds for " + actor.Name);
        return actor.Position + b.Position + b.Size * 0.5f;
    }

    private async Task LayerStructureAsync()
    {
        L("=== B: same-effective-Z child layer, tree-order interleave, all higher bands ===");
        var (scene, rt) = await BootBattleAsync("r139_b_layers", "3-1", 21, Picks31);
        Check("B a new LevelScene starts with both switches OFF (reload reset)", !scene.PlantHealthDisplayEnabled && !scene.ZombieHealthDisplayEnabled, "plant=" + scene.PlantHealthDisplayEnabled + " zombie=" + scene.ZombieHealthDisplayEnabled);
        Check("B plant pA PEASHOOTER (1,0)", Plant(rt, "PEASHOOTER", 1, 0));
        var (pAH, pAS) = ActorAtCell(rt, 1, 0);
        Check("B plant pB PEASHOOTER (3,0)", Plant(rt, "PEASHOOTER", 3, 0));
        var (pBH, pBS) = ActorAtCell(rt, 3, 0);
        Check("B plant next-row WALL_NUT (1,1)", Plant(rt, "WALL_NUT", 1, 1));
        var (pNH, pNS) = ActorAtCell(rt, 1, 1);
        Check("B plant row5 PEASHOOTER (3,5)", Plant(rt, "PEASHOOTER", 3, 5));
        var (p5H, p5S) = ActorAtCell(rt, 3, 5);
        var (zAH, zAS) = SpawnAt(scene, rt, "Z_01", 500f, 0); Freeze(rt, zAH);
        var (zBH, zBS) = SpawnAt(scene, rt, "Z_01", 620f, 0); Freeze(rt, zBH);
        var (zNH, zNS) = SpawnAt(scene, rt, "Z_01", 500f, 1); Freeze(rt, zNH);
        var (z5H, z5S2) = SpawnAt(scene, rt, "Z_01", 600f, 5); Freeze(rt, z5H);
        await Frames(2);
        var pA = ActorNode(scene, pAH)!; var pB = ActorNode(scene, pBH)!; var pNext = ActorNode(scene, pNH)!; var p5 = ActorNode(scene, p5H)!;
        var zA = ActorNode(scene, zAH)!; var zB = ActorNode(scene, zBH)!; var zNext = ActorNode(scene, zNH)!; var z5 = ActorNode(scene, z5H)!;
        scene.TogglePlantHealthDisplay();
        scene.ToggleZombieHealthDisplay();
        await Frames(2);
        var targets = new[] { pA, pB, pNext, p5, zA, zB, zNext, z5 };
        Check("B all 8 labels visible (4 plants + 4 zombies)", CountVisibleLabels(scene) == 8 && targets.All(a => a.HealthOverlay != null && a.HealthOverlay.Visible), "visible=" + CountVisibleLabels(scene));

        var structural = true;
        var detail = "";
        foreach (var actor in targets)
        {
            var label = actor.HealthOverlay!;
            var expectedEff = 5 + actor.Row * 10 + (actor.State.IsZombie ? 1 : 0);
            var ok = ReferenceEquals(label.GetParent(), actor) && label.ZIndex == 0 && label.ZAsRelative &&
                     EffectiveZ(label) == EffectiveZ(actor) && EffectiveZ(actor) == expectedEff &&
                     actor.GetChildCount() - 1 == label.GetIndex() && actor.ZIndex == expectedEff - 5 &&
                     !ActorRenderOrderRules.UsesRaisedRenderOrder(actor.State);
            structural &= ok;
            if (!ok) detail += $"[{actor.Name} actorZ={actor.ZIndex} actorEff={EffectiveZ(actor)} labelZ={label.ZIndex} labelEff={EffectiveZ(label)} idx={label.GetIndex()}/{actor.GetChildCount() - 1} expectedEff={expectedEff}]";
        }
        Check("B every label: direct child of its Actor, ZIndex=0, ZAsRelative, effective Z == host effective Z, LAST child (after Sprite/head/etc)", structural, detail.Length == 0 ? "8/8 exact" : detail);
        var zTable = $"pA={EffectiveZ(pA.HealthOverlay!)} pB={EffectiveZ(pB.HealthOverlay!)} zA={EffectiveZ(zA.HealthOverlay!)} zB={EffectiveZ(zB.HealthOverlay!)} pNext={EffectiveZ(pNext.HealthOverlay!)} zNext={EffectiveZ(zNext.HealthOverlay!)} p5={EffectiveZ(p5.HealthOverlay!)} z5={EffectiveZ(z5.HealthOverlay!)}";
        Check("B table of effective Z: pA=5 pB=5 zA=6 zB=6; next-row pNext=15 zNext=16; row5 p5=55 z5=56",
            EffectiveZ(pA.HealthOverlay!) == 5 && EffectiveZ(pB.HealthOverlay!) == 5 && EffectiveZ(zA.HealthOverlay!) == 6 && EffectiveZ(zB.HealthOverlay!) == 6 &&
            EffectiveZ(pNext.HealthOverlay!) == 15 && EffectiveZ(zNext.HealthOverlay!) == 16 && EffectiveZ(p5.HealthOverlay!) == 55 && EffectiveZ(z5.HealthOverlay!) == 56, zTable);

        var hitLayers = Fld<ProjectileParticleLayer[]>(scene, "_hitParticleRowLayers");
        var graveLayers = Fld<ParticleStateLayer[]>(scene, "_graveRiseParticleLayers");
        var projCtl = Fld<LevelProjectileLayer>(scene, "_projectileLayer");
        var mowers = Fld<Dictionary<int, ReanimPlayer>>(scene, "_mowerNodes");
        var hud = Fld<LevelDrawLayer>(scene, "_hudLayer");
        var previewLayer = Fld<Node2D>(scene, "_plantPreviewLayer");
        var pauseLayer = Fld<LevelDrawLayer>(scene, "_pauseLayer");
        var mowerLayer = Fld<Node2D>(scene, "_mowerLayer");
        var hitEff = EffectiveZ(hitLayers[0]);
        var projEff = EffectiveZ(projCtl.RowLayers[0]);
        var mowerEff = EffectiveZ(mowers[0]);
        var graveEff = EffectiveZ(graveLayers[0]);
        Check("B row0 existing higher bands: r131 hit layer, r134 projectile row layer and mower are all effective 7; grave-rise particle layer is 8", hitEff == 7 && projEff == 7 && mowerEff == 7 && graveEff == 8, $"hit={hitEff} projectile={projEff} mower={mowerEff} grave={graveEff}");
        Check("B plant label 5 < same-row zombie actor 6; zombie label 6 == zombie actor 6 < hit/projectile/mower 7 < higher particle 8", EffectiveZ(pA.HealthOverlay!) == 5 && EffectiveZ(zA) == 6 && EffectiveZ(zA.HealthOverlay!) == 6 && 6 < hitEff && 6 < projEff && 6 < mowerEff && 6 < graveEff);
        Check("B next-row first board slot is 12, next-row plant 15 / zombie 16: both above row0 labels 5 and 6", 5 + 10 - 3 == 12 && EffectiveZ(pNext) == 15 && EffectiveZ(zNext) == 16 && EffectiveZ(zA.HealthOverlay!) < 12 && EffectiveZ(zNext.HealthOverlay!) > EffectiveZ(zA.HealthOverlay!), "nextFirst=12 pNext=" + EffectiveZ(pNext) + " zNext=" + EffectiveZ(zNext));
        Check("B top-row (row5) labels 55/56 stay below HighestBoardZ 63, CursorPreview 64, HUD 65 and pause", LevelLayerZ.HighestBoardZ == 63 && LevelLayerZ.CursorPreview == 64 && LevelLayerZ.TopUi == 65 && EffectiveZ(p5.HealthOverlay!) == 55 && EffectiveZ(z5.HealthOverlay!) == 56 && EffectiveZ(hud) == 65 && EffectiveZ(previewLayer) == 64 && EffectiveZ(pauseLayer) == LevelLayerZ.Pause && LevelLayerZ.Pause > 65 && EffectiveZ(z5.HealthOverlay!) < 63 && EffectiveZ(z5.HealthOverlay!) < EffectiveZ(hud) && EffectiveZ(z5.HealthOverlay!) < EffectiveZ(pauseLayer), $"preview={EffectiveZ(previewLayer)} hud={EffectiveZ(hud)} pause={EffectiveZ(pauseLayer)}");
        Check("B mower nodes stay children of _mowerLayer (root sibling after EntityRoot) at same eff Z 7, not reparented", mowers.Count == 6 && mowers[0].GetParent() == mowerLayer && mowerLayer.GetParent() == scene && Fld<Node2D>(scene, "_entityRoot").GetParent() == scene && Fld<Node2D>(scene, "_entityRoot").GetIndex() < mowerLayer.GetIndex(), "mowerParent=" + mowers[0].GetParent()?.Name);

        var order = PreorderIndex(scene);
        int O(Node n) => order[n.GetInstanceId()];
        var entityLayerChain = Fld<Node2D>(scene, "_entityLayer");
        var actorChain = entityLayerChain.GetChildren().OfType<Actor>().OrderBy(a => a.GetIndex()).ToList();
        var chain = new List<(string Name, Node Node)>();
        foreach (var actor in actorChain)
        {
            if (actor.Sprite != null) chain.Add((actor.Name + ".Sprite", actor.Sprite));
            if (actor.HealthOverlay != null) chain.Add((actor.Name + ".label", actor.HealthOverlay));
        }
        var chainOk = true;
        var chainDetail = "";
        for (var i = 0; i + 1 < chain.Count; i++)
        {
            if (O(chain[i].Node) >= O(chain[i + 1].Node))
            {
                chainOk = false;
                chainDetail += $"[{chain[i].Name}@{O(chain[i].Node)} !< {chain[i + 1].Name}@{O(chain[i + 1].Node)}]";
            }
        }
        Check("B DFS draw-order chain over all 8 actors: own Sprite < own label < next actor (in EntityLayer creation order), never a global label layer", chainOk && actorChain.Count == 8 && chain.Count == 16, chainDetail.Length == 0 ? $"16 nodes ascending: {string.Join(" < ", chain.Select(c => c.Name))}" : chainDetail);
        Check("B each label draws after its own Actor.Sprite and (for same-Z peers) never jumps above the next actor in the same band", O(pA.HealthOverlay!) > O(pA.Sprite!) && O(pA.HealthOverlay!) < O(pB) && O(pB.HealthOverlay!) < O(zA) && O(zA.HealthOverlay!) > O(zA.Sprite!) && O(zA.HealthOverlay!) < O(zB) && O(zB.HealthOverlay!) > O(zB.Sprite!) && O(zB.HealthOverlay!) < O(zNext),
            $"pA.spr={O(pA.Sprite!)} pA.lbl={O(pA.HealthOverlay!)} pB={O(pB)} pB.lbl={O(pB.HealthOverlay!)} zA={O(zA)} zA.lbl={O(zA.HealthOverlay!)} zB={O(zB)} zB.lbl={O(zB.HealthOverlay!)}");
        Check("B row0 same-band actors share Z: pA.Z==pB.Z==0, zA.Z==zB.Z==1; same-band labels share Z=0 relative", pA.ZIndex == pB.ZIndex && pA.ZIndex == 0 && zA.ZIndex == zB.ZIndex && zA.ZIndex == 1 && pA.HealthOverlay!.ZIndex == pB.HealthOverlay!.ZIndex && zA.HealthOverlay!.ZIndex == zB.HealthOverlay!.ZIndex, $"pA.Z={pA.ZIndex} pB.Z={pB.ZIndex} zA.Z={zA.ZIndex} zB.Z={zB.ZIndex}");
        await CaptureAsync("layers_on");
        // Wide 16:9 only: visible content spans beyond the 800px reference edges. A zombie entering at x=850
        // must keep its label centred above it (old fixed [2,798] clamp would have pinned it at ~758).
        var span = (Rect2)typeof(LevelScene).GetMethod("WsSpan", Flags)!.Invoke(scene, null)!;
        L($"B wide span check: span={span} visible={GetViewport().GetVisibleRect().Size} window={GetWindow().Size} hostLimits={((ActorSceneBridge)rt.Bridge).HealthOverlayLeftLimit},{((ActorSceneBridge)rt.Bridge).HealthOverlayRightLimit}");
        if (span.End.X > 801f)
        {
            var (edgeH, edgeS) = SpawnAt(scene, rt, "Z_01", 850f, 4); Freeze(rt, edgeH);
            await Frames(3);
            var edgeActor = edgeH != 0 ? ActorNode(scene, edgeH) : null;
            var edgeLabel = edgeActor?.HealthOverlay;
            if (edgeActor != null && edgeLabel != null)
            {
                var rect = new Rect2(edgeActor.Position + edgeLabel.Position + edgeLabel.LocalInkRect.Position, edgeLabel.LocalInkRect.Size);
                var c = rect.Position.X + rect.Size.X * 0.5f;
                Check("B wide visible span: entering zombie at x=850 keeps its label centred above itself inside the live visible span (not pinned to old x<=798)", span.End.X > 850f && edgeLabel.Visible && rect.Position.X >= span.Position.X + 1.9f && rect.End.X <= span.End.X - 1.9f && c > 800f && MathF.Abs(c - (edgeActor.Position.X + 55f)) < 15f, $"span=[{F(span.Position.X)},{F(span.End.X)}] labelX=[{F(rect.Position.X)},{F(rect.End.X)}] center={F(c)} actorX={F(edgeActor.Position.X)}");
                await CaptureAsync("wide_edge_label");
            }
            else Check("B wide visible span edge actor/label exists", false);
        }
        scene.QueueFree();
        await Frames(4);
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

    // The cover composites over the label. At fully opaque cover pixels adding the label changes nothing;
    // only antialiased / translucent cover pixels let a below-label bleed through weakly. Therefore the
    // decisive statistic is the ADDED-LABEL STRENGTH RATIO over the overlap:
    //   sum |both - coverOnly| / sum |labelOnly - base|   (RGB channels)
    // label ABOVE cover -> ~the full label contribution (>=0.45); label BELOW cover -> only (1-alpha) bleed (<=0.25).
    private void CheckAbove(string name, CoverStat s) =>
        Check(name, s.Overlap >= 40 && s.Visible > 0 && s.StrengthRatio >= 0.45, $"overlap={s.Overlap} labelVisibleOnCover={s.Visible} hiddenByCover={s.Hidden} strengthRatio={s.StrengthRatio:0.###}");

    private void CheckBelow(string name, CoverStat s) =>
        Check(name, s.Overlap >= 40 && s.Hidden >= s.Visible && s.StrengthRatio <= 0.40, $"overlap={s.Overlap} labelVisibleOnCover={s.Visible} hiddenByCover={s.Hidden} strengthRatio={s.StrengthRatio:0.###}");

    private static BattleProjectile RequestProjectile(LevelRuntime rt, string id, float x, int row, float speed = 3.33f, int damage = 20)
    {
        var rowY = BoardGeometry.GridToPixelY(0, row, rt.Layout.Terrain);
        var before = rt.Projectiles.Count;
        rt.SpawnProjectile(new ActorProjectileRequest(0, id, x, rowY + 40f, row, speed, damage));
        if (rt.Projectiles.Count != before + 1) throw new InvalidOperationException("projectile request did not append " + id);
        return rt.Projectiles[^1];
    }


    private async Task PixelOcclusionAsync()
    {
        L("=== C: real-window pixel occlusion oracle (toggle only label / cover visibility; same frozen frame) ===");
        // The FPS/TPS stats readout updates its digits on real time even at Engine.TimeScale=0; hide it
        // for the pixel oracle only, otherwise changing bottom-left glyphs would contaminate image diffs.
        MenuSettings.ShowPerformanceStats = false;
        PerformanceDisplay.Instance?.RefreshFromSettings("r139-probe-pixel-isolation");
        await Frames(2);
        var (scene, rt) = await BootBattleAsync("r139_c_pixels", "3-1", 21, Picks31);
        _pixelScene = scene;
        Check("C plant PEASHOOTER (1,0)", Plant(rt, "PEASHOOTER", 1, 0));
        var (p0H, p0S) = ActorAtCell(rt, 1, 0);
        ((IActorCombatBridge)rt.Bridge).ApplyDamageToActor((int)p0H, 100, DamageKind.Normal);
        Check("C plant WALL_NUT (1,1)", Plant(rt, "WALL_NUT", 1, 1));
        var (p1H, p1S) = ActorAtCell(rt, 1, 1);
        var (z0H, z0S) = SpawnAt(scene, rt, "Z_01", 520f, 0); Freeze(rt, z0H);
        var (z1H, z1S) = SpawnAt(scene, rt, "Z_01", 700f, 0); Freeze(rt, z1H);
        await Frames(2);
        var p0 = ActorNode(scene, p0H)!; var p1 = ActorNode(scene, p1H)!; var z0 = ActorNode(scene, z0H)!; var z1 = ActorNode(scene, z1H)!;
        scene.TogglePlantHealthDisplay(); scene.ToggleZombieHealthDisplay();
        await Frames(2);
        foreach (var actor in AllActorNodes(scene)) actor.SetProcess(false);
        Fld<Node>(scene, "_healthOverlayLayoutPass").SetProcess(false);
        await Frames(2);
        var pLabel = p0.HealthOverlay!; var zLabel = z0.HealthOverlay!;
        Check("C precondition: both labels visible, pLabel 200/300, zLabel 270/270", pLabel.Visible && zLabel.Visible && pLabel.DisplayText == "200/300" && zLabel.DisplayText == "270/270", "[" + pLabel.DisplayText + "] [" + zLabel.DisplayText + "]");

        var ownCenter = SpriteBoundsCenter(p0);
        MoveLabelCenterTo(p0, ownCenter);
        var s1 = await CoverTestAsync("p1_plant_label_over_own_sprite", p0.Sprite!, pLabel, "plant-over-own");
        CheckAbove("C PIXELS: plant label is ABOVE its own peashooter sprite (label moved to overlap its sprite; same effective Z, last child)", s1);
        pLabel.ZIndex = -1;
        await Frames(1);
        var s1n = await CoverTestAsync("p1n_negative_plant_label_z_minus1_under_own_sprite", p0.Sprite!, pLabel, "negative-z-minus1");
        CheckBelow("C NEGATIVE CONTROL: plant label with ZIndex=-1 drops UNDER its own sprite (same overlap; oracle flips)", s1n);
        pLabel.ZIndex = 0;
        await Frames(1);

        var zCenter = SpriteBoundsCenter(z0);
        MoveLabelCenterTo(p0, zCenter);
        var s2 = await CoverTestAsync("p2_plant_label_under_same_row_zombie", z0.Sprite!, pLabel, "plant-under-zombie");
        CheckBelow("C PIXELS: plant label is BELOW the same-row zombie body (eff 5 < 6), hidden where zombie paints", s2);
        pLabel.ZIndex = 2;
        await Frames(1);
        var s2n = await CoverTestAsync("p2n_negative_plant_label_z_plus2_over_same_row_zombie", z0.Sprite!, pLabel, "negative-z-plus2");
        CheckAbove("C NEGATIVE CONTROL: temporarily raising plant label ZIndex to +2 (eff 7) flips the same overlap to label-on-top of zombie", s2n);
        pLabel.ZIndex = 0;
        await Frames(1);

        MoveLabelCenterTo(z0, zCenter);
        var s3 = await CoverTestAsync("p3_zombie_label_over_own_sprite", z0.Sprite!, zLabel, "zombie-over-own");
        CheckAbove("C PIXELS: zombie label is ABOVE its own zombie sprite (same effective Z 6, last child)", s3);

        var proj = RequestProjectile(rt, "PEA", 300f, 0);
        await Frames(2);
        L($"C projectile at X={F(proj.X)} Y={F(proj.Y)} row={proj.Row} id={proj.ProjectileId}");
        var bulletCenter = new Vector2(proj.X + 14f, proj.Y + 14f);
        MoveLabelCenterTo(z0, bulletCenter);
        var projController = Fld<LevelProjectileLayer>(scene, "_projectileLayer");
        var s4 = await CoverTestAsync("p4_zombie_label_under_real_projectile_row_layer", projController, zLabel, "zombie-under-projectile");
        CheckBelow("C PIXELS: zombie label is BELOW the real PEA projectile body drawn by r134 ProjectileLayerRow_0 (eff 7 > 6)", s4);

        var hitLayer = Fld<ProjectileParticleLayer[]>(scene, "_hitParticleRowLayers")[0];
        var hitCenter = new Vector2(340f, 140f);
        MoveLabelCenterTo(z0, hitCenter);
        var hitMarker = new ColorRect { Name = "R139ProbeBandMarker", Position = hitCenter - new Vector2(45f, 20f), Size = new Vector2(90f, 40f), Color = new Color(1f, 0.85f, 0.1f, 1f), MouseFilter = Control.MouseFilterEnum.Ignore };
        hitLayer.AddChild(hitMarker);
        await Frames(1);
        Check("C r131 hit layer row0 effective Z is 7 (row*10+2) and is above zombie label 6", EffectiveZ(hitLayer) == 7 && EffectiveZ(hitLayer) > EffectiveZ(zLabel), "hitEff=" + EffectiveZ(hitLayer) + " labelEff=" + EffectiveZ(zLabel));
        var s5 = await CoverTestAsync("p5_zombie_label_under_r131_hit_particle_layer_band", hitLayer, zLabel, "zombie-under-hit-layer");
        CheckBelow("C PIXELS: zombie label is BELOW the real r131 hit-particle layer band (temporary marker as child of that exact layer node)", s5);
        hitMarker.QueueFree();
        await Frames(1);

        var graveLayer = Fld<ParticleStateLayer[]>(scene, "_graveRiseParticleLayers")[0];
        var graveCenter = new Vector2(420f, 150f);
        MoveLabelCenterTo(z0, graveCenter);
        var graveMarker = new ColorRect { Name = "R139ProbeBandMarker", Position = graveCenter - new Vector2(45f, 20f), Size = new Vector2(90f, 40f), Color = new Color(1f, 0.5f, 0.1f, 1f), MouseFilter = Control.MouseFilterEnum.Ignore };
        graveLayer.AddChild(graveMarker);
        await Frames(1);
        Check("C higher particle layer row0 effective Z is 8 (row*10+3) and is above zombie label 6", EffectiveZ(graveLayer) == 8 && EffectiveZ(graveLayer) > EffectiveZ(zLabel), "graveEff=" + EffectiveZ(graveLayer) + " labelEff=" + EffectiveZ(zLabel));
        var s6 = await CoverTestAsync("p6_zombie_label_under_higher_particle_layer_band_plus3", graveLayer, zLabel, "zombie-under-higher-particle");
        CheckBelow("C PIXELS: zombie label is BELOW the higher particle layer band (+3, real grave-rise layer node; marker as its child)", s6);
        graveMarker.QueueFree();
        await Frames(1);

        var nextCenter = SpriteBoundsCenter(p1);
        MoveLabelCenterTo(z0, nextCenter);
        var s7 = await CoverTestAsync("p7_zombie_label_under_next_row_plant", p1.Sprite!, zLabel, "zombie-under-next-row");
        CheckBelow("C PIXELS: row1 WALL_NUT (next row, eff 15) paints above the row0 zombie label (eff 6)", s7);

        var hudLayer = Fld<LevelDrawLayer>(scene, "_hudLayer");
        var hudCenter = new Vector2(100f, 45f);
        MoveLabelCenterTo(z0, hudCenter);
        await Frames(1);
        Check("C HUD layer effective Z is 65 > zombie label 6", EffectiveZ(hudLayer) == 65 && EffectiveZ(hudLayer) > EffectiveZ(zLabel), "hudEff=" + EffectiveZ(hudLayer));
        var s8 = await CoverTestAsync("p8_zombie_label_under_hud_layer", hudLayer, zLabel, "zombie-under-hud");
        CheckBelow("C PIXELS: seed-bank HUD layer (eff 65) paints above the zombie label placed in its band", s8);

        _pixelScene = null;
        scene.QueueFree();
        await Frames(4);
    }


    private async Task SquashAsync()
    {
        L("=== D: natural SQUASH rise 40/eff45 -> 43/eff48; label follows host slot ===");
        var (scene, rt) = await BootBattleAsync("r139_d_squash", "3-2", 22, Picks32);
        Check("D SQUASH planted at (4,4)", Plant(rt, "SQUASH", 4, 4));
        var (sqH, sq) = ActorAtCell(rt, 4, 4);
        var (zh, zs) = SpawnAt(scene, rt, "Z_01", 350f, 4); Freeze(rt, zh);
        await Frames(2);
        var sqNode = ActorNode(scene, sqH); var zNode = ActorNode(scene, zh);
        Check("D squash/target actor nodes exist; ordinary squash is ZIndex 40/eff45", sqNode != null && zNode != null && sqNode.ZIndex == 40 && EffectiveZ(sqNode) == 45 && zNode.ZIndex == 41 && EffectiveZ(zNode) == 46, "sq=" + sqNode?.ZIndex + " z=" + zNode?.ZIndex);
        scene.TogglePlantHealthDisplay(); scene.ToggleZombieHealthDisplay();
        await Frames(2);
        var label = sqNode!.HealthOverlay!;
        Check("D ordinary squash label visible and has effective Z 45 == actor, LAST child", label.Visible && EffectiveZ(label) == 45 && EffectiveZ(sqNode) == 45 && label.GetIndex() == sqNode.GetChildCount() - 1 && label.ZIndex == 0, "labelEff=" + EffectiveZ(label) + " idx=" + label.GetIndex() + "/" + (sqNode.GetChildCount() - 1));
        var guard = 0;
        while (sq!.State == SquashComponent.StateNotReady && guard++ < 30) rt.Step();
        guard = 0;
        while (!(sq.State == SquashComponent.StatePreLaunch && sq.StateTimer == 1) && guard++ < 400) rt.Step();
        Check("D PRE_LAUNCH last tick: actor Z still 40/eff45, label eff45 (follows)", sq.State == SquashComponent.StatePreLaunch && sq.StateTimer == 1 && sqNode.ZIndex == 40 && EffectiveZ(sqNode) == 45 && EffectiveZ(label) == 45, "state=" + sq.State + " timer=" + sq.StateTimer + " actorZ=" + sqNode.ZIndex + " labelEff=" + EffectiveZ(label));
        rt.Step();
        Check("D same tick as natural transition to STATE_SQUASH_RISING: actor Z=43/eff48 and label eff48 == actor eff", sq.State == SquashComponent.StateRising && sq.StateTimer == 50 && sqNode.ZIndex == 43 && EffectiveZ(sqNode) == 48 && EffectiveZ(label) == 48 && EffectiveZ(label) == EffectiveZ(sqNode), "state=" + sq.State + " timer=" + sq.StateTimer + " actorZ=" + sqNode.ZIndex + " actorEff=" + EffectiveZ(sqNode) + " labelEff=" + EffectiveZ(label));
        Check("D raised-squash label is still the LAST child at ZIndex=0 / ZAsRelative", label.ZIndex == 0 && label.ZAsRelative && label.GetParent() == sqNode && label.GetIndex() == sqNode.GetChildCount() - 1, "idx=" + label.GetIndex() + "/" + (sqNode.GetChildCount() - 1));
        var grave = Fld<ParticleStateLayer[]>(scene, "_graveRiseParticleLayers")[4];
        var projRow = Fld<LevelProjectileLayer>(scene, "_projectileLayer").RowLayers[4];
        var order = PreorderIndex(scene);
        int O(Node n) => order[n.GetInstanceId()];
        Check("D raised squash label 48: above zombie 46 / hit+projectile 47, at same 48 band as grave-rise layer which was above the raised squash and must stay above it (label tree-order BEFORE that layer)", EffectiveZ(zNode) == 46 && EffectiveZ(projRow) == 47 && EffectiveZ(grave) == 48 && EffectiveZ(label) == 48 && EffectiveZ(label) > EffectiveZ(zNode) && EffectiveZ(label) > EffectiveZ(projRow) && O(label) < O(grave), $"z={EffectiveZ(zNode)} proj={EffectiveZ(projRow)} grave={EffectiveZ(grave)} label={EffectiveZ(label)} labelIdx={O(label)} graveIdx={O(grave)}");
        Check("D raised squash label 48 is below the +4 dust band (49), next-row first slot 52, HighestBoardZ 63 and HUD 65", EffectiveZ(label) < 5 + 4 * 10 + 4 && EffectiveZ(label) < 5 + 5 * 10 - 3 && EffectiveZ(label) < LevelLayerZ.HighestBoardZ && EffectiveZ(label) < EffectiveZ(Fld<LevelDrawLayer>(scene, "_hudLayer")), "label=" + EffectiveZ(label));
        await CaptureAsync("squash_rising_t0");
        guard = 0;
        while (sq.State == SquashComponent.StateRising && sq.StateTimer > 20 && guard++ < 100) rt.Step();
        Check("D rising apex (timer 20): label still follows actor Z=43/eff48 after moving to jump apex", sq.State == SquashComponent.StateRising && sq.StateTimer == 20 && sqNode.ZIndex == 43 && EffectiveZ(label) == 48 && EffectiveZ(label) == EffectiveZ(sqNode) && label.GetIndex() == sqNode.GetChildCount() - 1, "state=" + sq.State + " timer=" + sq.StateTimer + " actorZ=" + sqNode.ZIndex + " labelEff=" + EffectiveZ(label) + " pos=" + sqNode.Position);
        await CaptureAsync("squash_rising_apex");
        scene.QueueFree();
        await Frames(4);
    }
}
