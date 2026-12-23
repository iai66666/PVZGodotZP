# Round20 — independent review9 R9-V/R9-V2/R9-M01 fixes (r170)

- Timeline/task: w4-actor-splitstar-digger (tree-cfd2d76d909797a1); base HEAD 49b9a1d; working tree only, no commit.
- Review inputs: docs/INDEPENDENT_REVIEW9_VISUAL_R141.md (R9-V/R9-V2), docs/INDEPENDENT_REVIEW9_MECHANISM_R141.md (R9-M01).
- Source: Zombie.cpp 8956 PlayDeathAnim first calls AttachmentReanimTypeDie(mAttachmentID, REANIM_ZOMBIE_SURPRISE); 7586-7590 DropShield(NEWSPAPER) creates attached surprise; 7988-8003 shield then body same TakeDamage; 8607-8616 MowDown Puff DieWithLoot; ordinary MowDown 8625-8651 adds LawnMoweredZombie overlay (51 ticks) and only UpdateMowered DieNoLoot finishes; LawnMower.cpp 209-236 single zombie pass.

## R9-V — PlayDeathAnim death-start kills existing attached surprise immediately

- New IActorHost default method `void AttachmentReanimTypeDie(long actorHandle, string reanimName) { }` (no-op for bare/test hosts; not an ActorSceneEvent, so golden event stream unchanged).
- ActorInstance.BeginDeath: after the DeathStarted/MowerSquashStarted/RemoveRequested guard and before StopEating/DropShield/death animation setup calls `host.AttachmentReanimTypeDie(Handle, "Zombie_surprise")` — source PlayDeathAnim 8956 first action.
- ActorSceneBridge.AttachmentReanimTypeDie looks up live actor by handle and calls new Actor.KillAttachedOneShotReanim(reanimName): walks Actor._attachedOneShots, matches OneShotReanimEffect.ReanimName (new Configure property) by type/name, calls new OneShotReanimEffect.ReanimationDie() and removes from tracking. Ordinary AddReanimation one-shots are not in _attachedOneShots and are untouched.
- OneShotReanimEffect.ReanimationDie: Visible=false; GetParent().RemoveChild(this) immediately (so the scene-tree node count is already zero at the death call before frame end); QueueFree. _Process also returns if queued/not inside tree. Source ReanimationDie mDead + DrawRenderGroup return equivalent; no remaining draw.
- Ordering: death-start kill runs before PlayDeathAnim's later DropShield(1U). If a still-intact shield is dropped at death, DropShieldAtDeath may then legitimately create one NEW attached surprise; old ones are already gone. If shield was already broken, no new one is made.
- True window R164 both windows (Scene E fresh, Z_06 x1500 row4): normal shield break → surprise goes 0→1, after 12 ticks cursor=1.344 parts=1 → ordinary lethal damage → at the death call node count baselines 1→0 immediately, old node queued/invalid (tree removed), no new surprise nodes; after frames old invalid; over next 12 dying ticks count stays0 and actor Phase=Dying.

## R9-V2 — same-hit HitsShieldAndBody shield-break + death is zero-frame

- ActorSimulation.ApplyDamage newspaperRip && ShieldHealth<=0 block now calls ReportNewspaperSurprise only when:
  `!died || (kind == DamageKind.Mower && actor.Definition.MowerSquash is not null)`.
  - Ordinary lethal (including HitsShieldAndBody 150 on 1 HP + 150 shield): actor.ApplyDamage already returned died=true, so the transient new surprise is NOT emitted. RIP cue and shield depleted particle remain, then BeginDeath cleanup removes any older attached surprise. Source creates in TakeShieldDamage and kills in the same PlayDeathAnim stack → zero visible frames.
  - DamageKind.Mower with mowerSquash data is ordinary 51-tick MowDown: source DropShield(0) creates the surprise before LawnMoweredZombie overlay; there is no PlayDeathAnim until UpdateMowered finishes, so the new surprise is emitted and stays attached for the squash, then dies with the actor at removal.
- Core R20_LethalHitsShieldAndBody_SameStackDie_NoVisibleSurprise: Z_06 1HP/150shield, HitsShieldAndBody 150 → Dying, hp0, shield0/type0, rip cue present, exactly one AttachmentReanimTypeDie(handle, "Zombie_surprise") call, no OneShotReanim events.
- True window R164 both: fixture hp1 shield150 → one lethal HitsShieldAndBody150 → Dying/hp0/shield0/type0, surprise nodes baseline at death tick (0 new), rip cue kept; 12 dying ticks later still baseline (no hidden 125-tick node).

## R9-M01 — Z_06 mowerSquash data + same-tick single dispatch (51-tick LawnMoweredZombie)

