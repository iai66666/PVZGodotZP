# W4 独立验证 #12 — 视觉 / 坐标 / 宽屏派（R141）

> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`（fresh 第十二轮，成员 `w4-review12-visual`）。
> 项目：`D:/all/项目/PVZGodotZP`。受审快照：`HEAD=609ac93e7c9e99f36452408e9d86e916b810c8c0`（609ac93，2026-12-24 06:34:12 +0800，`fix(r141): complete MowDown source table — Balloon/Pogo head-at-T + 13 missing generic mowerSquash types, type head/arm images, armor drop before squash`）。开工 `git status --porcelain` 为空；落本报告前另两席已新增 `docs/INDEPENDENT_REVIEW12_DATA_R141.md`、`docs/INDEPENDENT_REVIEW12_MECHANISM_R141.md`（非本席所写）。
> 只读边界：未改 production/test、未 commit；主仓唯一新增为本报告。独立探针草稿、脚本、日志只在 `D:/all/项目/DSH工作区/work/r12vis/` 与 `runs/r12vis_*`（work-only，不在主仓）。
> 口径：`[S]`=`D:/all/项目/DSH工作区/work/pvz_research/_src/PvZ-Portable/src`；`[P]`=本席本轮 fresh 真窗实跑；`[D]`=读取本仓数据/源码静态核对。未运行原版 exe/录像，未新反编译。
> 已读：`docs/FIDELITY_GATES.md` 全文；`docs/USER_BUG_LEDGER_W1_W3.md` 全 440 行（§2/§3/§6 V0–V9）；RL11 三席（`INDEPENDENT_REVIEW11_VISUAL_R141.md` 全文，DATA/MECH 结论）；前 1–10 轮 VISUAL 报告逐份抽取标题/结论行（非全文重读）；`W4_REVIEW11_ALLTYPE_MOWER_R172.md`、`W4_REVIEW10_NEWSPAPER_MOWER_R171.md`、`W4_GOLDEN_RECORD_R141.md` 全文，`W4_LEVEL410_R141.md` 仅标题/索引；本轮 `git show HEAD` 的 production/probe/test diff；[S] 的 Zombie.cpp / particle JSON。

## 0. 结论（先给 lead）

**PASS（第十二轮视觉/坐标/宽屏，限本席已跑范围）：未发现新的、已坐实的视觉/坐标/宽屏 FAIL。** 同时整体仍不是发布 PASS——未验项见 §5。

1. **官方 R164 fresh 双窗**：`R164BurnReview5Probe`（含 Round24 新增 Scene G：Balloon/Pogo T 头、Z07–Z10 51-tick squash）在 800×600 与 1280×720 `-Wide` 均 **71 PASS / 0 FAIL、exit0**；即 Round24 主路径在本席 fresh 双窗独立重跑通过（不是引用提交者的 71/0）。
2. **前 11 轮视觉回归**：fresh 重跑 12 个视觉/宽屏探针 ×2 窗 = **24 run 全部 exit0、fail=0**，每窗 700 checks（24 run 共 1400）；矩阵见 §4。无历史视觉 bug 复现。
3. **基线全绿**：build exit0 / 0 errors；Core **1874 passed / 0 failed / 0 skipped**；CoordinateGate PASS 189 files；LevelIdGate PASS 170 files；capability current；隔离 `--validate-data` exit0（`levels=50 plants=49 zombies=33 actors=82 … crossIssues=0`）；1-1 selftest **239/0**；save golden **30/0**。
4. **Round24 静态源/数据复核未发现新视觉差异**：`actors.json` 33 个僵尸中 23 个普通分支行都有 `mowerSquash`（8 帧 / 101 update / 51 tick / 8fps；与 Z_01 基表逐值一致），仍为 null 的恰是 7 个有意排除行 `{Z_13,Z_21,Z_23,Z_24,Z_25,Z_26,Z_33}`；新增/修正的各类型头/臂图与源 DropHead/DropArm override 对应，所引用 24 张图片在 startup_slice 均存在。源 `ZombieBalloonHead` 3 发射器（head 180/330/150..185/g90、hat 180/500/150..170/g90、propeller 同 hat）/`ZombiePogoHead` 2 发射器（PogoHead + `Zombie_paper_glasses`，源确有此第二发射器）与数据一致。
5. **未完成的自写独立探针不计 PASS**：按 lead「立即落盘、不再扩检查」的收敛指示，本席停在静态核对 + 官方探针；拟测的 armored T-drop 动态、Z14 Bobsled 崩溃后 walker、Dancer DropHead 图层等未跑完（§5）。

## 1. 实跑基线（HEAD 609ac93，本轮 fresh）

| 项 | 实测 | 证据（相对 `D:/all/项目/DSH工作区`） |
| --- | --- | --- |
| build `dotnet build PVZGodotZP.sln -c Debug` | exit0，0 errors，77 既有 warnings | `work/r12vis/r12vis-build.log` |
| Core `dotnet test …Core.Tests --no-build` | exit0，**1874 passed / 0 failed / 0 skipped** | `work/r12vis/r12vis-core.log` |
| CoordinateGate | exit0，PASS 189 files scanned | `work/r12vis/r12vis-coordinate.log` |
| LevelIdGate | exit0，PASS 170 files scanned | `work/r12vis/r12vis-levelid.log` |
| capability `--check` | exit0，current | `work/r12vis/r12vis-capability.log` |
| `--validate-data`（隔离 APPDATA/profile，headless） | exit0，`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=8 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `work/r12vis/r12vis-validate-data.log` |
| 1-1 `--selftest` headless | exit0，`LEVEL SELFTEST done passes=239 failures=0` | `work/r12vis/r12vis-selftest.log` |
| `tools/save_golden/run-save-golden.ps1` | exit0，`GOLDEN SAVE SUMMARY pass=30 fail=0`（2-5 KNOWN-REJECT 仍 reject，未被吞） | `work/r12vis/r12vis-save-golden.log` |

