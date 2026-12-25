# INDEPENDENT W5 FINAL — MECH / 流程 / 音频（R141）

> 验证者：fresh `w5-final-review-mech`（独立只读机制/流程/音频席，未参与 W5 制作）。Timeline `tree=tree-e9fc03cd373e4dd5`，最终验收 `task=w5-final-acceptance`。
> 项目 `D:\all\项目\PVZGodotZP`，HEAD `96ae9157792c5e5304fafc25bd549f13961c3e40`（96ae915）。开工 `git status --porcelain` 为空。本席只新增本文件；未改 production/test，未 commit。日志均在仓外 `D:\all\项目\DSH工作区\work\w5-research\ind-final-mech-r141\`。
> 用户范围：冒险 1-1..5-10 主线验收（重点 5-1..5-10 机制/流程/音频）；小游戏/生存/解谜不做；W5 replay deferred。5-1..5-3 各轮细项由既有独立轮覆盖，本席只重跑统一全链与 5-5..5-10 的 smoke。

## 0. 结论（先给 lead）

**PASS（已执行范围）— 未发现阻断主线的 FAIL。**

- **全链**：全新 `Level=1, Unlocks=[]` profile，自写日志目录 fresh 重跑 `R138FinalWalkthroughProbe`：exit0、**103 PASS / 0 FAIL**；5-1..5-10 每关真实 `LevelScene` route→Intro→Chooser(如需)→Battle→奖励→Won→磁盘 Persist→NEXT 目标均可走。5-10 后 disk profile `Level=1, AdventureFinished=True`、NEXT 目标 `1-1`，同 profile 重新实例化 1-1 能进 Intro。换新 seed `20261241` 重跑仍 **103/0**。
- **5-10 Boss 真实机制**：自写日志目录 fresh 重跑 `R138BossPlayProbe`：exit0、**5 PASS / 0 FAIL**（seed `20261225`；seed `20261241` 也 5/0）。真实传送带取卡→`TryPlantSelected(2,2)` 在屋顶盆种 Cabbage→真实 CABBAGE 弹命中 Z26，HP **40000→39960（-40）**；探针把 HP 强行置 40 后，下一发真实 Cabbage 命中 HP→1、State=91、BossDefeated、firstClear→自动奖励/档案。注意后两步是探针强制低血，不是满血自然整场。
- **门禁**：build 0 errors；Core fresh **2027/0**；validate-data exit0；1-1 selftest **239/0**；golden **30/0**；CoordinateGate **214 files PASS**；LevelIdGate **194 files PASS**；capability --check current；5-5..5-10 官方 smoke fresh 全部 exit0（9/10/8/9/5/11 pass，0 fail）。首跑 Core 有 2 条 fixture 瞬时 failure、立即重跑全过（见 §1 注）。

**限定（必须随结论引用）**：普通关 walkthrough 用真实 `WinLevel()` 当作胜利入口，未逐关自然清完波次；5-10 只做真弹第一发 + 低血真弹最后一击，未从 40000 满血用真实植物连续打到死，自然整场平衡/时长/所有 Boss 技能命中未验。这是“未证”，不是已见 FAIL；不把本报告写成自然完整战斗 PASS。

## 1. Fresh 门禁（本轮新日志）

下文日志名相对证据根目录 `D:\all\项目\DSH工作区\work\w5-research\ind-final-mech-r141\`。APPDATA/LOCALAPPDATA/TEMP 指向该目录下 `iso`，未动真实用户存档。

| 检查 | 本轮 fresh 实测 | 日志 |
| --- | --- | --- |
| `dotnet build PVZGodotZP.sln -v minimal` | exit0；**0 个错误**；269 个 warning（既有 nullable/未用变量等） | `build.log` |
| `dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --no-build -v minimal` 首次 | exit1；**失败 2 / 通过 2025 / 总 2027**；两条 Wave* 测试报 missing fixture `...\bin\Debug\net10.0\Fixtures\wave_composition_vectors.json` | `core.log` |
| 同命令立即重跑 | exit0；**通过 2027 / 失败 0 / 跳过 0** | `core_rerun.log` |
| `--validate-data` | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=13 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `validate.log` |
| `--scene=res://src/Scenes/LevelScene.tscn --level=1-1 --selftest` | exit0；**passes=239 failures=0** | `selftest.log` |
| `tools\save_golden\run-save-golden.ps1 -GodotBin ...` | exit0；**SUMMARY pass=30 fail=0**（既有 KNOWN-REJECT `2-5-whack-loot-r55` 仍作 known-reject 记录） | `golden.log` |
| `powershell -File tools\fidelity\CoordinateGate.ps1` | exit0；**PASS 214 files scanned** | `coordinate.log` |
| `powershell -File tools\fidelity\LevelIdGate.ps1` | exit0；**PASS 194 files scanned** | `levelid.log` |
| `dotnet run --project tools\capabilities\CapabilityReport.csproj -- --check` | exit0；`capability report is current` | `cap.log` |
| `git diff --check` | exit0，无输出 | 本轮命令 |

