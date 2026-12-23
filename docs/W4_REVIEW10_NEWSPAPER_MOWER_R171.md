# Round22 — independent review10 R10-M01/D1/V1 newspaper MowDown + R10-M02 mower single pass (r171)

- Timeline/task: w4-actor-splitstar-digger (tree-cfd2d76d909797a1); base HEAD 673e5fe; working tree only, no commit.
- Review inputs: docs/INDEPENDENT_REVIEW10_MECHANISM_R141.md (R10-M01/R10-M02), VISUAL (R10-V1), DATA (R10-D1).
- Source: Zombie.cpp 8625-8651 ordinary MowDown DropShield(0)/DropHelm(0), NEWSPAPER||BALLOON DropHead(0) at T before LawnMoweredZombie overlay; DropHead 3549-3565 NEWSPAPER override PARTICLE_ZOMBIE_NEWSPAPER_HEAD + glasses extra; DropArm 3831-3848 MOWERED arm params + NEWSPAPER OverrideImage(IMAGE_REANIM_ZOMBIE_PAPER_LEFTARM_LOWER); UpdateMowered 9293-9301 T+51 DropHead(0) now no-op then DropArm(0)+DieWithLoot; LawnMower.cpp 208-236 one ordered zombie loop.

## R10-M01 / D1 / V1 — Z_06 newspaper MowDown type-specific head at T and arm only at T+51