命令脚本：`work/r12vis/baseline-more.ps1`（隔离 APPDATA/LOCALAPPDATA/TEMP，`PVZ_EN_DIR`/`PVZ_CN_DIR` 指原版目录）。

## 2. 官方真窗运行（r142-chooser-rerun.ps1，全新 tag/隔离 profile，`-Locale en -TimeoutSec 300 -NoBuild`）

| Tag | 窗口 | Scene | 结果 | 日志 |
| --- | --- | --- | --- | --- |
| `r12vis_burn43` | 800×600 | `R164BurnReview5Probe.tscn` | **71 PASS / 0 FAIL**，exit0，11.8s | `runs/r12vis_burn43/run.log` |
| `r12vis_burn169` | 1280×720 `-Wide`（visible 1066×600） | 同上 | **71 PASS / 0 FAIL**，exit0，11.1s | `runs/r12vis_burn169/run.log` |

- 两窗 `R164 BURN SUMMARY tag=… pass=71 fail=0 wide=False/True`；差分输出摘要 `work/r12vis/r12vis_burn43.out`、`r12vis_burn169.out`。
- R164 覆盖确认（[P] fresh 双窗、非引用）：Scene E R10 Newspaper T 头+眼镜、T+51 臂 override；Scene F 单次有序 pass；Scene G Round24 六只（Balloon/Pogo/Z07/Z08/Z09/Z10）T/T+50/T+51 头臂粒子与 cue。71 项全 green。
- 官方 runner 自身未传 `--seed`（默认 20261213）；未跑 R129 多 seed（本席停在基线+矩阵+R164，见 §5）。

## 3. Round24 源/数据静态复核（[S]/[D]，只读）

