# Round30 — independent review14 cross-layer row-band expansion (R14-V01/M01/M02/T1, r30)

- Timeline/task: w4-actor-splitstar-digger (tree-cfd2d76d909797a1); base HEAD 161142f; working tree only, no commit.
- Review inputs: docs/INDEPENDENT_REVIEW14_VISUAL_R141.md R14-V01; MECHANISM R14-M01/M02; DATA R14-D01/D02/T1.

## Design — one Core RowBandZ, stride 100

New src/Core/RowBandZ.cs is the single compressed row-band authority. LevelLayerZ.RowStride, HealthOverlayRules, ProjectileRowLayerRules, ProjectileParticleLayerRules and ActorRenderOrderRules all delegate to it. Row Z = row*100 + slot. Strict same-row order (plus EntityRoot5 effective):

| slot | compressed rel | row2 eff | source layer / usage |
| ---: | ---: | ---: | --- |
| -10 | ice | 195 | ground ice (which equals next row first board slot: next-row ice = row*100+90) |
| -6 | crater | 199 | crater layer |
| -3 | grave | 202 | grave/scary pot/rake/ordinary rake |
| 0 | plant | 205 | ordinary plant, raised-squash normal, ground shadow tie (shadow inserted earlier) |
| 10 | ordinary zombie body | 215 | ordinary body; Backup Dancer body after natural SummonBackup->SetRow offset4; Digger/other ordinary actors; Digger tunnel attached same body slot |
| 11 | ordinary head/limb | 216 | ordinary/Backup DropHead, ordinary arms, attached surprise |
| 12 | Dancer head | 217 | Lead Dancer only: actor body13 + source DropHead -1 |
| 13 | Dancer body | 218 | Lead Dancing Zombie only: source aRenderOffset=8 body303008 |
| 14 | Dancer arm | 219 | Dancer actor+1 (source DropHead/DropArm +1 =303009) |
| 45 | hit particle layer | 250 | r131 ProjectileParticlesRow; above all actors/Dancer arm, below projectile/mower to preserve old r131 attached-splat order |
| 50 | projectile | 255 | r134 ProjectileLayerRow / FIRE_PEA reanim |
| 60 | mower | 265 | Mower{row} / mower splash |
| 70 | particle / rising Squash / grave-rise | 275 | ParticleSlot; SquashComponent states Rising/Falling/DoneFalling (UsesRaisedRenderOrder) |
| 75 | dust/stage particle | 280 | DustOffset; old dust data offsets |
| 80 | plant health layer | 285 | HealthOverlay Plant (above all core/dust) |
| 82 | zombie health layer | 287 | HealthOverlay Zombie |
| 85 | highest fwoosh/fire impact | 290 | HighestRowOffset; FuseExplosion/FireballImpact |
| next row -10 | next row ice | row*100+90 | strictly above current row highest85; no cross-row overflow |