- ActorInstance.BeginMowerSquash (T): for Definition.Newspaper (if head still present) sets HeadDropped=true, HeadDropPending=true, HeadDropParticleRequested=true BEFORE the overlay/Phase=Dying. Other mower rows untouched. At T+51 CompleteMowerSquash sees HeadDropped already true and only sets ArmDropped/ArmDropPending/ArmDropParticleRequested.
- ActorSimulation.ApplyDamage mowerSquash branch (the mower hit occurs after this tick's actor Step, so pending cannot wait for next Step): right after BeginMowerSquash consumes HeadDropPending and reports ActorEventType.HeadDropped + plays DamageStates.SoundCue ("zombie_died" -> limbs_pop.ogg) on T (Pogo break kept for pogo). T+51 Step then only consumes ArmDropPending → ArmDropped event + second limbs_pop cue. So cue sequence T=1, T+51=1 more (total2).
- Presentation ApplyHeadDrop: when mowerDrop && Definition.Newspaper, use damageStates.HeadParticle (real newspaper head: particles/ZombieHead.png, groundOffsetY90, angle150..185, launch3.3) and ALSO spawn HeadParticleExtras (reanim/Zombie_paper_glasses.png, groundOffset90, launch5.0) with tickDriven=true; NOT MowerSquash.HeadParticle. Non-newspaper mower rows keep old single MowerSquash head contract; normal non-mower DropHead behavior unchanged.
- Presentation ApplyArmDrop: mowerDrop && Newspaper keeps particle = MowerSquash.ArmParticle (MOWERED params groundOffset0, angle190..220, spinAngle -90, emitterOffsetX30, duration60) but passes imageOverride = damageStates.ArmParticle.Image (reanim/Zombie_paper_leftarm_lower.png). SpawnLimbParticle uses new LimbParticleDefinition.WithImage shallow clone so LimbParticleState.Definition.Image and loaded texture both report the override; all emitter fields remain MOWERED. Non-newspaper generic mower arm still particles/ZombieArm.png.
- Static-risk RNG (review §3.1 UNVERIFIED): newspaperRip StopEating roll now allows `wasEatingBeforeShieldDrop && (actor.IsAlive || mowerSquashWillStart)`, so an eating full-shield Z_06 mower hit consumes the source PickRandomSpeed + Rand(2) shared RNG draws even though actor already Dying/BeginDeath bypassed. Core R10_M01_Z06_MowerSquash_WhileEatingNewspaperRollsStopEatingRngTwice compares eating vs walking control (eating hash changes, walking stays neutral).
- Core R10_M01_D1_Z06_MowDown_HeadImmediatelyAtT_ThenArmOnlyAtT51_WithNewspaperData verifies DamageStates head ground90/angle150, one glasses extra image, newspaper arm data image, generic MowerSquash.ArmParticle params; ApplyDamage(1800,Mower) → HeadDropped true/ArmDropped false/HeadDropPending false/HeadDropParticleRequested true, 1 HeadDropped event, 0 ArmDropped, 1 zombie_died cue; 50 Steps no arm/head changes; Step51 → ArmDropped true, HeadDropped remains1 event, ArmDropped1, zombie_died total2.
- True-window R164 Scene E both windows (fresh 1-1 READY row2, full Z_06 x=-17):
  - T: HeadDropped=True, ArmDropped=False, HeadDropPending=False, zombie_died cue 0→1; LimbParticle_anim_head1 image particles/ZombieHead.png ground90 angle150; LimbParticle_anim_head1_extra0 image reanim/Zombie_paper_glasses.png ground90; zero arm/generic arm nodes.
  - T+50: both head particles alive, no arm node, ArmDropped false, HeadDropped true.
  - T+51: exactly one new arm node LimbParticle_Zombie_paper_leftarm_lower image reanim/Zombie_paper_leftarm_lower.png ground0 angle190 spinAng-90 emitX30; genericArm=0; head90 count still1, glasses count still1 old head/glasses alive; no second head; zombie_died cue 0→1→2; armDropped true.
- Data: Z_06 actors.json already carries the source DamageStates newspaper head/extras/arm image and shared LawnMoweredZombie mowerSquash from Round20; no further data change this round; other mowerSquash rows' payload unchanged.

## R10-M02 — mower READY/Running two-pass rewritten as source single ordered pass

- LevelRuntime.Mowers.AdvanceMowerCombat: replaced separate READY pass (break on first trigger) + Running pass restarting from snapshot[0] with ONE ordered foreach over combat.SnapshotActors():
  - only Idle or Running mowers enter (Hidden/Intro/Finished skip; this guard also fixed a self-test regression where a spent Finished row mower fell into the non-Idle branch).
  - while mower.Phase==Idle: skip HeadDropped/Bungee/MOWERED/non-overlap (READY gates); first later overlap StartMower + chomp25 + MowZombie; continue to next entry with mower.Phase==Running.
  - remaining entries use Running/TRIGGERED semantics (chomp50 + MowZombie if overlap; sticky MowerSquashStarted skips). Entries already advanced past before the first trigger are never revisited this tick (no rescan).
  - after the pass, RunTicks++ and existing movement/chomp curve only if phase Running.
- This supersedes R20's readiedHandle skip: exact source single loop, so earlier READY-skipped headless cannot be hit same tick, later same-tick multiple kills remain source-correct, and the next tick Running pass can still hit the earlier headless normally.
- True-window R164 Scene F both windows (fresh 1-1, actual snapshot order early=0 headless hp70 healthy? headless / late=1 healthy at same overlap): one Step → early alive/HeadDropped/PhaseWalking/not squash/not removed; late MowerSquashStarted PhaseDying; MowerKills 0→1; mower Running. Next Step → early gets squash normally, kills 1→2. (Fixture chooses earlier handle dynamically from actual SnapshotActors order because dictionary enumeration is not spawn-call order.)

## Verification (Round22)

| check | result | log |
| --- | --- | --- |
| dotnet build PVZGodotZP.csproj | 0 errors | this session |
| full Core dotnet test | **1869 passed / 0 failed** (W4Burn 27 facts) | this session |
| R164 burn review probe 4:3 800x600 | **68 PASS / 0 FAIL** exit0 | work/r164-burn-probe-43.log |
| R164 burn review probe 16:9 1280x720(visible1066x600) | **68 PASS / 0 FAIL** exit0 | work/r164-burn-probe-169.log |
| validate-data | exit0 LEVELS OK levels=50 plants=49 zombies=33 actors=82 projectiles=8 crossIssues=0 | work/r171-validate-data.log |
| CoordinateGate | exit0 PASS 189 files scanned | work/r171-coordinate-gate.log |
| LevelIdGate | exit0 PASS 170 files scanned | work/r171-levelid-gate.log |
| 1-1 selftest | exit0 passes=239 failures=0 | work/r171-selftest.log |
| capability report --check | exit0 current | work/r171-capability.log |
| save-golden (headless) | exit0 GOLDEN SAVE SUMMARY pass=30 fail=0 | work/r171-save-golden.log |

Note: first selftest after the single-pass rewrite failed 238/1 because Idle/Running guard was missing (Finished mower treated as Running); added `if (mower.Phase is not (Idle or Running)) continue` and fresh rerun is 239/0. No golden/save events added for the head cleanup (no new ActorEventType; HeadDropped existing event only on mower squash path).

## Files changed (Round22)

- src/Actors/ActorInstance.cs — BeginMowerSquash newspaper T head drop state.
- src/Actors/ActorSimulation.cs — mowerSquash T HeadDropped event/cue consumption; mowerSquashWillStart for StopEating RNG & shield surprise; newspaper lethal path unchanged.
- src/Actors/ActorDefinitions.cs — LimbParticleDefinition.WithImage shallow clone.
- src/Presentation/Actors/PlantZombieActors.cs — newspaper mower DropHead uses DamageStates head + glasses extras; MOWERED arm image override via cloned spec; SpawnLimbParticle imageOverride.
- src/Level/LevelRuntime.Mowers.cs — source single ordered READY→Running pass + phase guard (R10-M02).
- src/Dev/R164BurnReview5Probe.cs — R10 T/T+50/T+51 newspaper particle/cue assertions + Scene F single-pass probe.
- tests/.../W4BurnDieNoLootBobsledR164Tests.cs — R10 M01/D1 + RNG facts.
- docs (this file + SplitStar/card §19 + R20 residual note). No commit.

## Residuals

- R10-M01 newspaper-specific DropHead/particle override fixed only for NEWSPAPER; source also calls DropHead(0) for BALLOON/POGO at ordinary MowDown start; existing other-row mowerSquash payloads were not reworked this round (out of scope).
- Other previously missing mowerSquash zombie rows remain existing fallback (not expanded).
- Only one mower arm/head/particle path was tested; no full 50-level pixel matrix this round (existing residuals unchanged).


## Round24 r172 supersedes the R11-O1/O2 residuals above

Balloon/Pogo now do T DropHead with own ds head+extras; all normal-branch types have source LawnMoweredZombie mowerSquash data and armor pre-clear; complete 23-row enumeration documented in docs/W4_REVIEW11_ALLTYPE_MOWER_R172.md.
