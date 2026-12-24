# W5 M1 第十九轮独立验证 — 机制 / 音频（R141）

> Timeline：tree=`tree-e9fc03cd373e4dd5`；task=`w5-review19`。项目 `D:\all\项目\PVZGodotZP`，HEAD=`b70a23bae4b78287d1782d1b769e6d95498895ae`（b70a23b，R82 后 docs-only）。本席为 fresh 只读独立验证，未改 production/test、未 commit；仓库内只新增本报告。开工 `git status --short` 仅有他席未跟踪的 `docs/INDEPENDENT_W5_M1_REVIEW19_VISUAL_R141.md`（非本席文件，未触碰）；本报告写入后主树仅多本报告。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。已读 FIDELITY_GATES 全文、USER_BUG_LEDGER §6 V0–V9、WORLD5_SCOPE §0–§2/§5–§8、W5_M1_R49..R82 各轮报告、前 18 轮三审中 MECH 卷结论/候选（含 REVIEW10-MECH 候选 C、REVIEW12-MECH §4 FlowerPot 候选）。

## 0. 结论（先给 lead）

**FAIL（第十九轮机制 / 音频席）— 2 个新 FAIL：REVIEW19-MECH-01、REVIEW19-MECH-02。**

前 18 轮已经修完的链路本轮官方 R49 800×600 / 1280×720 仍各 **117 pass / 0 fail**、同 digest；build/Core/两静态门禁/capability 全过。但本轮以两条旧候选为靶做了**独立数值 oracle**，均在真实 5-1 Battle 上得到可观察差异：

1. **REVIEW19-MECH-01（中，共享 RNG 顺序 + 动画恢复）**：原版 `Plant::Die` 在植物死亡当点同步为重见天日的 FlowerPot 重掷 `RandRangeFloat(10,15)`（PvZ `Plant.cpp:4955-4963`；铲子路径 `Board.cpp:4035-4039` 同步调用）。项目只在**下一 100Hz tick** 的 `FlowerPotComponent.Tick` 检测 `_covered→false` 后抽 RNG（`src\Actors\FlowerPotComponent.cs:54-59`）。死亡当点 `ApplyDamageToActor(...,Shovel)` 后 RNG hash 原封不动、pot rate 仍 0；有任一 RNG 消费者排在 target pot 之前时，项目 pot rate 取**第二抽**（12.8984251），源应取**第一抽**（13.650527）。共享板 RNG 流被整体换位。
2. **REVIEW19-MECH-02（中，命中 tick）**：原版 `Projectile::UpdateMotion` 在 `UpdateLobMotion()` 内部用 **slope 修正前**的 `mPosZ` 做 `age>20 && (isRising || mPosZ<=-30)` 门控与 `mPosZ>80` 落地判定，`mPosY += slope; mPosZ -= slope` 在函数返回之后（PvZ `Projectile.cpp:533-575,588-593,749-776`）。项目 `LobbedProjectile.AdvanceLobMotion` 先在 `:698` 做 `Z -= slope`，然后 `CollisionAllowedThisTick`（`:703`）与 `HitGround`（`:707`）用**slope 后**的 Z。实测真 Cabbage-pult 打真 Z_21 AT_BOTTOM（x=411,row2,y=210）在 **age 116** 命中（HP450→410），独立 float32 源步进 oracle 为 **age 117**；`Zpre(age116)=-30.6919518` 源门控挡住，`Zpost=-29.9190331` 项目放行。使用“当前 tick 矩形 + slope 前门控”的对照模型也得 117，故不是旧直线弹的 mX/mY 滞后口径所致。

两者都是 W5-M1 生产代码内的源语义差；不是旧探针绿灯可豁免。其余官方 117 条断言全绿只说明该探针没有覆盖这两条边界。

## 1. 本轮 fresh 实跑

