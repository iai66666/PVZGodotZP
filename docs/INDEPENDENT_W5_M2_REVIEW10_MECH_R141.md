# W5-M2 第十轮独立验证 — 机制 / 音频（R141）

> 验证者：fresh `w5-m2-review10-mech`（未参与 W5-M1/M2 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review10`。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD=`a8604535d972648958ad46ea4bad22d4b4865e98`（`a860453`，R99 后第九轮三席 PASS 的 docs-only 提交）。开工 `git status --short` 为空；本席未改 production/test、未 commit，仓内只新增本文件。
> 仓外产物：`D:\all\项目\DSH工作区\work\w5-m2-review10-mech-r141`（下称 R10DIR）及 `D:\all\项目\DSH工作区\runs\w5r10mech_*`、`runs\w5r10m_*`（以下未注明均相对 `D:\all\项目\DSH工作区`）。
> 原版对照：`work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。已核：`docs\FIDELITY_GATES.md` 全文、`docs\WORLD5_SCOPE.md` 的首通/5-1/5-2/屋顶坐标/音频/M2 边界段、`W5_M2_R93..R99.md`、`INDEPENDENT_W5_M2_REVIEW1..9` 的结论/FAIL/复核项（MECH 第九轮全文），以及 `W5_M1_R49..R93.md` 逐份标题、结论与修法。范围：只验 5-2 / 5-1 边界 / 近期改动；首通范围；W5 finished replay 按 W5_SCOPE/R96 明确 deferred；不重扫 pre-4-1 旧全量或第四大关。

## 0. 结论（先给 lead）

**PASS（机制 / 音频席，审定 HEAD `a860453`，首通范围）— 未发现、未确认新的产品级 FAIL；新 FAIL = 0。**

本轮是从当前 HEAD 重新构建并重跑，不是引用作者或上一轮数字：官方 `R93W5M2Probe` 800×600 与 1280×720-Wide 各 **93 pass / 0 fail**；官方 `R49W5M1Probe` 800/1280 各 **144 pass / 0 fail**、`VALUES` 各 **91 / 0**；Core 全量 **1958 passed / 0 failed / 0 skipped**。另做了一项上一轮没有的移动目标边界对照（345 个真实 5-2 命中试验）：项目命中 Age 与原版 stale-rect 独立前景模型逐例相等，**0 例失配**。

| 本轮 fresh 检查（HEAD `a860453`） | 结果 | 证据（相对 `D:\all\项目\DSH工作区`） |
| --- | --- | --- |
| 主仓 Debug solution 构建（官方 runner 内） | 0 errors；241 warnings；15.17 s | `runs\w5r10mech_official_800\build.log`（SHA256 `F09BD4409A5D91C7A8A000F19BB0E6D497BD59275FF5F2A318398F4C8640B791`） |
| 官方 `R93W5M2Probe` 800×600 | exit0；**93 pass / 0 fail**；18 PNG；2108 行 | `runs\w5r10mech_official_800\run.log:1754` SUMMARY；SHA256 `4629645E4973B1EA7968EDF3C01A04B0C733BBF8C702883DC263B3B41F5E24B3` |
| 官方 `R93W5M2Probe` 1280×720-Wide（同 dll，`-NoBuild`） | exit0；**93 / 0**；18 PNG；2108 行 | `runs\w5r10mech_official_1280\run.log:1762`；SHA256 `64A627449D4A7D04FE17885D7C151745A6E39B0CF17543A4AA983CAFE65F4704` |
| 官方 `R49W5M1Probe` 5-1 边界 800×600 | exit0；**144 / 0**；VALUES **91 / 0**；25 盆、FLOWER_POT、savedLevel42 | `runs\w5r10mech_m1_800\run.log:536,2425`；SHA256 `5FF61AE7BAAB9027A33FD1242AAC394C125852FEFE40A784BCE927354F8CACC0` |
| 官方 `R49W5M1Probe` 5-1 边界 1280×720-Wide（`-NoBuild`） | exit0；**144 / 0**；VALUES **91 / 0**（与 800 同值） | `runs\w5r10mech_m1_1280\run.log:536,2425`；SHA256 `8118FA4E4E96C2385C09CF776F650A1F115B00A95DD838AE4970035A5E37B800` |
| Core 全量 `dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --no-build --nologo` | exit0；**1958 / 0 / 0**；17 s | `work\w5r10mech_core.out`；SHA256 `4DAF7CAED3829F195A9AC1E9FDC322E5CF5FA8C042309829A2542FF079E7F7EC` |
| 新移动目标边界对照（仓外独立 scratch，800×600 真窗，新 seed 202612101） | **345 次命中全数一致；mismatches 0；modelErrors 0；347 pass / 0 fail** | `runs\w5r10m_boundary_a\run.log:159,163-2334,2235`；SHA256 `B33856888978FBAFC8E307F78BEE75693A014A9E760F83351BF2DC4FD168565D` |
| **新 FAIL** | **0（确认产品级）** | — |

