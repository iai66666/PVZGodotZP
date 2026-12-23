# Round28 — independent review13 R13-D01 Ladder RNG + R13-M01 Snorkel mower + R13-V01/M02 Dancer z-order (r174)

- Timeline/task: w4-actor-splitstar-digger (tree-cfd2d76d909797a1); base HEAD 9c41106; working tree only, no commit.
- Review inputs: docs/INDEPENDENT_REVIEW13_DATA_R141.md (R13-D01), MECHANISM (R13-M01/M02), VISUAL (R13-V01).
- Source: Zombie.cpp 6754-6798 StartWalkAnim (PickRandomSpeed then Rand(2) always); 8859-8877 DetachShield Ladder StartWalkAnim(0) unless eating; 8923-8927 PlayDeathAnim Snorkel DieNoLoot; 8625-8651 normal MowDown + 8645-8650 overlay; 3558-3561 Dancer DropHead render order mRenderOrder-1; 651-671 Dancer/Backup aRenderOffset=8 vs default 4; 244-245/898 MakeRenderOrder; Board.cpp 477-483.

## R13-D01 — RollWalkAnimation always consumes Rand(2), including walk=null Ladder

- WalkerComponent.RollWalkAnimation: no longer returns before RNG when _walk/walk is null. It sets actor.WalkAnimation only when walk!=null, then (unless WalkVariantRollDisabled) always calls host.Rng.NextBelow(2); only assigns anim_walk2/anim_walk when walk exists. This matches source StartWalkAnim: PickRandomSpeed draw + Rand(2) draw even for the dataOnly Ladder whose port Definition.Walk is null.
- Impact check: OnSpawn only calls RollWalkAnimation when spawnWalk != null, so routed Z13/Z14 and other walk-null spawn RNG/initial walk setups are unchanged; ResumeEating calls only with resumeWalk != null; RollStopEatingForDeath returns early when ActiveWalk null; WalkVariantRollDisabled still early-returns. Only null-walk StartWalkAnim calls (Ladder mower path and analogous dataOnly pool/other callers, none routed in 1-1..4-10) gain the missing source draw.
- Core test rewritten independent: R13_D01_LadderMower_StartWalkAnimRng_IndependentTwoDrawOracle_EatingDrawsNone clones hostMower.Rng, replays NextFloatRange(0.37-0.23) then NextBelow(2) directly (no port StartWalkAnim control), asserts actual StateHash==expectedTwoHash!=oneDrawHash and Speed==0.23+rolled value; eating Z22 still hash unchanged.
- True-window R164 Scene J (both windows): Z22 dataOnly walk=null shield500/type3; cloned host RNG before mower; actual hash 17668866880123566759 == independent two-draw expected 17668866880123566759 != old one-draw hash 17668867979635194970; speed0.267 matches; ticks50 not removed, tick51 removed. (Same numeric hashes as review's independent probe.)

## R13-M01 — Snorkel immediate DieNoLoot is ordinary PlayDeathAnim only; mower enters 51-tick squash

- ActorInstance.ApplyDamage Health<=0 Snorkel special now begins `if (!mowerKill && ...)`. mowerKill = kind==Mower && Definition.MowerSquash != null. Mower normal MowDown therefore skips the PlayDeathAnim-only immediate DieNoLoot for SnorkelPhase Walking/IntoPool and reaches ActorSimulation's BeginMowerSquash; ordinary (non-Mower) lethal damage keeps the exact existing Snorkel DieNoLoot special.
- Core R13_M01_SnorkelWalkingOrIntoPool_MowerGets51TickSquash_NotImmediateDieNoLoot loops Walking and IntoPool: Mower1800 → MowerSquashStarted/Dying, !RemoveRequested, !ImmediateBodyRemoval, hp0, no T zombie_died cue; 50 Steps remain; T+51 RemoveRequested ticks51, HeadDropped+ArmDropped events1 each, zombie_died2, mowerSquash head image reanim/Zombie_snorkle_head.png + arm particles/ZombieArm.png. Control Z12 normal lethal still RemoveRequested+ImmediateBodyRemoval !MowerSquashStarted.
- True-window R164 Scene K both windows: fresh1-1 Z12 Walking at x=-17 READY mower: T squash=True/Dying/not removed/not immediate/hp0/kills+1/mower Running/no T head/arm/cue; T+50 ticks50 not removed no head/arm; T+51 removed ticks51, actual LimbParticle nodes head reanim/Zombie_snorkle_head.png (ground0) and arm particles/ZombieArm.png (ground0), zombie_died cue 0→2.

## R13-V01 / M02 — Dancer head z-order rebuilt using high-offset zombie body slot

- Source full numbers: ordinary zombie body303004 / normal limb303005; Dancer & Backup offset8 body303008; Dancer DropHead=mRenderOrder-1=303007; plants all 302000-302800 (below Dancer head). Previous Round26 Dancer actor stayed compressed slot1=row*10+1(21), so actor-1=20 fell to plant slot and below normal zombies. That was an over-fix.
- ActorRenderOrderRules: new `HighOffsetZombieSlot = 4`; `IsHighOffsetZombie` = Definition.Dancer or Definition.BackupDancer (only source offset8 types). BattleZIndex now:
  - raised squash plants = row*10+3
  - high-offset Dancer/Backup body = row*10+4 (row2=24)
  - ordinary zombie body = row*10+1 (21), plant = row*10+0 (20)
  - normal limb/head = actor+1 (ordinary head22; Backup head25; arms=actor+1=25)
- `DropHeadLimbZOffset(actor)` pure rule: Definition.Dancer != null ? -1 : +1. ApplyHeadDrop uses it; Dancer head = high-offset actor24 -1 = slot3=23. So row2 order: plant20 < ordinary body21 < ordinary head22 < Dancer head23 < Dancer/Backup body24 < Dancer/Backup arm25. Dancer head now strictly above ordinary body/head and all ordinary plants (old or later-spawned; z23>20), below its own/Backup body, and no same-z tree tie with plants. Other actor types keep prior z (only Dancer/Backup actor bases move to slot4). AshCorpseNode uses ActorRenderOrderRules.BattleZIndex(State) so Dancer ash follows body rather than hardcoded21.
- Note compressed slots3/4 are also the existing particle/dust bands; source particle layer307000 is above Dancer body303008 anyway. This compressed map satisfies the required strict peer order; fine particle/dust tie ordering remains the pre-existing compression limitation.
- Core R13_V01_M02_DancerHeadZ_AboveOrdinaryBodyHeadAndPlants_BelowOwnHighOffsetBody asserts row2 slots: ordinary body21, Dancer body24, Backup body24, ordinary head22, Dancer head23, Backup head25; Dancer head > ordinary body/head and row plant slot; Dancer head < Dancer body and Backup body.
- True-window R164 Scene G mower T+51 (both windows), after adding real P_01 old plant (x520) and real later P_01 (x400) after head: Dancer actor z24, Backup actor z24, ScreenDoor actor z21, generic Z07 head z22, Dancer head z23, Backup head z25; old/new plant z20 both; Dancer head23 > ordinary body21, generic head22, old plant20, later plant20; Dancer head23 < dancer actor24 & Backup actor24. All pass.
- True-window R164 Scene I normal lethal (both windows): ordinary Z01 body21/head22; Dancer body24/head23; old real P_01 z20; new real P_01 spawned after Dancer head z20; Dancer head23 > ordinary body21, ordinary head22, old plant20, new plant20; Dancer head23 < Dancer body24. All pass. (The new plant is spawned after head; its sibling index is not relied on because z23>20 is strict.)

## Verification (Round28)

| check | result | log |
| --- | --- | --- |
| dotnet build PVZGodotZP.csproj | 0 errors | this session |
| full Core dotnet test | **1878 passed / 0 failed** (W4Burn 36 facts) | this session |
| R164 burn review probe 4:3 | **79 PASS / 0 FAIL** exit0 | work/r164-burn-probe-43.log |
| R164 burn review probe 16:9 | **79 PASS / 0 FAIL** exit0 | work/r164-burn-probe-169.log |
| validate-data | exit0 levels=50 plants=49 zombies=33 actors=82 projectiles=8 crossIssues=0 | work/r174-validate-data.log |
| CoordinateGate / LevelIdGate | PASS 189 files / PASS 170 files | work/r174-*-gate.log |
| 1-1 selftest | exit0 passes=239 failures=0 | work/r174-selftest.log |
| capability report --check | exit0 current | work/r174-capability.log |
| save-golden | exit0 GOLDEN SAVE SUMMARY pass=30 fail=0 | work/r174-save-golden.log |

## Files changed (Round28)

- src/Actors/WalkerComponent.cs — RollWalkAnimation always draws Rand(2) for walk=null when not roll-disabled.
- src/Actors/ActorInstance.cs — Snorkel immediate DieNoLoot gated !mowerKill.
- src/Actors/ActorRenderOrderRules.cs — HighOffsetZombieSlot4 for Dancer/Backup bodies + DropHeadLimbZOffset pure rule.
- src/Presentation/Actors/PlantZombieActors.cs — ApplyHeadDrop uses pure offset; AshCorpse z follows BattleZIndex.
- src/Dev/R164BurnReview5Probe.cs — Scene G plant ordering + Scenes I (normal-death z with old/new plants), J (Ladder independent RNG), K (Snorkel mower).
- tests/.../W4BurnDieNoLootBobsledR164Tests.cs — independent Ladder RNG oracle; Snorkel Walking/IntoPool mower + normal control; Dancer z slot order.
- docs (this file + SplitStar/card §22 + prior residual note). No commit.

## Residuals

- Z22 Ladder and other dataOnly actors still lack full reanim/DamageStates visual implementation; R13-D01 is fixed at RNG/model+Core+true-window RNG level.
- Dancer head uses pure compressed slot3/4 overlay; other high-offset/source sublayer nuances (e.g. Digger offset7) remain existing compressed-layer residuals; particle/dust layers sharing numeric slots3/4 rely on existing ordering.
- Other pre-existing residuals unchanged.


## Round30 supersedes the Round28 z/R13-T1 boundaries

RowBandZ stride100 expansion replaces the slot3/4/5 Dancer scheme; Dancer body13/head12/arm14 below hit45/projectile50/mower60/particle70; Backup ordinary. R14-T1 IntoPool Core fixture corrected to puff. See W4_REVIEW14_ROWZ_EXPANSION_R30.md.
