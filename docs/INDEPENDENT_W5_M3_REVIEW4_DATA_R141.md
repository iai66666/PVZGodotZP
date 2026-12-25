# W5-M3 第四轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证者：fresh `w5-m3-review4-data`（只读数据 / 交互 / 预览席，未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review4`。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD=`621bdb6ee25feea9b82511f012f79ef0168b7b42`（`621bdb6`，W5-M3 第 3 轮复审全修 / R108）。开工与落盘前 `git status --short` 均为空；本席未改 production/test/data、未 commit；仓内只新增本文件（并行席的 REVIEW4 文档如稍后出现，非本席文件）。
> 范围：只验 **5-3 / 5-2 / 5-1 边界 / R108 近期改动**；**首通**范围；W5 finished-adventure replay 按 `WORLD5_SCOPE.md` §8#11 / R96 明确 **deferred**，不作 PASS/FAIL 依据；不重扫 4-1 之前或第四大关旧全量。
> 证据根=`D:\all\项目\DSH工作区`（下文未写全路径均相对此根）；原版对照=`work\pvz_research\_src\PvZ-Portable\src`（下称「源」，`Zombie.cpp` / `Board.cpp` / `Projectile.cpp` 在 `Lawn\`，`PvzpFoley.*` 在 `PvzpLib\`）；项目文件相对项目根。

## 0. 结论（先给 lead）

**PASS（W5-M3 第四轮数据 / 交互 / 预览席，审定 HEAD 621bdb6，首通范围）— 未发现新的产品级 FAIL（新 FAIL = 0）。**

- **fresh 官方探针本席实跑全部绿**：`R105W5M3Probe` 800×600 与 1280×720-Wide 各 **66 pass / 0 fail**；`R93W5M2Probe` 双窗各 **136 / 0**；`R49W5M1Probe` 双窗各 **144 / 0**、`VALUES` 各 **91 / 0** 同值。六跑均 `exit=0 timedOut=False`，无 FAIL 行；fresh solution build **0 warnings / 0 errors**（10.56 s）。
- **第三轮 DATA FAIL（W5-M3-R3-DATA-01：Z22 在场出生少 2 抽）已修**：本席用**新 seed**做 Z22 生命周期 StateHash 差分，on-board 出生恰消耗 **6 个原始 draws**（variant、groan、generic speed ×2、Rand(2)、最终 carrying speed），终速=raw #6 且 ∈.79..81，clip `anim_walk→anim_ladderwalk`；4/4 seed 与原始序列逐抽等值。R108 同时声称修掉的 MECH-01 / AUDIO-01 / VIS-01 也按本席数据/交互角度复核成立（视觉像素与听感归并行席）。
- **本轮换的新方法**（均仓外 scratch，不改主仓）：① `work\w5-m3-review4-data-r141\rngaudit` — 4 个此前三次 review 未用过的 seed（`0x4D410001..4`），对 Z22 **六条速度/clip 转换**逐条做「项目后 `StateHash` == 原始只抽 N 次后的 `StateHash`」差分，并核对速度值/动画名/cursor；② `work\w5-m3-review4-data-r141\dataaudit.ps1` — 直接按源 `Board.cpp:677-755` 公式独立重算 5-3 的 20 波 budgets（含 C++ `int(base*2.5f)` 截断）并复核 pool 链 / intro / 音乐 / 背景 / 街景。

| 第三轮 FAIL | R108 声称修法 | 本席复核 |
| --- | --- | --- |
| W5-M3-R3-DATA-01（高） | OnSpawn 恢复源顺序 4 speed + Rand2；R108 Core+probe | **PASS**：新 seed scratch：6 draws / 终速 raw#6 / hash==after6；fresh 真窗 `:476,:478`（§3、§5.1） |
| M3-R3-MECH-01（高） | carrying StopEating→StartWalkAnim 走 carrying 分支（1 draw、无 Rand2）；死亡同 | **PASS**：scratch B/D/E/F 4 seed 逐条 hash 等值；fresh `:254-256`（§3、§5.2） |
| M3-R3-AUDIO-01（高） | KERNEL→kernel_splat only；BUTTER→butter(+helmet cue)；表行 32/43；cue 表 + ogg | **PASS（数据/路由口径）**：源码行 779-823 ↔ 项目三处调用；fresh 真窗 `:254-256`；未听感（§5.3） |
| W5-M3-R3-VIS-01（低~中） | DrawButter 去重复 VisualRootOffset；探针改独立 world oracle | 本席只确认 fresh `:258` 的独立世界等式 actualWorld==expectedWorld，像素结论归并行 VISUAL 席（§5.4） |

## 1. 已读 / 范围 / 边界

- 已读：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` §2.0–2.5、§3.1–3.3、§6、§8（含 §8#11 finished-adventure replay deferred）；`docs\W5_M3_R105.md`、`W5_M3_R106.md`、`W5_M3_R107.md`、`W5_M3_R108.md`；`INDEPENDENT_W5_M3_REVIEW1_DATA_R141.md`、`REVIEW2_DATA_R141.md`、`REVIEW3_DATA_R141.md` 全文（并读 REVIEW3 MECH / VISUAL 的结论节）；`docs\W5_M2_R104.md`；`INDEPENDENT_W5_M2_REVIEW15/16/17_DATA_R141.md` 的结论/方法。
- 源：`Zombie.cpp` 142–302（Initialize）、1039–1067（LoadReanim）、4074–4109（UpdateLadder）、4404–4433（UpdateClimbingLadder）、4435–4700（UpdateActions/UpdatePlaying）、6625–6702（UpdateAnimSpeed）、6722–6822（StartEating/StartWalkAnim/StopEating）、6836–6902（CheckIfPreyCaught）、7607–7671（TakeShieldDamage）；`Board.cpp` 554–598（Flag/PutZombieInWave/PutInMissingZombies）、600–797（PickZombieWaves）；`Projectile.cpp` 779–843（PlayImpactSound/DoImpact）；`PvzpFoley.h/cpp` enum/表行；`Zombie.cpp:84–117` 的 value 定义。
- 项目（R108 diff 全读）：`git show HEAD -- src tests`；`WalkerComponent.cs`、`LadderComponent.cs`、`ActorSimulation.cs`（23–220、277–470）、`ArmorRules.cs`、`FoleyCueTable.cs`、`AudioDirector.cs` Cues、`LevelRuntime.Update.cs`（462–620）、`LevelRuntime.Advance.cs` SpawnPreviewActors、`Actor.cs` SyncButterOverlay；`actors.json` Z_22 与 "type": "ladder" 唯一性；5-1/5-2/5-3.json；`W5M3R108Tests.cs`；`R105W5M3Probe.cs` 新增断言；`Zombie_ladder.json` track 表（无 `anim_walk2`）。
- 边界：未重扫 4-1 之前 / W4；未验 5-4..5-10 的未实现内容；未验 finished-adventure replay；所有 Godot 探针 `--mute`，未做听感/录波；未做像素模板（视觉归并行席）；未自然打通 20 波/奖励。未跑 validate-data / golden / selftest / capability / CoordinateGate / LevelIdGate（不把未跑项写成 PASS）。本轮实跑了 fresh 官方探针六跑 + Core 全量 + R108 过滤测试 + 两个仓外 scratch。

