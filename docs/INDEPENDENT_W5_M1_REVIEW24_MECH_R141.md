# W5-M1 第二十四轮独立验证 — 机制 / 音频（R141）

> Timeline：tree=`tree-e9fc03cd373e4dd5`；task=`w5-review24`（fresh、独立、只读复验）。
> 基线：`D:\all\项目\PVZGodotZP`，HEAD=`4ee55a4fdc095b840bb99bd58e8b967f6ef37328`，开工 `git status --porcelain` 空。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。
> 授权边界：不改 production/test、不 commit；仓内只新增本报告。独立 scratch/runner 位于仓外 `work\w5-review24-mech-r141`、`work\r142-review24-mech-scratch.ps1`。

## 1. 结论

**PASS（第二十四轮机制 / 音频席，执行范围内）— 0 个新 FAIL。**

- fresh 构建 `PVZGodotZP.sln -c Debug` 成功，0 errors（226 warnings）；fresh 官方 `R49W5M1Probe` 800×600 真窗 **126 pass / 0 fail**，`R49 VALUES pass=91 fail=0`，关键值与上轮一致：`potCount=25, cabbageHitHealth=230, shield=1100, bungeeWaves=[5,9], sky=2, releasedDrops=1, awardSeed=FLOWER_POT, savedLevel=42, hasFlowerPot=True`。
- 静态复核了 W5-M1 的 Bungee 状态机/目标/清理、Cabbage-pult 发射与 lob 命中、FlowerPot 揭除闭包、相关 Foley 表；未发现能定位为新的可复现机制或音频 FAIL。
- 按第 10/19 轮留下的“源 `Projectile::mX/mY` 为上一 tick 末坐标、项目 `CollisionX/Y` 为当前 tick”候选，换了**真实移动目标**新角度做独立数值对照：5 行×15 个起始 X，共 75 次真实卡种 Cabbage 命中；75/75 在原版 stale 矩形口径下同样应命中，**未把静态差升级为 FAIL**。
- 依 lead 本轮收束要求，**没有**继续扩跑 1280×720、Core/golden/gates/selftest/其它旧探针，也没有可听音频/波形验证；这些不计入本轮 PASS，最终发布三席结论由 lead 汇总。

## 2. 已读与复核范围

- 全文读 `docs/FIDELITY_GATES.md`、`docs/USER_BUG_LEDGER_W1_W3.md`（含 §1 契约、C 音频、E 机制、F 粒子、J 用户偏差、§3）；`docs/WORLD5_SCOPE.md` 读范围/屋顶/音频/缺口相关段；`docs/W5_M1_PARTIAL.md`、`W5_M1_R49.md`、`R52.md`、`R86.md` 全文，及 `W5_M1_R49..R86` 各轮标题/修法/结论/残余逐轮摘读。
- 前 23 轮三审各 `REVIEW*_{MECH,VISUAL,DATA}_R141.md` 的标题、结论、FAIL、复核项逐份扫读；机制卷逐轮关键结论核过（尤其 REVIEW10 §4 stale 候选、REVIEW19 §3 门控、REVIEW23 PASS）。
- 对照 HEAD 源码：`src/Actors/BungeeComponent.cs` 全；`BattleProjectiles.cs` 的 Lobbed、`ShooterComponent.cs` 的 ReleaseLobbedShot/TargetNotWalking、`LevelRuntime.Update.cs:462-526` 的 lob tick/damage/cue/particle；`RoofSkyDropRules.cs`、`LevelRuntime.RoofSkyDrop.cs`、`FlowerPotRules.cs`、`FlowerPotComponent.cs`、`ActorSimulation.cs` 的伤害/燃烧/DieNoLoot/清理；`ActorSceneBridge.cs` 的 tick/移除；`FoleyCueTable.cs` 与 `AudioDirector.cs` 的 cue 入口。
- 对照原版：`Zombie.cpp` 的 Bungee Initialize/PickTarget/Steal/Lift/Landing/UpdateBungee/BungeeDropPlant/BungeeDie、CanBeFrozen、EffectedByDamage、ApplyBurn、GetZombieRect；`Projectile.cpp` 的 Initialize/CheckForCollision/UpdateLobMotion/UpdateMotion/DoImpact/GetProjectileRect/DrawShadow；`Plant.cpp` 的 Cabbage fire/范围/audio origin；`PvzpFoley.cpp` 对应行。

