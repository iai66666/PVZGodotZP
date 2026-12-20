using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Dev;

public partial class R122PlantsAnimProbe
{
    private static string BlinkInfo(ReanimPlayer? p) => p == null ? "null" : p.CurrentAnimation?.Name + "@" + F(p.Cursor);

    private async Task LilypadAsync()
    {
        var (scene, rt) = await BootBattleAsync("r122_lilypad");
        Check("lily plant", Plant(rt, "LILY_PAD", 3, 2));
        await WaitPlantAsync(rt, 3, 2);
        var (lh, lily) = PlantAt(rt, 3, 2);
        var lnode = ActorNode(scene, lh); var ls = lnode?.Sprite;
        Check("lily actor idle anim_idle[0..0] no shadow (Plant::DrawShadow early-return)", lily != null && ls?.Body != null && ls.Body.CurrentAnimation?.Name == "anim_idle" && ls.Body.CurrentAnimation?.StartFrame == 0 && ls.Body.CurrentAnimation?.EndFrame == 0 && ShadowOf(ls) == null && lily.Definition.Shadow == null,
            "anim=" + ls?.Body?.CurrentAnimation + " shadow=" + (ls != null && ShadowOf(ls) != null) + " specNull=" + (lily?.Definition.Shadow == null) + " tracks=" + string.Join(",", ls?.Body?.GetVisibleTrackNames() ?? new List<string>()));
        await Shot("lilypad_idle");
        Check("lily top sunflower plant", Plant(rt, "SUNFLOWER", 3, 2));
        await WaitPlantAsync(rt, 3, 2, true);
        var (sh, sun) = PlantAt(rt, 3, 2, top: true);
        var snode = ActorNode(scene, sh); var ss = snode?.Sprite;
        await Frames(2);
        await Shot("lilypad_top_sunflower_idle");
        Check("lily + top plant occupy one cell (2 live plant snapshots)", lily != null && sun != null && Snap(rt).Count(s => s.IsPlant && s.IsAlive && s.Row == 2 && Math.Abs(s.X - 280f) < 0.5f) == 2,
            "lilyHandle=" + lh + " top=" + sh + " sun=" + (sun == null ? "null" : sun.Definition.LegacyId));
        if (ls != null && ss != null)
        {
            L("lily/top floating: lily=" + F(ls.FloatingOffsetY) + " top=" + F(ss.FloatingOffsetY) + " lilySpritePos=" + ls.Position + " topSpritePos=" + ss.Position + " lilyBase=" + (lily != null ? F(lily.Y) : "-") + " topBase=" + (sun != null ? F(sun.Y) : "-"));
            Check("lily and top plant share the identical pool floating sine offset", MathF.Abs(ls.FloatingOffsetY - ss.FloatingOffsetY) < 0.001f, "lily=" + F(ls.FloatingOffsetY) + " top=" + F(ss.FloatingOffsetY));
        }
        if (lily?.PlantBlink != null && lnode is PlantActor lilyActor)
        {
            lily.PlantBlink.Countdown = 1; rt.Step();
            Check("lily blink starts from shared PlantBlink state (anim_blink 1..3 @15fps)", lily.PlantBlink.Active && lily.PlantBlink.ActiveAnimation == "anim_blink", "active=" + lily.PlantBlink.Active + " anim=" + lily.PlantBlink.ActiveAnimation + " ticks=" + lily.PlantBlink.ActiveDurationTicks);
            await Frames(2);
            L("lily blink layer=" + BlinkInfo(lilyActor.BlinkLayer) + " host=" + (Fld<ReanimPlayer?>(lilyActor, "_blinkInlineHost")?.Name.ToString() ?? "none") + " bodyTracks=" + string.Join(",", ls?.Body?.GetVisibleTrackNames() ?? new List<string>()));
            await Shot("lilypad_blink_t00");
            rt.Step(); rt.Step();
            await Frames(2);
            await Shot("lilypad_blink_t02");
            L("lily blink t02 layer=" + BlinkInfo(lilyActor.BlinkLayer) + " stateElapsed=" + lily.PlantBlink.ActiveElapsedTicks + " stateFrame=" + F(lily.PlantBlink.ActiveLocalFrame));
            for (var k = 0; k < 20; k++) rt.Step();
            Check("lily blink completes and layer is removed", !lily.PlantBlink.Active && lilyActor.BlinkLayer == null, "active=" + lily.PlantBlink.Active);
            await Shot("lilypad_after_blink");
        }
        scene.QueueFree(); await Frames(3);
    }

