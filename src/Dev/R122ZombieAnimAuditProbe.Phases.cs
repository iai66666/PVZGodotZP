using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Combat;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Dev;

public partial class R122ZombieAnimAuditProbe
{
    private List<ZombieActor> TeamActors(LevelRuntime rt)
    {
        var list = new List<ZombieActor>();
        foreach (var s in Snap(rt))
            if (s.IsZombie && s.ActorId == "Z_14")
            {
                var a = ZActor(rt, s.Handle);
                if (a is not null && !a.State.RemoveRequested) list.Add(a);
            }
        return list;
    }

    private async Task<(long Handle, ActorInstance? State)> PlantLily(LevelRuntime rt, int col, int row)
    {
        var before = Snap(rt).Where(s => s.IsPlant).Select(s => s.Handle).ToHashSet();
        var slot = Slot(rt, "LILY_PAD");
        if (slot < 0) return (0, null);
        rt.BattleCards[slot].CooldownTicks = 0;
        var ok = rt.TryPlant(slot, col, row);
        if (!ok) return (0, null);
        var ns = Snap(rt).Where(s => s.IsPlant && !before.Contains(s.Handle)).OrderByDescending(s => s.Handle).FirstOrDefault();
        if (ns.Handle == 0) return (0, null);
        return (ns.Handle, NodeFor(rt, ns.Handle)?.State);
    }