## 1. 本轮新方法 — 5-2 真运行、移动 Z_01 的 LobbedProjectile 碰撞矩形边界对照

### 1.1 角度与为何是新的

- 静态上有一条已知的跨实现口径差：原版 `PvZ\Lawn\Projectile.cpp:749-776` 的 `UpdateMotion()` 先调用 `UpdateLobMotion()`（内部做门控、`FindCollisionTarget`，`:511-640`），**函数末尾才写 `mX=int(mPosX); mY=int(mPosY+mPosZ)`**；`GetProjectileRect()`（`:1169-1197`）读 `mX/mY`，因此碰撞矩形是上一 tick 末的整数坐标。原版 `GetZombieRect()`（`PvZ\Lawn\Zombie.cpp:8305-8322`）同样以整数 `mX/mY` 偏移 body rect。项目 `src\Actors\BattleProjectiles.cs:683-732` 的 `CollisionX/Y` 与 `OverlapsZombieLob` 用当 tick 的 `X`、`Y+Z` 及目标浮点坐标；`src\Level\LevelRuntime.Update.cs:476-525` 在 `AdvanceLobMotion()` 后立即判碰撞。W5-M1 REVIEW10 §4、REVIEW19 §4、REVIEW24 §4 已把该点记为未证实候选，未升 FAIL。
- 本轮不再重复静止 Bungee 单点，而是检查**目标会走、且靠近“障碍花盆列”右侧边界**时是否出现实测命中 tick 差。用 5-2 首通（4 列预置盆）并选 `CABBAGE_PULT`；在行 2 预置盆 (0,2) 真种 P_33，再在该行 x=400..450 的 23 个边界位置生成真 Z_01。这个区间已越过 5-2 的 col0..3 预置盆，不会被空盆进食挡住移动；同时覆盖碰撞矩形刚跨过目标左缘的位置。
- 纯数值假设扫描（只在仓外 Python 草稿，不作产品证据）曾显示“当前矩形/上一 tick 矩形”的理论差；因此值得用真实 runtime 逐 tick 对照，而不是只凭静态差报 FAIL。

### 1.2 独立 scratch 与固定夹具

- `work\w5-m2-review10-mech-r141\scratchproj` 从与本 HEAD 生产源码相同的 clean 快照复制到全新仓外目录；主仓 production/test 未改。仅在新 scratch 加 `src\Dev\W5Review10MechProbe.cs`（15773 B；SHA256 `977EA4C36E96331CFE9EA344B86DE1D6F2BE89ED380DDF37273930CB49007920`）与 `.tscn`；独立 runner `work\w5-m2-review10-mech-r141\run-scratch10.ps1`（3254 B；SHA256 `B2B9A9A8DA7D06DAD6A0DD817795E7FB34DD38538926E38D80392628085206B2`）。
- 真窗 800×600、`Engine.TimeScale=0`；新 seed **202612101**；5-2 fresh Level42/34卡池（含 FLOWER_POT），直接 `ConfirmChooser` 选 `[CABBAGE_PULT,SUNFLOWER,FLOWER_POT,PEASHOOTER,WALL_NUT,SNOW_PEA]`，自然走到 Battle，真实 `TryPlant(...,0,2)` 后 `pots=20`；每 tick 把 `_waveCountdown` 固定在 1,000,000 以排除自然波混入，`_skySunCountdown` 固定大值。
- 每个试验真实 `ActorSceneBridge.Spawn("Z_01", x0, GetZombiePosYBasedOnRow(x0,2,Roof), row2, ai=true)`；记录 spawn 后 RNG 所得 `rolledSpeed`，再把 `zState.Speed` 固定为原版普通僵尸范围 **0.23..0.37** 内的选择值（夹具控速；不伪称自然随机抽到了该速度）。固定 23 个 x（400,403,406,407,408,409,412,420,426,430,432,433,434,435,436,437,438,439,440,441,442,445,450）× 15 个速度（0.23..0.37 步长 .01）= **345 个试验**。
- 每 tick 真实 `rt.Step()`；从真实 `LobbedProjectile` 读 Age/X/Y/Z/PreSlopeZ/Velocity 并独立 `AdvanceLob`（同源 float 更新公式）验证模型；读取真实 `ActorSnapshot` 的 X/Y/Body/Health。命中当 tick 弹体已从 `rt.Projectiles` 移除，因此用上一 tick 保存的真实 state 做一步独立推进得到命中 tick 的当前矩形；同时用上一 tick 的真实 `X/Y/Z` 的整数 `(int)prev.X`, `(int)(prev.Y+prev.Z)` 构造原版 stale rect。
- 源侧判据不只是“再算一遍项目函数”：`Allowed = !(Age>20 && (VelocityZ<0 || PreSlopeZ<=-30))`；目标 rect 用原版整数 `(int)X,(int)Y + bodyLeft/bodyWidth/115`；stale rect 对当 tick 目标 int rect 做 `40×40` 的 >= 交叠；若命中 tick 不交叠，则从该 state 以独立模型继续逐 tick 使用真实目标后续位置，直到原版模型命中或 `PreSlopeZ>80` 落地。

