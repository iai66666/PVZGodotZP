# W5 FINAL ACCEPTANCE — R138 全冒险主线闭环验收

> 基线 HEAD `bcbcc8e`（M10已提交）。本席未commit。R138只修1个确认的P0路由缺陷并新增2个验收probe/本报告。

## 结论（明确）

- **主线路由/结算闭环：可从1-1一路进入并结算到5-10结局，再回到1-1。** 用全新 `Level=1, Unlocks=[]` profile、真实 `LevelScene`/`LevelRuntime` 逐关自动走完 **1-1..5-10共50关**，**103/0 PASS**（`walk.log`）。
- **5-10 Boss可被真实植物弹道伤害并击杀进入结局。** 当前HEAD真实种植传送带CABBAGE_PULT，真实Cabbage命中使Z26 HP 40000→39960（-40）；把Boss置为40HP后下一发真实Cabbage命中HP→1、BossState91/Defeated，real award→Won→AdventureFinished/Level1（`bossplay.log` **5/0**）。
- **尚未验证的是“无任何强制/辅助的自然玩家式全流程通关”**：walkthrough普通关用真实 `WinLevel()` 奖励入口加速，未逐关自然清完所有波次/操作；Boss满血40000的自然战斗只验证了第一发真实植物命中和最终真实击杀链，没有用真实植物从满血连续打到死的完整时长/平衡试验。不能把本报告表述成“所有关卡实战手感/平衡/全部特殊玩法已验收”。

## 1. 本轮发现并修复的P0：5-10 AwardScreen NEXT按钮目标为空

- 文件：`src/Level/LevelScene.cs` `ActivateAwardScreenNext`。
- 问题：`PersistLevelCompletion` 已正确把终局 profile 设为 `Level=1`、`AdventureFinished=true`、`_awardNextLevelId="1-1"`；但 NEXT handler 之后重新调用 `ResolveNextLevelId()`，它只读 `definition.NextLevel`（5-10按原版数据为**空**），所以 `nextLevelId=""`，既不 `StartupTransition.RequestBattle`，fallback也拿空目标；玩家点银向日葵Award的NEXT会卡在空目标（R137 smoke只调Persist，未暴露）。
- 修复：NEXT handler改用持久化后的 `_awardNextLevelId`（非空优先；正常关该字段就是NextLevel目标；终局是持久化设置的1-1）。保留原 `ResolveNextLevelId()` 回退。
- 修复后验证：
  - 全链walkthrough每关真实 `ActivateAwardScreenNext` handler（仅用既有 `_selfTest=true` 抑制切换场景，保留persist/next-logic）目标逐关等于下一关；5-10目标 `1-1`。
  - `R138BossPlayProbe`真实植物击杀终局后同样调用 handler → requested=true,target=`1-1`。

## 2. R138全链 walkthrough（新 `src/Dev/R138FinalWalkthroughProbe.cs/.tscn`）

日志：`work/w5-research/r138-final-acceptance/walk.log`（exit0，**103 pass/0 fail**，seed20261225）。

做法：
- 新建隔离profile `Level=1, Unlocks=[], AdventureFinished=false`；从1-1开始按数据索引逐关。
- 每关确认 `LevelSceneRoute.IsImplemented && capabilities.levelScene==true`；真实实例化 `LevelScene` 并注入该关id；真实走 `Intro→SkipIntro` / `Chooser→ConfirmChooser(可用池前Required张)`→Battle。
- 普通关调用真实 `LevelRuntime.WinLevel()` 真实奖励入口（非直接写profile/Won）；5-10 进入真实Boss战：真实战斗初始化生成Z26，`ApplyDamage(40000)` 走Boss伤害floor/BossComponent→BossDefeated→firstClear true→award；`LevelAwardAutoCollect=true`真实tick到收集/淡出→`CompleteLevel`→Phase Won。
- Phase Won后等真实 `_Process` 自动 `PersistLevelCompletion("won")`；核对真实磁盘profile：Level推进为下一关ordinal、奖励 `GetUnlockIds()`全部在 Unlocks、未提前AdventureFinished。
- 调真实 AwardScreen NEXT handler `ActivateAwardScreenNext`（`_selfTest=true`只避免真实场景切换）；核对 `_awardNextLevelRequested=true`、`_awardNextLevelId`等于下一关id（5-10=1-1）。
- 移除本关scene，使用同一真实profile继续下一关。

实测检查点：
| 进度 | profile.Level | AdventureFinished | Unlocks |
| --- | --- | --- | --- |
| 完成1-1..1-10（10/50） | 11 | false | 9 |
| 20/50 | 21 | false | 17 |
| 30/50 | 31 | false | 25 |
| 40/50 | 41 | false | 33 |
| 50/50（5-10完成） | **1** | **true** | **41** |