| 检查 | 结果 | 证据 |
| --- | --- | --- |
| `dotnet build PVZGodotZP.sln -c Debug` | exit0，0 error | `work\w5-review19-mech-r141\build-sln.log` |
| Core tests | **1935 passed / 0 failed / 0 skipped** | `work\w5-review19-mech-r141\core-test.log` |
| CoordinateGate | **PASS 202 files** | `work\w5-review19-mech-r141\coordinate-gate.log` |
| LevelIdGate | **PASS 183 files** | `work\w5-review19-mech-r141\levelid-gate.log` |
| capability `--check` | current | `work\w5-review19-mech-r141\capability-check.log` |
| `R49W5M1Probe` 800×600（官方 `work\r142-chooser-rerun.ps1`，含 build） | exit0；**117 pass / 0 fail**；VALUES pass=91 fail=0；digest `9C054AD5209480E2` len1068 | `runs\w5rev19mech_r49_800\run.log:1400` |
| `R49W5M1Probe` 1280×720 `-Wide -NoBuild` | exit0；**117 pass / 0 fail**；VALUES pass=91 fail=0；digest 同上 | `runs\w5rev19mech_r49_1280\run.log:1400` |
| 独立 scratch 真窗探针 800×600（R19M） | exit0；**10/10 条记账断言成立（其中 2 条断言名为 FAIL，即已确认缺陷）** | `work\w5-review19-mech-r141\runs\w5rev19mech_p800c\run.log:175-183,344-347,506-513,515` |

未本轮扩跑：`--validate-data`、1-1 selftest、save golden、R175/R60/R74/R105；它们上轮全绿且本轮 production/test 未改。本席没有做真实听感；没有发现新音频调用点问题（F1/F2 都与 RNG/时序有关，未改 cue 名）。

## 2. REVIEW19-MECH-01 — FlowerPot 揭除重掷 RNG 不在 `Plant::Die` 当点（新 FAIL）

### 2.1 原版证据
- `PvZ\Lawn\Plant.cpp:4943-4963` `Plant::Die()`：先 `mDead = true`；`if (IsOnBoard())` 中 `aTopPlant = GetTopPlantAt(mPlantCol,mRow,TOPPLANT_BUNGEE_ORDER); aFlowerPot = GetFlowerPotAt(...); if (aFlowerPot && aTopPlant == aFlowerPot) { aPotReanim->mAnimRate = RandRangeFloat(10.0f, 15.0f); }`。
- `PvZ\Lawn\Board.cpp:4035-4039` `MouseDownWithTool`（shovel）：`PlayFoley(FOLEY_USE_SHOVEL); mPlantsShoveled++; aPlant->Die();`。其它击杀路径（僵尸 EatPlant、爆炸、铲等）同样在伤害/死亡当点调用 `Plant::Die()`。
- 这是**共享 board RNG** 的一抽，且发生在 Plant::Die 调用的准确位置（不是下一个 Update）。

### 2.2 项目实现
- `src\Actors\ActorSimulation.cs:700-715` 的 plant 死亡分支只做 `gulp`（Eaten）、TangleKelp 清理、`RequestRemove`、report Died；没有 FlowerPot 重掷调用。
- `src\Actors\FlowerPotComponent.cs:47-59`：每个 tick 查 `HasPlantAbovePotAt`，在 `_covered` 从 true 变 false 的**下一 tick** 才 `actor.BodyAnimationRateFps = 10f + (float)context.Rng.NextFloatRange(5f)`。`OnSpawn` 的 `_covered` 初值 false；全仓 `BodyAnimationRateFps = 10f + …` 只此一处（另 `FlowerPotComponent` 初始覆盖设 0 在 `:48-52`）。