    private async Task SquashAsync()
    {
        var (scene, rt) = await BootBattleAsync("r122_squash");
        Check("squash plant", Plant(rt, "SQUASH", 1, 4));
        await WaitPlantAsync(rt, 1, 4);
        var (h, sq) = PlantAt(rt, 1, 4);
        var node = ActorNode(scene, h); var sp = node?.Sprite;
        Check("squash idle anim_idle[5..23] with generic shadow", sq != null && sp?.Body != null && sp.Body.CurrentAnimation?.Name == "anim_idle" && sp.Body.CurrentAnimation?.StartFrame == 5 && ShadowOf(sp) != null,
            "anim=" + sp?.Body?.CurrentAnimation + " shadow=" + (sp != null && ShadowOf(sp) != null));
        await Shot("squash_idle");
        if (sq?.PlantBlink != null && node is PlantActor sqActor)
        {
            sq.PlantBlink.Countdown = 1; rt.Step();
            await Frames(2);
            Check("squash blink starts anim_blink (5f) on body anim_face host", sq.PlantBlink.Active && sq.PlantBlink.ActiveAnimation == "anim_blink" && sqActor.BlinkLayer != null && sqActor.BlinkLayer.CurrentAnimation?.Name == "anim_blink",
                "active=" + sq.PlantBlink.Active + " anim=" + sq.PlantBlink.ActiveAnimation + " frames=" + sq.PlantBlink.ActiveFrames + " layer=" + BlinkInfo(sqActor.BlinkLayer));
            await Shot("squash_blink_t00");
            for (var k = 0; k < 40; k++) rt.Step();
            Check("squash blink ends", !sq.PlantBlink.Active, "active=" + sq.PlantBlink.Active);
        }
        var (zh, zs) = SpawnAt(scene, rt, "Z_01", 200f, 4);
        if (zs != null) { zs.AiEnabled = false; zs.Speed = 0f; }
        var guard = 0; while (guard++ < 200 && sq != null && sq.State == 0) rt.Step();
        Check("squash Look state after a frozen Z_01 enters its 70px range", sq != null && sq.State == SquashComponent.StateLook, "state=" + sq?.State + " guard=" + guard + " anim=" + sp?.Body?.CurrentAnimation?.Name + " left=" + sq?.SquashLookLeft);
        string[] names = { "NotReady", "Look", "PreLaunch", "Rising", "Falling", "DoneFalling" };
        var shotState = new HashSet<int>();
        var last = -1;
        for (guard = 0; guard < 600 && sq != null && sq.IsAlive; guard++)
        {
            if (sq.State != last)
            {
                last = sq.State;
                var curAnim = sp?.Body?.CurrentAnimation?.Name;
                var cur = sp?.Body?.Cursor ?? -1;
                L("squash state=" + (last >= 0 && last < names.Length ? names[last] : last.ToString()) + " tick=" + rt.Tick + " anim=" + curAnim + "@" + F(cur) + " speed=" + F(sp?.Body?.Speed ?? 0) + " spritePos=" + sp?.Position + " stateY=" + F(sq.Y));
                if (last >= 1 && last <= 5 && shotState.Add(last)) await Shot("squash_state" + last + "_" + names[last]);
                if (last == 1) Check("squash Look clip is anim_lookleft/right at 24fps", curAnim == "anim_lookleft" || curAnim == "anim_lookright", "anim=" + curAnim + " cursor=" + F(cur));
                if (last == 2) Check("squash PreLaunch clip is anim_jumpup at 24fps", curAnim == "anim_jumpup", "anim=" + curAnim);
                if (last == 3) Check("squash Rising continues anim_jumpup (no restart)", curAnim == "anim_jumpup", "anim=" + curAnim + " cursor=" + F(cur));
                if (last == 4) Check("squash Falling clip is anim_jumpdown at 60fps", curAnim == "anim_jumpdown", "anim=" + curAnim);
                if (last == 5) Check("squash DoneFalling holds anim_jumpdown", curAnim == "anim_jumpdown", "anim=" + curAnim);
            }
            if (last == 1 && sp?.Body != null && MathF.Abs(sp.Body.Cursor - 12f) < 0.3f && shotState.Add(101)) await Shot("squash_look_mid");
            if (last == 2 && sp?.Body != null && MathF.Abs(sp.Body.Cursor - 7f) < 0.3f && shotState.Add(102)) await Shot("squash_jumpup_mid");
            if (last == 3 && sp?.Body != null && MathF.Abs(sp.Body.Cursor - 10f) < 0.3f && shotState.Add(103)) await Shot("squash_rising_mid");
            rt.Step();
        }
        L("squash end state=" + sq?.State + " alive=" + sq?.IsAlive + " guard=" + guard + " statesSeen=" + string.Join(",", shotState.Where(x => x < 100).OrderBy(x => x)));
        scene.QueueFree(); await Frames(3);
    }

