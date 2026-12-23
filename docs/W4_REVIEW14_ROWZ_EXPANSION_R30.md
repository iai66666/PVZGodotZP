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

- Older standalone visual probes with hardcoded old row numeric expectations listed above not yet mechanically migrated/rerun.
- RowBandZ compressed hit layer remains single-layer simplification (hit<projectile<mower matches attached splat/old r131; unattached splat+1 not separately represented).
- Digger offset7/other exotic source suboffset remain outside Dancer-specific mapping (ordinary body slot10); compressed slots are still a 100-row-band approximation, not source10000 arithmetic.
- Other historical dataOnly visual/residual items unchanged.