### 2.3 独立实证（真实 5-1 Battle、真实选卡种 P_33 于预置 P_34(0,2)）
- **F1（隔离单植物）**：`potHandle=12, cabHandle=35, potRate=0`。`Bridge.ApplyDamageToActor(cab, 1_000_000, DamageKind.Shovel)`（与 `LevelRuntime.Battle.cs:243-245` 真正铲子调的是同一个 bridge 方法）返回 true；**死亡当点** `preHash=F534C8D0556E96FB → postHash=F534C8D0556E96FB`（无任何 RNG 消耗），`potRate=0`。源码应在此点消耗一抽：克隆 `preRng.NextFloatRange(5)` → `sourceRate=14.062746`、`sourcePostHash=F534C7D0556E9548`。
- **F1 的运气收敛**：若没有其它 RNG 消费者，下一 `rt.Step()` 恰只消耗同一抽，potRate=14.062746、stepHash=F534C7D0556E9548 = source 克隆值。此最小状态值恰好一致，**不能**据此说实现正确；只证明 RNG 抽取被挪了位置。
- **F1b（可观察）**：先移除一个枚举位置早于 target pot(0,2) 的预置 pot（`earlyPot=53, earlyIdx=6`，`rt.Step` 移除）；把第二株 Cabbage-pult 用真实 `rt.TryPlant(slot, cCol,cRow)` 种到其释放后的 actor 槽（`idxC=0 < idxPot=6`，`cHandle=71`），并设 `cState.AttackCooldown=1`，使它在下个 tick 的 `ShooterComponent.Tick` 先消耗 **1 抽**（无目标，只做 `_launchRate - Rand(15)` 重置；实测 `cCooldownAfter=294`）。然后 `Bridge.ApplyDamageToActor(target,1e6,Shovel)`：`preHash=F534CDD0556E9F7A → killHash=F534CDD0556E9F7A`（死亡当点仍 0 抽）。下一 `rt.Step()` 后 **target pot rate = 12.8984251**。顺序克隆有：draw1=3.650527 → 10+draw1=**13.650527**（源在 Die 当点会写入的值）；draw2=2.8984251 → 10+draw2=**12.8984251**（项目实测值）。
- 日志：`runs\w5rev19mech_p800c\run.log:175-183`（F1）、`:344-347`（F1b，`:347` 为 F1b 结论行）。

### 2.4 影响 / 修复方向（只读，不实现）
- 共享 RNG 流换位：只要死亡点与下一 tick 的 FlowerPotComponent 之间有任何 RNG 消费者，pot 重掷值和之后所有板 RNG 都变。F1b 已用真实 `TryPlant`+真实 Shooter tick 构造出该消费者，值 12.8984251 vs 源 13.650527。
- 视觉/动画：pot 的 `BodyAnimationRateFps` 死亡当点仍为 0（本应 10..15），下一 tick 才恢复，pot 动画会多停一 tick。
- 建议修复：把“活盆在植物 Die 后成为顶层植物时抽 10..15”移到 `Plant::Die` 等价路径（`ActorSimulation.ApplyDamage` 的 died&&plant 分支，或统一 `DiePlant` helper），由它调用共享 board Rng；FlowerPotComponent.Tick 的 transition 检测不再抽 RNG（或只同步 rate=0 的覆盖逻辑）。需确认 CoffeeBean/铲/爆炸/EatPlant/Chomper 等所有死亡入口都恰好一次，不要双重抽。

## 3. REVIEW19-MECH-02 — Lobbed slope 顺序错：项目先 slope 后门控，命中早 1 tick（新 FAIL）

### 3.1 原版证据
- `PvZ\Lawn\Projectile.cpp:524-575` `UpdateLobMotion()`：`mVelZ += mAccZ; mPosX += mVelX; mPosY += mVelY; mPosZ += mVelZ;` 后立刻做 `isRising`/`age>20` 门控（`mPosZ <= aMinCollisionZ` 则 `return`）。Cabbage 的 `aMinCollisionZ=-30`（`:558-560`）。
- 同函数 `:588-593`：`aGroundZ=80; bool hitGround = mPosZ > aGroundZ;`，随后 `FindCollisionTarget()` 用 `GetProjectileRect()`（`mX,mY`，上一 tick 末在 `:775-776` 写入）。
- `PvZ\Lawn\Projectile.cpp:749-776` `UpdateMotion()`：**先 `UpdateLobMotion()` 返回**，再 `aSlopeHeightChange = GetPosYBasedOnRow(mPosX,aOldRow) - aOldY`，然后才 `mPosY += aSlopeHeightChange; mPosZ -= aSlopeHeightChange; mShadowY += ...; mX=int; mY=int`。所以门控/落地/碰撞都看 **pre-slope mPosZ** 与上一 tick 的 mX/mY。

