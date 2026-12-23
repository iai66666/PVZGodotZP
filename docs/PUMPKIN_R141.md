# W4-CARD — PUMPKIN P_31 (r153)

- 对应 Timeline：`tree-cfd2d76d909797a1` / task=`w4-actor-pumpkin`。
- 工作目录：`D:\all\项目\PVZGodotZP`；baseline HEAD=`622733ab`（工作区交付，**未 git commit**）。
- 状态：**self-audited**（build 0 error；Core 1764/0 含新增 15；R153 真窗 4:3 51/0、16:9 51/0；validate-data crossIssues=0；1-1 selftest 239/0；capabilities current；两道静态门禁 PASS；save golden 30/0；R151/R147 旧探针回归 32/0、87/0）。三遍独立验证留给 lead（见 §7）。
- 证据卡：`work/w4-research/cards/PUMPKIN.md`（同内容浓缩）；研究底稿 `work/w4-research/cards/D_pumpkin_stack.md`、`docs/WORLD4_EVIDENCE_RESOLUTION.md` §5。

## 1. 原版证据（PvZ-Portable 1.0.0.1051 交叉；EN 1.0.0.1051 main.pak 资产）

| 原版函数 / 文件 | 行号 | 常量 / 分支 | 我们的映射 |
| --- | ---: | --- | --- |
| Plant.cpp PlantDefinition SEED_PUMPKINSHELL | 80 | cost125/recharge3000/SUBCLASS_NORMAL/launchRate0/REANIM_PUMPKIN | actors.json P_31 + plants.json；PlantPlacement data |
| Plant.cpp PlantInitialize generic | 150-151,162-198 | default mWidth=80/mHeight=80；body reanim draw RandRangeFloat(10,15)；mBlinkCountdown=400+Rand(400)；launchRate0→launchCounter0 | BodyRate initial 10/15；Blink initial 400+400；Core PlantRateRng path |
| Plant.cpp PUMPKINSHELL switch | 401-409 | mPlantHealth=4000；mWidth=120；`AssignRenderGroupToTrack("Pumpkin_back",1)` | PumpkinDefinition.BackTrack/BackRenderGroup；ActorSprite overlay |
| Plant.cpp CalcRenderOrder | 505-531；Plant.h 121-128 | `MakeRenderOrder(PLANT,row,anOrder*5−mX+800)`；LILYPAD0 NORMAL1 PUMPKIN2 FLYER3 CHERRYBOMB4 | PlantStackRules.PlantOrder/RenderOrderOffset；ActorSceneBridge.PumpkinR153.cs |
| Plant.cpp AnimatePumpkin | 3184-3203, 3455-3457 | hp < max/3 → IMAGE_REANIM_PUMPKIN_DAMAGE3；< 2/3 → IMAGE_REANIM_PUMPKIN_DAMAGE1；否则 clear（**从不用 DAMAGE2**）；无粒子/音效 | actors.json healthStages (damage3 1/3, damage1 2/3, track Pumpkin_front)；Core + R153 probe |
| Plant.cpp PlantDrawHeightOffset | 3615-3618 | PUMPKINSHELL `aHeightOffset += 15` | plantDrawHeightOffsetY 15 |
| Plant.cpp Plant::DrawShadow | 3810-3835, 3896-3900；Draw 3941,4005 | default (−3,51)；PUMPKIN aShadowOffsetY=46, aScale=1.4；Draw 传 height 15 → actor-root (−3,61) 1.4；StageIsNight 用 plantshadow2 | Shadow offsetX −3, offsetY 61, scale 1.4 |
| Plant.cpp Plant::Draw | 3965-4023 | （内 normal 存在 & 其 renderOrder≤壳体时）内植物先画壳 reanim 的 group 1 `Pumpkin_back` 再画本体；壳体自己 group0 只剩 front；空壳自己先 DrawRenderGroup(1) 再画 body；`mRenderOrder` 比较 | inner overlay ReanimPlayer（只显示 Pumpkin_back）；`ApplyPumpkinShellVisual` |
| Plant.cpp GetPlantRect | 5138-5158 | TALLNUT Rect(mX+10,mY,mWidth=80)；PUMPKIN Rect(mX,mY,mWidth−20=100)；else (mX+10,80−20=60) | ActorDefinition.PlantRect（P_24 10/80，P_31 0/100）→ PlantStackRules.RectSpan / TargetOverlap / CircleOverlapsPlant |
| Plant.cpp Plant::IsFlying | 5120-5123 | 仅 SEED_INSTANT_COFFEE | ActorDefinition.PlantFlying=true on P_36 COFFEE_BEAN；flying slot |
| Board.cpp GetPumpkinAt / GetPlantsOnLawn | 2139-2151, 2167-2234 | 遍历 mPlants；flying / under (FLOWERPOT,LILYPAD) / pumpkin (PUMPKINSHELL) / normal 四槽；NotOnGround 跳过；每槽取首个 | PlantStackRules.GetPlantsOnLawn(SlotOf) |
| Board.cpp GetTopPlantAt | 2236-2275 | EATING=pumpkin→normal→under；DIGGING=normal→under（无 pumpkin）；ANY/BUNGEE/CATAPULT=flying→normal→pumpkin→under；ZEN=flying→pumpkin→normal→under；ONLY_NORMAL/FLYING/PUMPKIN/UNDER | PlantStackRules.GetTopPlantAt + PlantPriority |
| Board.cpp CanPlantAt | 2716-2928（2801-2809, 2823-2829, 2839-2856, 2889-2911） | 水生三类(LILYPAD/TANGLEKELP/SEASHROOM): pool && 无 normal/under；aUnder=none 且非 CATTAIL 的 pool → NOT_ON_WATER（**PUMPKIN on normal CATTAIL 例外**）；pumpkin: hasNormal==CobCannon 拒、已有 pumpkin 拒、否则 OK（空壳内可再种 normal / 先壳后内）；普通 seed: 有 normal 拒（无 upgrades/FirstAid） | Core/PlantPlacementRules.CanPlant（纯）；LevelRuntime.Battle.CanPlantSeedAt / PlantingAdviceKeyForSelected；data: P_24/P_31 plantRect；P_48 blocksPumpkin；P_44 hostsPumpkinWithoutLilypad |
| Board.cpp SpecialPlantHitTest / MouseHitTestPlant | 4054-4078 / 4080-4134 | 先 SpecialPlantHitTest：PUMPKIN `dist(x,y,mX+40,mY+40) ∈ [minDist,50]`，有 normal → minDist=25 否则0，且 y>mY+25；然后 DIGGING_ORDER 的 normal→under；若该 top 是 LilyPad/FlowerPot 且 ONLY_PUMPKIN 存在 → false | LevelRuntime.Battle.FindShovelTarget；PlantStackRules.PumpkinSpecialHit |
| Zombie.cpp CanTargetPlant | 6350-6427 | TANGLEKELP 永远 false (6355)；!mInPool && pool square → false (6358)；DIGGER_TUNNELING 仅 NOTREADY POTATOMINE (6361-64)；IsSpiky → Garg/Redeye/Zamboni/pool/flowerpot (6366-74)；CHEW: top=EATING_ORDER，若 top≠plant 且 top 可 targeting → false (6408-15)；VAULT: top=ONLY_NORMAL_POSITION，同理 (6417-24) | PlantStackRules.CanTargetPlant(attackType) |
| Zombie.cpp FindPlantTarget | 6429-6448 | 同行；`GetRectOverlap(attackRect, plant.GetPlantRect()) >= 20`；按 mPlants 顺序第一个；无距离排序 | PlantStackRules.FindPlantTarget；ActorSceneBridge.TryGetPlantTarget(actor, attackType, out) |
| Zombie.cpp CheckIfPreyCaught / EatPlant | 6866-6891 / 7033-7132 | 每 4 tick 一口（chilled ×2）；`mPlantHealth -= DAMAGE_PER_EAT(4)`；mRecentlyEatenCountdown=50；≤0 → SOUND_GULP、Plant::Die；**不伤内部植物、无分摊** | 现有 WalkerComponent 4/4 管线 + 新目标选择；Core 1000-bite 单测 + R153 真窗 1000 口 |
| Zombie.cpp AnimateChewSound / AnimateChewEffect | 4863-4866 / 4901-4935 | 目标 WALLNUT/TALLNUT/PUMPKINSHELL → FOLEY_CHOMP_SOFT；PARTICLE_WALLNUT_EAT_SMALL **仅** WALLNUT/TALLNUT（pumpkin 无粒子）；EatenFlash=25 | actors.json chewFeedback {soundCue:chomp_soft, 无 particle} |
| Zombie.cpp UpdateZombiePolevaulter / Dolphin | 1712-1750, 1851-1899 | VAULT 查询；0.6..0.7 / 0.30 重新 FindPlantTarget(VAULT) → TALLNUT 才 bonk | WalkerComponent/DolphinRiderComponent 改用 3-arg VAULT 查询 |

