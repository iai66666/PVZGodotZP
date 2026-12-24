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