# Round43 — close the four Round19 validation debts (probe-only; no commit)

- Base HEAD `6ab5658` (nineteenth review docs). Scope: Round19 `INDEPENDENT_REVIEW19_{DATA,VISUAL}_R141` §4.1/§4.3/§4 and §3 debts. Only Dev probes + docs changed in Round43; **no production/test code changed**. No commit.
- The four debts were validation-side (old z expectation, Dave fixture, screenshot timing races, dynamic-FPS pixel pollution); no new product FAIL found.

## 1. R151SplitStarDiggerProbe — stale digger_rise z expectation

- Before: `riseNode.ZIndex == RowBandZ.Particle(dz.Row)` (row4 = 470) → 59/1 both windows; actual 411, actor 410.
- Source: `World4Digger.EnterRising` reports the world `digger_rise` particle at `ActorRenderOrderRules.ZombieEffectZ(actor)` (Zombie.cpp 2733/2776 mRenderOrder+1) = `RowBandZ.At(row, ZombieBodySlot+1)` = 400+10+1. Changed the condition to `ActorRenderOrderRules.ZombieEffectZ(dz)` **and** `riseNode.ZIndex == dn.ZIndex + 1` (title already said z=actor z+1).
- Result final code: `r43_r151_43` **60/0**, `r43_r151_169` **60/0**; log detail `z=411 actorZ=410`.

## 2. R119PreviewHintProbe (zh-Hans) — 3-1 Dave first-501 fixture + Dave-shift seeks + caustic-white detector

- `ReachBattle`: r132 added the source 3-1 first-adventure Dave line `first-501`; `runtime.Step()` freezes the Intro timeline while `DaveDialogueActive`, so the old loop stopped at Intro (37/3 failures level=3-1 phase=Intro battleTick=0). Added the same click path other probes use: in `LevelPhase.Intro && rt.DaveDialogueActive` call `rt.AdvanceDaveDialogue()` (logged `R119 DAVE advanced lines=5 phase=Battle`). 4:3 now reaches Battle: `r43c_r119_43` **61/0**.
- 16:9 also runs (historically not run in RL19 because of an argument error). After Dave was consumed, the intro preview still had two old-timing failures because r132's +2500 Dave shift changed what `SeekTo(2600/3500)` means: it landed at `EffectiveCutsceneTick=100` with camera -87, so the hole strip was empty (contentRect [130..-1.5]). Re-seek by `rt.DaveShiftTicks` when effective tick is short (2600→5100, 3500→6000): observations now match the historical green camera clock, `cutsceneTick=2600/3500, rawCamera=124.85/380, stageCamera=104.97/247`.
- That naturally advances `waterCounter` to 511/601 (vs historical 260/350). At intro_end a caustic twinkle now contains 8 pixels (237–239,254–255,255) that the old `nearWhite = R>=235&&G>=235&&B>=232` counter treated as an uncovered white hole. Background3.jpg's placeholder hole is neutral `255,255,255` (min 248, channel spread ≤7); refined `SampleContent`'s near-white predicate to **neutral placeholder white** (`min>=235 && max-min<=10 && B>=232`). The assertion `stats.nearWhite == 0` and the water colour thresholds were not changed.
- Result final code: `r43c_r119_43` **61/0**; `r43c_r119_169` **80/0**. Wide pass detail: intro_mid [−61.966..−1.5] 10224 px, intro_end [−131..−1.5] 22176 px, both neutral-nearWhite=0, blue averages.

## 3. R127ThreepeaterPreviewEdgeProbe — screenshot races around the Intro→Battle and selected-packet repaint