**首次 Core 2 FAIL 的定性**：两条失败均为 `Assert.True(File.Exists(fixturePath), "missing fixture: ...")`；检查时该 fixture 实际存在（14,172 bytes，源码 fixture 与 bin 下文件均在），测试代码只是 File.Exists 断言。随后不加 build 立即重跑即 2027/0，未再复现。最合理是并行 build/test 对 `bin\Debug\net10.0` 输出的瞬态竞争（未证实根因）；不当作产品失败，但如实保留两个 log。

## 2. R138 全链 fresh 重跑（不引用作者结果）

命令（APPDATA/LOCALAPPDATA/TEMP 隔离；`--headless --fixed-fps 60 --mute`）：
```
Godot_v4.8-stable_mono_win64_console.exe --headless --path D:\all\项目\PVZGodotZP --fixed-fps 60 --mute -- --scene=res://src/Dev/R138FinalWalkthroughProbe.tscn --out=<ev>\walk --seed=20261225
Godot_v4.8-stable_mono_win64_console.exe ... --scene=res://src/Dev/R138FinalWalkthroughProbe.tscn --out=<ev>\walk_alt --seed=20261241
```

- seed 20261225：exit0，`R138 SUMMARY pass=103 fail=0 levelsReached=True level=1 seed=20261225`（`walk.log`，耗时约 32.3s）。
- seed 20261241：exit0，`R138 SUMMARY pass=103 fail=0 levelsReached=True level=1 seed=20261241`（`walk_alt.log`）。
- 新 checkpoint（seed 20261225 walk.log）：`10/50 profileLevel=11 finished=False unlocks=9`；`20/50 21/False/17`；`30/50 31/False/25`；`40/50 41/False/33`；`50/50 profileLevel=1 finished=True unlocks=41`。
- 5-1..5-9：每关 `route→enter(Intro)→Battle→Won→Persist→next` PASS（chooser 关 `cards=9`；5-5 传送带 `cards=0`），`savedNext=5-2..5-10`。5-10 行：`cards=4 bossHP=1 state=91 defeated=True first=True phase=Won profileLevel=1 finished=True savedNext=[1-1] reward=trophy unlockOk=True`；`Award NEXT → 1-1 requested=True target=[1-1] expected=[1-1]`；同 finished profile 再实例化 1-1 为 `phase=Intro` PASS。
- 真磁盘 profile 读回（`walk\r138_fresh_profile.json`）：`Name=r138-walk, Level=1, AdventureFinished=True, UnlockCount=41`；包含 FLOWER_POT、KERNEL_PULT、COFFEE_BEAN、WATERING_CAN、GARLIC、UMBRELLA_LEAF、MARIGOLD、MELON_PULT 及既有解锁；不是只改内存值。
- 该日志无 `ERROR:` / `SCRIPT ERROR:`；WARNING=137 均为 reanim 无动画时 fallback `anim_all`（FinalWave 51、Rake 51、Coin_gold 30、Diamond 2、Coin_silver 1、Rain_circle 1、Rain_splash 1），fallback 后正常加载，无缺失资源 ERROR。

## 3. 5-10 Boss 真实可玩抽查 fresh（R138BossPlayProbe）

`--scene=res://src/Dev/R138BossPlayProbe.tscn --out=<ev>\bossplay --seed=20261225`；另 seed 20261241 写 `bossplay_alt` / `bossplay_alt.log`。

| 探针检查 | seed 20261225 | seed 20261241 |
| --- | --- | --- |
| 真传送带取卡 + 免费种盆 | picked=True planted=True plant=18 cardsAfter=[JALAPENO,CABBAGE_PULT,ICE_SHROOM] bossHP=40000 | 同左 |
| 真 Cabbage 弹伤 Boss | bossHP=39960 dmg=40 ticks=314 bossState=79 alivePlants=16 | bossHP=39960 dmg=40 ticks=156 bossState=78 alivePlants=16 |
| 置 HP40 后下一发真 Cabbage 击杀 | after=1 state=91 defeated=True projSeen=True ticks=351 first=True | after=1 state=91 defeated=True projSeen=True ticks=500 first=True |
| Won + 自动 Persist | phase=Won award=SILVER_SUNFLOWER_TROPHY finished=True level=1 ticks=718 | 同左 ticks=720 |
| Award NEXT | nextOk=True requested=True target=[1-1] | 同左 |