### 1.3 结果

- 345/345 均为真实项目命中，HP 270→230；实际命中 Age 分布：**age119 229 例、age120 116 例**。
- 345/345 `floatAtHit=True`、`staleAtHit=True`、`predictedSourceAge == actualHitAge`；**mismatches=0**，独立 `AdvanceLob` 逐步与项目真实弹体字段 `modelErrors=0`（345个 trial）。日志共 2339 行、345 条 `R10M SCAN`；`:2235` SUMMARY `trials=345 mismatches=0 modelErrors=0 pass=347 fail=0`。
- 例：`x=400 setSpeed=.23 rolled=.328506768 hitAge=120 staleAtHit=True predictedSourceAge=120 health 270→230`（`:163`）；`x=450 setSpeed=.37 rolled=.348540723 hitAge=119 staleAtHit=True predictedSourceAge=119`（`:2229`）。每个 x/速度完整值在日志逐行。
- **裁定：该静态口径差在当前真实移动目标边界样本中未产生可观察的早/晚命中或漏伤，不升级为产品 FAIL。** 原候选保持为观察 OBS-10-M-01（继承 REVIEW10/19/24），不声称对所有 chilled/Bungee/浮点边界已证明等价（见 §4）。**新 FAIL 仍为 0。**

## 2. 机制 / 音频面本轮 fresh 复核（官方两窗日志）

- **警告模态与音频（R96–R98）**：800 与 1280 同结果：`:185` Start pointer-down 恰 `cues 6→7 new=[sfx:tap.ogg]`；`:188` pointer-up 弹 SUN warning，`7→7 upNew=[]`，**无 buzzer**；`:192-197` YES down 恰一 `sfx:gravebutton.ogg`，本次鼠标链 `8→9`、up无新cue，转ROOF仍Queue2/index1/Interactive/未确认；`:199-201` Re-pick down恰一 gravebutton，up无新cue并清队列；`:439-466` 真键盘 Y/N/Space/Esc/Enter 的 CueLog 全部保持不变、Esc 不误开暂停，末 Enter 才确认。1280对应行同号同值。
- **W5 first-run fallback / store / pool**：官方 R93 两窗保留通过：fresh5-2 `Phase=Intro`（`:94`，IntroEnd6000/无Dave/street10/屋名/pool34），finished profile 不启用 replay（`ChooserAdventureReplay=False`、pool34/首通20波；5-1 fallback pool33/10波），SHOP→Back后选择池仍不回升49；不重述旧数值为自行发现，均来自本轮新日志。
- **奖励与 M3 边界（R99）**：官方 R93 两窗 R99 段通过：P35 仍 `status=DataOnly`/components只有health/无shooter，5-2池34不含 KERNEL_PULT；真实选6→Battle20波20盆→清场14929步→KERNEL_PULT包落地→Collect→Won（`:1727-1752` / 1280 `:1735-1760`）；Level42→43、unlocks35→36且KERNEL_PULT恰1次、AdventureFinished=false、5-3仍legacy pending；AwardScreen 220t 真 Cornpult/anim_idle/HasPlant/part20/无butter。音频调用面无新增播放点；没把 M3 仍dataOnly写成可玩。
- **5-1 边界 / 回归**：R49W5M1Probe 两窗 `VALUES` 均为25盆、`cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`（`:536`），各144/0（`:2425`）；与上一轮值相同。5-1/5-2数据、路由、奖励边界未发现回退。
- **HEAD 差异面**：`git diff --stat dfc65bb..HEAD` 仅 REVIEW9 的三份 docs（+298行）；生产/测试零差异。尽管如此，上表均为本轮新 build/new run 的 fresh 结果；不是用上一轮日志冒充。

## 3. 已读 / 证据锚点