- Added `WaitForSettledViewportAsync(label, stable=3)`: while `LevelScene._Process` is ON, await frames and require 3 consecutive identical RGBA viewport images (DiffBox empty); throws after 240 frames. Geometry assertions were not touched (189 checks preserved).
- **First race (Round19):** runtime `Phase=Battle` is reached by explicit `runtime.Step` calls, but the last painted frame can still be the Intro "House" screen; it can flip to the Battle HUD mid-capture. Wait ⓵ runs after BootBattleAsync before `SetProcess(false)` (log `SETTLE preview_battle frames=4 stable=3`). First matrix: `r43_r127_43`/`_169` both 189/0.
- **Second race found by R43 stress (not Round19's):** first-wait stress 8 runs: `r43s_r127_169_2` **188/1** A23. The base screenshot had the bright/unselected seed packet while ghost_only had the selected-dark packet; the 60×84 HUD packet ROI (x=397..457,y=10..94, 4978 px) was added to ghostBox → x397..679,y10..279 count9062 instead of the real 82×92 ghost box x597..679,y187..279 count4084. Pixel sample THREEPEATER packet mean 154.4 (base) vs 38.5 (ghost_only). Cause: with `_Process` off the successful `SelectBattleCard` did not reliably repaint the HUD's selected darkening; a delayed repaint landed between base and ghost captures.
- **Fix:** wait ⓶ after `SelectBattleCard(THREEPEATER)` + `UpdatePreview` with `_Process` temporarily ON, until the viewport is settled again (log `SETTLE preview_selected_battle frames=4 stable=3`), then `SetProcess(false)` and run the isolated captures. Both waits only wait for paint; no threshold/bbox/alpha-check changed.
- Final code stress **11/11 runs 189/0**: `r43d_r127_169` (wide smoke) + `r43t_r127_{43,169}_{1..5}` (5×800×600 + 5×1280×720-wide) — every run 189/0. The pre-second-settle stress is kept as evidence of the fixed second race (`work/r14vis/r43/stress-r127.txt`; post-fix `stress-r127b.txt`).

## 4. R139HealthOverlayProbe — mask only the dynamic FPS/TPS ROI in the pixel-occlusion oracle

- Official pixel oracle (`CoverTestAsync`, the 23 above/below occlusion assertions) compares four full screenshots (base/cover/label/both) and computes overlap / visible / hidden / StrengthRatio. Even though `MenuSettings.ShowPerformanceStats=false` was set and `PERF stats visible=False source=r141-probe-pixel-isolation` logged, the wide 1280×720 frames still contained the bottom-left dynamic `FPS:n/TPS:n` readout; changing digits polluted whole-frame deltas (e.g. row3→4 ratio 0.511, row4→5 0.563 > Below 0.42).
- Probe-only fix: in the CoverTest RGBA loop skip screenshot pixels `x<200 && y>=600` (wide FPS ink is around x8–90,y648–680). **No product z/layers, no thresholds changed**: `CheckAbove >=0.48`, `CheckBelow <=0.42`, `overlap>=40` untouched; z/seam/structural checks untouched. At 4:3 the screenshot height is 600, so `y>=600` is empty and the 4:3 oracle is exactly the old one. Added a log line `C oracle mask: CoverTest excludes dynamic FPS/TPS pixels x<200 && y>=600 ...`.
- Final code results: wide **5/5 runs 160/0** (`r43_r139_169`, `r43t_r139_169_1..4`); 4:3 **3/3 runs 160/0** (`r43_r139_43`, `r43t_r139_43_1..2`). Masked wide stats now: row4→5 overlap=485 visible=87 hidden=398 coverPixels=1519 labelFootprint=1299 strengthRatio=.084 (matches RL19 independent re-score); row3→4 overlap=486 visible=89 hidden=397 ratio=.079. No R139 FAIL in any run.

## Baseline Round43 (after all probe edits)

- build 0 error; Core **1881/0/0**; CoordinateGate PASS 190 files; LevelIdGate PASS 171 files; capability report current; validate-data exit0 `crossIssues=0`; 1-1 selftest **239/0**; save-golden **30/0**.
- Logs: `work/r14vis/r43/{build-final,core,coordinate,levelid,capability}.log`, `work/r14vis/r14vis-{validate-data,selftest,save-golden}.log`; runner scripts `work/r14vis/r43/{first4,stress127,stress127b,stress139}.ps1`; result lists `first-run.txt`, `stress-r127.txt`, `stress-r127b.txt`, `stress-r139.txt`.
- Run tags (D:/all/项目/DSH工作区/runs): r43_r151_{43,169}; r43c_r119_{43,169}; r43_r127_{43,169}; r43d_r127_169; r43t_r127_{43,169}_{1..5}; r43s_r127_169_2 (pre-fix race evidence); r43_r139_{43,169}; r43t_r139_{169_1..4,43_1..2}.
- Files changed Round43: `src/Dev/R151SplitStarDiggerProbe.cs`, `src/Dev/R119PreviewHintProbe.cs`, `src/Dev/R127ThreepeaterPreviewEdgeProbe.cs`, `src/Dev/R127ThreepeaterPreviewEdgeProbe.Parts.cs`, `src/Dev/R139HealthOverlayProbe.Sections.cs`; docs this file + SPLITSTAR §28. No production/test; no commit.
