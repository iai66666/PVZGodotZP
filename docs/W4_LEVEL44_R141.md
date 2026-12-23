# 4-4 v3 迁移 / r141 — 证据卡与自审

状态 self-audited，未独立验证；接在 de0f15a 后，工作区待commit。

## 数据（4-4.json）

- 由3-4 v3模板生成：terrain fog, rows6, playableRows0..5; fog leftColumn5 enabled。
- poolRise.count=3；20 waves first1800 firstReplay1800，flags[9,19]（legacy 4-4 预算与源相符，分辨率 K 0 diff）。
- allowed: ZOMBIE, CONEHEAD_ZOMBIE, DOLPHIN_RIDER_ZOMBIE, BALLOON_ZOMBIE；seed chooser required6 池28（含BLOVER，不含SPLIT_PEA）；next4-5。
- **reward = {kind:"taco"}** 默认由TacoReward规则展开：EffectiveAwardAction=openStore/EffectiveAwardStoreIntro=601/FOUND_TACO/Taco.png@160/CONTINUE_BUTTON；有效seeds为空。
- no Dave；intro.houseLabel PLAYERS_BACKYARD；street types [Z_01,Z_02,Z_15,Z_17]；background4.jpg offsetX -220；seedBankSlots6。
- lawn mowerEntryTicks550；readySetPlant1830；music fog_rigormormist loopOffsetSeconds2.184127。
- 完成此关后：COIN_TACO→Award Taco→CONTINUE开商店601→603给1钻石（内部100）→关店→4-5；若离开后回Selector，同一flag仍会在启动时进601；防重放。

## 验证（lead实跑）

- route count从34→35，AdventureCompletion链补4-4→4-5后停4-6；capability report --write；Core1731→1733（新增World4Level44R141Tests 2）。
- validate-data exit0 LEVELS OK crossIssues0。
- R149真窗 800x600 pass14/0；1280x720 -Wide pass14/0，exit0。seed20261213 street: Z01x5,Z02x2,Z11x1,Z15x1,Z17x1; chooser28; BattleStart=9780；left5。
- Taco奖励基础已由w4-taco-reward prev commit f251732 实现、R141Taco55/0。**真实4-4→4-5端到端R150：lead复跑34/0**：真实4-4 final wave→COIN_TACO→Award→CONTINUE→store601→603→diamond+100→4-5 ScaryPotter→三阶段→SPLIT_PEA→Won，无重复钻石。

## 未证/未完成

- 4-4 final wave 掉COIN_TACO/奖励流程端到端已过（R150）；16:9真实4-4 Taco未双窗（基础与R149双窗过）。
- 深度独立验证未做；4-6未打开；SPLIT_PEA尚未实现（4-5奖励僅元数据）等。
- [O] 1.0.0.1051 部分仍 UNVERIFIED（W4_EVIDENCE_RESOLUTION §M）。
