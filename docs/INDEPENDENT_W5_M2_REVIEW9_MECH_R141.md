# W5-M2 第九轮独立验证 — 机制 / 音频（R141）

> 验证者：fresh `w5-m2-review9-mech`（未参与 W5-M1/M2 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review9`。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD=`dfc65bbcddd7337b9ee6c0b9e279022b54b04c5c`（`dfc65bb`，R99 后第八轮三席 PASS 的 docs-only 提交）。开工 `git status --short` 为空；本席未改 production/test、未 commit，仓内只新增本文件。
> 仓外产物：`D:\all\项目\DSH工作区\work\w5-m2-review9-mech-r141`（下称 R9DIR）与 `D:\all\项目\DSH工作区\runs\w5r9mech_*`（以下未注明均相对 `D:\all\项目\DSH工作区`）。
> 原版对照：`work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。已读：`docs\FIDELITY_GATES.md` 全文、`docs\WORLD5_SCOPE.md`（5-1/5-2、首通/replay deferral、M2 边界）、`W5_M2_R93..R99.md`、`INDEPENDENT_W5_M2_REVIEW1..8_{MECH,…}_R141.md` 的结论/FAIL/修法，以及 `W5_M1_R49..R93.md` 各轮标题与结论。范围：只验 5-2 / 5-1 边界 / 近期改动；首通范围；W5 finished replay 按 W5_SCOPE/R96 明确 deferred；不重扫 pre-4-1 旧全量与第四大关。

## 0. 结论（先给 lead）

**PASS（机制 / 音频席，审定 HEAD `dfc65bb`，首通范围）— 未发现、未确认新的产品级 FAIL；新 FAIL = 0。**

本轮不是复述作者结果：fresh 主仓构建后在 800×600 和 1280×720-Wide 各重跑官方 `R93W5M2Probe`，各 **93 pass / 0 fail**；`R49W5M1Probe` 800/1280 各 **144 pass / 0 fail**、VALUES 各 91/0；Core **1958 / 0**。另换用此前未用过的 seed **20261291**（官方探针 20261225、R99 20261228、R7 20261271、R8 20261272/20261288 等之外），在仓外 scratch 只改 probe 的 seed 常量，800×600 也是 **93 pass / 0 fail**；波表/街景预览随 seed 改变（预览从 10 变 11），R99 奖励全链仍通过，没有 seed 依赖的反例。

| 本轮 fresh 检查（HEAD dfc65bb） | 结果 | 证据（相对 `D:\all\项目\DSH工作区`） |
| --- | --- | --- |
| 主仓 Debug solution 构建（官方 runner 内） | 0 errors | `runs\w5r9mech_official_800\build.log` 末行 0 个错误 |
| 官方 `R93W5M2Probe` 800×600 | exit0；**93 pass / 0 fail**；18 PNG；2112 行 | `runs\w5r9mech_official_800\run.log:1754` SUMMARY；SHA256 `0D79A66C8321DBFF1E113B1537E0753BB34398D177BB7EEE950BDB66BB4CA3B1` |
| 官方 `R93W5M2Probe` 1280×720-Wide（同 dll -NoBuild） | exit0；**93 / 0**；18 PNG；2114 行 | `runs\w5r9mech_official_1280\run.log:1762`；SHA256 `25804DFD058E2E5F34560FB23A72C18AA95278740B7848DC1F627CFA5947961C` |
| 官方 `R49W5M1Probe` 5-1 边界 800×600 | exit0；**144 / 0**；VALUES **91 / 0**；25 盆、awardSeed FLOWER_POT、savedLevel42 | `runs\w5r9mech_m1_800\run.log:536,2425`；SHA256 `9A9AE4A05295CA95801C465D119E877F880E50291517654B7431388425F5E9CF` |
| 官方 `R49W5M1Probe` 5-1 边界 1280×720-Wide | exit0；**144 / 0**；VALUES **91 / 0**（与 800 同值） | `runs\w5r9mech_m1_1280\run.log:536,2425`；SHA256 `FD49464C06C42B84420D37CAE48F2696828E873100EDE77783E562C0E899AFB3` |
| Core 全量 `dotnet test --no-build` | exit0；**1958 passed / 0 failed / 0 skipped**，17 s | `work\w5-m2-review9-mech-r141\core.out` 末行 |
| **新 seed 20261291** 官方 R93 oracle（scratch，800×600） | exit0；**93 pass / 0 fail**；2081 行 | `runs\w5r9mech_newseed800\run.log:1735`；SHA256 `3E913A03DA29E9D45A25533639B0AB54F8F76FDB8DEDD544A1F0452DADD0BF05` |
| **新 FAIL** | **0（确认产品级）** | — |