- 版本/二进制：EN 1.0.0.1051 `main.pak` sha256 `437ac2f28f26a40b957360d6a78f4c7c6d29dbbb210c4ddc58156b04d99fbb35`；
  `compiled/reanim/Pumpkin.reanim.compiled` sha256 `4ab6de9ee9df7dd6805c5e80e3b8f0246577e3888397a78e0a3a8c1a5a7e2482`（494 bytes compressed / 3697 uncompressed，schemaHash 3012801728，fps=12，timelineFrames=21，trackCount=3）。
- 反编译/源码：`work/pvz_research/_src/PvZ-Portable/src/Lawn/{Board,Plant,Zombie}.cpp`（工作区 `D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`）；原版 EN 资产 `work/pvz_research/rebuild/r6_en/...`。
- 截图/日志：`D:\all\项目\DSH工作区\work\r153-probe-43.log`、`r153-probe-169.log`、`...\work\w4-research\r153-pumpkin-probe\r153_43_*.png` / `r153_169_*.png`。

## 2. 植吧 / 轨道读本 / wiki 对照

| 检索词 | 来源 | 原文/结论 | 是否被源码证实 |
| --- | --- | --- | --- |
| 南瓜、南瓜头、高坚果 | `work/pvz_research/tieba_track_reading.txt`（PDF 提取 2049 行） | 0 命中『南瓜』、0 命中『高坚果』（该读本是轨道/无尽理论，不覆盖南瓜叠壳） | 不适用；不以 wiki 反推源码 |
| 南瓜头 叠种 保护 内部植物 | 百度百科 南瓜头 `https://baike.baidu.com/item/南瓜头/13001266` | “可以叠种在其他植物上，保护里边的植物被僵尸啃食”；“耐久度和坚果墙一样” | 概念一致；数值以 Plant.cpp 4000 为准 |
| Pumpkin PvZ wiki | fandom `https://plantsvszombies.fandom.com/wiki/Pumpkin_(PvZ)` | “zombies will have to eat the outside Pumpkin before eating …”；同页列举不可保护 Sea-shroom/Tangle Kelp/Grave Buster/Cob Cannon 等 | 前半证实；**Tangle Kelp 说法与源码冲突**：源码 2823-2829 只在缺 LilyPad 时拒 PUMPKIN；有 LilyPad 的 TangleKelp 格可通过（且见 §3 组合可达性说明）——以源码为准 |
| 南瓜/高坚果 铲子 边缘 | fandom / 百度百科/贴吧 | 未找到直接讨论 `SpecialPlantHitTest` 25/50 边缘的句段（[W]=0） | 仅源码 Board 4054-4078；未用外部资料当证据 |
| PvZ2 南瓜头 | moegirl `https://moegirl.uk/植物大战僵尸2:南瓜头` | “拥有对秒杀伤害的抗性…抵挡此次伤害” | PvZ2 机制，**不适用 PvZ1**（PvZ1 爆炸逐一判 Rect，壳/内各自可能死） |

