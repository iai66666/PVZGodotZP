# W4 独立验证 #20 — 原版等价 / 机制 / 音频派（R141）

> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`（fresh 第二十轮，成员 `w4-review20-mechanism`）。
> 项目：`D:/all/项目/PVZGodotZP`。受审快照 `HEAD=a2334dcca9a568d266c22133f40ecee6c153935b`（短 `a2334dc`，父 `6ab5658`）。
> 只读边界：开工 `git status --porcelain` 为空；本席未改 production/test、未 commit；主仓唯一新增为本文件。本轮脚本/日志/独立重评分只在 `D:/all/项目/DSH工作区/work/r20mech/`、`runs/r20m_*`。
> 记号：`[S]`=`D:/all/项目/DSH工作区/work/pvz_research/_src/PvZ-Portable/src`（PvZ-Portable，GOTY 口径）；`[D]`=本仓源码/数据静态对照；`[P]`=本席 fresh 隔离 profile 真窗实跑（runner `--mute`，音频只到状态/CueLog，不是人耳/波形）。未运行原版 exe、未新反编译。

## 0. 结论（先给 lead）

**本轮机制/音频视角未发现新的、可坐实的 product FAIL；R17-M01 / R17-M02 仍关闭。** Round43 的四笔验证债（R151、R119、R127、R139）经本席 fresh 双窗复核全部闭合，且没有发现“改松阈值/掩盖真红”的实例。

- **快照只有验证侧改动**：`git diff --stat 6ab5658..HEAD` = 7 个文件；除 Round43 文档外，源码改动只在 `src/Dev/` 的 5 个探针文件（R151/R119/R127 两份/R139），**production/test/tools 无改动**；开工与落盘前 `git status --porcelain` 空。
- **fresh 实跑 42 个日志（含 2 个参数自误后重跑）**：40 个 exit0；首跑只有 2 个 exit1，均因本席未向专用探针传它自己的期待参数（R119 169 的 `--expect-wide=true`、R120 43 的 `--expect-locale=en`），补齐参数后分别 **80/0**、**50/0**，非 product FAIL。无 timeout。
- **Round43 四债 fresh 双窗全绿**：R151 **60/0 ×2**、R119(zh-Hans) **61/0 / 80/0**、R127 **189/0 ×2**、R139 **160/0 ×2**。
- **主链/旧探针 fresh 补跑全绿**：R164 89/0×2、R131 103/0×2、R134 101/0×2、R141Fog 67/0×2、R141Audio 67/0×2、R159 61/0×2、R160 47/0×2、R140 12/0×2、R120 50/0×2、R139FlagWave 6/0、R146 54/0、R150 34/0、R155 29/0。
- **音频旧探针 fresh 全绿（状态/CueLog 层）**：R45 33/0、R50 20/0、R47 11/0、R48Parity 13/0、R49 15/0、R51 save 2/0 + load 13/0、R118PoolAudio 24/0、NightMusicR60 36/0、EarlyMusicR52 13/0。
- **新方法（独立于探针自报统计）**：对 fresh R139 宽屏 PNG 逐像素重算：mask 后 23/23；**若按 r43 前 oracle 不 mask，则 21/23（2 条 FPS 数字污染假红）**；被 mask 掉的 `cover|label` 变化像素全部落在 **x=64..91, y=648..667**（FPS/TPS 文字），无一条在标签/遮挡体上 → Round43 的 mask 既必要也仅及 FPS ROI。另用旧/新 nearWhite 谓词对 fresh R119 宽屏截图重算：旧谓词 8 像素（青蓝 caustic 235..239/254..255/255），新谓词 0，确认不是白洞。

## 1. 本轮 fresh 实跑（全部本席启动，新 tag/独立 profile）

统一 runner：`D:/all/项目/DSH工作区/work/r142-chooser-rerun.ps1`（`-Tag r20m_* -Locale en -Resolution 800x600|1280x720 [-Wide] -Scene … -TimeoutSec 300 -NoBuild`）；需透传探针专属 `--expect-*` 的用 `work/r13vis/r13vis-runner.ps1 -Extra …`。每 tag 独立 APPDATA/LOCALAPPDATA/TEMP/profile，`--mute`，HD off，非全屏，默认 seed 20261213（R119 用 zh-Hans）。批量：`work/r20mech/run-batch.ps1` + `specsA/B/C1/C2.txt`。

| 检查 | 800×600 | 1280×720 -Wide | 证据（相对 `D:/all/项目/DSH工作区/`） |
| --- | ---: | ---: | --- |
| R151SplitStarDiggerProbe | **60/0** exit0 | **60/0** exit0 | `runs/r20m_151_43/run.log`、`runs/r20m_151_169/run.log` |
| R119PreviewHintProbe（zh-Hans） | **61/0** exit0 | **80/0** exit0（`-Extra --expect-locale=zh-Hans --expect-wide=true`） | `runs/r20m_119_43/run.log`、`runs/r20m_119_169b/run.log` |
| R127ThreepeaterPreviewEdgeProbe | **189/0** exit0 | **189/0** exit0 | `runs/r20m_127_43/run.log`、`runs/r20m_127_169/run.log` |
| R139HealthOverlayProbe | **160/0** exit0 | **160/0** exit0 | `runs/r20m_139_43/run.log`、`runs/r20m_139_169/run.log` |
| R164BurnReview5Probe | **89/0** exit0 | **89/0** exit0 | `runs/r20m_164_43/run.log`、`runs/r20m_164_169/run.log` |
| R131HitFxLayerProbe | **103/0** exit0 | **103/0** exit0 | `runs/r20m_131_43/run.log`、`runs/r20m_131_169/run.log` |
| R134ProjectileRowLayerProbe | **101/0** exit0 | **101/0** exit0 | `runs/r20m_134_43/run.log`、`runs/r20m_134_169/run.log` |
| R141FogProbe | **67/0** exit0 | **67/0** exit0 | `runs/r20m_fog_43/run.log`、`runs/r20m_fog_169/run.log` |
| R141AudioProbe | **67 checks/0** exit0 | **67/0** exit0 | `runs/r20m_audio_43/run.log`、`runs/r20m_audio_169/run.log` |
| R159World4Level410Probe | **61/0** exit0 | **61/0** exit0 | `runs/r20m_159_43/run.log`、`runs/r20m_159_169/run.log` |
| R160World4YetiReplayProbe | **47/0** exit0 | **47/0** exit0 | `runs/r20m_160_43/run.log`、`runs/r20m_160_169/run.log` |
| R140PoolConveyorProbe | **12/0** exit0 | **12/0** exit0 | `runs/r20m_140_43/run.log`、`runs/r20m_140_169/run.log` |
| R120ProgressZProbe（`--expect-locale=en --expect-hd=false`） | **50/0** exit0 | **50/0** exit0 | `runs/r20m_120_43b/run.log`、`runs/r20m_120_169/run.log` |
| R139FlagWaveDelayProbe | **6/0** exit0 | 未跑 | `runs/r20m_139flag_43/run.log` |
| R146VasebreakerProbe | **54/0** exit0 | 未跑 | `runs/r20m_146_43/run.log` |
| R150TacoEndToEndProbe | **34/0** exit0 | 未跑 | `runs/r20m_150_43/run.log` |
| R155PogoMagnetProbe | **29/0** exit0 | 未跑 | `runs/r20m_155_43/run.log` |
| AudioRngR45Probe | **33/0** exit0 | 未跑 | `runs/r20m_r45_43/run.log` |
| FoleyLiveProgressR50Probe | **20/0** exit0 | 未跑 | `runs/r20m_r50_43/run.log` |
| FoleyPauseR47Probe | **11/0** exit0 | 未跑 | `runs/r20m_r47_43/run.log` |
| FoleyResumeParityR48Probe | **13/0** exit0 | 未跑 | `runs/r20m_r48p_43/run.log` |
| FoleyResumeLiveR49Probe | **15/0** exit0 | 未跑 | `runs/r20m_r49_43/run.log` |
| FoleyReloadR51Probe（save/load 两进程） | **2/0 + 13/0** exit0 | 未跑 | `runs/r20m_r51_save/run.log`、`runs/r20m_r51_load/run.log` |
| R118PoolAudioProbe | **24/0** exit0 | 未跑 | `runs/r20m_r118pa_43/run.log` |
| NightMusicR60Probe | **36/0** exit0 | 未跑 | `runs/r20m_nightmusic_43/run.log` |
| EarlyMusicR52Probe | **13/0** exit0 | 未跑 | `runs/r20m_earlymusic_43/run.log` |

- 42 个 `r20m_*` 日志中 40 个 `===== META exit=0 timedOut=False`；仅 `r20m_119_169`、`r20m_120_43` 两个首跑 exit1，原因见 §3.2 与 §5 的 harness 参数说明；其专属重跑已绿。
- 汇总脚本逐行读 `run.log` 的 SUMMARY 并核对 META exit。`r20m_120_43`（未带 expect 参数）报 `R120 FAIL 3-1: locale matches expectation ... locale=zh-Hans isChinese=False`；不是产品回归。

## 2. Round43 四笔验证债 — 逐项复核

### 2.1 R151SplitStarDiggerProbe：旧期望 470 是过期，411 与源一致

- `[D]` `src/Dev/R151SplitStarDiggerProbe.cs:421-424` 现断言 `riseNode.ZIndex == ActorRenderOrderRules.ZombieEffectZ(dz)` 且 `== dn.ZIndex + 1`。`ActorRenderOrderRules.cs:61-62` → `RowBandZ.At(row, ZombieBodySlot+offset=1)`；`World4Digger.cs:249-250,311-312` 正是用该 z 发 `digger_rise`/dirt reanim。`RowBandZ.cs:53,66`：old `Particle(row)=row*100+70`，row4=470；现在 actual=411（row4 body 410 +1）。
- `[S]` `work/pvz_research/_src/PvZ-Portable/src/Lawn/Zombie.cpp:2733,2776`：`AddPvzpParticle(... mRenderOrder + 1, PARTICLE_DIGGER_RISE)`，`AddReanimation(... mRenderOrder + 1, REANIM_DIGGER_DIRT)`。所以 **411（actor+1）是源值**，旧 `RowBandZ.Particle` 期望是 Round15 前的旧实现残留；此次更新没有改产品/阈值，只是把断言对齐源与现有实现，且同时保留 actor+1 双证。
- `[P]` 双窗均 **60/0**；日志原文：`R151 PASS r152 TUNNELING->RISING: ... rise=69.5,508 z=411 expected=(69.5,508) actorZ=410`。

### 2.2 R119PreviewHintProbe：Dave 对话跳过 + DaveShift 重寻址 + neutral-white 谓词均成立

- `[D]` 新路径 `R119PreviewHintProbe.cs:145-166` 在 `Phase==Intro && rt.DaveDialogueActive` 时调用 `rt.AdvanceDaveDialogue()`（与真实玩家点击同路径）；fresh 双窗均 `R119 DAVE advanced lines=5 phase=Battle battle=True`。
- `[D]` 新寻址 `R119PreviewHintProbe.cs:311-325`：`SeekTo(2600)` 若 `EffectiveCutsceneTick<2600 && DaveShiftTicks>0` 再 `SeekTo(2600+DaveShiftTicks)`（3500 同理）。`[P]` observations（`runs/r20m_119_169b/r20m_119_169b_observations.jsonl`）给出：`preview_intro_mid timelineTick=5100, cutsceneTick=2600, rawCamera=124.85, stageCamera=104.96651`；`preview_intro_end timelineTick=6000, cutsceneTick=3500, rawCamera=380, stageCamera=247`；4:3 同 tick rawCamera 124.85/380。与 RL19 记录的“历史绿灯镜头钟”一致，采样的是同一有效 cutscene tick，不是拿早期 House 帧凑绿。
- `[D]` `R119PreviewHintProbe.cs:205-208` 把 nearWhite 改成 `min(R,G,B)>=235 && spread<=10 && B>=232`（中性占位白）；`[P]` 本席用 Python 对 fresh `runs/r20m_119_169b/r20m_119_169b_preview_intro_end.png` 的重采样区重算：旧谓词=**8** 像素，全部是 `(237..239,254..255,255)` 的青色 caustic 亮点；新谓词=**0**；区域 avg=(109.3,228.6,253.4)，22176 px，水位/三角形/clip 断言照旧通过。不是白洞，是旧谓词把合法水光误当白。
- `[P]` 43 **61/0**，169 **80/0**（zh-Hans）。首跑 `r20m_119_169` 的 60/1 只因专用探针自己的 `_expectWide` 默认 false（runner 的 `-Wide` 给的是 `--wide=1`）；用 `--expect-locale=zh-Hans --expect-wide=true` 重跑即 80/0，属参数漏传、非产品。

### 2.3 R127ThreepeaterPreviewEdgeProbe：settle 夹具消除全窗截图竞态，几何断言未改

- `[D]` `R127ThreepeaterPreviewEdgeProbe.cs:276-300` `WaitForSettledViewportAsync(label, stableFrames=3, maxFrames=240)`：`_Process` 开着逐帧取 viewport，要求连续 3 帧 RGBA 完全相同才继续；第一次在 Preview battle 截图前，第二次在 SelectBattleCard 的 HUD 选中暗化后；几何/alpha/头数断言未动。
- `[P]` fresh 双窗均 **189/0**。日志 `SETTLE preview_battle frames=4 stable=3 window=800x600`、`SETTLE preview_selected_battle frames=4 stable=3`（169 同，window=1280x720）。A23 正常小框：43 `ghost 68x78 count=2850 / grid 68x78 count=2839 / body 46x57 count=1242`；169 `ghost 82x92 count=4084 / grid 82x92 count=4074 / body 55x68 count=1781`，不再是 RL19 的整窗 62k/90k 假红。

### 2.4 R139HealthOverlayProbe：仅屏蔽动态 FPS/TPS ROI；独立重评分证明 mask 必要且无越界

- `[D]` `R139HealthOverlayProbe.Sections.cs:441-451,464`：CoverTest 逐像素循环仅跳过 `px<200 && py>=600`（4:3 h=600 时为空，4:3 oracle 原样）；阈值 `CheckAbove >=.48` / `CheckBelow <=.42` / `overlap>=40` 未动。
- `[P]` fresh 双窗 **160/0**。本席新写 `work/r20mech/r20_rescore_r139_detail.py`，不读探针统计、直接读 23 case×4 张 PNG 重算 delta>2：
  - `r20m_139_169` mask（同 r43 ROI）后 **23/23**；**不 mask 则 21/23**：仅在 `r141_above_plant_hp_own_peashooter`（ratio 0.349）与 `r141_below_next_row_projectile_0_to_1`（0.646）两条假红，因为 FPS 数字在四张截图间变化。
  - 被 mask 的 `coverPaints|labelPaints` 差异像素跨全部 23 case 共 9292 px；**bbox=(64,648)-(91,667)**，`x>100` 0 px、`y<640` 0 px — 全部在 FPS/TPS 文字区，**无一像素是健康标签或遮挡体**（不是把真标签裁掉凑绿）。
  - mask 后样例：row4→5 overlap=485 visible=87 ratio=.084；row3→4 overlap≈486 visible≈89 ratio≈.079；与 RL19 visual 的独立 masked 统计一致。`r20m_139_43` 重评分 23/23 且 skipped=0（4:3 mask 为 no-op）。

## 3. 主链 / 旧探针复核（[P]）

- **R164 89/0×2**：覆盖 R17-M01（真实 4-1 Plantern `lantern_shine` 594，Fog 593 < AboveFog 594 < TopUi 595）、R17-M02（CursorPreview=TopParticle 591、preview 早兄弟）、Fog/TOP/Powie/Dancer 槽 seam（与 RL19 相同 89 条断言集）。`r20m_164_{43,169}/run.log`。
- **R131 103/0×2、R134 101/0×2、R141Fog 67/0×2**：命中层/弹体行带/Fog 层回归通过。`r20m_131_*`、`r20m_134_*`、`r20m_fog_*`。
- **R159 61/0×2、R160 47/0×2**：4-10 Stormy/Yeti 重玩（含 R13 的 F-08 transition tick、rain/暂停 N-02、传送带顺序等既有断言）fresh 通过。
- **R140 12/0×2**：转场 tick 改动后的 conveyor 顺序；**R146 54/0** 4-5 Vasebreaker；**R150 34/0** Taco E2E；**R155 29/0** Pogo/Magnet；**R139FlagWave 6/0**；**R120 50/0×2**（Progress Z，locale 参数见 §5）。
- **音频（全为状态/CueLog 层，`--mute`）**：R45 33/0（Foley 元数据/共享 RNG 抽签）；R50 20/0（真实 pause→存档→续放进度）；R47 11/0（pause 下 hit/groan/silent 语义）；R48Parity 13/0；R49 15/0（live resume 快照）；R51 save 2/0 + load 13/0（跨进程 reload）；R118PoolAudio 24/0（3-1 池 audio 真窗）；NightMusicR60 36/0（scheme2 动态层）；EarlyMusicR52 13/0；R141Audio 67/0×2（Fog route/三层/同步/雨雷/Stormy Foley）。
- **静态补核 MuteOnPause**：`[S]` `PvzpLib/PvzpFoley.cpp:47,66,82,87,133` 中 flags 含 bit 0x04 的行恰为 5 行：`FOLEY_JACKINTHEBOX 7U`、`FOLEY_DIGGER 7U`、`FOLEY_RAIN 5U`、`FOLEY_GRAVEBUSTERCHOMP 4U`、`FOLEY_DANCER 6U`（`FoleyFlags：LOOP=1, ONE_AT_A_TIME=2, MUTE_ON_PAUSE=4`，`PvzpFoley.h:39-46`）。`[D]` `src/Actors/FoleyCueTable.cs:197,219,226,248,276` 的 5 个 `muteOnPause:true` 逐项一致；`AudioDirector.cs:1942-1993` 有 pause 入/出的 `MuteOnPauseFoley/Resume`。未做这 4 类（除 rain 外）的独立真声播放测试（见 §5）。

## 4. 新方法 / 新观察

1. **独立重评分而非复述探针**：自写 Python 对 fresh R139 宽屏 PNG 做 mask/no-mask 两套重算，既确认 R43 的 mask 确实把 2 条 FPS 假红变绿，也确认 mask 内不含 legit cover/label 像素（全在 x64..91,y648..667）。这是本轮对“Round43 是否改松 oracles”的实质回答。
2. **旧谓词/新谓词逐像素对照 R119**：自算 old nearWhite=8（青蓝 caustic 8 px）、new=0，确认谓词变更不是掩盖白洞；并读 observations 检查被寻址后的 `cutsceneTick/rawCamera` 与历史绿钟相同。
3. **补跑 RL19 机制席未跑的音频旧探针**：R47/R48Parity/R49/R51/R118PoolAudio/NightMusicR60/EarlyMusicR52 均 fresh；没有观察到音频状态回归。
4. **源码 flags 枚举**：把原版 `PvzpFoley.cpp` 中 `mFoleyFlags & 4` 的全部行与端口 MuteOnPause 集合对照，5/5 一致。
5. 未新写自定义/副本探针（本轮无 `[W]`；全部 `[P]` 来自官方探针）；未换 seed。

## 5. 首跑自误 / 非产品红（必须如实记录）

- `r20m_119_169` 首跑 **60/1 exit1**：`R119 FAIL preview: viewport mode matches launch resolution ... expectedWide=False visible=1066x600 half=133 root=(133,0)`。因 R119 专用探针只认 `--expect-wide=true`，通用 runner `-Wide` 只传 `--wide=1`。用 r13vis runner `-Extra '--expect-locale=zh-Hans --expect-wide=true'` 重跑 `r20m_119_169b` → **80/0 exit0**。不是产品回归。
- `r20m_120_43` 首跑 **49/1 exit1**：`R120 FAIL 3-1: locale matches expectation (zh draws localized level text on the HUD) detail=locale=zh-Hans isChinese=False`。R120 探针的 `_locale` 默认 zh-Hans、只认 `--expect-locale=`，不读 runner 的 `--locale=`；带 `--expect-locale=en --expect-wide=false --expect-hd=false` 重跑 `r20m_120_43b` → **50/0 exit0**；169 带同族参数 → **50/0**。不是产品回归。
- 除以上两条参数自误外，其余 40 个 r20m 日志均 exit0、无 FAIL 行。

## 6. 未验 / 限制（不得当发布 PASS）

- 未由本席重跑 build / Core / golden / validate-data / selftest / CoordinateGate / LevelIdGate / capability（沿用作者/其它席位的门禁记录，未冒充本席复测；本席只核了快照 diff 与 fresh 真窗探针）。
- 只跑 en（R119 为 zh-Hans）、HD off、非全屏、默认 seed 20261213；未换 seed、未跑 1920×1080、未跑 HD on / 全屏 / 中文其它探针；未跑 50 关全量、全角色×全互动矩阵、自然 20/30 波完整通关、长时高倍速。
- 音频只有状态/CueLog 层（runner `--mute`），不是人耳/波形验证；MuteOnPause 除 RAIN 外的 4 行仅静态 flags 对照，未逐一真声/暂停恢复实测。R141Audio 的 Stormy 雨雷是状态/CueLog；不是听感。
- 未复跑全部旧探针（如 R69/R70、R129、R142、R123、R156、R124、R60 等本轮未跑）；本报告只对 §1 表列出的 fresh 结果负责。
- R139 4:3 未受 mask 影响（y>=600 不存在）；但本席未跑 R139 多轮 stress，只有新鲜 1 次 4:3 + 1 次 169。
- 未跑原版 exe、未新反编译；`[S]` 为 PvZ-Portable GOTY 口径参照。

## 7. 判定

**本席第二十轮机制/音频范围：PASS（已跑范围未发现新 product FAIL）。** Round43 的 R151/R119/R127/R139 四笔验证债 fresh 闭合；主链 R164/R131/R134/R141Fog/R141Audio/R159/R160 与新增旧探针 R140/R120/R146/R150/R155/R139FlagWave/R45-R52/R118PoolAudio/NightMusic/EarlyMusic 全部通过；R17-M01/M02 保持关闭。此结论不能替代全量发布门禁与其它席位/§6 未验项的汇总。

## 8. 证据索引（相对 `D:/all/项目/DSH工作区/`，除非绝对路径）

- 快照：`D:/all/项目/PVZGodotZP` HEAD `a2334dcca9a568d266c22133f40ecee6c153935b`；`git diff --stat 6ab5658..HEAD` 7 files（5 `src/Dev` 探针 + Round43 docs + SPLITSTAR docs）；开工/落盘前 `git status --porcelain` 空。
- fresh runs：`runs/r20m_151_{43,169}`、`r20m_119_43`、`r20m_119_169b`、`r20m_127_{43,169}`、`r20m_139_{43,169}`、`r20m_164_{43,169}`、`r20m_131_{43,169}`、`r20m_134_{43,169}`、`r20m_fog_{43,169}`、`r20m_audio_{43,169}`、`r20m_159_{43,169}`、`r20m_160_{43,169}`、`r20m_140_{43,169}`、`r20m_120_43b`、`r20m_120_169`、`r20m_139flag_43`、`r20m_146_43`、`r20m_150_43`、`r20m_155_43`、`r20m_r45_43`、`r20m_r50_43`、`r20m_r47_43`、`r20m_r48p_43`、`r20m_r49_43`、`r20m_r51_save`、`r20m_r51_load`、`r20m_r118pa_43`、`r20m_nightmusic_43`、`r20m_earlymusic_43`（每目录 `run.log`）；首跑参数自误历史目录 `r20m_119_169`、`r20m_120_43`（不计绿）。
- 批量/重评分脚本：`work/r20mech/run-batch.ps1`、`specsA.txt`、`specsB.txt`、`specsC1.txt`、`specsC2.txt`、`out/`；`work/r20mech/r20_rescore_r139.py`、`r20_rescore_r139_detail.py`、`r20_r119_whites.py`。
- 关键日志原文：`runs/r20m_151_169/run.log`（`rise=69.5,508 z=411 ... actorZ=410`）；`runs/r20m_119_169b/run.log`（`SUMMARY ... pass=80 fail=0 ... wide=True`、`DAVE advanced lines=5`）；`runs/r20m_127_169/run.log`（`SETTLE preview_battle frames=4 stable=3`、`A23 ... ghost ... 82x92 count=4084`）；`runs/r20m_139_169/run.log`（`R139 SUMMARY ... pass=160 fail=0`）。
- 源码锚点：`[D]` `src/Dev/R151SplitStarDiggerProbe.cs:421-424`、`src/Actors/ActorRenderOrderRules.cs:61-62`、`src/Actors/World4Digger.cs:249-250,311-312`、`src/Core/RowBandZ.cs:53,66`、`src/Dev/R119PreviewHintProbe.cs:145-166,205-208,311-325`、`src/Dev/R127ThreepeaterPreviewEdgeProbe.cs:276-300`、`src/Dev/R139HealthOverlayProbe.Sections.cs:441-451,464`、`src/Actors/FoleyCueTable.cs:197,219,226,248,276`、`src/UI/Audio/AudioDirector.cs:1942-1993`；`[S]` `work/pvz_research/_src/PvZ-Portable/src/Lawn/Zombie.cpp:2733,2776`、`.../PvzpLib/PvzpFoley.cpp:47,66,82,87,133`、`.../PvzpLib/PvzpFoley.h:39-46`。
