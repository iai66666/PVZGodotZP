using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Dev;

public partial class R116World3R118Probe
{
    private static void SetMindControlled(ActorInstance actor, bool value)
    {
        typeof(ActorInstance).GetProperty("MindControlled", Flags)!.SetValue(actor, value);
    }

    private async Task RunDolphinAsync()
    {
        // Combat eligibility gates first (pure rule).
        bool Hit(ActorPhase phase, DamageRangeFlags flags) => CombatEligibility.EffectedByDamage(phase, false, flags);
        Check("EffectedByDamage: DolphinIntoPool/DolphinInJump only OffGround; Riding/Walking/WalkingInPool accept Ground",
            !Hit(ActorPhase.DolphinIntoPool, DamageRangeFlags.Ground) && Hit(ActorPhase.DolphinIntoPool, DamageRangeFlags.OffGround) &&
            !Hit(ActorPhase.DolphinInJump, DamageRangeFlags.Ground) && Hit(ActorPhase.DolphinInJump, DamageRangeFlags.OffGround) &&
            !Hit(ActorPhase.DolphinIntoPool, (DamageRangeFlags)13) && !Hit(ActorPhase.DolphinInJump, (DamageRangeFlags)13) &&
            Hit(ActorPhase.DolphinRiding, DamageRangeFlags.Ground) && Hit(ActorPhase.DolphinRiding, (DamageRangeFlags)13) &&
            Hit(ActorPhase.Walking, DamageRangeFlags.Ground) && Hit(ActorPhase.Walking, (DamageRangeFlags)13));

        var (scene, rt) = await NewBattleAsync("r118_38_dolphin", "3-8", 28, Pool38, Picks38);
        var lilySlot = Slot(rt, "LILY_PAD"); var torchSlot = Slot(rt, "TORCHWOOD"); var sunSlot = Slot(rt, "SUNFLOWER");
        // Jump target cell (col4 row2): LilyPad + Torchwood top. Second cell (col2 row2): LilyPad + Sunflower.
        rt.BattleCards[lilySlot].CooldownTicks = 0; var lily4 = rt.TryPlant(lilySlot, 4, 2);
        rt.BattleCards[torchSlot].CooldownTicks = 0; var torch4 = rt.TryPlant(torchSlot, 4, 2);
        rt.BattleCards[lilySlot].CooldownTicks = 0; var lily2 = rt.TryPlant(lilySlot, 2, 2);
        rt.BattleCards[sunSlot].CooldownTicks = 0; var sun2 = rt.TryPlant(sunSlot, 2, 2);
        FinishMower(rt, 2);
        FinishMower(rt, 3);
        var (houseTurretH, _) = TopPlantAt(rt, 4, 2);
        var (sunFlowerH, sunFlowerS) = TopPlantAt(rt, 2, 2);
        Check("dolphin battle setup: LilyPad+Torchwood at col4,row2 and LilyPad+Sunflower at col2,row2 planted",
            lily4 && torch4 && lily2 && sun2 && houseTurretH != 0 && sunFlowerH != 0 && sunFlowerS != null,
            "lily4=" + lily4 + " torch4=" + torch4 + " lily2=" + lily2 + " sun2=" + sun2);

        // ---------- D1: spawn in water row 2, walk -> IntoPool -> Riding (waterline + damage allowed)
        var (hD, d) = SpawnAt(scene, rt, "Z_15", 780f, 2);
        Check("Z_15 spawns: Walking, speed .89..91, InPool false, Variant false, ComponentOwnsWalk, ChewBlocked; r139 spawn gait already anim_walkdolphin before first tick (AfterSpawn third roll/hard-cut pending)",
            d != null && d.DolphinPhase == DolphinRiderPhase.Walking && d.Phase == ActorPhase.Walking &&
            d.Speed >= 0.8899f && d.Speed <= 0.9101f && !d.InPool && !d.Variant && d.ComponentOwnsWalk && d.ChewBlocked &&
            d.WalkOverride == d.Definition.DolphinRider!.WalkDolphin && d.WalkAnimation == "anim_walkdolphin",
            "phase=" + d?.DolphinPhase + "/" + d?.Phase + " speed=" + F(d?.Speed ?? -1f) + " variant=" + (d?.Variant));
        rt.Step();
        Check("Walking with dolphin: WalkOverride=WalkDolphin, WalkAnimation=anim_walkdolphin, GaitDriven, hunger blocked",
            d!.WalkOverride == d.Definition.DolphinRider!.WalkDolphin && d.WalkAnimation == "anim_walkdolphin" && d.GaitDriven && d.ChewBlocked,
            "anim=" + d.WalkAnimation);
        await Frames(2);
        var dnode = ActorNode(scene, hD);
        Check("dolphin walking visual: Zombie_dolphinrider body plays anim_walkdolphin, no waterline clip on the right bank",
            dnode?.Sprite?.BodyDefinition?.Name == "Zombie_dolphinrider" && dnode?.Sprite?.Body?.CurrentAnimation?.Name == "anim_walkdolphin" &&
            dnode?.Sprite?.Body?.ClipBottomLocal == null && dnode?.Sprite?.Body?.MaxBlendCounter == 0, "anim=" + dnode?.Sprite?.Body?.CurrentAnimation?.Name + " clip=" + dnode?.Sprite?.Body?.ClipBottomLocal + " blend=" + dnode?.Sprite?.Body?.MaxBlendCounter);

        var gEnter = 0; var xPrevEnter = 0f;
        while (d.DolphinPhase != DolphinRiderPhase.IntoPool && gEnter++ < 150) { xPrevEnter = d.X; rt.Step(); }
        var xInto = xPrevEnter;
        Check("DOLPHIN reaches INTO_POOL at 700<x<=720: phase DolphinIntoPool, ComponentOwnsWalk, speed stays .89..91, InPool false; r139 no X motion on the transition tick",
            d.DolphinPhase == DolphinRiderPhase.IntoPool && d.Phase == ActorPhase.DolphinIntoPool && d.ComponentOwnsWalk &&
            d.Speed >= 0.8899f && d.Speed <= 0.9101f && !d.InPool && (int)xInto > 700 && (int)xInto <= 720 && d.DolphinAnimTime > 0f &&
            Math.Abs(d.X - xInto) < 0.0001f,
            "guard=" + gEnter + " xPrev=" + F(xInto) + " x=" + F(d.X) + " phase=" + d.Phase + " animTime=" + F(d.DolphinAnimTime));
        Check("INTO_POOL is off-ground: ground-range projectile cannot reach it",
            !CombatEligibility.EffectedByDamage(d.Phase, false, DamageRangeFlags.Ground) &&
            CombatEligibility.EffectedByDamage(d.Phase, false, DamageRangeFlags.OffGround));
        var hpInto = d.Health;
        SpawnProj(rt, "PEA", d.X - 40f, 2);
        for (var i = 0; i < 70; i++) rt.Step();
        Check("ground PEA passes an INTO_POOL dolphin without damage (HP 500 unchanged), still diving",
            d.Health == hpInto && d.Health == 500 && d.DolphinPhase == DolphinRiderPhase.IntoPool, "hp=" + d.Health + " phase=" + d.DolphinPhase);
        ClearProjectiles(rt);
        await Frames(2);
        await Shot("dolphin_into_pool_splash");

        var gRide = 0; var xPrevMount = 0f;
        while (d.DolphinPhase != DolphinRiderPhase.Riding && gRide++ < 400) { xPrevMount = d.X; rt.Step(); }
        Check("INTO_POOL -> RIDING: anim_jumpinpool completes, x-=70 mount shift then riding step, InPool true, DolphinRiding, attack override (-29,70)",
            d.DolphinPhase == DolphinRiderPhase.Riding && d.Phase == ActorPhase.DolphinRiding && d.InPool &&
            d.HasAttackRectOverride && d.AttackLeftOverride == -29f && d.AttackWidthOverride == 70f &&
            Math.Abs(ZombieAttackRules.GetAttackRect(d).Left - (-29f)) < 0.01f && Math.Abs(ZombieAttackRules.GetAttackRect(d).Width - 70f) < 0.01f &&
            d.Speed >= 0.8899f && d.Speed <= 0.9101f && !d.HasBodySpanOverride &&
            d.X <= xPrevMount - 69.5f && d.X >= xPrevMount - 72.5f,
            "guard=" + gRide + " xPrev=" + F(xPrevMount) + " x=" + F(d.X) + " phase=" + d.Phase + " anim=" + F(d.DolphinAnimTime));
        await Frames(3);
        dnode = ActorNode(scene, hD);
        Check("RIDING visual: anim_ride; GetDrawPos imageOffsetX +70 (Sprite.X 15->85, Y -8); waterline clip bottom 131 = 121-(-alt-10)",
            dnode?.Sprite?.Body?.CurrentAnimation?.Name == "anim_ride" && Math.Abs(dnode!.Sprite!.Position.X - 85f) < 0.05f &&
            Math.Abs(dnode.Sprite.Position.Y - (-8f)) < 0.05f && dnode.Sprite.Body?.ClipBottomLocal is { } rc && Math.Abs(rc - 131f) < 0.05f &&
            dnode.Sprite.Body.MaxBlendCounter == 0,
            "anim=" + dnode?.Sprite?.Body?.CurrentAnimation?.Name + " pos=" + dnode?.Sprite?.Position + " clip=" + dnode?.Sprite?.Body?.ClipBottomLocal);
        await Shot("dolphin_riding_pool");

        // D2 riding damage is tested on a free water row (D2 extra B) because this rider is already
        // inside the Torchwood vault window on the next tick after mounting.

        // ---------- D3: the first plant (LilyPad+Torchwood top -> the TOP plant is the vault target) triggers IN_JUMP
        var gJump = 0;
        var vaultTargetId = "none";
        while (d.DolphinPhase != DolphinRiderPhase.InJump && gJump++ < 600)
        {
            if (rt.Bridge is ActorSceneBridge b3 && b3.TryGetPlantTarget(d, out var vt)) vaultTargetId = vt.ActorId.Value;
            rt.Step();
        }
        // r139: after the no-slide INTO_POOL the rider is at ~650 when Riding starts, so the
        // plant is only in VAULT range when the loop above is near its end.
        Check("FindPlantTarget(VAULT) when the riding dolphin reaches the cell returns the TOP Torchwood P_23, not the LilyPad base",
            vaultTargetId == "P_23", "target=" + vaultTargetId + " guard=" + gJump);
        Check("RIDING meets the first plant -> IN_JUMP: speed .5, phase DolphinInJump, JumpCounter 120, anim_dolphinjump, attack rect (-40,100,115)",
            d.DolphinPhase == DolphinRiderPhase.InJump && d.Phase == ActorPhase.DolphinInJump && Math.Abs(d.Speed - 0.5f) < 0.0001f &&
            d.DolphinJumpCounter == 120 && d.DolphinAnimTime > 0f && Math.Abs(ZombieAttackRules.GetAttackRect(d).Left - (-40f)) < 0.01f &&
            Math.Abs(ZombieAttackRules.GetAttackRect(d).Width - 100f) < 0.01f,
            "guard=" + gJump + " x=" + F(d.X) + " speed=" + F(d.Speed) + " counter=" + d.DolphinJumpCounter + " phase=" + d.Phase);
        await Frames(3);
        dnode = ActorNode(scene, hD);
        Check("IN_JUMP early visual: anim_dolphinjump; time<=.06 clip bottom 131; DrawPos X += 70+altitude",
            dnode?.Sprite?.Body?.CurrentAnimation?.Name == "anim_dolphinjump" && d.DolphinAnimTime <= 0.06f + 0.0001f &&
            dnode?.Sprite?.Body?.ClipBottomLocal is { } jc0 && Math.Abs(jc0 - 131f) < 0.05f &&
            Math.Abs(dnode!.Sprite!.Position.X - (15f + 70f + d.Altitude)) < 0.05f && dnode.Sprite.Body?.MaxBlendCounter == 0,
            "t=" + F(d.DolphinAnimTime) + " clip=" + dnode?.Sprite?.Body?.ClipBottomLocal + " alt=" + F(d.Altitude) + " sx=" + F(dnode?.Sprite?.Position.X ?? -1));
        await Shot("dolphin_jumping_over_torchwood");

        var gJumpTicks = 0; var sawZeroSpeed = false; var sawMidClip = false; var sawLateNoClip = false; var altPeak = 0f; var xBeforeLand = 0f;
        while (d.DolphinPhase == DolphinRiderPhase.InJump && gJumpTicks++ < 400)
        {
            xBeforeLand = d.X;
            rt.Step();
            if (d.DolphinPhase != DolphinRiderPhase.InJump) break;
            if (d.Speed == 0f) sawZeroSpeed = true;
            if (d.Altitude > altPeak) altPeak = d.Altitude;
            if (!sawMidClip && d.DolphinAnimTime >= 0.52f)
            {
                await Frames(2);
                dnode = ActorNode(scene, hD);
                sawMidClip = dnode?.Sprite?.Body?.ClipBottomLocal is { } midClip && Math.Abs(midClip - 134f) < 0.05f;
                Check("IN_JUMP mid-air (.5<=animTime<=.76): waterline clip bottom 134 (clip -13), DrawPos X offset 70+altitude",
                    sawMidClip && Math.Abs(dnode!.Sprite!.Position.X - (15f + 70f + d.Altitude)) < 0.05f,
                    "t=" + F(d.DolphinAnimTime) + " clip=" + dnode?.Sprite?.Body?.ClipBottomLocal + " alt=" + F(d.Altitude) + " sx=" + F(dnode?.Sprite?.Position.X ?? -1));
                await Shot("dolphin_jump_peak");
            }
            if (!sawLateNoClip && d.DolphinAnimTime > 0.80f)
            {
                await Frames(2);
                dnode = ActorNode(scene, hD);
                sawLateNoClip = dnode?.Sprite?.Body?.ClipBottomLocal == null;
            }
        }
        Check("IN_JUMP trajectory: .49 timed event sets speed 0; altitude rises to 10; late animTime>.76 clip is OFF",
            sawZeroSpeed && sawMidClip && sawLateNoClip && altPeak >= 9.9f && altPeak <= 10.001f,
            "ticks=" + gJumpTicks + " zeroSpeed=" + sawZeroSpeed + " midClip=" + sawMidClip + " lateNoClip=" + sawLateNoClip + " altPeak=" + F(altPeak));
        Check("IN_JUMP ends at loopCount>0: x-=94; WALKING_IN_POOL (dolphin lost), Phase Walking, walker owns gait, ChewBlocked false",
            d.DolphinPhase == DolphinRiderPhase.WalkingInPool && d.Phase == ActorPhase.Walking && !d.ComponentOwnsWalk && !d.ChewBlocked &&
            Math.Abs(d.Altitude) < 0.001f && d.InPool && d.HasAttackRectOverride && d.AttackLeftOverride == 30f && d.AttackWidthOverride == 30f &&
            d.HasBodySpanOverride && Math.Abs(d.BodySpanLeftOverride - 20f) < 0.01f && Math.Abs(d.BodySpanWidthOverride - 42f) < 0.01f &&
            Math.Abs(ZombieBodySpan.From(d).Left - 20f) < 0.01f && Math.Abs(ZombieBodySpan.From(d).Width - 42f) < 0.01f &&
            d.WalkAnimation == "anim_swim" && d.WalkOverride == null && d.Speed >= 0.2299f && d.Speed <= 0.3701f &&
            d.X <= xBeforeLand - 93f && d.X >= xBeforeLand - 97f,
            "x=" + F(d.X) + " before=" + F(xBeforeLand) + " speed=" + F(d.Speed) + " anim=" + d.WalkAnimation + " attack=" + d.AttackLeftOverride + "/" + d.AttackWidthOverride + " body=" + F(ZombieBodySpan.From(d).Left) + "/" + F(ZombieBodySpan.From(d).Width));
        await Frames(3);
        dnode = ActorNode(scene, hD);
        Check("WALKING_IN_POOL alive visual: anim_swim; DrawPos imageOffsetY +50 (Sprite.Y -8->42); no clip on living swimmer",
            dnode?.Sprite?.Body?.CurrentAnimation?.Name == "anim_swim" && Math.Abs(dnode!.Sprite!.Position.Y - 42f) < 0.05f &&
            Math.Abs(dnode.Sprite.Position.X - 15f) < 0.05f && dnode.Sprite.Body?.ClipBottomLocal == null && dnode.Sprite.Body?.MaxBlendCounter == 0,
            "anim=" + dnode?.Sprite?.Body?.CurrentAnimation?.Name + " pos=" + dnode?.Sprite?.Position + " clip=" + dnode?.Sprite?.Body?.ClipBottomLocal);
        await Shot("dolphin_walking_in_pool_no_dolphin");

        // ---------- D4: WalkingInPool eats the next plant (Sunflower on LilyPad), never jumps again, then exits to WALKING_WITHOUT_DOLPHIN
        var gEat = 0;
        while (d.Phase != ActorPhase.Attacking && gEat++ < 1000) rt.Step();
        var sunHp0 = sunFlowerS!.Health;
        for (var i = 0; i < 60; i++) rt.Step();
        Check("after losing the dolphin the rider eats the next plant in pool (WalkingInPool): Attacking, Sunflower HP drops, still not InJump",
            d.Phase == ActorPhase.Attacking && d.DolphinPhase == DolphinRiderPhase.WalkingInPool && sunFlowerS.Health < sunHp0 && d.Health > 0,
            "guard=" + gEat + " hp=" + sunFlowerS.Health + " phase=" + d.Phase + "/" + d.DolphinPhase);
        await Shot("dolphin_walking_in_pool_eating");
        var rejump = false; var gExit = 0;
        while (d.DolphinPhase == DolphinRiderPhase.WalkingInPool && gExit++ < 8000)
        {
            rt.Step();
            if (d.DolphinPhase == DolphinRiderPhase.InJump) rejump = true;
        }
        Check("WALKING_IN_POOL never jumps again; at x<=10 exits: OUT_OF_POOL alt -40, WALKING_WITHOUT_DOLPHIN, anim_walk, speed re-rolled .89..91, ChewBlocked",
            !rejump && d.DolphinPhase == DolphinRiderPhase.WalkingWithoutDolphin && d.Phase == ActorPhase.Walking && d.InPool &&
            Math.Abs(d.Altitude - (-40f)) < 0.001f && d.ChewBlocked && !d.ComponentOwnsWalk &&
            d.WalkOverride == d.Definition.DolphinRider!.WalkWithout && d.WalkAnimation == "anim_walk" &&
            d.Speed >= 0.8899f && d.Speed <= 0.9101f && d.X < 11f,
            "guard=" + gExit + " rejump=" + rejump + " x=" + F(d.X) + " alt=" + F(d.Altitude) + " speed=" + F(d.Speed) + " anim=" + d.WalkAnimation + " phase=" + d.DolphinPhase);
        await Frames(3);
        dnode = ActorNode(scene, hD);
        Check("WALKING_WITHOUT_DOLPHIN OUT_OF_POOL visual: anim_walk, clip bottom 121+altitude (=81 at -40), DrawPos offset back to (0,0)",
            dnode?.Sprite?.Body?.CurrentAnimation?.Name == "anim_walk" && dnode?.Sprite?.Body?.ClipBottomLocal is { } ec && Math.Abs(ec - (121f + d.Altitude)) < 0.05f &&
            dnode.Sprite.Body.MaxBlendCounter == 0 &&
            Math.Abs(dnode!.Sprite!.Position.X - 15f) < 0.05f && Math.Abs(dnode.Sprite.Position.Y - (-8f - d.Altitude)) < 0.05f,
            "anim=" + dnode?.Sprite?.Body?.CurrentAnimation?.Name + " clip=" + dnode?.Sprite?.Body?.ClipBottomLocal + " pos=" + dnode?.Sprite?.Position + " alt=" + F(d.Altitude));
        await Shot("dolphin_out_of_pool_rise");
        var altBeforeRise = d.Altitude;
        for (var i = 0; i < 20; i++) rt.Step();
        await Frames(3);
        dnode = ActorNode(scene, hD);
        Check("OUT_OF_POOL rises at +1 altitude per tick (20 ticks: altitude +20, InPool still true, clip = 121+altitude)",
            Math.Abs(d.Altitude - (altBeforeRise + 20f)) < 0.001f && d.InPool &&
            dnode?.Sprite?.Body?.ClipBottomLocal is { } c20 && Math.Abs(c20 - (121f + d.Altitude)) < 0.05f,
            "alt=" + F(altBeforeRise) + "->" + F(d.Altitude) + " inPool=" + d.InPool + " clip=" + dnode?.Sprite?.Body?.ClipBottomLocal);
        var riseGuard = 0;
        while (d.InPool && riseGuard++ < 120) rt.Step();
        Check("OUT_OF_POOL completes when altitude>=0: Altitude 0, InPool false; still WalkingWithoutDolphin (no eat)",
            Math.Abs(d.Altitude) < 0.001f && !d.InPool && d.DolphinPhase == DolphinRiderPhase.WalkingWithoutDolphin && d.ChewBlocked,
            "guard=" + riseGuard + " alt=" + F(d.Altitude) + " inPool=" + d.InPool + " phase=" + d.DolphinPhase);
        var xBeforeTurn = d.X;
        SetMindControlled(d, true);
        for (var i = 0; i < 6; i++) rt.Step();
        Check("mind-controlled (IsWalkingBackwards) turns the rider around: X increases while WalkingWithoutDolphin",
            d.X > xBeforeTurn, "x=" + F(xBeforeTurn) + "->" + F(d.X));
        SetMindControlled(d, false);
        // Kill outside WalkingInPool => DieNoLoot immediate (no anim_death, no corpse timeline).
        var diedImmediate = ((IActorCombatBridge)rt.Bridge).ApplyDamageToActor((int)d.Handle, 10000, DamageKind.Normal);
        Check("DOLPHIN killed in WALKING_WITHOUT_DOLPHIN: DieNoLoot immediate (Dead, RemoveRequested, ImmediateBodyRemoval, DeathStarted false)",
            diedImmediate && d.Phase == ActorPhase.Dead && d.RemoveRequested && d.ImmediateBodyRemoval && !d.DeathStarted,
            "died=" + diedImmediate + " phase=" + d.Phase + " deathStarted=" + d.DeathStarted + " imm=" + d.ImmediateBodyRemoval);
        for (var i = 0; i < 3; i++) rt.Step();
        Check("immediately removed dolphin actor disappears from snapshots", !Snap(rt).Any(s => s.IsZombie && s.Handle == hD));

        // ---------- D5: fresh battle - LilyPad only is the vault target; kill while WalkingInPool plays anim_death + clip; kill while riding is immediate
        scene.QueueFree(); await Frames(3);
        var (scene2, rt2) = await NewBattleAsync("r118_38_dolphin2", "3-8", 28, Pool38, Picks38);
        FinishMower(rt2, 2);
        FinishMower(rt2, 3);
        var lilySlot2 = Slot(rt2, "LILY_PAD");
        rt2.BattleCards[lilySlot2].CooldownTicks = 0;
        var lilyOnly = rt2.TryPlant(lilySlot2, 4, 2);
        var (hL, lState) = PlantAt(rt2, 4, 2);
        Check("second battle: LilyPad alone at col4,row2 (no top plant)", lilyOnly && hL != 0 && lState != null && lState.Definition.LegacyId == "LILY_PAD" && lState.Definition.Placement?.IsAquaticBase == true);
        var (h2, d2) = SpawnAt(scene2, rt2, "Z_15", 780f, 2);
        var g2 = 0; while (d2!.DolphinPhase != DolphinRiderPhase.Riding && g2++ < 500) rt2.Step();
        var gJ = 0; while (d2.DolphinPhase != DolphinRiderPhase.InJump && gJ++ < 900) rt2.Step();
        var vaultOnBase = rt2.Bridge is ActorSceneBridge b5 && b5.TryGetPlantTarget(d2, out var vt2) ? vt2.ActorId.Value : "none";
        Check("LilyPad without a top plant is itself the first VAULT target (P_17 LILY_PAD)", d2.DolphinPhase == DolphinRiderPhase.InJump && vaultOnBase == "P_17", "target=" + vaultOnBase + " guard=" + gJ);
        var gLand = 0; while (d2.DolphinPhase != DolphinRiderPhase.WalkingInPool && gLand++ < 500) rt2.Step();
        Check("dolphin jumps the lone LilyPad and lands in WALKING_IN_POOL", d2.DolphinPhase == DolphinRiderPhase.WalkingInPool && gLand < 500, "guard=" + gLand + " phase=" + d2.DolphinPhase);
        var killedPool = ((IActorCombatBridge)rt2.Bridge).ApplyDamageToActor((int)d2.Handle, 10000, DamageKind.Normal);
        Check("DOLPHIN killed in WALKING_IN_POOL: normal death clip starts (Dying, DeathStarted, DeathAnimation anim_death, rate 24..30, not immediate)",
            killedPool && d2.Phase == ActorPhase.Dying && d2.DeathStarted && d2.DeathAnimation == "anim_death" && d2.DeathRateFps >= 24f && d2.DeathRateFps <= 30f &&
            !d2.ImmediateBodyRemoval && !d2.RemoveRequested && d2.DeathAnimationTicks >= 130 && d2.DeathAnimationTicks <= 170,
            "died=" + killedPool + " phase=" + d2.Phase + " anim=" + d2.DeathAnimation + " rate=" + F(d2.DeathRateFps) + " ticks=" + d2.DeathAnimationTicks);
        await Frames(3);
        var d2node = ActorNode(scene2, h2);
        Check("WALKING_IN_POOL death visual: anim_death, dying clip bottom 77 (=121-44), imageOffsetY +50 (Sprite.Y 42)",
            d2node?.Sprite?.Body?.CurrentAnimation?.Name == "anim_death" && d2node?.Sprite?.Body?.ClipBottomLocal is { } dc && Math.Abs(dc - 77f) < 0.05f &&
            Math.Abs(d2node!.Sprite!.Position.Y - 42f) < 0.05f,
            "anim=" + d2node?.Sprite?.Body?.CurrentAnimation?.Name + " clip=" + d2node?.Sprite?.Body?.ClipBottomLocal + " pos=" + d2node?.Sprite?.Position);
        await Shot("dolphin_death_in_pool");
        var gDead = 0; while (Snap(rt2).Any(s => s.IsZombie && s.Handle == h2) && gDead++ < 1200) rt2.Step();
        Check("pool death timeline completes: dead dolphin removed from snapshots after clip + fade (not before)",
            !Snap(rt2).Any(s => s.IsZombie && s.Handle == h2) && gDead > d2.DeathAnimationTicks - 5 && gDead < 1200, "guard=" + gDead + " animTicks=" + d2.DeathAnimationTicks);
        KillAliveZombies(rt2); for (var i = 0; i < 3; i++) rt2.Step();

        // kill while Riding => immediate
        var (h3, d3) = SpawnAt(scene2, rt2, "Z_15", 780f, 3);
        var g3 = 0; while (d3!.DolphinPhase != DolphinRiderPhase.Riding && g3++ < 500) rt2.Step();
        var killedRide = ((IActorCombatBridge)rt2.Bridge).ApplyDamageToActor((int)d3.Handle, 600, DamageKind.Normal);
        Check("DOLPHIN killed while RIDING: DieNoLoot immediate (no death clip/corpse), removed next tick",
            killedRide && d3.Phase == ActorPhase.Dead && d3.RemoveRequested && d3.ImmediateBodyRemoval && !d3.DeathStarted && d3.DeathAnimation == "",
            "died=" + killedRide + " phase=" + d3.Phase + " deathStarted=" + d3.DeathStarted + " imm=" + d3.ImmediateBodyRemoval);
        for (var i = 0; i < 2; i++) rt2.Step();
        Check("riding-killed dolphin actor disappears from snapshots in the same/next tick", !Snap(rt2).Any(s => s.IsZombie && s.Handle == h3));

        // ride with no plant to x<=10 -> WALKING with dolphin kept (anim_walkdolphin), OUT_OF_POOL, then turn-around
        var (h4, d4) = SpawnAt(scene2, rt2, "Z_15", 780f, 3);
        var g4 = 0; while (d4!.DolphinPhase != DolphinRiderPhase.Riding && g4++ < 500) rt2.Step();
        SpawnProj(rt2, "PEA", d4.X - 5f, 3);
        var gHit = 0;
        while (gHit++ < 30 && d4.Health == 500) rt2.Step();
        Check("RIDING accepts a Ground-range PEA hit: HP 500 -> 480, still DolphinRiding, no chill",
            d4.Health == 480 && d4.DolphinPhase == DolphinRiderPhase.Riding && d4.ChilledTicks == 0,
            "guard=" + gHit + " hp=" + d4.Health + " phase=" + d4.DolphinPhase);
        var g5 = 0; while (d4.DolphinPhase == DolphinRiderPhase.Riding && g5++ < 1200) rt2.Step();
        Check("riding without any plant to x<=10: exits to WALKING with dolphin kept: alt -40, InPool, speed re-rolled .89..91, anim_walkdolphin",
            d4.DolphinPhase == DolphinRiderPhase.Walking && d4.Phase == ActorPhase.Walking && d4.ComponentOwnsWalk && d4.InPool &&
            Math.Abs(d4.Altitude - (-40f)) < 0.001f && d4.Speed >= 0.8899f && d4.Speed <= 0.9101f && d4.WalkAnimation == "anim_walkdolphin" &&
            d4.WalkOverride == d4.Definition.DolphinRider!.WalkDolphin && d4.X < 11f,
            "guard=" + g5 + " x=" + F(d4.X) + " alt=" + F(d4.Altitude) + " speed=" + F(d4.Speed) + " anim=" + d4.WalkAnimation);
        await Frames(3);
        var d4node = ActorNode(scene2, h4);
        Check("Walking OUT_OF_POOL with dolphin: clip bottom 121+alt (=81), Sprite.Y = -8 - alt (=32), anim_walkdolphin",
            d4node?.Sprite?.Body?.CurrentAnimation?.Name == "anim_walkdolphin" && d4node?.Sprite?.Body?.ClipBottomLocal is { } wc && Math.Abs(wc - (121f + d4.Altitude)) < 0.05f &&
            Math.Abs(d4node!.Sprite!.Position.Y - (-8f - d4.Altitude)) < 0.05f && d4node.Sprite.Body?.MaxBlendCounter == 0,
            "anim=" + d4node?.Sprite?.Body?.CurrentAnimation?.Name + " clip=" + d4node?.Sprite?.Body?.ClipBottomLocal + " pos=" + d4node?.Sprite?.Position);
        await Shot("dolphin_exit_with_dolphin_kept");
        for (var i = 0; i < 45; i++) rt2.Step();
        Check("with dolphin kept, after OUT_OF_POOL the rider is on land: alt 0, InPool false, still Walking anim_walkdolphin",
            Math.Abs(d4.Altitude) < 0.001f && !d4.InPool && d4.DolphinPhase == DolphinRiderPhase.Walking && d4.WalkAnimation == "anim_walkdolphin",
            "alt=" + F(d4.Altitude) + " inPool=" + d4.InPool + " phase=" + d4.DolphinPhase);
        var xr0 = d4.X; SetMindControlled(d4, true);
        for (var i = 0; i < 5; i++) rt2.Step();
        Check("mind control on land with dolphin: walks backwards (X increases), never enters the pool again (backwards ignores 700<x<=720)",
            d4.X > xr0 && d4.DolphinPhase == DolphinRiderPhase.Walking, "x=" + F(xr0) + "->" + F(d4.X) + " phase=" + d4.DolphinPhase);
        SetMindControlled(d4, false);
        await Shot("battle_38_after_dolphin_scenarios");
        scene2.QueueFree(); await Frames(3);
    }
}