## 3. 冷门特性核对（原版有/没有）

| 项目 | 原版 | 证据 | 实现/测试 |
| --- | --- | --- | --- |
| 壳优先被啃；1 口 4 HP / 4 tick；4000HP=1000 口=3996 tick 跨度 | 有 | Zombie 70-71, 6866-6891, 7106-7107, 7116-7123 | Core RealChewPipeline 1000 bites/3996；R153 真窗 first=11 last=4007 battleTick=4011 |
| 啃壳不伤内植物、无分摊 | 有 | EatPlant 只改 thePlant（选中的 top） | Core 1000-bite WallNut=4000 全程；TallNut=8000 全程 |
| 壳死自然露出内植物（下一 tick FindPlantTarget 换 top；不需状态机） | 有 | FindPlantTarget / CHEW filter | Core 900 后 WallNut 4000→3996；R153 同步 |
| EATING_ORDER pumpkin→normal→under；DIGGING_ORDER normal→under（无 pumpkin） | 有 | Board 2249-2255 | Core GetTopPlantAt + probe 真实 chewed target / shovel target |
| VAULT 过滤只在有可 targeting 的 normal top 时排非 normal；**空壳时 VAULT 能返回壳本身**（Pole/Pogo 会跳过空壳） | 有 | CanTargetPlant 6417-6424；FindPlantTarget 6429 | Core VaultOrder 改正；R153 真 Z_05 0.6–0.7 bonk（壳内 TallNut → Vaulting→VaultBonkFalling） |
| TallNut 在壳里：啃壳在前，但 Pogo/Pole 的 VAULT 仍看到 TallNut 并 bonk | 有 | 同上 + Zombie 1757-1766 | Core CanTargetPlant VAULT；R153 real Z_05 bonk 断言（4000/8000 不变） |
| TANGLEKELP 永不是 CHEW/VAULT 目标（6355）；其 top 不可 targeting 时盖不住下面的 LilyPad（CHEW filter 只在 top 可 targeting 时过滤） | 有 | 6355/6408-6415 | Core TangleKelp 测试：有壳→壳；无壳→LilyPad 仍可被 targeting（源码怪特性） |
| Spikeweed 普通地面不可被咬（IsSpiky 白名单）；有壳只啃壳，壳死后不咬地刺直接走；地刺自己照打 | 有 | 6366-6374；Spikeweed Update 1282-1312 | Core Spikeweed 测试；R153：Z_01 啃壳期间 HP 被地刺扣、壳死 spike 300 仍活且非目标 |
| pool 格：!mInPool (含 Snorkel) 对任何植物不可 targeting | 有 | 6358-6359 | Core PoolSquare 测试 |
| DIGGER_TUNNELING 仅 NOTREADY POTATOMINE（不受壳过滤影响；其它植物被 6363 早退） | 有 | 6361-6364 | Core Digger 测试（壳+not-ready mine→mine；armed→null） |
| 壳 `GetPlantRect` x..x+100；TallNut x+10..x+90；普通 x+10..x+70；overlap >=20 | 有 | Plant 5141-5155；Zombie 6440 | Core TargetRect；R153 KillAllPlantsInRadius（r10 at mX+95 只命中壳；r20 中心命中壳+内 2 hits） |
| 铲子中心→normal（不吃壳）；壳边 dist∈[minDist,50], minDist25(有normal)，y>mY+25 → 壳；无 normal 时 minDist0 中心也命中壳 | 有 | Board 4062-4065 | Core SpecialPlantHitTest；R153 real SelectShovel/TryUseShovelAt 中心/边缘/空壳后 |
| 有 LilyPad/FlowerPot 且仅壳无 normal：top‑centre（y≤mY+25）不能铲 LilyPad（4111-4117） | 有 | Board 4111-4117 | R153：blocked null → 中心挖壳 → 同点可挖 LilyPad |
| 套 Cob Cannon 拒；已有南瓜不能第二个；先壳后内可；普通 seed 有 normal 拒 | 有 | Board 2841-2856, 2889-2911 | PlantPlacementRules matrix；R153 TryPlant：重复壳 false、normal 占用 cell false、先壳后内 true |
| 水：无 LilyPad 的 pool 上 pumpkin 拒（NOT_ON_WATER）；TANGLEKELP 可直接种 pool；TANGLEKELP 与 LILYPAD 在 2801-2809 互斥，正规种法不能叠出「LilyPad+TangleKelp」；`LilyPad + TangleKelp + (Pumpkin)` 状态存在时 pumpkin 允许（2823-2829 只看 aHasLilypad） | 有 | Board 2801-2829 | Core PlantPlacement matrix；R153：先 tangle 再 pumpkin fail、lily 后再 tangle fail、桥接构造 lily+tangle 后真 TryPlant pumpkin 成功；lily 单格可直接套壳 |
| 海蘑菇/睡莲/海带（requiresWater/isAquaticBase）在池外拒；套壳格（无 normal/under）仍可种水生 seed（(aNormal||aUnder) 才 NOT_HERE） | 有 | 2801-2809 | Core matrix（canAquatic+hasPumpkin only → true） |
| 壳与内植物被爆炸各自判定（不互相传递）；KillAllPlantsInRadius 逐 plant GetPlantRect | 有 | Board 9034-9049 | Core KillAllPlantsInRadius + R153 real host 调用 |
| 壳/内各自可被 Doom/Chili 的 KillAllPlantsNearDoom 同格逐个杀 | 有 | Plant 4279-4290 | 既有 KillPlantsInCellRequest |
| 壳 `AnimatePumpkin` 无 eaten 减速（AnimateNuts 才是低速） | 有 | Plant 3447-3458 | healthStages.eatenAnimationRateFps=0 |
| 南瓜无 anim_blink：DoBlink 仍 draw 400+Rand(400)（空 clips），不产生 overlay | 有 | DoBlink 3025-3050, AttachBlinkAnim TrackExists | Blink clips=[] clipRoll=0；bodyRate/blink RNG 测试仍过 |
| 壳影子 1.4 scale / offsetY 61（46+15）/ night p2；RENDER_ORDER_PUMPKIN | 有 | Plant 3896-3900, 3615-3618；505-531 | Core ShadowR41 更新 + R153 ShadowVisible；sorted child order probe |
| 内侧植物先画壳 back group，再画自己；壳体隐藏 own back（有内 normal），空壳画 back+front | 有 | Plant 3967-4023 | `ApplyPumpkinShellVisual` + ActorSprite.EnsurePumpkinBack；R153 overlay/隐藏/索引断言 |
| 补血/升级/Imitater/FirstAid/CobCannon 行为 | 无实现或不在范围 | CanPlantAt 2849-2854/2889-2911 等（port 现状） | 未建模；不声称已还原。P_48/P_36 只加 data flag |

