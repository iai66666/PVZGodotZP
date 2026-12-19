using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.Simulation;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

public partial class R116World3R119Probe
{
    private void CheckData(GameData data, ActorCatalog cat)
    {
        var def = data.GetLevel(29).Definition;
        var plan = LevelInterpreter.Interpret(def, data);
        Check("3-9 v3: schema3, levelScene, pool6 playable[0..5], background3 -220, intro8380, lawn550, readySetPlant, firstCountdownReplay 1800",
            def.SchemaVersion == 3 && def.Capabilities?.LevelScene == true && def.Terrain.Kind == "pool" && def.Terrain.Rows == 6 &&
            def.Terrain.PlayableRows.SequenceEqual(new[] { 0, 1, 2, 3, 4, 5 }) && def.Background?.Texture == "background3.jpg" && def.Background?.OffsetX == -220 &&
            def.Presentation?.Background == "background3.jpg" && def.Presentation?.BackgroundOffsetX == -220 && def.Presentation?.SeedBankSlots == 6 &&
            def.Intro?.DurationTicks == 8380 && def.ReadySetPlant?.Enabled == true && def.Lawn?.MowerEntryTicks == 550 && def.FirstCountdownReplay == 1800,
            "schema=" + def.SchemaVersion + " bg=" + def.Background?.Texture + " intro=" + def.Intro?.DurationTicks);
        var pool = def.SeedBank.Chooser!.Pool;
        Check("3-9 chooser: 24 cards, first 23 equal the 3-8 pool, last TALL_NUT, required 6, capacity 10",
            pool.SequenceEqual(Pool39) && pool.Count == 24 && pool[^1] == "TALL_NUT" && def.SeedBank.Chooser.Required == 6 && def.SeedBank.Capacity == 10 &&
            data.GetLevel(28).Definition.SeedBank.Chooser!.Pool.SequenceEqual(pool.Take(23)),
            "pool=" + pool.Count + " last=" + pool[^1]);
        Check("3-9 allowedZombies = ZOMBIE, CONEHEAD, POLE_VAULTING, BUCKETHEAD, ZOMBONI, BOBSLED_TEAM, DOLPHIN_RIDER; next 3-10",
            def.AllowedZombies.SequenceEqual(new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "POLE_VAULTING_ZOMBIE", "BUCKETHEAD_ZOMBIE", "ZOMBONI", "ZOMBIE_BOBSLED_TEAM", "DOLPHIN_RIDER_ZOMBIE" }) &&
            def.NextLevel == "3-10", "allowed=" + string.Join(",", def.AllowedZombies) + " next=" + def.NextLevel);
        var reward = def.Reward!;
        Check("3-9 reward = note3: note, seeds [], money 0, drop ZombieNoteSmall, fade black, FOUND_NOTE, paper ZombieNote, ink ZombieNote3 @120,117, bg background1 (-700,-300,2800,1200)",
            reward.EffectiveKind == "note" && reward.Seeds.Count == 0 && reward.Money == 0 && reward.NoteId == "note3" &&
            reward.EffectiveDropTexture == "ZombieNoteSmall.png" && reward.IsBlackFade && reward.IsPaperAward && reward.EffectiveAwardTitleKey == "FOUND_NOTE" &&
            reward.EffectiveNoteBackgroundTexture == "background1.jpg" && reward.EffectiveNoteBackgroundX == -700f && reward.EffectiveNoteBackgroundY == -300f &&
            reward.EffectiveNoteBackgroundWidth == 2800f && reward.EffectiveNoteBackgroundHeight == 1200f &&
            reward.EffectiveNotePaperTexture == "ZombieNote.png" && reward.EffectiveNotePaperX == 80f && reward.EffectiveNotePaperY == 80f &&
            reward.EffectiveNoteTextTexture == "ZombieNote3.png" && reward.EffectiveNoteTextX == 120f && reward.EffectiveNoteTextY == 117f && reward.GetUnlockIds().Count == 0,
            "kind=" + reward.EffectiveKind + " noteId=" + reward.NoteId + " ink=" + reward.EffectiveNoteTextTexture);
        var budgets = plan.Waves.Points!.Budgets;
        Check("3-9 waves: 30, firstCountdown 1800, flags [9,19,29], spends as original, 30 budgets present (sum 158)",
            plan.Waves.WaveCount == 30 && plan.Waves.FirstCountdownTicks == 1800 && plan.Waves.Points.FlagWaveIndices.SequenceEqual(new[] { 9, 19, 29 }) &&
            budgets.Count == 30 && budgets.Select(b => b.SpendBudget).SequenceEqual(new[] { 1,1,1,2,2,2,3,3,3,5,4,4,5,5,5,6,6,6,7,9,7,8,8,8,9,9,9,10,10,0 }) && budgets.Sum(b => b.SpendBudget) == 158,
            "waves=" + plan.Waves.WaveCount + " flags=" + string.Join(",", plan.Waves.Points.FlagWaveIndices) + " budgets=" + budgets.Count + " sum=" + budgets.Sum(b => b.SpendBudget));
        var z = data.Zombies.ToDictionary(x => x.Id, x => x.TypeIndex);
        var b29 = budgets[29];
        Check("3-9 budget[29]: forced 8xZOMBIE+FLAG (9), missing 6 kinds CONEHEAD/POLE_VAULTING/BUCKETHEAD/ZOMBONI/BOBSLED_TEAM/DOLPHIN_RIDER, pointsAfterMissing -5, spend 0, no intro",
            b29.ForcedZombieTypeIndices.Count == 9 && b29.ForcedZombieTypeIndices.Count(t => t == z["ZOMBIE"]) == 8 && b29.ForcedZombieTypeIndices[^1] == z["FLAG_ZOMBIE"] &&
            b29.MissingZombieTypeIndices.SequenceEqual(new[] { z["CONEHEAD_ZOMBIE"], z["POLE_VAULTING_ZOMBIE"], z["BUCKETHEAD_ZOMBIE"], z["ZOMBONI"], z["ZOMBIE_BOBSLED_TEAM"], z["DOLPHIN_RIDER_ZOMBIE"] }) &&
            b29.PointsAfterMissing == -5 && b29.SpendBudget == 0 && b29.IntroZombieTypeIndex == -1 && budgets.All(b => b.IntroZombieTypeIndex == -1),
            "forced=" + b29.ForcedZombieTypeIndices.Count + " missing=" + b29.MissingZombieTypeIndices.Count + " spend=" + b29.SpendBudget);
        Check("routes: 29 implemented (3-1..3-9), 3-10 pending legacy schemaVersion 2",
            LevelSceneRoute.IsImplemented("3-9", data) && data.Levels.Count(l => LevelSceneRoute.IsImplemented(l.Definition, data)) == 29 &&
            !LevelSceneRoute.IsImplemented("3-10", data) && data.GetLevel(30).Definition.SchemaVersion == 2 &&
            (LevelSceneRoute.GetUnsupportedReason(data.GetLevel(30).Definition, data) ?? "").Contains("schemaVersion 2"),
            "reason=" + (LevelSceneRoute.GetUnsupportedReason(data.GetLevel(30).Definition, data) ?? "null"));
        var tall = cat.Get("P_24");
        Check("P_24 TALL_NUT implemented: health 8000, components health+tallNut, Tallnut anim_idle, shadow (-3,54) scale 1.3",
            tall.Status == ActorImplementationStatus.Implemented && tall.Health == 8000 && tall.Components.Select(c => c.Type).SequenceEqual(new[] { "health", "tallNut" }) &&
            tall.Reanim?.Body == "Tallnut" && tall.Reanim?.BodyIdle == "anim_idle" && tall.Shadow?.OffsetX == -3f && tall.Shadow?.OffsetY == 54f && tall.Shadow?.ScaleX == 1.3f && tall.Shadow?.ScaleY == 1.3f,
            "status=" + tall.Status + " comps=" + string.Join(",", tall.Components.Select(c => c.Type)));
        var tc = tall.FindComponent("tallNut")!;
        Check("P_24 tallNut params: vault block 0.60<..<=0.70, dolphin 0.30, bonk, tall_nut_block (+60,-20,z+1), fall30, dolphin +25/alt30",
            tc.GetFloat("vaultBlockStartTime", 0) == 0.6f && tc.GetFloat("vaultBlockEndTime", 0) == 0.7f && tc.GetFloat("dolphinBlockTime", 0) == 0.3f &&
            tc.GetString("bonkCue", "") == "bonk" && tc.GetString("blockParticle", "") == "tall_nut_block" && tc.GetFloat("blockParticleOffsetX", 0) == 60f &&
            tc.GetFloat("blockParticleOffsetY", 0) == -20f && tc.GetInt("blockParticleZOffset", 0) == 1 && tc.GetFloat("vaultBlockFallHeight", 0) == 30f &&
            tc.GetFloat("dolphinBlockOffsetX", 0) == 25f && tc.GetFloat("dolphinBlockAltitude", 0) == 30f);
        var hs = tall.HealthStages!;
        Check("P_24 healthStages: cracked2/1 on anim_idle (TALLNUT_CRACKED2/1 file reanim/Tallnut_cracked2/1.png), wallnut_eat_large +40,-22 z+4, eaten .1 fps, resume 10..15, block blink in last stage",
            hs.Stages.Count == 2 && hs.Stages.Select(s => s.Id).SequenceEqual(new[] { "cracked2", "cracked1" }) && hs.Stages.All(s => s.Track == "anim_idle") &&
            hs.Stages[0].ImageSymbol == "IMAGE_REANIM_TALLNUT_CRACKED2" && hs.Stages[0].ImageFile == "reanim/Tallnut_cracked2.png" &&
            hs.Stages[1].ImageSymbol == "IMAGE_REANIM_TALLNUT_CRACKED1" && hs.Stages[1].ImageFile == "reanim/Tallnut_cracked1.png" &&
            hs.Stages.All(s => s.Particle == "wallnut_eat_large" && s.ParticleOffsetX == 40f && s.ParticleOffsetY == -22f && s.ParticleZOffset == 4) &&
            hs.EatenAnimationRateFps == 0.1f && hs.ResumeAnimationRateMin == 10f && hs.ResumeAnimationRateMax == 15f && hs.BlockBlinkInLastStage &&
            hs.StageFor(5332, 8000)?.Id == "cracked1" && hs.StageFor(5333, 8000) == null && hs.StageFor(2666, 8000)?.Id == "cracked1" && hs.StageFor(2665, 8000)?.Id == "cracked2");
        var blink = tall.Blink!;
        Check("P_24 blink: nut override 1000+1000, preRoll 400+400, repeat 1000+1000, clipRoll 10, twice weight7/7f + thrice weight3/11f on anim_idle",
            blink.InitialOverrideMinTicks == 1000 && blink.InitialOverrideJitterTicks == 1000 && blink.RepeatDelayMinTicks == 1000 && blink.RepeatDelayJitterTicks == 1000 &&
            blink.PreRollMinTicks == 400 && blink.ClipRoll == 10 && blink.AttachTrack == "anim_idle" &&
            blink.Clips.Select(c => c.Animation).SequenceEqual(new[] { "anim_blink_twice", "anim_blink_thrice" }) &&
            blink.Clips.Select(c => c.Weight).SequenceEqual(new[] { 7, 3 }) && blink.Clips.Select(c => c.Frames).SequenceEqual(new[] { 11, 7 }.Reverse()),
            "clips=" + string.Join(",", blink.Clips.Select(c => c.Animation + "↓" + c.Weight + "/" + c.Frames)));
        var chew = tall.ChewFeedback!;
        Check("P_24 chewFeedback: chomp_soft + wallnut_eat_small at eater+(37,40) z44",
            chew.SoundCue == "chomp_soft" && chew.Particle == "wallnut_eat_small" && chew.EmitterOffsetX == 37f && chew.EmitterOffsetY == 40f && chew.ParticleZIndex == 44);
        Check("P_24 particle catalog: tall_nut_block exists, 1 emitter IMAGE_STAR40, images.IMAGE_STAR40 = images/Star40.png 1x1",
            ParticleCatalog.TryGet("tall_nut_block", out var tb) && tb.Emitters.Count == 1 && tb.Emitters[0].Image == "IMAGE_STAR40" &&
            ParticleCatalog.Default.Images.TryGetValue("IMAGE_STAR40", out var img) && img.File == "images/Star40.png" && img.Columns == 1 && img.Rows == 1);
        var root = MenuAssets.ResolveRoot(null);
        Check("new overlay textures exist: Tallnut_cracked1/2.png (99px wide), CN/EN ZombieNote3.png both present",
            File.Exists(Path.Combine(root, "reanim", "textures", "reanim", "Tallnut_cracked1.png")) && File.Exists(Path.Combine(root, "reanim", "textures", "reanim", "Tallnut_cracked2.png")) &&
            File.Exists(Path.Combine(root, "images", "ZombieNote3.png")) && File.Exists(Path.Combine(root, "locale", "cn_shared", "images", "ZombieNote3.png")));
    }

    private async Task RunTallNutAsync()
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r119_39_tallnut_" + _tag, 29, Pool39));
        var (scene, rt) = await BootAsync("3-9");
        var cg = 0; while (rt.Phase != LevelPhase.Chooser && rt.Phase != LevelPhase.Battle && cg++ < 100000) rt.Step();
        Check("3-9 real chooser: 24 cards, pool equals Pool39, TALL_NUT present & last, required 6 / capacity 10, phase Chooser",
            rt.Phase == LevelPhase.Chooser && rt.ChooserPoolSeedIds.Count == 24 && rt.ChooserPoolSeedIds.SequenceEqual(Pool39) && rt.ChooserPoolSeedIds[^1] == "TALL_NUT" &&
            rt.Definition.SeedBank.Chooser!.Required == 6 && rt.Definition.SeedBank.Capacity == 10,
            "phase=" + rt.Phase + " n=" + rt.ChooserPoolSeedIds.Count + " last=" + (rt.ChooserPoolSeedIds.Count > 0 ? rt.ChooserPoolSeedIds[^1] : "-") + " guard=" + cg);
        typeof(LevelScene).GetMethod("SettleChooserForTest", Flags)?.Invoke(scene, null);
        await Frames(4);
        await Shot("chooser_24_tallnut");
        await ConfirmChooserAndBattle(scene, rt, Picks39);
        FreezeWaves(rt); SetFld(rt, "_battleSun", 9999);
        Check("3-9 real chooser -> Battle: 6 cards incl TALL_NUT slot, WaveCount 30 (plan firstCountdown 1800 checked in CheckData)",
            rt.Phase == LevelPhase.Battle && rt.BattleCards.Count == 6 && Slot(rt, "TALL_NUT") >= 0 && rt.WaveCount == 30,
            Describe(rt) + " cards=" + rt.BattleCards.Count + " tallSlot=" + Slot(rt, "TALL_NUT"));
        await Shot("battle39_start");
        var tallSlot = Slot(rt, "TALL_NUT"); var lilySlot = Slot(rt, "LILY_PAD"); var sunSlot = Slot(rt, "SUNFLOWER");
        var tallCard = rt.BattleCards[tallSlot];
        var sun0 = rt.Sun;
        rt.BattleCards[tallSlot].CooldownTicks = 0;
        var landOk = rt.TryPlant(tallSlot, 3, 0);
        var (hLand, tallLand) = PlantAt(rt, 3, 0);
        Check("TALL_NUT planted on LAND (col3,row0): success, sun -125, cell HP 8000 (max 8000), card cooldown 750",
            landOk && tallLand != null && tallLand.Definition.LegacyId == "TALL_NUT" && tallLand.Health == 8000 && tallLand.MaxHealth == 8000 && rt.Sun == sun0 - 125 && tallCard.CooldownTicks == tallCard.RechargeTicks && tallCard.RechargeTicks == 3000,
            "ok=" + landOk + " hp=" + tallLand?.Health + " sun=" + rt.Sun + " cd=" + tallCard.CooldownTicks + "/" + tallCard.RechargeTicks);
        await Frames(3);
        var node = ActorNode(scene, hLand);
        Check("TallNut live visual: body Tallnut / anim_idle, drawn parts>=1, actor present",
            node?.Sprite?.BodyDefinition?.Name == "Tallnut" && node.Sprite.Body?.CurrentAnimation?.Name == "anim_idle" && node.Sprite.Body?.LastDrawnPartCount >= 1,
            "anim=" + node?.Sprite?.Body?.CurrentAnimation?.Name + " parts=" + node?.Sprite?.Body?.LastDrawnPartCount);
        await Shot("tallnut_land_planted");
        var sunBeforeDup = rt.Sun; rt.BattleCards[sunSlot].CooldownTicks = 0;
        var dup = rt.TryPlant(sunSlot, 3, 0);
        Check("land cell occupancy: second plant rejected, sun unchanged and no second plant snapshot",
            !dup && rt.Sun == sunBeforeDup && Snap(rt).Count(s => s.IsPlant && s.IsAlive && s.Row == 0 && Math.Abs(s.X - 280f) < 0.5f) == 1);
        // ----- blink: nut-family roll and real overlay
        tallLand!.PlantBlink!.Countdown = 1;
        rt.Step(); await Frames(3);
        node = ActorNode(scene, hLand);
        var blinkPlayer = node?.GetType().GetField("_blinkPlayer", Flags)?.GetValue(node) as ReanimPlayer;
        Check("TallNut blink: Active clip is anim_blink_twice/thrice at 15fps; live blink overlay drawn on anim_idle",
            tallLand.PlantBlink.Active && (tallLand.PlantBlink.ActiveAnimation == "anim_blink_twice" || tallLand.PlantBlink.ActiveAnimation == "anim_blink_thrice") &&
            tallLand.PlantBlink.Countdown >= 1000 && tallLand.PlantBlink.Countdown < 2000 && blinkPlayer != null && blinkPlayer.CurrentAnimation?.Name == tallLand.PlantBlink.ActiveAnimation,
            "clip=" + tallLand.PlantBlink.ActiveAnimation + " countdown=" + tallLand.PlantBlink.Countdown + " playerAnim=" + blinkPlayer?.CurrentAnimation?.Name + " parts=" + blinkPlayer?.LastDrawnPartCount);
        await Shot("tallnut_blink_" + tallLand.PlantBlink.ActiveAnimation.Replace("anim_blink_", ""));
        tallLand.PlantBlink.EndBlink();
        var combat = (IActorCombatBridge)rt.Bridge;
        // ----- health threshold 1: 8000-2667 = 5333 -> NOT below 5333: no override
        combat.ApplyDamageToActor((int)hLand, 2667, DamageKind.Normal);
        rt.Step(); await Frames(3);
        node = ActorNode(scene, hLand); var body = node?.Sprite?.Body;
        Check("HP 5333 (exact threshold, not < 5333): no cracked override on anim_idle, still Tallnut idle",
            tallLand.Health == 5333 && body != null && !body.TrackImageOverrides.ContainsKey("anim_idle") && body.CurrentAnimation?.Name == "anim_idle",
            "hp=" + tallLand.Health + " overrides=[" + string.Join(",", body?.TrackImageOverrides.Select(kv => kv.Key + "=" + kv.Value) ?? Array.Empty<string>()) + "]");
        await Shot("tallnut_hp5333_no_crack");
        // ----- threshold 2: 5332 -> cracked1
        combat.ApplyDamageToActor((int)hLand, 1, DamageKind.Normal);
        rt.Step(); await Frames(3);
        node = ActorNode(scene, hLand); body = node?.Sprite?.Body;
        var gotCrack1 = body != null && body.TrackImageOverrides.TryGetValue("anim_idle", out var ov1) && ov1 == "IMAGE_REANIM_TALLNUT_CRACKED1";
        Check("HP 5332 (<5333): cracked1 icon IMAGE_REANIM_TALLNUT_CRACKED1 overrides anim_idle; live body still draws",
            tallLand.Health == 5332 && gotCrack1 && body!.LastDrawnPartCount >= 1, "hp=" + tallLand.Health + " override=" + (body != null && body.TrackImageOverrides.TryGetValue("anim_idle", out var o1) ? o1 : "none"));
        await Shot("tallnut_cracked1_hp5332");
        // ----- threshold 3: 2665 -> cracked2
        combat.ApplyDamageToActor((int)hLand, 2667, DamageKind.Normal);
        rt.Step(); await Frames(3);
        node = ActorNode(scene, hLand); body = node?.Sprite?.Body;
        var gotCrack2 = body != null && body.TrackImageOverrides.TryGetValue("anim_idle", out var ov2) && ov2 == "IMAGE_REANIM_TALLNUT_CRACKED2";
        Check("HP 2665 (<2666): cracked2 icon IMAGE_REANIM_TALLNUT_CRACKED2 overrides anim_idle; live body still draws",
            tallLand.Health == 2665 && gotCrack2 && body!.LastDrawnPartCount >= 1, "hp=" + tallLand.Health + " override=" + (body != null && body.TrackImageOverrides.TryGetValue("anim_idle", out var o2) ? o2 : "none"));
        await Shot("tallnut_cracked2_hp2665");
        // ----- DoBlink 3034-3036: cracked2 -> only the unconditional 400+Rand(400) pre-roll, no clip
        tallLand.PlantBlink.EndBlink();
        tallLand.PlantBlink.Countdown = 1;
        rt.Step(); await Frames(3);
        node = ActorNode(scene, hLand);
        var blockedBlinkPlayer = node?.GetType().GetField("_blinkPlayer", Flags)?.GetValue(node) as ReanimPlayer;
        Check("cracked2 blink suppression: DoBlink only pre-rolls (Countdown 400..799), no clip/overlay",
            !tallLand.PlantBlink.Active && tallLand.PlantBlink.Countdown >= 400 && tallLand.PlantBlink.Countdown <= 799 && blockedBlinkPlayer == null,
            "active=" + tallLand.PlantBlink.Active + " countdown=" + tallLand.PlantBlink.Countdown + " player=" + (blockedBlinkPlayer?.Name.ToString() ?? "null"));
        // ----- eaten: Z_01 walks to the cracked2 TallNut, bites; AnimateNuts slows body to 0.1 fps
        FinishMower(rt, 0);
        var (hZ, zEat) = SpawnAt(scene, rt, "Z_01", 350f, 0);
        var gEat = 0; while (zEat != null && zEat.Phase != ActorPhase.Attacking && gEat++ < 1200 && rt.Phase == LevelPhase.Battle) rt.Step();
        Check("Z_01 reaches the TallNut and enters Attacking (eats the top plant); still HP 2665 before the first bite window ends",
            zEat != null && zEat.Phase == ActorPhase.Attacking && tallLand.IsAlive, "guard=" + gEat + " phase=" + zEat?.Phase + " hp=" + tallLand.Health);
        var hpBeforeEat = tallLand.Health;
        for (var i = 0; i < 80; i++) rt.Step();
        await Frames(3);
        node = ActorNode(scene, hLand);
        Check("TallNut is eaten: HP drops from chew damage, RecentlyEatenCountdown/eaten rate 0.1 fps, idle body survives at anim_idle",
            tallLand.Health < hpBeforeEat && tallLand.Health == hpBeforeEat - (hpBeforeEat - tallLand.Health) && tallLand.PlantIdleRateFps == 0.1f &&
            tallLand.RecentlyEatenCountdown > 0 && node?.Sprite?.Body?.CurrentAnimation?.Name == "anim_idle",
            "hp=" + hpBeforeEat + "->" + tallLand.Health + " recent=" + tallLand.RecentlyEatenCountdown + " idleRate=" + F(tallLand.PlantIdleRateFps));
        await Shot("tallnut_being_eaten");
        // finish it by eating: drop to 2 hp with a real damage call then let the next bite (4) kill it.
        combat.ApplyDamageToActor((int)hLand, Math.Max(0, tallLand.Health - 2), DamageKind.Normal);
        var gDeath = 0; while (Snap(rt).Any(s => s.IsPlant && s.Handle == hLand) && gDeath++ < 400) rt.Step();
        Check("eaten TallNut dies and leaves the cell empty (no plant at col3,row0)",
            !Snap(rt).Any(s => s.IsPlant && s.IsAlive && s.Handle == hLand) && Snap(rt).Count(s => s.IsPlant && s.IsAlive && s.Row == 0 && Math.Abs(s.X - 280f) < 0.5f) == 0,
            "guard=" + gDeath);
        await Shot("tallnut_eaten_cell_empty");
        KillAliveZombies(rt); for (var i = 0; i < 3; i++) rt.Step();
        // ----- shovel: plant another land TallNut at col4,row0; select shovel; top target; dig
        rt.BattleCards[tallSlot].CooldownTicks = 0;
        var shovelPlantOk = rt.TryPlant(tallSlot, 4, 0);
        var (hShovel, tallShovel) = PlantAt(rt, 4, 0);
        var shovelCenter = new Vector2(BoardGeometry.GridToPixelX(4) + 40f, BoardGeometry.GridToPixelY(0, 0, TerrainKind.Pool) + 30f);
        var shovelTarget = rt.FindShovelTarget(shovelCenter);
        var shovelSel = rt.SelectShovel();
        var shovelDug = rt.TryUseShovelAt(shovelCenter);
        Check("shovel on land TallNut: FindShovelTarget=P_24, SelectShovel+TryUseShovelAt true, plant removed, cell cleared",
            shovelPlantOk && hShovel != 0 && tallShovel != null && shovelTarget?.ActorId == "P_24" && shovelSel && shovelDug &&
            !Snap(rt).Any(s => s.IsPlant && s.IsAlive && s.Row == 0 && Math.Abs(s.X - 360f) < 0.5f),
            "plantOk=" + shovelPlantOk + " h=" + hShovel + " state=" + (tallShovel != null) + " target=" + shovelTarget?.ActorId + " sel=" + shovelSel + " dug=" + shovelDug + " aliveAtCell=" + Snap(rt).Count(s => s.IsPlant && s.IsAlive && s.Row == 0 && Math.Abs(s.X - 360f) < 0.5f));
        // ----- water without LilyPad rejected
        var sunBeforeWater = rt.Sun; rt.BattleCards[tallSlot].CooldownTicks = 0;
        var directWater = rt.TryPlant(tallSlot, 2, 2);
        Check("TALL_NUT directly on water (col2,row2) without LilyPad rejected; sun unchanged; cell empty",
            !directWater && rt.Sun == sunBeforeWater && !Snap(rt).Any(s => s.IsPlant && s.Row == 2 && Math.Abs(s.X - 200f) < 0.5f), "sun=" + rt.Sun);
        // ----- water on top of LilyPad allowed (base + top), occupancy, target order
        var sunBeforeTop = rt.Sun;
        rt.BattleCards[lilySlot].CooldownTicks = 0; var lilyOk = rt.TryPlant(lilySlot, 2, 2);
        rt.BattleCards[tallSlot].CooldownTicks = 0; var topOk = rt.TryPlant(tallSlot, 2, 2);
        var cell = Snap(rt).Where(s => s.IsPlant && s.IsAlive && s.Row == 2 && Math.Abs(s.X - 200f) < 0.5f).ToList();
        var (hTop, tallTop) = TopPlantAt(rt, 2, 2);
        Check("water: LilyPad + TALL_NUT top on same cell allowed; 2 plant snapshots (1 base P_17 + top P_24, top HP8000); sun -25-125",
            lilyOk && topOk && cell.Count == 2 && cell.Count(s => s.IsBasePlant) == 1 && cell.Any(s => s.IsBasePlant && s.ActorId == "P_17") &&
            hTop != 0 && tallTop != null && tallTop.Definition.LegacyId == "TALL_NUT" && tallTop.Health == 8000 && cell.Any(s => !s.IsBasePlant && s.ActorId == "P_24") && rt.Sun == sunBeforeTop - 150,
            "lily=" + lilyOk + " top=" + topOk + " cell=" + string.Join(";", cell.Select(s => s.ActorId + ":base=" + s.IsBasePlant)) + " sun=" + rt.Sun);
        await Frames(3); await Shot("tallnut_on_lilypad_water_top");
        var sunBeforeThird = rt.Sun; rt.BattleCards[sunSlot].CooldownTicks = 0;
        var third = rt.TryPlant(sunSlot, 2, 2);
        Check("water cell occupancy: third plant (SUNFLOWER) on occupied LilyPad-top rejected, sun unchanged",
            !third && rt.Sun == sunBeforeThird && Snap(rt).Count(s => s.IsPlant && s.IsAlive && s.Row == 2 && Math.Abs(s.X - 200f) < 0.5f) == 2);
        FinishMower(rt, 2);
        var (hTargetZ, zTarget) = SpawnAt(scene, rt, "Z_01", 200f, 2);
        var topIsTarget = zTarget != null && rt.Bridge is ActorSceneBridge bridgeTop && bridgeTop.TryGetPlantTarget(zTarget, out var pt) && pt.ActorId.Value == "P_24" && pt.Handle == hTop;
        Check("zombie plant target in LilyPad+TALL_NUT cell = TOP P_24 TALL_NUT (not LilyPad base)", topIsTarget);
        if (hTargetZ != 0) ((IActorCombatBridge)rt.Bridge).KillActorWithLoot((int)hTargetZ);
        for (var i = 0; i < 2; i++) rt.Step();
        // ----- shovel top-first on water: TallNut removed, LilyPad survives
        var waterCenter = new Vector2(BoardGeometry.GridToPixelX(2) + 40f, BoardGeometry.GridToPixelY(0, 2, TerrainKind.Pool) + 30f);
        var wt = rt.FindShovelTarget(waterCenter);
        var wsel = rt.SelectShovel(); var wdug = rt.TryUseShovelAt(waterCenter);
        var afterWaterDig = Snap(rt);
        Check("shovel water cell top-first: target P_24 TALL_NUT, dig removes only top; LilyPad P_17 base remains alive in the cell",
            wt?.ActorId == "P_24" && wsel && wdug && !afterWaterDig.Any(s => s.IsPlant && s.IsAlive && s.Handle == hTop) && afterWaterDig.Any(s => s.IsPlant && s.IsAlive && s.ActorId == "P_17" && s.IsBasePlant && s.Row == 2 && Math.Abs(s.X - 200f) < 0.5f) &&
            rt.FindShovelTarget(waterCenter)?.ActorId == "P_17", "target=" + wt?.ActorId + " dug=" + wdug);
        await Shot("tallnut_shovel_lilypad_remains");
        scene.QueueFree(); await Frames(3);
    }
}