- LevelLayerZ.HighestBoardZ = 5 + 5*100 + 85 = **590**; CursorPreview/Fog = **591**; TopUi/Hud = **592** (all relative UI layers derive from TopUi; no hand-written constants changed).
- R14-M02: IsHighOffsetZombie now only Definition.Dancer != null. BackupDancer uses ordinary body10/head11 (SummonBackupDancer->SetRow resets offset4). Dancer head/body/arm = source offset8 sublayers 303007/303008/303009, not Backup.
- R14-V01/M01: Dancer/Backup no longer occupy particle/dust slots. All actor sublayers 10-14 are strictly below hit45/projectile50/mower60/particle70/dust75/health80/82/highest85. Source full order plant<ordinary body<head<Dancer head<body<arm<hit<projectile<mower<particle/rising Squash/dust<health<fwoosh. Hit stays at45 (above Dancer, below projectile/mower) because port's single hit layer represents zombie-attached splats drawn inside the zombie band in source (Projectile.cpp:931); this also keeps old r131 hit<projectile<mower pixel oracle valid. Unattached splat's projectile+1 is covered by the existing single-layer simplification, not a new claim.
- Every runtime row*10 formula replaced with RowBandZ helpers or LevelLayerZ.RowStride-compatible central formulas: ActorSimulation (release/explosion/mind-control/surprise/spike), DolphinRider, FuseExplosion, NightPlant, Snorkel, Squash, TangleKelp, Walker, World4Digger/Pogo, PlantZombieActors mine/stage/Zamboni smoke/digger tunnel, GroundShadowLayer, LevelScene grave/crater/ice/grave-rise/mower/projectile/bowling, ScaryPotter, LevelRuntime IceTrap/Mower flashes & events, FireballImpact. Data-driven old compressed particle offsets now pass RowBandZ.EffectSlotFromLegacyOffset (old1-3 -> particle70, old4 -> dust75, old8 -> highest85, old0 -> plant0). Legacy global controller Z44/child relative values remain API; children now z=RowBandZ.Projectile(row)-44.
- HealthOverlayRules offsets now 80/82; DustOffset75; RaisedSquashOffset70; SameRowCoreTopOffset75; HighestOwnRowEffectOffset85.
- ActorRenderOrderRules aliases keep actor-facing names; AshCorpse follows BattleZIndex(State).

## R14-T1 — Core IntoPool fixture corrected (product already puff-correct)

- R13_M01_SnorkelWalking_MowerGets51TickSquash_IntoPoolIsPuffRow: Walking still Mower1800 → 51-tick squash (head reanim/Zombie_snorkle_head.png + particles/ZombieArm.png, 2 cues). INTO_POOL now sets SnorkelPhase=IntoPool, Phase=ActorPhase.EnteringPool, InPool=false and asserts CombatEligibility.IsMowDownPuff(...) == true and not MowerSquashStarted; no synthetic ApplyDamage(Mower) 51-tick expectation for the source8590 puff row. Normal lethal remains immediate DieNoLoot control.

## Tests updated / added

- Core: 50 old numeric row-slot expectations updated across SquashR124, ProjectileHitFxLayerR131, ProjectileRowLayerR134, HealthOverlayR139, World3SquashR116, World3SnorkelR116, World3TallNutR119, W4PogoMagnetR155, NightPlantsBR54, World3KelpR116, ResidualBR122, ResidualAR118, World3SpikeweedR117, W4BurnR164. All use expanded values/RowBandZ; Core **1878 passed / 0 failed** (W4Burn 36 facts).
- R164 probe: Scene G/I expectations updated to expanded values and Backup ordinary (body210/head211); Scene G/I still verify Dancer head212 > ordinary210/head211, > Backup body210, > plants200, < Dancer body213; Backup head211 ordinary. New **Scene L** true-window: real P_18 reaches raised state127, real Dancer2 mower T+51 head/arm nodes, real ordinary head, old/new P_01, direct Backup and Dancer1. Effective measured: ordinaryBody215 ordinaryHead216 d1Body218 backupBody215(rel210) dancer2Body218 dancerHead217 dancerArm219 plants205 projectile255 mower265 hit250 squash275; all hit<projectile<mower<squash > Dancer body/head/arm. **R164 both windows 80 PASS / 0 FAIL**.
- R131 visual probe z table/tree/seam/mower/actor assertions updated to expanded slots; also removed old literal actor50/51 checks. **R131 4:3 103/0 exit0** (log work/r14-r131-probe-43.log); 16:9 R131 not rerun in this slot.
- Matrix probes mechanically updated for grave/rise/digger: R151 rise particle expects RowBandZ.Particle; tunnel same-body slot preserved; R161/R162 rake z=RowBandZ.Grave; R141/R153/R155/R159/R160/R163 had no numeric row slot dependency (symbolic/relative checks).
- NOT exhaustively migrated: older standalone visual probes with hardcoded old numeric z (R124SquashLayerProbe 40/43/41 etc, R134ProjectileRowLayerProbe, R139HealthOverlayProbe, R120ProgressZProbe, R60LayersProbe, R92GraveCoinProbe, AshR40Probe, some older R116/R118/R122 numeric strings). Their Core rule equivalents are updated/green, but those visual probe expected-value files need the same mechanical row-slot mapping before rerun. Do not claim their old numeric expectations still pass.

