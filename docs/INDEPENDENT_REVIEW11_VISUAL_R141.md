# W4 独立验证 #11 — 视觉 / 坐标 / 宽屏派（R141）

> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`（fresh 第十一轮，成员 `w4-review11-visual`）。
> 项目：`D:/all/项目/PVZGodotZP`。受审快照：`HEAD=cbb8f2415d8d602b436b4b0dcb0d0518c80538bf`（`fix(r141): round-10 review — Z06 Newspaper MowDown head-at-T + newspaper arm override, single-pass mower loop, R129 bottom boundary`）；开工 `git status --short` 为空；本席唯一新增本文件（收尾时另有 DATA/MECHANISM 同轮 review 报告为 untracked，非本席所写）。
> 只读：未改 production/test、未 commit；work-only HEAD 副本、独立探针、截图/日志只在 `D:/all/项目/DSH工作区/work/r11vis/`、`runs/r11vis_*`（不在主仓）。
> 口径：`[S]`=本地 PvZ-Portable 源码 `work/pvz_research/_src/PvZ-Portable/src`；`[P]`=本席本轮 fresh 真窗实跑。未运行原版 exe/录像。

## 0. 结论（先给 lead）

**PASS（第十一轮视觉/坐标/宽屏）：未发现新 FAIL。**

- Round22 的 R10-M01/D1/V1（Z_06 Newspaper MowDown：命中 T 即 DropHead + 报纸头/眼镜双发射器 + limbs_pop；T+51 只发 MOWERED 报纸左臂图 override）经本席独立真窗探针 `R11VisualAuditProbe` 双窗 **20 PASS / 0 FAIL ×2**；官方 R164 fresh 双窗 **68 PASS / 0 FAIL ×2**。
- R10-M02 single-pass mower loop：同 tick 第二只 healthy 进入 TRIGGERED 分支（同 tick kills +2、chomp 49、随后 sticky 不再重复命中）独立 PASS；早于触发点的 headless 不被回扫（官方 R164 Scene F，本轮 fresh 68/0）。
- 新边界角度：已被普通伤害掉头的 Newspaper 被 **Running** mower 命中 → MowDown 的 DropHead 为 no-op（无第二个头/眼镜粒子、无额外 limbs_pop），DropShield 仍撕报 + surprise，T+51 仅 MOWERED 报纸臂 override —— 独立真窗 PASS。
- R10-P1 R129 底边：fresh 双窗 default / 1618033988 / 987654321 / HD424243 全部 0 fail；曾失败的 seed1618033988 3-7 Z_12#10 双窗 `state=(999,471)` 完全相同（无宽屏像素偏移），bottomHits 15/17 全部只落底边且 slot row=4 col=3；左/上也 0。8 个 R129 日志的所有边界接触仅 bottom(row4) 或 right(col4)。
- 回归：fresh 跑 12 个旧视觉探针 ×2 窗 = **24 run 全部 exit0、fail=0**。基线 build exit0 / Core 1869 passed 0 failed / CoordinateGate 189 / LevelIdGate 170 / capability current。

## 1. 方法 / 基线（本轮实跑）

- 已读：`docs/FIDELITY_GATES.md`（§0/§2 G1–G7/§4/§7）、`docs/USER_BUG_LEDGER_W1_W3.md`、`docs/INDEPENDENT_REVIEW10_VISUAL_R141.md`（RL10 全）、`docs/W4_REVIEW10_NEWSPAPER_MOWER_R171.md`、`docs/W4_REVIEW9_ATTACHED_DEATH_MOWER_R170.md`、`docs/ROUND22_R129_SOURCE_BOTTOM_BOUNDARY_R141.md`、`docs/W4_GOLDEN_RECORD_R141.md`、`docs/W4_LEVEL410_R141.md`；本轮 `git show HEAD` 的 production/probe/test diff。
- `dotnet build PVZGodotZP.sln -c Debug` → **exit0 / 0 errors**（185 既有 warning）；Core `dotnet test --no-build` → **1869 passed / 0 failed / 0 skipped**（`work/r11vis/r11vis-build.log`、`r11vis-core.log`）。
- `tools/fidelity/CoordinateGate.ps1` → PASS 189 files；`LevelIdGate.ps1` → PASS 170 files；capability `--check` → current（`work/r11vis/r11vis-coordinate.log`、`r11vis-levelid.log`、`r11vis-capability.log`）。
- 官方 runner `work/r142-chooser-rerun.ps1` 同等隔离口径；本席用 work-only `work/r11vis/r11vis-runner.ps1`（每 tag 独立 APPDATA/LOCALAPPDATA/TEMP/profile，`-NoBuild`）。
- 独立真窗探针：`git archive HEAD` → `work/r11vis/repo`（`assets_local` junction 指主仓，`.godot` 复制；只在该副本新增 `src/Dev/R11VisualAuditProbe.cs/.tscn`，work-only）；真实 `LevelScene.tscn` 1-1、Windows 非 headless、`Engine.TimeScale=0`、真实 `rt.Step()` 逐 100Hz tick；4:3 `window=800x600/visible=800x600`，16:9 `window=1280x720 -Wide/visible=1066x600`。结果 `runs/r11vis_probe_43/run.log`、`runs/r11vis_probe_169/run.log` 均 **20 PASS / 0 FAIL**、exit0。
- 新方法（相对前 10 轮）：(1) tick-driven 粒子逐 tick 量 age 增量（5 tick → age 1→6）并测实际位移，不只看节点存在；(2) 双窗逐帧整窗截图裁切放大，目检 T / T+25 / T+50 / T+51 / T+56；(3) 新增「先被普通伤害掉头、再被 Running mower 命中」的 mHasHead==false no-op 边界；(4) 同 tick 两只 healthy 的 TRIGGERED 分支（kills+2 / chomp49 / sticky）；(5) actor 移除后粒子独立存活并在源 180/180/60 tick 到期释放（无残留）；(6) R129 新种子/HD 双窗 + 全日志 boundary 边别断言。

## 2. Z_06 Newspaper MowDown — 独立 PASS

### 2.1 T / T+50 / T+51（真 READY mower：1-1 唯一可玩行 row2，full hp270/shield150/type2，Z_06 x=-17；双窗同值）

| 量 | 800×600 | 1280×720 -Wide | 源期望 [S] |
|---|---|---|---|
| hit tick T | `squash=True phase=Dying t=0/0 hp=0 shield=0/0`；`HeadDropped=True ArmDropped=False HeadDropPending=False HeadDropParticleRequested=True`；kills=1、mower_splat=1、newspaper_rip=1、zombie_died=1、surprise=1 | 同左（数值逐字段相同） | MowDown 8625-8651：DropShield→DropHead(0)→overlay/DropLoot；DropHead 3549-3565 报纸双发射器 |
| T 新增 limb | 3 个：`particles/ZombieHead.png`(G90,150..185,3.3,180t)、`reanim/Zombie_paper_glasses.png`(G90,150..170,5.0,180t)、`reanim/Zombie_paper_paper3.png`(DropShield 撕报)；前两个 `ManualStep=False`(tick-driven)、age=1 | 同左；世界坐标 head=(30.0057,269.5559)、glasses=(30.9566,268.1333)，与 43 **完全相同** | NEWSPAPER_HEAD 两发射器 + DropShield 报纸粒子 |
| 身体轨道 | `anim_head1` 不可见；可见名里 anim_head*/anim_hair*/anim_tongue* = 0；HiddenTracks 含 anim_head1/anim_head_look/anim_head_pupils/anim_head_jaw/anim_head_glasses/anim_hair/anim_hairpiece/anim_tongue/Zombie_mustache/Zombie_paper_paper | 同左 | SetupReanimForLostHead 3507-3512 隐藏全部头/发/舌 |
| T+5 tick | head age 1→6，xy (30.0057,269.5559)→(37.1651,258.0901)；glasses 1→6，xy (30.9566,268.1333)→(42.8702,249.5546)（每 host tick 恰 1 步） | 同左 | 每 100Hz tick UpdateParticle 一次 |
| T+50 | `ticks=50 updates=100`，未移除；HeadDropped=True ArmDropped=False；head+glasses 存活；无 arm 节点；surprise=1 | 同左 | 101 次 Update 才 loopCount，51 tick |
| T+51 | removed, phase Dead, `ticks=51 updates=101`；kills 仍 +1；surprise=0；新增恰 1 个 arm=`reanim/Zombie_paper_leftarm_lower.png`、G0、190..220、3.4、spin -90、emitX30、dur60、tick-driven、age1；`zombie_died` 累计 2；head90 count1、glasses count1 | 同左 | UpdateMowered 9293-9301：DropHead no-op→DropArm（3828-3848 MOWERED 参数 + 报纸左臂 override）→DieWithLoot |
| T+56 | head/glasses age=57，arm age=6，均在 tree；cue=2 | 同左 | 粒子在 app particle system 独立存活 |
| T+185+ | 三个粒子全部 Expired→释放，无残留 | 同左 | 源 Duration 180/180/60 |

- 真窗目检（放大拼图 `work/r11vis/mount43_newspaper_1.png`、`mount43_newspaper_2.png`、`mount169_newspaper_1.png`、`mount169_newspaper_2.png`）：before 头+报纸附着身体；T 身体进入 LawnMoweredZombie 首帧且 `anim_head*` 轨道已隐藏（可见的脸是刚生成 age1 的头部粒子）；T+25 压扁身体已无头，头与眼镜作为两个独立粒子飞起；T+50 同；T+51/T+56 actor 已移除，头部粒子落地（ground constraint），手臂飞出；43/169 同一 stage 世界坐标、无 +133 偏移。
- [S]：`Lawn/Zombie.cpp:8565-8651`（MowDown；8625 DropShield(0)，**8635-8638 NEWSPAPER DropHead(0)**，8645-8651 overlay+DROP Loot）、`3507-3526`（hide anim_head/hair/tongue）、`3549-3565`（NEWSPAPER_HEAD 双发射器）、`3828-3848`（MOWERED arm + `IMAGE_REANIM_ZOMBIE_PAPER_LEFTARM_LOWER` override）、`9293-9301`（UpdateMowered 只 DropHead no-op + DropArm）。端口：`src/Actors/ActorInstance.cs:1456-1487`（BeginMowerSquash T 掉头）、`1527-1548`（Complete 只 arm）；`src/Actors/ActorSimulation.cs:625-652`（T 事件+cue）、`559-592`（RNG/surprise 条件）；`src/Presentation/Actors/PlantZombieActors.cs:3072-3122,3177-3240`（damageStates 双发射器+extras tick-driven、arm image override）。

### 2.2 新边界：已 headless 的 Newspaper 被 Running mower 命中（独立 PASS）

- C0：先对 Z_06 做 `ApplyDamage(200, Normal, BypassShield)` → `died=False, hp=70, shield=150/2, HeadDropped=True, phase=Walking, IsAlive=True`，普通头掉落的 `ZombieHead` + `glasses` 两粒子存在（[P]）。
- C1：mower Idle；健康 Z_01 在 x=-17，headless Z_06 在 x=300 不重叠。C1b `Step()`（T1）→ Z_01 squash、kills=1、mower Running；Z_06 未被命中、IsAlive、x=300。
- 将 Z_06.X 设 -17 后下一 `Step()`（T2，Running 分支）：**C2** `sc.MowerSquashStarted=True, Phase=Dying, HeadDropped=True, ArmDropped=False, kills=2`；`zombie_died` cue 1→1（不变，无额外 limbs_pop）；`newspaper_rip` 0→1、`mower_splat` 1→2；新增 limb **恰 1 个** `reanim/Zombie_paper_paper3.png`（撕报），**0 个** ZombieHead/glasses；surprise=1。
- **C3** T2+50：`ticks=50 updates=100`，未移除，ArmDropped=False，HeadDropped=True；**C4** T2+51：removed `ticks=51 updates=101`，ArmDropped=True，kills=2；新增恰 1 个 `reanim/Zombie_paper_leftarm_lower.png`（MOWERED 报纸臂），无任何新增头/眼镜；diedCue 3→4（仅臂的 limbs_pop）。
- [S] 对应：`DropHead` 3514-3516 `!CanLoseBodyParts() || !mHasHead` 直接 return（headless 时 no-op）；`DropShield` 7564-7590 仍 StopEating/撕报/rip/surprise；`UpdateMowered` 9298 DropHead no-op → 9299 DropArm。端口 `BeginMowerSquash` 只在 `!HeadDropped` 时设置 pending（ActorInstance.cs:1472-1477），`CompleteMowerSquash` ArmDropped 未置才设置（1538-1543）。

### 2.3 单一有序 pass：同 tick 第二只 healthy 的 TRIGGERED 分支（独立 PASS）

- 场景：1-1 row2（该关只有 row2 有 mower；B 初版误用 row5 得 Hidden 属探针 fixture 错，改 row2 后通过）；两只健康 Z_01 均 x=-15。快照序 idx1=1/idx2=0（dictionary 枚举序≠spawn 序，故不依赖顺序）。
- B1 一 Step：两只均 `MowerSquashStarted=True, Phase=Dying, ticks=0`；**kills=2（+2）**；mower Running；`ChompTicks=49`；`RunTicks=1`。
- B2 再过 5 tick：kills 仍 2，两只 squash ticks=5（sticky，无重复命中）；B3 再 46 tick：两只 ticks=51 均 removed，kills 仍 2。
- [S] `Lawn/LawnMower.cpp:208-236` 单次有序 foreach；`MowZombie` 145-155：READY→StartMower+chomp25，TRIGGERED→chomp50；同 tick 后面条目读 mowerState=TRIGGERED 所以命中且 chomp50→同 tick 尾部减 1 得 49。端口 `LevelRuntime.Mowers.cs:231-316`。官方 R164 Scene F（早先 headless 不回扫）本轮 fresh 亦 68/0。

## 3. R129 边界（R10-P1）— 独立 PASS

| seed / 配置 | 800×600 | 1280×720 -Wide |
|---|---:|---:|
| default 20261213 | **404 pass / 0 fail** exit0 | **404 pass / 0 fail** exit0 |
| 1618033988 | **404 / 0** exit0 | **404 / 0** exit0 |
| 987654321 | **408 / 0** exit0 | **408 / 0** exit0 |
| 424243 HD（`-Hd`） | **412 / 0** exit0 | **412 / 0** exit0 |

- seed1618033988 的 3-7 Z_12#10：43 `state=(999,471)` `bbox=(647,474)-(722,599)` `pixels=4275 bottomHits=15 rightHits=0 leftHits=0 topHits=0 col=3 row=4`；169 `state=(999,471)` `bbox=(1096,568)-(1189,719)` `pixels=6183 bottomHits=17` 其余同。两窗 world state 完全一致。
- [S] `Lawn/CutScene.cpp:130-197` PlaceAZombie：`mPosY=gridY*90+70`（odd gridX=col3 +30），再 `Rand(15)` → Y=460..474；471 合法。X=col*56+830+Rand(15)=998..1012；999 合法。`CutScene.cpp:199-264` CanZombieGoInGridSpot 只禁 `(4,0)`（及 pool col0 等）；普通 Snorkel 在 row4/col3 合法。源**没有**“轮廓不得碰视口边缘”的规则；底边是合法舞台脚线，旧 R7-P1 谓词是探针自设假设。R10-P1 只改 `src/Dev/R129PoolPreviewProbe.cs`（probe-only：215-247 新边界谓词、263-273 及 430-435 detail/whole-level），无 production diff。
- 跨全部 8 个本轮 R129 日志（default/1618/987/HD424243 ×2 窗）自写解析 `work/r11vis/check_r129.py`：有边界接触的只有 `Z_05#7`/`Z_08#9` 右缘（col4，rightHits 6..52；row4 或 row3）与 `Z_12#10` 底缘（row4 col3，bottomHits 15/17）；**无 left/top，无 col≠4 的右缘，无 row≠4 的底缘**。每窗每关所有 planned actor 仍 `pixels>=60` 且全部可见。