    private async Task TangleKelpAsync()
    {
        var (scene, rt) = await BootBattleAsync("r122_tanglekelp");
        Check("kelp plant", Plant(rt, "TANGLE_KELP", 2, 2));
        await WaitPlantAsync(rt, 2, 2);
        var (h, kelp) = PlantAt(rt, 2, 2);
        var node = ActorNode(scene, h); var sp = node?.Sprite; var body = sp?.Body;
        var vis = body?.GetVisibleTrackNames() ?? new List<string>();
        Check("kelp idle anim_idle[5..26], waterline tracks visible, no shadow", kelp != null && body?.CurrentAnimation?.Name == "anim_idle" && vis.Contains("anim_waterline") && ShadowOf(sp!) == null,
            "anim=" + body?.CurrentAnimation + " waterline=" + vis.Contains("anim_waterline") + " shadow=" + (sp != null && ShadowOf(sp) != null) + " visibleTracks=[" + string.Join(",", vis) + "]");
        await Shot("tanglekelp_idle");
        if (kelp?.PlantBlink != null && node is PlantActor kelpActor)
        {
            kelp.PlantBlink.Countdown = 1; rt.Step();
            await Frames(2);
            L("kelp blink active=" + kelp.PlantBlink.Active + " anim=" + kelp.PlantBlink.ActiveAnimation + " layer=" + BlinkInfo(kelpActor.BlinkLayer) + " attachTrack=" + Fld<string>(kelpActor, "_blinkAttachTrack"));
            Check("kelp blink starts anim_blink on its anim_face host", kelp.PlantBlink.Active && kelp.PlantBlink.ActiveAnimation == "anim_blink" && kelpActor.BlinkLayer != null, "active=" + kelp.PlantBlink.Active + " anim=" + kelp.PlantBlink.ActiveAnimation);
            await Shot("tanglekelp_blink_t00");
            for (var k = 0; k < 30; k++) rt.Step();
            Check("kelp blink ends", !kelp.PlantBlink.Active, "active=" + kelp.PlantBlink.Active);
        }
        var (zh, zs) = SpawnAt(scene, rt, "Z_01", 240f, 2);
        var guard = 0; while (guard++ < 200 && kelp != null && kelp.State == 0) rt.Step();
        Check("kelp locks the in-pool target (StateGrabbing)", kelp != null && kelp.State == TangleKelpComponent.StateGrabbing && kelp.TargetHandle == zh, "state=" + kelp?.State + " target=" + kelp?.TargetHandle + " zh=" + zh + " guard=" + guard);
        var znode = ActorNode(scene, zh) as ZombieActor;
        await Frames(2);
        var gp = znode?.TangleKelpGrabPlayer;
        L("kelp grab player=" + (gp == null ? "null" : gp.CurrentAnimation?.Name + "@" + F(gp.Cursor) + " pos=" + gp.Position + " visible=" + gp.Visible + " z=" + gp.ZIndex + " parent=" + gp.GetParent()?.Name));
        Check("kelp grab overlay anim_grab (5f @24 hold) at zombie + (-13,15)", gp != null && gp.Visible && gp.CurrentAnimation?.Name == "anim_grab", "anim=" + gp?.CurrentAnimation?.Name + " pos=" + gp?.Position + " zombiePos=" + (znode?.Position));
        await Frames(2);
        await Shot("tanglekelp_grab_t00");
        for (var k = 0; k < 8; k++) rt.Step();
        await Frames(2);
        L("kelp grab t08 layer=" + (gp == null ? "null" : gp.CurrentAnimation?.Name + "@" + F(gp.Cursor)) + " kelpTimer=" + kelp?.StateTimer + " zombieAlt=" + F(zs?.Altitude ?? 0));
        await Shot("tanglekelp_grab_t08");
        for (var k = 0; k < 50; k++) { if (kelp == null || !kelp.IsAlive) break; rt.Step(); }
        await Frames(2);
        await Shot("tanglekelp_dragunder");
        L("kelp after drag: timer=" + kelp?.StateTimer + " zombieAlt=" + F(zs?.Altitude ?? 0) + " dragged=" + zs?.TangleKelpDraggedUnder + " grab=" + (gp == null ? "null" : gp.CurrentAnimation?.Name + "@" + F(gp.Cursor)));
        scene.QueueFree(); await Frames(3);
    }

