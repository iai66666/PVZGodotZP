# Round24 — independent review11 R11-O1/O2 complete MowDown type table (r172)

- Timeline/task: w4-actor-splitstar-digger (tree-cfd2d76d909797a1); base HEAD 6f4a61f; working tree only, no commit.
- Review inputs: docs/INDEPENDENT_REVIEW11_DATA_R141.md (R11-O1/R11-O2), MECHANISM/VISUAL.
- Source: Zombie.cpp 8565-8652 MowDown full branch order; 3549-3639 DropHead type overrides/images/extras; 3828-3877 DropArm MOWERED params + type image override; 9293-9301 UpdateMowered; LawnMower.cpp single ordered pass (Round22).

## Source MowDown type enumeration (all 33 rows)

- Boss Z_26: MowDown 8567 returns; mower loop skips. Catapult Z_23 / Zamboni Z_13: 8570-8584 explosion special (already). Puff table 8586-8617: Z_15 Dolphin, Z_18 Digger, Z_20 Yeti, Z_21 Bungee, Z_24 Gargantuar, Z_25 Imp, Z_33 RedEye always by type; other rows by Dying/PoleVault-InVault/GraveRising/DancerRising/SnorkelIntoPool/Burned/BobsledWithSled/Flying/InPool (already; predicate unchanged). Boss excluded.
- Normal branch 8625-8651 (DropShield(0), DropHelm(0), Flag DropFlag / PoleVault DropPole / NEWSPAPER+BALLOON DropHead(0) / POGO DropHead(0)+altitude0, overlay 8645-8650, DropLoot): **23 rows** = Z01..Z12, Z14, Z16, Z17, Z19, Z22, Z27..Z32. (Z_11 Ducky takes Puff only when InPool/Flying etc; on land normal branch now has overlay data. Z_14 takes normal branch only after sled crash/walker.)
- Before Round24 only 13 rows had mowerSquash: Z01-06, Z12, Z15-20 (some puff-only rows had unused data). Missing normal-branch rows: Z07, Z08, Z09, Z10, Z11, Z14, Z22, Z27, Z28, Z29, Z30, Z31, Z32 = 13. After adding: 26 of 33 rows have mowerSquash; only the 7 intentionally excluded rows remain null: Z13 (Zamboni special), Z21 (Bungee puff), Z23 (Catapult special), Z24 (Gargantuar puff), Z25 (Imp puff), Z26 (Boss), Z33 (RedEye puff).

## R11-O2 — data completion and source armor drop

- src/Data/GameData/actors.json:
  - Added generic 8-frame/8fps/101-update/51-tick LawnMoweredZombie mowerSquash payload (copied from the verified Z_01 generic data, same frames/particles/lifetime) to Z07, Z08, Z09, Z10, Z11, Z14, Z22, Z27..Z32. Type-specific MOWERED-drop image overrides applied:
    - Z08 Football: particles/ZombieFootballHead.png + reanim/Zombie_football_leftarm_hand.png
    - Z09 Dancer: particles/ZombieDancerHead.png + reanim/Zombie_Jackson_outerarm_hand.png
    - Z10 Backup: particles/ZombieBackupDancerHead.png (scale 0.84 from source OverrideScale 1.05) + reanim/Zombie_dancer_innerarm_hand.png
    - Z14 Bobsled: particles/ZombieBobsledHead.png + reanim/Zombie_bobsled_outerarm_hand.png
    - Z22 Ladder: particles/ZombieLadderHead.png + reanim/Zombie_outerarm_hand.png; missing ZombieLadderHead.png copied from research en/particles into startup_slice/images/particles
    - Z07 ScreenDoor / Z11 Ducky / Z27..Z32 Zombotany: generic drop image payload (dataOnly rows have no DamageStates/reanim implemented; overlay/lifetime/DropLoot still get the data).
  - Restored source type-specific images on pre-existing mowerSquash rows: Z12 Snorkel head -> reanim/Zombie_snorkle_head.png; Z15 Dolphin head/arm -> ds head + Zombie_outerarm_hand; Z17 Balloon head/arm -> ds BalloonHead + outerarm_hand; Z18 Digger head/arm -> ds DiggerHead/DiggerArm; Z19 Pogo arm -> outerarm_hand. Z06 Newspaper keeps its generic mower arm data + presentation image override (R10 unchanged).