## 4. 旧视觉探针回归矩阵（本轮 fresh 双窗）

| Probe（tag 前缀 `r11vis_`） | 800×600 | 1280×720 -Wide |
|---|---:|---:|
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

24 run 全部 `exit=0`、summary `fail=0`；`work/r11vis/matrix-results.txt` 以 `MATRIX_DONE` 结束，逐 run 日志 `runs/r11vis_<n>_{43,169}/run.log`。官方 R164 fresh 双窗 **68/0 ×2**（`runs/r11vis_burn{43,169}/run.log`）；R129 四 seed 双窗见 §3；独立探针 20/0 ×2 见 §1–§2。`key-results.txt` 记录 R164+全部 R129 的 exit/summary。

## 5. 未验 / 限制（不计 PASS）

- 未跑原版 exe/录像；[S] 是本地 PvZ-Portable 源码，与 EN 1.0.0.1051 的二进制映射沿用项目归档证据（本轮未新反编译）。
- 独立探针只 en、HD off、非全屏、默认 seed=20261213；R129 另测 1618033988 / 987654321 / HD424243（HD 只官方探针）。未做 cn / 1920×1080 / 高倍速。
- 未完整自然对局 20 波；mower 命中走真实 1-1 LevelScene + 真实 READY mower 循环（`rt.Step()` 驱动），但 C 的“先 headless”由确定性 `BypassShield` 伤害制造、并把 `sc.X` 直接摆到 -17 让 Running mower 命中；B 为两只 Z_01。不把该范围外当已验证。
- 回归矩阵只跑 12 个视觉探针（24 run），不是前 10 轮全部 67 个有效配置；未跑项不计 PASS。
- 已知残余（**非本轮引入、不记新 FAIL**）：Round22 文档 Residuals 明列源对 BALLOON/POGO 的普通 MowDown 也在 T 时刻 DropHead(0)，本轮只实现 NEWSPAPER；本席未重测/未扩大实现（Z_17/Z_19 现有 mowerSquash 仍是旧路径）。其它历史 residual 见各轮报告。