## 2. fresh 官方双窗实跑（HEAD 621bdb6，本席实跑）

| 检查 | 结果 | 证据（相对 `D:\all\项目\DSH工作区`；SHA256 为整份 run.log） |
| --- | --- | --- |
| 官方 runner 内 Debug solution build | exit0；**0 warnings / 0 errors**；10.56 s（build.log 84 B，SHA256 `E4866F4D57CD781EB1FBC63FD1A2FFA536176588F95F75FCEC24ECB5593A3A30`） | `runs\w5r4data_m3_800\build.log` |
| `R105W5M3Probe` 800×600（默认 runner，fresh build） | exit0；**66 pass / 0 fail**；715 行；5 PNG；visible=800x600 | `runs\w5r4data_m3_800\run.log:555` SUMMARY，`:715` META；SHA256 `8B64C71971FAAFAE1C60AF55AEB712705A6DD0DE0ACF80FDDD8644E140629C4F` |
| `R105W5M3Probe` 1280×720-Wide（`-NoBuild -Wide`） | exit0；**66 pass / 0 fail**；715 行；5 PNG；`:32 WIDESCREEN attach root=LevelScene position=(133, 0) size=(800, 600) visible=(1066, 600)` | `runs\w5r4data_m3_1280\run.log:555`，`:715` META；SHA256 `DA9FE391816DCF35BE2DEA8180FA6E35C6DCDE7A5473B25F3807BD564BBA03FC` |
| `R93W5M2Probe` 5-2 800×600（locale-neutral 副本 `work\r142-chooser-rerun-r13data.ps1`，仅删 `--locale/--lang`，`-NoBuild`） | exit0；**136 pass / 0 fail**；3951 行；24 PNG | `runs\w5r4data_m2_800\run.log:3160` SUMMARY，`:3951` META；SHA256 `0C0E347A2BEC277C99B95BAE1761D551243FFD6A55FADEDF5149170F1FB9DDBF` |
| `R93W5M2Probe` 5-2 1280×720-Wide（同上，`-Wide`） | exit0；**136 pass / 0 fail**；3953 行；24 PNG | `runs\w5r4data_m2_1280\run.log:3168` SUMMARY，`:3953` META；SHA256 `4FD55621EBC17F7E64DBB8FECC51FE7E8DD4C5400CBF2DA3010905AEDC8FF9E1` |
| `R49W5M1Probe` 5-1 800×600（默认 runner，`-NoBuild`） | exit0；**144 pass / 0 fail**；VALUES **91/0**；3083 行；37 PNG | `runs\w5r4data_m1_800\run.log:536` VALUES，`:2414` SUMMARY，`:3083` META；SHA256 `5B680E304C47345A7060EBCA701CBA0FB3C93FCE441473700A4763BAA653F8F5` |
| `R49W5M1Probe` 5-1 1280×720-Wide（默认 runner，`-NoBuild -Wide`） | exit0；**144 pass / 0 fail**；VALUES **91/0**；3080 行；37 PNG | `runs\w5r4data_m1_1280\run.log:536` VALUES，`:2414` SUMMARY，`:3080` META；SHA256 `8B12E34B0062FB7D81B30F28DDE3FC217C3F45C0A42651EBD3FF8D0830024B21` |