- Data: src/Data/GameData/actors.json Z_06 now has mowerSquash copied exactly from Z_01's existing generic LawnMoweredZombie payload (all generic zombies share the same frames; evidence points to EN 1.0.0.1051 compiled/reanim/LawnMoweredZombie.reanim.compiled 205 B + research out/reanim_all/LawnMoweredZombie.json, verified present; startup-slice textures needed by headParticle/armParticle already exist). Fields: rateFps 8, updateTicks 101, durationTicks 51, 8 frames, headParticle/armParticle, source evidence. No new binary asset needed.
- Mowers.AdvanceMowerCombat: remembers the READY-triggered target handle (hasReadiedTarget/readiedHandle); the same tick's Running pass skips that handle outright, in addition to the existing snapshot.MowerSquashStarted skip. Source LawnMower::Update walks the zombie list once; this prevents same-tick second MowZombie dispatch even before a cache refresh.
- Core R20_Z06_HasGenericMowerSquash_51TicksOnce_WithVisibleSurpriseUntilEnd: Z_06 Definition.MowerSquash fields/8 frames match Z_01; ApplyDamage(1800, Mower) with full shield → BeginMowerSquash true, Dying, not removed, hp0/shield0/type0, attached surprise event, no death-start cleanup; 50 Steps remain non-removed with MowerSquashTicks 1..50; 51st Step removes, ticks51, updates101.
- True window R164 both (Scene E fresh 1-1, full hp/shield Z_06 at x=-17 in READY row2): after one Step → MowerSquashStarted=true, Phase=Dying, RemoveRequested=false, ImmediateBodyRemoval=false, hp0/shield0/0, MowerKills exactly +1 (not +2), Puff nodes=0, attached surprise raw at (state.X-11,state.Y). After 50 more ticks still squashed/ticks50, surprise alive/(1 attached); 51st tick removed PhaseDead ticks51, kills still +1, surprise freed with actor (0 nodes).

## Verification (Round20)

| check | result | log |
| --- | --- | --- |
| dotnet build PVZGodotZP.csproj | 0 errors | this session |
| full Core dotnet test | **1867 passed / 0 failed** (W4Burn 25 facts; old ZombieCriticalDeath Z_06 null-mowerSquash expectation updated to NotNull with R9-M01 evidence) | this session |
| R164 burn review probe 4:3 800x600 | **63 PASS / 0 FAIL** exit0 | work/r164-burn-probe-43.log |
| R164 burn review probe 16:9 1280x720(visible1066x600) | **63 PASS / 0 FAIL** exit0 | work/r164-burn-probe-169.log |
| validate-data | exit0 LEVELS OK levels=50 plants=49 zombies=33 actors=82 projectiles=8 crossIssues=0 | work/r170-validate-data.log |
| CoordinateGate | exit0 PASS 189 files scanned | work/r170-coordinate-gate.log |
| LevelIdGate | exit0 PASS 170 files scanned | work/r170-levelid-gate.log |
| 1-1 selftest | exit0 passes=239 failures=0 | work/r170-selftest.log |
| capability report --check | exit0 current | work/r170-capability.log |
| save-golden (headless) | exit0, GOLDEN SAVE SUMMARY **pass=30 fail=0** | work/r170-save-golden.log |

## Files changed (Round20)

- src/Actors/IActorHost.cs — default AttachmentReanimTypeDie hook.
- src/Actors/ActorInstance.cs — BeginDeath invokes AttachmentReanimTypeDie at PlayDeathAnim start.
- src/Actors/ActorSimulation.cs — lethal shield-break surprise suppression except MowerSquash path; death DropShieldAtDeath new surprise ordering unchanged.
- src/Presentation/Reanim/OneShotReanimEffect.cs — ReanimName, immediate ReanimationDie (hide/remove/queuefree).
- src/Presentation/Actors/Actor.cs — KillAttachedOneShotReanim type-selective kill, ordinary one-shots unaffected.
- src/Level/ActorSceneBridge.cs — implements nontracked AttachmentReanimTypeDie → actor kill.
- src/Level/LevelRuntime.Mowers.cs — READY target same-tick single-dispatch skip in Running pass.
- src/Data/GameData/actors.json — Z_06 generic mowerSquash data (source verified copy).
- src/Dev/R164BurnReview5Probe.cs — Scene E R9-V/R9-V2/R9-M01 true-window checks.
- tests/.../W4BurnDieNoLootBobsledR164Tests.cs — 3 new facts + TestHost AttachmentReanimTypeDie recorder.
- tests/.../ZombieCriticalDeathTests.cs — Z_06 now expects MowerSquash NotNull (old fallback expectation updated with source evidence).
- docs (this file + SplitStar/card/R19 residual superseded note). No commit.

## Residuals

- The task scoped mowerSquash to Z_06. Other previously missing zombie rows (screen door/football/dancer/backup/ducky/ladder/etc.) retain their existing documented fallback and were not expanded in this round; each would need the same source-generic overlay only if their source path requires it.
- R9-V death-start cleanup is specifically for attached REANIM_ZOMBIE_SURPRISE (source 8956 type filter), not all attachment reanim types. Other one-shot additions (Digger dirt/surprise, Puff) remain non-attached and are unaffected.
- Preexisting residuals outside this round remain (e.g. Digger aRenderOffset=7, normal-death sound stop timing).


## Round22 r171 supersedes the R9-M01 generic-squash limitation above

Z_06 ordinary READY mower now uses newspaper-specific DropHead at T (DamageStates head + glasses extras, limbs_pop) and at T+51 only MOWERED arm with newspaper lower-arm image override. Mower loop is single ordered pass (R10-M02). Full R10 fixes in docs/W4_REVIEW10_NEWSPAPER_MOWER_R171.md.