    private async Task JalapenoAsync()
    {
        var (scene, rt) = await BootBattleAsync("r122_jalapeno");
        Check("jalapeno plant", Plant(rt, "JALAPENO", 2, 4));
        await WaitPlantAsync(rt, 2, 4);
        var (h, jal) = PlantAt(rt, 2, 4);
        var node = ActorNode(scene, h); var sp = node?.Sprite; var body = sp?.Body;
        Check("jalapeno in-play fuse body = anim_explode[12..24] PLAY_ONCE_AND_HOLD at rolled 10..15fps", jal != null && body?.CurrentAnimation?.Name == "anim_explode" && body.CurrentAnimation?.StartFrame == 12 && body.CurrentAnimation?.EndFrame == 24 && sp!.Body.AutoAdvance,
            "anim=" + body?.CurrentAnimation?.Name + " span=" + body?.CurrentAnimation?.StartFrame + ".." + body?.CurrentAnimation?.EndFrame + " speed=" + F(body?.Speed ?? 0) + " fps=" + F(body?.Definition?.Fps ?? 0) + " fuseRate=" + F(jal?.FuseAnimationRateFps ?? -1));
        Check("jalapeno shadow generic (-3,51,1)", ShadowOf(sp!) != null && jal?.Definition.Shadow is { OffsetX: -3f, OffsetY: 51f, ScaleX: 1f, ScaleY: 1f }, "shadowSpec=" + (jal?.Definition.Shadow == null ? "null" : jal.Definition.Shadow.OffsetX + "," + jal.Definition.Shadow.OffsetY + "/" + jal.Definition.Shadow.ScaleX));
        await Frames(2);
        await Shot("jalapeno_fuse_t00");
        var detonatedAt = -1; var fwooshShot = false;
        for (var t = 1; t <= 130; t++)
        {
            rt.Step();
            // Engine.TimeScale=0 zeroes render delta, so the wall-clock AutoAdvance of this
            // free-running ReanimPlayer does not advance in this probe. Real gameplay at 60/144
            // FPS advances it by delta*fps*speed each frame; emulate the same source time here:
            if (body != null && GodotObject.IsInstanceValid(body) && body.IsPlaying) body.Advance(0.01f);
            if (t == 15 || t == 30 || t == 55 || t == 80)
            {
                L("jalapeno fuse t=" + t + " body=" + body?.CurrentAnimation?.Name + "@" + F(body?.Cursor ?? -1) + " finished=" + (body?.IsFinished ?? false) + " alive=" + (jal?.IsAlive ?? false) + " timer=" + (jal?.StateTimer ?? -1));
                await Frames(1); await Shot("jalapeno_fuse_t" + t.ToString("00"));
            }
            if (detonatedAt < 0 && rt.FwooshStates.Count > 0)
            {
                detonatedAt = t;
                L("jalapeno detonated at t=" + t + " fwooshStates=" + rt.FwooshStates.Count + " flames=" + rt.FwooshStates[0].Flames.Length + " z=" + rt.FwooshStates[0].ZIndex + " anim=" + rt.FwooshStates[0].Animation + " done=" + rt.FwooshStates[0].DoneAnimation);
                await Frames(2); await Shot("jalapeno_fwoosh_start"); fwooshShot = true;
            }
            else if (detonatedAt > 0 && t == detonatedAt + 20) await Shot("jalapeno_fwoosh_t20");
            else if (detonatedAt > 0 && t == detonatedAt + 60) await Shot("jalapeno_fwoosh_t60");
        }
        Check("jalapeno fuse detonates at 100 ticks and spawns 12-flame fwoosh", detonatedAt == 100 && rt.FwooshStates.Count > 0 && rt.FwooshStates[0].Flames.Length == 12, "detonatedAt=" + detonatedAt + " fwoosh=" + rt.FwooshStates.Count);
        if (rt.FwooshStates.Count > 0)
        {
            var fl = rt.FwooshStates[0].Flames;
            L("jalapeno fwoosh flames: x=[" + string.Join(",", fl.Select(f => F(f.X))) + "] y=" + string.Join(",", fl.Select(f => F(f.Y)).Distinct()) + " sx=[" + string.Join(",", fl.Select(f => F(f.ScaleX))) + "] sy=[" + string.Join(",", fl.Select(f => F(f.ScaleY))) + "]");
            Check("jalapeno fwoosh flame scale is OverrideScale(scale*flip, 1): every ScaleY == 1", fl.All(f => MathF.Abs(f.ScaleY - 1f) < 0.0001f) && fl.All(f => MathF.Abs(f.ScaleX) >= 0.8999f && MathF.Abs(f.ScaleX) <= 1.1001f),
                "scaleY=" + string.Join(",", fl.Select(f => F(f.ScaleY))) + " scaleX0=" + F(fl[0].ScaleX));
        }
        var spValid = sp != null && GodotObject.IsInstanceValid(sp);
        L("jalapeno alive after detonation=" + (jal?.IsAlive ?? false) + " spriteValid=" + spValid);
        Check("jalapeno actor removed after detonation (Plant::Die no death clip)", jal == null || !jal.IsAlive || jal.RemoveRequested, "alive=" + (jal?.IsAlive ?? false));
        scene.QueueFree(); await Frames(3);
    }