六份 run.log 尾行均 `META exit=0 timedOut=False`；用 `^R105M3 (PASS|FAIL)` 与 `^R93M2 / ^R49` 统计均为 66 / 136 / 144 行且 0 FAIL。两窗 M3 逐条规范化后 **仅 1 行不同**（`window visible size | visible=800x600` vs `1066x600`）；其余 65 条数值逐字相同（含：475 行 ZIndex=9、480 placedAt=274、483 climb、478 spawnSpeed=0.7918842 afterDetachSpeed=0.25511795 等）。M2/M1 两窗只有本来就随窗口变化的可见尺寸/像素类断言不同（例如 window visible size、预览 body pixels 数），通过数相同。两窗 R49 VALUES 同值：`pass=91 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`。

复现命令（cwd `D:\all\项目\DSH工作区`）：

```powershell
pwsh -NoProfile -File work\r142-chooser-rerun.ps1              -Tag w5r4data_m3_800  -Locale en -Resolution 800x600  -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File work\r142-chooser-rerun.ps1              -Tag w5r4data_m3_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File work\r142-chooser-rerun-r13data.ps1      -Tag w5r4data_m2_800  -Locale en -Resolution 800x600  -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File work\r142-chooser-rerun-r13data.ps1      -Tag w5r4data_m2_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File work\r142-chooser-rerun.ps1              -Tag w5r4data_m1_800  -Locale en -Resolution 800x600  -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File work\r142-chooser-rerun.ps1              -Tag w5r4data_m1_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600
```

## 3. 新方法 A — Z22 速度/clip 转换的生命周期 RNG 差分（仓外 scratch，4 个新 seed）

位置：`work\w5-m3-review4-data-r141\rngaudit\{Program.cs,rngaudit.csproj,rngaudit.out}`。只引用主仓 Built 的 `tests\PVZGodotZP.Core.Tests\bin\Debug\net10.0\PVZGodotZP.Core.dll`（先 `dotnet build` 该测试工程确保是 HEAD 产物）；夹具与 R108 Core 测试同形（`ActorCatalog.LoadEmbedded()` + `NullActorHost` + `ActorSimulation.Spawn(catalog, Z_22, handle, 330f, 100f, 0,0,true,host)`），但 seed 改用 **`0x4D410001..0x4D410004`**（三次 review / R108 测试未用过）。每条转换后不是只看 speed 范围，而是把 host 的 `Mt19937.StateHash()` 与独立 `new Mt19937(seed)` 只抽 N 次的状态逐一比较（`hashEq` = 与 source 期望的 raw draw 数完全一致）；并另用原始序列第 N 抽按同一公式预算速度/变体核对数值。