## 1. 本轮新方法 / 独立证据

1. **新 seed 20261291 的完整 93 项官方 oracle（此前无任何轮次/作者探针用过）**。在 R9DIR 的 scratch 镜像中，`src`/`tests` 相对主仓只有 1 个文件不同：`src\Dev\R93W5M2Probe.cs` 的 `private const uint Seed = 20261225u;` 改为 `20261291u`（本席独立逐文件哈希比较，diffCount=1；生产代码/测试未动）。`PvZGodotZP.sln` 构建 0 errors 后运行，93/0。新 seed 真正换掉了可观察数据：`LEVEL wave plan pregenerated seed=20261291 mode=Points waves=20 counts=[1,1,1,1,1,1,2,2,2,7,2,2,2,3,3,3,2,4,5,12]`（`:61` 等），街景预览出现 11 槽的 clamp-min-1 边界 `Z_01x6(c=41),Z_02x2(c=13),Z_05x1(c=2),Z_03x1(c=4),Z_21x1(c=1)`（`:340`），R99 通关保存/AwardScreen 仍全项 PASS（`:1732-1733`）。即并非只靠上一轮日志/固定 seed 的重复计数。
2. **针对 5-2 新可达组合的静态原版对照（官方探针未动态覆盖的部分）**：5-2 首次在 W5 引入 `POLE_VAULTING_ZOMBIE`（5-1 没有）、以及在屋顶上 4 列盆+可选 FLOWER_POT。官方探针的战斗段每 tick 清掉全部僵尸，`Z_05` 只会以预览 actor 出现，故本席另做了源码逐条核对：
   - 原版 `Zombie.cpp:1712-1748` 的 VAULT 触发/起跳与 `:1750-1798` 的 `anim_jump`、`:8020` 的 `Board::GetPosYBasedOnRow(mPosX+40)`；项目 `WalkerComponent.cs:173-233,397-437,601-640` 与 `ActorSceneBridge.cs:927-934` 的 24 fps、`actor.X` 取样坡度 Y、`JumpDistanceOffsetX=80` 数值一致。屋顶花盆/盆栽作为 VAULT 目标的顶层规则：原版 `Zombie.cpp:6417-6424` 只要 `OnlyNormalPosition` 顶层植物存在就跳过花盆；项目 `PlantStackRules.cs:325-333` 同一判定。
   - `anim_jump` 期间原版 `UpdateAnimSpeed`（`Zombie.cpp:6640-6646,6685-6699`）的 `_ground` 位移为负（`Zombie_polevaulter.json` 的 `_ground` 轨迹：frame49 x=-29.8，frames50..92 无 x，frame93 x=-59.8），`aDistance>=1e-6` 分支不成立，因此 24 fps 不被重算、chilled 也无从经 ApplyAnimRate 减半；项目当前 `AdvanceJumpReanim` 正是 24 fps 不缩放。此点反而对上，不列问题。
   - 这只为静态核对，未写新动态断言；不把它写成动态 PASS（见 §4）。
3. **对 R99 改动面的回归**：`git diff --stat 31a53f9..HEAD -- src ':!src/Dev'` 只有 `src/Data/GameData/actors.json | 53 +++++--`（+51/-2），即 P_35 KERNEL_PULT 的 art metadata；无 `LevelRuntime/LevelScene/SeedChooserAdvisor/音频/5-1/5-2 JSON` 改动。`git diff 7060464..HEAD -- docs` 只有 W5_M2_R98/R99 与 REVIEW8 三报。故 R97/R98 警告模态与 CueLog 语义、chooser 池/回退、5-2 数据无新改动面；R99 的 P35 仍 `status:dataOnly`、components 只有 health、无 shooter，5-2 pool34 与 5-3 pending 未变（官方 R99 段两窗:1406/1414、:1752/1760）。

## 2. 机制 / 音频面本轮复核（官方两窗 fresh 日志）

- 警告模态：R98 的修复面保持。800 的 `:185` Start pointer-down 恰 `tap.ogg` 一次；`:188` pointer-up 弹 SUN warning **无新 cue（无 buzzer）**；`:192-193` YES 仅 down 播 `gravebutton.ogg` 一次、移出/抬起不再播；`:439-440` 真实键盘 Y 静默并推进到 ROOF。1280 同号同结果。`--mute` 下仅以 `Audio.CueLog` 逐项断言为准，不声称听感。
- 5-2 首通全链：Intro→chooser34/required6→选 6 含 SUNFLOWER+FLOWER_POT 无警告确认→Battle 20波/20盆/sun50/cards6→14929 tick 确定性清场→KERNEL_PULT 包落地→Collect→600t Won→profile Level42→43、unlocks35→36（KERNEL_PULT 一次）、AdventureFinished=false→AwardScreen 220t 真实 Cornpult 缓存图（800 `:1406,1730,1752`；1280 `:1414,1738,1760`；summary `:1754`/`:1762`）。这是官方探针断言，本轮是 fresh 重跑，不是引用作者数字。
- 5-1 边界：`R49W5M1Probe` 两窗 144/0 且 VALUES 均 91/0；`:536` 显示 `potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`，无 5-1 回退。
- 无新增 `PlaySfx/PlayCue/PlayMusic` 或 RNG 调用点：R99 生产 diff 仅 actors.json；本轮未发现音频调用顺序/音量/切换的新偏差。

