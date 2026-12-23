# 4-8 v3 迁移 / r141 — 证据卡与自审

状态：self-audited，未独立验证。接 `59ab721` 后；4-7→4-8 属主路由。

## 数据（4-8.json）

- 3-8 v3 模板：terrain fog rows6 playable0..5，fog leftColumn4，poolRise.count=3；无 Dave。
- **10 waves**，firstCountdown1800，flagWaveIndices=[9]，pointMultiplier1，budgets base 1,1,1,2,2,2,3,3,3,4(flag)。
- allowed [`ZOMBIE`,`CONEHEAD_ZOMBIE`,`POGO_ZOMBIE`]。POGO 首现：`budgets[5].introZombie=POGO_ZOMBIE` + forced POGO（前5个budget无introPOGO）；flag wave budget9也含 POGO。
- 选卡 chooser required6，pool **31**（新含 PUMPKIN、STARFRUIT、SPLIT_PEA 等；不含新奖励 MAGNET_SHROOM）。reward `MAGNET_SHROOM`，next 4-9。
- houseLabel PLAYERS_BACKYARD；background4.jpg offsetX−220；street types [`Z_01`,`Z_02`,`Z_19`] capacity10（本关没有4-7那个强制DUCKY预览条目）；seedBankSlots6。
- lawn mower entry550；ready1830；music fog_rigormormist loopOffset2.184127；intro.durationTicks与4-7同为8380。

## 路由/验证（lead实跑）

- route count37→38；AdventureChain 加4-8 后停4-9；pending循环起点39；capability --write。
- Core **1792/0**（新增 `World4Level48R141Tests` 2条）。
- R157 真窗：**800x600 14/0**、**1280x720 wide 14/0**（seed20261213）。
  - `R157 LEVEL48 SUMMARY tag=r157_48_43 pass=14 fail=0 seed=20261213`
  - `R157 LEVEL48 SUMMARY tag=r157_48_169 pass=14 fail=0 seed=20261213`
  - 检查：v3 fog6 rows left4 poolRise3 10 waves first1800 flags[9] no Dave reward MAGNET；chooser6/31；budget5 intro POGO；Intro->Chooser->ReadySetPlant->Battle；Battle TimelineTick **9780** (=6000+550+1400+1830)，BattleTick0，cards6，waveCountdown1800；fog left columns 0..3=0/4..8>0（100tick）；water rows2/3。
- 4-7 R154 所写的 4-7→4-8 与 4-8→4-9 全部按路由更新；World3/4 fog legacy 样本改指39。

## 未证/未完成

- 4-8 的真实 POGO 首现波次端到端（波内生成/互动）没有完整打一轮；只核数据+关卡初始化。POGO 本体有 R155 29/0×2。
- 4-9、4-10 未迁移；独立三遍验证、全量集成门禁、release 未做。
- 1.0.0.1051 的 4-8 原版证据沿用 W4_EVIDENCE_RESOLUTION；[O] UNVERIFIED 仍照 §M。
