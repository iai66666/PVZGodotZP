# Round9 — independent review4 R4-01 / R4-02 / R4-03 fixes

- Timeline/task: w4-actor-splitstar-digger (tree-cfd2d76d909797a1); base HEAD a990d3d; working tree only, no commit.
- Review input: docs/INDEPENDENT_REVIEW4_MECHANISM_R141.md (§3.1 R4-01, §3.2 R4-02, §3.3 R4-03).
- Evidence source: PvZ-Portable Zombie.cpp 8668-8730 (ApplyBurn branches), 4302-4309/4332-4335 (UpdateBurn/Update dispatch), 7426-7449 (DieNoLoot), 7484-7524 (StopZombieSound), 4081-4154 (UpdateZombieWalking/IsWalkingBackwards for bobsled), 7333-7360 (BobsledDie), 9624-9631 (IsDeadOrDying includes BURNED). No [O] binary re-check claimed.

## R4-01 — ApplyBurn !mHasHead / Yeti 300-tick PHASE_ZOMBIE_BURNED branch

### Implementation
- New live-state fields on ActorInstance: `IsBurnedPhase`, `BurnedPhaseCounter` (reset in Initialize). `IsAlive` is false while IsBurnedPhase (source IsDeadOrDying includes PHASE_ZOMBIE_BURNED); `ShowsGroundShadow` keeps the burned body shadow; `ActorInstance.DieWithLoot` accepts IsBurnedPhase like IsBobsledBurned so UpdateBurn can call it at zero.
- ActorSimulation.ApplyBurn: after the immediate-phase/DieWithLoot branch and the Flying-Balloon branch, new branch for `actor.HeadDropped || actor.Definition.Yeti is not null` (unported Bungee/Zombotany noted in comments):
  - `BeginBurnedPhase`: IsBurnedPhase=true, BurnedPhaseCounter=300, JustGotShotCounter=0, freeze movement ownership (WalkBlocked/ComponentOwnsWalk/WalkDeltaX=0), RequestZombieLoot at transition.
  - Does NOT call ActorInstance.ApplyBurn (no AshDeathStarted, no Health=0, no Phase=Dead, no RemoveRequested), does NOT roll `RandRangeFloat(RateMin,RateMax)` / does not touch AshRateFactor, does NOT report AshDeath. Only the normal Damaged event (profile.Damage/flags) is reported, as the existing Flying branch.
  - DropLoot at transition is the source DropLoot; sticky via actor.DroppedLoot. For a head-threshold-drop zombie, RequestZombieLoot was already made at the 1/3 HeadThreshold (source UpdateDamageStates 3925), so no second request occurs; Yeti gets its one AshDeath-reason request at the transition.
- ActorSimulation.Step: after the existing IsBobsledBurned dispatch and before the ordinary !IsAlive StepDeath branch, `IsBurnedPhase` dispatches `StepBurnedPhase`: decrement BurnedPhaseCounter each 100 Hz tick; at zero call `DieWithLoot(actor,host)`. No component/walking/groan/animation tick runs while BURNED. DieWithLoot's existing sticky loot does not request again; RemoveRequested/host Died happen at the 300th tick, not at ApplyBurn.
- Presentation: ZombieActor.OnSimulationTick returns immediately for State.IsBurnedPhase (SetAnimRate(0)-equivalent hold of tick-driven body/limb/propeller cursors). No charred corpse is created and no true-window claim is made (assignment: Core only).

### Core evidence (tests/PVZGodotZP.Core.Tests/W4BurnDieNoLootBobsledR164Tests.cs)
- `Burn_HeadDroppedZombie_Enters300TickBurnedPhase_NoAshCharredOrRateRng_ThenDieWithLoot`: Z_01 ApplyDamage(200) → HeadDropped, Health70, IsAlive true, single HeadThreshold loot request; ApplyBurn → IsBurnedPhase true, counter300, health70, IsAlive false, RemoveRequested false, AshDeathStarted false, AshRateFactor unchanged, shared Rng.StateHash unchanged, Damaged present, no AshDeath, no Died. 299 steps: no removal, counter 299..1, health70, RNG unchanged, no Died. 300th: RemoveRequested true, counter0, still one loot request (HeadThreshold only), one Died, Rng unchanged, no AshDeath.
- `Burn_Yeti_EntersSame300TickBurnedPhase_NoHeadNeeded_ThenDieWithLoot`: Z_20 HeadDropped false → ApplyBurn → IsBurnedPhase true/counter300/Health1350/!IsAlive/!RemoveRequested/AshDeathStarted false/RNG unchanged, one loot (AshDeath); 299 steps no removal + RNG unchanged; 300th removes, one Died, no AshDeath, still one loot.

## R4-02 — DieNoLoot also runs StopZombieSound and BobsledDie