两次均 exit0、`R138P SUMMARY pass=5 fail=0`。`bossplay\r138_bossplay_profile.json` 读回：`Name=r138-bossplay, Level=1, AdventureFinished=True, UnlockCount=50`。

这证明：真实传送带取卡、免费放屋顶盆、真实 Cabbage 弹→Z26 伤害通道、下一发真实命中触发 HP floor→State91→BossDefeated→真实奖励→Won→磁盘 Persist→NEXT `1-1`。**没有证明**：满血自然整场、Stomp/Bungee/RV/Head/Spit 逐项真实命中玩家植物、重玩 credits note。最后一项按范围 deferred；其余见 §6。

## 4. 5-5..5-10 官方 smoke fresh（补充结构/机制）

全部由本席在新目录/新 profile 下重跑（`--headless --fixed-fps 60 --mute`，seed=20261225），不复用作者日志。

| probe | fresh 结果 | 关键覆盖 |
| --- | --- | --- |
| R133BungeeBlitzProbe（`m5.log`） | exit0；**9 pass / 0 fail** | 5-5 无 chooser、传送带首卡 tick200 CHOMPER、空带 counter199、wave9 5 direct Bungee、wave19 dropped/direct、final sky +200t 3 个 carrier |
| R134M6Probe（`m6.log`） | exit0；**10 pass / 0 fail** | 5-6 池 37 GARLIC、15 盆、6 卡、真实 GARLIC yucky、Z23 CATAPULT 篮球发射/reload |
| R135M7Probe（`m7.log`） | exit0；**8 pass / 0 fail** | 5-7 池 38 UMBRELLA_LEAF、30 波、伞 trigger/Reflect、Basketball/Bungee 交互 |
| R136M8Probe（`m8.log`） | exit0；**9 pass / 0 fail** | 5-8 池 39 MARIGOLD、GARGANTUAR 砸/半血投 IMP、MARIGOLD 产币 |
| R136M9Probe（`m9.log`） | exit0；**5 pass / 0 fail** | 5-9 池 40 MELON_PULT、30 波 note:finalNote；真实 MELON 直击80、邻行溅射26、rowdev2 不中 |
| R137M10Probe（`m10.log`） | exit0；**11 pass / 0 fail** | 5-10 Boss 初始化 40000HP、normal wave 抑制（waveIndex=0,countdown=1800）、mode1/2 传送带、状态机、击败/档案/NEXT |

## 5. 主线数据 / 流程 / 音频静态核对

- 10 关 `5-1..5-10` 均 schemaVersion 3、`capabilities.levelScene=true`、terrain roof；route 表 50/50（capability current；walkthrough catalog check 也断言 50 全 route）。奖励链：5-1 FLOWER_POT→5-2 KERNEL_PULT→5-3 COFFEE_BEAN→5-4 WATERING_CAN→5-5 GARLIC→5-6 UMBRELLA_LEAF→5-7 MARIGOLD→5-8 MELON_PULT→5-9 note:finalNote（不新增种子）→5-10 trophy SILVER_SUNFLOWER_TROPHY。nextLevel 链 5-2..5-10；5-10 `nextLevel=""`、`completion.finishesAdventure=true`、`boss.enabled=true`、`boss.suppressNormalWaves=true`。
- 结算代码核对（只读）：`src/Level/LevelScene.cs:3816-3890` `PersistLevelCompletion` 对 finalBoss 写 profile `Level=1, AdventureFinished=true`，取 `data.GetLevel(1).Id` 入 `_awardNextLevelId`；`ActivateAwardScreenNext`（3891-3925）先用 `_awardNextLevelId`，再回退 `ResolveNextLevelId()`。这与 fresh walk 每关 savedNext/NEXT target 一致。
- 音频：三组 fresh 日志开头均 `[AUDIO] AudioDirector ready busMusic=1(-5.2dB) busSfx=2(-3.1dB) click=True`。walkthrough 中 5-1..5-4、5-6..5-10 的 9 个 battle 选 `grazetheroof_layers`（`level layers ... scheme=1`，3 stems 目录含 drums/hihats/melody），5-5 选 `loonboon`（日志打印真实 `...\sounds\bgm\loonboon.ogg`），未见音频 missing/fail 警告。资源存在：`assets_local/generated/startup_slice/sounds/bgm/loonboon.ogg`、`sounds/bgm_layers_roof/{drums,hihats,melody}.ogg`；W5 新 cue `sounds/coffee.ogg`、`sounds/basketball.ogg` 存在，`src/Actors/FoleyCueTable.cs:216-217` 已登记 coffee/basketball。**只验证加载/选曲/注册，headless+--mute 未做听感或波形。**
- 5-10 当前数据 music.track 为 `grazetheroof`（fresh walk 亦见 5-10 battle music grazetheroof），未接源 FINAL_BOSS 独占曲；按 M10 已知 polish-debt 记 OBS，不阻断。