## 6. 证据索引（相对 D:/all/项目/DSH工作区）

- 主仓：`HEAD=cbb8f2415d8d602b436b4b0dcb0d0518c80538bf`；开工 `git status --short` 空；本席唯一新增 `docs/INDEPENDENT_REVIEW11_VISUAL_R141.md`；未 commit、未改 production/test。
- 构建/门禁：`work/r11vis/r11vis-build.log`、`r11vis-core.log`、`r11vis-coordinate.log`、`r11vis-levelid.log`、`r11vis-capability.log`。
- 官方 R164：`runs/r11vis_burn43/run.log`、`runs/r11vis_burn169/run.log`（68/0 ×2）。
- R129：`runs/r11vis_r129{def,s1618,s987,hd424243}_{43,169}/run.log` 8 份；`work/r11vis/key-results.txt`；边界解析 `work/r11vis/check_r129.py`。
- 独立探针：`work/r11vis/repo/src/Dev/R11VisualAuditProbe.cs`（A 139-262、B 264-292、C 294-363）、`.tscn`；`work/r11vis/r11vis-runner.ps1`；`runs/r11vis_probe_43/run.log`、`runs/r11vis_probe_169/run.log`（20/0 ×2）。
- 截图/拼图：`work/r11vis/mount43_newspaper_1.png`、`mount43_newspaper_2.png`、`mount169_newspaper_1.png`、`mount169_newspaper_2.png`；原图 `runs/r11vis_probe_{43,169}/r11vis_probe_*_{A0_before,A_T_hit,A_t25_squash,A_t50_squash,A_t51_complete,A_t56_after_remove}.png`；`work/r11vis/make_montage.py`。
- 回归矩阵：`work/r11vis/matrix-results.txt`、`work/r11vis/matrix.ps1`、`runs/r11vis_*_{43,169}/run.log`。
- 端口：`src/Actors/ActorInstance.cs:1456-1487,1527-1548`；`src/Actors/ActorSimulation.cs:559-652`；`src/Actors/ActorDefinitions.cs:1307-1318`；`src/Presentation/Actors/PlantZombieActors.cs:3072-3122,3177-3240`；`src/Level/LevelRuntime.Mowers.cs:231-316`；`src/Level/ActorSceneBridge.cs:1501-1520`（Snapshot 顺序）；`src/Dev/R129PoolPreviewProbe.cs:215-247,263-273,430-435`。
- [S]：`work/pvz_research/_src/PvZ-Portable/src/Lawn/Zombie.cpp:8565-8651,3507-3565,3828-3848,3885-3909,9293-9301,7546-7605`；`Lawn/LawnMower.cpp:145-178,208-236`；`Lawn/CutScene.cpp:130-197,199-264`。

## 7. 判定

**PASS — 未发现新 FAIL（第十一轮视觉/坐标/宽屏）。** Round22 R10-M01/D1/V1、R10-M02、R10-P1 均经本席 fresh 双窗独立复核通过；旧视觉回归 12×2 全绿；基线 build 0 error、Core 1869/0、gates PASS、capability current。本轮只读，未改 production/test、未 commit。