| # | scratch 场景（驱动方式） | 项目消耗 | 实测 draws | 源依据 | 4 seed 结果（全部达成） |
| --- | --- | --- | --- | --- | --- |
| A | on-board Z22 spawn（x=330,row0,isPreview=false） | variant `NextBelow(5)` + groan `NextBelow(101)` + generic speed #1 + generic speed #2 + `Rand(2)` + carrying speed #3（clip 不另抽） | **6** | Initialize 193/240 → LoadReanim 246-249/1061-1064 → StartWalkAnim 6760(Rand2)/6779 → switch 291-302 → StartWalkAnim 6760-6764；PickRandomSpeed 1209-1211 | 4/4 `hashEq(after6)=True`；speed==独立 raw#6 公式（seed 0x4D410001..4: `.7991611 / .79843116 / .79635584 / .79396385`，∈.79..81）；`LadderCarrying=True, WalkAnimation=anim_ladderwalk, WalkOverride=anim_ladderwalk, WalkHardCutPending=True` |
| B | carrying 吃非梯目标丢失：`Phase=Attacking; EatAnimTime=.42; EatAnimLastTime=.31` → `WalkerComponent.Tick` | carrying `PickRandomSpeed` 1 次，**无 Rand(2)** | **1** | CheckIfPreyCaught 6898-6901 → StopEating 6800-6822 → StartWalkAnim 6760-6764（phase 仍 CARRYING） | 4/4 `hashEq(after7)=True`；speed==raw#7 公式（同 seed：`.7954967 / .79230845 / .8030222 / .80345047`）；`Phase=Walking, anim=anim_ladderwalk, EatAnimTime=0, EatAnimLastTime=-1, carrying=True` |
| C | 破盾后（非 carrying）同类恢复：`LadderCarrying=false; WalkOverride=null; Phase=Attacking` → Tick | generic speed + `Rand(2)` | **2** | 同 StopEating → StartWalkAnim else 分支 6779-6796 | 4/4 `hashEq(after8)=True`；speed==raw#7 generic 公式（`.26847675 / .2461591 / .32115537 / .32415318`）；`anim=anim_walk, Phase=Walking` |
| D | 吃中死亡 StopEating：`WalkerComponent.RollStopEatingForDeath(z,host)` | carrying speed 1 次，无 Rand2 | **1** | BeginDeath→StopEating→StartWalkAnim(20) carrying | 4/4 `hashEq(after7)=True`；anim_ladderwalk；speed 同 B |
| E | 直接 `WalkerComponent.StartWalkAnim(z,host)`（carrying） | carrying speed 1 次 | **1** | 6754-6764 | 4/4 `hashEq(after7)=True`；anim_ladderwalk |
| F | Detach 后：`LadderCarrying=false; WalkOverride=null` → `StartWalkAnim` | generic speed + Rand2 | **2** | 6760、6779-6796 | 4/4 `hashEq(after8)=True`；anim_walk；speed 同 C |

说明/边界：scratch 另跑了 **离街 preview fixture**（同一 Spawn 但 `isPreview:true`，未传 `rollInitializeSpawnX/previewPosition`）：实测 6 draws（variant、groan、generic speed、`NextBelow(4)`、idle rate、idle start），speed ∈.23..37（例如 seed 1＝`.33510303`）、idle=anim_idle。该 fixture 只复核「preview 不做 carrying reroll、速度仍 generic 范围」；**真实街景路径**还会多 `RollInitializeX` 与 `PreviewPosition` 的网格/jitter 抽（`LevelRuntime.Advance.cs:371-471`），本席**没有**把它当作完整街景 RNG oracle。preview 在真窗的实测见 fresh `:95`（speed=.36497122）与 `:94`（Z_01x6+Z_02x2+Z_22x1=9）。

对 R108 静态链的逐行核对：`LadderComponent.OnSpawn`（98–112）现在只在 `IsPreview` 时立即 `BeginCarrying`，on-board 清 `LadderCarrying=false; WalkOverride=null`；`WalkerComponent.OnSpawn`（78–111）在此前提下 #1 generic（`ignoreLadderCarrying:false` 但 carrying 尚 false）、#2 generic、`RollWalkAnimation`（Z_22 walk.alternativeAnimation 为空：必抽 Rand(2)、始终 anim_walk；`Zombie_ladder.json` 确认无 anim_walk2 track）、随后 `BeginCarrying + StartWalkAnim`（`StartWalkAnim` 865–881：carrying 分支只设 clip/rate/cursor 并 return，不进 Rand2）。另外 grep `actors.json` 的 `"type": "ladder"` 仅 Z_22 一条，其它关卡（5-1/5-2 及 4-x）不触这个新增分支。

## 4. 新方法 B — 5-3 数据/波次独立重算（`dataaudit.ps1`，20/20 PASS）

位置：`work\w5-m3-review4-data-r141\{dataaudit.ps1,dataaudit.out}`；输出 `SUMMARY good=20 bad=0`。脚本直接读 5-1/5-2/5-3.json，不调用项目测试/解释器：

