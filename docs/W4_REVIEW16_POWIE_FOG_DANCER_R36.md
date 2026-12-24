# Round36 — review16 Explode-o-nut TOP Powie, strict TOP<Cursor<Fog<Hud seam, Dancer mower puff (r36)

- Timeline/task w4-actor-splitstar-digger (tree-cfd2d76d909797a1); base HEAD b8318d5; working tree only, no commit.
- Inputs: INDEPENDENT_REVIEW16_VISUAL/MECHANISM/DATA (R16-D01/V01/M01, V02, M02, D02).

## R16-D01/V01/M01 — ExplosionFx.SpawnPowie

- ExplosionFx.PowieZIndex changed from stale relative 45 to source absolute RENDER_LAYER_TOP 400000.
- SpawnPowie now resolves through Actor.ParticleCanvasZ(zIndex) (→LevelLayerZ.TopParticle=591) and sets ZAsRelative=!Actor.IsTopCanvasParticleZ(zIndex) (false for TOP). Both default400000 and legacy 44/45 go the same root-level top path as Actor-owned Powie; no direct old ZIndex construction remains.
- R164 new Scene N real 1-5 Wall-nut Bowling conveyor: reflection AddCard("EXPLODE_O_NUT") → slot1 → SelectBattleCard → TryPlantSelected(1,2), finds runtime BowlingNutState explosive nut id1, spawns Z_01 at nut.X+55; hit explodes in guard17; real ParticleEffect_powie node rel591/eff591 ZAsRelative=false > row2 actor/projectile/mower etc. Both windows PASS.

## R16-V02 — strict seam HighestBoard < TopParticle < CursorPreview < Fog/Storm < TopUi

- LevelLayerZ constants now: HighestBoardZ=590; TopParticle=591 (source RENDER_LAYER_TOP400000); CursorPreview=592; Fog=593 (FOG500000 and StormLayer share same own Fog band; Storm added after Fog); TopUi/Hud=594 (derived tooltip/cursor/pause UI follow TopUi as before). TopParticleLocal=591-EntityRoot5=586.
- This intentionally breaks the old equality Fog=CursorPreview=TopParticle: EntityRoot is a later sibling than FogLayer, so equal z let TOP dirt/Powie paint over fog; now TOP591 is a distinct lower integer than Fog593 and CursorPreview592. FogLayer is strictly above PlantPreviewLayer (no tree-order tie needed). All top particle layers remain TopParticleLocal586 under EntityRoot → effective591; Actor TOP particles use ZAsRelative=false at591.
- R164 new Scene P real 4-1 stage: StageHasFog=true, FogLayer visible true, FogOpacityAt(6,0)=200; measured top dirt eff591 < PlantPreviewLayer592 < FogLayer593 < TopUi594; HighestBoard590 < TOP591. Thus planting dirt is strictly under thick fog. Both windows PASS.
- R131/R134/R141 primary probe seam expected values updated to 590/591/592/593/594; R131 official probe 4:3 103/0 exit0. R134/R141 updated statically but not rerun this slot. R120/R139 old hardcoded 591/592 seam expectations were not updated (known old-probe maintenance D02).

## R16-M02 — Lead Dancer mower Puff +2 / cloud +1

- ActorSnapshot new IsDancer = ActorInstance.Definition.Dancer != null (populated in MakeActorSnapshot, compared in MatchesCached).
- LevelRuntime.Mowers MowDown puff branch now chooses offset from snapshot.IsDancer:
  * ordinary: Puff mRenderOrder+2 = ZombieBodySlot10+2 = slot12; mower_cloud +1 = slot11 (unchanged).
  * Lead Dancer: body DancerBodySlot13 → Puff slot15, cloud slot14; Dancer arm is slot14, so cloud equals arm > body, Puff is above both, matching source Dancer mRenderOrder303008 +2/+1.
- R164 new Scene O: READY mower on row2, grounded Z_09 set Phase Dying (real puff row !IsAlive); actual Puff OneShotReanim rel215/eff220, mower_cloud rel214/eff219; Dancer body213/eff218, arm214/eff219; ordinary constants remain Puff212/cloud211. Both windows PASS.

## Verification (Round36)

