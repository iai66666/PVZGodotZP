# Round40 — review17 FOG+1 Plantern shine AboveFog slot, CursorPreview/TOP tie restored (r40)

- Timeline/task w4-actor-splitstar-digger (tree-cfd2d76d909797a1); base HEAD d973ed5; working tree only, no commit.

## New seam (R17-M01/M02 + R16-V02 preserved)

- HighestBoardZ = 590.
- TopParticle = 591 (source RENDER_LAYER_TOP 400000; planting/pool/trail/mallet, Powie, etc).
- CursorPreview = TopParticle = 591 (R17-M02: source GameObject default render order is TOP; same compressed z; PlantPreviewLayer added before EntityRoot = earlier sibling, TOP particles draw later above preview). Previous TopParticle+1=592 removed.
- Fog/Storm = TopParticle + 2 = 593 (untouched value; strictly above TOP/preview, R16-V02 still holds).
- AboveFog = Fog + 1 = 594 (new R17-M01 band for source RENDER_LAYER_FOG+1 = 500001).
- TopUi/Hud and every relative UI/tooltip/pause layer derive from TopUi = AboveFog + 1 = 595 (shifted +1 from Round36's 594).
- TopParticleLocal stays 586 for EntityRoot/EntityLayer children (5+586=591).

## Actor particle mapping (R17-M01)

- src/Presentation/Actors/Actor.cs:
  - IsAboveFogCanvasParticleZ(zIndex) => zIndex >= ZOrder.Fog (500000); current data search finds only P_26 Plantern particleZIndex 500001 as FOG+1 actor field.
  - IsTopCanvasParticleZ remains the absolute-family predicate (source >=UiBottom or legacy 44/45) so existing ZAsRelative=!IsTopCanvasParticleZ callers keep root-level absolute behavior for BOTH Top and AboveFog.
  - ParticleCanvasZ: >=ZOrder.Fog → LevelLayerZ.AboveFog594; else source >=UiBottom / legacy44/45 → TopParticle591; else clamp relative.
- So TOP 400000 / Powie / planting dirt / Puff trail stay 591; Plantern 500001 no longer collapses to 591, it maps to 594 > Fog593 and <TopUi595. 400000 is NOT mapped above Fog.
- No data changes needed (actors.json P_26 already 500001).

## True-window R164 Scene P (4-1)

- PCZ values asserted: PCZ(400000)=591, PCZ(500001)=594, PCZ(45)=591; IsAboveFog(500001)=true, IsAboveFog(400000)=false.
- Existing 4-1 fog check updated: StageHasFog=true, Fog visible, opacity(6,0)=200; measured dirt TOP eff591 == CursorPreview eff591 (PlantPreviewLayer parent index4 < EntityRoot index8 = earlier sibling), strict tie order documented; FogLayer eff593 strictly above both; AboveFog594; TopUi595. dirt remains under fog.
- New real 4-1 Plantern: bridge Spawn P_26 at row2 (real PlanternComponent.OnSpawn); actual ParticleEffect_lantern_shine node handle147 rel594/eff594 ZAsRelative=false > FogLayer593 and TOP/preview591, <TopUi595. Both windows PASS.

## Probe/test expectations updated

- R164: PCZ TOP/FOG+1 expectations, strict seam, preview tie + earlier sibling assertion, new real P-26 lantern_shine assertion. 4:3 **89/0**, 16:9 **89/0** exit0.
- R131 official hit-fx probe: seam constants 590/591/591/593/594/595. 4:3 rerun **103/0** exit0.
- R141Fog probe: seam expected preview=TOP=591, Fog593, AboveFog594, TopUi595; 4:3 rerun **67/0** exit0.
- R134ProjectileRowLayerProbe, R139HealthOverlayProbe.Sections, R120ProgressZProbe seam literals/blocks updated statically to R17 seam (including preview EffectiveZ591/hud595); not rerun this slot. R120 band-top stress optional improvement not implemented.
- Core tests don't reference LevelLayerZ directly; full Core **1881/0** unchanged. build0 errors.

## Verification (Round40)

| check | result | log |
| --- | --- | --- |
| dotnet build | 0 errors | this session |
| full Core | **1881 passed / 0 failed** | this session |
| R164 4:3 / 16:9 | **89/0 / 89/0** | work/r164-burn-probe-{43,169}.log |
| R131 4:3 | **103/0** | work/r17-r131-probe-43.log |
| R141Fog 4:3 | **67/0** | work/r17-r141fog-probe-43.log |
| validate-data | exit0 crossIssues=0 | work/r17-validate-data.log |
| CoordinateGate / LevelIdGate | PASS190 / PASS171 | work/r17-*-gate.log |
| 1-1 selftest | exit0 **239/0** | work/r17-selftest.log |
| capability --check | current | work/r17-capability.log |
| save-golden | **30/0** | work/r17-save-golden.log |

## Files changed Round40

- src/Level/LevelLayerZ.cs — AboveFog594, CursorPreview=TopParticle591, Fog593, TopUi595.
- src/Presentation/Actors/Actor.cs — FOG+1/>=Fog maps AboveFog; TOP stays TopParticle; absolute-family helper.
- src/Dev/R164BurnReview5Probe.cs — seam/PCZ/preview tie and real4-1 P26 lantern check.
- src/Dev/R131HitFxLayerProbe.cs, R134ProjectileRowLayerProbe.cs, R139HealthOverlayProbe.Sections.cs, R141FogProbe.cs, R120ProgressZProbe.cs — seam expectations updated.
- docs (this file + SPLITSTAR/card §27). No commit.

## Residuals

- R134/R139/R120 seam edits are static only (not rerun this slot). R131/R141Fog rerun 4:3 only; 16:9 not rerun this round. R164 both windows rerun.
- R120 optional direct splash-node band stress not implemented; its existing TopParticle boardMax/band-top logic still relies on round37 update and the seam condition was updated.
- Other Round37 concurrent probe-agent edits remain in worktree (not ours).
