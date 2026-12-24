# W5-M2 第十一轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证者：fresh `w5-m2-review11-data`（未参与 W5-M1/M2 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review11`。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD=`34b6281ba82d248a20867eb38080d783f4dfac36`（`34b6281`，R100 Bungee preview 修复）。开工 `git status --short` 为空；本席未改 production/test、未 commit，仓内只新增本文件。
> 仓外产物在 `D:\all\项目\DSH工作区\work\w5-m2-review11-data-r141`、`work\runs\w5r11data_*`（下文相对 `D:\all\项目\DSH工作区`）。原版对照=`work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。
> 已读：`docs\FIDELITY_GATES.md` 全文；`WORLD5_SCOPE.md`（首通/5-2/R96 replay deferral 条款）；`W5_M2_R93`–`R100` 全文；`INDEPENDENT_W5_M2_REVIEW1..10_{DATA,MECH,VISUAL}_R141.md` 各轮标题、结论/FAIL 与关键段（REVIEW10 DATA 全文）；`W5_M1_R49..R93` 各轮标题、结论/修法摘要。范围：只验 5-2 / 5-1 边界 / R100 近期改动，首通范围；W5 finished-adventure replay 按 W5_SCOPE/R96 明确 deferred；不重扫 pre-4-1 与第四大关。

## 0. 结论（先给 lead）

**FAIL — 新发现 1 个 5-2 首通可达的 Bungee 预览交互缺陷（R11-DATA-01，中），800×600 与 1280×720-Wide 均复现。**

**R11-DATA-01：R100 把 Bungee 命中矩形改为读取 `State.Altitude`，但进入 `Phase.Chooser` 后项目 runtime 不再 tick 预览 Bungee；该 altitude 永远停在进入选卡时的 1，而原版在 `SCENE_LEVEL_INTRO` 的 seed choosing 期间仍然更新 off-board 僵尸的 `mPhaseCounter/UpdateZombieBungee`。** 原版该 sin 曲线整周期为 **0..80**（R100 报告写的 0..40 不是源码事实），因此矩形应随高度持续变化；项目真实等待 2.6 秒后仍按 alt1（world y71..165）判定，而原版同一时刻应约 alt45（world y27..121）。自写双窗探针在正常时钟实等 2.6s，**真实 pointer hover 源可点区域 world(940,50) 无 Bungee tooltip**；R100 报告的 111/0 因固定冻结帧只覆盖 alt1，不能发现此漂移。

| 项 | 结果 |
| --- | --- |
| R10-DATA-01 的 current-alt 结果（Bungee 110×94 -20,+22、max mY、点选/图鉴） | **修复在进入选卡的 alt1 帧成立**；独立双窗 C6/C7 + 官方 111/0×2 |
| R10-DATA-02 Bungee tooltip 特判 top=actorY / x=center−half | **alt1 帧成立**；独立双窗框 `(560/693,50,100×27)`，官方新检查通过 |
| 5-2 数据 / route / 首通 fallback / KERNEL_PULT award 回归 | 官方 R93W5M2 双窗各 **111/0**；Core **1959/0** |
| 5-1 边界 | 官方 R49 双窗各 **144/0**；VALUES **91/0**；两窗 digest 同 `9C054AD5209480E2` len1068 |
| **新 FAIL** | **1（R11-DATA-01；一个根因，自写探针 C5/C9 两条断言命中）** |

## 1. R11-DATA-01 — R100 `live altitude` 的前提不成立：Chooser 内 StateTimer/Altitude 冻结

### 1.1 原版证据（seed choosing 时预览仍运行；高度周期 0..80）

- `PvZ\Lawn\Zombie.cpp:4311-4328`：`Zombie::Update()` 的 doUpdate 条件含 **`!IsOnBoard()`**；`mFromWave=ZOMBIE_WAVE_CUTSCENE` 的街景预览 `IsOnBoard()==false`（`:4291-4296`），所以无论 `mGameScene` 为 INTRO/CHOOSER 都更新。`：4347-4350` 每100Hz tick 递减 `mPhaseCounter`（非 immobilizied），`:1366-1369` 调 `UpdateZombieBungee()`；`:1389-1396` `mAltitude = PvzpAnimateCurve(200,0,mPhaseCounter,40,0,CURVE_SIN_WAVE)`，counter<=0 时先求值再复位200。
- `PvZ\Lawn\Board.cpp:5721-5814`：`Board::Update()` 调 `mCutScene->Update()`、UpdateGame（:5813）；`UpdateGame()` `:5659-5680` **先 `UpdateGameObjects()` 才在非 PLAYING 时 return**；`UpdateGameObjects()` `:4981-4995` 遍历全部 mZombies 调 `Zombie::Update()`。故 seed choosing 并不冻结预览僵尸。
- `PvZ\PvzpLib\PvzpCommon.cpp:367-384` + `PvzpCommon.h:135,180`：t=(age−200)/(0−200)，`CURVE_SIN_WAVE` 为 `sinf(2πt)`，返回 `(end−start)*sin + start` 后 `FloatRoundToInt`（正数 +0.5 截断）。`start=40,end=0` 在 t∈(0,1) 的负半周产生 **最高80**，不是40。项目自己的 `BungeeComponent.CutsceneAltitudeFor`（`src\Actors\BungeeComponent.cs:211-219`）已是该完整 sin 式，R52/W5-M1 REVIEW2 也明确记录 40→0→40→80→40；R100 文档 §1 写“altitude 40..0 / 0..40”、探针只验 alt0/40 是对源范围的低估（纯 helper 用实时值本身可处理80，并未单独因此计第二条 FAIL）。

### 1.2 项目根因（R100 新命中逻辑依赖的字段在 Chooser 中不更新）

- `src\Core\SeedChooserLayout.cs:375-385`：`PreviewZombieScreenRect(...isBungee,float altitude)` 把矩形 top 改为 `actorY − altitude + 22`；R100 注释声称“live altitude”。`src\Level\LevelScene.SeedChooser.cs:1618-1642` 的 `ChooserPreviewZombieAt` 把 `state.Altitude` 传入；tooltip `:1748-1751` 同。
- 但 `src\Level\LevelRuntime.Advance.cs:15-24` 的 `Advance(deltaSeconds)` **在 Phase.Chooser 直接 return**；`Step()` `:27-30` 同样直接 return。唯一的 preview 更新 `ActorSimulation.cs:254-260` → `BungeeComponent.TickPreview`（`BungeeComponent.cs:224-233`，递减 StateTimer、写 Altitude）只在被 tick 的桥模拟内调用。`LevelScene._Process` 在 Chooser 仅 `AdvanceRuntime`（立即返回）+ `UpdateChooserClock`（只动选卡 UI 的 `_chooserAgeTicks` 等），没有任何独立预览时钟。
- 该冻结在 R100 之前已存在（M1 REVIEW8 曾记录真实 Intro→Chooser 后 elapsed=676 停止）；R100 **新将命中矩形/来源修正建立在 live alt 上**，所以这是当前 HEAD 在5-2真实交互面上的新确认缺陷，不是重报 R10-DATA-01/02：alt1 时二者的具体错 rect/错锚点确实已修。

### 1.3 双窗 fresh 实跑（真实非 headless，正常墙钟，新角度=换掉冻结帧夹具）

独立 scratch：`work\w5-m2-review11-data-r141\scratchproj`（src/tests 从 HEAD 逐文件 SHA 同步，仅新增 `src\Dev\W5Review11DataR141Probe.cs/.tscn`；未动主仓）。真实 `LevelScene.tscn` → `_levelId=5-2`、`_seed=20261277`、post-5-1-shaped `R175Win` profile（Level42/not finished/unlocks35）→自然 Intro→Interactive Chooser@4250（11 previews，Bungee@(950,50)，camera 800=380 / wide=247）。**进入 Interactive 后设 `Engine.TimeScale=1.0`，`GetTree().Paused=false`，用真实 ProcessFrame 等待 2612ms（157帧），不调用任何私有 tick helper、不手工改 StateTimer/Altitude。**

| 检查 | 800×600 | 1280×720-Wide | 证据（`work\runs\w5r11data_alt_*\run.log`，两窗同号） |
| --- | --- | --- | --- |
| 进入时 | tick4250 / timer157 / alt1 / elapsed425 / progress .333328813 / chooserAge25 | 同左 | `:162` |
| 正常时钟 2.612s、157帧后 | tick4250 / timer157 / alt **1** / elapsed425 / progress .333328813 / chooserAge **284** / paused=False / timeScale1 / 157样本 distinct **1** | 同左 | `:165-166` |
| 独立源公式：从 timer157 继续 220 次100Hz更新 | min **0** / max **80** / distinct **73**；first20 `[1,0,0,0,0,0,0,0,0,0,0,0,1,1,1,2,2,2,3,3]`；按墙钟261次更新应 alt **45** | 同左 | `:167` |
| 当前 alt1 的 R100 内部正确性：world(940,100) | `ChooserPreviewZombieAt`=BUNGEE；真 hover tooltip `(560,50),(100,27)` | 同 hit / 框 x=693 | `:171` |
| 冻住 alt1 的实际情况：source 高处点 world(940,50) | frozen rect world x930..1040,y71..165 不含；无其他 preview rect 含；`ChooserPreviewZombieAt`=null；**真 hover `_chooserLastTooltipRect=(0,0),(0,0)`** | 同左，local=(693,50)，无 tooltip | `:173-174`（800）；1280 `:173-174` |
| 源在墙钟时刻的可点性 | t157 后第261次更新 alt≈45 → Bungee rect world top=50−45+22=**27**、bottom121；world(940,50) 在其中，应为 Bungee、tooltip 源特判 top50 | 同左 | `:169,174,167` |
| 探针 SUMMARY | exit **1**，**12 pass / 2 fail**（C5=alt不随源live，C9=该源可点区hover应出tooltip）；stderr 重复的232-233两行是同一C5/C9的镜像，不是4条 | wide=1 同12/2 | `:177`，STDERR `:232-233` |

**结论链**：同一次真实正常时钟等待中，`_chooserAgeTicks` 25→284 证明 `_Process`/UI 在运行，Engine未暂停且 TimeScale=1；`rt.TimelineTick`、预演 StateTimer、Altitude、elapsed、progress 全部不变，证明 runtime 冻结。原版同墙钟周期会把 Bungee 抬到 alt≈45（此前/此后0..80），项目仍用 alt1 矩形。故 **R100 修复只在冻结高度这一帧自洽，不能实现“Bungee preview per-type rect+altitude”的源等价；用户等到 Bungee 升高后，上方大片源可点区无 hover/tooltip、无图鉴入口（且源已移动后的矩形与冻结矩形整体不一致）**。新 FAIL=1（根因一个，C5/C9为同根两条产品期望失败），定中（预览交互错误、非数值/战斗阻断），应打回；需修的是 Chooser 期间预览 Bungee 的源 100Hz 时钟（以及其呈现同步），不是再改一个静态公式。

## 2. R100 原两项与回归的 fresh 复验（为免把全绿误当反证）

- **官方 `R93W5M2Probe`（同源 fresh build，无 locale 覆盖副本；避开已知默认 runner `--locale en` 覆盖 probe CN profile 的3条工具假FAIL）**：800 `w5r11data_off_800`：exit0，**111 pass / 0 fail**，24 PNG，`run.log:2099`；SHA256 `574482C6029DBDFA91D1597B02C91ADCF5FC73276150DDD14B5F3151FC0C64FD`。1280-Wide `w5r11data_off_1280`（-NoBuild）：exit0，**111/0**，24 PNG，`:2107`；SHA256 `9914CF6576F3DABACFD4DEEFBD8601289184BE4A69327EE7F98BD75CDE374036`。R100 的 :~470-505 检查全是 tick4250 的冻结帧；因此双窗 111/0 与 R11-DATA-01 不矛盾。
- **官方 `R49W5M1Probe` 5-1 边界**：800 `w5r11data_m1_800` exit0，`run.log:536` VALUES 91/0（potCount25、cabbageHitHealth230、shield1100、bungeeWaves[5,9]、sky2、releasedDrops1、FLOWER_POT、savedLevel42、hasFlowerPot=True），`:537` digest `9C054AD5209480E2` len1068，`:2425` SUMMARY144/0；SHA256 `EDF3A5EA3AA78FE73D12E84779D8A81CA5A3CEE09B8AAF9977B8253122A4A690`。1280-Wide `w5r11data_m1_1280` 同 VALUES/同 digest、144/0，SHA256 `DAA2CF9920FBF569764524A5935B34888CC0F4089BAF5FB5554DADCA23091F47`。
- **构建 / Core**：首次官方 runner 构建 `work\runs\w5r11data_off_800\build.log`：exit0，**0 warnings / 0 errors**（3.99s；SHA256 `476B2D1B562FA4065F4AFA02A665EA07DCEA5223022895696150B101041BFE94`）。`dotnet test ... --no-build`：**1959 passed /0 failed /0 skipped**，exit0；`work\w5-m2-review11-data-r141\core-full.log` SHA256 `8BB8919AA9E747065362B961038B97D58C9C71789B9BD23F47EF6F6B80D22E0A`。Official R100 Core test existed, but all green does not exercise wall-clock chooser. 
- **R100 已知失败点复验**：官方双窗 111/0 表明 alt1 的 Bungee rect、重叠 max-mY Buckethead、left source area hover/click、Bungee top50 特判、普通 Bucket tooltip 回归全过；本席独立探针 C6/C7 同样确认 `ChooserPreviewZombieAt` 与真 pointer 的 tooltip。未发现 R100 在 alt1 这帧的额外错误，也未重开 pre-4-1/W4 全量。

## 3. 复现命令 / 证据索引（相对 `D:\all\项目\DSH工作区`）

```powershell
# official M2 + 5-1 boundary (same main runner copy; locale args omitted for known probe-locale tool issue)
pwsh -NoProfile -File work\w5-m2-review11-data-r141\runner-nolocale.ps1 -Tag w5r11data_off_800 -Locale profile -Resolution 800x600 -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File work\w5-m2-review11-data-r141\runner-nolocale.ps1 -Tag w5r11data_off_1280 -Locale profile -Resolution 1280x720 -Wide -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600 -NoBuild
pwsh -NoProfile -File work\w5-m2-review11-data-r141\runner-nolocale.ps1 -Tag w5r11data_m1_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900 -NoBuild
pwsh -NoProfile -File work\w5-m2-review11-data-r141\runner-nolocale.ps1 -Tag w5r11data_m1_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900 -NoBuild
# independent new-angle probe (real clock; exit1 = C5/C9 confirm product defect)
pwsh -NoProfile -File work\w5-m2-review11-data-r141\run-scratch11.ps1 -Tag w5r11data_alt_800 -Res 800x600 -Seed 20261277 -TimeoutSec 300
pwsh -NoProfile -File work\w5-m2-review11-data-r141\run-scratch11.ps1 -Tag w5r11data_alt_1280 -Res 1280x720 -Wide -Seed 20261277 -TimeoutSec 300
```

| 证据 | 关键值/锚 |
| --- | --- |
| `work\runs\w5r11data_alt_800\run.log` | 235行；SHA256 `8B1BF4E845C66A19CDE6BE6A0E115341B053514D21314F47E213CB81FC9F8A2B`；`:162,165,167,169,173-174,177`；exit1 12/2 |
| `work\runs\w5r11data_alt_1280\run.log` | 235行；SHA256 `16504A1E20199927BA519A31FBA006FB6305DAF0B47982B49E58B910F785BFF1`；同号锚、wide=1 12/2；exit1 |
| `work\runs\w5r11data_alt_800\..._01_frozen_alt1_hover_inside_bungee_rect.png` | 460112 B；SHA256 `2E91F70356E2D333C2A7E6142DFA21F4F2FC704D8D8F428A31D1CF72D6775B85`；alt1内点有 tooltip `(560,50)` |
| `..._02_frozen_alt1_misses_source_high_alt_bungee_region.png` | 466349 B；SHA256 `3F30B2C9F6A7BC2C912D998EE709D55D6B783947ADF1F8C545A15CA0F65D30BE`；world(940,50)真hover后无tooltip |
| `work\runs\w5r11data_alt_1280\..._01_...png` / `..._02_...png` | 1024171 B `B725C9E9...` / 1031530 B `DB41F7E4...`（全值见 run.log 同目录）；wide 同行为 |
| scratch 探针 `work\w5-m2-review11-data-r141\scratchproj\src\Dev\W5Review11DataR141Probe.cs` | 最终 SHA256 `45DF708940154B6707853BA21A1097D029752E2C492C7D59129E0A8BC88C040F`；`.tscn` `1455FF67...`；scratch-build3 `0 errors`（156 warning为既有）；runner `6B96D9F0...` |
| 代码锚 HEAD | `src\Level\LevelRuntime.Advance.cs:15-30`（Chooser return）；`src\Actors\ActorSimulation.cs:254-260`；`src\Actors\BungeeComponent.cs:213-233`；`src\Core\SeedChooserLayout.cs:375-402`；`src\Level\LevelScene.SeedChooser.cs:1618-1642,1748-1764` |
| 原版锚 | `PvZ\Lawn\Zombie.cpp:1389-1396,4291-4296,4311-4375`；`PvZ\Lawn\Board.cpp:4981-4995,5659-5680,5721-5814`；`PvZ\PvzpLib\PvzpCommon.cpp:367-384`；`PvzpCommon.h:135,180`；`Zombie.cpp:338` Bungee rect / `:8305-8322` GetZombieRect |

## 4. 诚实边界（未做/不计 PASS）

- 未改 production/test、未 commit；未自然手打20波，未重扫 pre-4-1/W4 旧全量，未验5-3..5-10；W5 finished-adventure replay 按 R96/W5_SCOPE deferred，不以此 fail/PASS；未做 HD/1920×1080/CN/听感。
- 本轮未跑 golden/selftest/validate-data/capability/CoordinateGate/LevelIdGate；只报告已实跑的 fresh build/Core/官方 R93+R49 双窗/自写双窗探针。无证不冒充绿。
- 新 FAIL 的冻结根因在 R100 之前已有实现路径；本席将其定为当前 HEAD 新发现 FAIL 是因为 R100 的 “Bungee per-type rect+altitude” 正是建立在该 state.Altitude 上，而真实 Chooser 下它恒定；不是因为 R10-DATA-01/02 的 alt1 特判没有修好。

**最终判定：W5-M2 第十一轮数据 / 交互 / 预览，审定 HEAD `34b6281`，首通范围：FAIL；新 FAIL=1（R11-DATA-01：Chooser 期间 Bungee StateTimer/Altitude 冻结，R100 的 altitude 命中矩形/悬停不随原版0..80周期运行；双窗真实正常时钟复现）。**
