# 4-2 v3 迁移 / r141 — 证据卡与自审

状态 self-audited，未独立验证；lead 工作区（接在 commit 7e1c13c 后，未 commit）。

## 迁移（4-2.json）

- 由 3-2 v3 模板生成：terrain fog, rows6, playableRows0..5; fog leftColumn5, enabled true。
- poolRise.count=2 (level32 Board::SpawnZombiesFromPool aCount2)。
- 20 waves，firstCountdown1800，firstCountdownReplay1800，flags[9,19]。
- allowed: ZOMBIE, CONEHEAD_ZOMBIE, FOOTBALL_ZOMBIE, JACK_IN_THE_BOX_ZOMBIE；legacy 4-2 预算与源相符。
- chooser required6，池26（含SEA_SHROOM+PLANTERN，不含CACTUS），reward CACTUS，next4-3。
- **没有 Dave**（StartLevelIntro 778-789 无4-2对话；删除了3-2模板的dave/upgradeOffers，不能把它带进来）。
- intro.houseLabel PLAYERS_BACKYARD；street types [Z_01,Z_02,Z_08,Z_16]（type order; 4-2 allowed 全部）。
- background4.jpg offsetX-220, presentation同; lawn MowerEntryTicks550; readySetPlant1830 ticks。
- music fog_rigormormist loopOffsetSeconds 2.184127。
- 真实无Dave时间线：Intro6000 → Mower550 → FogShift1400 → Ready1830 → BattleStart **9780**；SteetPreview seed20261213: 11 actors（含额外Z_11 DUCKY_TUBE1），候选 Z01x5,Z02x3,Z08x1,Z16x1。

## 验证（lead 实跑）

- validate-data LEVELS OK crossIssues0。
- Core 全量 1677→1679（新增World4Level42R141Tests 2）；capability report --write后current。
- R145World4Level42Probe 真窗800x600和1280x720: pass14/0，exit0；R145 R145...validate phase transition。
- 与4-1共用：fog水行2/3、背景4、池水夜景、Ducky/col0原版规则、fog audio三层。

## 未证/未完成

- CACTUS 尚未实现（4-2 reward dataOnly，未出现在4-2 chooser；独立验收待CACTUS）。
- 深度玩法验收/独立验证未做；4-3未打开。
- 1.0.0.1051 的 A/B/D-H部分仍 UNVERIFIED（同 W4_EVIDENCE_RESOLUTION §M）。