## Verification (Round30)

| check | result | log |
| --- | --- | --- |
| dotnet build PVZGodotZP.csproj | 0 errors | this session |
| full Core dotnet test | **1878 passed / 0 failed** | this session |
| R164 4:3 / 16:9 | **80/0 / 80/0** exit0 | work/r164-burn-probe-{43,169}.log |
| R131 hit-FX matrix probe 4:3 | **103/0** exit0 | work/r14-r131-probe-43.log |
| validate-data | exit0 levels=50 plants=49 zombies=33 actors=82 projectiles=8 crossIssues=0 | work/r14-validate-data.log |
| CoordinateGate / LevelIdGate | PASS 190 files / PASS 171 files | work/r14-*-gate.log |
| 1-1 selftest | exit0 passes=239 failures=0 | work/r14-selftest.log |
| capability --check | exit0 current | work/r14-capability.log |
| save-golden | exit0 pass=30 fail=0 | work/r14-save-golden.log |

## Files changed (Round30)

- src/Core/RowBandZ.cs new central stride100 slots.
- src/Core/{HealthOverlayRules,ProjectileRowLayerRules,ProjectileParticleLayerRules}.cs; src/Actors/ActorRenderOrderRules.cs; src/Level/LevelLayerZ.cs.
- runtime row-z mappings: ActorSimulation(+.World3R117), DolphinRiderComponent, FuseExplosionComponent, NightPlantComponents, SnorkelComponent, SquashComponent, TangleKelpComponent, WalkerComponent, World4Digger, World4Pogo, PlantZombieActors(+World3R116/World3R117/World4R150), GroundShadowLayer, LevelScene(+ScaryPotter/World3R116), LevelRuntime.{Mowers,IceTrap,World3R118}, LevelScene.SelfTests.
- tests: 15 Core files listed above + tests/.../W4Burn...
- probes: R164, R131(+More), R151, R161, R162.
- docs: this file + SPLITSTAR/card §23 + R28 residual note. No commit.

## Residuals

- Older standalone visual probes with hardcoded old row numeric expectations listed above: migrated and rerun in the Round31 section below (4 old probes still carry pre-existing non-z drift; listed there).
- RowBandZ compressed hit layer remains single-layer simplification (hit<projectile<mower matches attached splat/old r131; unattached splat+1 not separately represented).
- Digger offset7/other exotic source suboffset remain outside Dancer-specific mapping (ordinary body slot10); compressed slots are still a 100-row-band approximation, not source10000 arithmetic.
- Other historical dataOnly visual/residual items unchanged.


## Round31 — legacy numeric-z visual probes migrated to RowBandZ (fix pass, worktree only, no commit)

