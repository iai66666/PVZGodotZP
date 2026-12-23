# Round26 — independent review12 M12-01 mower shield-hit cue + Ladder RNG + Dancer head z-order (r173)

- Timeline/task: w4-actor-splitstar-digger (tree-cfd2d76d909797a1); base HEAD 6e14793; working tree only, no commit.
- Review inputs: docs/INDEPENDENT_REVIEW12_MECHANISM_R141.md (M12-01), VISUAL [UNVERIFIED] Dancer DropHead z-order clue.
- Source: LawnMower.cpp 145-178 MowZombie directly PlayFoley(SPLAT)+MowDown; Zombie.cpp 8625-8626 MowDown direct DropShield(0)/DropHelm(0); TakeShieldDamage 7607-7621 alone plays FOLEY_SHIELD_HIT for DOOR/LADDER; DetachShield 8859-8877 Ladder branch StartWalkAnim(0) unless eating; DropHead 3558-3561 Dancer aRenderOrder=mRenderOrder-1.

## M12-01 — Z07 ScreenDoor READY mower no TakeShieldDamage shield_hit

- ActorSimulation.ApplyDamage now computes `normalMowerDrop = kind == DamageKind.Mower && actor.Definition.MowerSquash is not null` before the pre-hit shield block and skips the `ArmorFoley.PlaysShieldHit(actor.ShieldType, flags) -> host.PlayCue("shield_hit")` block for it. Source MowDown is a direct DropShield(0)/DropHelm(0), not TakeShieldDamage; no shield_hit foley/state. Ordinary (non-Mower) shield damage still enters the same original block — no normal-damage change.
- Round24 armor pre-clear remains inside ActorInstance.ApplyDamage (before armor arithmetic); shield/helmet still clear to 0/0 at T and MowerSquash enters normally.
- Core R12_M01_ScreenDoorMower_T_NoShieldHitCue_OrdinaryShieldDamageStillPlaysIt: Z07 shield1100/type1 — Mower 1800 → MowerSquashStarted/Dying, shield0/0, no shield_hit cue, ShieldJustGotShotCounter 0, no T zombie_died cue (Door generic head only at T+51); separate Z07 normal damage100 → shield intact and shield_hit cue present.
- True-window R164: Scene H isolated fresh1-1 Z07 at overlap: new CueLog after T is exactly [mower, mower_splat], no shield_hit; squash=true/Dying/shield0/0/kills+1. Scene G shared T also asserts mower=1, mower_splat=6, shield_hit=0 across six targets. Both windows 72/0.

## Ladder DropShield -> DetachShield StartWalkAnim RNG (R12 follow-up)

- ActorSimulation captures `ladderShieldDrop = normalMowerDrop && actor.IsAlive && actor.ShieldType == ArmorFoley.ShieldLadder` before the pre-clear inside ActorInstance.ApplyDamage. After actor.ApplyDamage, if `ladderShieldDrop && !wasEatingBeforeShieldDrop` it calls the existing `WalkerComponent.StartWalkAnim(actor, host)`, consuming source PickRandomSpeed + Rand(2). If the ladder zombie was eating, DetachShield's Ladder branch only PlayZombieReanim anim_eat (no StartWalkAnim), so no RNG is consumed.
- Core R12_M01_LadderMower_DetachShieldStartWalkAnimRng_NonEatingMatchesControl_EatingDrawsNone: two same-seed Z22 spawns; control runs Walker.StartWalkAnim, mower path Z22 reaches identical RNG StateHash after Mower ApplyDamage and clears shield0/0 with MowerSquashStarted; eating Z22 Phase=Attacking keeps hash unchanged on mower hit. Z22 is dataOnly, so modeled from source statically + Core host RNG, not a visual R164 fixture.

## Dancer DropHead z-order (visual clue verified and fixed)

- Source Zombie.cpp 3558-3561: only ZombieType::ZOMBIE_DANCER sets aRenderOrder=mRenderOrder-1 in DropHead (normal limb/default particle z=mRenderOrder+1). Port compressed battle actor slots: actor ZIndex = row*10+1; normal limb = actor+1. Dancer head therefore uses actor ZIndex-1 (row*10+0; same numeric slot as row plant but node added after plant, below row zombie). All other limbs/heads remain actor+1.
- PlantZombieActors.SpawnLimbParticle new optional zIndexOffset=1; ApplyHeadDrop computes headZIndexOffset = State.Definition.Dancer is not null ? -1 : 1 and passes it to the head particle (and any head extras); ApplyArmDrop/other callers keep default +1. This applies to normal death and mower T+51 since both go through ApplyHeadDrop.
- True-window R164 Scene G T+51 asserts captured actor ZIndex: Dancer head ZIndex 20 == Dancer actor21 -1; Backup Dancer head 22 == actor21 +1; generic Z07 head 22 == actor21 +1. Both windows pass; no other type changed.

## Verification (Round26)

| check | result | log |
| --- | --- | --- |
| dotnet build PVZGodotZP.csproj | 0 errors | this session |
| full Core dotnet test | **1876 passed / 0 failed** (W4Burn 34 facts) | this session |
| R164 burn review probe 4:3 | **72 PASS / 0 FAIL** exit0 | work/r164-burn-probe-43.log |
| R164 burn review probe 16:9 | **72 PASS / 0 FAIL** exit0 | work/r164-burn-probe-169.log |
| validate-data | exit0 levels=50 plants=49 zombies=33 actors=82 projectiles=8 crossIssues=0 | work/r173-validate-data.log |
| CoordinateGate / LevelIdGate | PASS 189 files / PASS 170 files | work/r173-*-gate.log |
| 1-1 selftest | exit0 passes=239 failures=0 | work/r173-selftest.log |
| capability report --check | exit0 current | work/r173-capability.log |
| save-golden | exit0 GOLDEN SAVE SUMMARY pass=30 fail=0 | work/r173-save-golden.log |

## Files changed (Round26)

- src/Actors/ActorSimulation.cs — normalMowerDrop skip shield_hit; ladderShieldDrop StartWalkAnim RNG; normal damage unchanged.
- src/Presentation/Actors/PlantZombieActors.cs — Dancer DropHead zIndexOffset -1 parameter to SpawnLimbParticle.
- src/Dev/R164BurnReview5Probe.cs — Scene G shield_hit=0/mower_splat6, z-order assertions; Scene H isolated Z07 exact cue log.
- tests/.../W4BurnDieNoLootBobsledR164Tests.cs — M12-01 Door cue Core fact + Ladder RNG/eating Core fact.
- docs (this file + SplitStar/card §21 + R11 residual note). No commit.

## Residuals

- Z22 Ladder remains dataOnly (no reanim/DamageStates); StartWalkAnim RNG is modeled and Core-verified, no R164 visual actor fixture for it.
- Dancer compressed z mapping uses actor-1 = row*10 (same numeric slot as row plant; Godot insertion/order naturally places the later-spawned limb above plant and below zombies) because compressed 10-slot scale has no distinct source sub-zombie-layer slot; tested actor-relative -1 vs normal +1.
- Other pre-existing residuals unchanged (Digger aRenderOffset, normal-death sound timing, dataOnly types visual completeness).


## Round28 r174 supersedes the Round26 z/RNG boundaries

Ladder null-walk StartWalkAnim now consumes both source draws (independent RNG oracle); Snorkel Walking/IntoPool mower squash fixed; Dancer actor uses high-offset slot4 with head slot3, above ordinary body/head/all plants and below own/Backup body. See W4_REVIEW13_RNG_SNORKEL_DANCERZ_R174.md.
