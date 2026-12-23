# Round11 — independent review5 R5-01/R5-02/R5-03 + R5-V1/V2/V3 burn fixes

- Timeline/task: w4-actor-splitstar-digger (tree-cfd2d76d909797a1); base HEAD 9cfb5fb; working tree only, no commit.
- Review inputs: docs/INDEPENDENT_REVIEW5_MECHANISM_R141.md §3.1-3.3; docs/INDEPENDENT_REVIEW5_VISUAL_R141.md §2 R5-V1/V2/V3.
- Source: PvZ-Portable Zombie.cpp 8670/8694-8730 (ApplyBurn gates + immediate table + BURNED branch), 4302-4309/4315/4332-4335 (UpdateBurn/Age), 7977-7980 (TakeDamage rejects IsDeadOrDying), 5684-5689/5757-5762 (BURNED black body/shield), 7426-7449 (DieNoLoot), 8586-8616 (MowDown puff branch), 9298-9335 (HasShadow), 9624-9631 (IsDeadOrDying includes BURNED), 8088-8101 (EffectedByDamage Dying bit). No [O] binary claim.

## R5-01 — flying balloon uses the shared PHASE_ZOMBIE_BURNED state

- ActorSimulation.BeginFlyingBalloonBurn now sets IsBurnedPhase=true and BurnedPhaseCounter=BurnTicks (300) in addition to State=BalloonComponent.StateBurned/StateTimer=300/Flying=false. ActorSimulation.Step dispatches IsBurnedPhase before IsAlive/Death so the shared StepBurnedPhase owns countdown (also decrements StateTimer for balloon compatibility and increments AgeTicks). IsAlive is therefore false (source IsDeadOrDying includes BURNED). ActorInstance.DieWithLoot accepts IsBurnedPhase; StepBurnedPhase calls it at 0.
- ActorSimulation.ApplyDamage now returns immediately for !IsAlive after the explicit Burn-flag route (source TakeDamage 7977-7980 rejects IsDeadOrDying before shields/flash/Damaged event); a second ApplyBurn returns immediately because ApplyBurn rejects IsBurnedPhase and BobsledBurned at the top. No charred/AshDeath/rate RNG/removal on either.
- Existing W4BloverBalloonR147Tests Balloon_IceOnlyChills_FlyingBurnIs300TicksThenDieWithLoot updated to new correct semantics (IsBurnedPhase, IsAlive=false, counter 300..1, final removal).
- Core new R5_01_BurningBalloon_IsBurnedPhase_ImmuneToDamageAndReburn_ThenDieAt300: ApplyBurn -> state Burned/timer300/counter300/Flying=false/IsAlive=false/Health270/RNG unchanged/one loot/no AshDeath; normal damage returns false, no hp/event change; AgeTicks+1 on one tick; second ApplyBurn false with no RNG/event/state change; 299+1 ticks then counter0/RemoveRequested/age+300/still one loot, one Died, no AshDeath.
- True window: R164 probe both windows: burning balloon body visible opaque black, IsAlive=false, damage/re-burn false, HP unchanged, counter stays300 until stepped off the direct harness path.

## R5-02 — DYING reaches ApplyBurn/Cherry/Jalapeno/Mower