- Scope: only `src/Dev` old probe files; **no production/test change, no assertion deleted or weakened**. Mechanically replaced legacy stride-10 z expected values/check labels with `RowBandZ` stride-100 slots and new LevelLayerZ seam. All other behavior/assertions unchanged. HEAD base = 8744665.
- Files updated (15): R124SquashLayerProbe, R134ProjectileRowLayerProbe(+.More), R139HealthOverlayProbe.Sections, R120ProgressZProbe, R60LayersProbe, R92GraveCoinProbe, AshR40Probe, R116World3SnorkelProbe, R118ResidualBProbe, R122ApproxFollowupProbe, R122ZombieAnimAuditProbe.Vehicles, GraveRiseR65Probe, PlantsR24Probe, R156BowlingLayerProbe.
- Mapping used: row plant `RowBandZ.Plant(row)=row*100`, zombie body `ZombieBody=row*100+10`, limb11, Dancer head12/body13/arm14, hit45, projectile50, mower60, particle/rising Squash70, dust75, plant health80, zombie health82, highest85; world seam HighestBoardZ590/CursorPreview591/TopUi592 (EntityRoot5 unchanged); legacy projectile controller Z44 kept, row child z now `RowBandZ.Projectile(row)-44` (6,106,…506, effective 55,155,…555).
- Per-probe migration highlights:
  - R124SquashLayerProbe: row4 plant 40→`RowBandZ.Plant(4)=400`, body41→410, rising43→470; effective 45/46/48→405/415/475; row2 plant/zombie/rising 20/21/23→200/210/270; row3/5 zombies31/51→310/510; `sqNode.ZIndex < 50`→`< RowBandZ.Plant(5)`; neighbors/replant assertions use RowBandZ. (65 numeric→RowBandZ substitutions.)
  - R134ProjectileRowLayerProbe(+.More): topology expected child z/effective/table, hit layers now eff 50..550 strictly below projectile 55..555 (no longer same z), mower RowBandZ.Mower(row)=row*100+60 (strict > projectile; old tie text removed), seam 590/591/592; row5 plants500/zombie510; FirePea ReanimPlayer 550/eff555; FireImpactEffect RowBandZ.HighestEffect(5)=585/eff590; negative control lifts layer to 5+ZombieBody(row+1)+5.
  - R139HealthOverlayProbe.Sections: plantHP `RowBandZ.PlantHealth(r)=r*100+80`, zombieHP `RowBandZ.ZombieHealth(r)=r*100+82`. NOTE the two health layers are now 2 apart, not old +1: all three `+1` comparisons changed to `RowBandZ.ZombieHealthLayerOffset-RowBandZ.PlantHealthLayerOffset`. Row4 eff 485/487; raised Squash 470/475; projectile 455; dust 480; row5 585/587; seam 590/591/592/pause. Structural rank assertions kept, with pEff above dust75 etc.
  - R120ProgressZProbe: RowStride==RowBandZ.Stride; HighestBoardZ590/CursorPreview591/TopUi592; every mower `RowBandZ.Mower(row)`; row5 zombies 510 (eff515); band-top Splash `RowBandZ.HighestEffect(5)=585`. This probe also requires its own args: `--expect-locale=en --expect-wide=true|false --expect-hd=false` (official runner has no Extra; ran via work/r13vis/r13vis-runner.ps1); without them the default zh-Hans expectation gives a false locale failure.
  - R60LayersProbe: blink plant/zombie slot assertions `RowBandZ.Plant/ZombieBody`; probe-only negative-control lift changed from +2 to `ZombieBody(row)-Plant(row)+2` (=12 row1), since the 100-stride plant→zombie gap is now 10 slots; old +2 no longer crossed the zombie layer (semantics: recreate old over-z draw).
  - R92GraveCoinProbe: shadow row `RowBandZ.Plant(row)`, grave layer `RowBandZ.Grave(row)=row*100-3`; below-grave control `RowBandZ.Grave(0)-1=-4` (old -2 is no longer below -3); row0 zombie `ZombieBody(0)=10`; grave_buster particle `RowBandZ.Dust(st.Row)` (=75 row0; old actor+4 expectation).
  - AshR40Probe corpse z `RowBandZ.ZombieBody(2)=210`. R116World3SnorkelProbe snorkel root `RowBandZ.ZombieBody(2)=210`. R118ResidualBProbe Splash node `RowBandZ.Particle(2)=270`. R122ApproxFollowupProbe PoolSplash `RowBandZ.Particle(3)/(prow)`=370; also fixed its stale reflection call `DevSkipDaveToIdle(bool=true)` so the probe reaches Battle (harness only). R122ZombieAnimAuditProbe.Vehicles Z_13 ash corpse `RowBandZ.ZombieBody(st2.Row)`. GraveRiseR65Probe GraveRiseParticles row `RowBandZ.Particle(r)`. PlantsR24Probe wallnut stage particle row1 `RowBandZ.Dust(1)=175` (old 14; data offset4→dust via EffectSlotFromLegacyOffset). R156BowlingLayerProbe expected `5+RowBandZ.Projectile(row)`.