- ActorInstance.ApplyDamage: when kind==DamageKind.Mower and Definition.MowerSquash != null, unconditionally clears ShieldHealth/Type and HelmetHealth/Type BEFORE generic armor subtraction (source MowDown 8625-8626 DropShield(0)/DropHelm(0)). This prevents high helmets (e.g. Z32 Tallnut head 2200) absorbing the 1800 mower hit and means every normal-branch row reaches BeginMowerSquash. ActorSimulation captured pre-hit newspaperRip before calling us, so Z06 rip/StopEating/surprise at T still work and R10 checks stay green.
- All rows then use existing MowerSquash 51-tick UpdateMowered path, RequestZombieLoot(MowerSquash) at T (DropLoot), ArmDropped+HeadDropped pending at T+51 (where heads remain), Type-specific head/arm particle images come from MowerSquash/damage data.

## R11-O1 — Balloon and Pogo at T

- ActorInstance.BeginMowerSquash now sets HeadDropped=true/HeadDropPending=true/HeadDropParticleRequested=true for NEWSPAPER OR BALLOON OR POGO (if !HeadDropped), before overlay/Phase=Dying. CompleteMowerSquash T+51 therefore only arms for those three; generic types still get DropHead+DropArm at T+51.
- ActorSimulation mowerSquash T branch already consumes HeadDropPending -> HeadDropped event + DamageStates.SoundCue (zombie_died->limbs_pop). For POGO it calls PogoBreak(flags0) (HasObject=false, stick break particle, StartWalkAnim shared RNG) and now restores Phase=Dying after PogoBreak's Walking side effect so the squash remains the active phase; Altitude was zeroed by BeginMowerSquash.
- Presentation ApplyHeadDrop generalized from newspaper-only to typeSpecificMowerHead = Newspaper OR Balloon OR Pogo: uses real DamageStates.HeadParticle and ALL HeadParticleExtras with tickDriven=mowerDrop:
  - Balloon: particles/ZombieBalloonHead.png (ground90/angle150/launch3.3) + reanim/Zombie_balloon_hat.png + reanim/Zombie_balloon_propeller.png; damageStates.HeadHidePrefixes includes anim_hat/hat and hides both hat track prefixes.
  - Pogo: particles/ZombiePogoHead.png (ground90/angle150) + its DamageStates extra reanim/Zombie_paper_glasses.png.
  - Newspaper unchanged (ZombieHead ground90 + paper_glasses).
  - Generic Football/Dancer etc. at T+51 use MowerSquash.HeadParticle (type image, MOWERED ground0/angle190 params); no wrong generic ZombieHead for special types.
- Presentation ApplyArmDrop uses MowerSquash.ArmParticle directly for non-Newspaper (now type images corrected/added); Newspaper keeps its R10 imageOverride. At T+51 source DropHead runs before DropArm; for generic types both still present -> head drop cue + arm drop cue = 2 limbs cues per zombie on T+51; Balloon/Pogo/Newspaper head already gone -> only 1 arm cue at T+51.

## Verification

| check | result | log |
| --- | --- | --- |
| dotnet build PVZGodotZP.csproj | 0 errors | this session |
| full Core dotnet test | **1874 passed / 0 failed** (W4Burn 32 facts) | this session |
| R164 burn review probe 4:3 800x600 | **71 PASS / 0 FAIL** exit0 | work/r164-burn-probe-43.log |
| R164 burn review probe 16:9 1280x720(visible1066x600) | **71 PASS / 0 FAIL** exit0 | work/r164-burn-probe-169.log |
| validate-data | exit0 LEVELS OK levels=50 plants=49 zombies=33 actors=82 projectiles=8 crossIssues=0 | work/r172-validate-data.log |
| CoordinateGate | exit0 PASS 189 files scanned | work/r172-coordinate-gate.log |
| LevelIdGate | exit0 PASS 170 files scanned | work/r172-levelid-gate.log |
| 1-1 selftest | exit0 passes=239 failures=0 | work/r172-selftest.log |
| capability report --check | exit0 current | work/r172-capability.log |
| save-golden (headless) | exit0 GOLDEN SAVE SUMMARY pass=30 fail=0 | work/r172-save-golden.log |

