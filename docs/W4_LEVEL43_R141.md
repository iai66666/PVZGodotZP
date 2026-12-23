# 4-3 v3 迁移 / r141 — 证据卡与自审

状态 self-audited，未独立验证；接在 f251732 后，工作区待commit。

## 数据（4-3.json）

- 由3-3 v3模板生成：terrain fog, rows6, playableRows0..5; fog leftColumn5, enabled true。
- poolRise.count=3 (level33：Board::SpawnZombiesFromPool aCount3)。
- 10 waves, firstCountdown1800, firstCountdownReplay1800, flags[9]。
- **修正 legacy 波次**（W4_EVIDENCE_RESOLUTION K）：index5无BALLOON (pMiss2/spend2)、index6有BALLOON (pMiss1/spend1)。legacy原为w5 forcedBALLOON/w6 none；这是源0x4092e0 + 公式重算的纠正。
- allowed: ZOMBIE, CONEHEAD_ZOMBIE, BALLOON_ZOMBIE；chooser required6，池27（含CACTUS+PLANTERN，不含BLOVER）；reward BLOVER；next4-4。
- no Dave；intro.houseLabel PLAYERS_BACKYARD；street types [Z_01,Z_02,Z_17]；background4.jpg offsetX -220；seedBankSlots6。
- lawn mowerEntryTicks550；readySetPlant1830；music fog_rigormormist loopOffsetSeconds 2.184127。

## 验证（lead实跑）

- 3-3模板 route test/count更新为34条路由（4-1..4-3,4-5）；capability report --write；Core全量1729→1731（新增World4Level43R141Tests 2）。
- validate-data exit0 LEVELS OK crossIssues0。
- R148真窗 800x600 pass14/0，1280x720 -Wide pass14/0，exit0。
  seed20261213 street: Z_01x6,Z_02x2,Z_11x1,Z_17x1; 10 wave/bla; BattleStart=9780（无Dave）；left5。
- 与4-1/4-2共用fog/池水/audio/街道ducky；BALLOON与BLOVER由w4-actor-blower-balloon当前工作区实现（同批验证）。

## 未证/未完成

- 4-3深度玩法（真实Balloon/Cactus/BLOWER互动）在角色探针R147验证，未与4-3关卡端到端完成；独立验证待后。
- 4-4未打开；Taco奖励基础设施已实现（f251732）但尚未迁4-4数据。
- [O] 1.0.0.1051的A/B/D-H still UNVERIFIED (W4_EVIDENCE_RESOLUTION §M)。
