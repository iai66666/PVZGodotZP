# Round16 — independent review7 R7-V1 / R7-01 / R7-02 / R7-D1 / R7-D2 fixes (r167)

- Timeline/task: w4-actor-splitstar-digger (tree-cfd2d76d909797a1); base HEAD a6f84d3; working tree only, no commit.
- Review inputs: docs/INDEPENDENT_REVIEW7_VISUAL_R141.md (R7-V1), MECHANISM (R7-01/R7-02), DATA (R7-D1/D2).
- Source: PvZ-Portable Reanimator.cpp 427-469/908-929 (PLAY_ONCE mAnimTime and GetFrameTime), Zombie.cpp 8570-8584/8586-8617 (MowDown Catapult/Zamboni special, Puff table), 7564-7590 (Newspaper DropShield), LawnMower.cpp 204-235 (READY head/Bungee gate, Balloon >20).

## R7-V1 — OneShotReanim source PLAY_ONCE frame position

- New pure Actors/OneShotReanimRules.cs: TotalUpdates(N,rate)=ceil(N*100/rate) (unchanged: Puff75, Dirt105, Surprise125); FramePosition(elapsed,N,rate,loop):
  - mAnimTime = elapsed*rate/(100*N); non-loop clamp [0,1]; loop wraps floor; framePos=mAnimTime*(N-1).
- OneShotReanimEffect._Process now calls OneShotReanimRules.FramePosition instead of elapsed*rate/100; SeekFramePosition(cursor); free at elapsed>=totalUpdates same as before. Old N/(N-1) speedup removed.
- Core R7_V1_OneShotFramePosition_UsesSourcePlayOnceMapping asserts Puff (N9 rate12): elapsed1 .1066667, 3 .32, 10 1.0666667, 20 2.1333333, 37 3.9466667, 50 5.3333333, 60 6.4, 70 7.4666667, 74 7.8933333, 75 8; Dirt N25 rate24 elapsed3 .6912 total105; Surprise N15 rate12 elapsed12 1.344 total125; LOOP wraps (75→0, 76→.1066667).
- True window R164 both windows: direct Puff OneShot samples Cursor at 37=3.947, 50=5.333, 60=6.4, 70=7.467 with parts70=1, 74=7.893, node alive through 74, gone at75. Dirt after3 ticks cursor .6912, surprise after12 ticks 1.344 (asserted).

## R7-01 / R7-D1 — mower READY head/Bungee gate and Balloon >20 overlap

- ActorSnapshot new fields IsBungee, IsBalloon (and for D2 IsCatapult, IsZamboni), populated from state.IsBungeeZombie (LegacyId BUNGEE_ZOMBIE), IsBalloonZombie (Definition.Balloon != null), IsCatapultZombie (CATAPULT_ZOMBIE or component), IsZamboniZombie (ZOMBONI or component); cache compare updated.
- Pure CombatEligibility.MowerReadyCanTrigger(headDropped,isBungee) => !headDropped&&!isBungee; MowerOverlapThreshold(isBalloon)=>20 or0. LevelRuntime.Mowers.MowerOverlapsZombie:
  - after existing Dead/Boss/MowerSquash/Row/Tangle/EffectedByDamage(127) filters: `if (mower.Phase == MowerPhase.Idle && !MowerReadyCanTrigger(zombie.HeadDropped, zombie.IsBungee)) return false;`
  - final geometry: overlapX > MowerOverlapThreshold(zombie.IsBalloon) (20 for Z_17 else 0) and overlapY>0.
  (The Idle loop already had a HeadDropped prefilter; the new MowerOverlaps gate makes the full source READY/Bungee rule local to the predicate. Running mower on headless/burning/Dying remains allowed.)
- Core R7_01_MowerReadyAndBalloonOverlapRules.
- True window Scene D both windows: READY Idle row2 mower; headless Z_01 at x=-20 (13px horizontal overlap, above board-edge headless threshold so not edge-killed): remains alive/HeadDropped, mower Idle, kills unchanged. Z_17 at computed overlap=10 (<20): flying/alive, mower Idle, kills unchanged; moved to overlap=25 (>20): mower triggers, balloon Puff-immediate removed, kills+1.

## R7-02 — Newspaper DropShield(0) rip + surprise in MowDown Puff