## 3. 已读 / 基线确认

- HEAD `dfc65bbcddd7337b9ee6c0b9e279022b54b04c5c`；`git status --short` 开工为空；本轮未改 production/test、未 commit。落盘后 `git status --short` 应仅本文件。
- `docs\INDEPENDENT_W5_M2_REVIEW8_MECH_R141.md` 的 PASS/R7-DATA-01 已关闭结论仅作背景；本报告的通过项全部是上述本轮 fresh 日志（R93 两窗、R49 两窗、Core、scratch 新 seed）。
- W5 finished-adventure replay（pool49、+10 波、BUNGEE intro 重算、40 波等）仍按 R96/W5_SCOPE 明确 deferred，不在本轮任何 PASS 声张内。

## 4. 诚实边界 / 未做

- 未为 `POLE_VAULTING` 在屋顶与预置/购买花盆、Tall-nut、冰冻的真实战斗写新动态探针（官方探针在战斗起点清怪，只出现在预览）；上面 §1.2 是静态源码对照，非动态 PASS。未发现矛盾，不等于已用真窗动态验证该组合。
- 未重扫 pre-4-1、W4 旧全量；未跑 golden/selftest/validate-data/capability/CoordinateGate/LevelIdGate（非本席范围，未用前轮数字冒充本轮）；未做 CN/HD/1920×1080/全屏/听感；未自然手动打 20 波（清场法同 R49/R99），未验用户手操整关体验。
- 既有 Observation（非本轮新报）：R7 DATA 的 O1 — post-5-2 非 finished profile（Level43）重入 5-2 会落 first-run 35 卡含 KERNEL_PULT（现在有 art，但无 shooter）；仍按 R7 O1 记录、属 replay 边界，本轮未重测、不据此新开 FAIL。W5 其余 deferred replay 债务同 R96。

## 5. 证据索引 / 复现

- 主仓 fresh：`runs\w5r9mech_official_800\run.log`（1754 SUMMARY 93/0）、`..._1280\run.log`（1762 SUMMARY 93/0）；`runs\w5r9mech_m1_800\run.log`、`..._m1_1280\run.log`（各 :536 VALUES 91/0、:2425 SUMMARY 144/0）；`work\w5-m2-review9-mech-r141\core.out`（1958/0）。
- 新 seed：`work\w5-m2-review9-mech-r141\scratchproj`（生产/测试相对主仓 diffCount=1，仅 `src\Dev\R93W5M2Probe.cs` 的 `Seed` 常量）；runner `work\w5-m2-review9-mech-r141\run-scratch9.ps1`；`runs\w5r9mech_newseed800\run.log`（:61 波表、:340 11 槽预览、:1732-1733 R99 保存/AwardScreen、:1735 SUMMARY 93/0）。
- 原版锚点：PvZ `Lawn\Zombie.cpp:1712-1800,6417-6424,6640-6646,6685-6699,8020`；项目 `src\Actors\WalkerComponent.cs:173-233,397-437,601-640`、`src\Actors\PlantStackRules.cs:309-333`、`src\Level\ActorSceneBridge.cs:927-934`。
- 复现命令（主仓 fresh 两窗，profile 语言不传 --locale，以免覆盖探针内 CN 段）：
```powershell
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun-r8mech.ps1 -Tag w5r9mech_official_800 -Locale profile -Resolution 800x600 -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun-r8mech.ps1 -Tag w5r9mech_official_1280 -Locale profile -Resolution 1280x720 -Wide -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600 -NoBuild
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun-r8mech.ps1 -Tag w5r9mech_m1_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900 -NoBuild
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun-r8mech.ps1 -Tag w5r9mech_m1_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900 -NoBuild
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-m2-review9-mech-r141\run-scratch9.ps1 -Tag w5r9mech_newseed800 -Res 800x600 -TimeoutSec 600
```

**最终判定：W5-M2 第九轮机制/音频席，审定 HEAD dfc65bb，首通范围：PASS；新 FAIL=0。** 未改 production/test、未 commit；仓内只新增本报告。
