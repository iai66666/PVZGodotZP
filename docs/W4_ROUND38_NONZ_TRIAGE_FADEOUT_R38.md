# Round38 — non-z old-probe triage: FadeOut product fix; chill/frozen/Doom expectations wrong (r38)

- Timeline/task w4-actor-splitstar-digger (tree-cfd2d76d909797a1); base HEAD 6f55321; no commit.
- Inputs: Round37 W4_REVIEW16 notes + runs/r37_{nightplants54_43,pufffume60_43}/run.log + source PvZ-Portable.

## Verdict table (5 reported failures)

| old-probe failure | verdict | evidence |
| --- | --- | --- |
| chill 2000 expected, actual [1999…] | **old expectation wrong** | Source Board.cpp4981-4995 updates plants before zombies. Plant::IceZombies→HitIceTrap→ApplyChill(true)=2000, then same tick Zombie::UpdatePlaying4617-4633 decrements IceTrap then Chilled → 1999. Observed trap[405,533,377,389] are initial rolls minus1 (ranges still valid). Core source-order test expects 1999. |
| frozen exact X + chilled1900 | **old expectation wrong; X actually exact** | X detail printed same 480.537; combined check failed on chilled==1900. After detonation1999, 100 further ticks → 1899 (source decrements once each tick). IceTrap==trapAtFreeze-100 already passed. Core test confirms zombie.X == frozenX exactly and chilled1899. |
| P16 hits=3 expected, actual2 | **old expectation wrong** | Source Board::KillAllZombiesInRadius is inclusive circle∩Zombie::GetZombieRect. Doom grid(2,3) center(240,420) r250; row0 Z_01 X200 has mPosY50 → rect y50..165; nearest y165, dy255>250 → geometric miss by5px. Inside row3 (x120) and row2 ScreenDoor are the only hits=2. |
| Doom row0 ash=False | **old expectation wrong (same geometry)** | The row0 zombie is outside the radius and correctly stays alive270/non-ash. Expected should list only inside-row3 + row2 ScreenDoor as charred. |
| PuffFume60 FadeOut active=0 / 48·1 | **product bug (source target-emitter lifetime), fixed** | Source PvzpParticle.cpp1200-1231 PvzpParticleSystem::CrossFade allocates a FadeOut target emitter per source emitter unconditionally even if source currently has 0 particles; CrossFadeEmitter1175-1197 sets target systemDuration=countdown=50. PvzpParticleEmitter::Update788-842 keeps target emitter/system alive until age50; Attachment remains alive. Port TriggerCrossFade previously set emitter.Dead when Particles.Count==0 and Step marked Finished immediately → Active0. |

## Product fix — ParticleEffectState empty-particle FadeOut target lifetime

- src/Actors/ParticleEffects.cs: new _crossFadeHoldTicks; TriggerCrossFade computes fade duration (50 for FadeOut) per live source emitter and records max even when there are zero particles; existing particle alpha-crossfade path unchanged. Step decrements hold tick; Finished only when !anyAlive && hold<=0. Thus crossfaded system remains active for source target-emitter lifetime50 even when empty at trigger; then finishes (existing 55-tick expiry still true).
- Core test PuffFumeR60Tests.PuffTrail_FadeOutTargetEmitter_StaysActive50Ticks_EvenWithZeroLiveParticles: finds a seed/state with LiveParticleCount==0 not Finished; TriggerCrossFade true; steps to Finished in49..51 ticks; zero particles throughout. PASS.
- Fresh real-window PuffFume60 4:3 (work/r38-pufffume-43.log): now crossfades=1 active=1 at death; 55 ticks later trail active=0/trails=0 check still PASS. The current probe line396-398 was changed in Round37 to assert Active==0; that conflicts with source target-emitter allocation, so probe remains 48/1 until probe agent reverts to pre-Round37 active>=1 assertion. With correction expected 49/0.

## Core evidence tests added for wrong expectations (no production change)

- NightPlantsBR54Tests.IceShroom_SourceOrderPlantThenZombie_ChillIs1999AfterDetonation_And1899After100MoreFrozenTicks: steps ice plant before zombies (source order) 100 ticks → ChilledTicks==1999, IceTrap in400..599; then 100 zombie-only steps → X exactly unchanged, IceTrap=trap-100, ChilledTicks==1899. PASS.
- NightPlantsBR54Tests.Doom_Radius250_Row0AtY50MissesBy5px_ProductionRow2AndRow3OnlyAreInside: BoardGeometry row0 mPosY50; AreaDamageSpec(240,420,250,row3,span3) Hits(row0 X200,Y50)=false; Hits(row2 130,250)=true; Hits(row3 120,350)=true; outside640,350=false. PASS.
- PuffFume Core fact above. Total Core 1881 passed/0 failed (was1878; +3 facts).

