# 4-7 v3 迁移 / r141 — 证据卡与自审

状态 self-audited，未独立验证；接在 622733ab 后，工作区待commit。

## 数据（4-7.json）

- 3-7 v3模板：terrain fog rows6 playableRows0..5, **fog leftColumn4**（4-7..4-9）。
- poolRise.count=3；20 waves first1800 firstReplay1800，flags[9,19]；allowed ZOMBIE,CONEHEAD,BUCKETHEAD,JACK,DIGGER（BUCKET/JACK/DIGGER按legacy）。
- chooser6/30（含STARFRUIT，不含PUMPKIN）；reward PUMPKIN；next4-8。
- no Dave；houseLabel PLAYERS_BACKYARD；street types [Z_01,Z_02,Z_03,Z_16,Z_18]；background4.jpg offsetX-220；seedBankSlots6。
- lawn mower550；ready1830；music fog_rigormormist loopOffset2.184127。

## 验证（lead实跑）

- route count36→37；AdventureChain加入4-7停4-8；capability --write；Core1764→1766（新增World4Level47R141Tests2）。
- validate-data exit0；R154真窗800x600 14/0，1280x720 -Wide14/0。
- seed20261213 street：Z01x? count logged in R154 log；fog left4；BattleStart9780。
- PUMPKIN P_31已实现+R153 51/0×双窗同digest（该代理在迁移前自审）；4-7尚未端到端做PUMPKIN叠壳实鸡。

## 未证/未完成

- 4-7深度玩法端到端、独立review未做；4-8未打开；POGO_ZOMBIE与MAGNET_SHROOM尚待实现。
- [O] 1.0.0.1051部分UNVERIFIED；W4_EVIDENCE_RESOLUTION §M。