## 6. OBS（非阻断，不计 FAIL）/ 未证边界

1. **未做自然完整战斗**：普通关 walkthrough 是真实 `WinLevel()` 入口（非逐关清波）；5-10 只有真弹第一发与低血最后一发（探针直接 `ApplyDamage(39960)` 调到 40HP），未从 40000 自然打到死。不能据此声称平衡/时长/全部特殊技能自然验收。
2. **Boss 已知简化/debt**（W5_M10_R137 §未做）：Boss 只挂 row2 命中（未做 700 宽跨行 rect）；专属最终音乐、血条/进度 UI、专属多轨动画、烟雾/爆炸/trail 粒子、部分 Boss 音效未接；重玩 credits note 未 smoke（W5 replay deferred，不计）。
3. **M4..M9 已列 polish-debt**：未自然清完整波次；未做 800/1280 全量听看；umbrella_reflect 粒子/专属 Foley、melonimpact、MELONSPLASH、GARLIC grossout 贴图等未接，按用户门槛只记 OBS。
4. **能力文档/登记表文字陈旧（非游戏阻断，但建议 lead 另开 doc 清理轮）**：`docs/CURRENT_CAPABILITIES.md` 的 `roof_pool_fog_content` 行仍是 `pending`，说明还写“对应 LevelScene 运行时仍在迁移…Boss 运行时尚未接入，最终关的结局元数据不自动赋予执行资格”；`src/Data/GameData/capabilities.json:307-315` 同文。然而同一文档 routes 表是 50/50，本轮 probe/gates 均过。`--check current` 只表示生成物与 registry 一致，不代表这段旧文字仍正确；是文档/元数据不一致，不影响主线可玩。
5. **非阻断警告**：walkthrough WARNING 137 条均 `reanim ... no animations found, adding anim_all`；bossplay 1 条 Diamond 同类 + ObjectDB leak exit 警告；1-1 selftest 有 `[menu] missing texture .../images/victory_1_1.png` 及 ObjectDB leak（1-1 旧路径，非 W5 阻断）。
6. **其他未跑**：没有跑 5-1..5-4 的自然长局/旧 M1-M3 多分钟 probes（按最终验收主线收敛）；未做真实鼠标场景切换（R138 NEXT 是 handler+`_selfTest=true`，已核对代码真实分支调用 StartupTransition.RequestBattle；同 finished profile 直接实例化 1-1 成功）。

## 7. 证据索引（仓外，本轮新建）

根：`D:\all\项目\DSH工作区\work\w5-research\ind-final-mech-r141\`

- 门禁：`build.log`、`core.log`、`core_rerun.log`、`validate.log`、`selftest.log`、`golden.log`、`coordinate.log`、`levelid.log`、`cap.log`
- 全链：`walk.log`、`walk_alt.log`、`walk\r138_fresh_profile.json`、`walk_alt\r138_fresh_profile.json`
- Boss：`bossplay.log`、`bossplay_alt.log`、`bossplay\r138_bossplay_profile.json`、`bossplay_alt\r138_bossplay_profile.json`
- 5-5..5-10：`m5.log`..`m10.log` 及对应 `m5/`..`m10/` profiles

## 8. 只读声明 / 最终判定

本席只新增 `docs/INDEPENDENT_W5_FINAL_MECH_R141.md`；未改 production/test、未 commit；仓内其余 status 为空（`git diff --check` exit0）。日志与隔离 profile 全在仓外 work 目录。

**最终判定：PASS（主线机制/流程/音频已执行范围）；0 个阻断 FAIL。** 上述未证与 OBS 不应被转写为自然整场/全音频听感/全 Boss 技能已验收，也不足以按用户门槛判 FAIL。