    private async Task SpikeweedAsync()
    {
        var (scene, rt) = await BootBattleAsync("r122_spikeweed");
        Check("spikeweed plant", Plant(rt, "SPIKEWEED", 4, 5));
        await WaitPlantAsync(rt, 4, 5);
        var (h, spike) = PlantAt(rt, 4, 5);
        var node = ActorNode(scene, h); var sp = node?.Sprite; var body = sp?.Body;
        var rate = (body?.Definition?.Fps ?? 0) * (body?.Speed ?? 0);
        Check("spikeweed idle anim_idle[4..24], initial rate 10..15, no shadow (source early return)", spike != null && body?.CurrentAnimation?.Name == "anim_idle" && rate >= 9.99f && rate <= 15.01f && ShadowOf(sp!) == null && spike.Definition.Shadow == null,
            "anim=" + body?.CurrentAnimation + " rate=" + F(rate) + " shadowSpec=" + (spike?.Definition.Shadow == null) + " shadowNode=" + (sp != null && ShadowOf(sp) != null) + " offset=" + F(spike?.Definition.PlantDrawHeightOffsetY ?? -1f));
        await Shot("spikeweed_idle");
        if (spike?.PlantBlink != null && node is PlantActor spikeActor)
        {
            spike.PlantBlink.Countdown = 1; rt.Step();
            await Frames(2);
            L("spikeweed blink active=" + spike.PlantBlink.Active + " anim=" + spike.PlantBlink.ActiveAnimation + " layer=" + BlinkInfo(spikeActor.BlinkLayer) + " attachTrack=" + Fld<string>(spikeActor, "_blinkAttachTrack"));
            Check("spikeweed blink starts anim_blink on default anim_face host", spike.PlantBlink.Active && spike.PlantBlink.ActiveAnimation == "anim_blink" && spikeActor.BlinkLayer != null && spikeActor.BlinkLayer.CurrentAnimation?.Name == "anim_blink",
                "active=" + spike.PlantBlink.Active + " anim=" + spike.PlantBlink.ActiveAnimation + " attachTrack=" + Fld<string>(spikeActor, "_blinkAttachTrack"));
            await Shot("spikeweed_blink_t00");
            for (var k = 0; k < 30; k++) rt.Step();
            Check("spikeweed blink ends", !spike.PlantBlink.Active, "active=" + spike.PlantBlink.Active);
        }
        var (zh, zs) = SpawnAt(scene, rt, "Z_01", 430f, 5);
        var guard = 0; while (guard++ < 700 && spike != null && spike.State == 0) rt.Step();
        Check("spikeweed enters ATTACKING when a zombie overlaps its reach", spike != null && spike.State == SpikeweedComponent.StateAttacking, "state=" + spike?.State + " guard=" + guard + " anim=" + body?.CurrentAnimation?.Name);
        var transitionedToIdle = false; var idleRate = -1f;
        await Frames(2);
        var attackRate = (body?.Definition?.Fps ?? 0) * (body?.Speed ?? 0);
        L("spikeweed attack started: state=" + spike!.State + " anim=" + body?.CurrentAnimation?.Name + "@" + F(body?.Cursor ?? -1) + " attackRate=" + F(attackRate) + " timer=" + spike.StateTimer);
        await Shot("spikeweed_attack_t00");
        var attackCursor10 = -1f;
        for (var t = 1; t <= 130 && spike != null; t++)
        {
            rt.Step();
            if (t == 10) { attackCursor10 = body?.Cursor ?? -1f; await Shot("spikeweed_attack_t10"); }
            if (t == 24) await Shot("spikeweed_attack_t24");
            if (t == 55) await Shot("spikeweed_attack_t55");
            if (t == 60) await Shot("spikeweed_attack_t60");
            if (!transitionedToIdle && body?.CurrentAnimation?.Name == "anim_idle" && t > 2)
            {
                transitionedToIdle = true; idleRate = (body.Definition?.Fps ?? 0) * body.Speed;
                L("spikeweed attack->idle at t=" + t + " idleRate=" + F(idleRate) + " attackRate=" + F(attackRate) + " anim=" + body.CurrentAnimation?.Name + "@" + F(body.Cursor));
                await Frames(1); await Shot("spikeweed_idle_after_attack");
            }
            if (transitionedToIdle && t > 70) break;
        }
        // r122: source PLAY_ONCE_AND_HOLD maps mAnimTime over (count-1) intervals: 10 frames -> 9,
        // so tick 10 at 18fps is 10*18/100*9/10 = 1.62 (old elapsed*rate/100=1.8 was premature).
        Check("spikeweed attack clip anim_attack seeked at 18fps (source cursor 1.62 at tick 10 over 10-frame clip), returns to anim_idle at rolled 12..15fps at tick 56", attackCursor10 >= 1.61f && attackCursor10 <= 1.63f && transitionedToIdle && idleRate >= 11.99f && idleRate <= 15.01f,
            "cursorAtTick10=" + F(attackCursor10) + " (expected 1.62 = 10*18/100*(10-1)/10) returned=" + transitionedToIdle + " idleRate=" + F(idleRate));
        scene.QueueFree(); await Frames(3);
    }

