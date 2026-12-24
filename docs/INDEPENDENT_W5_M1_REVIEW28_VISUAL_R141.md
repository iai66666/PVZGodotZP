# W5-M1 第二十八轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-review28-visual`（第二十八轮视觉只读席；未参与 R49–R90 制作，也未参与前二十七轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review28`。
> 项目：`D:\all\项目\PVZGodotZP`。审定基线 HEAD=`e5b615c48bdda0c59322ad7785edaecac57ba9d7`（`e5b615c`，R90）。开工与成稿前 `git status --short` 为空；本席未改 production/test、未 commit，只在仓库内新增本文件。独立探针/日志/截图在仓库外 `D:\all\项目\DSH工作区\work\w5-review28-visual-r141` 与 `work\runs\w5rev28vis_*`。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。
> 已读：`FIDELITY_GATES.md` 全文；`USER_BUG_LEDGER_W1_W3.md` §1、§6 V0–V9 及 A/B/F/J 底账；`WORLD5_SCOPE.md` §0–§3.3；`WIDESCREEN.md`；`W5_M1_R49..R90.md` 各轮标题/修法/残余/注意事项（R88–R90 全文）；前 27 轮三审 `INDEPENDENT_W5_M1_REVIEW{,2..27}_{VISUAL,MECH,DATA}_R141.md` 的标题、首段判定与 FAIL 编号，精读 REVIEW25–27 VISUAL。
> 执行边界：只做了官方 R49 双窗 fresh、仓外独立探针双窗、真实窗口/状态/源码核对；未跑 Core/golden/selftest/validate-data/capability/CoordinateGate/LevelIdGate/旧专项探针/HD/全屏/中文/1920，均不计 PASS。

## 0. 结论（先给 lead）

**PASS（第二十八轮视觉 / 坐标 / 宽屏席，本轮已执行范围）— 0 个新 FAIL。**

R90 对 `REVIEW27-VIS-01` 的修复在两个真窗、两套独立探针中均成立：命中/过期当 tick 刚 detach 的 trail 不再被尾部 `AdvanceProjectileTrails` 多 Step 一次；`Updates` 保持前值、粒子的 `CrossFadeAge` 仍为 0、同 tick 只 arm 一次 FadeOut；随后命中/过期 tick+1..+50 每 tick 恰 Step 一次，`CrossFadeAge=1..50`，有活粒子的 normal hit 在 hit+50 仍 active，hit+51 删除。官方 R49 双窗 143 pass / 0 fail；独立既有复验探针双窗 23/0；本席新增边界探针双窗 19/0。

本轮新方法/新覆盖面：R90 作者只实测 SnowPea 命中，Puff 仅有 Core 对 shared state 的测试（R90 §6 明列未跑 Puff 夜间真窗）。本席首次用真 2-7 夜间真实选卡/预置蘑菇/真实 `PUFF` 与 `SCAREDY_PUFF` 发射体独立验证：真实 PUFF 命中、真实 PUFF age-75 未命中过期、真实 SCAREDY_PUFF 命中均为 hit tick 不 Step / cfa=0 / 仅一次 arm，并在下一 tick 起 1..50、+51 删除；又跑到“同 tick 生成并命中”的零距离边界（首帧即 hit，无活粒子），确认 R90 的 blanket skip 没吞掉构造期源式初始 Update，空发射器 50-tick CrossFade countDown 的 +50 删除也与源语义一致（见 §2）。两窗所有探针数值逐项相同。

