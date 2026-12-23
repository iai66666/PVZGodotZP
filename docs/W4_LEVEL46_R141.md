# 4-6 v3 迁移 / r141 — 证据卡与自审

状态 self-audited，未独立验证；接在 32ac9ca 之后，工作区待commit。

## 数据（4-6.json）

- 由3-6 v3模板生成：terrain fog rows6, playableRows0..5, fog leftColumn5 enabled。
- poolRise.count=3；10 waves first1800 firstReplay1800，flags[9]。
- **修正legacy波次（K）**：index5无DIGGER (pMiss2/spend2; legacy旧为−2/0)；index6有DIGGER (pMiss−1/spend0; legacy旧为3/3)。
- allowed ZOMBIE, CONEHEAD_ZOMBIE, DIGGER_ZOMBIE；chooser required6 池29（含SPLIT_PEA+PLANTERN；不含STARFRUIT）；reward STARFRUIT；next4-7。
- no Dave；houseLabel PLAYERS_BACKYARD；street types [Z_01,Z_02,Z_18]；background4.jpg offsetX−220；seedBankSlots6。
- lawn mowerEntryTicks550；readySetPlant1830；music fog_rigormormist loopOffsetSeconds 2.184127。

## 验证（lead实跑）

- count36 routes（4-1..4-6全部 routed）；AdventureCompletion chain now ends 4-6→pending4-7；capability --write；Core1747→1749（新增2 tests）。
- validate-data exit0 LEVELS OK crossIssues0。
- R152真窗800x600 pass14/0；1280x720 -Wide pass14/0。seed20261213 street: Z01x5,Z02x3,Z11x1,Z18x1; 10 waves; BattleStart9780；left5。
- 角色SPLIT_PEA/STARFRUIT/DIGGER已实现+R151双窗32/0（commit32ac9ca）；与4-6端到端还只做数据/启动级。

## 未证/未完成

- 真实4-6 Wave6 DIGGER出现在关卡中的端到端尚待；角色探针与数据断言已过。
- 4-7未打开；PUMPKIN/POGO/MAGNET_SHROOM未实现。
- 独立三遍验证未做；[O] 部分 UNVERIFIED。