- ActorInstance.DropShieldForMowDownPuff returns dropped shield type (0 none, clears health/type/suppression).
- ActorSimulation.ApplyMowDownPuffDropParts now for shield type ArmorFoley.ShieldNewspaper plays ArmorFoley.NewspaperRipCue ("newspaper_rip") and reports a OneShotReanim ActorEvent "Zombie_surprise||12|0" at actor X+VisualRootOffsetX-11, Y+VisualRootOffsetY, z row*10+2 (source DropShield 7586-7590 AddAttachedReanim(-11,0,Zombie_surprise)); armor depleted particle remains owned by ApplyArmorAppearance. Source MADDENING/anim_gasp/StopEating are moot because MowDown calls DieWithLoot same tick (not separately entered).
- Core R7_02_NewspaperHeadlessBurnPuff_DropShieldEmitsRipAndSurprise: Z_06 BypassShield head-drop to70 leaves shield150; ApplyBurn enters IsBurnedPhase; ApplyMowDownPuffDropParts clears shield to0/type0, host.Cues contains newspaper_rip, host.Events contains OneShotReanim Text "Zombie_surprise||12|0".
- True window Scene D both windows: headless burning Z_06 (shield150 still attached) hit by running mower → shield0/type0, ImmediateBodyRemoval, no squash, CueLog newspaper_rip 0→1, OneShotReanim count increases, actual OneShotReanim_Zombie_surprise_* node has bound ReanimPlayer and draws.

## R7-D2 — Catapult/Zamboni MowDown explosion special before Puff

- ActorSnapshot fields IsCatapult/IsZamboni; MowZombie checks them immediately after pool-cleaner (and mower_splat cue) before the Puff table:
  - Report ActorEventType.Particle "catapult_explosion" or "zamboni_explosion" at (snapshot.X+80, snapshot.Y+60, z row*10+1);
  - PlayCue("explosion") (FOLEY_EXPLOSION);
  - KillActorWithLoot immediate (DropLoot) and kills+1; no Puff/drops/no MowerSquash.
- Fixed IsCatapultZombie to use LegacyId CATAPULT_ZOMBIE as well because Z_23 data has walker/health/armor but no catapult component (Z_13 has zamboni component + LegacyId ZOMBONI).
- Data: imported decoded local research asset-pipeline/out/particles/CatapultExplosion.json (EN CatapultExplosion.xml.compiled; sourceEntrySha256 preserved, 6 emitters) as system catapult_explosion in particles.json (41 systems), and added 3 missing image mappings IMAGE_REANIM_ZOMBIE_CATAPULT_MANHOLE / _POLE_DAMAGE / _BASKETBALL (textures in startup_slice/reanim/textures/reanim; missing Zombie_catapult_pole_damage.png copied from research asset-pipeline/en/reanim). IMAGE_ZOMBOSS_PARTICLES/EXPLOSIONCLOUD already existed. Source provenance appended.
- True window Scene D both windows: running mower hits Z_13 → RemoveRequested/Dead/ImmediateBodyRemoval/!MowerSquashStarted/kills+1, Particle event count+1, explosion cue+1, ParticleEffect_zamboni_explosion_* node DrawnItemCount=3; then Z_23 → same with catapult_explosion node DrawnItemCount=3, event+1, kills+1.

## Verification (Round16, current tree)

| check | result | log |
| --- | --- | --- |
| dotnet build PVZGodotZP.csproj | 0 errors | this session |
| full Core dotnet test | **1860 passed / 0 failed** (W4Burn class 18 facts) | this session |
| R164 burn review probe 4:3 800x600 | **48 PASS / 0 FAIL** exit0 | work/r164-burn-probe-43.log |
| R164 burn review probe 16:9 1280x720(visible1066x600) | **48 PASS / 0 FAIL** exit0 | work/r164-burn-probe-169.log |
| validate-data | exit0 LEVELS OK levels=50 plants=49 zombies=33 actors=82 projectiles=8 crossIssues=0 | work/r167-validate-data.log |
| CoordinateGate | exit0 PASS 189 files scanned | work/r167-coordinate-gate.log |
| LevelIdGate | exit0 PASS 170 files scanned | work/r167-levelid-gate.log |
| 1-1 selftest | exit0 passes=239 failures=0 | work/r167-selftest.log |

## Remaining honest residuals

- Local startup_slice texture `Zombie_catapult_pole_damage.png` was copied from research assets (assets_local is generated/local); if the asset root is rebuilt from an older manifest it must include this texture again. Two other catapult explosion textures already existed.
- Newspaper DropShield's MADDENING/anim_gasp/StopEating subphase is not separately entered because MowDown immediately calls DieWithLoot same tick; its audible rip and attached Zombie_surprise are now emitted and tested.
- R7-03 (information only): DropArmForMowDownPuff still blocks all DolphinRider phases by type; review classified current unreachable (info, not FAIL).
- Existing known residuals outside this round remain: Digger aRenderOffset=7 compression; normal-death sound stop timing; some other agents' concurrent changes; F-08/N-02 etc are not part of this task.


## Round18 r168 supersedes the R7-02 surprise behavior

R8-V2: MowDown puff newspaper must NOT show a visible surprise (same-tick AttachmentDie kills it); only rip cue + shield depleted particle remain. R8-M01/V1: normal DropShield paths now emit visible surprise at raw (actor.X-11, actor.Y) without VisualRootOffset via shared helper. Details docs/W4_REVIEW8_NEWSPAPER_SURPRISE_R168.md.