- 结构：schemaVersion=3、index=43、area=5、sub=3、`capabilities.levelScene=true`；terrain roof/rows5/playableRows[0..4]；allowedZombies=[ZOMBIE,CONEHEAD_ZOMBIE,LADDER_ZOMBIE]。
- 卡池链：5-1=33、5-2=34、5-3=35；`pool[0..33] == 5-2.pool` 逐项等、`pool[34]=KERNEL_PULT`；5-3 pool 35 项唯一且**不含 COFFEE_BEAN**；`reward.seeds=[COFFEE_BEAN]`、`nextLevel=5-4`；mode chooser/capacity10/required6；5-1 含 CABBAGE_PULT 不含 FLOWER_POT（5-2 末位 FLOWER_POT）。
- 波次：mode points，count=20，budgets=20，firstCountdown=1800，firstCountdownReplay=1800，pointMultiplier=1，zombiePool=allowedZombies，flagWaves=[9,19]，flagWaveEvery=0。**逐波按源公式重算 0 mismatch**：`base = w/3+1`（整数）；旗波 `plain=min(base,8)`、`afterFlag = (int)(base*2.5f) - plain - 1`（C++ 向零截断：w19 为 17-7-1=9；w9 为 10-4-1=5）；非旗波 afterFlag=base；intro（LADDER_ZOMBIE）只在 w=10、w=19（源 Board.cpp:718–744 的 `aWave==mNumWaves/2 || final`）；w19 最后 `PutInMissingZombies`（Board.cpp:589–598）补 `CONEHEAD_ZOMBIE`（value 2）→ `9-4(LADDER)-2=3`；forced 列表逐项相等（w9=4×ZOMBIE+FLAG_ZOMBIE；w10=LADDER_ZOMBIE；w19=7×ZOMBIE+FLAG_ZOMBIE+LADDER_ZOMBIE）；每波 `spendBudget == pointsAfterMissing`。
- intro/呈现：durationTicks=8380、camera.keyframes=5、houseLabel.textKey=PLAYERS_ROOF、`intro.streetZombies.types=[Z_01,Z_02,Z_22]` capacity=10、intro.music=chooseyourseeds 且无 dave 字段；正片 music=grazetheroof loopOffset=3.999637188208617；background5.jpg offsetX=-220 offsetY=0；presentation seedBankSlots=6、background5；readySetPlant enabled durationTicks=1830；lawn mowerEntryTicks=550（roof pots 由 `FlowerPotRules.PreplacedRoofCells(index)` 函数按源 AddFlowerPots 计算，不在 JSON；fresh `:19` 断言 15 盆 cols0..2）。
- 路由：fresh `:20` `only 5-1+5-2+5-3 routed among5x;5-4..5-9 still not;5-10 cap false;5-1/5-2 unchanged caps | impl5=[5-1,5-2,5-3] impl54=False`；`docs\CURRENT_CAPABILITIES.md:19-20,82` 一致（可路由 1-1–5-3 共 43）。

（透明记录：初版脚本用 PowerShell `[int]` 对 17.5 做了银行家舍入得到 18，误报 w19；改用 `[math]::Truncate` 后 20/20 PASS。数据本身没有改动，本席未改仓内任何文件。）

## 5. R108 修复复验（数据 / 交互 / 预览角度）

### 5.1 Z22 在场出生 RNG（R3-DATA-01 已修）

旧问题：R107 的 `WalkerComponent.OnSpawn` 只 generic + carrying 两次 speed，缺源 LoadReanim→StartWalkAnim(0) 的第二次 generic 与 `Rand(2)`。HEAD 的链见 §3 静态核对；fresh 真窗 800/1280 的 `LEVEL actor spawned id=Z_22 handle=55 x=330.0 y=57.5 row=0 ai=True preview=False variant=False speed=0.7919 anim=anim_ladderwalk`（`:476`，两窗同值）；`:478` `spawnSpeed=0.7918842 afterDetachSpeed=0.25511795 placedAt=274`（两窗同值）。scratch A：4 个新 seed 下 `draws=6`、`hash==raw after6`、终速=raw#6 公式、clip=anim_ladderwalk；`:95` off-board preview 仍是单次 generic（speed=.36497122，∈.23..37）、`:94` 街景 9 只 = Z_01×6+Z_02×2+Z_22×1。R108 新增的 6 条 Core 测试本席 fresh 过滤跑 **6 passed / 0 failed**（`core-r108-tests.out`）。该 FAIL 已修。