| 本轮 fresh 检查（HEAD e5b615c） | 结果 | 证据（除注明外相对 `D:\all\项目\DSH工作区\`） |
| --- | --- | --- |
| 官方 `R49W5M1Probe` 800×600 | exit0；**143 pass / 0 fail**；VALUES 91/0；digest `9C054AD5209480E2` len1068 | `runs\w5rev28vis_r49_800\run.log:14,15,535,536,2240,2243,2411` |
| 官方 `R49W5M1Probe` 1280×720 Wide | exit0；**143 pass / 0 fail**；同 VALUES/同 digest | `runs\w5rev28vis_r49_1280\run.log:14,15,535,536,2240,2243,2411` |
| 仓外 `W5Review28VisualProbe` 800×600 | exit0；**23 pass / 0 fail**（R89 四修复 + R90 hit-tick 独立复验） | `work\runs\w5rev28vis_p800a\run.log`；SUMMARY :479 |
| 同探针 1280×720 Wide | exit0；**23 pass / 0 fail**，逐值同 800 | `work\runs\w5rev28vis_p1280a\run.log`；SUMMARY :479 |
| 仓外新增 `W5Review28DeepProbe` 800×600 | exit0；**19 pass / 0 fail** | `work\runs\w5rev28vis_d800e\run.log`；SUMMARY :452 |
| 同新增探针 1280×720 Wide | exit0；**19 pass / 0 fail**，逐值同 800 | `work\runs\w5rev28vis_d1280e\run.log`；SUMMARY :452 |
| **新 FAIL** | **0** | 无新增缺陷可报；探针自纠见 §4，不把 oracle 修正前的红日志计作产品 FAIL |

## 1. R90 代码落点与官方 R49 双窗

- `git show --stat e5b615c`：5 文件 145+/0−；production 只有 `src\Level\LevelRuntime.Particles.cs` 3 处：`DetachProjectileTrail` 在 `Detached=true` 同处写 `DetachedAtBattleTick=BattleTick`（:101-110）；`owner is null` 的 late-detach 分支同样写 marker（:204-210）；`AdvanceProjectileTrails` 在 detached 分支 `State.Step()` 前若 `DetachedAtBattleTick==BattleTick` 则 `continue`（:229-241）。`ProjectileTrailState` 新增字段 :549-550。其余为 R49/Core 断言与文档。
- 原版顺序（本席重新对照）：PvZ `PvzpLib\EffectSystem.cpp:101-114` 只 Update `!mIsAttachment` 的 system；`Lawn\Projectile.cpp:942-975` 先 `UpdateMotion`（命中可 `Die`）后 `AttachmentUpdateAndMove`；`:1154-1166` `Die`→`AttachmentCrossFade` 后 `AttachmentDetach`（`PvzpLib\Attachment.cpp:899-911` 清 ID；`:727-738` NULL 即返回）。因此命中当 tick 不再 Step；FadeOut 从下一 tick 才开始。R90 的 marker 只跳过同 tick，不挪 attached 的 `Step→Translate`，结构上吻合。
- 官方 fresh（`r49_800` 由 runner 内置 `dotnet build PVZGodotZP.sln`，`build.log` 0 warning/0 error；1280 用 `-NoBuild` 同一构建）：
  - 两窗 `R49 SUMMARY … pass=143 fail=0`；`R49 VALUES … pass=91 fail=0 … savedLevel=42 hasFlowerPot=True`；battle `DIGEST … 9C054AD5209480E2` len1068。
  - 两窗 R88/R90 值完全同：shot step=121，spawn=(101.6,265.7)，trailCenterAtShot=(112.93,278.7)，`trailMaxUpdates=186`，hitTick=136；**preHitUpdates=136 → updatesAtHit=136（Δ0）**，**crossFadeAgeAtHit=0**，crossFades=1；goneTick=187，**removedAfterHit=51**，updatesAtGone=187，Finished=true。与 REVIEW27 的修前 58→59 / age1 / hit+50 对照，R90 声明的变化全部成立。
- 官方 143 项覆盖全 R49 旧断言（含 R52 屋顶预览/Bungee、R60 层/混合、R75 ghost、R81 收集、R87 花盆出膛、R88 puff/trail、R89 flags/Kill/z 等）；本轮两窗 0 fail，未发现这些旧验证的回归。由于 build 成功且数值与两窗 digest 相同，未把双窗差异当 RNG/坐标差异。

### 1.1 仓外既有探针的独立复验（23/0 × 2）

`W5Review28VisualProbe` 是上一席仓外探针的独立重编复跑（只改名/前缀，未改断言），镜像后逐文件比较：`git ls-files -- src` 共 1309 tracked src，mismatch=0/missing=0；项目根配置与主仓 hash 相等。这次不引用上一席结果代跑。

- p800a/p1280a 真实窗口：800 `window=800x600 visible=800x600 offset=(0,0)`；1280 Wide `window=1280x720 visible=1066x600 offset=(133,0)`。均为真实窗口非 headless。
- R89 四项在 R90 后未回归：snowpea_trail pure ages=[16,11,6,1]；flags41 Translate 后旧粒子 moved=0；真实 SnowPea trail `age20=[16,11,6,1]`、`sawAge1=True`、`movedWithEmitter=0/notFollowed=91`；Torchwood 转化同 numeric id 变 PEA、trail `Finished=true, live=0, updates frozen, noReappear, crossFadesAtConv=0`；2-7 真实 Puff/Scaredy muzzle Center 分别 (254,235)/(96,414)，`ZIndex=161/361=RowBandZ.At(row,61)` 且 `ZAsRelative=true`；R90 修前独立的 SnowPea hit case 在 R90 后 C1/C2/C3 全 PASS。
- 本席自己的 SnowPea hit 结果（p800a/p1280a 同号）：`hitcase-shot step=121`；`hitcase-hit step=57 preHitUpdates=58 updatesAtHit=58 preHitFades=0 fadesAtHit=1 preHitLive=4 maxCrossAtHit=0`；`removedAfterTicks=51`。

## 2. 新增仓外 DeepProbe：R90 未覆盖的真实 Puff/Scaredy 路径与边界（19/0 × 2）

`work\w5-review28-visual-r141\scratchproj\src\Dev\W5Review28DeepProbe.cs` 与 `.tscn` 是本席在仓库外 scratch 新写的探针，主仓 production/test 未改。所有场景由真实 `LevelScene.tscn` 进入：fresh profile（无 FLOWER_POT）、真实 Intro→Chooser→Battle、真实 `TryPlant`、真实 `Bridge.Spawn` 的 Z_01、真实 `rt.Step()` + `Actor.SyncVisualFrame()`；没有手改粒子/弹体状态。2-7 夜间用于让 Puff/Scaredy 自然醒着开火（5-1 白昼蘑菇睡）；其 `puff_shroom_trail` 是共享 runtime/数据，本席没有把它说成 5-1 新内容。

两窗 `window-state`：800 `(0,0)` visible800×600；1280 Wide visible1066×600 offset133,0；每窗 19 PASS/0 FAIL。两窗逐项数值相同：

| Case | 实测（800 与1280-Wide 逐值相同） | 判定 |
| --- | --- | --- |
| P1 pure `snowpea_trail` / `puff_shroom_trail` | 构造后 14 Step：live=2、Updates=14、TotalSpawned=2；arm 后 Updates仍14、cfa=0、cft=50、未 Finished；k=1..50 每步 Updates=14+k、max cfa=k、未 Finished、live≥2；k=50 live=2、Updates64；k=51 Updates65、Finished=true、live0 | PASS；这是 R90 shared state 语义独立确认（非 runtime 同tick skip 的替代） |
| E 真实 `PUFF` 命中 | 选卡 PUFF_SHROOM(2,1) actor=(196,182)，Z_01 在 x=346 row1；shot step=103：proj=(239.330002,222)、trailCenter=(252.330002,235)，delta=(13,13)、Updates=1；hit step=30：preHitUpdates31→updatesAtHit31、cfaAtHit0、fadesDelta+1、hitsDelta+1、liveBefore4、active=true；之后 k=1..50 Updates=31+k/cfa=k、hit+50仍active，**hit+51删除**，updatesAtGone82、Finished=true、live0 | PASS |
| F 真实 `SCAREDY_PUFF` 命中 | 选卡 SCAREDY_SHROOM(0,1) actor=(40,180)，Z_01 x=300 row1；shot step=99：proj=(72.3300018,201)、trailCenter=(85.3300018,214)，delta=(13,13)、Updates1；hit step=67：preHitUpdates68→68、cfa0、fades+1、hits+1、liveBefore4；1..50 cfa/Updates逐tick，hit+50 active、**hit+51删除**、updatesAtGone119、Finished/live0 | PASS |
| X 真实 `PUFF` 非命中过期（age75） | PUFF shot step103后同 tick 用 `IActorCombatBridge.ApplyDamageToActor(target,999999,Explosion)` 移除目标（targetAlive=false），再无 hit；弹体在 shot 后第74次 `rt.Step()`（循环下标 expiryStep=73，shot tick AgeTicks1 +74=75）过期。该 tick：preHitUpdates74→updatesAtExpiry74、cfa0、fadesDelta+1、hitsDelta0、liveBefore4、active=true；随后 cfa/Updates逐tick1..50，hit+50 active、**expiry+51删除**、updatesAtGone125、Finished/live0 | PASS；验证 `ExpiredAfterMotion` 的 Detach 调用点（LevelRuntime.Update.cs:531-535），此前 R49/Core 只覆盖真实命中 |
| B 真实 PUFF “同 tick 生成并命中”零距离边界 | 选卡 PUFF_SHROOM(2,1) actor=(196,182)，Z_01 放在 actor.X+42=238（先 `rt.Step` 初始化后 Spawn）。step103：`trailSpawnDelta=1 hitDelta=1 fadeDelta=1 hitId=1 projCount=0 trailUpdates=0 emitterAge0=0 liveParticles=0 active=true`；同 tick FadeOut 已 arm，但无显式 Step。下一 tick 起每 tick Updates+1；到 +49 active，**+50 删除**（updatesAtGone50、Finished、live0），crossFades总计1 | PASS；空粒子 FadeOut 的 +50 是源正确值，详见 §2.1 |

补记：`ProjectileHitCount` 在 E/F 的真实命中都 +1；X 仅移除目标不增加命中计数，保证 X 是 expiry 不是 hit。两窗 F/E/X 的 actor/弹体/trail数值与窗口根 offset 均相同，无 screen-pixel 参与游戏状态。截图实际保存：800 每张约 684KB；1280 Wide 每张约1.21MB（`work\runs\w5rev28vis_d{800e,1280e}\w5rev28vis_d…*.png`）。本席实际打开了 1280 Wide `E_hit_tick.png`（1280×720 原生夜战真窗，未见裁切/黑屏），截图仅作真窗佐证，判定以逐 tick runtime 断言 + 源码为据。

### 2.1 零距离同 tick 边界的 oracle（R90 skip 未吞构造期初始 Update）

- 项目 `ParticleEffectState` 构造 → `CreateEmitter` 末尾 `UpdateEmitter(e)`（`src\Actors\ParticleEffects.cs:474-493`，尤其 :492），对应 PvZ `PvzpLib\PvzpParticle.cpp:279-314` 的 `PvzpEmitterInitialize` 末尾 `Update()`（:313）。`ParticleEffectState.Updates` 是“构造后显式 `Step()` 的计数”（:409-410、:497-514），不把构造期的这次 UpdateEmitter 计进 `Updates`。点对点 case 的 `Updates=0` + `EmitterAge(0)=0` + `live=0` 表示构造初始 Update 已执行、当 tick 未再被尾部 Step，正好吻合源（不是少一次，也不是多一次）。
- 当 tick 命中后，源 `CrossFade` 的 `CrossFadeEmitter`（`PvzpParticle.cpp:1175-1198`）给源 emitter 设 50 tick countDown；其 FadeOut target 的 spawnRate 为 0，且新 emitter 首帧无活粒子。随后每次 `PvzpParticleEmitter::Update` 减 countDown（:806-811）；到第50次后续 Update countDown→0 且粒子表空即 dead（:832-840），system 完成（:726-740）。项目 `TriggerCrossFade` 对无粒子 emitter 立即 `Dead=true` 并以 `_crossFadeHoldTicks=50` 保活（:954-995），`Step` 每 tick 递减 hold（:497-514），第50次后 `Finished`。因此空发射器是 **spawn tick+50**；有活粒子的 normal hit（E/F/X/official SnowPea）则 `CrossFadeAge` 到 50 后再下一步淘汰，**hit+51**。本席最终把 B2 的期望从 51 校正为 50（见 §4），这不是产品缺陷，恰是源派生的两种不同生命周期。

## 3. 新 FAIL 搜索结论与覆盖边界

**未找到新的可定位、可复现产品 FAIL。** 本轮实际尝试并排除的角度：
1. R90 的 `owner is null`/普通 hit/expiry 三个 detach 入口：普通 hit 由 official SnowPea 与独立 Puff/Scaredy 覆盖，expiry 由独立 Puff age75 覆盖，`owner is null` 分支只有源码检查（未构造自然可触发它且区别于另两支的场景）。
2. R90 作者诚实残余的 Puff 夜间真窗：以真实 2-7 选卡 PUFF/SCAREDY、真实植物和弹药覆盖；不再只是 Core pure state。
3. `CrossFadeAge` 逐 tick 不是“最终删了就算”：E/F/X 对 k=1..50 每 tick 均检 `Updates=pre+k` 与 `max cfa=k`，并检每步未 Finished/仍有粒子，k=50 active，k=51 gone；命中 tick 还检 active true、fades只+1、liveBefore>0。
4. 同 tick spawn+hit（此前 R49/Core/Review27 都没测的零距离边界）：真实点对点 Puff 首帧命中，验证 R90 的 `DetachedAtBattleTick==BattleTick` skip不会突破构造初始 Update 或空 emitter 的50 tick countDown。
5. 双窗 800×600 / 1280×720 Wide：官方、既有探针、deep 三组均逐值同；wide 下 scene root offset133 只影响呈现，不影响 trail/hit 坐标。

以下 NOT VERIFIED，不得算入 PASS：未跑 Core/golden/validate-data/selftest/capability/CoordinateGate/LevelIdGate/旧专项 R74/R80/R92/R105/R120/R139 等；未跑 HD=true、全屏、中文、1024×768、1920×1080；未跑 5-2..5-10/Boss/其它大关完整视觉重扫；未做像素 alpha/录屏差分、未评估音频（runner `--mute`）。本轮“全视觉”= 官方 R49 双窗全量 143 项 fresh + 独立既有探针双窗23项 + 新 deep 双窗19项，不等于全游戏/全模式全视觉。`owner is null` 分支无独立 runtime 复现。

## 4. 探针自纠（不算产品 FAIL；保留日志透明）

- `w5rev28vis_d800a`（exit1，15/1）：唯一红 X2 断言把 Puff 过期写成 `expiryStep==74`；实际日志 `expiryStep=73` 是循环下标，shot tick 时 AgeTicks=1，之后74次 Step 到75。属本席 off-by-one oracle，改 `==73` 后 `d800b` 为 16/0（当时尚未加 pointblank）。
- `w5rev28vis_d800c`（17/2）：把目标放 actor.X+55 时未在同 tick 命中（projCount=1），所以 B1/B2 不适用该目标；非产品 FAIL。改 actor.X+42 后 `d800d` 真正 `hitDelta=1/projCount=0` 同 tick命中。
- `w5rev28vis_d800d`（17/2）：同 tick命中已触发，但初版 oracle 错写 `Updates==1/cfa==0/+51`。读 `CreateEmitter`/`Updates` 与源初始化/countDown 后更正为 `Updates==0`（构造初始 Update 已做）、空粒子无 cfa、+50；同时把 B2 名/说明改为空粒子 countDown。最终 `d800e` 19/0，`d1280e` 19/0。
- 以上红日志保留原样；最终报告只采用 `r49_800/1280`、`p800a/p1280a`、`d800e/d1280e`。

## 5. 复现命令与证据索引

```powershell
# 官方 R49，双窗 fresh（800 由 runner 内置 solution build；1280 同构建 -NoBuild）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev28vis_r49_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 1800
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev28vis_r49_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 1800 -NoBuild
# 仓外既有探针独立重编双窗（p800a 负责 build，p1280a -NoBuild）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-review28-visual-r141\run-scratch.ps1 -Tag w5rev28vis_p800a -Locale en -Resolution 800x600 -Scene res://src/Dev/W5Review28VisualProbe.tscn -TimeoutSec 600
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-review28-visual-r141\run-scratch.ps1 -Tag w5rev28vis_p1280a -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/W5Review28VisualProbe.tscn -TimeoutSec 600 -NoBuild
# 本轮新增 deep 探针双窗（d800e 负责 build，d1280e -NoBuild）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-review28-visual-r141\run-scratch.ps1 -Tag w5rev28vis_d800e -Locale en -Resolution 800x600 -Scene res://src/Dev/W5Review28DeepProbe.tscn -TimeoutSec 600
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-review28-visual-r141\run-scratch.ps1 -Tag w5rev28vis_d1280e -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/W5Review28DeepProbe.tscn -TimeoutSec 600 -NoBuild
```

| 证据 | 路径 / 行 / SHA256（相对 `D:\all\项目\DSH工作区\`） |
| --- | --- |
| 官方 R49 800/1280 log | `runs\w5rev28vis_r49_800\run.log`（SHA256 `246617BF677EDA1A8A1C3900D2A61645186FF5C3E567303796D7C8D7D262C7FD`）；`runs\w5rev28vis_r49_1280\run.log`（`4793B783264926A5501B0931635BD1A1BD560F5E9C589CA4407F8884959C6ABD`）；VALUES :535、DIGEST :536、R88 :2240、R90 :2243、SUMMARY :2411、window :14-15 |
| 官方 build log | `runs\w5rev28vis_r49_800\build.log`：成功生成 0 warning/0 error，05.01s |
| 仓外既有探针 800/1280 log | `work\runs\w5rev28vis_p800a\run.log`（`E27D1504963457BB5251A6A9E1106AAF55ECFAD7FA8D11A9A593B9BB8FB8451F`）；`work\runs\w5rev28vis_p1280a\run.log`（`719E0BE1DC254CACB853D95F4C6A42F5F2A0EB137DAD6BF91E82BE717D8B601B`）；window :14-16、B2 :180、C :352-357、D :461-466、SUMMARY :479 |
| 新增 deep 探针 800 log | `work\runs\w5rev28vis_d800e\run.log`（`6A1EC71A87C96113A99DE68C5588ADCB232B137F9C33A623A67E5A8D82660DA8`）；S/P1 :14-18、E :108-127、pointblank :216-232、F :321-342、X :427-451、SUMMARY :452 |
| 新增 deep 探针 1280 Wide log | `work\runs\w5rev28vis_d1280e\run.log`（`77E7F41E1A02BED0A49A9525E4619C2CF3298A219F0E72A062F6395099BAE0E9`）；同号（窗口 :14 visible1066x600 offset133,0；SUMMARY :452） |
| 仓外探针源 | `work\w5-review28-visual-r141\scratchproj\src\Dev\W5Review28VisualProbe.cs`（SHA256 `5F23959FF75380025A87CC57548C404141E98D6FE62E0820FDD6690DBA8BD822`）；新增 `W5Review28DeepProbe.cs`（`293540F67E1F696BC2041E040806CA64CAE867D208F50225CD636C280412BC7B`）；runner `run-scratch.ps1`（`CE14D77E508F06C2BCB7061CAA9783CC56335CD05E24BBA7735B82B3AA843BA0`） |
| 真窗截图 | `work\runs\w5rev28vis_d800e\w5rev28vis_d800e_{E_shot,E_hit_tick,E_fade50,F_shot,F_hit_tick,F_fade50,puff_pointblank_same_tick,puff_age75_expiry_tick}.png`（800×600；684345 B hit tick，SHA前16 `6A589710FB74E393`）；对应 `d1280e` 1280×720（1208463 B hit tick，SHA前16 `FD098B08E5DB13FE`）；`E_hit_tick` 已实际打开查看 |
| 原版/项目源断点 | PvZ `PvzpLib\EffectSystem.cpp:101-114`；`Lawn\Projectile.cpp:942-975,1154-1166`；`PvzpLib\Attachment.cpp:727-738,899-911`；`PvzpLib\PvzpParticle.cpp:279-314,726-740,788-840,1175-1198`。项目 `src\Level\LevelRuntime.Particles.cs:97-111,185-241,544-550`；`src\Level\LevelRuntime.Update.cs:527-535,578-627`；`src\Actors\ParticleEffects.cs:409-410,474-514,954-995` |
| 数据/形状 | `src\Data\GameData\actors.json:77-93` PUFF trail `puff_shroom_trail` offsets13/13；`SCAREDY_PUFF` :7-24 同 trail；`P_09` :1087-1121、`P_14` :1693-1727；`particles.json` 两 trail flags41、FadeOut50（R88/R89 逐值核对延续） |

**最终判定（第二十八轮视觉 / 坐标 / 宽屏席）：PASS（本轮已执行范围）— 0 个新 FAIL。** R90 `REVIEW27-VIS-01` 在官方 R49 双窗 143/0、仓外既有探针 23/0 与新增 Puff/Scaredy/过期/点对点探针 19/0 中全部双窗复验成立：命中 tick 无多 Step（SnowPea:136→136,cfa=0；Puff:31→31；Scaredy:68→68；Puff expiry:74→74），FadeOut 从下一 tick 起至 +50，normal 粒子 hit+51 删除（187/82/119/125），空发射器同tick命中则按源 countDown 在 +50 删除。未找到可定位的新 FAIL；未执行范围见 §3，不应被其他席或最终发布引用为本席 PASS。