- 5-5：全链中正常 `Intro→Battle`（conveyor模式active、无chooser）；初始传送带 `cards=[]` 是M5已确认的原版空带设计（`startCountdownTicks=200`，非null/P0）；成功Won→Persist Level46→NEXT目标5-6。该全链不替代实际清怪；5-5首卡计时行为见既有R133 smoke。
- 5-10：全链输出 `cards=4`、bossHP=1/state91/defeated=True/first=True、profileLevel=1/finished=True、savedNext=[1-1]、NEXT target=[1-1]；随后用同一finished profile再实例化 `LevelScene` 1-1成功进入Intro（`phase=Intro id=1-1 finished=True level=1`）。
- 其他M4-M9：在这套全新profile真实升级/unlock链中全部50关成功进入Battle、Won、Persist、NEXT target；未遇到NullReference/异常/数据缺失，walk log除STARTUP errors=0外无ERROR/FAIL。未发现需要在本轮追加修复的M4-M9明显阻断项。

## 3. 5-10真实可玩性聚焦（新 `src/Dev/R138BossPlayProbe.cs/.tscn`）

日志：`work/w5-research/r138-final-acceptance/bossplay.log`（exit0，**5/0**，seed20261225）。
| 检查 | 实测 |
| --- | --- |
| 真实传送带取卡/免费放植物 | Battle初始4卡 `[CABBAGE_PULT,JALAPENO,CABBAGE_PULT,ICE_SHROOM]`；`SelectBattleCard(0)`成功；`TryPlantSelected(2,2)`在roof pot col2 row2生成真实P_33 handle18 X200 Y300；卡被消耗剩 `[JALAPENO,CABBAGE_PULT,ICE_SHROOM]`，不扣sun |
| 真实植物弹道伤害Boss | 不直接伤Boss，等待真实CABBAGE_PULT发射：`LEVEL lob hit id=1 type=CABBAGE damage=40 flags=BypassShield hitX=700 zX=700 row=2`；Boss HP **40000→39960**（-40），tick314，Boss State79 Idle，15盆+植物存活 |
| 真实植物击杀终局 | 将Boss置HP40；下一发真实 `LEVEL lob hit id=2 type=CABBAGE damage=40 ... zHealth=40`→Boss HP **1**、State**91**、BossDefeatedFlag true、firstClear true（projSeen=true，tick351）；非直接调用award |
| 真实奖励/持久化 | auto collect→Phase Won；ActiveAwardReward `SILVER_SUNFLOWER_TROPHY`；真实磁盘profile AdventureFinished=true、Level=1 |
| 终局NEXT | 修复后的真实handler→requested=true,target=`1-1` |

结合R137已提交的 `R137M10Probe` 11/0（Boss Enter→Idle、HP31000 mode1 BungeesEnter/State82→Drop83观察、HP19000 mode2 State85 RV→Idle、HP floors1/Defeated、award/Persist），Boss状态推进和攻防入口已验证；但**真实Boss技能对玩家造成的实际威胁/全40000HP自然战斗平衡仍未完整实测**（本probe只到真实第一发伤害+低血真实最后一发；不是整场自然战斗录屏）。

## 4. 本轮门禁（最终HEAD工作树+修复）
| 项 | 结果 |
| --- | --- |
| build | **0 errors** |
| Core full | **2027/0** |
| validate-data | exit0 levels50/actors82/zombies33/projectiles13/crossIssues0 |
| selftest LevelScene1-1 | **239/0** |
| golden save | **30/0** |
| CoordinateGate / LevelIdGate | PASS **214** / PASS **194** files |
| capability report | --check current（routed50、zombies25、components50、projectiles13） |
| git diff --check | exit0 |
| R138全链 walkthrough | **103/0**，fresh1-1→5-10→1-1 |
| R138 Boss真实植物伤害/击杀probe | **5/0** |

## 5. 改动/产物
- 生产修正仅 `src/Level/LevelScene.cs`（终局NEXT取持久化`_awardNextLevelId`）。
- 新验收工具：`src/Dev/R138FinalWalkthroughProbe.cs/.tscn`、`src/Dev/R138BossPlayProbe.cs/.tscn`。
- 验收日志：`work/w5-research/r138-final-acceptance/walk.log`、`bossplay.log`、各门禁日志。
- 无commit。

## 尚未验证/不能过度声称
- 未做无强制、逐关自然操作的50关通关；普通关walkthrough的胜利入口是真实`WinLevel()`+真实奖励/持久化，不是实际清完全部波次的操作录像。
- 未用真实植物从Boss满血40000连续打到死；仅真实证明 plant shot可伤Boss、下一真实shot能触发BossDie/结局，低血阶段校验真实击杀链。Boss难度/时长/技能平衡与所有技能逐项真实命中未验收。
- 未做实际非selfTest场景切换点击后的新场景重建（已验证正确1-1目标+同profile新1-1可boot）；未做真窗截图/音频/全动画验收。
- 未复测M4-M9每个小游戏/特殊关的完整自然玩法；只验证全50关可route/enter/Battle/奖励/持久化/下一关目标无阻断，未声称所有玩法细节都无bug。