### 5.2 carrying StopEating / 吃中死亡 / 进食转放梯（静态）

- `WalkerComponent.TickActions`（287–309）：`IsZombie && LadderCarrying` → `StartWalkAnim`（1 carry draw、clip anim_ladderwalk、无 Rand2；`:295`）而非旧 inline；`RollStopEatingForDeath`（758–780）同分支（`:764-774`）。
- 新加 `LadderComponent.Tick` placing 入口（168–190）：仅 `Phase==Attacking` 时先 `StartWalkAnim`（carrying → 1 draw）并清 `EatAnimTime=0/EatAnimLastTime=-1`，再置 `LadderPlacing=true; ComponentOwnsWalk=true; Phase=Walking; LadderPlacementTicks=50`；同一 tick 的 `WalkerComponent.Tick` 因 `ComponentOwnsWalk` 在 171–173 早退（ActorSimulation.cs:366–370 的组件循环顺序为 ladder 先 walker 后），所以不会二次进食/双抽。源侧对应 UpdateLadder 4079–4086：`StopEating()`（mIsEating 才进 StartWalkAnim(20)）→phase PLACING→PlayZombieReanim(placeladder,…24)。**限制：该「吃中才出现梯目标」分支本席没有动态演练**（`NullActorHost.TryGetPlantTarget` 非 virtual 恒 false，官方 M3 probe 也没有这条场景）；只做了源码逐行静态核对，未发现差异。不把它当新 FAIL。
- 动态部分（B/C/D/E/F）见 §3：R108 修的两条 StopEating 路径 4 seed 全 hash 等值（carrying=1 draw；非 carrying=2 draws 不变）；其它恢复路径没有被误改。

### 5.3 KERNEL / BUTTER 命中/落地 Foley（数据/路由口径）

源 `Projectile::PlayImpactSound` 779–823：KERNEL→`PlayFoley(FOLEY_KERNEL_SPLAT)` 且禁 helmet+splat；BUTTER→`PlayFoley(FOLEY_BUTTER)`、禁 generic splat、仍按 `mHelmType` 追加 PAIL→shield_hit / CONE|DIGGER|FOOTBALL→plastichit；targetless `DoImpact(nullptr)` 同表。表行来自 `PvzpFoley.cpp:65/76`：KERNEL_SPLAT pitch10 候选 kernelpult/kernelpult2，BUTTER pitch2 候选 butter.ogg；enum index 32/43（`PvzpFoley.h:82,93` 从 0 起计数）。项目：`ArmorRules.AppendProjectileImpactCues(list,helmet,projectileId)`（90–106）分支；`FoleyCueTable` 常量 96–98、spec 177–178、字典 187–189；`AudioDirector.Cues` 823–824；`LevelRuntime.Update.cs` 500（lob 命中）、525（ground）、613（straight）三处调用，其它投掷物落回 generic overload（不变）。fresh 真窗：`:254` 实击 Z_01（无 helmet）KERNEL `[kernel_splat]`、BUTTER `[butter]`；`:255` targetless helper 同；`:256` 显式矩阵 KERNEL none/cone/pail→仅 kernel_splat、BUTTER cone→[butter,plastichit]、pail→[butter,shield_hit]、generic cone→[plastichit,hit]；两窗相同。R108 Core 的 3 ogg 大小/SHA 断言在本席 fresh Core 过滤（6/6）内通过。
**证据限度**：真实窗口只观测到有目标的 lob 命中事件（`run.log:246,248` 两条 LEVEL lob hit，flags=BypassShield）；probe 的 ground 断言是 helper 级 `ProjectileImpactCuesFor`，不是一次真实落地事件。ground 分支的实际代码已在 `LevelRuntime.Update.cs:519-527` 读过（同一 `lob.ProjectileId` 传入），本席未观测到 live ground 事件。听感/音色不属本席。

### 5.4 Butter overlay（并行 VIS 项的数据侧确认）

fresh `:258`：`spritePos=(15,-8) overlayLocal=(-3.3816319,-10.034817) actualWorld=(666.9911,361.96518) trackWorld=(695.9911,397.96518) expectedWorld=(666.9911,361.96518)`（800 与 1280 同 world 值），即 `State+Sprite.Position+overlay.Position == anim_head1 的 world trackCenter-(29,36)`，独立于产品公式计算。52×49、Centered=false、ZIndex=0、counter>0 可见。R108 去掉重复 VisualRootOffset 的改动方向正确；**像素级是否对齐仍由并行 VISUAL 席以模板匹配为准**，本席不把它计为数据席 FAIL 或视觉 PASS。