## 4. 我们的实现映射

- 数据：`src/Data/GameData/actors.json` — P_31 dataOnly→implemented；components `health`+`pumpkin`；新 `pumpkin` block（backTrack/Pumpkin_back, frontTrack/Pumpkin_front, backRenderGroup 1, renderOrder 2）；`plantRect {left:0,width:100,height:80}`；`reanim` Pumpkin/anim_idle；`bodyRate` 10..15；`blink` clips=[]；`shadow` (-3,61) scale1.4；`healthStages` damage3(1/3, DAMAGE3), damage1(2/3, DAMAGE1)；`chewFeedback` chomp_soft 无粒子；`evidence`。P_24 plantRect {left:10,width:80}; P_48 placement.blocksPumpkin; P_44 placement.hostsPumpkinWithoutLilypad; P_36 plantFlying=true。
- 新 Core 规则：`src/Actors/PlantStackRules.cs`（PlantPriority/ZombiePlantAttackType/PlantStackSlot；PumpkinDefinition/PumpkinComponent；GetPlantsOnLawn / GetTopPlantAt / CanTargetPlant / FindPlantTarget / RectSpan / TargetOverlap / CircleOverlapsPlant / PumpkinSpecialHit / RenderOrderOffset）。`src/Core/PlantPlacementRules.cs`（CanPlant data matrix）。
- 接线：`ActorDefinitions.cs`（PumpkinDefinition?、PlantRectDefinition?、PlantFlying、PlantRect、placement.blocksPumpkin/hostsPumpkinWithoutLilypad）；`ActorCatalog.cs` KnownComponentTypes + 校验；`ComponentParameterRules.cs` `["pumpkin"]=Specs()`；`ActorComponentFactory.cs` `"pumpkin"=>new PumpkinComponent`；`IActorHost.cs` 3-arg `TryGetPlantTarget(actor,attackType,out)` default（旧 headless host PlantInstances 为空时回退 2-arg；有 Plants 则按 PlantStackRules）+ KillAllPlantsInRadius 用 `CircleOverlapsPlant`；`World4Actors.cs` JackExplosionRules overload。
- 场景：`Level/ActorSceneBridge.cs` TryGetPlantTarget(2-arg=CHEW / 3-arg) 改 PlantStackRules；SquishRequest 用 per-plant rect；snapshot `IsPumpkinPlant`；spawn 后调用 `SortPlantActorsBySourceRenderOrder`。`Level/ActorSceneBridge.PumpkinR153.cs`：在同层 Actor 子节点里按 `row*10000+302000+anOrder*5−mX+800` 稳定排序 plant actor，非 plant 子节点索引不动。
- 种/铲：`Level/LevelRuntime.Battle.cs` — CanPlantSeedAt 用 PlantPlacementRules；FindPlantsAtCell（under/pumpkin/normal slots，snapshot.IsPumpkinPlant/IsBasePlant）；PlantingAdviceKeyForSelected cattail 例外；FindShovelTarget 先 SpecialPlantHitTest(距心40,40) 再 DIGGING_ORDER；FindPlantSnapshotAt 顶=normal??pumpkin??under。
- 目标优先级：`WalkerComponent.cs` 走前先用 VAULT 查询决定 vault（0.6/0.7 TallNut recheck 用 VAULT）；`DolphinRiderComponent.cs` 两个 vault 查询用 3-arg VAULT 查询；其余 CHEW 调用仍两参数（默认 CHEW）。
- 表现：`Presentation/Actors/ActorSprite.cs`（`_pumpkinBack` / `EnsurePumpkinBack`：仅 Pumpkin_back 可见，插在 Body 前）；`Presentation/Actors/PlantZombieActors.PumpkinR153.cs`（`ApplyPumpkinShellVisual`：壳有内 normal 时 Body.HiddenTracks += Pumpkin_back；内 normal 的 overlay 每帧同步壳 Body 的 Cursor/Speed/Additive 并摆到壳 Sprite 的位置；无壳时隐藏）；`PlantZombieActors.cs` ApplyHealthStage 后调用。
- 资源：`assets_local/generated/startup_slice/reanim/textures/reanim/Pumpkin_damage1.png` / `Pumpkin_damage3.png` / `Pumpkin_damage2.png`（EN 原字节；DAMAGE2 未用但按原资产拷贝）；startup Pumpkin.json 未改（images map 无 damage 符号 → 复用 healthStages.imageFile RegisterImageAlias 通路，和 TallNut 一样）。manifest 未改（前轮同样不做）；`assets_local/*` 是 `.gitignore` 目录。
- 测试：`tests/PVZGodotZP.Core.Tests/W4PumpkinR153Tests.cs`（15 facts）；旧计数测试 30→31、shadows 41→42、shadowed plants 24→25、components 35→36、body-reanim 30→31；PUMPKIN dataOnly gate 示例改 MAGNET_SHROOM(P_32)（DataCrossValidatorTests/World3SeaShroomR120Tests/World3JalapenoR116Tests）；ShadowR41/ZombieR6 增 PUMPKIN source 期望；CapabilityReportTests actor count 30→31；capabilities --write。
- 真窗探针：`src/Dev/R153PumpkinProbe.cs` + `.tscn`（`--scene=res://src/Dev/R153PumpkinProbe.tscn --out=... --tag=... --wide=0/1`）。
- 未改：4-7.json 等任何 Level JSON、4-7 路由、其它 actor 的行为。