- ActorSimulation.ApplyBurn top gate is now source 8670: rejects non-zombie, RemoveRequested, Phase Dead, IsBurnedPhase, IsBobsledBurned, AshDeathStarted; allows Phase Dying (only exceptions to IsAlive gate). It rejects !IsAlive otherwise. Immediate table ApplyBurnDiesImmediately (now also MowerSquashStarted) is checked BEFORE bobsled-team branch, so a DYING sled member goes DieWithLoot/BobsledDie not BobsledBurn. Dying -> DieWithLoot immediately, no charred/no rate RNG/no AshDeath.
- ActorInstance.DieWithLoot accepts Phase Dying (in addition to IsBobsledBurned/IsBurnedPhase); static ActorSimulation.DieWithLoot and DieNoLoot preconditions accept Phase Dying and reject RemoveRequested. Normal ActorSimulation.ApplyDamage (non-Burn) still rejects all !IsAlive via source TakeDamage 7979 (early return before any event). So stale death animation cannot be damaged, but the explicit burn immediate table works.
- New pure gate CombatEligibility.CanReceiveAreaDamage(isZombie,isAlive,actorPhase,rangeFlags): isZombie && phase!=Dead && (isAlive || rangeFlags has Dying). ActorSceneBridge.ApplyAreaDamage and RowBurnRequest use it instead of snapshot.IsAlive; flags 127 (Cherry/Jalapeno/Doom/Cob) carry Dying, so dying/burned targets are passed to ApplyBurn (burning then returns false; dying then DieWithLoot). Ground-only masks without Dying still exclude dying (Core gate test).
- RowBurnRequest now calls state.RemoveColdEffects() (clears IceTrapTicks AND ChilledTicks, source BurnRow 4237) instead of only ChilledTicks=0; its second live check allows Phase Dying/burned non-Dead.
- Mower: LevelRuntime.Mowers.MowerOverlapsZombie now excludes Phase Dead/MowerSquashStarted only (not !IsAlive); source running mower EffectedByDamage(127 includes Dying) reaches Dying and burning bodies. MowZombie regular branch: if snapshot.IsAlive is false (Dying or burned, not Dead), it takes the MowDown 8586-8616 puff branch: emits source Puff reanim (Puff|anim_puff|12 at snapshot.X-73,Y-56, z row*10+2) then KillActorWithLoot immediate (no MowerSquash overlay; DropLoot via DieWithLoot). Pool cleaner path also reaches them now that DieWithLoot accepts Dying/burned.
- Core new tests: R5_02_Burn_Dying_ImmediateDieWithLoot_NoCharredOrRateRng_AndNormalDamageStillRejectsDying; R5_02_AreaTargetGate_AllowsDyingAndBurnedOnlyWithDyingRangeBit_DeadAlwaysExcluded.
- True window R164 probe both windows: real bridge ApplyAreaDamage(Burn, All) on staged Phase Dying -> hits1, RemoveRequested/Phase Dead/ImmediateBodyRemoval, no IsBurnedPhase/AshDeath; real RowBurnRequest(All) on dying with Chilled150/IceTrap80 -> hits1, both counters0, RemoveRequested/Dead; running mower on real 1-1 hits (a) DYING Z_01 -> puff kill kills+1, RemoveRequested, Dead, ImmediateBodyRemoval, !MowerSquashStarted, Puff OneShotReanim count+1; (b) IsBurnedPhase headless Z_01 -> same immediate puff kill/kills+1/!MowerSquashStarted.

## R5-V1/R5-V3 + R5-03 — BURNED presentation

- ApplyChillColor now has top-priority burned branch for IsBurnedPhase OR IsBobsledBurned: Sprite.SetColorOverride(Colors.Black, Colors.Black) for body/head/companion/extra-heads (additive disabled because black means no additive), SetShieldAppearance(Colors.Black, Colors.Black, recoil) for the shield render group; returns before MC/chill/flash. Source 5684-5689/5757-5762.
- ApplyShieldArmPose eating predicate now `Phase == Attacking && (IsAlive || IsBurnedPhase || IsBobsledBurned)` so a burning screen-door zombie keeps bare eating arms (ApplyBurn does not StopEating).
- ApplyVisualState: after colors/pose/drop visuals, if IsBurnedPhase -> HoldBurnedBody() and return before Dancer/Backup/Gait branches. HoldBurnedBody sets Body.AutoAdvance=false & Speed=0, Companion AutoAdvance=false, balloon propeller AutoAdvance=false, without selecting another clip. This keeps Dancer armraise / any current clip cursor still through burn. (Replaced the R4 OnSimulationTick whole-return with body hold here.)
- Actor.cs SyncHealthOverlay passes `state.IsAlive || state.IsBurnedPhase || state.IsBobsledBurned` to HealthOverlayRules.ShouldShow (health>0 still required), so optional zombie health labels remain visible on the burning body.
- OnSimulationTick now only wraps body/companion tick-driven blocks in `if (!IsBurnedPhase)`; detached limb `_limbParticles` StepTick loop and attached `Body.StepTrackParticles()` always execute. R5-V2 fixed: global particles are not frozen by burned.
- ActorSimulation.StepBurnedPhase increments AgeTicks every burned tick (and StepBobsledBurn now does too); Dancer spotlight still visible and its RGB follows AgeTicks (probe age122->134, color matches DancerSpotlightRules.RgbForAge). DancerComponent state/timer stay frozen while burn early-returns before its tick.
- ApplyBurn cleanup: if IceTrapTicks>0 set it to 0 after threshold check/before phase table (source 8685-8688 RemoveIceTrap; chill count is not cleared by ApplyBurn alone, source RemoveColdEffects does both). RowBurnRequest calls RemoveColdEffects before ApplyBurn (both zero; probe and Core).
- True window R164 probe both windows (33 PASS / 0 FAIL): headless Z_01 - body tint=(0,0,0,1), additive=(0,0,0,1), HasExtraAdditivePass=false, Sprite.Visible=true; health overlay visible before and after 12 burned ticks; limb particles age 6,6 -> 18,18 and positions moved, body cursor 0.793 unchanged/clip anim_walk, AutoAdvance=false/Speed0, AgeTicks 6->18/counter288; screen-door Z_07 shield health1100: body+ShieldTint+ShieldAdditive black / !HasShieldExtraAdditivePass, eating _shieldArmPose=1 before and after burn; Dancer Z_09 armraise AutoAdvance true before -> false after burn, cursor/clip unchanged, state3/timer0 unchanged, AgeTicks122->134, spotlight visible and exact age color; burning balloon black body; screenshots at work/w4-research/r164-burn-review5-probe/<tag>_burned_{headless_t12,balloon_t0,dancer_t12}.png.