    private async Task RunSnorkelChecks()
    {
        var rt = _rt!;
        await ClearZombies(rt);
        const string WW1 = "Zombie_snorkle_whitewater", WW2 = "Zombie_snorkle_whitewater2";
        var s = SpawnZ(rt, "Z_12", 712f, 2); var a = s.Actor!; var st = a.State;
        a.SyncVisualFrame();
        var body = a.Sprite!.Body!;
        Check("Z_12 SetupWaterTrack: Zombie_snorkle_whitewater + whitewater2 ignore clip/colour/additive from spawn",
            body.IgnoreClipRectTracks.Contains(WW1) && body.IgnoreClipRectTracks.Contains(WW2) &&
            body.IgnoreColorOverrideTracks.Contains(WW1) && body.IgnoreColorOverrideTracks.Contains(WW2) &&
            body.IgnoreExtraAdditiveTracks.Contains(WW1) && body.IgnoreExtraAdditiveTracks.Contains(WW2),
            "clip=[" + string.Join(",", body.IgnoreClipRectTracks) + "]");
        Check("Z_12 deck spawn: land walk clip anim_walk, phase " + st.SnorkelPhase, body.CurrentAnimation?.Name == "anim_walk" && st.SnorkelPhase == SnorkelPhase.Walking, "clip=" + body.CurrentAnimation?.Name);

        rt.Step(); a.SyncVisualFrame();
        Check("Z_12 enters INTO_POOL at x 700..720: anim_jumpinpool begins with StartBlend(20)",
            st.SnorkelPhase == SnorkelPhase.IntoPool && body.CurrentAnimation?.Name == "anim_jumpinpool" && body.MaxBlendCounter == 20,
            $"phase={st.SnorkelPhase} clip={body.CurrentAnimation?.Name} blend={body.MaxBlendCounter} cursor={F(body.Cursor)}");
        var counters = new List<int> { body.MaxBlendCounter };
        var jumpCursorMismatch = 0; var samples = 0;
        for (var i = 0; i < 20 && st.SnorkelPhase == SnorkelPhase.IntoPool; i++)
        {
            rt.Step(); a.SyncVisualFrame(); counters.Add(body.MaxBlendCounter);
            if (st.SnorkelPhase == SnorkelPhase.IntoPool)
            {
                samples++;
                var exp = Math.Min(18f, st.SnorkelAnimTime * 18f);
                if (Math.Abs(body.Cursor - exp) > 0.03f) jumpCursorMismatch++;
            }
        }
        Check("Z_12 anim_jumpinpool StartBlend(20) counter decrements exactly once per 100Hz tick to 0",
            counters.Count >= 21 && counters.Take(21).SequenceEqual(Enumerable.Range(0, 21).Select(k => 20 - k)),
            "counters=" + string.Join(",", counters.Take(23)));
        Check("Z_12 anim_jumpinpool frame cursor = mAnimTime*(19-1) (source GetFrameTime non-full-last)",
            samples >= 10 && jumpCursorMismatch == 0, $"samples={samples} mismatches={jumpCursorMismatch} t={F(st.SnorkelAnimTime)} cursor={F(body.Cursor)}");
        var clipMismatch = 0; var clipSamples = 0; var guard = 0;
        while (st.SnorkelPhase == SnorkelPhase.IntoPool && guard++ < 400)
        {
            rt.Step(); a.SyncVisualFrame();
            if (st.SnorkelPhase != SnorkelPhase.IntoPool) break;
            clipSamples++;
            float? expClip = st.SnorkelAnimTime >= 0.8f ? 131f : null;
            var act = body.ClipBottomLocal;
            var ok = (expClip is null && act is null) || (expClip is not null && act is not null && Math.Abs(expClip.Value - act.Value) < 0.05f);
            if (!ok) clipMismatch++;
        }
        Check("Z_12 IntoPool waterline clip is OFF before mAnimTime 0.8 and local 131 afterwards (sampled each tick)",
            clipMismatch == 0 && clipSamples > 30, $"samples={clipSamples} mismatches={clipMismatch} guard={guard}");
        Check("Z_12 enters WALKING_IN_POOL: InPool true, Phase Submerged, speed .3, clip anim_swim",
            st.SnorkelPhase == SnorkelPhase.WalkingInPool && st.InPool && st.Phase == ActorPhase.Submerged && Math.Abs(st.Speed - 0.3f) < 0.001f && body.CurrentAnimation?.Name == "anim_swim",
            $"phase={st.SnorkelPhase} inPool={st.InPool} phase2={st.Phase} speed={F(st.Speed)} clip={body.CurrentAnimation?.Name} alt={F(st.Altitude)}");
        Check("Z_12 anim_swim uses REANIM_LOOP_FULL_LAST_FRAME (ReanimPlayer.FullLastFrameLoop=true)", body.FullLastFrameLoop);
        // Full-last sampling: with count=7 the source loops pos = mAnimTime*7; cursor 6.5 must show cel 84.
        body.SeekFramePosition(6.5f);
        var lastFrame = body.CurrentGlobalFrame;
        var lastVis = body.IsTrackVisibleNow("anim_head1"); // original frame 84 draws ONLY headwater + whitewater tracks
        Check("Z_12 anim_swim full-last loop: frame position 6.5 draws the last authored cel 84 (not 83), headwater track visible", lastFrame == 84 && lastVis, $"globalFrame={lastFrame} visibleHeadwater={lastVis}");
        a.SyncVisualFrame();
        var swimMismatch = 0; var swimSamples = 0; guard = 0;
        while (st.SnorkelPhase == SnorkelPhase.WalkingInPool && guard++ < 20)
        {
            rt.Step(); a.SyncVisualFrame();
            if (st.SnorkelPhase != SnorkelPhase.WalkingInPool) break;
            swimSamples++;
            var exp = st.SnorkelAnimTime * 7f;
            if (Math.Abs(body.Cursor - exp) > 0.04f) swimMismatch++;
        }
        Check("Z_12 anim_swim cursor = mAnimTime*7 (full-last uses frameCount intervals)", swimSamples > 5 && swimMismatch == 0, $"samples={swimSamples} mismatches={swimMismatch} cursor={F(body.Cursor)} exp={F(st.SnorkelAnimTime * 7f)}");
        Check("Z_12 swimming waterline clip = 121-(-alt-5+20-20*scale) = 126+alt", body.ClipBottomLocal is { } cb && Math.Abs(cb - (126f + st.Altitude)) < 0.05f, $"clip={body.ClipBottomLocal} altitude={F(st.Altitude)}");

        // real painted pixels: the wake must survive the active waterline clip (source SetupWaterTrack ignore).
        {
            // pick a sample where whitewater has a visible cel; advance until it is visible.
            var gg = 0; while (!body.IsTrackVisibleNow(WW1) && gg++ < 80) { rt.Step(); a.SyncVisualFrame(); }
            var with = await Capture("snorkel_swim_water_on");
            var d = await MeasureHidden(with, () => { body.HiddenTracks.Add(WW1); body.QueueRedraw(); }, () => { body.HiddenTracks.Remove(WW1); body.QueueRedraw(); }, "snorkel_swim_water_off");
            Check("Z_12 swimming: Zombie_snorkle_whitewater paints pixels while waterline clip is active (hide-track viewport diff > 20)", d.Count > 20 && body.ClipMaterialActive, $"pixels={d.Count} bbox=({d.MinX},{d.MinY})-({d.MaxX},{d.MaxY}) clipActive={body.ClipMaterialActive} layers={body.InlineAdditiveLayerCount}");
            a.SyncVisualFrame();
        }

        // Chilled: body tint blue, water tracks stay white/no additive (SetupWaterTrack colour/additive ignores)
        {
            st.ChilledTicks = 2000; a.SyncVisualFrame(); await Frames(1);
            var chilled = new Color(75f / 255f, 75f / 255f, 1f, 1f);
            Check("Z_12 chilled: body tint (75,75,255), but both whitewater tracks stay White / additive Black",
                body.Tint.R > 0.28f && body.Tint.R < 0.31f && body.Tint.B > 0.99f &&
                body.EffectiveTintForTrack(WW1) == Colors.White && body.EffectiveTintForTrack(WW2) == Colors.White &&
                body.EffectiveAdditiveForTrack(WW1) == Colors.Black && body.EffectiveAdditiveForTrack(WW2) == Colors.Black,
                $"bodyTint={body.Tint} ww1Tint={body.EffectiveTintForTrack(WW1)} ww1Add={body.EffectiveAdditiveForTrack(WW1)}");
            await Capture("snorkel_chilled_whitewater_stays_white");
            st.ChilledTicks = 0; a.SyncVisualFrame();
        }

        // manual state-driven clip mapping for UpToEat / EatingInPool / DownFromEat (same 100Hz cursor the component writes)
        {
            var savePhase = st.SnorkelPhase; var saveT = st.SnorkelAnimTime;
            st.SnorkelPhase = SnorkelPhase.UpToEat; st.SnorkelAnimTime = 0.413f; a.SyncVisualFrame();
            var upOk = body.CurrentAnimation?.Name == "anim_uptoeat" && Math.Abs(body.Cursor - 0.413f * 11f) < 0.02f && !body.FullLastFrameLoop;
            st.SnorkelPhase = SnorkelPhase.EatingInPool; st.SnorkelAnimTime = 0.54f; a.SyncVisualFrame();
            var eatOk = body.CurrentAnimation?.Name == "anim_eat" && Math.Abs(body.Cursor - 0.54f * 24f) < 0.02f && !body.FullLastFrameLoop;
            st.SnorkelPhase = SnorkelPhase.DownFromEat; st.SnorkelAnimTime = 0.35f; a.SyncVisualFrame();
            var downOk = body.CurrentAnimation?.Name == "anim_uptoeat" && Math.Abs(body.Cursor - 0.35f * 11f) < 0.02f && body.Speed > 0f;
            Check("Z_12 anim_uptoeat (once, 12f): cursor=mAnimTime*11", upOk, $"clip={body.CurrentAnimation?.Name} cursor={F(body.Cursor)} exp={F(0.413f * 11f)}");
            Check("Z_12 anim_eat (REANIM_LOOP, 25f): cursor=mAnimTime*24, not full-last", eatOk, $"clip={body.CurrentAnimation?.Name} cursor={F(body.Cursor)} exp={F(0.54f * 24f)}");
            // The component clock mAnimTime descends 1->0 for PLAY_ONCE_AND_HOLD rate -24; the body is seek-driven (positive
            // absolute Speed is only the cached playback scale). Source has no separate reverse clip: cursor=mAnimTime*11.
            Check("Z_12 DownFromEat: anim_uptoeat seeked by descending component mAnimTime, cursor=mAnimTime*11", downOk, $"clip={body.CurrentAnimation?.Name} cursor={F(body.Cursor)} speed={F(body.Speed)}");
            st.SnorkelPhase = savePhase; st.SnorkelAnimTime = saveT; a.SyncVisualFrame();
        }

        // arm drop override (hp 170 < 2/3*270): hide lower/hand, upper swaps to UPPER2
        {
            _bridge!.ApplyDamageToActor(s.Handle, 100, DamageKind.Normal); a.SyncVisualFrame(); await Frames(1);
            Check("Z_12 arm drop (hp 170): ArmDropped, lower + hand hidden, Zombie_snorkle_outerarm_upper -> UPPER2",
                st.ArmDropped && body.HiddenTracks.Contains("Zombie_outerarm_lower") && body.HiddenTracks.Contains("Zombie_outerarm_hand") &&
                body.TrackImageOverrides.TryGetValue("Zombie_snorkle_outerarm_upper", out var sym) && sym == "IMAGE_REANIM_ZOMBIE_SNORKLE_OUTERARM_UPPER2",
                $"arm={st.ArmDropped} override={(body.TrackImageOverrides.TryGetValue("Zombie_snorkle_outerarm_upper", out var s0) ? s0 : "-")}");
            await Capture("snorkel_swim_armdrop_upper2");
        }

        // pool death: Snorkel has no anim_waterdeath -> anim_death @14fps, waterline clip must remain while dying
        {
            _bridge!.ApplyDamageToActor(s.Handle, 1000, DamageKind.Normal); a.SyncVisualFrame(); await Frames(1);
            Check("Z_12 killed in pool: DeathStarted anim_death (no waterdeath clip exists), rate fixed 14fps, 35 frames",
                st.DeathStarted && st.DeathAnimation == "anim_death" && Math.Abs(st.DeathRateFps - 14f) < 0.001f && st.DeathAnimationTicks == 250,
                $"death={st.DeathStarted} anim={st.DeathAnimation} rate={F(st.DeathRateFps)} ticks={st.DeathAnimationTicks}");
            Check("Z_12 DYING in pool: waterline clip STAYS active (local 126+altitude) and internal death cel cursor = DeathAnimTime*(35-1)",
                body.ClipMaterialActive && body.ClipBottomLocal is { } dcb && Math.Abs(dcb - (126f + st.Altitude)) < 0.05f && body.CurrentAnimation?.Name == "anim_death" &&
                Math.Abs(body.Cursor - st.DeathAnimTime * 34f) < 0.03f,
                $"clipActive={body.ClipMaterialActive} clip={body.ClipBottomLocal} exp={F(126f + st.Altitude)} anim={body.CurrentAnimation?.Name} cursor={F(body.Cursor)} expFrame={F(st.DeathAnimTime * 34f)}");
            await Capture("snorkel_pool_death_waterline");
            var gg = 0; while (st.CorpseFade < 0 && gg++ < 300) { rt.Step(); a.SyncVisualFrame(); }
            Check("Z_12 pool death: clip remains active at last frame / hold tick and corpse fade starts at poolHoldTicks (10)",
                gg <= 251 && st.CorpseFade >= 8 && body.ClipBottomLocal is { } dcb2 && Math.Abs(dcb2 - (126f + st.Altitude)) < 0.05f,
                $"ticks={gg} fade={st.CorpseFade} clip={body.ClipBottomLocal}");
            var g2 = 0; while (NodeFor(rt, s.Handle) is not null && g2++ < 80) rt.Step();
            Check("Z_12 pool death: removed ~10 ticks after hold (pool fade), no land 100-tick hold", g2 <= 20 && g2 >= 5, $"extraTicks={g2}");
        }
        await ClearZombies(rt);
    }