### Round31 run matrix (en, seed 20261213, real window; official runner unless noted)

| Probe | 800x600 | 1280x720 -Wide |
| --- | ---: | ---: |
| R134ProjectileRowLayerProbe | 101 / 0 | 101 / 0 |
| R139HealthOverlayProbe | 160 / 0 | 160 / 0 |
| R120ProgressZProbe | 50 / 0 | 50 / 0 |
| R60LayersProbe | 54 / 0 | 54 / 0 |
| R92GraveCoinProbe | 19 / 19 | 18 / 1* |
| AshR40Probe | 43 / 0 | 43 / 0 |
| R122ApproxFollowupProbe | 40 / 0 | 40 / 0 |
| R122ZombieAnimAuditProbe | 164 / 0 | 164 / 0 |
| R156BowlingLayerProbe | 33 / 0 | 33 / 0 |
| PlantsR24Probe | 169 / 0 | 169 / 0 |
| R124SquashLayerProbe | 56 / 2 (pre-existing P3) | 56 / 2 |
| R116World3SnorkelProbe | 67 / 7 (pre-existing non-z) | 67 / 7 |
| R118ResidualBProbe | 11 / 7 (pre-existing non-z) | 11 / 7 |
| GraveRiseR65Probe | 63 / 1 (pre-existing non-z) | 63 / 1 |

- *R92 16:9's single fail is the 4:3 fixed-pixel-ROI shadow check (`above=0 below=0`), which is not wide-aware; its 16:9 structural z checks pass. 4:3 is its applicable window (19/19).
- **Still red = 4 old probes with pre-existing drift unrelated to RowBandZ/z** (left untouched, no assert deleted):
  - R124 P3 2 checks: natural Dolphin jump-over landing is now x=289.359 (body right=351.359 ≥ facingAnchor 320, range=28.641 ≤ 70), so current `SquashTargetRules.FindTarget` legitimately enters Look/targets the dolphin (targetX 290); old probe text/expectation ("too far left / stays NotReady", expectedAim 301) is from r124 and is stale. The probe file was never changed after 7447da9. Not a product bug and not caused by z. All other 56 checks green both windows.
  - R116World3SnorkelProbe 7: r116-era meta expectations (3-4..3-10 "pending"/routed 23, THREEPEATER/P_23 "dataOnly", THREEPEATER only 2 rows, next 3-4 still legacy v2, 3-1 pool17 without SQUASH/THREEPEATER) plus one "while eating" HP expectation; all predate later rounds; z check (snorkel 210) passes.
  - R118ResidualBProbe 7: probe ConfirmThroughScene picks include TANGLE_KELP/SQUASH which are not in the current 3-1 17-card chooser pool → stays Intro; all 7 failures are downstream. The z edits (Splash 270) were not reached; not a product assertion failure caused by this migration.
  - GraveRiseR65Probe 1: cells (8,0),(7,2),(8,2),(6,3) equal the eligible graves and types Z_01=2,Z_02=2; the combined geometry subcondition is false (non-z; z check itself green). Not modified beyond the z check.
- **Main-probe regression (Round31, fresh, both windows)**: R164BurnReview5Probe **80/0 x2**; R131HitFxLayerProbe **103/0 x2 (16:9 rerun after Round30 — green)**; R151 60/0x2; R160 47/0x2; R161 33/0x2; R162 14/0x2; R163 9/0x2; R159 61/0x2; R141Fog 67/0x2; R142ChooserStore 37/0x2; R127 189/0x2; R155 29/0x2; R153 51/0x2. 26/26 exit0, 780 checks/window = 1560 pass.

### Round31 baseline (fresh after edits)