### 3.2 项目实现
- `src\Actors\BattleProjectiles.cs:682-700` `AdvanceLobMotion()`：速度/位置/旋转 step 后在 **`:698` 先 `Z -= slope`**（与 source 一致地把 slope 加 Y、减 Z，但放到了门控之前）。
- 同文件 `:703-705` `CollisionAllowedThisTick => !(AgeTicks > 20 && (VelocityZ < 0f || Z <= Definition.LobbedMinCollisionZ))`；`:707` `HitGround => Z > Definition.LobbedGroundZ`；二者读到的都是 slope 后 Z。
- `src\Level\LevelRuntime.Update.cs:478-479,514`：`lob.AdvanceLobMotion(); if (lob.CollisionAllowedThisTick) { ... } ... if (lob.HitGround)`。故比源早一 tick 开碰撞/落地窗口。

### 3.3 独立实证（真实 5-1 Battle、真实 Cabbage-pult 打真实 Z_21 AT_BOTTOM）
- 现场：真实 `rt.TryPlant(slot,0,2)` 种 Cabbage-pult（x=40,y=340,pot(0,2)）；真实 `rt.Bridge.Spawn(new ActorSpawnRequest("Z_21",411,y,2,...))` 后设 `BungeePhase=6(AT_BOTTOM), StateTimer=100000, Altitude=0, Row=2, X=411, Y=210`，`BodyLeft=-20, BodyWidth=110, BodyTopOffset=22`（snapshot 实测）；AI=false 仅用于保持目标静止。调用真实 `rt.Step()` 驱动 Cabbage 的 Shooter、Shot、LobbedProjectile、命中扣血。
- 实弹初值取自第一个可见 lob tick：`Age=1, X=48.0916672, Y+Z=315.356659, VelocityX=3.0916667, VelocityZ= -7.64333344, acc=0.115, vz0=-7.75833321, origin=(45,323.0), row2`。最大可见 Age=115，Step 146 时 Z_21 HP **450→410**（40 伤），即实际命中 **age=116**。
- 独立 float32 source-step oracle（不在主仓，在 scratch 探针内，按 `UpdateMotion`: VZ+=acc → X/WY/Z → pre-slope 门控 → 历史 mX/mY 矩形 → slope 置后；Bungee body 高按源 94、top22）：**sourceHitAge=117**。
- 关键隔离：`useStaleRect:false`（把源改成和项目一样的当前 tick 矩形，但仍 pre-slope 门控）也 **117**。所以差值不是旧直线弹“mX/mY 晚一 tick”口径（该口径上轮已记录且非本轮新发现），而是 W5 Lobbed 新增的 **slope 前/后门控顺序**。
- 边界数值（探针实打印，`runs\w5rev19mech_p800c\run.log:511`；source oracle `:510`）：
  - age115：Zpre=-37.0465279，preOK=false；Zpost=-36.2736092，postOK=false；topY=197。
  - **age116：Zpre=-30.6919518，preOK=false（源 `<= -30` 挡住）；Zpost=-29.9190331，postOK=true（项目放行）**；topY=203。水平/垂直矩形已与 Bungee [391,501]×[232,326]/[232,347] 重叠。
  - age117：Zpre=-24.2223759，preOK=true；Zpost=-23.4494572，postOK=true；topY=209。源此时命中。
- `sourceStaleHitAge=117, sourceStaleGroundAge=0, sourceNoStaleHitAge=117, projectObservedHitAge=116`。
- 日志：`runs\w5rev19mech_p800c\run.log:506-513`（setup `:506`；first lob/hit `:509`；oracle `:510`；trace `:511`；FAIL 断言 `:512-513`）。

### 3.4 影响 / 修复方向
- 屋顶 Lobbed（Cabbage-pult）对 Bungee AT_BOTTOM 等目标会早 1 tick 造成 40 伤；同一 tick 的其它命中/收尾（死亡、粒子、RNG、波次推进）可随之换位。源还有落地/门控同样在 slope 前，故必须在门控与落地判断时保留 pre-slope Z。
- 建议修复：把 `AdvanceLobMotion` 拆成“运动更新（含 pre-slope Z 保存）→ 门控/碰撞/落地判定 → slope hand-off 移入下一段或在该 tick 末尾执行”，或让 `CollisionAllowedThisTick`/`HitGround` 读保存的 `PreSlopeZ`；不要改掉原版 `mPosY += slope; mPosZ -= slope` 的 `mY=int(mPosY+mPosZ)` 结果。补 source oracle 的 age 116/117 边界回归（含无 stale 的变体）。