- 源 [S] `Lawn/Zombie.cpp:8565-8652`：Boss 早退；Catapult/Zamboni 爆炸；puff 谓词表；普通分支 8625-8626 `DropShield(0U); DropHelm(0U);`；8627-8643 Flag/Pole/Newspaper+Balloon DropHead/Pogo DropHead+Altitude0；8645-8651 overlay+DropLoot。
- 源 [S] `3549-3639` DropHead 类型覆盖：NEWSPAPER→ZombieNewspaperHead；POGO→PogoBreak+PogoHead；BALLOON→hide anim_hat/hat+BalloonHead；Football→ZombieFootballHead；Dancer→ZombieDancerHead（且 3558-3561 `aRenderOrder = mRenderOrder - 1`）；Backup→ZombieBackupDancerHead + OverrideScale 1.05；Bobsled→ZombieBobsledHead；Ladder→ZombieLadderHead；Snorkel→Zombie_snorkle_head；Digger→ZombieDiggerHead；Dolphin→ZombieDolphinRiderHead。`3828-3881` DropArm override 表（Football leftarm_hand、Dancer Jackson outerarm hand、Backup dancer innerarm hand、Bobsled outerarm hand、Pogo/Balloon/Pole/Ladder/Dolphin outerarm hand、Digger arm、Newspaper paper_leftarm_lower 等）与 1235 附近 MowerSquash 头臂图核对一致。
- 源 [S] `9293-9301` UpdateMowered：loopCount>0 → DropHead(0) → DropArm(0) → DieWithLoot；`PogoBreak 1402-1428` 在 flags 无 16 时加 `PARTICLE_ZOMBIE_POGO`，清 HasObject、Shield、设置 Normal → MowDown 再复原 MOWERED（端口 ActorInstance.cs:1495 附近 + ActorSimulation.cs:644-651 按此）。
- [D] `src/Data/GameData/actors.json` 逐只 dump：Z_01..Z_12, Z_14, Z_16, Z_17, Z_19, Z_22, Z_27..Z_32 = 23 普通行非空；Z_13/Z_21/Z_23/Z_24/Z_25/Z_26/Z_33 = 7 null。所有 mowerSquash 8 帧、rate8、update101、duration51；逐字段 diff 与 Z_01 相同；Z10 head scale 0.84，Z09 0.8（与源 1.05×0.8 一致）。类型图：Z08 FootballHead/football_leftarm_hand、Z09 DancerHead/Jackson_outerarm_hand、Z10 BackupDancerHead/dancer_innerarm_hand、Z14 BobsledHead/bobsled_outerarm_hand、Z12 Zombie_snorkle_head、Z17 BalloonHead、Z18 DiggerHead/DiggerArm、Z19 PogoHead/outerarm_hand、Z20 YetiHead/yeti_outerarm_hand、Z22 LadderHead/outerarm_hand。
- [D] 源粒子 JSON（asset-pipeline 解码）与端口 Head/Extras 数值核对：ZombieBalloonHead 3 emitters = head dur180/ground90/speed330→3.3/angle150..185/spin±720/scale.8；hat dur180/g90/500→5.0/150..170/spin±1720/collisionSpin -300..-350；propeller dur180/g90/500→5.0/150..170/spin±5720；ZombiePogoHead 2 emitters = PogoHead(同 head 数值) + Glasses (`reanim/Zombie_paper_glasses.png`, 180/g90/5.0/150..170/±1720)。端口 `DamageStates.headParticle/headParticleExtras` 同值（含 balloon hat/prop 两项）。
- [D] 资产存在性：`startup_slice/images/particles/` 与 `reanim/textures/reanim/` 中实际存在上述 24 张图片（含本轮新增 ZombieLadderHead.png、Zombie_snorkle_head.png、Zombie_football_leftarm_hand.png、Zombie_Jackson_outerarm_hand.png、Zombie_dancer_innerarm_hand.png、Zombie_bobsled_outerarm_hand.png 等），无「数据引用但贴图缺失」路径。
- [D] 护甲预清 `ActorInstance.ApplyDamage`（861-875）：`kind==Mower && MowerSquash != null` 先把 Shield/Helmet health+type 归零且 suppression=false，再走 generic 伤害；`Actor.ApplyArmorLayer/ApplyArmorDepleted`（Actor.cs:475-531）每帧按 health→0 触发隐藏甲轨/恢复头发/释放 drop 粒子，因此代码形态上不会因预清而跳过原 DropHelm/DropShield 的视觉粒子。**该项本席只做静态阅读；其动态坐实由 DATA 席 `INDEPENDENT_REVIEW12_DATA_R141.md` 的 11/0×2 独立探针承担，本席未亲跑、不计本席 PASS。**
- 另 [D] 读到 MECHANISM 席本轮 `M12-01`（Z_07 盾被 mower 命中时 `CueLog` 多 `shield_hit`）——属音频席已坐实的旧根 FAIL，本席不重复认领；它使整体「全类型 MowDown 无缺口」不能签 PASS。

