# W5-M3 第五轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-m3-review5-visual`（未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review5`。
> 项目：`D:\all\项目\PVZGodotZP`；审定基线 **HEAD=`d73535863961c2765af1b307338477bbd6b33aa3`**（`d735358`，W5-M3 第四轮 FAIL 全修 R109 + magnet-ladder lead 裁定 defer）。开工 `git status --porcelain` 为空；本席只读 production/test/data、未 commit；仓内只新增本文件。
> 仓外证据根=`D:\all\项目\DSH工作区`（下文相对此根）；原版对照=`work\pvz_research\_src\PvZ-Portable\src`（下称“源”）。

已读/核对：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` §2.0–§2.4、§3.1、§6、§8（§8.12 defer）；`docs\W5_M3_R109.md`、`R108.md`、`R107.md`、`R105.md`；`INDEPENDENT_W5_M3_REVIEW1..4_{VISUAL,MECH,DATA}_R141.md` 的结论/FAIL 与 REVIEW4 VISUAL 全文；`INDEPENDENT_W5_M2_REVIEW15..17_{VISUAL,MECH,DATA}_R141.md` 的结论/方法；R109 区间 `git diff a2abd22..HEAD`（WalkerComponent / LadderComponent / 探针 / tests）全读；源 `Zombie.cpp` 6754–6822（StartWalkAnim / StopEating）、6866–6902（CheckIfPreyCaught 节拍）、7033–7055（EatPlant 梯子门）；项目 `WalkerComponent.cs` 259–372、755–980；`LadderComponent.cs` 全文；`PlantZombieActors.cs` 2250–2415；`ActorSprite.cs` 843–866。

范围：只验 **5-3 / 5-2 / 5-1 / R109 近期改动**；**首通**范围；W5 finished-adventure replay 按 `WORLD5_SCOPE` §8#11 / R96 明确 deferred，不作 PASS/FAIL 依据；未重扫 4-1 之前与第四大关旧全量。

## 0. 结论（先给 lead）

**PASS（W5-M3 第五轮 视觉 / 坐标 / 宽屏席，审定 HEAD d735358，首通范围）— 新视觉 / 坐标 / 宽屏产品 FAIL = 0 条。**

| 检查 | 结果 |
| --- | --- |
| 第四轮唯一 VIS FAIL `W5-M3-R4-VIS-01`（搬梯 Z_22 / 普通 Z_01 吃中被打断后 StopEating blend 20） R109 修复 | **PASS**：fresh 800/1280 真窗官方行各读 `hardCut=False … activeBlend=True blendCounter=20`；本席独立仓外 Core 状态 oracle 同结论（§2） |
| fresh 官方三探针双窗 | M3 **70/0** ×2；M2 **136/0** ×2；M1 **144/0** ×2、`VALUES 91/0` 与 digest 同（§1） |
| fresh build / Core / 静态门 | build 0 警告 0 错误；Core **1972/0**；CoordinateGate PASS(205 files)、LevelIdGate PASS(185 files)、`git diff --check` exit0（§1） |
| 5-3 UI 视觉 / 宽屏 | fresh 双窗 10 张截图目检通过；黄油 top-left 像素匹配 800=(667,362)、wide 降采样=133+(667,362)；梯子 (225,126)/(133+225,126)；01–04 与第四轮逐字节相同（§3） |
| magnet×Ladder defer | 5-3 首通不可自然达：pool35 含 MAGNET_SHROOM（P_32 `nocturnal:true`）但**不含** COFFEE_BEAN，reward 才给 COFFEE_BEAN；按 SCOPE §8.12 不阻断 M3（§4） |
| 新 VIS / 坐标 / 宽屏产品 FAIL | **0** |

## 1. 本轮 fresh 官方双窗证据（本席实跑，不引用前轮/制作席）

Runner=`work\r142-chooser-rerun.ps1`；R93 的 CN-profile 段沿用前轮同口径 locale-neutral 副本 `work\r142-chooser-rerun-r13data.ps1`（与官方只差删除 `--locale/--lang` 两行）。Godot 全部 `--mute`。800 首跑由 runner 执行 `dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly`：**0 个警告 / 0 个错误 / 4.57 s**（`runs\w5m3r5vis_800\build.log` SHA256 `92B7E022723D41B58661400281C22543FBAF66B588E8D9BB820C6B86A596C13F`）；其余 5 跑 `-NoBuild`。

| 检查 | 结果 | 证据（相对 DSH工作区） |
| --- | --- | --- |
| `R105W5M3Probe` 800×600 | exit0；**70 pass / 0 fail**；766 行；5 PNG；log SHA256 `C4083ACBF797C96202DF1BCF117F83DCB407B84B9757FD8BAE64BEC6DC54BF75` | `runs\w5m3r5vis_800\run.log`；SUMMARY `:580`；窗口 `:32` visible=800x600 |
| `R105W5M3Probe` 1280×720-Wide | exit0；**70 pass / 0 fail**；762 行；5 PNG；log SHA256 `5C19D48F5A04630449890366567061A8A01DEF3E4958C7C1D15CA4A98E345CAA` | `runs\w5m3r5vis_1280\run.log`；SUMMARY `:580`；窗口 `:32` root=(133,0) visible=1066x600 |
| `R93W5M2Probe` 800×600（locale-neutral） | exit0；**136 pass / 0 fail**；3947 行；24 PNG；log SHA256 `1C4C8F16F8D4B28470594FD2C174AC048D1384F9A8F87C77FDB65B25E1BC1EF2` | `runs\w5m3r5vis_m2_800\run.log`；SUMMARY `:3160` |
| `R93W5M2Probe` 1280×720-Wide（同上） | exit0；**136 pass / 0 fail**；3953 行；24 PNG；log SHA256 `B543B26EEBFE4F035FB7FEFF90E67979846426530B9E8F1F226C4B0FD49A1B9A` | `runs\w5m3r5vis_m2_1280\run.log`；SUMMARY `:3168` |
| `R49W5M1Probe` 800×600 | exit0；**144 pass / 0 fail**；`VALUES` **91/0**（potCount=25、awardSeed=FLOWER_POT、savedLevel=42）；digest `9C054AD5209480E2` len1068；3083 行；37 PNG；log SHA256 `74FAF5FB6AA4ABB958D529572B70A100FA992B7AA9861D1F62899AD7249ADBC1` | `runs\w5m3r5vis_m1_800\run.log`；VALUES `:536`、SUMMARY `:2414` |
| `R49W5M1Probe` 1280×720-Wide | exit0；**144 pass / 0 fail**；`VALUES` **91/0** 同值；同 digest；3080 行；37 PNG；log SHA256 `94041C21A48D2932CB20C6AD8DEAF1DBDC2E9D88F9F6A7C1E4C9398E73DCBDD8` | `runs\w5m3r5vis_m1_1280\run.log`；VALUES `:536`、SUMMARY `:2414` |

另：`dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --no-build --nologo` → **通过 1972，失败 0，跳过 0**（15 s；`work\w5-m3-review5-visual-r141\core-test.log`）；`pwsh -NoProfile tools\fidelity\CoordinateGate.ps1` → PASS 205 files；`LevelIdGate.ps1` → PASS 185 files；`git diff --check HEAD~1 HEAD` exit0。

**双窗逐条归一比较（新方法）**：把两份 M3 日志的 71 条 `^R105M3 (PASS|FAIL|SUMMARY)` 行做 `Compare-Object`：只差 1 条 `window visible size`（800x600 / 1066x600）、5 条截图绝对路径、2 条 SUMMARY 的 tag；**其余 64 条 PASS 的实测数值两窗逐字相同**（含 `:258` butter world oracle 四个世界值、`:478` spawnSpeed/afterDetachSpeed/placedAt、`:533` 破盾粒子 `pos=(361,477.5)==expected`、`:564/:574` 的 R109 数值）。

复现命令（cwd `D:\all\项目\DSH工作区`）：

```powershell
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r5vis_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r5vis_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r13data.ps1 -Tag w5m3r5vis_m2_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r13data.ps1 -Tag w5m3r5vis_m2_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r5vis_m1_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5m3r5vis_m1_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
```

## 2. 第四轮唯一 VIS FAIL（W5-M3-R4-VIS-01）的修复复验 — PASS

### 2.1 官方 fresh 双窗真实 presentation 断言（不是只读 state 字段）

800 与 1280 的日志在同两行给**逐字相同**的读数：

- `:564`（carrying Z22 吃 SUNFLOWER → 全格目标死 → StopEating）：`eatingClip=anim_laddereat goneTicks=1 phase=Walking carrying=True hardCut=False walkAnim=anim_ladderwalk actualClip=anim_ladderwalk activeBlend=True blendCounter=20`。
- `:574`（普通 Z_01 已在吃 WALL_NUT → Z22 后来放梯 → 节拍处被打断）：`noLadderYet=True placerSpawned=True ladderSeen=True interruptTicks=273 triggerAge=908 eatClip=anim_eat phase=Walking climb=True useCol=2 speed=0.30850044->0.2502585 walkAnim=anim_walk actualClip=anim_walk hardCut=False activeBlend=True blendCounter=20`。

这两条断言读的是 Godot 侧 `Actor.Sprite.Body.CurrentAnimation.Name`、`Body.HasActiveBlend`、`Body.MaxBlendCounter` 与 `State.WalkHardCutPending`——即 R4-VIS-01 被指硬切的呈现层，不是产品自己的期望公式；本轮 70/0 把它作为真窗视觉状态来采信。

### 2.2 本席独立仓外 Core 视觉状态 oracle（新 seed，独立程序，未改仓内）

路径 `work\w5-m3-review5-visual-r141\scratchcore`（直接引用本席 fresh build 的 `.godot\mono\temp\bin\Debug\PVZGodotZP.Core.dll`）；`Program.cs` 自写、只读 `WalkHardCutPending`（presentation `PlantZombieActors.cs:2344` 的 `walkBlend = _vaulting || State.WalkHardCutPending ? 0 : 20` 同一 flag）并做 `Mt19937.Clone()` 的 exact-draw 比对。输出 `work\w5-m3-review5-visual-r141\scratch-probe-run.log`（1053 B）：

```
[A] carrying Z_22 + SUNFLOWER: attackAt=223 carry=True walkAnim=anim_ladderwalk hardCut=False
[A] after meal gone: phase=Walking carry=True hardCut=False => walkBlend=20 walkAnim=anim_ladderwalk speed=0.7939567 oneCarryDrawOnly=True
[A] +25 steps: phase=Walking hardCut=False walkAnim=anim_ladderwalk
[B] ordinary Z_01 eating WALL_NUT: attackAt=528 loopStartAge=529 (ladder now present) beforeAnim=anim_walk2 transitionAge=532 (age%4=0) onBeatCountBefore=0
[B] after interrupt: phase=Walking climb=True useCol=2 hardCut=False => walkBlend=20 walkAnim=anim_walk speed=0.36634827->0.2852202 twoRawDraws=True
[B] +25 steps: phase=Walking climb=True hardCut=False flagStayedClear=True
[C] Z_22 spawn hardCut=True ; explicit StartWalkAnim(0) hardCut=True ; StartWalkAnim(20) hardCut=False walkAnim=anim_ladderwalk
[D] carrying RollStopEatingForDeath hardCut=False walkAnim=anim_ladderwalk
```

要点：(a) seed 0x5A2B 的 carrying 路径吃完后 flag=False → walkBlend 20，且 RNG 恰多 1 draw（.79..81）；(b) seed 0x5A19 的普通 Z_01 在**梯子出现后第一个全局吃拍 532（%4==0）**才切换；切换前 529..531 都没有提前触发（onBeatCountBefore=0）；切换恰 2 raw draws（.23..37 + Rand(2)）→ hardCut=False → walkBlend 20，速度 .36634827→.2852202，clip anim_walk；(c) 切换后连续 25 Step flag 都保持 False（不是一帧通过）；(d) `StartWalkAnim(0)`（spawn/回退/DetachShield 语义）仍 `hardCut=True`，`StartWalkAnim(20)` 才 False；(e) carrying death 的 `RollStopEatingForDeath` 也清 flag。

### 2.3 源码对照（为什么 R109 是对的）

- 源 `Zombie.cpp:6811-6814`：`StopEating` → `if (aBodyReanim && mZombieType != ZOMBIE_SNORKEL) StartWalkAnim(20)`；`:6761-6764` 是 `PHASE_LADDER_CARRYING → PlayZombieReanim("anim_ladderwalk", LOOP, theBlendTime=20, 0)`；`:6779-6795` 普通分支 `Rand(2)` 选 anim_walk2/anim_walk，故 20 来自源常量参数，不是自定。
- 源 `Zombie.cpp:6871-6874`：`CheckIfPreyCaught` 在 `mZombieAge % aTicksBetweenEats != 0` 时直接 return，因此 `EatPlant` 的梯子检查 `:7044-7055` 只在吃拍到达。项目 `WalkerComponent.cs:313-320` 的 `onEatBeat` 与旧 bite 门同式（`eatAge > 0 && eatAge % eatPeriod == 0`），与 R109 前的每 tick 调用不同，和源一致。
- 项目 R109：`LadderComponent.cs:32-54` 在 `wasEating` 时 `WalkerComponent.StartWalkAnim(actor, host, blendTicks: 20)` 并清 WalkFrame/Cursor/DeltaX；`WalkerComponent.cs:870-907` 新增可选 `blendTicks`（>0 清 flag，carrying 分支 `blendTicks<=0` 才设 true）；`:290-303` 吃完恢复走（carrying 调 blend20；普通显式清 flag）；`:761-785` death StopEating 同；`LadderComponent.cs:191` placing 入口传 20（随后 `:200` 的 placing 硬切/`:158,:174` 的 0 语义未改）。
- 呈现：`PlantZombieActors.cs:2270-2271` 在非 Walking 时清 pending；`:2344` walkBlend=20；`:2405 SeekWalkFrame` → `ActorSprite.cs:851-852` switched 时 `Body.StartBlend(20)`；`:862-863` 每新 100Hz 行走 cursor 才 `StepBlendTick()`（切换当 tick 不 decrement），故 `blendCounter=20` 是真实 StartBlend 状态。

## 3. 5-3 UI 视觉 / 宽屏 / 坐标复核（fresh 目检 + 像素）

- **UI 目检（10 张 fresh 截图，800/1280 各 5）**：800 `01_53_chooser35_kernel` = 35 卡（8 列 ×4 整行 + 末行 3 张）、6 槽含 KERNEL_PULT(100)/FLOWER_POT(25)、街景 Z_22 持梯；`02_53_battle15pots` = 15 预置盆恰 cols0..2 × rows0..4、6 卡、sun 50；wide 同五张构图一致、左右扩展（visible 1066x600、root=(133,0)），无黑边/拉伸/截断/越框；`03` 黄油头顶贴图可见，`04` 梯子在 WALL_NUT 前、Z_22 旁；`05`（R109 新场景之后）为 probe 新场景后的剩余/死亡表现画面（日志 `:577-578` 有银币 loot 与两次 1e6 kill），目检无白边/撕裂。官方日志 `:19/:173/:235/:236` 的 35 池、15 盆、6 卡、20 波断言双窗均 PASS。
- **独立模板匹配（fresh 新截图，非复用前轮图）**：`work\w5-m3-review5-visual-r141\tm_fresh.py`。黄油 52×49 原图（alpha≥128）全图匹配：800 best top-left=**(667,362)** err 3.200；1280 bilinear 降到 1066×600 后 best=**(800,362)** err 8.733 = 133+(667,362)。与 R108 起的独立 world oracle `(666.9911,361.96518)` 一致（四舍五入）。梯子 `Zombie_ladder_5.png` 0.8 缩放：800 best=(225,126) err 39.77（被 WALL_NUT 遮挡）；wide 降采样 best=(358,126)=133+225 → 两窗内容坐标一致，符合 `GridToPixelX(2)+25, GridToPixelY(2,0)−4`。
- **跨轮确定性**：fresh 800 的 `01`=`9F62792D…CBB01D82`、`02`=`60BB2BE1…6CC72609C4`、`03`=`DF960352…5FC0A5C0A`、`04`=`4BDF2A1A…66CA0C35` 与 `w5m3r4vis_800` 逐字节相同；fresh 1280 的 `01..04` 同 `w5m3r4vis_1280` 逐字节相同。**只有 `05` 变化**（800 `4CC2FD4A…1365CDE`、1280 `31909091…59CD89`），因 R109 在 `Shot("05")` 之前新增了 2 个场景——不是渲染回归。
- **宽屏坐标**：800 `:32` = root (0,0) 800×600 visible 800×600；1280 `:32` = root (133,0) 800×600 visible 1066×600；`R109` 只改 Walker/Ladder 状态与 `blendTicks`，无 viewport/widescreen/ContentOffset 进入玩法；CoordinateGate PASS 205 files。
- 早前 VIS 修复证据在 fresh 日志中保持：`:475` ladder layerZ=9 < ZombieBody(0)=10；`:250` KERNEL scale .95 / BUTTER .8 及 rotation；`:258` butter 独立 world oracle 同值；`:533` 破盾粒子 `pos=(361,477.5)==expected`；`:478/:552` 的 speed/placedAt 与回退 `.79..81` 双窗同值。

## 4. 其余复核 / magnet×Ladder defer 确认（不计 FAIL）

- **magnet×Ladder（M3-R4-MECH-02）按 lead R109 裁定 defer 到 M4 前，不阻断 M3**。本席确认 5-3 **首通不可自然达**：`src\Data\Levels\5-3.json` `seedBank.chooser.pool` 共 35 项，含 `MAGNET_SHROOM`、**不含** `COFFEE_BEAN`（仅 `reward.seeds=["COFFEE_BEAN"]`）；`src\Data\GameData\actors.json` 的 P_32 `nocturnal: true`；5-3 屋顶白天。→ 白天 MAGNET_SHROOM 只睡不工作，唤醒用 COFFEE_BEAN 在 5-3 池外/奖励后，故本轮不以该未修交互判 FAIL；**不声称已修**。
- **R109 无新 screen-pixel**：diff 仅 `src/Actors/WalkerComponent.cs`、`src/Actors/LadderComponent.cs`、`src/Dev/R105W5M3Probe.cs`、tests + docs；CoordinateGate/LevelIdGate 均 PASS（§1）。
- **M2/M1 边界**：R109 只动 Walker/Ladder；fresh 双窗 M2 各 136/0、M1 各 144/0 全绿，R49 digest `9C054AD5209480E2` len1068 与轮前一致 → 无回归。

## 5. OBS / 新方法 / 边界（诚实）

- **OBS-01（不是 FAIL）**：本席尝试过把 1280 截图 bilinear 降到 1066×600 后与 800 做全帧像素相等比较；结果全图皆有差（≈68–95% 像素）——因为 1280 是 1066×600 viewport ×1.2 的采样、还有独立屏幕锚定的 UI（chips 位置不同），全帧逐像素相等**不是**有效 oracle。故宽屏结论改用官方同数值 PASS + 模板坐标 + 目检，不把该差值计为产品问题。脚本 `work\w5-m3-review5-visual-r141\widecmp.py`（记录否定结果）。
- **OBS-02（不是 FAIL）**：两份 fresh 日志 STDERR 都有 `WARNING: reanim 'FinalWave': no animations found, adding anim_all`（FinalWaveBanner 读 FinalWave 资产）；R109 前后同样存在（第四轮日志同），非本轮新增。
- **未做 / 未冒称**：未听感/录波（全部 `--mute`）；未自然打通 20 波到奖励；未跑 CN/HD/全屏/第三窗；未验 finished-adventure replay（deferred）；未重扫 4-1 之前 / W4 旧全量；未跑 validate-data/golden/selftest/capability（本轮视觉席只 fresh 三探针双窗、Core、gates、截图/scratch，不把未跑项写成 PASS）。
- **新方法**：① 双窗 70 条 PASS 归一逐字差分（64 条相同）；② 仓外 Core 的 `WalkHardCutPending` 轨迹 oracle（新 seed 0x5A2B/0x5A19，Clone 比对 exact draw，+25 tick flag 稳定性，默认 StartWalkAnim(0) 对照）；③ fresh 截图模板匹配（黄油/梯子，800 与 wide 133 偏移）；④ 跨轮截图 SHA256 对比；⑤ try-全帧差分并记录为何不可用。

## 6. 已读证据索引 / 最终判定

- 官方证据：`runs\w5m3r5vis_800\run.log` `:558/:564/:570/:574`；`runs\w5m3r5vis_1280\run.log` 同 4 行；`runs\w5m3r5vis_*\run.log` 六个 SUMMARY。
- 本席仓外：`work\w5-m3-review5-visual-r141\scratch-probe-run.log`、`...\tm_fresh.py`、`...\widecmp.py`、`...\core-test.log`。
- 判定：**PASS — W5-M3 第五轮视觉 / 坐标 / 宽屏席，审定 HEAD d735358（clean），首通范围：新 VIS/坐标/宽屏产品 FAIL=0；第四轮 `W5-M3-R4-VIS-01` 修复经 fresh 双窗真窗（hardCut=False、activeBlend=True、blendCounter=20）与本席独立 Core oracle 复核成立；官方三探针双窗全绿。** 本席未改 production/test/data、未 commit，仓内只新增本文件。