## 3. Fresh 实跑（官方 runner，800×600 真窗）

命令（工作区根下）：

```powershell
pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5rev24mech_r49_800 -Locale en -Resolution 800x600 `
  -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
```

证据：`D:\all\项目\DSH工作区\runs\w5rev24mech_r49_800\run.log`、同目录 `build.log`。

- `build.log`：成功生成，226 warnings / **0 errors**。
- `run.log`：`R49 SUMMARY tag=w5rev24mech_r49_800 pass=126 fail=0`；`R49 VALUES ... pass=91 fail=0 ...` 见上；`META exit=0 timedOut=False elapsedMs=22587 ... res=800x600 wide=False hd=False`。
- 日志里的 800×600 fresh 关键断言含：真实 5-1 chooser→battle、25 预置盆、Cabbage-pult 与 Squash 真实种植/覆盖、Cabbage 飞行本体/盾穿透、Bungee 自然波与 sky-drop、Grabbing/Rising/层序、冻结/可燃、FlowerPot 揭除重掷/冻结、屋顶 Squash dust +69、Cabbage 对 AtBottom Bungee 的 age116 门控（age117 实命中）等。126 条全部 PASS；无 FAIL 行。

## 4. 新角度：真实移动 Z_01 下复核 source stale `mX/mY` 碰撞矩形

### 4.1 为什麽它不是已关闭项

- 原版 `Projectile::UpdateMotion`（`PvZ\Lawn\Projectile.cpp:749-776`）先在 `UpdateLobMotion()` 内做门控/碰撞/落地，末尾才 `mX=int(mPosX); mY=int(mPosY+mPosZ)`；`GetProjectileRect`（`:1169-1197`）用上一 tick 末的 `mX/mY`。
- 项目 `LobbedProjectile.CollisionX/Y`（`src\Actors\BattleProjectiles.cs:683-684`）和 `OverlapsZombieLob`（`:718-731`）直接用当前 tick 的 `X` 与 `Y+Z` 截断；`LevelRuntime.Update.cs:476-524` 在 Advance 后即判碰撞。
- REVIEW10 §4 仅测了静止/单点 Bungee（source 与 project 同 age=116），明确“未证实、不列 FAIL”；REVIEW19 §4 的独立 source model 同点 stale/no-stale 同为 117，亦明确不是新 FAIL。后续 R83 只修了 pre-slope 门控，未改此旧矩形口径。

### 4.2 全新独立 scratch（仓外，非作者探针）

- 在独立副本 `work\w5-review24-mech-r141\scratchproj` 加 `src\Dev\W5Review24MechProbe.cs/.tscn`；从 HEAD 源码复制，只加该测试文件，不改仓内 production/test。
- 真实 5-1 路径：`LevelScene`→Intro→Chooser（真实选卡，含 SQUASH/CABBAGE_PULT/…）→Battle；真实 `TryPlant` 在预置盆上种 P_33（5 行各一株），`BoardGeometry.GetZombiePosYBasedOnRow(x,row,Roof)` 实际 `Bridge.Spawn` `Z_01`，`AiEnabled=true` 正常行走；不是改 X/Y 的合成弹。
- 每组仅一项隔离设计：scratch 每 tick 把 `_waveCountdown` 固定为一个乐观大值以排除自然波混入（不改计数逻辑/其它字段）；每例命中后 `KillActorWithLoot(handle)` 并 Step 清目标；自然天空阳光/钱仍照常无碍。前面的探索版曾受自然波/残留目标污染，**弃用不计入证据**，最终只用干净版 `w5rev24mech_lobtrace800f`。
- 扫描：5 行 × 15 个起点 `x0=220,260,…,780`（步长 40）；每例实测真实 Cabbage 发射→飞行→命中并读取每次 project Step 后的 `LobbedProjectile` 全字段与目标 snapshot。75/75 均命中；无 ground/expired 例。
- 逐命中原版判据：设命中前一活体采样为上一 tick 末状态，取 `oldX=(int)X_prev, oldY=(int)(Y_prev+Z_prev)`（`X/Y/Z` 为玩家可读的浮点状态；与源 `mX/mY` 同口径），目标用 `Z_01` 的 `mZombieRect`：`mX=int(snapshot.X)`、`mY=int(snapshot.Y)`、body left=36、width=42、top=0、height=115；判 `40×40` 与目标 body rect 有交叠。
- **结果：75/75 在 stale rect 下也重叠**（`stale=false` 计 0）。全部样本的最小竖向余量 **23 px**（`oldY+40-zT`），最小横向余量 **17 px**（`oldX+40-zL`），均大于一 tick 位移；即原版 stale 矩形在这一命中 tick 也会命中，不会比项目晚/早 1 tick。
- 示例（`w5rev24mech_lobtrace800f\run.log` 原始 `R24M TRACE`）：row0 x0=460 命中前 age118：`X=455.338043, Y=54.25, Z=-30.9524193` → stale rect `(455,23,40,40)`，命中 tick 目标 `x=438.524689,y=40`（截断 `mX=438,mY=40`，`zL=474,zT=40`）；x 右缘 `495>=474`、底部 `63>=40`，源同样命中。row2 x0=780 为最小横向余量样：命中前 age118 `X=771.99939, Y=224.25, Z=-30.9524803` → stale rect `(771,193,40,40)`；命中 tick 目标 `x=758.623718,y=210`（`zL=794,zT=210`），右缘 `811>=794`、底部 `233>=210`，余量 x=17/y=23。75 行均按同一判定成立，非抽样。
- scratch 最终结果：`R24M SUMMARY pass=76 fail=0`（75 例逐例 PASS + 初始真实种植 1 PASS；其余 OBS 不计）。日志：`work\w5-review24-mech-r141\runs\w5rev24mech_lobtrace800f\run.log`。

**裁定：候选 C 仍是静态口径差，但本次新移动目标覆盖未找到可观测的命中 tick/命中集合差异；不列新 FAIL。** 不把它写成“已验证所有速度/所有目标等价”，只说明在 M1 真实可达的 5-1 Z_01 × 75 轨迹未发现反例。

## 5. 机制 / 音频静态复核（未发现新 FAIL 的点）

- **Bungee**：`BungeeComponent` 的 OnSpawn 通用速度/Alt/R21 预览 CUTSCENE、目标权重 1/10000 与 sunflower 保护、AtBottom 300、Grabbing/OnceHold、Rising +8→600 DieNoLoot，与源 `Zombie.cpp:304-342,1090-1400` 对齐；冻结只 AtBottom（源 `CanBeFrozen 8085`）与 AtBottom/Grabbing 可受击/airdropped immune（源 8107-8115）已在真实官方断言覆盖。源 `PHASE_BUNGEE_HIT_OUCHY` 仅出现于 Update 分支与绘制过滤，**没有赋值/触发点**，当前 M1 不实现它不构成可达漏实现。
- **清理/死亡**：`ActorSimulation.DieWithLoot/DieNoLoot` 的 `BungeeComponent.CleanupOnDeath` idempotent；Grabbing 释放不杀、Rising 杀 plant、cargo DieNoLoot、burn 仅在 GRABBING drop plant 再走 300 burned，和源 `7384-7449, 8668-8724` 的调用顺序一致；未发现新的 dangling plant/重复掉落音频路径。
- **Cabbage / lob**：源 `Plant.cpp:4543,4564-4568,4658-4723` 的 FOLEY_THROW 在 spawn 前、origin pot -5、rangeX/Y/120、velZ base -7/acc .115；`Projectile.cpp:511-640` 的 rising/preSlope 门控、minZ=-30、groundZ=80；`DoImpact 825-939` 的 `playImpactSound→TakeDamage(40,BypassShield)→lastX-38,lastY+23 CabbageSplat`、source `GetDamageFlags` LOB→BypassShield；项目路径与 R83 pre-slope 修复后的调用点对上，未发现新偏差。
- **音频**：W5 新增 `bungee_scream` 的 type44 pitchRange2.0 三候选与 `PvzpFoley.cpp:77` 一致；`FoleyCueTable` 的 throw（第195行，四候选 [throw,throw,throw,throw2]）沿用既有 r44 行；`floop` pitch0 单候选、`grassstep` pitch2 单候选分别对 `PvzpFoley.cpp:101/107`；`Cabbage` `fireCues=["throw"]` 在 ReleaseShot 先于 host rotation spawn 消费，符合源调用次序。R49 fresh 实跑的 Cue 路径无异常，但 runner 是 `--mute`，**未**做真实声卡波形/听感验证。
- **数据/范围**：`FlowerPotRules.CanPlant` 对 roof empty/pot/normal/pumpkin/spikeweed/aquatic 分支、`PreplacedRoofCells` 25 格、FlowerPot 揭除固定 mPlantCol 重掷在代码/官方断言中一致；未把 5-2..5-10、Umbrella、5-5 BungeeBlitz、5-10 Boss 等已知 pending 冒充完成。

## 6. 诚实边界 / 未跑项

- 本轮 lead 收束前只完成：fresh build（runner 内含）+ fresh R49 800 官方 + 仓外新移动目标 scratch 800；**未跑** 1280×720、Core、validate-data、selftest、golden、fixture、CoordinateGate/LevelIdGate/capability，也未重跑历史 R74/R80/R105/R139 等；这些不能据旧轮写成 fresh PASS。
- scratch 75 例只针对普通 `Z_01`（速度随机范围内）与 5-1 真实 Cabbage-pult；未覆盖盾/铁桶/路障等更高目标、冰冻减速移动目标、Bungee 在空/冰/举起夹缝的 Cabbage 轨迹；这些仍是无反例、非全证。
- 无任何可听/波形音频验证，只有源码调用顺序/表/Cue 路径核对与官方 `--mute` 执行。
- 除新增本文件外无仓库修改；未 commit。

## 7. 证据索引

| 证据 | 结果 |
| --- | --- |
| `D:\all\项目\DSH工作区\runs\w5rev24mech_r49_800\run.log` | exit0，R49 126/0，VALUES 91/0，META real window 800×600 |
| 同上 `build.log` | 成功生成，0 errors / 226 warnings |
| `D:\all\项目\DSH工作区\work\w5-review24-mech-r141\runs\w5rev24mech_lobtrace800f\run.log` | scratch exit0，R24M SUMMARY pass=76 fail=0；75/75 Z_01 hit，stale rect also overlap |
| `D:\all\项目\DSH工作区\work\w5-review24-mech-r141\scratchproj\src\Dev\W5Review24MechProbe.cs` | 独立 scratch 源码（仓外，只测试用） |
| `PvZ\Lawn\Projectile.cpp:511-640,749-776,825-939,1169-1197` | 源 lob 门控/更新/impact/矩形 |
| `PvZ\Lawn\Zombie.cpp:304-342,1090-1400,7384-7449,8305-8323,8668-8724` | 源 Bungee/rect/清理/burn |

**最终判定：第二十四轮机制 / 音频席，已执行范围内 PASS，0 个新 FAIL。**