    private async Task TorchwoodAsync()
    {
        var (scene, rt) = await BootBattleAsync("r122_torchwood");
        Check("torchwood plant", Plant(rt, "TORCHWOOD", 2, 4));
        await WaitPlantAsync(rt, 2, 4);
        var (h, tw) = PlantAt(rt, 2, 4);
        var node = ActorNode(scene, h); var sp = node?.Sprite; var body = sp?.Body;
        var vis = body?.GetVisibleTrackNames() ?? new List<string>();
        Check("torchwood idle anim_idle[4..24] with its fire/layer tracks and generic shadow", tw != null && body?.CurrentAnimation?.Name == "anim_idle" && vis.Contains("Torchwood_fire1") && ShadowOf(sp!) != null,
            "anim=" + body?.CurrentAnimation + " fire=" + vis.Contains("Torchwood_fire1") + " shadow=" + (sp != null && ShadowOf(sp) != null) + " tracks=[" + string.Join(",", vis) + "]");
        await Shot("torchwood_idle");
        if (tw?.PlantBlink != null && node is PlantActor twActor)
        {
            tw.PlantBlink.Countdown = 1; rt.Step();
            await Frames(2);
            L("torchwood blink active=" + tw.PlantBlink.Active + " anim=" + tw.PlantBlink.ActiveAnimation + " layer=" + BlinkInfo(twActor.BlinkLayer) + " host=" + (Fld<ReanimPlayer?>(twActor, "_blinkInlineHost")?.Name.ToString() ?? "none") + " attachTrack=" + Fld<string>(twActor, "_blinkAttachTrack"));
            await Shot("torchwood_blink_t00");
            for (var k = 0; k < 3; k++) rt.Step();
            await Frames(2); await Shot("torchwood_blink_t03");
            L("torchwood blink t03 layer=" + BlinkInfo(twActor.BlinkLayer) + " elapsed=" + tw.PlantBlink.ActiveElapsedTicks + " bodyTracks=[" + string.Join(",", body?.GetVisibleTrackNames() ?? new List<string>()) + "]");
            for (var k = 0; k < 30; k++) rt.Step();
        }
        // PEA -> FIRE_PEA through the real Torchwood component
        var y = BoardGeometry.GridToPixelY(0, 4, rt.Plan.Terrain);
        rt.SpawnProjectile(new ActorProjectileRequest(0, "PEA", 220f, y, 4, 3.33f, 20));
        var spawned = rt.Projectiles[^1];
        rt.Step();
        var fire = rt.Projectiles.FirstOrDefault(p => p.Id == spawned.Id);
        Check("torchwood converts PEA to FIRE_PEA on the next plant tick", fire != null && fire.ProjectileId == "FIRE_PEA", "projectile=" + (fire == null ? "null" : fire.ProjectileId + " dmg=" + fire.Damage + " x=" + F(fire.X)));
        await Frames(2); await Shot("torchwood_fire_pea");
        L("torchwood fire projectile x=" + F(fire?.X ?? -1) + " y=" + F(fire?.Y ?? -1) + " age=" + (fire?.AgeTicks ?? -1));
        scene.QueueFree(); await Frames(3);
    }