| check | result | log |
| --- | --- | --- |
| dotnet build | 0 errors | this session |
| full Core | **1878 passed / 0 failed** | this session |
| R164 burn probe 4:3 / 16:9 | **88/0 / 88/0** exit0 | work/r164-burn-probe-{43,169}.log |
| R131 official hit-fx matrix 4:3 | **103/0** exit0 | work/r16-r131-probe-43.log |
| validate-data | exit0 levels=50 actors=82 crossIssues=0 | work/r16-validate-data.log |
| CoordinateGate / LevelIdGate | PASS190 / PASS171 | work/r16-*-gate.log |
| 1-1 selftest | exit0 239/0 | work/r16-selftest.log |
| capability --check | exit0 current | work/r16-capability.log |
| save-golden | exit0 30/0 | work/r16-save-golden.log |

## Files changed (Round36)

- src/Presentation/Actors/ExplosionFx.cs — Powie source TOP400000 → Actor.ParticleCanvasZ591 + ZAsRelative=false.
- src/Level/LevelLayerZ.cs — TopParticle591 < CursorPreview592 < Fog/Storm593 < TopUi594, TopParticleLocal586.
- src/Level/ActorSceneContracts.cs, ActorSceneBridge.cs — ActorSnapshot.IsDancer; snapshot build/cache compare.
- src/Level/LevelRuntime.Mowers.cs — Dancer Puff slot15 / cloud slot14; ordinary remains12/11.
- src/Dev/R164BurnReview5Probe.cs — OpenBattle levelId parameter + Scenes N/O/P.
- src/Dev/R131HitFxLayerProbe.cs, R134ProjectileRowLayerProbe.cs, R141FogProbe.cs — seam expectations updated (R131 rerun).
- docs. No commit.

## Residuals / old probe maintenance (R16-D02, not claimed green)

- PlantsR24Probe, PuffFumeR60Probe, NightPlantsBR54Probe, ScaredySporeR61Probe still contain old 45/44 z expectations and were not updated/rerun (lead classified as separate old-probe maintenance; Core equivalents were updated in Round34 and Core is 1878/0).
- R107CraterHouseProbe crater row still old i*10-2 formula; R120ProgressZProbe still pins old seam/boardMax values; R139HealthOverlayProbe seam numeric expectation may be stale. Not touched this round beyond prior house helper update.
- R134/R141 probe numeric expectations were updated statically but not rerun; R131 4:3 rerun only (16:9 not rerun this slot).
- R164 now 88 checks/two windows; the Scene N 1-5 conveyor fixture relies on runtime AddCard/SelectBattleCard/TryPlantSelected and runtime BowlingNuts state (nut id1, hit guard17).

## Round37 — old probe expectations synced to R16 seam/z after Round36 (fix pass, worktree only, no commit)

- Scope: only old `src/Dev` probe expectations/thresholds updated; no production/test change, no assertion deleted or relaxed. Worktree base = 2e68e5a (Round36).
- **PlantsR24Probe**: Powie z 45 → `LevelLayerZ.TopParticle=591` + `!ZAsRelative` (source RENDER_LAYER_TOP 400000 through Actor.ParticleCanvasZ); Wall-nut chew particle (ChewParticle event + bridge path, both row1) z 44 → `RowBandZ.Projectile(row)=150` (source RENDER_LAYER_PROJECTILE row). 169 checks / 0 fail both windows.
- **PuffFumeR60Probe**: PuffShroom muzzle 45 → `TopParticle 591` + `!ZAsRelative`; FumeCloud (P_11 row4) 45 → `RowBandZ.Particle(fumeState.Row)=470` (source RENDER_LAYER_PARTICLE row). 4:3 **48 pass / 1 fail**; remaining FAIL is the pre-existing non-z trail FadeOut check recorded by R16-D02 (`Projectile::Die PUFF … crossfades=1 active=0`). 16:9 **41 / 8** = same non-z + 7 known 1280 capture/pixel failures because this probe's screenshot oracle isn't wide-aware (R16-D02 already recorded 10 fail there before z sync).
- **NightPlantsBR54Probe**: Ice-shroom `ice_trap` blast 45 → `TopParticle 591` + `!ZAsRelative`. z FAIL gone. Remaining 4 failures both windows are exactly the pre-existing non-z R16-D02 set: chill 1999 (not 2000), frozen-exact-X/trap/chilled 1899, P_16 hits=2 (want3), Doom row0 ash=False. 4:3 42 checks/4 fail; 16:9 same 4 fail.
- **ScaredySporeR61Probe**: PuffShroom muzzle (Scaredy) 45 → `TopParticle 591` + `!ZAsRelative`. 4:3 **34/0**; 16:9 **28/6** = 6 known fixed-pixel/capture 1280 failures (probe not wide-aware; recorded R16-D02).
- **R107CraterHouseProbe**: crater row `i*10-2` → `RowBandZ.Crater(i)` (-6,94,194,294,394,494); preview comparisons `entityRoot.ZIndex + RowBandZ.Plant(r)`; 16:9 house-entry t=0 `State.Y` 240→250 (same as 4:3; wide visible-path leaves z as its pre-cutscene normal body 210 by design; the original probe did not assert z in wide and that stays unchanged). Ran `--case=all` **34/0 both windows** (crater+preview+house).
- **R120ProgressZProbe**: seam literals → `HighestBoardZ 590, TopParticle 591, CursorPreview 592, Fog 593, TopUi/Hud 594`; TopUi chain updated to TopParticle→Cursor→Fog→TopUi +1 each; `BoardMaxObserved` now legitimately includes TOP-particle/sod layers at 591 so board-scope checks compare `<= TopParticle` (was HighestBoardZ), band-top stress expects `TopParticle 591`; 50/0 both windows (requires Extra `--expect-locale=en --expect-wide=<wide> --expect-hd=false`).
- **R139HealthOverlayProbe.Sections**: seam → 590/591/592/593/594 with EffectiveZ(preview)=592, EffectiveZ(hud)=594; row5 health 585/587 still below; 160/0 both windows.
- **R134ProjectileRowLayerProbe**: Round36 static seam update rerun → 101/0 both windows. **R141FogProbe**: rerun → 67/0 both windows. **R131HitFxLayerProbe**: 16:9 rerun → 103/0 (4:3 103/0).