## 4. 旧视觉探针 fresh 双窗矩阵（本轮新 tag `r12vis_*`，官方 runner，profile/APPDATA 全新）

| Probe | 800×600 | 1280×720 -Wide |
| --- | ---: | ---: |
| R151 SplitStarDigger | 60 / 0 | 60 / 0 |
| R160 World4YetiReplay | 47 / 0 | 47 / 0 |
| R161 Rake | 33 / 0 | 33 / 0 |
| R162 OrdinaryRake | 14 / 0 | 14 / 0 |
| R163 RakeBobsled | 9 / 0 | 9 / 0 |
| R159 World4Level410 | 61 / 0 | 61 / 0 |
| R141 Fog | 67 / 0 | 67 / 0 |
| R131 HitFxLayer | 103 / 0 | 103 / 0 |
| R142 ChooserStore | 37 / 0 | 37 / 0 |
| R127 ThreepeaterPreviewEdge | 189 / 0 | 189 / 0 |
| R155 PogoMagnet | 29 / 0 | 29 / 0 |
| R153 Pumpkin | 51 / 0 | 51 / 0 |

- 24 run 全部 `exit=0`、summary `fail=0`（每窗 700 checks；两窗 1400）。逐 run 日志 `runs/r12vis_<n>_{43,169}/run.log`；汇总 `work/r12vis/matrix-results.txt`（以 `MATRIX_DONE` 结尾）；矩阵脚本 `work/r12vis/matrix.ps1`。
- 这 12 个是 RL11 同口径视觉回归集；**不是前 12 轮全部探针**（历史全量约 67+ 配置），未跑项不计 PASS。
- 两窗均为真实 Windows 非 headless（日志头部 Godot OpenGL API、可见/窗口尺寸）；en、HD off、非全屏、seed 20261213。R164 汇总同为 71/0×2。

## 5. 未验 / 限制（不计 PASS）

