# W4 独立验证 #15 — 完整性 / 数据 / 交互 / 预览派（R141）

> 代理：w4-review15-data（fresh 第十五轮、只读）。未改 production/test、未 commit；主仓唯一新增为本报告 `docs/INDEPENDENT_REVIEW15_DATA_R141.md`（开工前 `git status --porcelain` 为空；收尾仅该 untracked 文件）。
> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`。受审快照 `D:\all\项目\PVZGodotZP`，HEAD=`8a9dfb068a7ec38d583606a56531533b121b3d57`（8a9dfb0，含 Round30 RowBandZ stride100、Round31 旧 z 探针更新、Round32 旧红探针修复）。
> 环境：语言 en、非全屏、HD off、默认 seed=20261213；800×600 与 1280×720 `-Wide`（visible 1066×600）双窗；runner/独立 probe 都传 `--mute`（音频只按 CueLog/状态，不是人耳）。未运行 EN 1.0.0.1051 exe、未新做 [O]。
> 口径：`[S]`=`D:/all/项目/DSH工作区/work/pvz_research/_src/PvZ-Portable/src`；`[P]`=本席本轮 fresh 真窗实跑/独立复算；`[W]`=只在 work-only 副本 `work/r15data/repo` 新增的独立 probe；`[D]`=独立解析本仓数据。证据根 `D:/all/项目/DSH工作区`（下列 `work/…`、`runs/…` 相对此根；仓内路径相对 `D:/all/项目/PVZGodotZP`）。
> 已读：FIDELITY_GATES 全文；USER_BUG_LEDGER 的 §0–§1、§6 V0–V9 全文（其它分类按主题抽读）；前 14 轮 DATA 报告（重点 RL14 全文）；RL14 MECHANISM/VISUAL 的结论与 R14-D01/D02/V01 相关段；`W4_REVIEW14_ROWZ_EXPANSION_R30.md` 全文；`W4_GOLDEN_RECORD_R141.md` 全文；`W4_LEVEL410_R141.md` 的结论/残余/§7.3/§8–§10；`0b0d1f4..HEAD` 的 production/probe/test diff。

## 0. 结论（先给 lead）

**本轮 fresh 基线全绿，RL14 的 R14-D01 / R14-D02 已用本席独立 probe 关闭 PASS，Round32 的 4 条旧红 + R164/R131 回归双窗全绿；但 Round30 的 stride-100 只迁移了 RowBandZ 调用点，一批仍按旧 0..63 带手写的绝对 z 常量没有迁移，产生 5 类新 FAIL。本席 DATA 结论：FAIL，不能把 Round30/31/32 签为通过。**

- **R15-D01（新，高，1-0 每局首次进入可见）**：`Intro10Scene` 的 diorama 演员经 `Actor.SyncVisualFrame → ActorRenderOrderRules.BattleZIndex` 自动上新带，实测根 z 10..510（+EntityRoot 5 = **15..515**）；`StartupIntroOverlay` 的 LogoDarken **90**、PvZLogo **100**、Flash **200**、Fade **210** 仍按旧带写死，全部低于演员。`_projectileLayer` 也仍写死 Z=44（+5=**49**），低于 row1/2/3 的 P_01（**105/205/305**）→ 豌豆层在射手本体之下。Intro10 selftest 的 `maxShooterActorZ = 5 + 5 + maxGridY*10 = 40` 旧公式还让它假绿。**探针 E1/E2 FAIL。**
- **R15-D02（新，中，PARTICLE_PLANTING / 池种植 / 蘑菇孢子轨迹）**：`_plantingParticleLayer`、`_poolPlantingParticleLayer`、`_projectileTrailLayer` 仍 `ZIndex=45`（EntityRoot 5 下 effective **50**），现落在 row0 带内；实测 row1 植物 eff **105** > 50，row0 抛射物 eff55 也在其上。源 `Board.cpp:2090/2095` **RENDER_LAYER_TOP**、`Projectile.cpp:134` 400000。**探针 B1–B3 FAIL。**
- **R15-D03（新，中，4-5 Vasebreaker 交互）**：`ScaryPotterMalletLayer` 仍 `ZIndex=55`（_entityLayer 下 effective **60**），罐层已改 `RowBandZ.Grave(row)`（row0 eff2、row1 eff**102**、row5 eff**502**）→ 只有 row0 罐在锤子下，row1..5 的罐把锤子盖住。源 `Challenge.cpp:3809` RENDER_LAYER_TOP。**探针 D1 FAIL。**
- **R15-D04（新，中，4-1 灯笼 / 4-x Jack 爆炸粒子）**：`Actor.ParticleCanvasZ` 仍把源绝对 z≥UiBottom 映射为常数 **64**（旧 CursorPreview，现 CursorPreview=**591**）。实测 `ParticleCanvasZ(500001)=64`、`ParticleCanvasZ(400000)=64`；挂在 EntityLayer/EntityRoot 下 eff **69**，低于 row1 植物 105。Plantern shine 500001 / Jack explosion 400000 现在落在 row0 带。**探针 B4 FAIL。**
- **R15-D05（新，轻，瞬时）**：`ActorSceneBridge.cs:369` 在 `Actor.Spawn` 之后仍写 `actor.ZIndex = 5 + Row*10`（旧带）。探针 B5 在 spawn 返回后立即读 row2 Dancer `ZIndex=25`，下一次 SyncVisualFrame 才修复成 218(eff)；若 actor 的 `_Process` 停用，则错值持续。**探针 B5 FAIL。**
- 另外 B6 记录到旧带残余：`_houseDoorTopLayer=29`(eff34)、house-entry 演员强制 `2*10+1=21`(eff26)、`_sodRollLayer=30`、`_sodParticles=31`，均已落在新 row0 带内；前者与 actor 21 暂时成对自洽，但已低于 rows1-5 演员与 row0 高层；`LevelScene.SelfTests` 1581/1584/1628/1646/2192、`Intro10Scene` 704-708、R131:438、R134:422-425 **仍钉旧 45/29/21 数字或旧公式**，所以现有 selftest/probe 全绿抓不到本组问题。

### 本轮换的新方法（相对 RL14）

- 不复用官方 R164/R131/Core 断言：在 `work/r15data/repo`（本轮由主仓 HEAD 全量复制、只加 1 个 work-only `R15DataAuditProbe`）中，**用 EffectiveZ 沿父链求和**读取真实 `LevelScene` 节点，先复测 R14-D01/D02 新槽，再直接测未迁移的手写层常量、`ParticleCanvasZ` 返回值、真实 4-5 ScaryPotter 场景的 mallet/pot 层、手工推进到 590 tick 的真实 Intro10 场景内 actor 根 z。
- 不复用前轮结论：fresh 重跑 50 关数据 audit（43/169 两次）与 80 个真实窗口预览进程，结果与 RL14 逐行比较；fresh 双窗跑 Round32 的 4 条旧红 + R131/R164 回归；fresh 数了旧红探针改前改后的 `Check(` 数确认没有删断言。
- 新观察角度：对 `git grep -n 'ZIndex *='` 的全部 production 赋值做「旧带数值」审计，并按 parent chain 实测数值（不是只读源码推导）。

## 1. fresh 门禁（HEAD 8a9dfb0，全部本席实跑，`work/r15data/*`）

| 项 | 实测 | 证据（相对 D:/all/项目/DSH工作区） |
| --- | --- | --- |
| 开工 git | porcelain 空；HEAD=8a9dfb068a7ec38d583606a56531533b121b3d57 | `work/r15data/head.txt`、`status-before.txt` |
| `dotnet build PVZGodotZP.csproj --nologo -v q` | exit0；**108 warnings / 0 errors** | `work/r15data/build.log`、`build-exit.txt` |
| Core 全量（--no-build） | exit0；**1878 passed / 0 failed / 0 skipped** | `work/r15data/core.log`、`core-exit.txt` |
| 隔离 `--headless -- --validate-data` | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=8 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `work/r15data/validate-data.log`、`validate-exit.txt` |
| 隔离 1-1 selftest（--mute） | exit0；**passes=239 failures=0** | `work/r15data/selftest.log`、`selftest-exit.txt` |
| headless golden `--fixed-fps 60 --golden-saves` | exit0；**GOLDEN SAVE SUMMARY pass=30 fail=0**；`2-5-whack-loot-r55 rejected=true` 仍 KNOWN-REJECT | `work/r15data/save-golden.log`、`golden-exit.txt` |
| `CapabilityReport -- --check` | exit0；capability report is current | `work/r15data/capability.log` |
| CoordinateGate / LevelIdGate | exit0；**PASS 190 files** / **PASS 171 files** | `work/r15data/coordinate-gate.log`、`levelid-gate.log` |
| 与 RL14 快照 diff | `0b0d1f4..HEAD` 无 `src/Data` 改动、无 golden/save fixture 改动 | `git diff --name-only 0b0d1f4..HEAD` |
| 独立 `R15DataAuditProbe` 800×600 `r15data_probe43` | **9 PASS / 8 FAIL**，exit1，18.7 s | `runs/r15data_probe43/run.log`、`work/r15data/R15DataAuditProbe.cs`（副本内同内容） |
| 独立 `R15DataAuditProbe` 1280×720 -Wide `r15data_probe169` | **9 PASS / 8 FAIL**，exit1；22 条 R15DATA 值双窗一致 | `runs/r15data_probe169/run.log` |

注：额外跑主仓 `Intro10Scene.tscn --selftest --mute`（非门禁项）：**31 passes / 1 failure**，失败项是 “live pea ground shadows follow the diorama pool … projectiles=0 shadowItems=0”（与本轮 z 无关，未分析其是否旧账，不能当 PASS）。`work/r15data/intro10-selftest.log`。

## 2. RL14 D01/D02 关闭 PASS（探针 A1–A6/C1，双窗同值）

fresh 1-1 row2 真窗，EffectiveZ = 节点 ZIndex 沿父链求和；相对槽=actor.ZIndex（_entityLayer 0 → EntityRoot 5 后 +5）：

```
A1 PASS row2 dancer=213 ordinary=210 plant=200
A2 PASS eff: plant 205 < ordinary body 215 < Dancer body 218
A3 PASS Dancer head z=212 < body 213; > ordinary head 211/ordinary body 210/plant 200; later plant 200; ordinary head 211
A4 PASS eff Dancer head 217 > ordinary head 216 > ordinary body 215 > plant 205; < Dancer body 218
A5 PASS row2 effective: Dancer body 218 > Dancer head 217; projectile 255 > Dancer body/head (source 305000 > 303008/303007)
A6 PASS projectile 255 < mower 265 < graveRiseParticle 275 < plantHealth 285 < zombieHealth 287 < highestEffect 290 < next-row ice 295
C1 PASS natural Dancer summon t=353 handle=20: Backup body 210 / head 211 (< leader body 213) (source SummonBackupDancer->SetRow offset4)
```

- R14-D01（projectile/mower/particle 高于 Dancer/Backup）**关闭 PASS**。Round30 新增的 213/218/255/265/275 槽与源 303008/305000/306000/307000 序一致。
- R14-D02（自然召唤的 Backup 走普通槽）**关闭 PASS**：实测 210/211，不是 213；`IsHighOffsetZombie` 只剩 `Definition.Dancer is not null`。
- 未单独实测：Dancer arm 相对槽14（eff219）只用 RowBandZ 常数/官方 R164；本席未在本次 probe 里量 arm 节点。

## 3. 新 FAIL 详情（全部有 file:line + 双窗实测 + 源锚点）

### 3.1 R15-D01 — 1-0 diorama 演员现在盖住 StartupIntroOverlay（Logo/暗带/Flash/Fade），抛射物在射手之下

**源/设计**：1-0 的 `StartupIntroOverlay` 是画在 board 之上的前景（Port 自己的注释 `src/Level/Intro10Scene.cs:164-167`：actor z-band 必须 "BELOW StartupIntroOverlay's foreground, whose LogoDarken (Z=90) and PvZLogo (Z=100)…"）。原版 `CutScene::DrawIntro` 在整个 board 之后画。

**端口现状**：
- `src/Level/Intro10Scene.cs:168` `_projectileLayer ZIndex=44`（child of EntityRoot 5 → eff 49，仍是旧单层路径，不按行分层）。
- Actor 的 Z 由 `src/Presentation/Actors/Actor.cs:264` `ZIndex = ActorRenderOrderRules.BattleZIndex(State)` 每帧写：`P_01` rows 1/2/3 ⇒ 100/200/300；`Z_01` rows 0/1/2/4/5 ⇒ 10/110/210/410/510（均为 actor 相对 z；eff 分别 +5）。
- `src/UI/Startup/StartupIntroOverlay.cs:140/152/163/174` 写死 `PvZLogo=100, LogoDarken=90, Flash=200, Fade=210`（overlay 自身 z=0）。
- 可见时段（同文件 376/387/393/424）：`_logo.Visible = t >= logoStart && t < fadeEnd`（5.5→11.89 s，与 board 5.9→11.89 s 重叠）；`_logoDarken` 5.9→11.89 s；`_flash` 5.9 s 起 0.22 s；`_fade` 10.89→11.89 s。

**实测（probe E1/E2，双窗一样）**：
```
E note intro actors=P_01/r2=200,P_01/r3=300,P_01/r1=100,P_01/r3=300,Z_01/r0=10,Z_01/r0=10,Z_01/r1=110,Z_01/r1=110,Z_01/r2=210,Z_01/r4=410,Z_01/r4=410,Z_01/r5=510 maxActorZ=510 overlayTopChildZ=420 introProjEff=49
E1 FAIL: maxActorZ=510 (+5=515) > LogoDarken 90 / PvZLogo 100 / Flash 200 / Fade 210
E2 FAIL: introProjEff=49 < row1 P_01 z=100 / row3 P_01 z=300 (旧 selftest 的 maxShooterActorZ=5+5+3*10=40 已不等于真实 305)
```
- **影响**：首次 1-1 的 1-0 过场中，diorama 的植物/僵尸（含 row1-5）会画在保持可见的 PvZ Logo/暗带之上；5.9 s 的白色 Flash 与 10.89-11.89 s 的黑色淡出也不再盖住这些演员；同时 row1+ 射手的豌豆在射手本体之后。旧带（R30 前）所有 actor 根 z≤56(eff) < LogoDarken90，且射手 max eff35 < proj49，所以这是 Round30 明确的新增回归。
- **假绿**：`src/Level/Intro10Scene.cs:704-708` 的 selftest `maxShooterActorZ = EntityRoot.ZIndex + 5 + maxGridY*10 = 40` 仍旧公式；真实 row3 P_01=300（eff305），该 check 仍 PASS。`maxActorZ` 从未在任何 selftest 断言。
- **复现**：`work/r15data/r15data-copy-runner.ps1 -Tag r15data_probe43 -Resolution 800x600 -Scene res://src/Dev/R15DataAuditProbe.tscn -TimeoutSec 300`（副本已编译，或对副本重建后同样）；E 段在真实 Intro10Scene 手工 `StepCutsceneTick` 到 `_cutsceneTicks=590`，读 `_entityRoot/EntityLayer` 子 Actor.ZIndex 与 overlay 子节点。日志 `runs/r15data_probe43/run.log`（169 同值）。

### 3.2 R15-D02 — 三个 PARTICLE_PLANTING/TOP 粒子层仍 45，已落入 row0 带，低于 rows1+ 角色

**源**：`[S] Lawn/Board.cpp:2090` `AddPvzpParticle(..., RENDER_LAYER_TOP, PARTICLE_PLANTING_POOL)`；`:2095` `RENDER_LAYER_TOP, PARTICLE_PLANTING`；`Lawn/Projectile.cpp:134` `AddPvzpParticle(..., 400000, PARTICLE_PUFFSHROOM_TRAIL)`。

**端口**：`src/Level/LevelScene.cs:797-805` `_plantingParticleLayer ZIndex=45`（`:800`）；`:806-814` `_poolPlantingParticleLayer ZIndex=45`（`:809`）；`:815-823` `_projectileTrailLayer ZIndex=45`（`:819`）。三者都是 `_entityRoot.AddChild`（EntityRoot z=5）⇒ effective **50**。

**实测（probe B1-B3，双窗同值）**：
```
B note layerEff planting=50 pool=50 trail=50 row1Plant=105
B1 FAIL: plantingEff=50 < row1PlantEff=105
B2 FAIL: poolPlantingEff=50 < row1PlantEff=105
B3 FAIL: projectileTrailEff=50 < row1PlantEff=105
```
R30 前旧带 row1 植物 eff=15，50 在其上（旧注释说它「above actors/mower/projectiles」时只对 rows0-3 成立，row4/5 已是旧局限）；R30 后 row1=105，故所有 row≥1 的植物/僵尸/子弹/小推车都在这些 TOP 粒子之上；row0 的抛射物 eff55 也高于 50。现在只有 row0 本体(5..19)与 hit 层(50 tie，树序)在它下面。`LevelScene.SelfTests.cs:2192`、`src/Dev/R131HitFxLayerProbe.cs:438`、`src/Dev/R134ProjectileRowLayerProbe.cs:422-425` 仍明确断言 45 / 把 “foreign layers untouched” 当通过，所以现测试不能发现。

### 3.3 R15-D03 — 4-5 锤子层 55 在 rows1-5 罐层之下（Vasebreaker 交互）

**源**：`[S] Lawn/Challenge.cpp:3809` `mApp->AddReanimation(aXPos, aYPos, RENDER_LAYER_TOP, REANIM_HAMMER)` → TOP，高于罐（PLANT/GRAVE band）。

**端口**：`src/Level/LevelScene.ScaryPotter.cs:105` `_scaryPotterMalletLayer = new Node2D { ZIndex = 55 }`，`:106` `_entityLayer.AddChild` → effective **60**。同文件 `:79/:97` 的 pot 层已是 `RowBandZ.Grave(row)=row*100-3`（_entityLayer 下 eff=5+that）→ row0 2、row1 **102**、row5 **502**。

**实测（probe D1，双窗同值；真实加载 `LevelScene` 4-5 后读字段，不靠手算）**：
```
D1 FAIL: malletEff=60 row0PotEff=2 row1PotEff=102 row5PotEff=502
```
旧带：pot 层=row*10-1，row5 eff=5+49=54 < mallet60 ⇒ 旧时所有行都在锤子下，现仅 row0 通过。**影响**：4-5 砸罐动画在 row1..4（4-5 fog 5 行 0..4）被罐图标盖住；这是已路由热路径。

### 3.4 R15-D04 — ParticleCanvasZ 仍返回 64（旧 CursorPreview），源 TOP/FOG 粒子落在 row0 带

`src/Presentation/Actors/Actor.cs:823-824`：
```
public static int ParticleCanvasZ(int zIndex) =>
    zIndex >= ZOrder.UiBottom ? 64 : Math.Clamp(zIndex, -4096, 4096);
```
注释（:817-821）仍称「CursorPreview band (64)」。`LevelLayerZ.CursorPreview` 现在是 **591**（HighestBoardZ **590**、TopUi **592**，`src/Level/LevelLayerZ.cs:44/46/56`）。

**实测（probe B4）**：`ParticleCanvasZ(500001)=64`、`ParticleCanvasZ(400000)=64` vs CursorPreview=591；这两条路径由 `SpawnActorParticle/SpawnOneShotReanim`（Actor.cs:771/800，PlantZombieActors.cs:1013）以 child of `_entityLayer`→`_entityRoot` 添加，effective=**69**，低于 row1 植物 105。**受影响**：Plantern 灯笼光 `src/Actors/World4Actors.cs:248,266`（`actors.json:3094` particleZIndex=500001；[S] Plant.cpp:419 RENDER_LAYER_FOG+1=500001）与 Jack-in-the-box 爆炸 `World4Actors.cs:40,181`（默认 400000；[S] Zombie.cpp:2073 MakeRenderOrder(TOP,0,0)=400000）。旧带 eff69 在 HUD65 上/旧预览带附近（另记：EntityRoot +5 的偏移使旧值其实已是 69 而非注释的 64，此 off-by-5 旧账仍在）；R30 后 69 位于 row0 带，低于 row1+ 全部角色与 row0 particle/dust/health/highest，是明确新增回归。

### 3.5 R15-D05 — Spawn 后仍写旧式 actor.ZIndex=5+Row*10（瞬时错层）

`src/Level/ActorSceneBridge.cs:369` `actor.ZIndex = 5 + Math.Max(0, request.Row) * 10;`（在 `Actor.Spawn` 返回并已由 Actor.cs:264/2946 设过 BattleZIndex 之后覆盖）。probe B5 在 `Bridge.Spawn` 返回后**不 await** 立即读 row2 Dancer：**immediateDancerZ=25**（旧式 5+20），下一次 `SyncVisualFrame` 后才 218(eff)。即每次 spawn 直到下一次 actor `_Process` 前 actor 临时落在旧带内（例如 row5=55，低于 row1 植物 105）；若 `_Process` 停用（stage/reparent 等路径）则持续。应为 `ActorRenderOrderRules.BattleZIndex(State)`（或不要覆盖 Spawn 已设的值）。同一函数 :365 的 preview 分支 `5 + clamp(y/20,0,40)` 是 street-preview 专用，不属本项。

### 3.6 B6 记录的低危旧带残余（未计入上述 5 类，但同根因）

- `src/Level/LevelScene.cs:734` `_houseDoorTopLayer ZIndex=29`（_entityRoot 下 eff34）与 `:1698` house-entry winner 强制 `actor.ZIndex=2*10+1`（eff26）。两者相对仍 26<34 自洽，所以门顶压住该演员；但均在新 row0 带，已低于 rows1-5 的所有演员及 row0 的 projectile55/mower65/particle75，旧设计是「above row2 walk-in, below row3 actors」。
- `src/Level/LevelScene.cs:858/865` `_sodRollLayer=30`、`_sodParticles=31`（root 级：eff30/31）也在新 row0 带；[S] CutScene.cpp:1188-1201 是 RENDER_LAYER_TOP。翻草阶段通常尚无战斗 actor，但已低于所有 rows1+ 演员。
- selftest 自相矛盾：`LevelScene.SelfTests.cs:1581` 断言 `houseActor.ZIndex == RowBandZ.ZombieBody(2)`（210），`:1628`/`:1646` 又断言 `houseActor.ZIndex == 21`。前者只在 hidden 分支（UpdateHouseEntryZombie 在 Visible=false 时提前 return，不 Sync）拿到 210；1510ms 后 Visible 分支每次 Sync 后显式写回 21。因此两条都 PASS 但实际可见切场 actor 是旧带 21。
- 别的 pin 旧值：`LevelScene.SelfTests.cs:1584`（door=29）、`:2192`（planting=45）；`Intro10Scene.cs:704-708`；R131/R134 的 foreign-layer 断言（见 3.2）。

## 4. 数据 / golden / 预览 fresh 结果（全部本席实跑）

- `git diff --name-only 0b0d1f4..HEAD` → 无 `src/Data`、无 golden fixture 改动。数据面逐字节同 RL14。
- 独立 audit（`work/r15data/r15data-audit.mjs 43|169`，输出 `work/r15data-audit-{43,169}.log`）：
  - `IDENTITY issues=0 schema={"v2":9,"v3":41,"other":0} caps={"true":40,"false":1,"none":9} routed=40 nextBad=0 rewardBad=0`；`WAVE_COUNT_DIFFS 0`；
  - `W4_BUDGET_DIFFS 0 wavesChecked=160`；`W4_CHOOSER_DIFFS 0`；`STREET_CAPACITY issues=0`；
  - 4-5 salvage：`stages pots=[15,20,25] disabled=[[0,1,2,3,4,5],[0,1,2,3,4],[0,1,2,3]] leaf=[0,2,3] result=OK`；
  - 4-10 conveyor：`pool=LILY_PAD:25,SEA_SHROOM:10,MAGNET_SHROOM:5,BLOVER:5,CACTUS:15,STARFRUIT:25,SPLIT_PEA:5,PUMPKIN:10 poolBad=0 start=200 slotCap=10 firstCountdown=200 replay=200 mode=weighted_pool`；
  - `SPECIAL_X5_X10 1-5:wallnut_bowling … 4-5:scary_potter:locked:cap1 | 4-10:-:conveyor:cap10`（均无普通 chooser）；`W4_REWARDS` 4-10→CABBAGE_PULT→5-1；
  - `FINAL identity=0 w4Budget=0 w4Chooser=0 streetCap=0 previews=0 nextBad=0 rewardBad=0`，两窗同；与 RL14 的 `work/r14data-audit-{43,169}.log` **Compare-Object 0 diff**。
  - 仍未算通过：`ALLOWED_DIFFS 7`（旧账：2-5 miss [POLE_VAULTING_ZOMBIE,NEWSPAPER_ZOMBIE]；2-8/2-9/2-10 miss [BACKUP_DANCER]；5-8/5-9/5-10 miss [IMP]）。
- 全 40 关×双窗预览（新 tag `r15data_prev_*`，seed 20261213，en）：
  - **80 进程 exit0、80 个 PNG、39 个 street preview 存在（2-5 无 street 正确）**；`work/r15data/preview43.out`、`preview169.out`；新 tag 目录 `runs/r15data_prev_*`；
  - 独立比较 `work/r15data/r15data-prev-compare.mjs` → `work/r15data/prev-compare.log`：**PREVIEW_LINE_DIFF=0 PRESENT=39 PNG=80 BAD=0 OLD_DIFF=0 MISSING=0 exit_ok=true**（43==169 的 layout/actors 行全等，且与 RL14 的 43 行 0 diff）。count 例：1-10=15、2-10=17、3-5=14、3-10=16、4-5=9、4-10=18。
  - 数据/预览与 R30 z 变化无关（两轮输出相同）；**预览全绿不能作为 R15-D01..05 的 PASS 证据**。
- golden：`pass=30 fail=0`，2-5 KNOWN-REJECT 保留，见 §1。

## 5. Round32 旧红 + R131/R164 fresh 双窗（官方 runner，-NoBuild，en，seed 20261213）

| 探针（scene res://src/Dev/…） | 800×600 | 1280×720 -Wide | 日志 tag |
| --- | ---: | ---: | --- |
| R124SquashLayerProbe | **58 / 0** exit0 | **58 / 0** exit0 | r15data_old124_{43,169} |
| R116World3SnorkelProbe | **74 / 0** exit0 | **74 / 0** exit0 | r15data_old116_{43,169} |
| R118ResidualBProbe | **19 / 0** exit0 | **19 / 0** exit0 | r15data_old118_{43,169} |
| GraveRiseR65Probe | **64 / 0** exit0 | **64 / 0** exit0 | r15data_old65_{43,169} |
| R164BurnReview5Probe（回归） | **80 / 0** exit0 | **80 / 0** exit0 | r15data_old164_{43,169} |
| R131HitFxLayerProbe（回归） | **103 / 0** exit0 | **103 / 0** exit0 | r15data_old131_{43,169} |

- 共 12 个真窗进程全 exit0、timedOut=False；日志 `runs/r15data_old*/run.log`、driver 输出 `work/r15data/r15data_old*.out`，脚本 `work/r15data/run-oldred.ps1`。
- 改探针没有删断言：`Check(` 数 161142f→HEAD 分别 R124 59→59、R116 64→64、R118 20→20、GraveRise 52→52、R131 29→29、R164 81→82（新增 Scene L）。R124/R116/R118/GraveRise 的现状与 W4_REVIEW14 的 Round32 表一致；它们修改的只是 fixture/陈旧期望，不是覆盖 §3 的旧带常量。
- R131/R164 的通过也不覆盖 §3：R131:438 自己还把 planting/trail=45 当 “foreign untouched”；R164 的 Dancer 断言是新槽自洽（213..218），不检查 Intro10/45 层。

## 6. 未证 / 不能算 PASS（继承 RL14 + 本轮新增）

1. **R15-D01..D05 未修**（§3）：Round30/31/32 不能签 PASS；修后必须 fresh 重跑三席。
2. **R15-D01 Intro10** 的双窗实测只量 z（Actor.ZIndex/overlay 子 z），未拍逐帧真实像素截图；但 z 数值关系已是可复现必然（且 selftest 旧公式假绿）。修复后应补真实窗口 1-0 截图/录帧。
3. **旧账继续**：`allowedZombies` 7 条差异（§4）不是 PASS；5-1..5-10 未迁移（40/50 路由）；4-10 自然 20 波→Cabbage Award→5-1 全 UI E2E 未做；银向日葵（5-10）未做。
4. **未逐行动态** 23 普通 mower 行、dataOnly Z11/Z22/Z27..Z32 等的视觉/DropShield 粒子缺口；Z22 仍 dataOnly；本轮未补。
5. **W4 新角色×全部旧植物/弹种/冰/催眠/土豆雷/南瓜/地刺完整互动矩阵未全量**；本轮只做 z/召唤/数据面；R15-D03 是 4-5 锤子与罐的一处交互层序缺陷。
6. **环境**：en、非全屏、HD off、default seed 20261213（未换新种子/多 seed）；未跑 1920×1080、zh-Hans、全屏、高倍速长跑；runner 均 `--mute`，音频只 CueLog 状态非人耳；未运行原版 exe/未新做 [O]；未做逐像素截图（z 用数字父链）。
7. **本轮未跑旧官方探针全集**：只跑 §5 的 6 个×2；R134/R139/R120/R60/R92/AshR40/R122/R156/PlantsR24/R151/R160/R161/R162/R163/R159/R141/R142/R127/R155/R153 未 fresh 重跑（Round31/32 表保留）。本轮 DATA 面已足以证明 §3 的新 FAIL，不能据未跑来否证。
8. **Intro10 selftest 1 fail**（`projectiles=0`）在本轮主仓 HEAD 直接跑出现（31/1）；未证实是否旧账，未算 PASS，也非本报告 FAIL 依据。
9. golden 仍只全量 manifest 顺序（单 case 顺序耦合未重测）；历史残余（Digger aRenderOffset、normal-death sound timing、4-10 splash/circle 等）未复核。

## 7. 证据索引（相对 D:/all/项目/DSH工作区 与仓内）

- 门禁：`work/r15data/{gates.ps1,build.log,core.log,validate-data.log,selftest.log,save-golden.log,capability.log,coordinate-gate.log,levelid-gate.log,*exit.txt,head.txt,status-before.txt}`；隔离 `work/r15data/isolate`。
- 独立 probe：`work/r15data/repo/src/Dev/R15DataAuditProbe.cs|.tscn`（work-only 副本，源 `work/r15data/R15DataAuditProbe.cs` 同内容）；`work/r15data/r15data-copy-runner.ps1`；`work/r15data/probe-copy-build.log`（0 errors）；日志 `runs/r15data_probe43/run.log`、`runs/r15data_probe169/run.log`（各 9 PASS/8 FAIL，exit1）。
- 旧红/回归：`work/r15data/run-oldred.ps1`、`work/r15data/r15data_old*.out`、`runs/r15data_old*/run.log`。
- 数据/预览：`work/r15data/r15data-audit.mjs`、`work/r15data/audit43-console.log`、`audit169-console.log`、`work/r15data-audit-43.log`、`work/r15data-audit-169.log`；`work/r15data/r15data-preview-run.ps1`、`preview43.out`、`preview169.out`、`work/r15data-prev-summary-r15data_prev-{43,169}.txt`、`work/r15data/r15data-prev-compare.mjs`、`work/r15data/prev-compare.log`、`runs/r15data_prev_*`（80 目录+PNG）。
- [S] 锚点：`Lawn/Board.cpp:2090,2095`（TOP planting particles）；`Lawn/Projectile.cpp:134`（400000 puff trail）；`Lawn/Plant.cpp:419`（FOG+1 lantern）；`Lawn/Zombie.cpp:2073`（TOP jack explode）；`Lawn/Challenge.cpp:3809`（TOP hammer）；`Lawn/CutScene.cpp:1188-1201`（TOP sod roll）；`Lawn/Board.cpp:6537,6698` DrawHouseDoorTop；`ConstEnums.h` render layers（RL14 已引：PLANT302000/ZOMBIE303000/PROJECTILE305000/MOWER306000/PARTICLE307000；TOP400000/FOG500000）。
- 端口锚点：`src/Core/RowBandZ.cs`（Stride100/slots/`EffectSlotFromLegacyOffset`）；`src/Level/LevelLayerZ.cs:44,46,56`（HighestBoardZ590/CursorPreview591/TopUi592）；`src/Level/LevelScene.cs:734,800,809,819,858,865,1698`；`src/Level/LevelScene.ScaryPotter.cs:79,97,105-106`；`src/Presentation/Actors/Actor.cs:264,771,800,823-824`；`src/Level/ActorSceneBridge.cs:369`；`src/Level/Intro10Scene.cs:168,704-708`；`src/UI/Startup/StartupIntroOverlay.cs:140,152,163,174,376,387,393,424`；`src/Level/LevelScene.SelfTests.cs:1581,1584,1628,1646,2192`；`src/Dev/R131HitFxLayerProbe.cs:438`；`src/Dev/R134ProjectileRowLayerProbe.cs:422-425`。
- 关键源码行原文见 §3 各小节引用；probe 的 R15DATA FAIL 行即复现日志（同值双窗）。

## 8. 给 lead 的最小行动单

1. **不要签 Round30/31/32 为 PASS**：R15-D01..D05 是 Round30 stride 改成 100 后旧带常量未迁移的新增回归，且现有 selftest/probe 的旧数字/旧公式让它们全绿。
2. 修复方向（不代改）：
   - `LevelScene` 的 TOP 粒子三兄弟（PlantingParticles/PoolPlantingParticles/ProjectileTrailParticles）不能再是 45；按源 RENDER_LAYER_TOP 放到当前棋盘最高行以上、HUD 以下（例如 CursorPreview/TopUi 带，注意 EntityRoot +5 的父偏移）。`ParticleCanvasZ` 的 ≥UiBottom 分支返回当前 CursorPreview（591）而不是常数 64（并核对其 parent 偏移，不要重复 +5）。
   - `ScaryPotterMalletLayer` 需在所有行的 pot 之上（不能再用 55）；`_houseDoorTopLayer`/house-entry `21`、`SodRollLayer/SodParticles` 按新带重定（house 的配对可以同改到 e.g. row2 的 high slot）。
   - `ActorSceneBridge:369` 改为 `BattleZIndex(State)` 或删掉覆盖；并检查所有 `ZIndex =` 字面量（本报告列表）是否还有旧带语义。
   - Intro10：要恢复「StartupIntroOverlay 前景在 board 之上」：把 overlay 的 Logo/Flash/Fade/LogoDarken 迁到 board 最高之上，或把 Intro10 diorama 限回旧带；同时 `_projectileLayer` 要按 row 走（或整体置于射手之上）。把 `Intro10Scene:704` 的 old-formula selftest 改写为读真实 actor z（并加 actor<overlay 断言）。
3. 更新/新增回归断言必须读 EffectiveZ 或 helpers，不可再钉 45/29/21 旧数字；`LevelScene.SelfTests:1581` 与 `:1628` 的矛盾要消除（让 hidden/visible 同一规则）。建议把本 probe 的 B1-B5/D1/E1-E2（及 A1-A6/C1 closure）纳入永久回归，用 `RowBandZ/LevelLayerZ` 导出的期望。
4. 修后通知 lead 重跑三位 fresh 独立验证（不能只重跑本席）；本报告之外主仓无其它改动（写报告后 `git status --porcelain` 只应有该 docs 文件）。
