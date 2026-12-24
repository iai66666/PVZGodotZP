using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Combat;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Dev;

public partial class R122ZombieAnimAuditProbe
{
    private static Sprite2D? Sled(ZombieActor a, string name) => a.GetNodeOrNull<Sprite2D>(name);

    private async Task RunZamboniChecks()
    {
        var rt = _rt!;
        await ClearZombies(rt);
        var s = SpawnZ(rt, "Z_13", 560f, 0); var a = s.Actor!; var st = a.State; a.SyncVisualFrame();
        var body = a.Sprite!.Body!;
        var guard = 0;
        Check("Z_13 spawn: anim_drive plays on Zombie_zamboni (30fps timeline; runtime 12fps), no ground shadow", body.CurrentAnimation?.Name == "anim_drive" && st.Definition.Shadow is null && !st.ShowsGroundShadow, $"clip={body.CurrentAnimation?.Name}");
        _bridge!.ApplyDamageToActor(s.Handle, 500, DamageKind.Normal); a.SyncVisualFrame(); await Frames(1);
        Check("Z_13 hp 850 (<2/3*1350): damage stage 1 overrides Zombie_zamboni_1/2 -> *_DAMAGE1", st.ZamboniDamageStage == 1 && body.TrackImageOverrides.TryGetValue("Zombie_zamboni_1", out var o1) && o1 == "IMAGE_REANIM_ZOMBIE_ZAMBONI_1_DAMAGE1" && body.TrackImageOverrides.TryGetValue("Zombie_zamboni_2", out var o2) && o2 == "IMAGE_REANIM_ZOMBIE_ZAMBONI_2_DAMAGE1", $"stage={st.ZamboniDamageStage} o1={body.TrackImageOverrides.GetValueOrDefault("Zombie_zamboni_1")} o2={body.TrackImageOverrides.GetValueOrDefault("Zombie_zamboni_2")}");
        await Capture("zamboni_damage_stage1");
        _bridge!.ApplyDamageToActor(s.Handle, 450, DamageKind.Normal); a.SyncVisualFrame(); await Frames(1);
        Check("Z_13 hp 400 (<1/3*1350): damage stage 2 -> *_DAMAGE2", st.ZamboniDamageStage == 2 && st.Health == 400 && body.TrackImageOverrides.GetValueOrDefault("Zombie_zamboni_1") == "IMAGE_REANIM_ZOMBIE_ZAMBONI_1_DAMAGE2" && body.TrackImageOverrides.GetValueOrDefault("Zombie_zamboni_2") == "IMAGE_REANIM_ZOMBIE_ZAMBONI_2_DAMAGE2");
        var smokeNodes = _scene!.FindChildren("ParticleEffect_zamboni_smoke_damage2*", "", true, false);
        Check("Z_13 damage index 2: AddAttachedParticle(27,72,ZAMBONI_SMOKE) spawns one attached smoke burst", st.ZamboniDamageStage == 2 && smokeNodes.Count == 1, $"stage={st.ZamboniDamageStage} smokeNodes={smokeNodes.Count}");
        await Frames(2); await Capture("zamboni_damage2_smoke_burst");
        rt.Step(); a.SyncVisualFrame();
        Check("Z_13 hp 400 (>=200): no low-health shake (ZamboniShake = 0,0)", st.ZamboniShakeX == 0f && st.ZamboniShakeY == 0f);
        await Capture("zamboni_damage_stage2");
        _bridge!.ApplyDamageToActor(s.Handle, 250, DamageKind.Normal); a.SyncVisualFrame();
        Check("Z_13 hp 150 (<200): low-health threshold reached", st.Health == 150 && st.IsAlive);
        var nonzero = 0; var outOfRange = 0; var spriteMis = 0; var vals = new List<string>();
        for (var i = 0; i < 16; i++)
        {
            rt.Step(); a.SyncVisualFrame();
            if (st.ZamboniShakeX != 0f || st.ZamboniShakeY != 0f) nonzero++;
            if (Math.Abs(st.ZamboniShakeX) > 1.0001f || Math.Abs(st.ZamboniShakeY) > 1.0001f) outOfRange++;
            if (Math.Abs(a.Sprite!.Position.X - (83f + st.ZamboniShakeX)) > 0.02f || Math.Abs(a.Sprite.Position.Y - (-31f + st.ZamboniShakeY)) > 0.02f) spriteMis++;
            if (i < 4) vals.Add($"({F(st.ZamboniShakeX)},{F(st.ZamboniShakeY)})");
        }
        Check("Z_13 low-health (<200) UpdateReanim shake: ±1 body offset drawn as Sprite extra draw offset every tick", nonzero > 8 && outOfRange == 0 && spriteMis == 0, $"nonzero={nonzero}/16 vals={string.Join(" ", vals)} spriteMis={spriteMis}");
        await Frames(2); await Capture("zamboni_low_health_shake");

        // ---- DAMAGE_SPIKE death: anim_wheelie1/2, 280 tick countdown with animTime .7..1 ease-out shake
        _bridge!.ApplyDamageToActor(s.Handle, 10, DamageKind.Normal, DamageFlags.Spike);
        rt.Step(); a.SyncVisualFrame();
        var kind = st.ZamboniWheelieKind; var expAnim = kind == 2 ? "anim_wheelie2" : "anim_wheelie1";
        var expRate = kind == 2 ? 10f : 12f; var expFrames = kind == 2 ? 33f : 16f;
        Check("Z_13 spike death: PHASE_ZOMBIE_DYING, ZamboniSpikeDeathActive, body " + expAnim, st.ZamboniSpikeDeathActive && st.Phase == ActorPhase.Dying && body.CurrentAnimation?.Name == expAnim, $"kind={kind} clip={body.CurrentAnimation?.Name} active={st.ZamboniSpikeDeathActive}");
        var wMis = 0; var sawShake = false; var maxShakeSeen = 0f; guard = 0; var capturedWheelie = false;
        for (var i = 0; i < 300 && NodeFor(rt, s.Handle) is not null && st.ZamboniSpikeDeathActive; i++)
        {
            rt.Step(); a.SyncVisualFrame();
            if (!st.ZamboniSpikeDeathActive) break;
            var at = Math.Min(1f, st.ZamboniSpikeDeathElapsed * expRate * 0.01f / expFrames);
            var expCur = at * (expFrames - 1f);
            if (body.CurrentAnimation?.Name != expAnim || Math.Abs(body.Cursor - expCur) > 0.04f) wMis++;
            if (Math.Abs(st.ZamboniShakeX) > 0.0001f || Math.Abs(st.ZamboniShakeY) > 0.0001f) sawShake = true;
            if (at >= 0.7f && (Math.Abs(st.ZamboniShakeX) > maxShakeSeen)) maxShakeSeen = Math.Abs(st.ZamboniShakeX);
            if (at >= 0.8f && !capturedWheelie) { capturedWheelie = true; await Capture("zamboni_wheelie_death"); }
        }
        Check("Z_13 wheelie clip cursor = mAnimTime*(frames-1) with 100Hz mAnimTime=tick*rate*.01/frames", wMis == 0, $"mismatch={wMis} guard? elapsed={st.ZamboniSpikeDeathElapsed}");
        Check("Z_13 wheelie death shake: still active in animTime>=.7 window and bounded by 1", sawShake && maxShakeSeen <= 1.0001f, $"sawShake={sawShake} max={F(maxShakeSeen)} elapsed={st.ZamboniSpikeDeathElapsed}");
        var killed = 0; while (NodeFor(rt, s.Handle) is not null && killed++ < 400) rt.Step();
        Check("Z_13 spike death removes actor after its 280-tick countdown", killed <= 300 && NodeFor(rt, s.Handle) is null, $"steps={killed}");
        await ClearZombies(rt);

        // ---- Burn: original Zombie_charred_zamboni anim_crumble (32 frames of 54-frame timeline) via AshCorpseNode
        {
            var s2 = SpawnZ(rt, "Z_13", 600f, 0); var a2 = s2.Actor!; var st2 = a2.State; a2.SyncVisualFrame();
            var okBurn = ActorSimulation.ApplyBurn(st2, (IActorHost)_bridge!, DamageKind.Explosion);
            a2.SyncVisualFrame(); await Frames(2);
            var corpse = a2.AshCorpse;
            Check("Z_13 burn -> charred: AshDeathStarted, zombie sprite hidden, AshCorpse Zombie_charred_zamboni anim_crumble", okBurn && st2.AshDeathStarted && corpse is not null && corpse.ReanimName == "Zombie_charred_zamboni" && corpse.AnimationName == "anim_crumble" && corpse.AnimationFrameCount == 32 && a2.Sprite is { Visible: false }, $"corpse={(corpse is null ? "null" : corpse.ReanimName + "/" + corpse.AnimationName)} animFrames={corpse?.AnimationFrameCount} total={corpse?.TotalTicks}");
            if (corpse is not null)
            {
                var ex = st2.X + 15f + 68f; var ey = st2.Y - 8f - 18f;
                Check("Z_13 charred corpse position = State + visualRoot(15,-8) + burn offset(68,-18) = mPos+(83,-26); same render-order slot (RowBandZ.ZombieBody(row))",
                    Math.Abs(corpse.Position.X - ex) < 0.05f && Math.Abs(corpse.Position.Y - ey) < 0.05f && corpse.ZIndex == RowBandZ.ZombieBody(st2.Row), $"pos={V(corpse.Position)} exp=({F(ex)},{F(ey)}) z={corpse.ZIndex}");
                var expTotal = (int)MathF.Ceiling(32f * 100f / (15f * corpse.RateFactor));
                Check("Z_13 charred timeline uses the anim_crumble 32 frames (not the 54-frame file timeline): TotalTicks matches 32/(15*rateFactor)",
                    Math.Abs(corpse.TotalTicks - expTotal) <= 2 && corpse.TotalTicks < 280, $"total={corpse.TotalTicks} exp≈{expTotal} factor={F(corpse.RateFactor)} step={corpse.StepPerTick}");
                await Capture("zamboni_charred_corpus_start");
                var cMis = 0; var csmp = 0; var g = 0;
                while (GodotObject.IsInstanceValid(corpse) && !corpse.IsQueuedForDeletion() && !corpse.Finished && g++ < 330)
                {
                    rt.Step(); corpse.SyncToHostTick(rt.Tick);
                    if (!corpse.Finished && (g == 20 || g == 60 || g == 120 || g == 180))
                    {
                        csmp++;
                        var at = corpse.AnimTime; var expFrame = 22 + (int)MathF.Floor(Math.Min(1f, at) * 31f);
                        if (corpse.Player is null || corpse.Player.CurrentGlobalFrame != expFrame || Math.Abs(corpse.Player.Cursor - at * 31f) > 0.06f) cMis++;
                    }
                    if (g == 60) await Capture("zamboni_charred_corpus_mid");
                }
                Check("Z_13 charred corpse frame cursor = anim_crumble(22..53) start + floor(animTime*31) at 20/60/120/180 ticks", cMis == 0 && csmp >= 3, $"samples={csmp} mismatches={cMis} ticks={g} finished={corpse.Finished} total={corpse.TotalTicks}");
                Check("Z_13 charred corpse ends by its own anim_crumble duration (<= ~280 ticks, not the old 54-frame 360-tick timeline)", g <= 300 && g >= 170, $"ticks={g} total={corpse.TotalTicks}");
            }
        }
        await ClearZombies(rt);
    }

