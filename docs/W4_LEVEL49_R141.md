# 4-9 v3 迁移 / r141 — 证据卡与自审

状态 self-audited，未独立验证。4-8之后，继续同一 fog 21世纪模板；本关直接安装此前核过的 `work/w4-research/4-9.v3.draft.json`。

## 数据（4-9.json）

- index39, schema3, terrain fog rows6 playable全部；fog leftColumn4，poolRise.count3；无 Dave。
- **20 waves**，firstCountdown1800，flagWaveIndices [9,19]，budgets count20，base组合与legacy4-9（points×1）一致。
- allowed [`ZOMBIE`,`CONEHEAD_ZOMBIE`,`BUCKETHEAD_ZOMBIE`,`BALLOON_ZOMBIE`,`POGO_ZOMBIE`]。
- chooser required6，pool **32**：加进上关奖励 MAGNET_SHROOM，保留 PUMPKIN/STARFRUIT/SPLIT_PEA等；不含本关 reward（注意不是植物）。
- reward: kind=`note`, noteId=`note4`, dropTexture `ZombieNoteSmall.png`, awardTitleKey `FOUND_NOTE`, noteBackgroundTexture `background2.jpg` (x−700,y−300,2800×1200), notePaperTexture `ZombieNote.png` (80,80), noteTextTexture `ZombieNote4.png` (102,117), fade black. nextLevel=`4-10`。
- intro street types [`Z_01`,`Z_02`,`Z_03`,`Z_17`,`Z_19`] capacity10；background4 offsetX−220；houseLabel PLAYERS_BACKYARD；seedBankSlots6；music fog_rigormormist loop2.184127；mower entry550；ready1830。

## 路由/验证（lead实跑）

- route count38→39；AdventureChain加入4-9→停4-10；pending循环起点→40；World3 pending samples→40；World4Fog legacy样本→4-10（v2仍无fog）；Capability `--write`。
- Core **1794/0**（新增 `World4Level49R141Tests` 2条）。
- R158真窗：**800x600 13/0**、**1280x720 wide 13/0** seed20261213。
  - `R158 LEVEL49 SUMMARY tag=r158_49_43 pass=13 fail=0`；`tag=r158_49_169 pass=13 fail=0`。
  - 断言：v3 fog6 left4 rise3、20waves flags[9,19]、无Dave、reward note4；allowed五类；street五类；chooser6/32；Intro→Chooser→Ready→Battle。Battle timings同4-7/4-8: TimelineTick9780、BattleTick0、cards6、waveCountdown1800；fog left4 after100tick颜色0,0,0,0,200,255...；水池行2/3。
- validate-data：LEVELS OK 50 levels crossIssues0；Coordinate/LevelId Gate PASS；1-1 selftest 239/0；capability check current。

## 未证/未完成

- 4-9的note4便条UI/一次拾取/过场，仅在数据层断言（沿用Taco/note此前通用设施）；本轮未做4-9胜利→note4→4-10的完整真窗E2E。
- 4-10 (Stormy Night) 尚未迁移；独立三遍验证/集成门禁/release未做。
- 4-9 原版依据：W4_EVIDENCE_RESOLUTION，[O] UNVERIFIED照 §M。