| check | result | log |
| --- | --- | --- |
| dotnet build PVZGodotZP.sln -c Debug | 0 errors | work/r14vis/r31/build.log |
| Core tests --no-build | **1878 passed / 0 failed / 0 skipped** | work/r14vis/r31/core.log |
| CoordinateGate / LevelIdGate | PASS 190 files / PASS 171 files | work/r14vis/r31/{coordinate,levelid}.log |
| capability --check | exit0 current | work/r14vis/r31/capability.log |
| validate-data (isolated) | exit0 ... crossIssues=0 | work/r14vis/r14vis-validate-data.log |
| 1-1 selftest | exit0 passes=239 failures=0 | work/r14vis/r14vis-selftest.log |
| save-golden | pass=30 fail=0 | work/r14vis/r14vis-save-golden.log |

Evidence root: `D:/all/项目/DSH工作区/` — logs `work/r14vis/r31/` (`list-4x3.txt`, `list-169.txt`, `matrix-results.txt`, `rerun4.ps1`, `run-list-4x3.ps1`, `run-list-169.ps1`, `matrix.ps1`, build[1-4]/core/coordinate/levelid/capability) and `runs/r31_*/run.log`. Work-only logs only; no commit. Round31 did not rerun R129 multi-seed (not part of this fix's requested regression).


## Round32 — remaining 4 old red probes triaged by source + current product (fix pass; worktree only, no commit)

- Scope: only old `src/Dev` probes. **No production/test change**; assertions are kept (some stale expectations/fixtures updated with source reasons below), nothing deleted. Base worktree = 853fe5f (Round31).
- **R124SquashLayerProbe → 58/0 ×2.** The P3 "honest, too far left, stays NotReady" premise was stale. Source `Plant.cpp:1425-1482` (esp. 1454-1465): with the -60 facing shift for `PHASE_DOLPHIN_WALKING_IN_POOL`, aPlantX = attackRect.mX-60 = 320; landedX 289.359 → body [309.359,351.359], right 351.359 ≥ 320 and range = 380-351.359 = 28.641 ≤ 70 → source targets. Probe now asserts the source-correct StateLook at landing: target=dolphin, SquashLookLeft, anim_lookleft, `SquashTargetX = landingAim 290` (ZombieTargetLeadX lead0), look timer 80 at entry → 72 after 8 steps; moving the same actor to x=300 keeps the lock/target 290; at PRE_LAUNCH-completion the source re-aims from x=300 (Speed=0, lead0) → `expectedAim 301` for Rising/squash. (Old "aim 301 at Look" mixed the two phases; see source + SquashComponent StateLook/StatePreLaunch.) Other 56 checks unchanged.
- **R116World3SnorkelProbe → 74/0 ×2.** All seven obsolete meta/fixture expectations verified against current product & data:
  1. P_20 TANGLE_KELP and P_23 TORCHWOOD are now implemented (not DataOnly) — actors.json statuses; 3-3 pool still has no TORCHWOOD.
  2. Routed count is 40 (1-1..4-10): data.Levels=50, GetLevel(24..30)=3-4..3-10 implemented, GetLevel(41..50)=5-1..5-10 still schema v2 pending (`LevelSceneRoute.IsImplemented(l.Definition,data)`); old count 23/pending 3-4..3-10 was r116-era.
  3. Row-0 THREEPEATER now fires 3 projectiles rows [1,0,0] = 2 front row0 + 1 user-mandated side compensation row1 (ledger J05; previously 2-shot original). Assertion updated to count 3 with 1×row1 + 2×row0.
  4. "while eating: Peashooter HP drops, Snorkel HP drops" was checked after a fixed 70-tick window; Peashooter launch counter is 136..150 ticks (source UpdateShooter mLaunchRate 150 - Rand(15)), so a fixed 70-tick window can miss the first shot. Probe now waits up to 250 ticks while EatingInPool for the first HP change (assertion unchanged). Product result: plantHp 300→148, snorkelHp 270→250 after waitTicks=101 → hit is real & source-consistent.
  5. After Award next level 3-4 is now routed v3 LevelScene (not legacy v2 pending); assertion updated to IsImplemented("3-4") + GetUnsupportedReason==null.
  6. 3-1 boot stayed Intro because 3-1 carries Dave `first-501` `dave` data; added `if (r31.DaveTimelineFrozen) r31.DevSkipDaveToIdle();` in the boot wait loop. Then 3-1 chooser pool17 without SQUASH/THREEPEATER (3-1 current pool 17) and the 3-1 LilyPad+Peashooter water-cell regression pass again.
- **R118ResidualBProbe → 19/0 ×2.** TANGLE_KELP is not in the current 3-1 17-card pool; old picks TANGLE_KELP/SQUASH made the probe remain Intro. 3-4 is the first routed pool level whose 20-card chooser includes TANGLE_KELP (and LILY_PAD/SQUASH/PEASHOOTER/SUNFLOWER/WALL_NUT); fixture moved to 3-4: profile GetLevel(24), Level 24, `_levelId="3-4"`, picks unchanged (all valid in 3-4). 3-4 also has Dave first-501 data, so added `DaveTimelineFrozen → DevSkipDaveToIdle()` in the boot and post-confirm wait loops. All B-01 TANGLE_KELP/PoolSplash/Splash-layer assertions kept; Splash node z RowBandZ.Particle(2)=270 check still present. 3-1/3-2 no longer involved in this probe's fixture.
- **GraveRiseR65Probe → 64/0 ×2.** Diagnostics showed all four handles had cell/eligible/type OK and X exact; Y was exactly 10 too high for the old expectation: actual st.Y=350/250/50 for GridToPixelY=380/280/80. Source `Zombie::GetPosYBasedOnRow` (Zombie.cpp 8006-8031) returns board row Y **−30**, and `RiseFromGrave` 8196 uses it; port records same (LevelRuntime.GraveRise comment r87). ExpectedY changed −40 → −30. No assertion deleted.
- **R92GraveCoinProbe 16:9 is still not wide-aware (unchanged)**: 4:3 19/19; 16:9 18/1, only the fixed-4:3-ROI shadow pixel check fails (above=0 below=0). Kept as recorded residual; the 16:9 structural z checks pass.

### Round32 run matrix (en, seed 20261213, real window; official runner unless noted)

| Probe | 800x600 | 1280x720 -Wide | log tags |
| --- | ---: | ---: | --- |
| R124SquashLayerProbe | **58 / 0** | **58 / 0** | r32c_124_43, r32_124_169 |
| R116World3SnorkelProbe | **74 / 0** | **74 / 0** | r32d_116snork_43, r32_116snork_169 |
| R118ResidualBProbe | **19 / 0** | **19 / 0** | r32c_118b_43, r32_118b_169 |
| GraveRiseR65Probe | **64 / 0** | **64 / 0** | r32c_grave65_43, r32_grave65_169 |
| R134/R139/R120/R60/R92(4:3)/AshR40/R122Approx/R122ZombieAnim/R156/PlantsR24 | Round31 green (unchanged code) | Round31 green except R92 16:9 fixed ROI | see Round31 section |

### Round32 baseline (fresh)

| check | result | log |
| --- | --- | --- |
| dotnet build PVZGodotZP.sln -c Debug | 0 errors | work/r14vis/r32/build.log |
| Core --no-build | **1878 passed / 0 failed / 0 skipped** | work/r14vis/r32/core.log |
| CoordinateGate / LevelIdGate | PASS 190 / PASS 171 | work/r14vis/r32/{coordinate,levelid}.log |
| capability --check | current | work/r14vis/r32/capability.log |
| validate-data (isolated) | exit0 ... crossIssues=0 | work/r14vis/r14vis-validate-data.log |
| 1-1 selftest | exit0 passes=239 failures=0 | work/r14vis/r14vis-selftest.log |
| save-golden | pass=30 fail=0 | work/r14vis/r14vis-save-golden.log |

Evidence: `D:/all/项目/DSH工作区/runs/r32*_/run.log` (and Round31 `r31_*`), scripts `work/r14vis/r31/round32*.ps1`; logs `work/r14vis/r32/`. No commit.