    private async Task TallnutAsync()
    {
        var (scene, rt) = await BootBattleAsync("r122_tallnut");
        Check("tallnut plant", Plant(rt, "TALL_NUT", 4, 1));
        await WaitPlantAsync(rt, 4, 1);
        var (h, tn) = PlantAt(rt, 4, 1);
        var node = ActorNode(scene, h); var sp = node?.Sprite; var body = sp?.Body;
        Check("tallnut idle anim_idle[20..36] and shadow (-3,54) scale 1.3", tn != null && body?.CurrentAnimation?.Name == "anim_idle" && body.CurrentAnimation?.StartFrame == 20 && body.CurrentAnimation?.EndFrame == 36 && ShadowOf(sp!) != null &&
            tn.Definition.Shadow is { OffsetX: -3f, OffsetY: 54f, ScaleX: 1.3f, ScaleY: 1.3f },
            "anim=" + body?.CurrentAnimation + " shadow=" + (tn?.Definition.Shadow == null ? "null" : tn.Definition.Shadow.OffsetX + "," + tn.Definition.Shadow.OffsetY + "/" + tn.Definition.Shadow.ScaleX));
        await Shot("tallnut_idle");
        if (tn?.PlantBlink != null && node is PlantActor tnActor)
        {
            tn.PlantBlink.Countdown = 1; rt.Step();
            Check("tallnut blink uses weighted anim_blink_twice/thrice clip", tn.PlantBlink.Active && (tn.PlantBlink.ActiveAnimation == "anim_blink_twice" || tn.PlantBlink.ActiveAnimation == "anim_blink_thrice"),
                "active=" + tn.PlantBlink.Active + " anim=" + tn.PlantBlink.ActiveAnimation + " frames=" + tn.PlantBlink.ActiveFrames);
            await Frames(2);
            L("tallnut blink layer=" + BlinkInfo(tnActor.BlinkLayer) + " host=" + (Fld<ReanimPlayer?>(tnActor, "_blinkInlineHost")?.Name.ToString() ?? "none") + " attachTrack=" + Fld<string>(tnActor, "_blinkAttachTrack"));
            await Shot("tallnut_blink_t00");
            for (var k = 0; k < 4; k++) rt.Step();
            await Frames(2); await Shot("tallnut_blink_t04");
            for (var k = 0; k < 130; k++) rt.Step();
        }
        // health stages -> image override on anim_idle (AnimateNuts)
        var combat = (IActorCombatBridge)rt.Bridge;
        combat.ApplyDamageToActor((int)h, 2668, DamageKind.Normal); ((PlantActor)node!).ApplyVisualState(); await Frames(1);
        L("tallnut hp5332 override=" + (body!.TrackImageOverrides.TryGetValue("anim_idle", out var o1) ? o1 : "none") + " anim=" + body.CurrentAnimation?.Name);
        await Shot("tallnut_cracked1");
        combat.ApplyDamageToActor((int)h, 2667, DamageKind.Normal); ((PlantActor)node!).ApplyVisualState(); await Frames(1);
        L("tallnut hp2665 override=" + (body.TrackImageOverrides.TryGetValue("anim_idle", out var o2) ? o2 : "none"));
        await Shot("tallnut_cracked2");
        Check("tallnut cracked1/2 overrides switch with health thresholds", o1 == "IMAGE_REANIM_TALLNUT_CRACKED1" && o2 == "IMAGE_REANIM_TALLNUT_CRACKED2", "o1=" + o1 + " o2=" + o2 + " hp=" + tn.Health);
        scene.QueueFree(); await Frames(3);
    }

    private async Task RunOthersAsync()
    {
        await LilypadAsync();
        await SquashAsync();
        await TangleKelpAsync();
        await JalapenoAsync();
        await SpikeweedAsync();
        await TorchwoodAsync();
        await TallnutAsync();
    }
}