## 4. 其它观察（不计本轮新 FAIL）

- **BungeeTargetExcluded COBCANNON 拼写（不可达观察）**：`src\Actors\BungeeComponent.cs:129-131` 用 `string.Equals(plant.Definition.LegacyId, "COBCANNON")`，而 `src\Data\GameData\actors.json` 的 Cob Cannon legacyId 是 `COB_CANNON`。5-1 chooser pool 最大 33（不含 P_48 Cob Cannon，且 dataOnly），本轮 5-1 不可达，故只列观测；开后续 W5 关卡（或若 Cob Cannon 进入 pool）前应改为数据驱动排除。
- **Bungee Lob 碰撞高度 115 vs 源 mZombieRect 高 94**：`OverlapsZombieLob` 固定 `zHeight=115`（`BattleProjectiles.cs:709-722`），源 Bungee `Rect(-20,22,110,94)`。首轮 review 已引用 94，但实现只补了 bodyLeft/width/top；这是全局 115 高度简化的延续，未独立列为 FAIL。同参数离线核对（源高94 / 项目高115）仍得 source 117 / project 116，故不改变 F2 归因；是否立项由 lead 定。
- 旧候选 `Lobbed` 的 mX/mY stale 差：本轮 source oracle 同时跑了 stale/no-stale，两者在此样例都为 117，未作为新 FAIL。
- 未发现新的 cue 名/缺音频/音乐切换问题；F1b 额外 Shooter tick 的 RNG 是 AttackCooldown 重置 draw，不是新增音频。

## 5. 复现 / 证据索引
- 独立 scratch：`D:\all\项目\DSH工作区\work\w5-review19-mech-r141\scratchproj\src\Dev\W5Review19MechProbe.cs/.tscn`（仓库外副本；其 `src` 非 bin/obj 与 HEAD 逐文件 diff 仅额外本探针+上轮遗留 W5Review17MechProbe，其余相同）。
- runner：`D:\all\项目\DSH工作区\work\r142-review19-mech-scratch.ps1`；命令例：`pwsh -NoProfile -File ...\r142-review19-mech-scratch.ps1 -Tag w5rev19mech_p800c -Resolution 800x600 -TimeoutSec 600`（首轮会 build；之后可 `-NoBuild`）。
- 最终有效日志：`D:\all\项目\DSH工作区\work\w5-review19-mech-r141\runs\w5rev19mech_p800c\run.log`（F1 `:175-183`、F1b `:344-347`、F2 `:506-513`、SUMMARY `:515`，pass=10 fail=0 为记账通过；其中名为 FAIL 的断言是已确认产品缺陷）。
- 官方 R49：`D:\all\项目\DSH工作区\runs\w5rev19mech_r49_800\run.log:1400`（SUMMARY pass117 fail0；digest `9C054AD5209480E2` len1068），`...\w5rev19mech_r49_1280\run.log:1400` 同。
- 基线日志：`work\w5-review19-mech-r141\{build-sln,core-test,coordinate-gate,levelid-gate,capability-check}.log`。
- 原版行：`PvZ\Lawn\Plant.cpp:4955-4963`、`PvZ\Lawn\Board.cpp:4035-4039`、`PvZ\Lawn\Projectile.cpp:524-575,588-593,749-776`；项目行（HEAD b70a23b）：`src\Actors\FlowerPotComponent.cs:47-59`、`src\Actors\ActorSimulation.cs:700-715`、`src\Actors\BattleProjectiles.cs:682-707`、`src\Level\LevelRuntime.Update.cs:478-479,514`。

## 6. 最终判定

**第十九轮机制 / 音频席：FAIL（2 个新 FAIL：REVIEW19-MECH-01 FlowerPot 揭除重掷 RNG 时机错位；REVIEW19-MECH-02 Lobbed slope 前/后门控顺序错，命中早 1 tick）。** 基线门禁与官方 R49 双窗全绿，但上述两条独立 oracle 在真实 5-1 Battle 上给出可复现的源/项目值差；未改任何 production/test，仅新增本报告。