### True-window R164 Scene G both windows (fresh 1-1, READY row2)

- Fixture: Balloon spawned, FlightHealth popped away from mower at x1500, waited 117-tick pop to grounded Walking (!Flying) then placed x=-17; Pogo/Z07/Z08/Z09/Z10 all at -17; after spawning, positions computed per actual body-left so overlap=25px for Balloon (>20 gate) and 10px for others; all six in one single ordered READY mower pass.
- T: all six MowerSquashStarted=true, Phase=Dying, !RemoveRequested; MowerKills 0→6; Balloon HeadDropped=true/ArmDropped=false, Pogo HeadDropped=true/ArmDropped=false/HasObject=false/Altitude=0/Phase=Dying; Z07-10 HeadDropped=false/ArmDropped=false. zombie_died cue 0→2 (only Balloon+Pogo T heads); no generic head at ground90. Nodes: ZombieBalloonHead g90/angle150 + Zombie_balloon_hat + Zombie_balloon_propeller; ZombiePogoHead g90/angle150 + Zombie_paper_glasses.
- T+50: all ticks=50, not removed, no arms, cues unchanged (2→2); Balloon/Pogo head/extras alive from T; Z07-10 still no head/arm.
- T+51: all six removed, ticks=51; cues 2→12 (4 delayed generic head pops + 6 arms =10 this tick); arms=6 all MOWERED params ground0/angle190/spin-90/emitX30/dur60 with images: outerarm_hand×2 (Balloon,Pogo), football_leftarm_hand×1, Jackson_outerarm_hand×1, dancer_innerarm_hand×1, generic ZombieArm×1. New T+51 heads: generic ZombieHead g0 (Z07), ZombieFootballHead (Z08), ZombieDancerHead (Z09), ZombieBackupDancerHead scale0.84 (Z10); total generic ZombieHead count remains1 (no generic second head); old Balloon/Pogo 3+2 nodes alive.
- Existing R10 Newspaper Scene E and R10-M02 Scene F still PASS in same 71/0 runs (newspaper T head+glasses, arm override, 125 attached surprise, single-pass headless no revisit).

## Files changed (Round24)

- src/Data/GameData/actors.json — add mowerSquash to 13 normal-branch rows; fix existing type-specific image overrides.
- src/Actors/ActorInstance.cs — T head drop for Newspaper/Balloon/Pogo; source normal mower armor pre-clear.
- src/Actors/ActorSimulation.cs — PogoBreak phase restored to Dying after PogoBreak Walking.
- src/Presentation/Actors/PlantZombieActors.cs — typeSpecificMowerHead for Newspaper/Balloon/Pogo, all extras tick-driven.
- src/Dev/R164BurnReview5Probe.cs — Scene G Balloon/Pogo T + Z07-10 51-tick checks.
- tests/.../W4BurnDieNoLootBobsledR164Tests.cs — O1 Balloon/Pogo, O2 enumeration, missing implemented rows, dataOnly rows tests.
- docs (this file + SplitStar/card §20 + R10 residual note). local startup slice copied ZombieLadderHead.png from research. No commit.

## Residuals / honest boundaries

- DataOnly rows Z11, Z22, Z27..Z32 have no reanim/DamageStates implemented; the new mowerSquash gives their normal-branch overlay/lifetime/DropLoot and data-level type image definitions, but their full head/arm visuals cannot be spawned until those actor implementations exist. Z22's LadderHead image file was copied for data consistency. All implemented missing rows Z07-Z10 were dynamically verified; Z14 data+Coverage Core only (not a separate R164 window fixture).
- Pogo's DamageStates extra is reanim/Zombie_paper_glasses.png per source data evidence (same second emitter name), reproduced as-is.
- Other historical residuals (Digger aRenderOffset, normal death sound timing, complete 50-level matrix) unchanged; this round closes R11-O1/O2 enumerated normal mower data/path and preserves prior R10/R7/R9 fixes.


## Round26 r173 fixes the M12-01 follow-ups

Normal Mower now bypasses the TakeShieldDamage shield_hit cue (Z07 T exact [mower,mower_splat]); Z22 Ladder DetachShield StartWalkAnim RNG modeled; Dancer DropHead z-order actor ZIndex-1 fixed/tested. See W4_REVIEW12_MOWER_CUE_ZORDER_R173.md.