    private async Task RunDolphinChecks()
    {
        var rt = _rt!;
        await ClearZombies(rt);
        const string DWW = "Zombie_dolphinrider_whitewater", DIW = "Zombie_dolphinrider_dolphininwater";
        var s = SpawnZ(rt, "Z_15", 712f, 2); var a = s.Actor!; var st = a.State; a.SyncVisualFrame();
        var body = a.Sprite!.Body!;
        Check("Z_15 SetupWaterTrack: dolphinrider_whitewater + dolphininwater ignore clip/colour/additive from spawn",
            body.IgnoreClipRectTracks.Contains(DWW) && body.IgnoreClipRectTracks.Contains(DIW) &&
            body.IgnoreColorOverrideTracks.Contains(DWW) && body.IgnoreColorOverrideTracks.Contains(DIW) &&
            body.IgnoreExtraAdditiveTracks.Contains(DWW) && body.IgnoreExtraAdditiveTracks.Contains(DIW),
            "clip=[" + string.Join(",", body.IgnoreClipRectTracks) + "]");
        rt.Step(); a.SyncVisualFrame();
        Check("Z_15 walking with dolphin -> INTO_POOL: anim_jumpinpool begins with StartBlend(20)",
            st.DolphinPhase == DolphinRiderPhase.IntoPool && body.CurrentAnimation?.Name == "anim_jumpinpool" && body.MaxBlendCounter == 20,
            $"phase={st.DolphinPhase} clip={body.CurrentAnimation?.Name} blend={body.MaxBlendCounter}");
        var counters = new List<int> { body.MaxBlendCounter }; var curMis = 0; var smp = 0; var clipMis = 0;
        var guard = 0;
        while (st.DolphinPhase == DolphinRiderPhase.IntoPool && guard++ < 500)
        {
            rt.Step(); a.SyncVisualFrame();
            if (st.DolphinPhase != DolphinRiderPhase.IntoPool) break;
            if (counters.Count <= 21) counters.Add(body.MaxBlendCounter);
            smp++;
            var t = st.DolphinAnimTime;
            var expCur = Math.Min(44f, t * 44f);
            if (Math.Abs(body.Cursor - expCur) > 0.04f) curMis++;
            float? expClip = t >= 0.56f && t <= 0.65f ? 121f : (t >= 0.75f ? 131f : null);
            var act = body.ClipBottomLocal;
            var ok = (expClip is null && act is null) || (expClip is not null && act is not null && Math.Abs(expClip.Value - act.Value) < 0.05f);
            if (!ok) clipMis++;
        }
        Check("Z_15 anim_jumpinpool StartBlend(20) counter decrements once per tick to 0", counters.Count >= 21 && counters.Take(21).SequenceEqual(Enumerable.Range(0, 21).Select(k => 20 - k)), string.Join(",", counters.Take(23)));
        Check("Z_15 IntoPool clip 121 in [.56,.65], 131 at >=.75, OFF otherwise (every tick)", clipMis == 0 && smp > 40, $"samples={smp} mismatches={clipMis} guard={guard}");
        Check("Z_15 IntoPool cursor = mAnimTime*(45-1) (not *45) every sampled tick", curMis == 0 && smp > 40, $"mismatches={curMis} samples={smp}");
        Check("Z_15 entering pool: phase Riding, InPool, clip anim_ride", st.DolphinPhase == DolphinRiderPhase.Riding && st.InPool && body.CurrentAnimation?.Name == "anim_ride", $"phase={st.DolphinPhase} clip={body.CurrentAnimation?.Name}");
        a.SyncVisualFrame();
        Check("Z_15 RIDING: imageOffsetX +70 (Sprite local X 15+70=85), clip bottom 131, full-last anim_ride",
            Math.Abs(a.Sprite!.Position.X - 85f) < 0.1f && body.ClipBottomLocal is { } rc && Math.Abs(rc - 131f) < 0.05f && body.FullLastFrameLoop,
            $"spriteX={F(a.Sprite.Position.X)} clip={body.ClipBottomLocal} fullLast={body.FullLastFrameLoop}");
        Check("Z_15 RIDING: no ground shadow while InPool (ShowsGroundShadow false)", !st.ShowsGroundShadow && ShadowLayer(rt).Source!().Count(i => i.Kind == GroundShadowKind.Zombie) == 0);
        // ride: wait until mAnimTime>=0.86 -> before-frame must be last cel 142 (full-last *5)
        guard = 0; var rideSawLast = false; var rideMis = 0; var rideSawWW = false; var rideSawIW = false;
        while (st.DolphinPhase == DolphinRiderPhase.Riding && guard++ < 90)
        {
            rt.Step(); a.SyncVisualFrame();
            if (st.DolphinPhase != DolphinRiderPhase.Riding) break;
            var t = st.DolphinAnimTime;
            if (Math.Abs(body.Cursor - t * 5f) > 0.04f) rideMis++;
            if (t >= 0.86f && body.CurrentGlobalFrame == 142) rideSawLast = true;
            if (body.IsTrackVisibleNow(DWW)) rideSawWW = true;
            if (body.IsTrackVisibleNow(DIW)) rideSawIW = true;
            if (rideSawLast && rideSawWW && rideSawIW) break;
        }
        Check("Z_15 anim_ride full-last loop: cursor=mAnimTime*5 and last cel 142 drawn at mAnimTime>=.86", rideMis == 0 && rideSawLast, $"mismatches={rideMis} sawLast={rideSawLast}");
        Check("Z_15 Riding: whitewater + dolphininwater are visible in the authored riding frames", rideSawWW && rideSawIW, $"ww={rideSawWW} inwater={rideSawIW} t={F(st.DolphinAnimTime)} guard={guard}");
        // real painted wake pixels under the active waterline clip
        {
            var with = await Capture("dolphin_riding_water_on");
            var d = await MeasureHidden(with, () => { body.HiddenTracks.Add(DWW); body.QueueRedraw(); }, () => { body.HiddenTracks.Remove(DWW); body.QueueRedraw(); }, "dolphin_riding_water_off");
            Check("Z_15 Riding: Zombie_dolphinrider_whitewater paints pixels while clip is active (hide-track viewport diff > 20)", d.Count > 20 && body.ClipMaterialActive, $"pixels={d.Count} bbox=({d.MinX},{d.MinY})-({d.MaxX},{d.MaxY}) layers={body.InlineAdditiveLayerCount}");
            a.SyncVisualFrame();
        }
        {
            st.ChilledTicks = 2000; a.SyncVisualFrame(); await Frames(1);
            Check("Z_15 chilled: body is blue tinted but both water tracks stay White / additive Black",
                body.Tint.B > 0.99f && body.Tint.R < 0.32f && body.EffectiveTintForTrack(DWW) == Colors.White && body.EffectiveTintForTrack(DIW) == Colors.White &&
                body.EffectiveAdditiveForTrack(DWW) == Colors.Black && body.EffectiveAdditiveForTrack(DIW) == Colors.Black,
                $"bodyTint={body.Tint} wwTint={body.EffectiveTintForTrack(DWW)} inwaterTint={body.EffectiveTintForTrack(DIW)}");
            await Capture("dolphin_chilled_water_stays_white");
            st.ChilledTicks = 0; a.SyncVisualFrame();
        }

        // place a LilyPad in the dolphin's path (col 4 row 2) -> InJump -> landing -> WalkingInPool.
        var (lilyH, lilySt) = await PlantLily(rt, 4, 2);
        Check("LilyPad planted on pool cell col4/row2 for the Dolphin jump target", lilyH != 0 && lilySt is not null);
        guard = 0;
        while (st.DolphinPhase == DolphinRiderPhase.Riding && guard++ < 1500)
        {
            rt.Step(); a.SyncVisualFrame();
        }
        Check("Z_15 Riding reaches the plant -> IN_JUMP: anim_dolphinjump, jump counter " + st.DolphinJumpCounter, st.DolphinPhase == DolphinRiderPhase.InJump && body.CurrentAnimation?.Name == "anim_dolphinjump" && st.DolphinJumpCounter > 0, $"phase={st.DolphinPhase} clip={body.CurrentAnimation?.Name} guard={guard} x={F(st.X)}");
        var jumpMis = 0; var jumpSmp = 0; var jumpClipMis = 0; guard = 0;
        while (st.DolphinPhase == DolphinRiderPhase.InJump && guard++ < 260)
        {
            // sampled at the state produced by the previous tick's Step/SyncVisualFrame
            var t = st.DolphinAnimTime; jumpSmp++;
            if (Math.Abs(body.Cursor - Math.Min(22f, t * 22f)) > 0.04f) jumpMis++;
            float? expClip = t <= 0.06f ? 121f - (-st.Altitude - 10f) : (t >= 0.5f && t <= 0.76f ? 134f : null);
            var act = body.ClipBottomLocal;
            var ok = (expClip is null && act is null) || (expClip is not null && act is not null && Math.Abs(expClip.Value - act.Value) < 0.06f);
            if (!ok) jumpClipMis++;
            if (Math.Abs(a.Sprite!.Position.X - (15f + 70f + st.Altitude)) > 0.1f) jumpMis++;
            if (jumpSmp == 30) await Capture("dolphin_injump_midair");
            rt.Step(); a.SyncVisualFrame();
        }
        Check("Z_15 anim_dolphinjump cursor = mAnimTime*(23-1), X offset=70+altitude, waterline clip rules (samples)", jumpMis == 0 && jumpClipMis == 0 && jumpSmp > 50, $"samples={jumpSmp} cursorOrXmis={jumpMis} clipMis={jumpClipMis} guard={guard}");
        Check("Z_15 IN_JUMP ends -> WALKING_IN_POOL: alive clip OFF, +50 Y offset (Sprite local Y=-8+50=42), anim_swim",
            st.DolphinPhase == DolphinRiderPhase.WalkingInPool && st.Phase == ActorPhase.Walking && body.CurrentAnimation?.Name == "anim_swim" && body.ClipBottomLocal is null && Math.Abs(a.Sprite!.Position.Y - 42f) < 0.1f,
            $"phase={st.DolphinPhase} clip={body.CurrentAnimation?.Name} clipBottom={body.ClipBottomLocal?.ToString() ?? "null"} spriteY={F(a.Sprite!.Position.Y)} alt={F(st.Altitude)}");
        await Capture("dolphin_walking_in_pool_after_jump");

        // pool death (WALKING_IN_POOL is the ONLY dolphin phase that reaches anim_death)
        {
            _bridge!.ApplyDamageToActor(s.Handle, 9999, DamageKind.Normal); a.SyncVisualFrame(); await Frames(1);
            Check("Z_15 killed in WALKING_IN_POOL: anim_death (39f, rolled 24..30), DeathStarted", st.DeathStarted && st.DeathAnimation == "anim_death" && st.DeathAnimationTicks > 0 && st.DeathRateFps >= 23.99f && st.DeathRateFps <= 30.01f, $"started={st.DeathStarted} anim={st.DeathAnimation} rate={F(st.DeathRateFps)}");
            Check("Z_15 DYING: waterline clip local=121-(-alt+44)=77, imageOffsetY +50 (Sprite local Y 42), cursor=DeathAnimTime*38",
                body.ClipMaterialActive && body.ClipBottomLocal is { } dcl && Math.Abs(dcl - 77f) < 0.05f && Math.Abs(a.Sprite!.Position.Y - 42f) < 0.1f && Math.Abs(body.Cursor - st.DeathAnimTime * 38f) < 0.03f,
                $"clip={body.ClipBottomLocal} spriteY={F(a.Sprite!.Position.Y)} cursor={F(body.Cursor)} exp={F(st.DeathAnimTime * 38f)}");
            await Capture("dolphin_pool_death_waterline77");
            var gg = 0; while (st.CorpseFade < 0 && gg++ < 300) { rt.Step(); a.SyncVisualFrame(); }
            Check("Z_15 pool death: fades after clip hold with pool hold 10 (first CorpseFade<=9), clip still 77", st.CorpseFade >= 8 && st.CorpseFade <= 10 && gg <= 290 && body.ClipBottomLocal is { } dd && Math.Abs(dd - 77f) < 0.05f, $"ticks={gg} fade={st.CorpseFade} clip={body.ClipBottomLocal}");
            var g2 = 0; while (NodeFor(rt, s.Handle) is not null && g2++ < 80) rt.Step();
            Check("Z_15 pool death: removed about 10 ticks after hold", g2 <= 20, $"extraTicks={g2}");
        }
        // kill a Dolphin Rider in a non-WALKING_IN_POOL phase -> source DieNoLoot immediately (no anim_death)
        {
            await ClearZombies(rt);
            var s2 = SpawnZ(rt, "Z_15", 712f, 2); var a2 = s2.Actor!; a2.SyncVisualFrame();
            rt.Step(); a2.SyncVisualFrame();
            Check("second Z_15 now INTO_POOL", a2.State.DolphinPhase == DolphinRiderPhase.IntoPool);
            _bridge!.ApplyDamageToActor(s2.Handle, 9999, DamageKind.Normal); a2.SyncVisualFrame(); await Frames(1);
            Check("Z_15 killed in INTO_POOL: DieNoLoot immediate - DeathStarted false, ImmediateBodyRemoval, no anim_death, sprite hidden",
                !a2.State.DeathStarted && a2.State.ImmediateBodyRemoval && a2.State.RemoveRequested && !a2.Sprite!.Visible && a2.Sprite.Body?.CurrentAnimation?.Name != "anim_death",
                $"deathStarted={a2.State.DeathStarted} imm={a2.State.ImmediateBodyRemoval} visible={a2.Sprite!.Visible} clip={a2.Sprite.Body?.CurrentAnimation?.Name}");
        }
        await ClearZombies(rt);
    }
}