## 5. 完整表现清单

- 正常 idle：Pumpkin.json anim_idle 0..20（21f，fps12）；body rate 启动 RandRangeFloat(10,15)；无 head；无 `anim_blink`（DoBlink 仍抽 400+Rand(400)，零 clip）；无 shoot/walk/eat/death clip。
- 动画状态/过渡：无状态 clip；idle 一直循环。Health stage 归 `AnimatePumpkin`（每 sync 按当前 HP 选 override，不触及动画时间）；阈值严格小于：<1333 DAMAGE3、<2666 DAMAGE1、否则 clear；**DAMAGE2 原版从不选中**。
- 壳叠层绘制：内植物 Sprite 多一个仅 `Pumpkin_back` 可见的 ReanimPlayer（插在 Body 前，AutoAdvance=false、每 sync 从壳 Body 复制的 Cursor/Speed/Additive）；壳 Body 在存在内 normal 时、把 `Pumpkin_back` 从自身 HiddenTracks 隐藏；空壳则自己完整画 back+front；无内 normal 时内 side overlay 隐藏。
- 渲染顺序：Plant actor 兄弟节点按原公式排序（lilypad0 normal1 pumpkin2 flyer3；anOrder*5−mX+800）；同 X 时 normal 在 pumpkin 前；左列 renderOrder 高→后画；row 内同 ZIndex。R153 probe 逐对验证 child index 与 ZIndex；R153 也验 `PumpkinBack` overlay index < Body index。
- 阴影：offset (−3,61)=raw46+height15，scale 1.4；StageIsNight（4-1 Fog）选 plantshadow2.png；shadow node 随 body 可见。
- 音效：无自身 play 音。被啃时 chewFeedback → FOLEY_CHOMP_SOFT（chompsoft.ogg；RNG/pitch 同既有 chew cue 通路），**无 WALLNUT_EAT_SMALL 粒子**；壳死 SOUND_GULP（既有 Eaten lethal 路径）。PlantInitialize 没有额外音/粒子。AnimatePumpkin 无音。
- 其它：没有 planting 专属粒子（沿用通用 grass/`planting_particle` 路径）；光标 ghost/选卡预览/图鉴走既有 PlantActor/Reanimator 数据（Reward 4-7 的下发在 lead 的 4-7 数据/奖励范围，本轮不改）。
- 交互：见 §3 表（EATING/DIGGING/VAULT/CHEW；Spikeweed；TangleKelp；LilyPad；water；digger tunneling；爆炸；Pole vaulter bonk）。未实现旧角色 (Pogo/Magnet/CobCannon/Cattail 等) 只保留 data flag/规则字段。