### 5.5 Butter / 冻结 / Ladder 交互的 fresh 复验（本席实跑）

- `:25` ApplyButter gates（Bungee Diving 拒/AT_BOTTOM 400、CATAPULT 收、Vaulting 拒/Walking 收、bouncing POGO 拒/normal 400+alt0、Digger underground 拒/normal 收、Jack popping 拒/normal 收、flying balloon 拒）；`:26` DropHead 清 butter；`:27` 60 Steps 冻结 Jack/Digger/Newspaper/Dancer/Pogo/Balloon（Bungee AT_BOTTOM 30），counter 400-60/30；`:28` MowDown/ApplyBurn/PlayDeathAnim/DieWithLoot 清 butter；`:257` 实击 applied=400；`:261` 400t X 不动→0 后恢复移动、overlay 隐藏；`:258` 52×49 overlay。
- Ladder：`:24` Z22 body500 armor LADDER shield500/type3 components=[health,armor,ladder,walker] anim_ladderwalk/anim_walk/anim_placeladder12f targets=[WALL_NUT,TALL_NUT,PUMPKIN]；`:475` GridItem Z=9<ZombieBody 10；`:480` 实走→PLACING 50t→AddALadder cell(2,0)、shield 0、useCol2、climb；`:483` climb +0.8/tick→>=90、slow X-.5、Falling；`:489` 普通 Z01 爬梯；`:499` Z05 遇梯不跳改爬；`:511` Digger 忽略；`:519-520` 非梯目标 SUNFLOWER 仍吃 anim_laddereat、无梯；`:525` WALL_NUT 死清梯；`:533` LADDER shield 500→300→100→0 的 damage1/damage2、固定粒子位置 (361,477.5)=mPos+(31,80)；`:534-535` 破盾取消 carrying/无空梯；`:545` 多植物格内 WALL_NUT 死即清梯而 PUMPKIN/POT 仍在；`:551` 放置中目标消失：carrying 留、placing false、owns false、speed .80144215→.79607934（∈.79..81，新一次 carrying 抽）、anim_ladderwalk、无梯。

### 5.6 5-2 / 5-1 边界

fresh R93 双窗各 136/0（5-2 pool34、20 盆/20 波、R104 chooser 首屏均过）；R49 双窗各 144/0、VALUES 91/0 同值（5-1 pool33、10波、25盆、BUNGEE waves[5,9]、sky=2、award FLOWER_POT、savedLevel42、hasFlowerPot=True）。R108 的 diff 不包含 level 数据与 5-1/5-2 共用路径（新增的 ladder 分支只对 `Definition.Ladder != null` 生效，仅 Z_22）；与第三轮前一致，无回归迹象。

## 6. OBS / 未把疑点当 FAIL

1. **RemoveButter 到期完整副作用**（Balloon 螺旋桨 / Zombotany head rate / UpdateAnimSpeed / 重启 Jack/Digger 循环音）仍未新增完整回调（R108 §5 自认 OBS）。5-3 allowedZombies 只有 Z_01/Z_02/Z_22，非受影响家族；沿用 OBS，不计新 FAIL。
2. **吃中转放梯分支只静态**（§5.2）；`NullActorHost` 不能注入 ladder 植物目标，官方 probe 也无该场景。静态未见与源 UpdateLadder → StopEating → StartWalkAnim(20) → PLACING 的差异；不写成动态 PASS。
3. **ground KERNEL/BUTTER cue 仅 helper+静态**（§5.3）：fresh 日志没有 live ground 落地事件；实际 ground 分支已读代码，helper 矩阵通过。
4. **`CheckForBoardEdge` 的 R108 OBS 修正**（`ActorSimulation.cs:457-463` 加 `!actor.Immobilized`，对应源 UpdatePlaying 4649–4657 的 `!IsImmobilizied()` 包住）：静态对照一致，本席未另做动态 board-edge 场景。
5. 未做听感、像素模板、自然 20 波通关、奖励/存档真窗流程；这些不是本轮本席 PASS 的依据。

## 7. 未做 / 限制