## Verification (Round11, current tree)

| check | result | log |
| --- | --- | --- |
| dotnet build PVZGodotZP.csproj | 0 errors | this session |
| full Core dotnet test | **1851 passed / 0 failed** (Round9 class now 11 facts; W4BloverBalloonR147 updated) | this session |
| R164 burn true-window probe 4:3 800x600 | **33 PASS / 0 FAIL**, exit0 | work/r164-burn-probe-43.log |
| R164 burn true-window probe 16:9 1280x720(visible1066x600) | **33 PASS / 0 FAIL**, exit0 | work/r164-burn-probe-169.log |
| validate-data | exit0 LEVELS OK levels=50 plants=49 zombies=33 projectiles=8 crossIssues=0 | work/r165-validate-data.log |
| CoordinateGate | exit0 PASS 187 files scanned | work/r165-coordinate-gate.log |
| LevelIdGate | exit0 PASS 168 files scanned | work/r165-levelid-gate.log |
| 1-1 selftest | exit0 passes=239 failures=0 | work/r165-selftest.log |

Probe invocation: --scene=res://src/Dev/R164BurnReview5Probe.tscn --out=...work/w4-research/r164-burn-review5-probe --tag=r164burn_43|r164burn_169 --wide=0|1 with isolated APPDATA/LOCALAPPDATA and PVZ_STARTUP_ASSET_ROOT. No commit.

## Remaining honest residuals

- Source MOWER_CLOUD particle system is not present/decoded in the startup slice; the puff one-shot Puff reanim is emitted (verified by ActorEvents one-shot count) but the mower-cloud particle itself was not spawned.
- MowDown puff branch calls existing KillActorWithLoot/DieWithLoot (immediate removal, DropLoot); it does not emulate the source DropHead(0)/DropArm(0)/DropHelm(0)/DropShield(0) calls inside that same-tick puff branch beyond what the actor already dropped before dying/burning (puff is short-lived, actor removed same tick). Pool cleaner branch not separately asserted in true window; regular mower on Dying and burned asserted.
- Backup-dancer burned animation/age uses same shared IsBurnedPhase path as Dancer but was not separately spawned/asserted in the probe (Dancer Z_09 asserted).
- Existing known residuals remain: Digger aRenderOffset=7 compression; Zombie_surprise world-position equivalent; DIGGER_TUNNEL pixel mask; normal-death StepDeath sound stop timing; Dancer group StopZombieSound branch not dynamic.


## Round13 r166 supersedes the R6 residuals listed above

R6-V1 fixed OneShotReanimEffect definition binding (Puff/digger dirt/surprise actually draw; R164 probe now 41/0 both windows). R6-01 full MowDown Puff predicate for alive Digger/Yeti/Dolphin/Flying/sled/InPool/Vault etc.; R6-02 mower gates EffectedByDamage(127)/TangleKelp/Boss; R6-D1 DropHead/Arm/Helm/Shield guards + sync-before-remove + decoded mower_cloud particle system merged from MowerCloud.xml.compiled. Details docs/W4_REVIEW6_ONESHOT_MOWER_R166.md.