- 原版：`PvZ\Lawn\Projectile.cpp:511-640`（UpdateLobMotion 门控、FindCollisionTarget、ground）、`:749-776`（UpdateMotion 末尾写 mX/mY）、`:825-845`（DoImpact）、`:1169-1197`（GetProjectileRect）；`PvZ\Lawn\Zombie.cpp:8305-8322`（GetZombieRect 整数偏移）；`PvZ\Lawn\Board.cpp:4981-5002`（plants→zombies→projectiles 同 tick 顺序）。
- 项目：`src\Actors\BattleProjectiles.cs:645-733`（LobbedProjectile/PreSlopeZ/CollisionX/Y/OverlapsZombieLob）；`src\Level\LevelRuntime.Update.cs:462-525`（UpdateProjectiles 的 lob 路径/伤害）；`src\Level\LevelRuntime.Advance.cs:83-142`（Bridge.Tick 在 UpdateBattle 前）；`src\Actors\WalkerComponent.cs:922-963`（gait 的逐 tick X，说明不能用平滑速度代替真实目标状态）。
- 报告与范围：`docs\W5_M2_R96.md`（首通回退/不宣称 W5 replay）、`W5_M2_R98.md`（Start静默）、`W5_M2_R99.md`（奖励art）；`W5_M1_REVIEW24_MECH_R141.md §4`（前轮移动目标75例无差、明确未覆盖 chilled/Bungee 边界）。

## 4. 诚实边界 / 未做（不计 PASS）

- 本席未听感/录波；runner全 `--mute`，音频结论只基于官方探针的 `Audio.CueLog` 数值与源码调用对照。
- 移动目标 scratch 仅 800×600、5-2首通、row2、Z_01、CABBAGE_PULT，Speed 为夹具固定到原版范围；未扫 chilled、Bungee、其它row/目标、所有 x/速度，也未将该候选宣称为全证明。345例无差只作为本轮新方法和有效性反证；**不能把“无差”写成未发现任何静态差**。
- 未重扫 pre-4-1、第四大关旧全量；未跑 golden/selftest/validate-data/capability/CoordinateGate/LevelIdGate（非本席范围，未用上一轮数字冒称本轮）；未自然手打20波，仍用官方的确定性清场链；未做 CN/HD/1920/全屏。
- W5 finished-adventure replay 按 R96/WORLD5_SCOPE 明确 deferred：不要求 pool49/30波/5-1 replay-BUNGEE 重算，本轮亦未重测该债务；未验5-3..5-10，5-3仍pending，KERNEL_PULT仍dataOnly。

## 5. 复现 / 证据索引

```powershell
# 官方两窗（仓外无 locale 覆盖拷贝；任务原 runner 会 --locale=en --lang=en 覆盖探针内 CN profile，已知3条假FAIL，故不引用该路径当93/0）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun-r8mech.ps1 -Tag w5r10mech_official_800 -Locale profile -Resolution 800x600 -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun-r8mech.ps1 -Tag w5r10mech_official_1280 -Locale profile -Resolution 1280x720 -Wide -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600 -NoBuild
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun-r8mech.ps1 -Tag w5r10mech_m1_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900 -NoBuild
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun-r8mech.ps1 -Tag w5r10mech_m1_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900 -NoBuild
# Core
dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --no-build --nologo
# 新移动目标边界对照（仓外 scratch，800×600）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-m2-review10-mech-r141\run-scratch10.ps1 -Tag w5r10m_boundary_a -Res 800x600 -TimeoutSec 600 -Mode boundary
```

- 官方 R93：`runs\w5r10mech_official_800\run.log`（SHA256 `4629645E…F5E24B3`，1754 SUMMARY 93/0）、`runs\w5r10mech_official_1280\run.log`（`64A62744…5F4704`，1762 SUMMARY 93/0）。
- 官方 R49：`runs\w5r10mech_m1_800\run.log`、`..._m1_1280\run.log`（各 :536 VALUES91/0、:2425 SUMMARY144/0；摘要与完整 SHA256 见 §0 表）。
- 新方法：`runs\w5r10m_boundary_a\run.log`（2339行；SHA256 `B33856888978FBAFC8E307F78BEE75693A014A9E760F83351BF2DC4FD168565D`；`:159` mode，`:163-2334` 345 SCAN，`:2235` SUMMARY）。草稿 `R10DIR\hypothesis_scan.py` 仅理论引导，不作产品证据。

**最终判定：W5-M2 第十轮机制 / 音频席，审定 HEAD `a860453`，首通范围：PASS；新 FAIL=0。** 未改 production/test、未 commit；仓内只新增本报告。