- 只 fresh 跑官方 R105/R93/R49 双窗六跑 + `dotnet build` tests 工程 + Core 全量 + R108 过滤 + 两个仓外 scratch；**未跑** validate-data / golden / selftest / capability / CoordinateGate / LevelIdGate（不把作者或前轮数字当本席 PASS）；未重扫 4-1 前 / W4 全量；未验 5-4..5-10；未验 W5 finished replay。
- Core 全量（本席 fresh）：**1970 passed / 0 failed / 0 skipped**（15 s，`work\w5-m3-review4-data-r141\core-full-tests.out`，SHA256 `C40B8FDCE9D0F928DE25C48509B373F41BF8D00553D13D01E57BDE9534FC6EE4`）；R108 过滤 6/0（310 ms，`core-r108-tests.out` SHA256 `3C337EA879CEA9984EC496ACEE103D77D81538C259BB1FDAB85143919937A22C`）。
- 只读边界：未改 production/test/data；未 commit；`git status --short` 开工与落盘前均为空（本席新增本文件后才出现本文件）。`git diff --stat` 为空。

## 8. 证据索引

| 主题 | 位置 / SHA256 |
| --- | --- |
| fresh R105 800 / 1280 | `runs\w5r4data_m3_800\run.log`（715 行，SHA `8B64C719…629C4F`）；`runs\w5r4data_m3_1280\run.log`（715 行，SHA `DA9FE391…BBA03FC`）；SUMMARY 均 `:555`；build `runs\w5r4data_m3_800\build.log`（84 B，`E4866F4D…B5593A3A30`，0 warn/0 err，10.56 s） |
| fresh R93 5-2 800 / 1280 | `runs\w5r4data_m2_800\run.log:3160`（SHA `0C0E347A…FB9DDBF`）；`runs\w5r4data_m2_1280\run.log:3168`（SHA `4FD55621…EDC8FF9E1`） |
| fresh R49 5-1 800 / 1280 | `runs\w5r4data_m1_800\run.log:536,2414`（SHA `5B680E30…53F8F5`）；`runs\w5r4data_m1_1280\run.log:536,2414`（SHA `8B12E34B…024B21`） |
| R108 出生/StopEating 源码链 | 源 `Zombie.cpp:193,240,246-249,1061-1064,291-302,6754-6822,6898-6901,1209-1211`；项目 `WalkerComponent.cs:70-111,287-309,758-780,865-881,904-920,954-970`；`LadderComponent.cs:98-121,168-190`；`ActorSimulation.cs:366-370`；`Zombie_ladder.json` 无 anim_walk2 |
| 新 seed RNG 差分 | `work\w5-m3-review4-data-r141\rngaudit\Program.cs`（SHA `CBE5A6DAEA9495B4262C8815022F402C0AF8BB3ED960DF25605EEEA55BC2D707`）；`rngaudit.out`（4610 B，SHA `C8CC6DFDAE7DDA3F63D9575938CE96D5E75B198824B136429A728893668952F2`）；`rngaudit.csproj` |
| 数据重算 | `work\w5-m3-review4-data-r141\dataaudit.ps1`（SHA `6413C47FDBAAB3E9F75FE23ECB0BBD46927799BE4B60F72E4724CD63460A2490`）；`dataaudit.out`（1158 B，SHA `D9ED53445A2773BF4D568DA005A48ED3E4D2E9FE19D5EBAC4BC5E5B6728BC15A`，`good=20 bad=0`） |
| Core 测试 | `work\w5-m3-review4-data-r141\core-full-tests.out`（1970/0，`C40B8FDC…4FC6EE4`）；`core-r108-tests.out`（6/0，`3C337EA8…937A22C`） |
| R108 音频路由 | 源 `Projectile.cpp:779-823`、`PvzpFoley.cpp:65,76`；项目 `ArmorRules.cs:86-106`、`FoleyCueTable.cs:93-98,174-190`、`AudioDirector.cs:823-824`、`LevelRuntime.Update.cs:497-501,519-526,607-614`；fresh `run.log:254-256`、`LEVEL lob hit…` at `:246,248` |
| Butter / Ladder / 5-3 数据 | fresh `run.log:16-20,24-28,94-95,173,235-236,246-258,261,475-481,483,489,499,511,519-520,525,533-535,545,551`（两窗同号同值，除窗口尺寸行）；`docs\CURRENT_CAPABILITIES.md:19-20,82` |

**最终判定：W5-M3 第四轮数据 / 交互 / 预览席，审定 HEAD 621bdb6，首通范围：PASS — 新 FAIL=0。** 官方双窗与 Core 全绿是真的，且本席用新 seed 的 StateHash 差分与独立 5-3 数据重算补了第三轮之后的两个新角度；本席没有发现可计为 FAIL 的遗漏。本结论只代表 DATA 席本轮，不代替 MECH / VISUAL 席，也不代替 FIDELITY_GATES §4 要求的后续连续洁净轮次。未改 production/test/data、未 commit，仓内只新增本报告。