- **未跑**：R129 多 seed/HD 边界（default/1618033988/987654321/424243）本席未重跑；R164 之外的 Round24 新路径独立真窗未完成——armored（Z03/Z07/Z08/Z02）T 的 drop 粒子坐标/层/隐藏轨、Z12 Snorkel 头 new image、Z14 Bobsled 崩溃后 walker mower、Z09/Z10 实际 mower 粒子，只有官方 R164 Scene G（部分 Z07-10）与本席静态核对，不能算我独立动态 PASS。
- **Dancer DropHead 图层线索（UNVERIFIED，不当 FAIL）**：[S] `Zombie.cpp:3558-3561` 对 Dancer DropHead 设 `aRenderOrder = mRenderOrder - 1`（低于其僵尸本体）；端口 `PlantZombieActors.cs:3236` 的 `SpawnLimbParticle` 对所有 limb 一律 `node.ZIndex = ZIndex + 1`（同排其他僵尸之上；`ActorRenderOrderRules.cs:47-51` 的压缩槽：row*10+1 zombie / row*10+2 limb）。该差异只静读源码，未完成真窗复现/同排遮挡对照，也不确定压缩槽如何精确承接源 -1；列此供下一轮换角度核实，**本席不据此判 FAIL**。
- **本席自写独立探针未完成**：`work/r12vis/repo/src/Dev/R12VisualMowerAuditProbe.cs` 是只读 work 副本上的草稿（按 lead 收敛指示停在编译前，未运行、未纳入任何统计）；未编译/未执行不代表任何通过或失败。
- 未跑原版 EN 1.0.0.1051 exe/录像；[S] 是本地 PvZ-Portable 源码，与 EN 1.0.0.1051 的二进制映射沿用项目归档证据（本轮未新反汇编）。
- 未做中文 / HD on / 全屏 / 1920×1080 / 高倍速；未完整自然对局 20 波；未测 50 关全量预览（DATA 席负责）；未跑前 12 轮全部探针。/ 未验 4-5/5-x 等未迁移关卡。
- 本席未重跑 MECHANISM/ DATA 两席的独立探针；对整体发布，采用 lead 汇总三席口径：至少存在 MECHANISM M12-01 的旧根音频 FAIL，因此不能以本报告 PASS 宣称发布 PASS。

## 6. 证据索引（相对 `D:/all/项目/DSH工作区`，除注明外）

- 主仓：`HEAD=609ac93e7c9e99f36452408e9d86e916b810c8c0`；本席唯一新增 `docs/INDEPENDENT_REVIEW12_VISUAL_R141.md`；未 commit、未改 production/test。
- 基线：`work/r12vis/r12vis-build.log`、`r12vis-core.log`、`r12vis-coordinate.log`、`r12vis-levelid.log`、`r12vis-capability.log`、`r12vis-validate-data.log`、`r12vis-selftest.log`、`r12vis-save-golden.log`、`baseline-more.ps1`。
- 官方 runner：`work/r142-chooser-rerun.ps1`；R164：`work/r12vis/r12vis_burn43.out`、`r12vis_burn169.out`、`runs/r12vis_burn43/run.log`、`runs/r12vis_burn169/run.log`。
- 视觉矩阵：`work/r12vis/matrix.ps1`、`work/r12vis/matrix-results.txt`、`runs/r12vis_<probe>_{43,169}/run.log`。
- 静态核对原文：主仓 `src/Data/GameData/actors.json`；`src/Actors/ActorInstance.cs:855-875,1487-1508`；`src/Actors/ActorSimulation.cs:538-592,625-652`；`src/Presentation/Actors/PlantZombieActors.cs:3072-3124,3179-3242`；`src/Presentation/Actors/Actor.cs:475-531`；`src/Actors/ActorRenderOrderRules.cs:47-51`；[S] `work/pvz_research/_src/PvZ-Portable/src/Lawn/Zombie.cpp:1402-1428,3507-3699,3701-3909,7546-7722,8565-8652,9293-9302`；`work/pvz_research/asset-pipeline/out/particles/{ZombieBalloonHead,ZombiePogoHead,ZombieNewspaperHead,MoweredZombieHead,MoweredZombieArm}.json`。
- 未完成草稿（work-only）：`work/r12vis/repo/src/Dev/R12VisualMowerAuditProbe.cs`（未编译/未运行，不计）。

## 7. 判定

**视觉 / 坐标 / 宽屏（本席、本轮已跑范围）：PASS — 未发现新的、已坐实的视觉/坐标/宽屏 FAIL。** R164 fresh 双窗 71/0×2、12 视觉探针 ×2 窗 24 run 全绿、基线 build/Core/gates/validate/selftest/golden 全绿；Round24 源码+数据静态核对未发现新视觉差异。**整体发布仍非 PASS**：本席大量新路径未动态验证（§5），且 MECHANISM 席已坐实 M12-01（shield_hit 多播）等旧根 FAIL。