### Round37 run matrix (en, seed 20261213, real window)

| Probe | 800x600 | 1280x720 -Wide |
| --- | ---: | ---: |
| PlantsR24Probe | 169 / 0 | 169 / 0 |
| PuffFumeR60Probe | 48 / 1 (non-z) | 41 / 8 (non-z + known wide pixel) |
| NightPlantsBR54Probe | 42 checks / 4 fail (non-z) | 42 checks / 4 fail (non-z) |
| ScaredySporeR61Probe | 34 / 0 | 28 / 6 (known wide pixel) |
| R107CraterHouseProbe (case=all) | 34 / 0 | 34 / 0 |
| R120ProgressZProbe | 50 / 0 | 50 / 0 |
| R139HealthOverlayProbe | 160 / 0 | 160 / 0 |
| R134ProjectileRowLayerProbe | 101 / 0 | 101 / 0 |
| R141FogProbe | 67 / 0 | 67 / 0 |
| R131HitFxLayerProbe | 103 / 0 | 103 / 0 |

- Non-z residuals are unchanged from R16-D02 (pre-existing before Round36; not altered by this z sync): PuffFume trail FadeOut active=0; NightPlants chill/frozen/P16/Doom-row0 quartet; PuffFume/Scaredy 1280 pixel oracles are fixed-4:3-only. No new product bug found in this pass.
- Baseline Round37: build 0 err; Core 1878/0/0; CoordinateGate PASS190; LevelIdGate PASS171; capability current; validate-data exit0 crossIssues=0; selftest 239/0; golden 30/0.
- Logs/evidence: `D:/all/项目/DSH工作区/runs/r37_*` and `r37b_r107all_*`; scripts `work/r14vis/r37/run-list-4x3.ps1`, `run-list-169.ps1`; baseline `work/r14vis/r37/{build-final,core,coordinate,levelid,capability}.log`, `work/r14vis/r14vis-{validate-data,selftest,save-golden}.log`. No commit.


## Round38 follow-up — wide-aware old-probe capture/ROI (probe agent; no production change)

- ScaredySporeR61/PuffFumeR60: capture expectation 800x600 → DisplayServer.WindowGetSize(); content→shot mapping via WidescreenLayout.ContentOffset + shot.Width/visible.X applied to Puff age30, Scaredy age30/age75, FumeCloud ROI. Final Scaredy 34/0 x2, PuffFume 49/0 x2 (original active>=1 FadeOut restored after concurrent ParticleEffects hold-ticks fix).
- NightPlantsBR54: source-correct expectations 1999/1899 chilled, hits2, in0 alive270 (Doom circle miss by 5px; see W4_ROUND38_NONZ_TRIAGE_FADEOUT_R38.md). 42/0 x2.
- Baseline Core 1881/0 (+3 concurrent facts); gates 190/171; selftest 239/0; validate crossIssues0; golden 30/0.