    private async Task RunBobsledChecks()
    {
        var rt = _rt!;
        await ClearZombies(rt);
        // Keep the source ice trail alive under the team (otherwise past-ice-end TakeDamage(6) breaks the helm after ~50 ticks).
        var iceMin = Fld<float[]>(rt, "_iceMinX");
        iceMin[1] = -200f;
        rt.SetIceTimer(1, 100000);
        var s = SpawnZ(rt, "Z_14", 640f, 1); var leadHandle = s.Handle;
        rt.Step(); await Frames(1);
        var team = TeamActors(rt).OrderBy(t => t.State.BobsledSlot).ToList();
        Check("Z_14 team: 4 members after first tick, slots 0..3, common state Sliding", team.Count == 4 && team.Select(t => t.State.BobsledSlot).SequenceEqual(new[] { 0, 1, 2, 3 }) && team.All(t => t.State.BobsledState == (int)BobsledPhase.Sliding));
        if (team.Count != 4) return;
        foreach (var m in team) m.SyncVisualFrame();
        var lead = team[0]; var slot2 = team[2]; var slot3 = team[3];
        Check("Z_14 sliding: clip anim_push on all four bodies", team.All(t => t.Sprite!.Body!.CurrentAnimation?.Name == "anim_push"), string.Join(",", team.Select(t => t.Sprite!.Body!.CurrentAnimation?.Name)));
        {
            var f = Sled(slot2, "BobsledSled"); var ins = Sled(slot2, "BobsledSledInside");
            Check("Z_14 sliding sled layer: slot2 owns visible Inside + Front children before its Sprite (inside < front < body)",
                f is { Visible: true } && ins is { Visible: true } && slot2.Sprite is not null && ins.GetIndex() < f.GetIndex() && f.GetIndex() < slot2.Sprite.GetIndex(),
                $"front={(f is null ? "null" : f.Visible + "/idx" + f.GetIndex())} inside={(ins is null ? "null" : ins.Visible + "/idx" + ins.GetIndex())} spriteIdx={slot2.Sprite?.GetIndex()} children=[{string.Join(",", slot2.GetChildren().Select(c => c.Name))}]");
            Check("Z_14 sliding sled textures: front = original Zombie_bobsled1.png (helm 300 -> damage index 0), back = Zombie_bobsled_inside.png",
                f is not null && ins is not null && ReferenceEquals(f.Texture, LimbParticleTextures.Load("Zombie_bobsled1.png", _lib)) && ReferenceEquals(ins.Texture, LimbParticleTextures.Load("Zombie_bobsled_inside.png", _lib)) && f.ZIndex == 0 && ins.ZIndex == 0);
            Check("Z_14 sliding sled position relative to slot2 = leader.X - member.X -76 = -176, y=15",
                f is not null && ins is not null && Math.Abs(f.Position.X - (lead.State.X - slot2.State.X - 76f)) < 0.05f && Math.Abs(f.Position.Y - 15f) < 0.05f && ins.Position == f.Position,
                $"frontPos={V(f?.Position ?? Vector2.Zero)} leadX={F(lead.State.X)} slot2X={F(slot2.State.X)}");
            var others = team.Where(t => t.State.BobsledSlot != 2).All(t => (Sled(t, "BobsledSled")?.Visible ?? false) == false && (Sled(t, "BobsledSledInside")?.Visible ?? false) == false);
            Check("Z_14 sliding: leader/slot1/slot3 show no sled child (single shared sled drawn at slot2 pass only)", others);
            await Capture("bobsled_sliding_layers");
            // r122 DrawBobsledReanim 5521-5538 + DrawReanim 5725: a hit on the sled flashes the
            // sled's ADD copy gray, and suppresses the body additive while the sled exists.
            _bridge!.ApplyDamageToActor(leadHandle, 10, DamageKind.Normal);
            foreach (var m in team) m.SyncVisualFrame(); await Frames(1);
            var add = Sled(slot2, "BobsledSled")?.GetNodeOrNull<Sprite2D>("AdditiveFlash");
            var leadBody = lead.Sprite!.Body!;
            Check("Z_14 hit flash while sled exists: leader body extra-additive suppressed (Black), sled AdditiveFlash child visible with ADD material and gray modulate",
                lead.State.JustGotShotCounter > 0 && leadBody.ExtraAdditiveColor == Colors.Black && add is { Visible: true } && add.Material is CanvasItemMaterial { BlendMode: CanvasItemMaterial.BlendModeEnum.Add } && add.Modulate.R > 0.05f,
                $"shot={lead.State.JustGotShotCounter} bodyAdd={leadBody.ExtraAdditiveColor} addVisible={add?.Visible} addMod={add?.Modulate.ToString() ?? "null"} material={add?.Material?.GetType().Name}");
            await Capture("bobsled_sliding_hitflash");
        }
        // -------- Boarding (anim_jump one-shot 20fps, cursor mAnimTime*(24-1), shadow off)
        // Followers spawn one tick after the leader (EnsureTeam), so wait until every member has reached Boarding.
        var g = 0; while (team.Any(t => t.State.BobsledState == (int)BobsledPhase.Sliding) && g++ < 700) rt.Step();
        foreach (var m in team) m.SyncVisualFrame();
        Check("Z_14 enter BOARDING: all 4 states 2 after the 500-tick slide (leader AnimTicks 0..1 because followers start one tick later)", team.All(t => t.State.BobsledState == (int)BobsledPhase.Boarding) && lead.State.BobsledAnimTicks <= 1, $"steps={g} ticks={lead.State.BobsledAnimTicks} states={string.Join(",", team.Select(t => t.State.BobsledState))}");
        {
            var t = lead.State.BobsledAnimTicks; var exp = (t + 1) * 20f * 0.01f / 24f * 23f;
            var b = lead.Sprite!.Body!;
            Check("Z_14 Boarding switch tick: anim_jump @20fps, cursor=(AnimTicks+1)*20*.01/24*(24-1) matches first source Update", b.CurrentAnimation?.Name == "anim_jump" && Math.Abs(b.Cursor - exp) < 0.03f, $"clip={b.CurrentAnimation?.Name} cursor={F(b.Cursor)} exp={F(exp)}");
            Check("Z_14 Boarding: slot2 still draws Inside+Front before its body while animTime<.5", Sled(slot2, "BobsledSled") is { Visible: true } && Sled(slot2, "BobsledSledInside") is { Visible: true });
            var alt0 = lead.State.Altitude;
            for (var i = 0; i < 10; i++) { rt.Step(); lead.SyncVisualFrame(); }
            exp = (lead.State.BobsledAnimTicks + 1) * 20f * 0.01f / 24f * 23f;
            Check("Z_14 Boarding +10: cursor tracks AnimTicks exactly; altitude curve moves up", Math.Abs(b.Cursor - exp) < 0.03f && lead.State.Altitude != alt0, $"ticks={lead.State.BobsledAnimTicks} cursor={F(b.Cursor)} exp={F(exp)} alt={F(lead.State.Altitude)}");
            await Capture("bobsled_boarding_first_half");
            g = 0; while ((lead.State.BobsledAnimTicks + 1) * 20f * 0.01f / 24f < 0.5f && g++ < 100) rt.Step();
            foreach (var m in team) m.SyncVisualFrame();
            var f0 = Sled(lead, "BobsledSled"); var ins3 = Sled(slot3, "BobsledSledInside"); var f2 = Sled(slot2, "BobsledSled"); var ins2 = Sled(slot2, "BobsledSledInside");
            Check("Z_14 Boarding second half (animTime>=.5): leader draws FRONT after its body (slot0), slot3 draws INSIDE before its body, slot2 hides both",
                lead.State.BobsledAnimTicks >= 59 && f0 is { Visible: true } && ins3 is { Visible: true } && lead.Sprite is not null && slot3.Sprite is not null && f0.GetIndex() > lead.Sprite.GetIndex() && ins3.GetIndex() < slot3.Sprite.GetIndex() && (f2?.Visible ?? false) == false && (ins2?.Visible ?? false) == false,
                $"ticks={lead.State.BobsledAnimTicks} f0={f0?.Visible}/{f0?.GetIndex()}/{lead.Sprite?.GetIndex()} ins3={ins3?.Visible}/{ins3?.GetIndex()}/{slot3.Sprite?.GetIndex()} f2={f2?.Visible} ins2={ins2?.Visible}");
            Check("Z_14 Boarding second half positions: front local (-76,15), back relative slot3 (-226,15); shadow still absent",
                f0 is not null && ins3 is not null && Math.Abs(f0.Position.X + 76f) < 0.1f && Math.Abs(f0.Position.Y - 15f) < 0.05f && Math.Abs(ins3.Position.X - (lead.State.X - slot3.State.X - 76f)) < 0.1f && !lead.State.ShowsGroundShadow && ShadowLayer(rt).Source!().Count(i => i.Kind == GroundShadowKind.Zombie && i.Row == lead.State.Row) == 0,
                $"f0={V(f0?.Position ?? Vector2.Zero)} ins3={V(ins3?.Position ?? Vector2.Zero)} expIns3X={F(lead.State.X - slot3.State.X - 76f)} shows={string.Join(",", team.Select(t => t.State.ShowsGroundShadow))} items={ShadowLayer(rt).Source!().Count(i => i.Kind == GroundShadowKind.Zombie)} states={string.Join(",", team.Select(t => t.State.BobsledState))} zombies=[{string.Join(";", Snap(rt).Where(s => s.IsZombie).Select(s => s.ActorId + ":" + s.IsAlive + ":row" + s.Row + ":" + F(s.X)))}] itemsDetail=[{string.Join(";", ShadowLayer(rt).Source!().Where(i => i.Kind == GroundShadowKind.Zombie).Select(i => "row" + i.Row + "(" + F(i.X) + "," + F(i.Y) + ")"))}]");
            await Capture("bobsled_boarding_second_half_split");
        }
        // -------- Crash: helm 0 -> all 4 crashing 150 ticks, seat cursor seeded at crash start, sled only bobsled4 after leader with fade+momentum
        _bridge!.ApplyDamageToActor(leadHandle, 300, DamageKind.Normal);
        rt.Step(); foreach (var m in team) m.SyncVisualFrame();
        Check("Z_14 crash: all 4 SledCrashing, alt 0, Phase SledCrashing, counter 150", team.All(t => t.State.BobsledState == (int)BobsledPhase.Crashing && t.State.Phase == ActorPhase.SledCrashing && Math.Abs(t.State.Altitude) < 0.01f) && lead.State.BobsledPhaseCounter == 150, $"pc={lead.State.BobsledPhaseCounter} states={string.Join(",", team.Select(t => t.State.BobsledState))}");
        Check("Z_14 crash: anim_walk on all 4 bodies, leader WalkFrame from 0 advanced 1 tick, follower cursors seeded at crash start from BobsledCrashAnimTime*38 (+1 tick), same rate as leader",
            team.All(t => t.Sprite!.Body!.CurrentAnimation?.Name == "anim_walk") && lead.State.WalkRateFps > 0f && team.All(t => Math.Abs(t.State.WalkRateFps - lead.State.WalkRateFps) < 0.01f) &&
            followersSeeded(team), $"rate={F(lead.State.WalkRateFps)} leadLocal={F(lead.State.WalkLocalFrame)} f0={F(team[1].State.WalkLocalFrame)} seed0={F(team[1].State.BobsledCrashAnimTime)}");
        {
            var f = Sled(lead, "BobsledSled");
            Check("Z_14 crash: only leader draws FRONT bobsled4 after its body; no inside piece anywhere",
                f is { Visible: true } && lead.Sprite is not null && f.GetIndex() > lead.Sprite.GetIndex() && ReferenceEquals(f.Texture, LimbParticleTextures.Load("Zombie_bobsled4.png", _lib)) &&
                team.All(t => (Sled(t, "BobsledSledInside")?.Visible ?? false) == false), $"front={f?.Visible}/{f?.GetIndex()} spriteIdx={lead.Sprite?.GetIndex()} tex4={(f?.Texture is not null && f.Texture.GetWidth() == LimbParticleTextures.Load("Zombie_bobsled4.png", _lib)?.GetWidth())}");
            Check("Z_14 crash t0: sled still opaque alpha=1, depth y=15+5=20, x=-76 (no rewind/slide yet)", f is not null && Math.Abs(f.Modulate.A - 1f) < 0.001f && Math.Abs(f.Position.X + 76f) < 0.2f && Math.Abs(f.Position.Y - 20f) < 0.1f, $"pos={V(f?.Position ?? Vector2.Zero)} a={F(f?.Modulate.A ?? -1f)}");
            await Capture("bobsled_crash_t0");
            // advance until counter ~75
            g = 0; while ((BobsledPhase)lead.State.BobsledState == BobsledPhase.Crashing && lead.State.BobsledPhaseCounter > 75 && g++ < 120) rt.Step();
            await Frames(1); foreach (var m in team) m.SyncVisualFrame();
            f = Sled(lead, "BobsledSled");
            var pc = (float)lead.State.BobsledPhaseCounter; var t = Mathf.Clamp((pc - 150f) / -150f, 0f, 1f);
            var expX = -76f + (150f - pc) * lead.State.Speed / 2f - 50f * (2f * t - t * t); var expY = 15f + 5f + 5f * Mathf.Clamp((150f - pc) / 75f, 0f, 1f);
            Check("Z_14 crash t~75: sled x includes inertial right slide EASE_OUT and + y curve, alpha still 1", f is not null && Math.Abs(f.Position.X - expX) < 0.3f && Math.Abs(f.Position.Y - expY) < 0.2f && Math.Abs(f.Modulate.A - 1f) < 0.01f, $"pc={pc} pos={V(f?.Position ?? Vector2.Zero)} exp=({F(expX)},{F(expY)}) a={F(f?.Modulate.A ?? -1)}");
            await Capture("bobsled_crash_t75");
            g = 0; while ((BobsledPhase)lead.State.BobsledState == BobsledPhase.Crashing && lead.State.BobsledPhaseCounter > 15 && g++ < 120) rt.Step();
            await Frames(1); foreach (var m in team) m.SyncVisualFrame();
            f = Sled(lead, "BobsledSled"); var pc2 = (float)lead.State.BobsledPhaseCounter;
            Check("Z_14 crash fade (counter<=30): sled alpha = counter/30 from linear AnimateCurve(30,0,counter,255,0)", f is not null && Math.Abs(f.Modulate.A - Mathf.Clamp(pc2 / 30f, 0f, 1f)) < 0.02f && f.Modulate.A < 0.7f, $"pc={pc2} alpha={F(f?.Modulate.A ?? -1f)} exp={F(pc2 / 30f)}");
            await Capture("bobsled_crash_fade");
            g = 0; while ((BobsledPhase)lead.State.BobsledState == BobsledPhase.Crashing && g++ < 80) rt.Step();
            foreach (var m in team) m.SyncVisualFrame();
            Check("Z_14 crash ends -> Walkers: slot -1, component released, GaitDriven anim_walk continues the SAME cursor (no reset to random seed)",
                team.All(t => t.State.BobsledState == (int)BobsledPhase.Walkers && t.State.Phase == ActorPhase.Walking && !t.State.ComponentOwnsWalk && t.State.BobsledSlot == -1 && t.State.GaitDriven && t.State.WalkOverride is not null) &&
                team.All(t => t.Sprite!.Body!.CurrentAnimation?.Name == "anim_walk" && t.Sprite.Body.CurrentGlobalFrame == 15 + Math.Min(38, (int)MathF.Floor(t.State.WalkLocalFrame))) && team.All(t => (Sled(t, "BobsledSled")?.Visible ?? false) == false && (Sled(t, "BobsledSledInside")?.Visible ?? false) == false),
                $"frames={string.Join(",", team.Select(t => t.Sprite!.Body!.CurrentGlobalFrame + "/" + t.State.WalkFrame))} slots={string.Join(",", team.Select(t => t.State.BobsledSlot))}");
            await Capture("bobsled_crashed_walkers");
        }
        await ClearZombies(rt);

        // -------- PHASE_ZOMBIE_BURNED for a sled team: black frozen bodies+sled, shadows remain, 300-tick countdown
        {
            var s2 = SpawnZ(rt, "Z_14", 640f, 1); rt.Step(); await Frames(1);
            var t2 = TeamActors(rt).OrderBy(t => t.State.BobsledSlot).ToList();
            if (t2.Count != 4) { Check("burn team formed", false, $"n={t2.Count}"); }
            else
            {
                var l2 = t2[0]; var sl2 = t2[2]; foreach (var m in t2) m.SyncVisualFrame();
                ActorSimulation.ApplyBurn(l2.State, (IActorHost)_bridge!, DamageKind.Explosion);
                foreach (var m in t2) m.SyncVisualFrame(); await Frames(2);
                Check("Z_14 team burn: all 4 IsBobsledBurned (PHASE_ZOMBIE_BURNED) and bodies are opaque black, no additive",
                    t2.All(t => t.State.IsBobsledBurned) && t2.All(t => t.Sprite!.Body!.Tint is { R: 0f, G: 0f, B: 0f, A: 1f }) && t2.All(t => t.Sprite!.Body!.ExtraAdditiveColor == Colors.Black), $"burned={string.Join(",", t2.Select(t => t.State.IsBobsledBurned))} tint0={t2[0].Sprite!.Body!.Tint} additive={t2[0].Sprite.Body.ExtraAdditiveColor}");
                Check("Z_14 burned: HasShadow true for all 4 -> 4 ground shadow items with Y=mPos+93-altitude",
                    t2.All(t => t.State.ShowsGroundShadow) && ShadowLayer(rt).Source!().Count(i => i.Kind == GroundShadowKind.Zombie) == 4, $"shows={string.Join(",", t2.Select(t => t.State.ShowsGroundShadow))} items={ShadowLayer(rt).Source!().Count(i => i.Kind == GroundShadowKind.Zombie)}");
                var f2 = Sled(sl2, "BobsledSled"); var i2n = Sled(sl2, "BobsledSledInside");
                Check("Z_14 burned sled: slot2 draws Inside + Front before its body, both black (Modulate RGB=0) and opaque, textures bobsled1/inside",
                    f2 is { Visible: true } && i2n is { Visible: true } && f2.Modulate is { R: 0f, G: 0f, B: 0f } && i2n.Modulate is { R: 0f, G: 0f, B: 0f } && Math.Abs(f2.Modulate.A - 1f) < 0.001f && f2.GetIndex() < sl2.Sprite!.GetIndex() && i2n.GetIndex() < f2.GetIndex() && ReferenceEquals(f2.Texture, LimbParticleTextures.Load("Zombie_bobsled1.png", _lib)), $"front={f2?.Modulate.ToString() ?? "null"} inside={i2n?.Modulate.ToString() ?? "null"} visible={f2?.Visible}/{i2n?.Visible}");
                Check("Z_14 burned: body AutoAdvance stopped (SetAnimRate 0), current cursor frozen", t2.All(t => t.Sprite!.Body!.AutoAdvance == false));
                var cur0 = t2[0].Sprite!.Body!.Cursor; var am0 = t2[0].Sprite.Body.CurrentAnimation?.Name;
                for (var i = 0; i < 20; i++) rt.Step();
                foreach (var m in t2) m.SyncVisualFrame(); await Frames(1);
                Check("Z_14 burned: 20 ticks later body clip/cursor unchanged (frozen at burn time)", t2[0].Sprite!.Body!.CurrentAnimation?.Name == am0 && Math.Abs(t2[0].Sprite.Body.Cursor - cur0) < 0.001f, $"clip={t2[0].Sprite.Body.CurrentAnimation?.Name}/{am0} cursor={F(t2[0].Sprite.Body.Cursor)}/{F(cur0)}");
                await Capture("bobsled_burned_black_team");
                var bg = 0; while (NodeFor(rt, l2.State.Handle) is not null && bg++ < 340) rt.Step();
                Check("Z_14 burned team expires after ~300 ticks (PhaseCounter) and is removed", bg <= 310 && TeamActors(rt).Count == 0, $"steps={bg} left={TeamActors(rt).Count}");
            }
        }
        await ClearZombies(rt);
    }

