# W5 M1 第九轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-review9-visual`（独立只读；未参与 R49–R66 制作或前八轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review9`。
> 项目：`D:\all\项目\PVZGodotZP`；`HEAD=f466c9b3ef4f7b692d592cb88349d6e86a70ffa6`（f466c9b，R66）。开工 `git status --short` 为空；本席未改 production/test、未 commit，仓库内唯一新增为本文档。
> 原版：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`。runner 为 lead 指定 `work\r142-chooser-rerun.ps1`。环境：Windows 真实窗口（非 headless）、`--mute`、隔离 APPDATA/profile、seed=20261213、en、800×600 与 1280×720 `-Wide`（可见 1066×600）、无 HD。
> 已读 FIDELITY_GATES、USER_BUG_LEDGER、WORLD5_SCOPE、W5_M1_R49/R50/R52/R54/R56/R58/R60/R62/R64/R66，以及前八轮 tri-review（八份 VISUAL 全文；其余读结论/FAIL/各轮复核项）并核源码。

## 0. 结论（先给 lead）

**PASS（第九轮视觉 / 坐标 / 宽屏席位：0 个新 FAIL；REVIEW8-VIS-01/MECH-01 的 REANIM_LOOP 回绕目标已闭环）。**

R66 对 LOOP 的 float32 `+=` 后 `while (>=1f) -=1f`，以及 ONCE_AND_HOLD 的 `>=1 → clamp 1f`，在代码中逐路径落地。fresh 双窗作者探针各 **92 pass / 0 fail**，R66 新增实测给出 warm `T0+124` 为 p=**1.7881393e-6**、逐位 `0x35F00000`、live cursor frame **0**，不再停在 frame18；warm 落地后 ApplyChill 的 `T0+248` 为 p=**.99999756**、cursor 18.9999、live frame **18**，不再提前 frame0。独立 Python IEEE-754 float32 oracle 的对应值/位型与日志一致。之前 R60/R62/R64/层序/宽屏/像素 A/B 的 fresh 原断言也全部仍过。

**证据强度边界**：本席生成了仓库外独立扩展 scratch（`work\w5-review9-visual-r141`，原产品源码 SHA 对齐 HEAD），C# 探针编译 0 error；但收尾按 lead“立即落盘、不再扩跑”时其 scratch-only `.tscn` 自身写法有误，Godot 报 `Unexpected end of file`（非产品错误），最终没有取得该扩展探针的运行日志。因此不把 Diving/Cutscene 长循环、ONCE clamp 扩展、pre-chill landing 的模型推演写成独立真窗 PASS。下文裁决只使用本席 fresh 实跑的作者双窗日志、独立 Python oracle、已读源码与实看 fresh 截图；额外路径列 §4 残余。

## 1. 本轮 fresh 实跑基线

| 检查 | 实测 | 证据 |
| --- | --- | --- |
| `R49W5M1Probe` 800×600（lead runner，含 build） | exit0；**92 pass / 0 fail**；VALUES pass81 fail0；window visible=800×600；battle digest `9C054AD5209480E2` len=1068 | `runs\w5rev9vis_800\run.log:309`（R66）、`:503`（VALUES）、`:504`（DIGEST）、`:687`（SUMMARY）；26 png |
| 同探针 1280×720 `-Wide -NoBuild` | exit0；**92 pass / 0 fail**；VALUES 81/0、同字段；visible=1066×600 window=(1280,720)；同 digest | `runs\w5rev9vis_1280\run.log:309,503,504,687`；26 png |
| 静态门禁（主仓 fresh） | `CoordinateGate.ps1` PASS **202 files**；`LevelIdGate.ps1` PASS **183 files** | 本会话两次命令输出 |
| 独立 Python float32 oracle | `loop_wrap_oracle.py` 运行成功，输出 `loop_wrap_oracle.json`；warm/T0+124=.00000178813934/0x35f00000；T0+248 chilled-after-warm=.99999756/0x3f7fffd7 | `work\w5-review9-visual-r141\loop_wrap_oracle.py,.json` |

两窗 R49 均 exit0（runner 的 build 成功），digest 与非 UI VALUES 同字段同值；`R49 VALUES ... potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`。未重跑 Core/validate/golden/selftest（他席范围）。

## 2. R66 loop wrap 复验（关闭 REVIEW8-VIS-01 / REVIEW8-MECH-01）

### 2.1 原版/项目对应（只读源码）

- 源 `PvzpLib\Reanimator.h:55,195`：`SECONDS_PER_UPDATE` 是 `0.01f` 的 double 值，`mAnimTime` 为 float。`PvzpLib\Reanimator.cpp:427-446`：每 update 先 `mAnimTime += SECONDS_PER_UPDATE*mAnimRate/mFrameCount`，**再** 对 `REANIM_LOOP`/`LOOP_FULL_LAST_FRAME` 做 `while (mAnimTime >= 1.0f) { mLoopCount++; mAnimTime -= 1.0f; }`；`:459-463` ONCE_AND_HOLD 到阈值 clamp `mAnimTime=1.0f`。`:908-929` `GetFrameTime` 用 frameCount−1 的 position，floor 选 before。
- 源 `Lawn\Zombie.cpp:328` 初始化 anim_drop LOOP@24/9；`:1159,1254,1330` cargo/rise anim_raise ONCE_AND_HOLD@36/13；`:1236` anim_grab ONCE_AND_HOLD@24/15；`:1336-1337` 落地 anim_idle LOOP@24/20 blend5、mAnimTime=.5。5-1 Bungee 没有 REANIM_LOOP_FULL_LAST_FRAME 路径。
- 项目 `src\Actors\BungeeComponent.cs:55-70`：`AdvanceAnim` 保留 float32 舍入；`AdvanceLoopAnim` 在加后 float 逐次减1（`while (p>=1f) p-=1f`）；`AdvanceOnceAnim` 到1即 clamp 1f。`:227-308` 中 Diving no-cargo、AtBottom idle、Cutscene drop 使用 loop；cargo Diving/raise、Grabbing、Rising/HitOuchy 使用 once。Grabbing 退出仍读上一 tick 的 progress `>=1f`（`:286-293`），没有把 ONCE 剧集误 wrap。
- 项目 `src\Presentation\Actors\PlantZombieActors.cs:2764-2798` 已删除 `progress - MathF.Floor(progress)`，LOOP 直接用已约简到 [0,1) 的 progress，ONCE clamp到1；`ActorInstance.cs:117-130` progress 为 float，setter 清零保持。没有用屏幕像素，坐标/宽屏逻辑不受 R66 影响。

### 2.2 fresh 双窗实际读数（800 与 1280 逐值同）

- 真实 5-1、真实 `Bridge.Spawn(Z_21)`、真实 `rt.Step()`，T0 自然落 AtBottom `progress=.512`、blend=4、clip anim_idle。warm 继续 299 tick，逐 tick 与独立 float32 oracle 比 `BungeeAnimProgress` 与 `CurrentGlobalFrame`；`T0+124`：`p=1.7881393E-06`、norm=1.7881393E-06、cursor=3.3974648E-05、actualFrame=0=expectedFrame、clip=anim_idle；最终 p=.100003526、timer=1、phase6。对应 Python oracle 列表 index124 同为 .00000178813934 / 0x35f00000，frame floor≈0。
- 另一只真实 Z21 自然落 T0 后真实 `ApplyChill(1000,.4)`，299 tick cold：`T0+248` 得 `p=.99999756`、presentation norm=.99999475、cursor=18.9999、actualFrame=18=expectedFrame、clip anim_idle；最终 p=.30599758、ChilledTicks=701、phase6。Python oracle index248 同为 .99999756 / 0x3f7fffd7，19*.99999≈18.9999 → before18。
- 日志原文 `runs\w5rev9vis_800\run.log:309`、`...\w5rev9vis_1280\run.log:309`（同一 R49 PASS，两窗逐值同）；全表 299×2 每 tick progress 相等、frame 匹配（这是作者 R49 probe 的本轮新 Check；本席 fresh 运行并由源码/oracle 交叉核值）。旧 92 pass 里亦保留 R64 mixed warm→chilled k49..63：76,76,75,71,66,64,63 全同（`run.log:305`）。

### 2.3 真窗图与 loop 边界的视觉辅助

- 本席实看 fresh `w5rev9vis_800_02_battle_25_pots.png` / `1280..._02...`：800×600 为5列25盆、1280×720 可见世界1066×600，左右扩展、无黑边/拉伸；5-1 卡槽、HUD、坡面位置正常。
- 实看 `800..._03b_bungee_holding_plant.png`：被举 Cabbage 与 ARMS 覆盖、影子随高度；实看 `1280..._04b_bungee_descending.png`：绳、纸靶在 carrier 上、cargo/ARMS、落点影子可见。它们与 fresh 日志 `:283-296` 数值一致，未见 R66 导致的视觉回归。
- 本席未重算 R66 的新像素 A/B；不把上面的静帧观感冒充逐像素 PASS。历史 R60/R62 的像素 A/B 结论由 fresh R49 的相同断言与本次截图复核作旁证。

## 3. 之前视觉层 / 坐标 / 宽屏回归（fresh 仍 PASS）

以下均来自本轮 fresh `runs\w5rev9vis_800\run.log`，1280 同字段同值：

- **row0 绝对层链/像素**：`:181` chooser row0 Bungee 影 local -8/eff -3、stageEff -20、bodyEff12、item@(943,142) s1.5、A/B **1557 px**；`:184` body A/B **3410 px**。`:283` AtBottom row2 `initZ193 > BungeeShadow192 > normalShadow191 > grave190` 且 `<plant200`、itemScale1.5；`:290` 空目标 Grabbing `flag=False z193` 未升级，targetAbs254。R60 降 Stage/Caustic(-20/-19) 仍由同一段 PASS。
- **被举植物/ARMS/阴影** `:286-288`：真实 AtBottom→Grabbing→Rising，held state2/NotOnGround=True、alt144、Sprite与动态影子 delta 均 -144、z=carrier+1=251 < ARMS252<target254；Rising到600后 plant removed/released 无残留。
- **R60 blend/freeze** `:293`：idle T0 counter4 norm.512；冻6 tick counters [3,2,1,0,0,0] 而 stop elapsed/cursor/timer；thaw .524；空目标 grab entry counter19/.016→18/.032→17/.048，重复同 tick Sync 不多扣；仍为源 end-of-tick 语义。
- **R62 chilled/门控** `:295-296`：AtBottom chilled norms .518→.560 每tick+.006、Body.Speed1.0、blend递减、timer300→292；Grabbing entry .008→.016/.024/.032/.040、125 tick 转Rising、raise Speed1.5、CanBeFrozen=False / CanBeChilled=True / IceTrap0；CanBeFrozen仅AtBottom。R64 `k=49..63` 仍 76/76/75/71/66/64/63 (`:305`)。
- **层序/粒子/抓取** `:313,325,334` 等仍过：Grabbing ice停21t、thaw转Rising；Grabbing冻结/解冻、burn清理无悬空；真实 Cabbage 命中 Grabbing root250/ARMS252/hit layer253、普通245不分流；init hit/thaw与纸靶254关系由 fresh 92/0 全套断言保持。`03a/03e/03f/03g/07b/07c` 等 png 已生成，同 width两份。
- **预览/坐标/宽屏** `:105-106,254`：roof 街景 row4 唯一 (2,4)@940,406、无普通(0,0)、Bungee固定(950,50)、8普通+Bungee共9；preview RNG hash F5348FD0556E3620、nextSky591、Battle SkySunCountdown590；02 25盆 y/x按 roof 坡面；双窗 digest 同名同值，无新越界/错位。
- `CoordinateGate` 202、`LevelIdGate` 183 均 PASS；R66只改 Bungee 时钟/展示读取、probe、test/docs，没有屏幕像素/关卡ID分支。

## 4. 范围、诚实残余与复现索引

- 本轮只负责 W5-M1 5-1 视觉/坐标/宽屏；未验 5-2..5-10、5-5/5-7、全自然通关、音频听感、HD/中文/全屏；未重跑 Core/validate/selftest/golden。R49 的 92/0 是作者探针 fresh 实跑，不冒充其他席结论。
- **未完成（不算 PASS）**：仓库外独立扩展探针 `work\w5-review9-visual-r141\scratchproj\src\Dev\W5Review9VisualProbe.cs`（编译0 error）计划补 Diving warm/chilled `anim_drop` 多圈、preview Cutscene 400t、cargo `anim_raise` ONCE clamp 和 pre-chilled T0；其场景文件由本席生成时有误，Godot 仅报 `W5Review9VisualProbe.tscn:1 ... Unexpected end of file`，未执行探针。日志 `runs\w5rev9vis_p800\run.log` 只有该 harness错误（21行），**不是产品 FAIL，不作任何产品通过证据**。按 lead 的立即落盘指令未修跑；若 lead 要继续，只需重写该 scratch-only tscn 后跑 p800/p1280。独立 oracle 已给出预期：pre-chill T0=.506/0x3f018937，T0+249=.99999744/0x3f7fffd5 frame18，T0+250 wrap；Diving warm wraps at tick38/76/113/151/188/226；chilled at76/151；cargo once t36=0x3f7f365e→t37..55=0x3f800000 held；preview 400t wraps 10次。但这些是模型/源码预期，未在本轮 runtime 实测。
- 新 FAIL：无。已确认 R66 主路径（AtBottom warm 与 landed warm→chilled）与原版 float32 wrap 等价；之前视觉主链 fresh 全绿。额外路径残余如上，不能据此宣称全部 LOOP/ONCE 边界独立 PASS。
- 复现命令：
  - `pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev9vis_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600`
  - 同命令 `-Tag w5rev9vis_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600 -NoBuild`
  - `python D:\all\项目\DSH工作区\work\w5-review9-visual-r141\loop_wrap_oracle.py`
- 证据索引：`runs\w5rev9vis_800\run.log`、`runs\w5rev9vis_1280\run.log`（92/0；R66 `:309`、VALUES `:503`、DIGEST `:504`、SUMMARY `:687`）；两目录各26张 png；`work\w5-review9-visual-r141\loop_wrap_oracle.py/.json`；`runs\w5rev9vis_p800\run.log` 为上述无效 scratch harness日志。

**最终判定：第九轮视觉/坐标/宽屏 PASS，0个新FAIL。** R66 已关闭前轮指出的 REANIM_LOOP 浮点回绕主路径（双窗 fresh 92/0；warm/ chilled-after-warm 边界值、位型与独立 Python oracle 相符），旧视觉层未见新回归。独立扩展 scratch 未取得运行证据（harness `.tscn` 错误，非产品缺陷），仅作残余，不虚增 PASS。