## Probe agent requested edits (not made by this task)

1. NightPlantsBR54Probe.cs:459-463: expected ChilledTicks 2000→1999 (all four).
2. NightPlantsBR54Probe.cs:500-504: keep X==frozenX and trap delta checks; expected ChilledTicks1900→1899 (failure was not actual movement).
3. NightPlantsBR54Probe.cs:564-573: hits=3→hits=2; Doom burn expectation remove inside-row0 ash, expect in0 alive270 !AshDeathStarted; keep in3/inDoor/out3/out4 checks.
4. PuffFumeR60Probe.cs:392-398: current Round37 text/assert expects Active==0; revert to source-correct ProjectileTrailCrossFades >=1 && ActiveProjectileTrailCount >=1 (and keep 55-tick expiry check). Optional clarify comment: zero live source particles still allocate 50-tick FadeOut target emitter.

## Verification

- build0; Core **1881/0**; validate exit0 crossIssues0; CoordinateGate PASS190; LevelIdGate PASS171; 1-1 selftest **239/0**; capability current; save-golden **30/0** (work/r38-* logs).
- Real-window PuffFume60 4:3 after fix: 48 pass /1 fail, sole fail is the Round37-inverted active==0 assertion; detail now crossfades=1 active=1 (work/r38-pufffume-43.log). NightPlantsBR54 old probe unchanged (still4 old-expectation fails) pending probe agent edit.
- No change to R164/R131 production z behavior; no new z probes run this round.

## Files changed Round38

- src/Actors/ParticleEffects.cs — empty FadeOut target lifetime hold.
- tests/.../PuffFumeR60Tests.cs — new empty-FadeOut 50 tick fact.
- tests/.../NightPlantsBR54Tests.cs — two new source-evidence facts (no existing expectation changed).
- docs (this file + SPLITSTAR/card §26). No commit.


## Probe agent follow-up — wide-aware capture/ROI + final double-window green

- **ScaredySporeR61Probe / PuffFumeR60Probe wide-aware pixel oracles**: the only remaining 16:9 fails were the probes hardcoding 800x600 and passing content coords straight to screenshot pixels. CaptureAsync now asserts `image.GetWidth/Height == DisplayServer.WindowGetSize()` (800x600 at 4:3, 1280x720 at 16:9). Added `ShotRect(contentRect, shot)` = `(content + WidescreenLayout.ContentOffset(visible)) * shot.Width / visible.X` (X/Y same scale) and applied it to Puff age30, Scaredy age30/age75 and the FumeCloud ROI (the latter had been accidentally passing in wide with an unmapped rect). Pixel assertions unchanged (same changed>=100/3 counts, same RGB tests).
- **PuffFume FadeOut assertion restored** to source-correct `ProjectileTrailCrossFades >= 1 && ActiveProjectileTrailCount >= 1` after the concurrent `_crossFadeHoldTicks` product fix; the active==0 text from Round37 was removed. Final PuffFume 49/0 x2 includes the product fix (not a probe-agent production change).
- **NightPlantsBR54Probe expectation corrections** (as listed above): 2000→1999 (4 actors), 1900→1899 (X and trap delta assertions kept), P16 hits3→2, and in0 now expected alive 270 / !AshDeathStarted; in3/inDoor/out3/out4 checks kept. 42/0 x2 both windows.
- **Final Round38 double-window runs (en, seed 20261213)**: ScaredySporeR61 **34/0 / 34/0**; PuffFumeR60 **49/0 / 49/0** (also rerun r38c/r38d twice 49/0 both); NightPlantsBR54 **42/0 / 42/0**. Logs: `runs/r38f_scaredysporer61_{43,169}`, `runs/r38f_pufffumer60_{43,169}`, `runs/r38f_nightplantsbr54_{43,169}`, `runs/r38c_pufffume60_*`, `runs/r38d_pufffume60_*`.
- Baseline after probe edits + concurrent product/test fix: build 0 err; Core **1881/0/0** (+3 concurrent facts); CoordinateGate PASS190; LevelIdGate PASS171; capability current; validate-data exit0 crossIssues=0; 1-1 selftest 239/0; golden 30/0. Logs `work/r14vis/r38/` + `work/r14vis/r14vis-*.log`.
- R92GraveCoinProbe 16:9 fixed-4:3-ROI shadow check remains as previously recorded (not part of this follow-up).
