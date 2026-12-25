# W5-M3 第十三轮独立验证 — 机制 / 音频（R141）

> 验证者：fresh `w5-m3-review13-mech`（只读机制 / 音频席；未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review13`。
> 项目：`D:\all\项目\PVZGodotZP`；审定代码 HEAD=`8988fe3d7e745f7e4060b550dba880d54759bfbc`（`8988fe3`，R117 第十二轮唯一 FAIL 全修）。开工及落盘前 `git status --porcelain` 为空（无输出）；本席未改 production/test/data、未 commit；仓内只新增本文件。
> 范围：只验 5-3 / 5-2 / 5-1 与近期改动；**首通**范围。W5 finished-adventure replay 按 `WORLD5_SCOPE.md` §8#11 明确 deferred；磁力吸 Z22 Ladder 按 §8#12 deferred 到 W5-M4 前，不阻断 M3、不计 PASS/FAIL、不声称已修。未重扫 4-1 之前或第四大关旧全量。
> 原版：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称「源」）。证据根：`D:\all\项目\DSH工作区`（下文无盘符的 `work/`、`runs/` 相对此根）。本轮 scratch=`work\w5-m3-review13-mech-r141`。

## 0. 结论（先给 lead）

**PASS — W5-M3 第十三轮机制 / 音频席（HEAD 8988fe3，首通范围）：未发现新的产品级 FAIL，新 FAIL = 0。**

- **第 12 轮唯一 FAIL（W5-M3-R12-MECH-01）的 R117 修成立。** 源 `Reanimation::Update` 即使 `mAnimRate=0`，仍对每条 track 每 100Hz Update 无条件减一次 `mBlendCounter`；R117 在黄油/ice 冻结分支按 `Host.Tick` 每新 tick 调一次 `StepBlendTick`，正常 PLACING seek 也记同一 tick guard。独立真窗逐 tick 读数：T0 butter 后 k1=8、k9=0、k399=0，冻结期 animTime/cursor/animTicks/rem 保持，解冻 k400 时钟正常恢复且 blend 不再残留/重放，AddALadder 仍 step450；ice 400 与新增的 IceTrap5 短冻结边界同样成立。
- **fresh 官方全链全绿**：R105 5-3 800×600 / 1280×720-Wide 各 **94 pass / 0 fail**；R93 5-2 双窗各 **136/0**；R49 5-1 双窗各 **144/0**、各 VALUES 91/0、digest `9C054AD5209480E2` len1068 未变；Core **1993 passed / 0 failed / 0 skipped**；build exit0、两静态门禁 PASS。
- **仓外独立双窗真窗各 25 pass / 0 fail**（同一个 revision、同一个 scratch DLL）：除复验 T0 butter 全逐 tick 源 oracle 外，新增 **T4 mid-blend 被黄油冻结** 和 **IceTrap5 短冻结→blend 未归零即解冻** 两类边界；均逐 tick 对上源 blend 单次递减、冻结停时钟/解冻不补扣、完成时刻不漂移（§3）。
- **音频面**：R117 production diff 只在 `PlantZombieActors.cs` 增加 blend tick guard，未改 `Audio/PlaySfx/PlayFoley/PlayMusic/PlaySample/Rng/Random` 调用或资源；官方 5-3 回归的 `ladder_zombie.ogg` 完成时恰一次直接 sample 仍 PASS，R93/R49 无回归。全部 Godot 跑均 `--mute`，不作实声听感 PASS；未发现新音频 FAIL。

## 1. 本轮 fresh 实跑（HEAD 8988fe3）

| 检查 | 结果 | 证据（相对 `D:\all\项目\DSH工作区`）及 SHA256 / 大小 |
| --- | --- | --- |
| fresh build（runner 内 `dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly`） | exit0；0 errors；本次为增量成功构建（3.41 s） | `work\w5-m3-review13-mech-r141\build.log`，84 B，`448FB8A2CB21F58B3DDA31A53B7EB7726B7B8D911F500AB047AC6F9347897909` |
| R105 5-3 800×600（`--mute`，locale en） | exit0；**94 pass / 0 fail**；810 行 | `runs\w5m3r13mech_800\run.log`，121681 B，`F73F744EE0E7CEDE1056B4128F0439054846DA719DE96CD5D49ED13D29144470` |
| R105 5-3 1280×720-Wide（`-NoBuild`，同 DLL） | exit0；**94 / 0**；810 行 | `runs\w5m3r13mech_1280\run.log`，121770 B，`17B4ED6B4A9E0862E0AF8E29F39C85CCE9D8E09DF0A901ECF46A0AA17C4AF992` |
| R93 5-2 800×600（`r142-chooser-rerun-r8mech.ps1` locale-neutral） | exit0；**136 / 0**；3943 行 | `runs\w5m3r13mech_m2n_800\run.log`，598769 B，`9A92D5ED752C8B0E5B3FCFB0AB9213B30E3F7F2357B5976FED92200795575186` |
| R93 5-2 1280×720-Wide | exit0；**136 / 0**；3953 行 | `runs\w5m3r13mech_m2n_1280\run.log`，600341 B，`2AE2E313FEE1D1E60B1498E2C6B7997DD3E9CD85354BE3233DF2F5796B323C04` |
| R49 5-1 800×600 | exit0；**144 / 0**；VALUES 91/0；digest 9C054AD5209480E2 len1068；3083 行 | `runs\w5m3r13mech_m1_800\run.log`，429263 B，`CCB875E35010E77EDDF5C677AFD81E6C52D559E24035E197FED89791358D8DA2` |
| R49 5-1 1280×720-Wide | exit0；**144 / 0**；VALUES 91/0 同值；digest 同值；3080 行 | `runs\w5m3r13mech_m1_1280\run.log`，429276 B，`66F1A111ADD7AD81D20619EE9A944C63E8668F3B875DE3270F34DF0DB5F03CD1` |
| Core 全量 `dotnet test tests\PVZGodotZP.Core.Tests\... --no-build` | exit0；**1993 passed / 0 failed / 0 skipped**（17 s） | `work\w5-m3-review13-mech-r141\core-full-tests.out`，334 B，`151937B1818505A34262CE03C9641303E64F8F87D388FFF3441A810623F2578E` |
| CoordinateGate / LevelIdGate | 各 PASS（205 / 185 files，exit0） | `...\coordgate.log` 110 B `8DBEC905EE1A9E4B4E4148A561EBEA7942F9AF18B0DE1EA97AFE52043AB8A42F`；`...\levelidgate.log` 148 B `76579964643719C87F33821A6738B909D36AC0159D6234904D00A51D5F59D955` |

六份 Godot runner 全部 `exit=0 timedOut=False`，日志中 `^R105M3 FAIL` / `^R93M2 FAIL` / `^R49 FAIL` 各 0 行；所有 Godot 均 `--mute`。R49 VALUES：`potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`，800/1280 同值。官方命令与汇总：`work\w5-m3-review13-mech-r141\official-runs.txt`；脚本 `run-official.ps1` 2797 B `C97538BF88EAEC1EFE0F68FC571BAD8C16E52D7ECB1FF533FB0C98183B1E10CD`。

R105 800 中上轮目标与 R117 的原文（同一行号；1280 全同）：

```
L616 R105M3 PASS R115 placing-headless setup ...
L619 R105M3 PASS R115 Z22 PLACING mid HeadDropped ... anim_placeladder keeps advancing elapsed→50 final cursor11.0 blend→0
L623 R105M3 PASS R116 chilled-at-entry Z22 PLACING (bridge ApplyChillToActor): T0 ... cursor=.11(not.22)/blend9/time=.01/animTicks1/rem50; T1 .22/blend8; ... loop at update#101
L628 R105M3 PASS R116 mid-chill Z22 PLACING: ... T0+5 ... animTicks6/rem45/time≈.12/cursor1.32/blend4; ...
L635 R105M3 PASS R116 chill20-after-transition expiry: ... exactly19 chilled updates then warm; float32 loop at update#60 ...
L640 R105M3 PASS R117 butter bridge ApplyButterToActor at PLACING T0: ... afterApply blend=9 counter=400 placing=True; T0 blend=9 cursor=0.22 time=0.02 anim=1 rem=50 clip=anim_placeladder; k1=8/True k9=0/False k399=0/False k400=0/False k409=0/False; k400 time=0.04 cursor=0.44 anim=2 rem=49 counter=0; k409 time=0.21999997 cursor=2.4199996 anim=11; frozenTimeBad=False clockBad=False cursorBad=False; steps=450 ladder=True climb=True shield=0
L646 R105M3 PASS R117 IceTrap400 during PLACING T0..T9: ... afterSet blend=9 ice=400; k1=8/True k9=0/False k399=0/False k400=0/False k409=0/False; k400 time=0.04 cursor=0.44 anim=2 rem=49 ice=0; ... steps=450 ladder=True climb=True shield=0
L650 R105M3 SUMMARY tag=w5m3r13mech_800 wide=0 pass=94 fail=0 ...
L479 R105M3 PASS R106 SOUND_LADDER_ZOMBIE PlaySample on ladder placement completion: exactly one direct sample cue ladder_zombie.ogg on the AddALadder tick | newCues=[ladder_zombie]
```

## 2. R117 目标修与源/项目对账

- **源**：`Lawn/Zombie.cpp:4085` 进入 PLACING 时 `PlayZombieReanim(anim_placeladder, PLAY_ONCE_AND_HOLD, 10, 24.0f)`；`PvzpLib/Reanimator.cpp:1335-1345` 的 PlayReanim/StartBlend 设各 track blend counter=10。每次 `Zombie::Update` 末尾仍 `UpdateReanim()`→`Reanimation::Update`；`:434` 对 rate0 只加0，但 `:505-509` 的 `if (aTrack->mBlendCounter>0) aTrack->mBlendCounter--` 无条件执行（`Zombie.cpp:4649-4657` 冻结时只跳 UpdateActions/Position，不跳 UpdateReanim）。故 T0 后 9，冻结 k1=8…k9=0，400t 解冻时源早已0；同源 Rule 对 mAnimRate=0 只冻结 mAnimTime，不冻结 blend 的 100Hz 时钟。
- **R117 生产 diff 仅 `src/Presentation/Actors/PlantZombieActors.cs`**（SHA256 `2BA410165662686B0B831834F8C355C248DCF8D44F8CE5F4E1AF622873745F09`；只读主仓与 scratch 副本同哈希）：`:1593-1599` 新增 `_lastPlacingBlendHostTick`；`:2178-2195` 在既有 `HoldBodyForIceTrap()` 后，仅当 `State.LadderPlacing` 且 `Sprite.Body` 存在、`Host.Tick != _lastPlacingBlendHostTick` 时记 tick 并 `if (HasActiveBlend) StepBlendTick()`；`:2294-2305` 正常 PLACING seek 后记 `_lastPlacingBlendHostTick = Host.Tick`。`StepBlendTick` 对所有仍有 counter 的 track 各减1，`SeekTimedClipAtTime` 继续只在 localFrame 变时减1，二者由 ticket guard 避免同 tick 双扣。
- **实际调用顺序对得上**：`Actor.cs:741-748` 每 `Actor.Tick` 是 `ActorSimulation.Step` 后立即 `SyncVisualFrame()`；`LevelRuntime.Advance.cs:65-112` 先 `Bridge.Tick`（actors），后才 `UpdateBattle`→`UpdateProjectiles`（`LevelRuntime.Update.cs:462-508`）调 butter bridge。故 PLACING 转态 tick 的正常 Sync 已记 guard，同一 host tick 内命中/立即 `ApplyButterToActor`（`ActorSceneBridge.cs:1844-1851` 末尾 Sync）不会从10/9多扣；下一 host tick 才从9→8。解冻 tick 因 counter 先降到0而走正常 seek 分支，不补扣。
- **Core 新测试**：`tests/PVZGodotZP.Core.Tests/W5M3R117Tests.cs` 的 `ButterFrozenMidPlacing_...` 以真实 Step 钉住冻结期状态/计数与解冻/完成；全量 1993/0。它是 simulation 防线，不单独证明 Body blend；Body 的证明是 R105 官方双窗和下述独立仓外真窗探针。

## 3. 仓外独立真窗与新增边界（本轮新方法）

**夹具**：`work\w5-m3-review13-mech-r141\scratchproj` 是从上轮仓外 scratch 项目复制并仅同步 HEAD 的 `PlantZombieActors.cs`（哈希同主仓），另加本轮独立 `src\Dev\W5Review13MechProbe.cs`（48615 B，SHA256 `6D9366AED81D16A05F9634EAE9CDB4F03CAC37EE1BB31F8888663BA27D8BAE1F`）与 `.tscn`（203 B，`2C80961C3A6C778CC267D9FE22A5B69EB129334EA424C32B32005AAFF9AFAC93`）；主仓未改。scratch 的 fresh build exit0、0 errors、185 warnings、17.96 s（`runs\w5r13m_indep_800b\build.log` 86 B `A70CC442BB5E6DB5C99910AE0204974C28BAA3A9CBA34873D581B29B2CC8AAF0`）；runner `run-scratch.ps1` 4335 B `BE673D515CD099BABDF38CF676146DB01846278A5E83BFD83DA9091EE696F66A`。

**流程不是 headless/直接调 Body**：真实 Windows 窗口 → 真 `LevelScene` 5-3 chooser（Interactive/pool35，真选6卡）→ 真种 `WALL_NUT` 在预置盆 (2,0) → `SpawnZombieAtForTest("Z_22",330,0)` → `Call(rtL,"Step")` 到 PLACING → 与生产命中同一 `IActorCombatBridge.ApplyButterToActor(handle)`（True）或受控 `IceTrapTicks` 边界 → 每 tick `Step` 后再读 `Actor.Tick` 实际同步的 `Sprite.Body`；每个 tick 另加两次 `SyncVisualFrame()` 验幂等。三组用新 seed 2026121301/02/03，非复制前轮种子。

| 独立用例 | 逐 tick 读数 / 源 oracle | 结果 |
| --- | --- | --- |
| **T0 butter**（seed 2026121301） | 真窗到 PLACING trans=224：`anim_placeladder cursor.22 blend9 active time.02 animTicks1 rem50`；Apply 后 c=400/placing true/blend 仍9。k1..399（每 tick 额外双 Sync）严格 `blend=max(0,9-k)`：k1=8、k9=0、k39..399=0 且 active=false；ButteredCounter=400-k；cursor/time/animTicks/rem/clip 全保持。k400：counter0、time .04、animTicks2、cursor .44、rem49、blend0；AddALadder step450、ladder/climb/!placing。 | **25/25 项内 PASS** |
| **T4 mid-blend butter**（seed 2026121302，**官方 R117 只测 T0**） | T0 后先正常4 tick：time.099999994 cursor1.0999999 blend5 active animTicks5 rem46；同 tick Apply 后 blend 仍5/counter400。冻结 j1..399 严格 `blend=max(0,5-j)`：j1=4,j4=1,j5=0,j399=0；时钟/cursor/animTicks/rem 保持。j400 解冻 time.12/animTicks6/cursor1.32/rem45/blend0，无补扣；j446 AddALadder（4 个前置正常 tick+446=从 T0 起450），climb/!placing。 | **PASS** |
| **IceTrap5 短冻结**（seed 2026121303，**官方 R117 只测 ice400**） | T0 立即 `IceTrapTicks=5` 再 Sync：仍 blend9/active/time.02/cursor.22/ice5。k1..4 冻结：ice4..1、blend8..5、time/cursor/animTicks1/rem50 保持。k5 counter 顶部归0的当 tick 即正常 seek：time.04、animTicks2、cursor.44、rem49、**blend仅从5降为4（一次）**；k6..9 blend3→0，无补扣/重放；最终 ladder/climb 于 firstLadder55。 | **PASS** |

**双窗**：`runs\w5r13m_indep_800b\run.log`（140621 B，`C05728C8A684720C42DE6D9744D30554F805DA1C6E38F1E66F9A7DF3FD18D544`）与 `runs\w5r13m_indep_1280\run.log`（140646 B，`0A85FFCC6468D1D1B7AA2C355DD4CCE023904B1B43491B1ADD39ACF264FCEF81`）均 `R13M SUMMARY ... pass=25 fail=0`、exit0；800 `display=Windows visible=800x600`，1280 `visible=1066x600`、`1280x720-Wide`。两窗各 25 项含窗口/chooser/preset 等夹具 PASS 与上表产品断言，正文数值一致（仅 tag/宽屏文案差）。

**探针自校透明记录（不计产品 FAIL）**：首次 `w5r13m_indep_800` 为 **24 pass / 1 fail**；唯一 FAIL 的详情同时写 `bad=0 j4=1 j5=0 j399=0 thaw400=True firstLadder=446 climb=True placing=False`。逐条核对发现本席把 j 的预期写成从 T0 起的450，而这组有4个 butter 前正常的 tick，实际总完成=4+446=450，且每个 tick 的产品量均等于源 oracle。只改仓外探针的期望 `450→446` 与文案（不改产品、不改主仓测试）后重跑得 800b / 1280 各 25/0；初始日志 `runs\w5r13m_indep_800\run.log`（140282 B，`4ED2E51CA0958B483E2925BFEC551524F00ECE39DCC3DA0B55D8EB1081B6A494`）保留作校准轨迹，**不把探针自误计作产品 FAIL，也不把未修正日志当 PASS 证据**。

## 4. 回归、音频与边界

- **R115/R116 仍成立**：fresh R105 94/0 双窗同时重跑并通过其 warm 50t、R115 断头 hold（L616/619）、R116 chilled-at-entry（T0 cursor .11/blend9/time.01/anim1/rem50→101 步 Add, L623）、mid-chill（6 warm→chill→90步，总95; L628）、chill20到期（19 chilled→warm, 60步 Add; L635）全部断言。R117 diff 未改 `LadderComponent`/ActorSimulation/带速率时钟；12 轮失败不是被跳过，而是由新冻结 blend 分支补齐。
- **音频**：R117 diff 无音频/资源改动（对 diff 检索 `Audio|PlaySfx|PlayFoley|PlayMusic|PlaySample|Rng|Random` 0 命中）；R105 800 L479（1280 同）仍钉住 `SOUND_LADDER_ZOMBIE` 在 AddALadder tick 恰一次 `ladder_zombie` direct sample，R93/R49 fresh 双窗也 0 FAIL，故无新音频 FAIL。所有 Godot 均静音，**不作实声听感/录波 PASS**。
- **未重扫**：未重跑上一轮另写的 610+边界 Core scratch oracle（其被测 simulation 源码未被 R117 改；本轮官方 R105 的 chilled/断头回归和新增独立真实呈现边界为 fresh 证据）；未做完整20波自然通关/奖励/存档/像素级800/1280比对；未跑 validate/golden/selftest/capabilities（本轮机制/音频只读审查的主链是双窗 R105/R93/R49+Core+两静态门禁）。未重扫4-1前/第四大关旧全量。
- **deferred 未计 PASS/FAIL**：W5 finished-adventure replay（SCOPE §8#11）、磁力吸 Z22（§8#12）仍未修、未声称已修。
- **OBS-R13-MECH-01（非 FAIL）**：`W5M3R117Tests` 名称/内容只钉模拟时钟与完成状态，不直接断言 ReanimPlayer track blend；若未来只守 Core 很容易再漏 presentation-only 回归。本轮已有 R105 官方 R117 双窗与独立双窗补足，故仅是测试覆盖建议，不是产品缺陷。`LadderPlacingAnimTicks` 冻结时仍不增的旧诊断 OBS 原样保留，不用于呈现/完成。

## 5. 复现命令与证据索引（cwd=`D:\all\项目\DSH工作区`）

```powershell
# fresh 官方双窗六跑 + Core 全量 + 两静态门禁（脚本内先 build）
pwsh -NoProfile -File work\w5-m3-review13-mech-r141\run-official.ps1
# 独立真窗（已构建 scratch DLL；两窗各25/0）
pwsh -NoProfile -File work\w5-m3-review13-mech-r141\run-scratch.ps1 -Tag w5r13m_indep_800b -Locale en -Resolution 800x600 -Scene res://src/Dev/W5Review13MechProbe.tscn -TimeoutSec 600
pwsh -NoProfile -File work\w5-m3-review13-mech-r141\run-scratch.ps1 -Tag w5r13m_indep_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/W5Review13MechProbe.tscn -TimeoutSec 600
```

- 官方：`runs\w5m3r13mech_800\run.log`、`...\w5m3r13mech_1280\run.log`、`...\w5m3r13mech_m2n_800\run.log`、`...\w5m3r13mech_m2n_1280\run.log`、`...\w5m3r13mech_m1_800\run.log`、`...\w5m3r13mech_m1_1280\run.log`；`work\w5-m3-review13-mech-r141\{build.log,core-full-tests.out,coordgate.log,levelidgate.log,official-runs.txt,run-official.ps1}`。
- 独立真窗：`work\w5-m3-review13-mech-r141\runs\w5r13m_indep_800b\run.log`、`...\w5r13m_indep_1280\run.log`；`...\scratchproj\src\Dev\W5Review13MechProbe.cs/.tscn`；`...\run-scratch.ps1`。
- 引用源：`PvzpLib\Reanimator.cpp:427-527`、`:505-509`、`:1335-1345`；`Lawn\Zombie.cpp:4085`、`:4400`、`:4617-4657`、`:6591-6647`、`:8524-8562`、`:8493-8522`。引用项目：`src\Presentation\Actors\PlantZombieActors.cs:1593-1599,2178-2195,2294-2305,2534-2538`；`src\Presentation\Reanim\ReanimPlayer.cs:1508-1515,1527-1537`；`src\Presentation\Actors\ActorSprite.cs:1387-1409`；`src\Presentation\Actors\Actor.cs:741-748`；`src\Level\LevelRuntime.Advance.cs:65-112`；`src\Level\LevelRuntime.Update.cs:462-508`；`src\Level\ActorSceneBridge.cs:1844-1851`。

## 6. 最终判定

**PASS — W5-M3 第十三轮机制 / 音频席，HEAD 8988fe3，首通范围：新 FAIL=0。** 第 12 轮唯一 FAIL（PLACING 被黄油/ice冻结时 blend 不随 100Hz Update 递减）经源码对账、R105 双窗 fresh 官方回归和独立双窗新边界真窗均确认已修：源速率0只停 mAnimTime；blend 仍每 host tick 一次，冻结结束不补扣、不把旧 blend 重放，完成时刻不变。R115/R116 全链仍成立；音频无新增错误（静音范围，不作实声听感）。deferred 的 W5 finished replay、磁力×Z22 不计入。本席只新增本报告，未改 production/test/data、未 commit。