- ActorSimulation.DieNoLoot now mirrors source 7426-7449 order: pre-mDead `StopZombieSoundAtDieNoLoot` → `actor.DieWithLoot()` → `KillBobsledTeamNoLoot` → Died event. It still never calls RequestZombieLoot (no loot request/RNG/mKilledYeti diamonds).
- `StopZombieSoundAtDieNoLoot` is the shared source-equivalent:
  - Dancer / BackupDancer (Definition.Dancer or Definition.BackupDancer): scans host.ZombieInstances for another non-preview, non-removed, headed, IsAlive Dancer/Backup; if none, host.StopCue("dancer") (source FOLEY_DANCER group scan 7486-7508; current actor still counts while DieNoLoot runs before mDead, exactly like source).
  - JackInTheBoxComponent.StopSongIfPlaying + DiggerComponent.StopSoundIfPlaying stop their playing songs/cues when their flags are active.
- Static DieWithLoot (which source defines as DieNoLoot(); DropLoot()) also now routes through the same stop helper before actor.DieWithLoot; BobsledDie remains after. No extra loot path changed.
- Core:
  - `DieNoLoot_BoardEdge_MindControlledDigger_StopsDiggerSong_NoLootRequestOrRng`: Z_18 at x849.9 TUNNELING has SongPlaying true; StartMindControlled + one tick crosses X>850 → RemoveRequested, !IsAlive, Digger SongPlaying false, StopCues contains foley_digger, LootRequests empty, RNG hash unchanged.
  - `DieNoLoot_BoardEdge_MindControlledJack_StopsJackSong_NoLootRequestOrRng`: Z_16 first tick starts song; MC + gait steps until board edge → RemoveRequested, Jack SongPlaying false, StopCues contains jackinthebox, no loot/RNG change.
  - `DieNoLoot_BoardEdge_MindControlledBobsled_KillsWholeTeam_NoLootOrRng`: MC sled team near edge → board edge DieNoLoot kills leader and all 3 followers via BobsledDie without any LootRequests/RNG change; 4 Died events.
  - Dancer group branch is implemented source-equivalent but not separately dynamically asserted (low reachability; noted honestly).

## R4-03 — mind-controlled bobsled-with-sled moves right

- BobsledComponent.MoveAndIce (sliding/boarding/ensure ice damage movement) and TickCrashing (sled still exists while counter >0) now both use `direction = ZombieAttackRules.IsWalkingBackwards(actor) ? -1f : 1f` and `actor.X -= actor.Speed * direction` / `WalkDeltaX = -actor.Speed * direction`. Under MindControlled true (first line of source IsWalkingBackwards 5081-5109; source UpdateZombieWalking 4147-4154) this is X += speed for every sled member. No other actor.X movement in BobsledComponent.
- Core:
  - `Bobsled_MindControlled_MovesRightWhileSlidingAndCrashing`: Z_14 team of 4 spawned at X=600; all StartMindControlled → IsWalkingBackwards true; sliding tick moves every member X right while BobsledState Sliding; leader.HelmetHealth=0 → next team tick enters BobsledState Crashing for all and every member still moves X right.
  - The board-edge team test above also exercises the fixed MC sliding movement into DieNoLoot/BobsledDie without loot.

## Round8 regression confirmation

- Grep-checked old fixes still in tree after concurrent work: ActorSimulation board edge uses IsWalkingBackwards + MindControlledBoardExitX; WalkerComponent both sites use IsWalkingBackwards(actor); World4Digger has dying HasObject branch + TUNNELING attachment; PlantZombieActors has Digger rising clip + non-dancer mirror predicate + new IsBurnedPhase visual guard; Bobsled direction lines; earlier Z_18 shadow data untouched. Round8 probe files not rerun this round (Core-only assignment); W4SplitStarDiggerR150Tests 21 and W4YetiReplayR160Tests 10 still pass inside full Core.

## Verification (Round9, current shared tree)

| check | result | log |
| --- | --- | --- |
| dotnet build PVZGodotZP.csproj | 0 errors | this session |
| new class W4BurnDieNoLootBobsledR164Tests | **6 passed / 0 failed** | this session |
| full Core dotnet test | **1846 passed / 0 failed** (includes concurrent other-agent tests; preview suite was transiently red while another agent edited levels and is green again at this final run) | this session |
| validate-data | exit0 LEVELS OK levels=50 plants=49 zombies=33 projectiles=8 crossIssues=0 | work/r164-validate-data.log |
| CoordinateGate | exit0 PASS 187 files scanned | work/r164-coordinate-gate.log |
| LevelIdGate | exit0 PASS 168 files scanned | work/r164-levelid-gate.log |
| 1-1 selftest | exit0 passes=239 failures=0 | work/r164-selftest.log |

## Remaining honest residuals

- No real-window probe / actual UI fire interaction was added or run for R4-01..03 this round (as assigned: Core/harness only). R4-01 is asserted by direct ApplyBurn harness, not Cherry Bomb AreaDamage through LevelScene.
- Prior known residuals remain: Digger aRenderOffset=7 row render compression; Zombie_surprise world-position equivalent; DIGGER_TUNNEL dust pixel mask unverified; existing normal-death sound stopping timing (StepDeath stops Digger/Jack at the first dying tick while source StopZombieSound runs at the death fade tail) not changed here; Dancer group StopZombieSound branch not dynamically tested; unported Bungee/Zombotany branch conditions noted only.
- Other agents' concurrent changes (RAKE/Wave/preview/etc.) are outside this task's diff and were not touched.