    private static bool followersSeeded(List<ZombieActor> team)
    {
        var lead = team[0].State;
        for (var i = 1; i < team.Count; i++)
        {
            var st = team[i].State;
            var span = 38f;
            var seed = Math.Clamp(st.BobsledCrashAnimTime, 0f, 0.999999f) * span;
            // one end-of-tick Update: + rate/100*(38/39) mod 38
            var exp = seed + st.WalkRateFps / 100f * (span / 39f);
            while (exp >= span) exp -= span;
            // follower Tick may run before or after the leader's crash tick: accept seed+0 or seed+1 update.
            if (Math.Abs(st.WalkLocalFrame - exp) > 0.05f && Math.Abs(st.WalkLocalFrame - seed) > 0.05f) return false;
        }
        var leadExp = lead.WalkRateFps / 100f * (38f / 39f);
        return Math.Abs(lead.WalkLocalFrame - leadExp) < 0.05f;
    }

    private async Task RunDuckyRegressionCheck()
    {
        var rt = _rt!; await ClearZombies(rt);
        var s = SpawnZ(rt, "Z_01", 520f, 2); var a = s.Actor!; var st = a.State; a.SyncVisualFrame();
        for (var i = 0; i < 60; i++) rt.Step(); a.SyncVisualFrame(); await Frames(1);
        var body = a.Sprite!.Body!;
        Check("r120 ducky regression: pool Z_01 after 60 ticks InPool, anim_swim, ducky+whitewater visible under clip exemptions",
            st.InPool && body.CurrentAnimation?.Name == "anim_swim" && a.PoolWaterAppearanceActive && body.IsTrackVisibleNow("Zombie_duckytube") && body.IsTrackVisibleNow("Zombie_whitewater") && body.IgnoreClipRectTracks.Contains("Zombie_duckytube") && body.IgnoreClipRectTracks.Contains("Zombie_whitewater"),
            $"inPool={st.InPool} clip={body.CurrentAnimation?.Name} active={a.PoolWaterAppearanceActive}");
        await Capture("ducky_pool_swim_regression");
        _bridge!.ApplyDamageToActor(s.Handle, 5000, DamageKind.Normal); a.SyncVisualFrame(); await Frames(1);
        Check("r120 ducky regression: pool Z_01 death selects anim_waterdeath 25f and waterline clip stays active",
            st.DeathStarted && st.DeathAnimation == "anim_waterdeath" && st.DeathAnimationTicks > 0 && body.ClipMaterialActive && body.CurrentAnimation?.Name == "anim_waterdeath", $"death={st.DeathStarted}/{st.DeathAnimation}/{body.CurrentAnimation?.Name} clipActive={body.ClipMaterialActive}");
        await Capture("ducky_pool_waterdeath_regression");
        await ClearZombies(rt);
    }
}