## 6. 验证结果（实际执行，最终工作区）

| 检查 | 结果 | 证据 |
| --- | --- | --- |
| `dotnet build PVZGodotZP.csproj --nologo` | 0 errors（既有 warnings） | 本会话 |
| `dotnet test tests/PVZGodotZP.Core.Tests/PVZGodotZP.Core.Tests.csproj --nologo` | **1764 / 0**（1749 baseline + 新 15） | 本会话；新类 `W4PumpkinR153Tests` 15/15 |
| R153 真窗 4:3 800x600（visible 800x600） | **51 PASS / 0 FAIL**, exit0 | `work/r153-probe-43.log`；截图 `work/w4-research/r153-pumpkin-probe/r153_43_*.png` |
| R153 真窗 16:9 1280x720（visible 1066.667x600） | **51 PASS / 0 FAIL**, exit0 | `work/r153-probe-169.log`；截图 `.../r153_169_*.png` |
| 双窗 digest | 相同：`battleTick=4011 bites=1000 first=11 last=4007 wall=3996 pumpHp=0` | 两 log 的 `R153 DIGEST` 除 tag/wide 外逐字相同 |
| `godot --headless --path . -- --validate-data`（隔离 APPDATA；PVZ_STARTUP_ASSET_ROOT=startup_slice） | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 ... crossIssues=0` | `work/r153-validate-data.log` |
| 1-1 LevelScene selftest（headless，隔离 APPDATA） | **passes=239 failures=0**, exit0 | `work/r153-selftest.log` |
| `CapabilityReport --check` / `--write` | current；plants implemented 31 / dataOnly 18；zombies 17 | `docs/CURRENT_CAPABILITIES.{md,json}` |
| CoordinateGate.ps1 | PASS（181 files） | `work/r153-coordinate-gate.log` |
| LevelIdGate.ps1 | PASS（162 files） | `work/r153-levelid-gate.log` |
| save golden 30 文件 | **pass=30 fail=0** exit0（最终工作区重跑 39s） | `work/r153-save-golden-final.log`（另见 `r153-save-golden.log`） |
| R151 SplitStarDigger 真窗回归（4:3） | 32 PASS / 0 FAIL；digest 与 r151 原记录相同 | `work/r153-r151-regress.log` |
| R147 BloverBalloon 真窗回归（4:3） | 87 PASS / 0 FAIL | `work/r153-r147-regress.log` |

R153 真窗覆盖（每窗同一次运行，51 checks）：real window/visible；P_31 implemented 数据（HP4000/cost125/recharge3000/pumpkin comp/anim_idle/shadow/healthStages/blink/bodyRate）；4-1 real LevelScene/Fog+pool；注入真 battle cards+sun；real TryPlant Wall-nut→Pumpkin 成功且同格 2 植物/HP4000；重复 Pumpkin 拒绝且不扣阳光；Peashooter 不能进占 normal 格；先壳后内 Peashooter 成功；Tall-nut/Pumpkin；Spikeweed/Pumpkin；水：TangleKelp 直接池 OK、无 LilyPad 套壳拒、TangleKelp 后补 LilyPad 拒、LilyPad 上 TangleKelp 拒、LilyPad 单格 Pumpkin OK（两株）；bridge 构造 LilyPad+TangleKelp 后真 TryPlant Pumpkin 成功（3株）；plain water Pumpkin 拒；presentation Body/anim/shadow；内 side PumpkinBack overlay 可见/隐藏集/在 Body 前/同步 Cursor+Speed/壳隐藏 Pumpkin_back；兄弟顺序 normal<pumpkin 与 z 相同；空壳保留 back+front 且无 overlay；HP2666 无 override → 2665 DAMAGE1 → 1332 DAMAGE3；真 zombie bridge.TryGetPlantTarget：CHEW→pumpkin、VAULT→TallNut；截图；铲中心→内、边缘→壳；铲中心挖 Wall-nut→壳留；无 normal 时中心→空壳；LilyPad 顶point 被空壳挡→挖壳后允许 LilyPad；真 Z_01 啃壳 1000 口、每口 4、每口 4 tick、first=11,last=4007, 跨度 3996、期间 Wall-nut 4000→壳死后 3996；KillAllPlantsInRadius：r10 中心 mX+95 只 hit 壳（1），r20 中心 hit 2 且壳内都死；Spikeweed+壳：Z_01 CHEW target=壳、被地刺打 HP<270、壳死后地刺 300 仍活且 zombie 不再 Attacking/无 target；最终所有 live plant actor 同行 child order 符合 source offset。

自攻（新方法找 bug）：(1) 原版逐函数 diff 时发现 D 卡 VAULT 理解偏差：空壳时 VAULT 仍会返回壳（CanTargetPlant fallthrough）→ 修正 Core 断言并改成真实 Z_05 测试（0.6–0.7 bonk 而非空壳吃）；(2) pure rule 写完后用 4-arg/asset 测试再次计算 overlap 阈值，修正 239→231/230 的 overlap=11/19/20 边界向量；(3) 把 1000 口真实管线跑完之后，再把两者顺序（先壳/先内）互换并用两种 spawn 顺序跑 EatingOrder；(4) 用无 normal 的 LilyPad 顶 point (y=mY+20) 实测 shovel blocked 分支；(5) R151/R147 旧探针重新真窗回归（不只看 Core）。

## 7. 独立验证 / 未证

- 三遍独立验证：**未进行**（制作代理无权自宣）；本轮状态 self-audited，由 lead 走 3 fresh 独立复核。
- 本轮范围内未知/未证项：**0**。明确边界（不是未证，而是源版本/项目范围现状）：(a) Gargantuar/Redeye/Zamboni 的 IsSpiky 规则按源码保留（P_48 CobCannon、P_47 Spikerock、P_34 FlowerPot 为 dataOnly；`blocksPumpkin`/`hostsPumpkinWithoutLilypad` 仅是数据字段不声明其行为）；(b) `TangleKelp+LilyPad+Pumpkin` 在正规 CanPlantAt 下不可按顺序种出（2801-2809 互斥；D 卡未提到），我们用 bridge 构造状态验证规则，记录为源 quirk；(c) 未做 Pogo/Magnet 的 VAULT 消费端（后续 actor 工作；本轮只改 Walker/Dolphin 的 VAULT 查询并加 core 规则）；(d) `plantFlying` 只标在 P_36 COFFEE_BEAN（dataOnly），不声称咖啡豆行为实现；(e) 4-7 奖励 data / 4-8..4-10 池未改（lead 范围）。
- 没有 git commit；没有改 4-7.json 或任何 Level JSON；没有动用其它 actor 行为（除 Walker/Dolphin 的 VAULT 查询这处通用规则）。
