# W4_EVIDENCE_RESOLUTION — 第四大关未证项证据落地（证据裁决版）

> 角色：w4-evidence-verifier（只读研究）。tree=`tree-cfd2d76d909797a1`；task=`w4-evidence-resolve`。
> 输出：本文件 + `work/w4-research/cards/`。未改任何项目代码、未 commit、未运行项目测试。
> 本文件追认/更正的底稿是 `work/w4-research/W4_SCOPE.md`（下称 SCOPE）；其 §7 的 12 条与本报告 A–L 的对应：A/B→§7.1，C/L→§7.2，D→§7.3，E→§7.4，F→§7.5，G→§7.6，H→§7.7，I→§7.10，J→§7.11，K→§7.9；§7.8 是逐 seed 组成（本轮不做），§7.12 是 web 存档。
> 证据等级：**[S]** PvZ-Portable 源码（d8be0dc，clean-room，非原版反编译）；**[O]** EN 1.0.0.1051 原版 exe 的本地静态证据（已有 Ghidra 反编译 / 静态表 / 解包资产；本轮新增反编译 0x43a900）；**[W]** 外部 wiki 仅作线索（只引用搜索到可见的句段/URL，未把整页当证据）。

## 0. 证据基础与版本口径（先读；这不是可有可无的免责声明）

- **[S] 的版本**：`work/pvz_research/_src/PvZ-Portable` 当前 `HEAD = d8be0dc0223d95e0758337a4bf2f091cc1441bfd`（2026-12-13），行号均按这份 checkout。
- **[S] 不是原版反编译**：PvZ-Portable README 第 9 行写它是 *community-driven C++20 reimplementation*；第 17 行“Clean-Room Implementation … has never reverse-engineered the original binary”；第 66 行说明主要按 **GOTY 1.2.0.1073** 设计测试，未列 1.0.0.1051。**所以 SCOPE 把 PvZ-Portable 称“原版代码/反编译”的口径要降级：本轮所有 [S] 行号是“可执行参照实现”，不是原版二进制证据。**
- **[O] 的锚点**：用户给的原版目录 `D:\all\Plants_Vs_Zombies_V1.0.0.1051_EN\PlantsVsZombies.exe`（1,885,896 B；PE FileVersion/ProductVersion=1.0.0.1051；SHA-256 `9397CA2D…BEE27D`）是 DRM 包裹的壳。已存在的公开本地研究链使用它的解包副本 `samples/popcapgame1_p1.exe`（3,007,800 B，SHA-256 `F5D947BBC9A9CD7A1ECB137890203DF5166F6CCB8A651E22F87E6BC83B43388A`；与 `wave-re/report.md` 一致），另有 CN 1.0.0.1051 解包 exe（SHA-256 `678016E4…04F7A`，静态表一致）。本轮复用这些 [O] 证据，并在系统 TEMP 下用 Ghidra 11.0.3 + JDK17 对 `samples/popcapgame1_p1.exe` 重建了分析工程（未写工作区项目目录）。
- **[O] 新增的直接反编译**：0x43a900 = 1.0.0.1051 `CutScene::StartLevelIntro`（与 [S] `CutScene.cpp:663-933` 可逐段对上：设置 201/1401/1501/801/1101/2500/3000 等 Dave 索引、mFogTime、mBossTime=4000、mCrazyDaveTime 等）。它证明 1.0.0.1051 也有 801/1101/2500 这些分支。本轮扫描过 1.0.0.1051 的 0xFA0/4000、0x1194/4500、0x7D0/2000 等常量并试解了一批候选，但**未能在该 exe 中定位并解释出 fog 清格循环 / Blover 计数写入**，因此 A/B 的精确数值在 [O] 上仍记 UNVERIFIED（见 §M）。
- 复核用的关键 [O] 产物：`work/pvz_research/_src/static_tables_1051.json`（waves[30..39]=`[10,20,10,20,20,10,20,10,20,20]`）；`work/pvz_research/wave-re/ghidra_decomp.txt`（PickZombieWaves 0x4092e0，见 §K）；`work/pvz_research/asset-pipeline/out/reanim_all/Hammer.json`（EN 1.0.0.1051 的 main.pak，sha256 `437ac2f2…fbb35`）。
- 本轮**没有**跑原版 exe、没有读原版内存、没有抽真机视频帧：因为无法在不写用户目录/不产生存档的前提下取得 4-5 截图。凡“需要实机才能确认”的，本文明确写 UNVERIFIED，不拿 [S] 冒充 [O]。

## 1. 给 lead 的裁决摘要（最重要的更正与结论）

1. **A（Plantern 形状）结论对，但“31 格”不能写成游戏内实际清格数。** [S] 的过滤是 `dx≤3,dy≤2, dx+dy≠5`（dx=x−c，dy=y−r，k=0 时），无裁剪的 7×5 减 4 角=**31**；但循环还夹 `x≥LeftFogColumn()`、`x≤8`、`y≤6`（雾网格是 9×7，第 7 行 y=6 只用 shape 不种植物）。**k=0 时实际能清到的最多分别是 4-1=15、4-2..4-6=20、4-7..4-9=25 个格**（最大点：c=6,r=2/3，4-7..4-9 时连 r=4 也算）。例如 4-2 (aLeft=5) 的 c=6,r=2 是 20 格、c=4,r=2 只有 13 格。**没有哪株 Plantern 在实际关卡里清到 31 格。** 另：当前百度百科/百科Fandom 的词条正文写的是“7×5 去掉四个角”，即与源码的 31 理论形一致；SCOPE 的“百科说 57/35”是旧说法，不应再作为“百科错”的论据。k = `(mFogOffset+50)/100`（向0取整）使整个清雾集合向左平移 k 列；`mFogOffset` 正常游玩=0，Blover 后才动（见 B）。
2. **B：`mFogBlownCountDown=4000` 是计数器 40 s（100 Hz）不错，但“雾被吹走 40 秒”是误读。** 4000 里只有前 2000 tick 是 offset 朝右拉开、且 `ClearFogAroundPlant` 的 `-40`（计数≥2000）在生效；**countdown<2000（Blover 后 20 s）时 `mFogOffset` 已按 `EASE_OUT` 从 aMax 回到 0，`UpdateFog` 改为 +1、Plantern 改为 −2**——视觉上雾开始回填，大多数雾在约 22–23 s 就回来了（与百度“驱雾 24 秒”接近，不是 30/40 秒）。所有对 `mFogBlownCountDown` 的写入只有 Blover=4000、InitLevel=200、生存 stage=2000、intro 的 200/--、CancelIntro=0、debug 键 B=2200、读档；**DrawFog/暂停/冻结不改它**（暂停时 Board::Update 在 UpdateGame 之前 return，所以计数暂停）。
3. **C/L（4-5 的“唯一樱桃炸弹卡”）是 SCOPE 最容易误导实现的一条：那颗卡在 adventure 4-5 根本不显示、也不可用。** [S] 的确 `GetNumSeedsInBank()==1`、packet[0]=CHERRYBOMB（1518-1522）。但 SeedBank 在 `StartLevelIntro` 被移到屏幕上方（`Y=-IMAGE_SEEDBANK->GetHeight()`，CutScene 666），**因为 `IsChallengeWithoutSeedBank()` 对 ScaryPotter 为 true，过场不会把它滑下来**（CutScene 996-999, 1161-1165）；`Challenge::Update` 只有在 `mSunMoney + CountSunBeingCollected() > 0` 时才让它下移（Challenge 1925-1935）。4-5 是 `mSunMoney=0`（Board 1367-1370；ScaryPotter 归在此）且三阶段 pot 里没有 SUN pot（只有 4-5 challenge 的后期 stage 才有），所以**整个 4-5 adventure 都看不到也点不到这颗卡**。铲子按钮是显示的（ShowShovel 没排 ScaryPotter → mShowShovel=true），但铲子点 pot 无效（`MouseHitTest` 的 pot 命中要求 `CURSOR_TYPE_NORMAL`；Code: Board 4254-4267）。**pot 用普通光标点击 → 锤子 Reanimation → 打开**。锤子动画层在 1.0.0.1051 EN 的 Hammer.reanim 里叫 **`anim_open_pot`**，不是 [S] `Challenge.cpp:3810` 写的 `anim_pot_open`（后者在该 EN 资产里不存在）；以 8 帧/12 fps 的层、按 40 的 rate 播 → 约 **20 ticks (0.2 s)**；这不是实机录像，是解包 reanim + 源码 rate 推导。
4. **K：legacy 4-1..4-9 的 budgets 全部字段我重算过：除 4-3/4-6 的 wave5/6 的 Balloon/Digger 登场错位外全部逐字段一致；4-1/4-2/4-4/4-7/4-8/4-9 全 10/20 波 0 差异。** 并且 **[O] 1.0.0.1051 的 PickZombieWaves 反编译（0x4092e0 内 412-436 行）亲自证实了 Balloon(0x10)/Digger(0x11) 是 `local_12c == 6`（第7波）或末波——与 [S] 一致，SCOPE 的“index5→6”修正是对的。** 但 `wave-re/report.md` 第 54 行的伪代码把它简化成“half”是漏写，不要拿那个伪代码反推。4-10 首轮无 Yeti 时：其余 ×3 预算算术与 legacy 一致，只需把 w10 的 Yeti 删掉（budget 12 而非 8）与 w19 的 Yeti 删掉（budget 8 而非 4）。
5. **I（intro/Dave）：** 4-1 的 801 是 `IsFirstTimeAdventureMode()` 且 level==31（= `IsAdventureMode() && !HasFinishedAdventure()`，LawnApp 2456-2459），**通关过一轮后重玩 4-1 不再有 801**；4-5 的 2500 与 4-10 的 1101 **只要求 IsAdventureMode，不要求 first-time → 每次重玩仍有**（CutScene 782-789）。4-1 重玩没有任何 Dave 对话。4-5 因为背景是 NIGHT，houseLabel 是 `PLAYERS_HOUSE`；fog 关（含 4-10）是 `PLAYERS_BACKYARD`（CutScene 880-887）。街道 preview 的 capacity 默认 **10**，只有 Stormy adventure 或 MiniBoss 是 **18** → **4-10（Stormy adventure）＝18，4-5＝10**（4-5 是 ScaryPotter，不是 MiniBoss）。**StageHasPool() 的关（4-1..4-4、4-6..4-10，含 4-10 Stormy 的 FOG 背景）还总会额外塞 1 只 DUCKY_TUBE preview**（CutScene 555-558）——它不在 allowed、不会真出，只在街道预览。Yeti 只在 StormyNight 才进 preview（CutScene 524-527）。
6. **D：** 吃顺位 `TOPPLANT_EATING_ORDER` = Pumpkin→normal→under（Board 2249-2252）；铲子点格 `TOPPLANT_DIGGING_ORDER` = normal→under，**没有 Pumpkin**（2253-2255），但点在壳的可见边缘时 `SpecialPlantHitTest` 会先命中壳（Board 4054-4078；有内部 normal 时要求离壳中心≥25）。咬伤每 4 tick 扣 4 HP（`DAMAGE_PER_EAT=TICKS_BETWEEN_EATS=4`，Zombie 70-71）；4000 HP 壳≈1000 口≈4000 tick。**Tangle Kelp 永远不可被咬（CanTargetPlant 6355）**；普通地面的 Spikeweed 普通僵尸也不咬（6366-6374，仅 Gargantuar/Zamboni/pool/flowerpot 例外）。所以南瓜壳套在它们上面时：普通僵尸只吃壳；壳没了 → Tangle Kelp 继续抓、Spikeweed 继续踩，都不能被吃。Tangle Kelp 上套南瓜需要底层 Lily Pad（CanPlantAt 2823-2829：没 LilyPad 且 normal!=CATTAIL、seed=PUMPKIN → NOT_ON_WATER）。Tall-nut 上套南瓜：吃壳在前，Tall-nut 在后；Pogo 的 `ATTACKTYPE_VAULT` 用 `TOPPLANT_ONLY_NORMAL_POSITION`（得到 Tall-nut）所以**有南瓜壳也照样 bonk**。
7. **E（Pogo vs 刺）：[S] 中没有 “Pogo 免地刺/落地才伤”的特判，也没有 SpikeBreak。** Spikeweed 通过 `FindTargetZombie(PRIMARY)`→`EffectedByDamage(1)` 选 Pogo（Pogo 不是 IsFlying），`DoRowAreaDamage(20, 33U)`，且 **`GetRectOverlap` 只看 X 重叠、完全不看 Y**（Board 9019-9023）→ Pogo 跳到空中照样被地刺打（只要 X 重叠）；Spikerock 在 stateCountdown 70、32 各打一次（Plant 1291-1296）→ 一次循环 2×20。Pogo 不损坏 Spikerock（只有 Zomboni/Catapult 会触发 `SpikeRockTakeDamage`，Plant 698-711）。Pogo 不会 vault Spikeweed（`IsSpiky()` 的 CanTargetPlant 只放行 Garg/Zamboni/pool/flowerpot），只是照跳并吃刺。
8. **F（Digger）：** 出土后 `IsWalkingBackwards()` 对 RISING/STUNNED/WALKING 返回 true（Zombie 5094-5106）→ `UpdateZombieWalking` 里 `mPosX += aSpeed`（4147-4154）→ **向右走、从背后吃植物**，不是向左进房子。mower：**不会触发**——tunneling rect 是 mPosX+50..78，pogo式镜像后 rising/walking rect 是 mPosX+42..70（mWidth=120；mZombieRect=50,0,28,115），而 ready mower 的 attack rect 是 −21..29；从 `mPosX<10` 起跑，永远没有 X 重叠（`GetRectOverlap` 只看 X），且它立刻向右远离（LawnMower.cpp 208-236, 419-422；Zombie 353-378, 8305-8323, 5094-5106）。冰：`CanBeChilled` 排除 TUNNELING/RISING/…（8047-8053）→ 隧道+出土全程不吃冰；**STUNNED 与 WALKING(WITHOUT_AXE) 不在排除表 → 可被冰，也能被冻**（HitIceTrap 8400-8427）。催眠：只有僵尸自己咬到 Hypno-shroom 才触发（AnimateChewSound 4838-4850→StartMindControlled 6991-6994）；隧道里 `CanTargetPlant` 只允许未就绪土豆雷（6361-6364），所以**只有已落地 WALKING 后才能被催眠**；被催眠后 `IsWalkingBackwards` 因 `mMindControlled` 直接 true（5083-5084）→ 向左走了，且 StartMindControlled 把 `mVelX=0.17`（4847）。
9. **G（Balloon）：** flags 表见 `GetDamageRangeFlags`（Plant 605-640）：Cactus PRIMARY=2（高空 only 飞行）、Cattail=11（含 flying）、Cherry/Jalapeno/Cob/Doom=127（含 flying）；**Squash=13、所有 lobbed=13 都是 ground+submerged+dog，不含 flying**（Squash 不能砸飞行气球）。飞行状态 `IsFlying()`=FLYING或POPPING（9582-9585）；`EffectedByDamage` 只对 `DAMAGES_FLYING` 放行（8175-8180）。**Ice-shroom 对飞行气球：ApplyChill(true) 成功（变蓝变慢，mChilledCounter=2000）→ 但 CanBeFrozen 因 IsFlying 返回 false → 不冻、不扣 20 血**（CanBeFrozen 8065-8086；HitIceTrap 8400-8427）。Cherry/Jalapeno/Doom/Cob 的 127 都能命中飞行，`ApplyBurn` 对 `IsFlying()` 直接进入 `PHASE_ZOMBIE_BURNED`、mPhaseCounter=300、DropLoot（8712-8730；300 tick 后 UpdateBurn DieWithLoot）。落水：`LandFlyer` 一旦 `mPlantRow[mRow]==PLANTROW_POOL` 就 `DieWithLoot()`，不管 flags（1647-1663）——fog 的 2/3 行是 pool，所以会被一戳即落水死。
10. **其它数值更正：** 4-5 并非“完全没有 waves”：InitZombieWaves 对 adventure 仍会跑、生成 20 个 budget（gZombieWaves[34]=20），只是 `Challenge::UpdateZombieSpawning` 对 ScaryPotter 直接 return true（2653-2670）永不使用、也不递减 zombie countdown。4-5 行高走 night 的 `row*100+80`（5 行正常+dirt 行）；fog 6 行走 `row*85+80`（LAWN_YMIN=80），x=`col*80+40`。
11. **J（Taco）不是装饰：** `AwardScreen` aLevel==35 显示 `[FOUND_TACO]/[TACO]/[TACO_DESCRIPTION]`+IMAGE_TACO（379-383，纯展示）；同时 `UpdatePlayerProfileForFinishingLevel` 只有在 `!HasFinishedAdventure() && mBoard->mLevel==34` 才 `mNeedsMagicTacoReward=1`（LawnApp 1323-1326）；下一次从 GameSelector 启动 level 35 时打开 StoreScreen `SetupForIntro(601)`（GameSelector 775-781）；到对话消息 603 时清 flag 并给 COIN_DIAMOND（StoreScreen 1110-1118）。所以 v3 除了显示 Taco，还要有“flag→进商店 601→给钻石”的承接（否则严格还原缺一块）。
12. **J（4-10 奖励路径）更正：** 4-10 首轮通关后 AwardScreen 看到的是 **aLevel=1 的银色向日葵奖杯**（LawnApp 1308-1317 把 mLevel 置 1，AwardScreen 403-407），**不是** SCOPE §2.0 说的 aLevel=41 → DrawAwardSeed(Cabbage)。**Cabbage-pult 奖励仍然存在，但由关卡内 `COIN_FINAL_SEED_PACKET` coin 发放**（Zombie::TrySpawnLevelAward level40 的 else 分支；Coin::GetFinalSeedPacketType→GetAwardSeedForLevel(40)=32；Coin::Draw 881-887 画成种子包）；4-4 同理有 in-level `COIN_TACO` + AwardScreen Taco 页 + magic taco 商店兑现（601→603→1 钻石）。

（下接逐项 A–L、§M 版本差异、§N 测试清单）

---

## 2. A — Plantern 清雾几何（31？35？57？）与 mFogOffset

**问题（SCOPE §7.1 / §4.1）**：路灯花到底清哪些格？百科 7×5/57 格是否可信？`aFogOffsetX=(mFogOffset+50)/100` 怎样改集合？

### [S] 源码（PvZ-Portable d8be0dc）

`Lawn/Board.cpp:7304-7354` `ClearFogAroundPlant(thePlant, theSize)`：
```cpp
7307  int aFogFadeOutSpeed = 6;
7308  if (mFogBlownCountDown > 0 && mFogBlownCountDown < 2000) aFogFadeOutSpeed = 2;
7312  else if (mFogBlownCountDown > 0) aFogFadeOutSpeed = 40;
7317  int aLeft = LeftFogColumn();
7318  int aFogOffsetX = (mFogOffset + 50) / 100;
7319  int aStartX = thePlant->mPlantCol - theSize - aFogOffsetX;
7320  int aEndX   = thePlant->mPlantCol + theSize - aFogOffsetX;
7321  aStartX = std::max(aStartX, aLeft);
7322  aEndX   = std::min(aEndX, MAX_GRID_SIZE_X - 1);
7324  int aStartY = thePlant->mRow - theSize;
7325  int aEndY   = thePlant->mRow + theSize;
7326  aStartY = std::max(aStartY, 0);
7327  aEndY   = std::min(aEndY, MAX_GRID_SIZE_Y);          // 6 → y 可取 6（雾的第7行）
7329  for (int x = aStartX; x <= aEndX; x++)
7331    for (int y = aStartY; y <= aEndY; y++) {
7333      int aDistX = abs(x + aFogOffsetX - thePlant->mPlantCol);
7334      int aDistY = abs(y - thePlant->mRow);
7335      if (theSize == 4) {
7337        if (aDistX > 3 || aDistY > 2) continue;
7341        if (aDistX + aDistY == 5) continue;   // 去掉 (|dx|,|dy|)=(3,2) 的四个角
7345      } else if (aDistX + aDistY > theSize) continue;   // size=1: 5 格十字
7351      mGridCelFog[x][y] = std::max(mGridCelFog[x][y] - aFogFadeOutSpeed, 0);
7352    }
```

`Lawn/Board.cpp:7356-7398` `UpdateFog()`：先按雾浓度 +speed 回填，再遍历所有非 dead、`!NotOnGround()` 的植物，`SEED_PLANTERN → ClearFogAroundPlant(p,4)`，`SEED_TORCHWOOD → ClearFogAroundPlant(p,1)`（7382-7397）。回填速度：`countdown≥2000` 时 +20、`0<countdown<2000` 时 +1、否则 +3（7362-7370），每格上限 `x==aLeft?200:255`（7377-7378）。**同一 tick 是先加后减；一株 Plantern 的格内净变化 = 回填速度 − 清雾速度（正常稳态 +3−6 = −3/帧，直到 0）。**

`LeftFogColumn()`（`Board.cpp:8773-8783`）：adventure 31→6；32..36→5；37..40→4；非 adventure 5；`GAMEMODE_CHALLENGE_AIR_RAID` 6。网格尺寸：`GameConstants.h:28-29` `MAX_GRID_SIZE_X=9, MAX_GRID_SIZE_Y=6`；`Board.h:151` 数组是 `mGridCelFog[9][6+1]`（y=0..6 共 7 行；y=6 只在 `DrawFog` 出现、`mGridCelLook[x][y % 6]` 复用 shape，`Board.cpp:7417`；`UpdateFog` 也把 y=6 算进 7375 的 `< MAX_GRID_SIZE_Y+1`）。

### 推导（把循环抄成集合）

记植物 `(c,r)`，`k = aFogOffsetX = (int)((mFogOffset+50)/100)`（C++ 正数截断=向下取整），`aLeft=LeftFogColumn()`。清到的格 `(x,y)` 恰为：

```text
x ∈ [0,8] ∩ [c−k−3, c−k+3] ∩ [aLeft, 8]
y ∈ [0,6] ∩ [r−2, r+2]
|x+k−c| ≤ 3 且 |y−r| ≤ 2 且 |x+k−c| + |y−r| ≠ 5
```

- **k=0、无裁剪（只把 y 当 0..6、不设 aLeft 下界）时**：7 列×5 行=35，减 `(|dx|,|dy|)=(3,2)` 的 4 个角 → **31**。这就是 SCOPE 的 31 的来源，本身正确。
- **实际游戏里永远有裁剪**：`aStartX=max(...,aLeft)`；并且右侧最多 x=8、y 最多 6。`aLeft≥4` 时，要得到完整 7 列需要 `c−k−3≥aLeft` 且 `c−k+3≤8` → 至少 c−k≥7 且 ≤5，不可能。因此**实际可清格数上限**（对 k=0 全 c、r 扫过）：

| 关（aLeft） | k=0 时实际最大清格数 | 取到的位置 (c,r) | c=6,r=2 时 | c=4,r=2 时 |
|---|---:|---|---:|---:|
| 4-1（6） | **15** | (6..8, 2..3) | 15 | 8 |
| 4-2..4-6（5） | **20** | (6..7, 2..3) | 20 | 13 |
| 4-7..4-9（4） | **25** | (6, 2..4) | 25 | 18 |
| （k=0..7 全扫） | 15 / 20 / 25 | 同左 | — | — |

（4-10 无雾 StageHasFog=false；4-5 背景 NIGHT、无雾。上表 4-2..4-6 的 aLeft=5 含 4-5 只为说明函数取值，4-5 实际不会调用 UpdateFog。）

- **k 的作用是让清格窗口左移**：`aDistX=|x+k−c|` → 有效中心是 `c−k`。`DrawFog` 把第 x 格画在 `x*80 + mFogOffset −15`（`Board.cpp:7419`）：`mFogOffset≈100k` 时，屏幕坐标 `(x+k)*80≈x*80+mFogOffset`，所以**这个左移正是让 Plantern 的洞跟着已经右移的雾层走**。
- `k` 的取值：`aMaxFogOffset = 1065 − aLeft*80` = 4-1 585、aLeft5 665、aLeft4 745（`Board.cpp:5664`、`1550`）；`(mFogOffset+50)/100` 在 0..aMax 上的分段：`0..49→0`，`50..149→1`，…，4-1 上到 6（585 时 6），另两组上到 7。
- 正常游戏开始后（intro 结束）`mFogOffset=0 → k=0`。Blover 时 offset 才会朝 aMax 冲（见 B），k 逐步变大，clear 窗口向左滑出（aLeft 下界会让它整段消失）。
- **另一个冷门点**：`UpdateFog` 的 `aFogMax = (x==aLeft ? 200 : 255)`，最左列最多 200，不是 255。`DrawFog` 还有 `x==8` 时额外 `+80` 再画一格（7439-7442）；`DrawFog` 的 aTime 用 `mMainCounter % 4500`（900 与 500 周期 lcm；7404-7406），motion=13+4 sin(aTime/900+phaseY)+8 sin(aTime/500+phaseX)（7421-7423），颜色/亮度使用 `mGridCelLook[x][y%6]`（不是常数）。

### [W] 外部证据（2026-12-23 搜索可见句段）

- 百度百科「路灯花」 https://baike.baidu.com/item/%E8%B7%AF%E7%81%AF%E8%8A%B1 （搜索摘录）：“开雾范围：以自身为中心，水平方向7格，竖直方向5格的矩形区域去除掉四个角。” → 这是 **31**，不是 57。另有 wapbaike 镜像 URL 同上。
- 中文 Fandom「植物灯」 https://pvz.fandom.com/zh/wiki/%E6%A4%8D%E7%89%A9%E7%81%AF 摘录：“五路七排去掉四个角落”。同样指 31 的未裁剪形。
- 未找到任何可信的一手来源支持“7×5=35 完整矩形”或“57 格”。SCOPE 的“百度百科写 57/7×5 矩形”已被当前页面摘录否定；如要保留历史说法请注日期。

### 结论

- **CONFIRMED（[S] 源码）**：灯花是 `|dx|≤3,|dy|≤2` 去 (`|dx|=3,|dy|=2`) 的 4 角；Torchwood 是 size=1 的 5 格十字。`aFogOffsetX` 会把集合整体左移 k 列；k 不只是“视觉上动一下”。
- **明确更正 SCOPE §4.1/§7.1**：“静止时是 31 个格”仅在**不裁剪**的抽象窗口成立；在当前地图里 **实际格数 ≤15（4-1）/20（4-2..4-6）/25（4-7..4-9）**，取决于列与行。写测试断言用完整 31 会永远失败（除非测纯函数并给它一个无裁剪的假网格）。
- **UNVERIFIED（[O] 1.0.0.1051）**：我未能在 1.0.0.1051 exe 里定位到同一循环（常量扫描没找到 1065/745/665/585 的整数/float 字面量；可能被编译器改写），因此**“1.0.0.1051 的灯花几何/偏移公式与这份参照实现完全一致”未经原版验证**。不能引用成“原版反编译已证实”。

### 对实现的具体要求（W4 浓雾）

1. 数据：`mGridCelFog[9][7]`、`mGridCelLook[9][6]`（0..19 随机，Board.cpp:122）。`UpdateFog` 只回填 x≥aLeft 的格，并且 y=0..6；`ClearFogAroundPlant` 也必须处理 y=6（否则 row5 的 Plantern 最下面一格清不到）。
2. 帧序必须是：先 `UpdateFog` 回填 → 再对所有活着的 Plantern(4)/Torchwood(1) 清 (Board.cpp:7372-7397) → 再 `DrawFog`。不要将清雾做成“永久可见的集合”。
3. 用 `(mFogOffset+50)/100` 的同一整数除法；在 countdown≥2000 时的 opacity 速度是 −40/+20，<2000 是 −2/+1，0 时 −6/+3；不要用一个固定“3 秒隐藏”布尔。
4. Plantern 只对活、OnGround 的生效；`NotOnGround()` 的植物（飞行/缠绕 kelp 等）跳过（7384-7387）。Torchwood 的十字也会清雾（7393-7396）——别只做 Plantern。
5. 最左雾列 cap=200；x=8 额外画一格；fog 层的 shape 用 `mGridCelLook[x][y%6]`，不要只用固定 alpha 矩形。

### 测试建议

- 纯函数表：给定 (aLeft,c,r,k) 产出坐标集合；覆盖 (4,4,2,0)→13 格、(5,4,2,0)→13、(6,4,2,0)→8、(4,6,2,0)→25、(5,6,2,0)→20、(6,6,2,0)→15；并断言 k=0、aLeft=0 时 31。
- 4-1 首关无 Plantern：不种任何灯，雾应随 intro 从 `mFogOffset=aMax(585)` 滑到 0（见 B），不能一开局就无雾；4-2 种一株 c=4,r=2 的 Plantern 应只清 13 格。
- 种下 Plantern 后连续数 tick：应看到每格先 +3（UpdateFog）再 −6（Clear），净 −3/tick，到 0 停；countdown≥2000 时净 −20/tick。
- k 边界：把 mFogOffset 设 49/50/149/150，确认 k 0→1→1→2 的步进；确认 clearing 中心左移。

---

## 3. B — Blover 的 `mFogBlownCountDown=4000`：单位、所有写入、真实可见时长

**问题（SCOPE §7.1 / §4.1）**：4000 是 40 秒还是 wiki 的 30 秒？哪里会改它？被 drawn/freeze 改吗？

### [S] 源码与全部出现点

**设置点（唯一正常游戏里 Blover 的写）**：`Lawn/Plant.cpp:4259-4277`
```cpp
4259 void Plant::BlowAwayFliers() {
4261   for (Zombie* aZombie : mBoard->mZombies) {
4263     if (aZombie->mDead) continue;
4265     if (!aZombie->IsDeadOrDying())
4268       if (aZombie->mZombiePhase == PHASE_BALLOON_FLYING) aZombie->mBlowingAway = true;
4272   }
4275   mApp->PlaySample(SOUND_BLOVER);
4276   mBoard->mFogBlownCountDown = 4000;   // 无条件；即使本关无雾 (4-10) 也写
4277 }
```
`DoSpecial()` 的 BLOVER 分支（4300-4307）先 `mState=STATE_DOINGSPECIAL; BlowAwayFliers();`。Blover 初始化（200-218）`mDoSpecialCountdown=50`（0.5 s）；`Plant::Update` 每 tick 递减，到 0 调 DoSpecial（2583-2590）。**即种下后 50 tick 才吹；被僵尸咬到也会把 countdown 清 0 提前 DoSpecial（Zombie::EatPlant 7079-7089 的 triggered）**。

**全部写入/递减（grep `mFogBlownCountDown`，当前 checkout）**：

| 行 | 写什么 | 何时 |
|---|---|---|
| Board.cpp:147 | =0 | 构造 |
| Board.cpp:1549 / 1550 | =200；mFogOffset=1065−LeftFog*80 | `Board::InitLevel`（StageHasFog）→ intro 用 |
| CutScene.cpp:1256 | 若 >200 → =200 | `AnimateBoard` 雾滚入开始时（1252 条件） |
| CutScene.cpp:1258 | -- | 同上，`cutsceneTime > aTimeFogRollIn` 后每 tick |
| CutScene.cpp:1011-1012 | =0；mFogOffset=0 | `CancelIntro()`（只用于非滚动/无 Dave 的 intro 直接取消） |
| Board.cpp:5701 | -- | `UpdateGame` 末尾（scene==PLAYING 且未 time-stop 才走到这一行） |
| Board.cpp:1298 | =FOG_BLOW_RETURN_TIME=2000 | `InitSurvivalStage()`（无尽/生存换 stage；adventure 4-x 不走） |
| Board.cpp:8433 | =2200 | debug 键 `B`（cheat key；不在正常玩法） |
| SaveGame.cpp:1611-1612 | 读/写两个字段 | `.v4` 存读档 |
| Plant.cpp:4276 | =4000 | Blover 唯一正常写入 |

**不是写入点**：`DrawFog`（7400-7446）只读 `mGridCelFog`/`mGridCelLook`，从不碰 countdown 或 `mFogOffset`；`DrawFog` 甚至不用 countdown。`Board::Update` 的暂停分支在 5740-5745 **先返回**（只调 `mChallenge->Update()`），所以暂停/冻结期间 `UpdateGame` 不跑 → countdown 与 fog offset 都冻结。`mTimeStopCounter>0` 时 5796-5797 也 return（不跑 UpdateGame）。**没有 draw/freezer 会改这个值。**

**单位=100 Hz**：`SexyAppFramework/SexyAppBase.cpp:218` `mFrameTime = 10;`（ms），主循环按 10 ms 帧 `DoUpdateFrames`（2041-2067 附近）；`mUpdateMultiplier` 默认 1。`Board::UpdateGame` 每 tick 末尾 `mFogBlownCountDown--`（5699-5702）。→ **4000 tick = 40.0 s**（不考虑 pause/time-stop；它们会延长现实时间但计数不变）。`UpdateFog`/`ClearFog` 里的 2000/4000 比较均同单位。注意 `mMainCounter` 与 `mFogBlownCountDown` 都在 UpdateGame 的 PLAYING 分支；进入 intro 时 UpdateGame 提前返回，intro 的递减由 CutScene 自己做。

### 雾的可见行为（不是“4000 tick 全部遮住”）

`Board.cpp:5662-5677`（每 tick，StageHasFog 且 countdown>0）：
```cpp
5664  float aMaxFogOffset = 1065.0f - LeftFogColumn() * 80.0f;
5665  if (gameScene == SCENE_LEVEL_INTRO)
5667    mFogOffset = PvzpAnimateCurveFloat(200, 0, countdown, aMax, 0, EASE_OUT);
5669  else if (countdown < 2000)
5671    mFogOffset = PvzpAnimateCurveFloat(2000, 0, countdown, aMax, 0, EASE_OUT);
5673  else if (mFogOffset < aMax)
5675    mFogOffset = PvzpAnimateCurveFloat(-5, aMax, mFogOffset * 1.1f, 0, aMax, LINEAR);
```
- `PvzpCurveInvQuad(t)=2t−t²`（EASE_OUT，`PvzpLib/PvzpCommon.cpp:250-253`；`PvzpCurveQuad=t²`）。→ countdown 从 2000 降到 0 的过程 `mFogOffset = aMax*(1−t)²`，`t=countdown/2000`。
- **时间线（4-1 aMax=585 为例）**：t=0（刚吹）countdown 4000；随后 offset 在几十 tick 内按 ×1.1+5 冲到 585（公式 5673-5675），即雾在 <1 s 内被“推”出屏右侧；一直保持 585，直到 countdown 到 1999（Blover 后 **20 s**）开始 EASE_OUT 回移；countdown=1000（20+10=30 s）时 offset=0.25aMax≈146（雾从左边露出很多）；countdown≈200（Blover 后 ~38 s）只有 aMax*(0.1)²≈6 px，几乎已回原位。**所以视觉上“吹走”约 20 s，之后 ~3 s 已基本回满**——工程上不要拿 4000 当“不可见时长”；wiki 的“24 秒”比“30 秒”更贴近这个行为。
- **countdown 对清雾速度的分段**（7306-7314 / 7361-7369）：≥2000：Plantern −40、回填 +20；<2000：Plantern −2、回填 +1；=0：−6/+3。**所以 countdown 还耦合到 Plantern 边界清雾速度，不只是视觉 offset。**
- 4-1 的 intro：`InitLevel` 把 countdown=200、mFogOffset=aMax；CutScene 的雾滚入（1248-1260）只在 `cutsceneTime > TimeFogRollIn(5950)+…` 后把 countdown 向 0 减（Board 的 intro 分支再更新 offset）。**正常过场结束进入游戏时 countdown=0、mFogOffset=0**；`CancelIntro` 也显式清零（1009-1013）。
- `StageHasFog()`（8760-8763）= `!IsStormyNightLevel() && gameMode!=INVISIGHOUL && mBackground==BACKGROUND_4_FOG`。4-10 即使 Blover 写了 4000，`UpdateGame` 的 fog 块与 `UpdateFog` 都被 StageHasFog 拦掉；countdown 仍会走到 0（无副作用）。

### [W] 外部证据

- 百度百科「三叶草」 https://baike.baidu.com/item/%E4%B8%89%E5%8F%B6%E8%8D%89/5478518 当前摘录：“可驱散浓雾24秒后重新蔓延”；360百科镜像 https://baike.so.com/doc/1273880-1347404.html 同句；2026-12-23 的 web_search 还返回“驱雾时间15~20秒”的中文 Fandom 摘录（ https://pvz.fandom.com/zh/wiki/%E4%B8%89%E5%8F%B6%E8%8D%89?oldid=2552 ）。**这些都不等于 4000/100=40 s 的 counter**，但 24 秒/15-20 秒的实机观感与上面 offset EASE_OUT 的 ~22-23 s 呼应。**wiki 的“30秒”说法常见于 PvZ2/融合素材，非 1.0.0.1051 依据。**

### 结论

- **CONFIRMED（[S]）**：Blover 在种植后 0.5 s（或被害虫咬提前）执行一次；`BlowAwayFliers` 只设 `PHASE_BALLOON_FLYING` 的 mBlowingAway 并把 countdown 写 4000。100 Hz → 计数器 40 s。全部写入/递减点如上表；DrawFog/暂停/冻结不改；暂停会冻结计数。
- **更正 SCOPE/常识**：“countdown=4000 → 雾 40 秒不见”不成立；**可感知的“吹走”约 20 s，回填曲线在 ~22–23 s 已基本完成**（[S] 公式推导）。SCOPE 引用的 wiki“30 秒”不是 [S] 的 4000，也不与 [S] 的视觉曲线一致。
- **UNVERIFIED（[O]）**：没有在 1.0.0.1051 exe 中直接确认 4000 或该 offset 曲线；已尝试常量扫描但未定位函数（见 §M）。在 1.0.0.1051 未验证前，建议实现文案只称“三叶草清雾（参照实现为 4000 tick 计数）”，不要向用户宣称“原版 40 秒/24 秒”。

### 对实现的具体要求

1. 用 int countdown；Blover 只对 `PHASE_BALLOON_FLYING` 设 `mBlowingAway=true`，不要伤血/杀死/触发掉落（`Zombie.cpp:4267-4275`: mBlowingAway → mPosX+=10/tick → mX>850 才 DieWithLoot）。不碰 POPPING/Digger/Pogo/Bungee。
2. 每 tick（playing、非暂停、非 time-stop）countdown--；**必须实现 2000/4000 这两条分支的 offset 与清雾速度**，不是 bool。
3. 需要存读档（`.v4`/内部快照）保存 countdown 与 mFogOffset（[S] SaveGame 1611-1612 两字段都存）。
4. intro 的雾：InitLevel 200、滚入后 countdown→0、offset→0；不要误让 intro 的雾状态带进 PLAYING。
5. 4-10 no fog：Blover 仍可写 countdown 但无视觉；别用“Blover 后 if no fog 报错”。

### 测试建议

- fake clock：种 Blover 后断言 countdown 初始 4000，50 tick 前不递减直到 DoSpecial；然后每 tick −1；pause 3 s 后 tick 数不减少。
- countdown=4000、3000、2001、1999、1、0 六个时点断言 mFogOffset 与 clear/in 速度（aMax 用四舍五入比较）；用 4-1/4-5/4-7 三种 aLeft。
- 4-1：全屏无 Plantern，Blover 后 2000 tick 记录 mFogOffset 应回到 aMax；1000 tick 后 ~0.25 aMax；0 时 0（容差）。
- 4-10：放 Blover 后 countdown 仍正常递减，fog 相关 bug 不应触发。
---

## 4. C + L — 4-5 Vasebreaker 的铲子/锤子/“唯一樱桃炸弹卡”

**问题（SCOPE §7.2 与 §7 末；SCOPE §4.3 147 行）**：底部/种子槽到底显示什么？是一个 CHERRYBOMB 卡？锤子从哪来？点击后动画/音效阶段？4-5 的 seedBank 一个 cherrybomb 是否显示、是否可用？

### [S] 4-5 的种子槽初始化（数据上是 1 张，但见下“不显示”）

- `Board.cpp:8642-8647` `GetNumSeedsInBank()`：`if (mApp->IsScaryPotterLevel()) return 1;`（在 `IsChallengeWithoutSeedBank` 检查之前）。
- `Board.cpp:1404-1413` 把 `mNumPackets = 1`，packet0 的 `mX=GetSeedPacketPositionX(0)`、`mY=8`、`mPacketType=SEED_NONE`；**1518-1522**：`else if (IsScaryPotterLevel()) { PVZP_ASSERT(mNumPackets==1); mSeedPackets[0].SetPacketType(SEED_CHERRYBOMB); }`。
- `SeedPacket::SetPacketType`（SeedPacket.cpp:1110-1148）在 1125-1128 对 ScaryPotter 提前 return（不进入冷却/refresh 逻辑）→ `mActive=true`、`mRefreshing=false`、`mRefreshTime=0`。
- `SeedPacket::Draw`（609-687）默认 `aDrawCost=true`（除非 conveyor/slot machine），所以若可见，它会画一张有 **150 阳光价签**的卡，且因为 `!CanTakeSunMoney(150)` 而 `aGrayness=128`（灰度）；`CanPickUp`（689-727）在 `CanTakeSunMoney(aCost)` 失败时返回 false。`SeedPacket::MouseDown`（752-774）会 `PlaySample(SOUND_BUZZER); mOutOfMoneyCounter=70;` 并 return。**所以“可点/可用”的门槛是 sun≥150。**

**它到底会不会被画出来（关键）**：
1. `CutScene::StartLevelIntro` 第一句就把种子槽放到屏幕上边外：`CutScene.cpp:666` `mSeedBank->Move(SEED_BANK_OFFSET_X, -IMAGE_SEEDBANK->GetHeight());`。
2. 正常关卡过场到 end 时把它滑到 y=0：`CutScene::CancelIntro()` 996-999 与 `AnimateBoard` 1161-1165 都带 `if (!mApp->IsChallengeWithoutSeedBank())`。`LawnApp::IsChallengeWithoutSeedBank()`（LawnApp.cpp:2166-2177）**包含 `IsScaryPotterLevel()`** → 两处都跳过。
3. ScaryPotter/WhackA 的种子槽被移下来的唯一途径是 `Challenge::Update` 1925-1935：
```cpp
1925 if ((IsScaryPotterLevel() || IsWhackAZombieLevel()) && mSeedBank->mY < 0) {
1927   if (mSunMoney + CountSunBeingCollected() > 0 || mSeedBank->mY > IMAGE_SEEDBANK->mWidth) {
1929     mSeedBank->mY += 2; ... if (mY > 0) mY = 0;
1935 }
```
4. `Board::InitLevel` 1367-1371：`if (... || IsScaryPotterLevel() || IsWhackAZombieLevel()) mSunMoney = 0;`。4-5（adventure）三个阶段 pot 列表（Challenge.cpp 3563-3594）只有 SCARYPOT_SEED / SCARYPOT_ZOMBIE，**没有 SCARYPOT_SUN**（SUN 只在后面的 challenge stage 列表，如 3636 附近/3737）。也没有其他产阳光途径（白天关卡才有天降阳光；夜间 4-5 不产）。→ **mSunMoney 永远 0 → mSeedBank->mY 永远 <0 → 该卡从头到尾不显示，也不可用**。
5. 对比：WhackAZombie 会在击杀时得阳光，所以同样逻辑下会“有阳光后滑出”；4-5 没有。若以后做 Vasebreaker 的 challenge levels（带 SUN pot），收集到阳光后这条路径才会让种子槽出现，并且届时 150 阳光才能用 CHERRYBOMB。

### [S] 铲子：显示，但不能砸 pot；pot 用普通光标点击触发锤子

- `ShowShovel()`（CutScene.cpp:1307-1323）的排除名单里**没有 ScaryPotter**；`!IsFirstTimeAdventureMode() || mBoard->mLevel > 4` 对 4-5（level 35）为 true → **mShowShovel=true**，铲子按钮会画（`Board::DrawShovel` 6935-6955；`Board::MouseHitTest` 4164-4168 有铲子命中）。
- 但 `Board::MouseHitTest` 对 pot 的命中（4254-4267）要求：`mCursorObject->mCursorType == CURSOR_TYPE_NORMAL`、state≠MALLETING、scene==PLAYING、无 GAMEOVER/CONTINUE dialog。用铲子时 `CURSOR_TYPE_SHOVEL` → pot 不命中；`Board::MouseDownWithTool` → `ToolHitTest` → `MouseHitTestPlant` 只会取 `GetTopPlantAt(DIGGING_ORDER)`（空）→ 播 `FOLEY_DROP` 并 ClearCursor。**即：铲子对 pot 无效，铲子只可用于你在 pot 里种下的植物。**
- `ScaryPotterStart()`（Challenge.cpp:3758-3764，adventure）显示 `[ADVICE_USE_SHOVEL_ON_POTS]` 的提示；这是原版的旧文案（“用铲子挖罐子”），**不要把它当作交互实现依据**（代码实际用普通点击+锤子）。提示会在开第一个 pot 后被换成 `[ADVICE_DESTROY_POTS_TO_FINISH_LEVEL]`（3902-3905）。

### [S] 锤子点击的完整阶段（Challenge.cpp）

1. `Board::MouseDown` 先 `mChallenge->MouseDown(...)`（Board 4399-4402）；命中 `OBJECT_TYPE_SCARY_POT` → `ScaryPotterMalletPot((GridItem*)obj); return true;`（Challenge 1090-1094）。
2. `ScaryPotterMalletPot`（3803-3814）：
```cpp
3805  mChallengeGridX = theScaryPot->mGridX; mChallengeGridY = ...;
3807  int aXPos = mBoard->GridToPixelX(theScaryPot->mGridX, theScaryPot->mGridY);
3808  int aYPos = mBoard->GridToPixelY(...);                    // 注意：是格左上角，不是格中心
3809  Reanimation* aMalletReanim = mApp->AddReanimation(aXPos,aYPos,RENDER_LAYER_TOP,REANIM_HAMMER);
3810  aMalletReanim->PlayReanim("anim_pot_open", REANIM_PLAY_ONCE_AND_HOLD, 0, 40.0f);
3811  mReanimChallenge = mApp->ReanimationGetID(aMalletReanim);
3812  mChallengeState = STATECHALLENGE_SCARY_POTTER_MALLETING;
3813  mApp->PlayFoley(FOLEY_SWING);
```
3. `Challenge::Update`（Board::Update 调用，1890+）→ 1921-1924 → `ScaryPotterUpdate()`（3781-3801）。**每 tick 检查锤子 reanim 的 `mLoopCount>0`**，第一次播完才：`GetGridItemAt(GRIDITEM_SCARY_POT, savedX,savedY)`（还在就）`ScaryPotterOpenPot(aPot)`；清 saved 坐标；`ReanimationDie()`；`mReanimChallenge=NONE`；`mChallengeState=NORMAL`。
4. **MALLETING 期间不能再选 pot**：`MouseHitTest`（4254-4259）明确要求 state≠MALLETING；所以没有排队、没有连点；一次只开一个 pot。
5. `ScaryPotterOpenPot`（3874-3925）：按 `mScaryPotType`——SEED → 生成 `COIN_USABLE_SEED_PACKET` 并把 `mUsableSeedType=pot.mSeedType`；ZOMBIE → `AddZombieInRow(type, potY,0)` 并把 `mPosX=aXPos`；SUN → 多枚 sun。随后 `GridItemDie()`；若仍是自己帮助提示则换 advice；若完成（无活 pot 且无在场敌人）→ 非最终 stage `PuzzlePhaseComplete`（500 tick FadeOut），最终 stage `SpawnLevelAward`。最后 **`PlaySample(SOUND_BONK)`、`PlayFoley(FOLEY_VASE_BREAKING)`** + `PARTICLE_VASE_SHATTER[_LEAF|_ZOMBIE]`（3918-3924）。
6. 预载：`CutScene::PreloadResources` 416-419 对 ScaryPotter 预载 `REANIM_HAMMER`；`LawnApp.cpp:2672` 还有另一处 AddReanimation(REANIM_HAMMER) 的通用资源初始化（WhackA 的 cursor 用的是 `anim_whack_zombie`，见 Challenge 186-199——不要和 pot 的 `anim_pot_open` 混在一起）。

**动画时长/轨道名的 [O] 复核（1.0.0.1051 EN）**：本地 EN 1.0.0.1051 `main.pak` 解压的 `Hammer.reanim`（`work/pvz_research/asset-pipeline/out/reanim_all/Hammer.json`，原始 compiled sha256 `38952d1d…592680`）→ `format.fps=12, timelineFrames=17`；`animations` 只有 `anim_whack_zombie`（帧0..8, 9帧, 0.75s）与 **`anim_open_pot`（帧9..16, 8帧, 0.6667s）**；**没有 `anim_pot_open`**。`Reanimation::PlayReanim`（Reanimator.cpp:1335-1345）直接 `SetFramesForLayer(theTrackName)`，`mAnimTime += SECONDS_PER_UPDATE(0.01) * mAnimRate / mFrameCount`（Reanimator.cpp:55、434）。按 [S] 的 rate 40、8 帧层：8/(40/100)=**20 tick=0.2s** 播一次。即点击到真正开 pot 的延迟约 20~21 tick；此推导依赖“读 1.0.0.1051 的 anim_open_pot 而不是不存在的 anim_pot_open”。

### [W] 外部证据

- StrategyWiki Fog：https://strategywiki.org/wiki/Plants_vs_Zombies/Fog 把 4-5 列为 Vasebreaker（仅概念；不提供 UI 细节）。
- PvZ wiki.gg Vasebreaker：https://plantsvszombies.wiki.gg/wiki/Vasebreaker （搜索摘要提到 Cherry Bomb 要谨慎用；对“是否显示”无直接句段）。PSNProfiles Replanted 指南 https://psnprofiles.com/guide/23614-plants-vs-zombies-replanted-trophy-guide 摘录 “Sun is very rare in this mode so try to only use Cherry Bombs … recover the cost of 150 sun again” → 反证“樱桃炸弹要 150 阳光、Vasebreaker 靠收集 sun 才能用”，与 [S] 的 cost 门槛一致；但那是 Replanted，不是 1.0.0.1051。
- 未找到任何可靠一手来源直接描写“adventure 4-5 是否显示 cherrybomb”（**未找到=0**）；本结论基于 [S] 控制流推导。

### 结论

- **CONFIRMED（[S]）**：4-5 数据层面 `GetNumSeedsInBank=1`、packet CHERRYBOMB；但 **adventure 4-5 中 seed bank 完全不显示（y 停在 −高度），该卡不可见也不可用**。铲子按钮显示但铲子对 pot 无效。pot 用普通光标点 → REANIM_HAMMER `anim_pot_open` rate 40 + `FOLEY_SWING` → 动画 loop 完成（~20 tick）→ 开 pot + `SOUND_BONK`/`FOLEY_VASE_BREAKING`/碎罐粒子；MALLETING 期间禁选。
- **对 SCOPE 的更正**：§4.3 第 147 行的“4-5 seedBank 唯一 packet 设为 CHERRYBOMB”容易被读成“底部显示一个樱桃炸弹卡”。**真正的 UI 是：4-5 adventure 不显示种子槽/樱桃卡；显示铲子。** 另 `anim_pot_open` 在 1.0.0.1051 EN 资产里不存在，实际是 `anim_open_pot`——实现时照着 1.0.0.1051 资产应使用后者，或在 PvZ-Portable 口径调用前确认轨道名。
- **UNVERIFIED（[O]）**：1.0.0.1051 exe 的 `GetNumSeedsInBank`/ScaryPotter 隐藏分支没有本轮直接反编译核对；`anim_open_pot` 与 20 tick 是解包资产+[S] rate 的推导，不是录像帧测。

### 对实现的具体要求

1. 4-5 分两个不同 UI 状态：**不要**用通用 `seedBank.mode=chooser` 的 10 张卡；数据上保留一个隐藏的 CHERRYBOMB 槽（或特殊模式字段）以备 challenge/未来；但 adventure 4-5 不能把 150 价格卡渲染出来。若要严格复刻，需实现“sun>0 才滑出种子槽”这条 **仅 ScaryPotter/WhackA** 的快捷路径（Challenge 1925-1935）。
2. 铲子按钮照常显示；点击铲子→给 CURSOR_TYPE_SHOVEL； shovel-on-pot 不应触发 pot（保留 tool 选择植物逻辑）。
3. 输入状态机：NORMAL → (普通光标点中 pot 且非 MALLETING) → MALLETING(锁定选择) → 动画播完 → 回 NORMAL 并开 pot；`mChallengeState` 保存/读档需存（[S] mScaryPotterPots / challenge state 在 save 也有）。
4. 别忘 `ScaryPotterStart` 的 advice 换行与 `SOUND_BONK` + `FOLEY_VASE_BREAKING` 在开 pot 时（不是点击时）。
5. 若实现锤子美术：使用 1.0.0.1051 的 `anim_open_pot`（8 帧）与 rate 40。不要硬编码 20 tick 成唯一路径；以 reanim 层帧数/rate 驱动 `mLoopCount>0`。

### 测试建议

- 4-5 adventure：断言 `mSunMoney==0`、`mSeedBank->mY<0`；快进 10000 tick 仍无 cherrybomb 卡/无 150 价签可点；只有 shovel 按钮。
- 点击 pot 的 tick 0 → 断言存在 REANIM_HAMMER、state=MALLETING、`FOLEY_SWING` 播；同 tick 再点第二个 pot→无第二把锤子/不改变目标；约 20 tick 后 pot 消失，出现对应 seed coin/zombie/sun；`SOUND_BONK`+`FOLEY_VASE_BREAKING` 发生。
- 铲子点 pot 无效果、且 Cursor 变 SHOVEL；铲子点 pot 里已种的植物才移除。
- 白盒（若做挑战模式）：`mSunMoney=150` 时 seed bank 出现，卡灰→亮；点击 CHERRYBOMB → cursor plant 可在格上种，花 150。
---

## 5. D — Pumpkin 叠壳的完整交互（FindPlantTarget / GetTopPlantAt / GetPlantRect / EatPlant）

**问题（SCOPE §7.3）**：僵尸先啃壳还是先啃内部？壳/内植物耐久、受击、铲除；套在 Tall-nut、Tangle Kelp、Spikeweed 上时谁优先？

### [S] 关键定义（PvZ-Portable）

**槽位分类**：`Board::GetPlantsOnLawn(gridX,gridY,PlantsOnLawn*)`（Board.cpp:2167-2234）只按 `mPlantCol==gridX && mRow==gridY && !NotOnGround()` 扫（COB CANNON 特例 2194-2200），每类只记一个：`mFlyingPlant`（Plant::IsFlying）、`mUnderPlant`（FLOWERPOT/LILYPAD，2218-2222）、`mPumpkinPlant`（PUMPKINSHELL，2223-2227）、`mNormalPlant`（其余，2228-2232）。`GetPumpkinAt`（2139-2151）也是扫 `SEED_PUMPKINSHELL && !NotOnGround()`。

**`GetTopPlantAt` 的优先级（Board.cpp:2236-2275，原样）**：
```cpp
2249 case TOPPLANT_EATING_ORDER:   pumpkin ? pumpkin : normal ? normal : under;
2253 case TOPPLANT_DIGGING_ORDER:  normal ? normal : under;        // ← 没有 pumpkin
2256 case TOPPLANT_BUNGEE_ORDER / TOPPLANT_CATAPULT_ORDER / TOPPLANT_ANY:
2259      flying ? flying : normal ? normal : pumpkin ? pumpkin : under;
2263 case TOPPLANT_ZEN_TOOL_ORDER: flying ? flying : pumpkin ? pumpkin : normal ? normal : under;
2268 case TOPPLANT_ONLY_NORMAL_POSITION: normal
2269 case TOPPLANT_ONLY_FLYING: flying
2270 case TOPPLANT_ONLY_PUMPKIN: pumpkin
2271 case TOPPLANT_ONLY_UNDER_PLANT: under
```

**`Zombie::CanTargetPlant(plant, attackType)`（Zombie.cpp:6350-6427）**：
- 6355：`if (thePlant->NotOnGround() || thePlant->mSeedType == SEED_TANGLEKELP) return false;` → **Tangle Kelp 永远不是被咬目标**。
- 6361-6364：`PHASE_DIGGER_TUNNELING` → 只允许 `SEED_POTATOMINE` 且 `STATE_NOTREADY`。
- 6366-6374：`thePlant->IsSpiky()` → 只允许 Gargantuar/Redeye、Zamboni、`IsPoolSquare(plant)`、或该格有 FlowerPot —— **普通地面上的普通僵尸不能咬 Spikeweed/Spikerock**（Spikeweed 在池里或花盆里才会被咬；这是原版冷门）。
- 6408-6415（CHEW）：`aTopPlant = GetTopPlantAt(..., TOPPLANT_EATING_ORDER); if (aTopPlant != thePlant && aTopPlant && CanTargetPlant(aTopPlant, CHEW)) return false;` → 同一格中除 eating-order 第一名外的植物不可被咬（**壳在→只选壳**）。
- 6417-6424（VAULT）：`aTopPlant = GetTopPlantAt(..., TOPPLANT_ONLY_NORMAL_POSITION); ...` → Pogo/Pole 的“跳/砸”判定看的是 normal（Tall-nut），**与南瓜壳无关**。

**`Zombie::FindPlantTarget(type)`（6429-6448）**：同行；`GetZombieRect` 与 `plant->GetPlantRect()` 的 **`GetRectOverlap >= 20`**（注释：GetRectOverlap 只算水平交叠，Board.cpp:9019-9023）且 `CanTargetPlant` 通过；**按 `mBoard->mPlants` 扫描顺序返回第一个**（不是挑最大/最近）。因 6408-6415 的 top 过滤，重叠的两株中只有 eating-order top 能通过。

**`Plant::GetPlantRect()`（Plant.cpp:5138-5158）**：
```cpp
5141 if TALLNUT:      Rect(mX+10, mY, mWidth, mHeight)      // 比普通多 10 左边
5145 else if PUMPKIN: Rect(mX,    mY, mWidth-20, mHeight) // 壳：x 不 +10，宽 −20
5153 else:            Rect(mX+10, mY, mWidth-20, mHeight);
```
南瓜 mWidth=120（Plant.cpp:404-409 的 case）；plant 默认 mWidth=80（150-151）。**壳的碰撞框左右各比 normal 宽出 10px**。

**`Zombie::EatPlant`（7033-7132）**：`StartEating()`；对 Jalapeno/Cherry/Doom/Ice/Hypno 等“未睡就不吃”的早退（7058-7076）；Blover/Ice 触发；`thePlant->mPlantHealth -= DAMAGE_PER_EAT; thePlant->mRecentlyEatenCountdown=50;`（7106-7107）；≤0 → `SOUND_GULP; mPlantsEaten++; thePlant->Die(); mChallenge->ZombieAtePlant(thePlant)`（7116-7123）。**`DAMAGE_PER_EAT = TICKS_BETWEEN_EATS = 4`**（Zombie.cpp:70-71），每 4 tick 咬一口的节拍在 `CheckIfPreyCaught` 6866-6891（`mZombieAge % aTicksBetweenEats`；chilled 时间隔×2）。→ 每口 4 HP；Pumpkin 4000 HP = 1000 口 = 4000 tick（无冰）、Tall-nut 8000 = 8000 tick。**咬壳体时不伤内植物；没有“分摊”。**

### 叠放 / 铲除逐项结论

| 操作 | 行为（[S]） |
|---|---|
| 僵尸 CHEW | 先 Pumpkin（EATING_ORDER）。壳 `mPlantHealth` 降到 0 → `Die()` → 下一 tick `FindPlantTarget(CHEW)` 的 top 变 normal → 再吃内部。内植物在壳活着的整个期间 HP 不变。 |
| 壳 `GetPlantRect` | x=mX, w=120−20=100；normal 是 x=mX+10, w=80−20=60（Tall-nut w=80）。所以只点普通内部中心不一定点到壳；`SpecialPlantHitTest`（Board 4054-4078）对 PUMPKIN 用 `Distance2D(x,y,mX+40,mY+40) ∈ [minDist,50]`，有 normal 时 `minDist=25`，并且 `y>mY+25`；否则 0。→ 壳的“边缘”命中归壳，中心归内部。 |
| 铲子（DIGGING_ORDER） | 普通点击格：`MouseHitTestPlant`（Board 4080-4110）取 `GetTopPlantAt(DIGGING_ORDER)=normal`（**不取 pumpkin**）→ 铲子把内部植物挖掉，**壳留下**。但若鼠标先被 `SpecialPlantHitTest` 命中（边缘），`MouseDownWithTool` 的 `ToolHitTest` 得到壳→铲掉壳。`CanPlantAt` 同格已有 Pumpkin 时不能种第二株（2839-2857；只有 First Aid 可补血重种同一格）。 |
| 重新种 Peashooter 等在壳内 | `CanPlantAt` 2890-2911：`aNormalPlant` 存在时普通种子 `PLANTING_NOT_HERE`；壳空着时 `aPumpkinPlant` 存在不影响普通植物（只要 aNormalPlant 空且满足地形）→ 可先种壳、后种内部。 |
| 新种南瓜于 Cob Cannon | 2841-2844 直接拒绝（PLANTING_NOT_HERE）。 |
| 新种南瓜于正常植物（含 Tall-nut / Spikeweed / Tangle Kelp 于 Lily Pad 上） | 2839-2856：`aPumpkinPlant==nullptr` → OK（不检查 aNormalPlant 类型，除 Cob Cannon）；若已有南瓜则 NOT_HERE（除非 First Aid 且受损<2/3）。种下时若 `aNormalPlant` 同种是 Wallnut/Tallnut 会 Die（3826-3832）——南瓜不在这一条。 |
| 4-5 ScaryPotter / 冰面 / 坑 | `GetScaryPotAt || IsIceAt` → NOT_HERE（2791-2794）。 |
| 南瓜壳与普通植物同时被爆炸等命中 | `KillAllPlantsInRadius`（Board 9034-9046）/ `KillAllPlantsNearDoom`（Plant 4279-4290）是 **遍历 mPlants 逐个判 Rect/圆**（不按 top 选），所以各自单独可能死——这属于“非啃食伤害”，不能推断成啃食会传递。 |
| 南瓜的渲染层 | `PLANT_ORDER_PUMPKIN`/`CalcRenderOrder`（Plant 401-409, 517-520）只影响绘制排序；不影响 FindPlantTarget。 |

**套在三种“特殊”植物上的优先级（专问）**：
- **Tall-nut**：Tall-nut 归 normal（不是 pumpkin/under）。EATING_ORDER：Pumpkin→Tall-nut；所以僵尸先啃壳再啃 Tall-nut——**壳确实给 Tall-nut 当第一层血**。Pogo 的 vault check 走 `TOPPLANT_ONLY_NORMAL_POSITION`＝Tall-nut，`aPlant->mSeedType==TALLNUT` 即 bonk（Zombie 1482-1494），**有壳也阻挡**。
- **Tangle Kelp**：`SEED_TANGLEKELP` 永远是 normal 槽（2218 的 under 仅 FLOWERPOT/LILYPAD，2228 否则 normal）。`CanTargetPlant` 6355 直接 false → **僵尸从不把它当咀嚼目标**（不论有没有壳）。`UpdateTanglekelp`（Plant 1198-1266）用 `FindTargetZombie` 找同 pool 行目标 → `mState=TANGLEKELP_GRABBING; mStateCountdown=100`；50 时 `DragUnder`、0 时 Die+`DieWithLoot`。**壳不能挡抓**（FindTargetZombie 不看壳，只看 zombie 是否 inPool 和 rect）。套南瓜条件：该格在 pool，且仅当有 Lilypad 时才过 “pool non-aquatic” 检查（2823-2829 的 `aHasLilypad`），没有 Lilypad 的 Tangle Kelp 上 **不允许** 种南瓜（会 NOT_ON_WATER）。
- **Spikeweed/Spikerock**：归 normal。普通僵尸 `CanTargetPlant` 6366-6374 返回 false → 不可咬；**有南瓜时只啃壳**。壳死后普通僵尸不会转而咬地刺，会直接走过去；地刺自己的 `UpdateSpikeweed`（Plant 1282-1312）→ `SpikeweedAttack`（1268-1280）→ `FindTargetZombie(PRIMARY)` 仍照打（`IsStandingOnSpikeweed` 这个函数在 [S] 只有定义、无调用——不要指望它）。

**外部证据 [W]：0（未找到）**——没有找到针对 Pumpkin 叠壳顺序的植吧/PDF/wiki 直接句段；以上均为 [S] 源码。

### 结论

- **CONFIRMED（[S]）**：以上顺序、格矩形、CanTargetPlant 特例、咬伤 4 HP/4 tick 都在源码里逐行核对；吃壳不损内部；壳与内植物可分别被铲（鼠标中心→normal，壳边缘→pumpkin）；Tangle Kelp 不可咬、Spikeweed 普通地面不可咬；Tangle Kelp 需要 Lilypad 才能套南瓜。
- **UNVERIFIED**：我没有实机帧测证明 4-8 原版“南瓜+Tall-nut”的视觉/血条（SCOPE §7.3 的视觉部分）；[S] 的 `Plant::Draw` 血条逻辑未逐行读。另 1.0.0.1051 的该组函数未直接反编译。

### 对实现的具体要求

1. 两株“可重叠”的植物槽必须存在：pumpkin 与 normal 分别存；不要用一个 TopPlant 覆盖（否则铲子/吃/命中全错）。
2. `FindPlantTarget(CHEW)` 必须每 tick 重新按 EATING_ORDER 取 top；壳死后无需换状态，自然落到 normal。矩形用 `GetPlantRect` 特例（pumpkin x=mX,w=100；tall-nut x=mX+10,w=80；普通 x=mX+10,w=60）。
3. `CanTargetPlant` 的 TangleKelp / IsSpiky / Tanker 例外必须照抄，否则僵尸会去咬地刺或海带。
4. 咬：4 HP / 4 tick；`mRecentlyEatenCountdown=50`（闪烁）。**不要给壳加“每口同时扣内”**。
5. 铲子：`DIGGING_ORDER` 不包含 pumpkin；另做 `SpecialPlantHitTest` 的壳边缘命中；建议测“点中心/点边缘”的两种坐标。
6. 南瓜可套任何 normal 植物，但 Cob Cannon 除外；不能套第二个南瓜；Tangle Kelp 的 pool 格要 Lilypad。

### 测试建议

- 4-2? 无南瓜；用 4-8 种子测试：在 (6,2) 先 Tall-nut 后 Pumpkin：断言僵尸咬壳到 0 的 1000 口期间 Tall-nut health 不变；壳死后的下一口才减 Tall-nut。铲子点格中心：Tall-nut 消失、壳还在；点壳外缘：壳消失、Tall-nut 在。
- Tall-nut+Pumpkin 对 Pogo：Pogo 在 FORWARD_BOUNCE_2 phaseCounter==70 仍应 `POGO`→bonk、`PogoBreak`（不是跳过）。
- Spikeweed+Pumpkin：普通僵尸只减 pumpkin HP（不咬 Spikeweed）；壳消失后 zombie 不转目标而继续走、地刺照打。
- Tangle Kelp+Lily+Pumpkin：种壳成功；泳池没有 Lilypad 时 NOT_ON_WATER。Kelp 仍能抓僵尸（即使壳在）。
- `GetPlantRect` 单元测试数值：pumpkin (x, y, 100, h)；Tallnut (x+10, y, width, h)；普通 (x+10,y,width−20,h)。
---

## 6. E — Pogo 与 Spikeweed/Spikerock 落地、Tall-nut 阻挡

**问题（SCOPE §7.4）**：Pogo 是否无视地刺？落地的瞬间才伤？会踩坏 Spikerock 吗？Tall-nut 的停止怎样合并南瓜？

### [S] Pogo 状态机

- 初始化 `Zombie.cpp:602-611`：`mZombiePhase=PHASE_POGO_BOUNCING; mPhaseCounter=Rand(80)+1; mHasObject=true; mBodyHealth=500; mZombieAttackRect=Rect(10,0,30,115);` 默认 `mZombieRect=Rect(36,0,42,115)`（204；Pogo 没改）。`PogoBreak` 1402-1428：若 `mHasObject` → 清 shield/`mHasObject=false`、`mZombiePhase=PHASE_ZOMBIE_NORMAL; mZombieHeight=HEIGHT_FALLING; mZombieRect=Rect(36,17,42,115); mZombieAttackRect=(20,17,50,115)`；带 DAMAGE_DOESNT_LEAVE_BODY 之外才出 POGO 粒子。
- `UpdateZombiePogo` 1435-1525 的要点：`IsBouncingPogo()`= phase∈[POGO_BOUNCING..POGO_FORWARD_BOUNCE_7]（1430-1433）。每 tick 高度 `mAltitude = AnimateCurveFloat(POGO_BOUNCE_TIME=80, 0, mPhaseCounter, 9.0f, aHeight+9.0f, CURVE_BOUNCE_SLOW_MIDDLE)`（1453）。高度表：HIGH_BOUNCE_1..6 = 50,70,90,110,130,150；FORWARD_BOUNCE_2=90；FORWARD_BOUNCE_7=170；其余默认 40（1441-1452）。`mPhaseCounter==5` 播 `FOLEY_POGO_ZOMBIE`（1462-1465）。
- **Tall-nut 只在 `PHASE_POGO_FORWARD_BOUNCE_2 && mPhaseCounter==70` 检查**（1482-1494）：`aPlant=FindPlantTarget(ATTACKTYPE_VAULT)`；若 `aPlant->mSeedType==SEED_TALLNUT` → `FOLEY_BONK` + `PARTICLE_TALL_NUT_BLOCK(aPlant->mX+60,mY−20)` → `ShieldType NONE` → `PogoBreak(0U)`；**return，不继续跳**。因 6417-6424 的 VAULT top 取 `TOPPLANT_ONLY_NORMAL_POSITION`，Tall-nut 在 pumpkin 里也会 bonk（除非 pumpkin 把 Tall-nut 顶掉，不适用）。
- 其余 bounce：每 80 tick 在 phaseCounter==0 时找 VAULT 目标；没有 → 继续 POGO_BOUNCING 80 tick；有 → HIGH_BOUNCE_1 ↔ FORWARD_BOUNCE_2 的 80 tick 交替（1513-1524）。**Pogo 只「跳」FindPlantTarget(VAULT) 返回的植物**；对 `ATTACKTYPE_VAULT` 的 CanTargetPlant 会走 top=normal 与 IsSpiky 过滤。

### [S] 地刺打 Pogo 的链路（不需要“落地”）

1. `Plant::UpdateSpikeweed`（1282-1312）：state 不是 SPIKEWEED_ATTACKING 时，若 `FindTargetZombie(mRow, WEAPON_PRIMARY)` 非空 → `SpikeweedAttack()`（播放 anim_attack、`SOUND_THROW`、state=ATTACKING、mStateCountdown=100；1268-1280）。
2. `FindTargetZombie`（4771-4906）只要求同 row（Pogo 无 boss 特例）、`EffectedByDamage(GetDamageRangeFlags(PRIMARY))`=1（ground）、以及 `GetRectOverlap(aAttackRect, aZombieRect)` 不小于 `−aExtraRange`（0）；**不检查 Pogo 任何 phase**。
3. `DoRowAreaDamage(20, 33U)`（674-718）：对 `EffectedByDamage(1)`、同 row、`GetRectOverlap(attackRect,zombieRect)>0` 的每个僵尸 `TakeDamage(20,33U)`。33U=1|32 = DAMAGES_GROUND(bit0)|DAMAGE_SPIKE(bit5)（ConstEnums 249-268 的 enum 位）。
4. 关键几何：**`GetRectOverlap`（Board.cpp:9019-9023）只返回 X 方向重叠**（`min(r1.right,r2.right)−max(r1.x,r2.x)`），完全不看 Y、也不看 altitude。`mAltitude`/`GetDrawPos.mBodyY=-mAltitude` 只进绘制/GetZombieRect 的 Y（`GetZombieRect` 8305-8323 用 aDrawPos.mBodyY），**但地刺的命中不被 Y 阻挡**。⇒ Pogo 跳到 90/170 高、与地刺 X 重叠时，照吃 20×；不存在“落地才伤”的源码分支。
5. Spikerock：`UpdateSpikeweed` 的 SPIKEROCK 分支在 `mStateCountdown==70 || ==32` 各 `DoRowAreaDamage(20,33U)`（1291-1296）→ 一个 100 tick 周期内两次 20。寿命 600 HP（Plant 647-667：每次 −50，≤300/≤150 隐藏 spike3/spike2，≤0 Die）。只有 `ZAMBONI/CATAPULT` 在 DoRowAreaDamage 里触发 `SpikeRockTakeDamage()`/`Die()`（698-711），**Pogo 不在其中 → 不损坏 Spikerock**。
6. Pogo 不会把 Spikeweed 当 vault 目标：`CanTargetPlant` 的 IsSpiky 白名单只允许 Gargantuar/Redeye/Zamboni/pool-square/flowerpot（6366-6374）→ Pogo `FindPlantTarget(VAULT)` 返回 null（对普通地面），继续原地弹；同时 Spikeweed 仍能选到 Pogo 并打它。**未发现任何 `SpikeBreak` 符号（grep=0）**。

**外部证据 [W]：0（未找到）**——没有找到针对 Pogo–Spikeweed 的植吧/PDF/wiki 直接句段；以上均为 [S] 源码。

### 结论

- **CONFIRMED（[S]）**：Pogo 与地刺/地刺王无特殊豁免；地刺只按 X 重叠判、每轮 20（Spikerock×2）；Pogo 跳在空中的 altitude 不救它；Pogo 不损坏 Spikerock；Pogo 不会 vault 地刺。Tall-nut 在 FORWARD_BOUNCE_2 counter70 硬停，pumpkin 不改变；PogoBreak 清杆并落地砸帽。
- **对 SCOPE 的更正**：§5.3-12 / §7.4 说“Pogo 落地伤害待证” → **不是“落地”；任何时候 X 重叠都可被刺**。若你要复刻“视觉上像落地才伤”，那是错误的。
- **UNVERIFIED（[O]）**：1.0.0.1051 原版未直接反编译这条链（不过 [S] 的职责边界/常量与 1.0.0.1051 的 gZombieDefs/枚举一致）。

### 对实现的具体要求

1. `GetRectOverlap` 的 X-only 是**必须保真的行为**；不要把 hit test 改成 2D 或把 altitude 加进地刺命中。
2. Spikeweed 的触发应该由植物 update 的 `FindTargetZombie`（或用等价的 ground flags + X overlap）驱动，不依赖 Pogo 的落地事件。Pogo 的 `IsBouncingPogo` 不要加入 `EffectedByDamage` 的排除。
3. 地刺 `mStateCountdown` 逻辑：非攻击时被选就进入 100 tick；Spikerock 70/32 各一次 20；Spikeweed 75 一次 20。`DAMAGE_SPIKE` 的位（33）要保留，以让 Zamboni/Catapult 的规则不被误伤（Pogo 不该触发那两条）。
4. Pogo 的 Tall-nut 撞：在 FORWARD_BOUNCE_2 的 phaseCounter==70 且 `FindPlantTarget(VAULT)` 的 `mSeedType==TALLNUT` → bonk + PogoBreak + 落地；带南瓜的 Tall-nut 仍 bonk（VAULT 取 normal 槽）。
5. PogoBreak 后 `mZombieRect=(36,17,42,115)`、`mZombieAttackRect=(20,17,50,115)`、`mZombieHeight=FALLING`、清 `mHasObject`；这些都是显式数值。

### 测试建议

- 放 Spikeweed，生成 Pogo，冻结其 phase 到各 altitude（HIGH_BOUNCE 6=150、FORWARD 7=170）并让它 X 重叠：仍应在 100 tick 周期内被 −20；放在 Y 上完全错开（但 X 重叠）也应命中——确认我们没有无意中做 Y 判定。
- Spikerock：一次攻击周期（100 tick）内同一 Pogo 掉 40；Spikerock HP 不被 Pogo 扣。Zamboni 越过 Spikeweed 才应触发 `SpikeRockTakeDamage`/Die。
- Tall-nut+Pumpkin：Pogo 在 counter70 被 bonk（不是跳过）；Tall-nut 单独的 A/B 对比。
---
## 7. F — Digger：出土方向、mower、被催眠、冰

**问题（SCOPE §7.5）**：矿工从 x<10 出来后往哪走？会触发 mower 吗？能被催眠/冻吗？

### [S] 状态机 / 方向

- 初始化 `Zombie.cpp:353-378`：`mHelmType=DIGGER,mHelmHealth=100; mHasObject=true; mZombieRect=Rect(50,0,28,115); mZombiePhase=PHASE_DIGGER_TUNNELING; 附 PARTICLE_DIGGER_TUNNEL; 播 anim_dig rate 12; PickRandomSpeed();`。`PickRandomSpeed` 1176-1186：TUNNELING 分支是 `RandRangeFloat(0.66f,0.68f)`（1204-1207），WALKING 分支 `mVelX=0.12f`（iZombie 0.23，1178-1185）。
- `UpdateZombieDigger` 2717-2813：
  - TUNNELING（2719-2736）：`if (mPosX < 10.0f) { mAltitude=-120; mZombiePhase=DIGGER_RISING; mPhaseCounter=130; PlayZombieReanim("anim_drill",LOOP,0,20); FOLEY_DIRT_RISE+FOLEY_WAKEUP; 卸下 tunnel 粒子; PARTICLE_DIGGER_RISE; AddReanimation(REANIM_DIGGER_DIRT, rate 24) }`。
  - RISING（2738-2759）：130→40 `AnimateCurve(130,40,pc,−120,20,EASE_OUT)`；30..0 `AnimateCurve(30,0,pc,20,0,EASE_IN)`；pc==30 播 anim_landing rate12；pc==0 → STUNNED（anim_dizzy loop）。
  - STUNNED（2804-2811）：`mBodyReanim->mLoopCount>1` → WALKING，`StartWalkAnim(20)`。
  - `DiggerLoseAxe()`（2700-2715）：TUNNELING 时改 `TUNNELING_PAUSE_WITHOUT_AXE`，`mPhaseCounter=200`，`SetAnimRate(0)`，`UpdateAnimSpeed()`，detach 粒子，停声；一律 `mHasObject=false`，隐藏 pickaxe/dirt 轨。无镐：PAUSE 到 0 → `RISE_WITHOUT_AXE`（pc=130，播 anim_landing rate 0）→ 130..0 同曲线 → `WALKING_WITHOUT_AXE` 并 `StartWalkAnim(20)`（2761-2802）。
- **方向**：`IsWalkingBackwards`（5081-5109）对 Digger 的 **RISING/STUNNED/WALKING** 返回 true（5094-5099）；`mMindControlled` 更是第一条件 true（5083-5084）。`UpdateZombieWalking`（4111-4154）：if (IsWalkingBackwards() || DANCER_DANCING_IN) `mPosX += aSpeed` else `mPosX -= aSpeed`；`ZombieNotWalking`（3961-3995）把 DIGGER_RISING / TUNNELING_PAUSE_WITHOUT_AXE / RISE_WITHOUT_AXE / STUNNED 列为 not walking → 只有 WALKING 才位移，方向=**+X 向右**。**注意一个 [S] 的异常：`WALKING_WITHOUT_AXE` 不在 5094-5105 的 true 列表里，落到最后的 YETI 判断 → false → 无镐行走会 `mPosX -= aSpeed` 向左**（1.0.0.1051 未核对，疑似 PvZ-Portable 漏项；实现前请用原版验证，先别照抄这个分支）。
- **mower**（推导）：LawnMower::Update（LawnMower.cpp:208-236）对同行、`aZombie->EffectedByDamage(127U)` 且 `GetRectOverlap(aAttackRect,aZombieRect)>0` 的僵尸 MowZombie；ready mower 的 `GetLawnMowerAttackRect()=Rect(mPosX,mPosY,50,80)`（419-422），ready mPosX=-21（192-200 滚入到 −21）→ 覆盖 x∈[−21,29]。Digger：`mWidth=120`（Zombie.cpp:168）、`mZombieRect=Rect(50,0,28,115)`；`GetZombieRect`（8305-8323）在 `IsWalkingBackwards()` 时把 mX 镜像为 `mWidth−rect.mX−rect.mWidth = 120−50−28 = 42` → rising/stunned/walking 的 x 都是 `mPosX+42..mPosX+70`；tunneling 时是 `mPosX+50..78`。当 mPosX<10 时最小 x≥42，**永远 >29** → 与 mower 无水平重叠；行走后更远。→ **mower 不会触发**（没有实机，纯 [S] 几何；也没有别的 mower 特判）。`EffectedByDamage(127)` 的判定不能单独当触发：mower 还要 overlap>0。
- **被催眠**：只有僵尸自己咬到 Hypno-shroom 才触发：`Zombie::AnimateChewSound`（4830-4851）—`if (aPlant->mSeedType==SEED_HYPNOSHROOM && !aPlant->mIsAsleep) { aPlant->Die(); StartMindControlled(); PARTICLE_MIND_CONTROL; TrySpawnLevelAward(); mVelX=0.17f; ... }`；`StartMindControlled`（6991-6994）设 `mMindControlled=true`。隧道期 `CanTargetPlant`（6361-6364）只允许 STATE_NOTREADY 的 potato mine → **不可能在隧道/出土时被催眠**；只有在 WALKING 后站到 Hypno 上才会。被催眠后 `IsWalkingBackwards` 首行 `if (mMindControlled) return true`（5083-5084）→ 向右的 Digger 改为向左走，并且 mVelX=0.17（4847）。被催眠的 Digger 是否还有其它行为差异（例如吃友军）来自通用 mindcontrol 分支，不是 Digger 专属。
- **冰**：`CanBeChilled`（8039-8063）对 `DIGGER_TUNNELING / DIGGER_RISING / TUNNELING_PAUSE_WITHOUT_AXE / DIGGER_RISE_WITHOUT_AXE` 返回 false（8047-8053）；`CanBeFrozen` 先调 CanBeChilled（8067）→ 这些阶段不吃冰。**STUNNED 和 WALKING（含 WITHOUT_AXE）不在排除表** → Ice-shroom 的 `HitIceTrap`（8392-8429）可 `ApplyChill(true)` 并可 `mIceTrapCounter=RandRangeInt(400,600)`（已 cold 时 300..400/在池 300）；随后 `TakeDamage(20,1U)`。冰冻时 `mPhaseCounter` 因 `IsImmobilizied` 不减（4347-4350）→ STUNNED 会停在原位。**隧道里的矿工：冰 totally no-op（不 chill、不冻结、不伤）。**

**外部证据 [W]：0（未找到）**——没有找到针对 Digger 出土方向/mower/催眠的植吧/PDF/wiki 直接句段；以上均为 [S] 源码。

### 结论

- **CONFIRMED（[S]）**：正常 Digger 出土后 `IsWalkingBackwards=true` → 向右走、从背后吃；mower 因 X 几何不触发；隧道/出土不可催眠（不能咬 Hypno）、也不能被冰；落地 STUNNED/WALKING 后可以 chill/freeze；催眠只有 WALKING 后咬 Hypno 才发生，且此时转向左（mMindControlled）。**SCOPE 的“出土后往右走、mower 可能救你”的待证项：mower 的答案是“不触发”。**
- **UNVERIFIED/异常**：`WALKING_WITHOUT_AXE` 在 [S] 中方向反了（向左）；1.0.0.1051 没反编译到 IsWalkingBackwards，不能确定这是原版还是 port 的 bug。建议实现时先按“有镐时向右；无镐=待验证”，并在卡里留 flag。

### 对实现的具体要求 / 测试

1. 状态机照 2717-2813：TUNNELING(0.66..0.68 左行) → mPosX<10 → RISING 130 → STUNNED（anim_dizzy 播 2 个 loop）→ WALKING（0.12，向右，from-behind）；每一相位切换的 log/动画/粒子/音效都在上面的源码行。
2. 不要在 Digger WALKING 时套普通僵尸的向左走；用 `IsWalkingBackwards` 的判定并对 WALKING_WITHOUT_AXE 单独开 issue 验证。
3. Mower 测试：在 4-6 放一个 mower 没被吃过，digger 从 ≤10 处自然走完全程→断言 mower 仍 ready；mower 碰撞判定必须保留 X-only（别改成含 Y 的矩形），因为 Digger rect 起点 42 与 mower 右界 29 的 4px 关系是它“钻过 mower”的原因。
4. 催眠/冰：tunneling 时施 Ice-shroom / Hypno 不应有变化；WALKING 时 Hypno 咬到→mMindControlled=true、mVelX=0.17、IsWalkingBackwards→向左。STUNNED 时 Ice 应冻住但 STUNNED 的 phaseCounter 因 IsImmobilizied 停。

---
## 8. G — Balloon 的被害 flags / 冰冻 / 灰烬 / 落水

**问题（SCOPE §7.6）**：哪些伤害能打 flying？Ice-shroom 能冻吗？Cherry/Jalapeno/Doom 怎样结算？落水怎么触发？

### [S] flags 字典（`ConstEnums.h:249-268`）

`DamageRangeFlags` 是**位号**（不是值）：bit0 GROUND=1，bit1 FLYING=2，bit2 SUBMERGED=4，bit3 DOG=8，bit4 OFF_GROUND=16，bit5 DYING=32，bit6 UNDERGROUND=64，bit7 ONLY_MINDCONTROLLED=128。`GetDamageRangeFlags`（Plant.cpp:605-640）：

| seed | 值 | 含 FLYING? | 备注 |
|---|---:|---|---|
| 默认（Peashooter 等） | 1 | 否 | 纯 ground |
| **CACTUS** PRIMARY(高) | **2** | 是 | 只能飞行；SECONDARY(低)=1 只 ground（609-610） |
| CHERRYBOMB / JALAPENO / COBCANNON / DOOMSHROOM | **127** | 是 | 1+2+4+8+16+32+64 |
| MELON/CABBAGE/KERNEL/WINTERMELON | 13 | 否 | ground+submerged+dog |
| POTATOMINE | 77 | 否 | +underground |
| SQUASH | 13 | 否 | **不能砸飞行气球** |
| PUFF/SEA/FUME/GLOOM/CHOMPER | 9 | 否 | ground+dog |
| **CATTAIL** | 11 | 是 | ground+flying+dog |
| TANGLEKELP | 5 | 否 | |
| GIANT_WALLNUT | 17 | 否 | |

`Zombie::EffectedByDamage(flags)`（8088-8181）：先排 dying/mindcontrolled/bungee 等；**8142-8155**：POLEVAULTER_IN_VAULT、IMP_GETTING_THROWN、DIGGER_RISING、…、**BALLOON_POPPING**、RISING_FROM_GRAVE、BOBSLED_CRASHING、DANCER_RISING → 只能被 `DAMAGES_OFF_GROUND`(16) 打；**8175-8178**：`flags & DAMAGES_FLYING && IsFlying() → true`；8180：`flags & DAMAGES_GROUND && !IsFlying() && !submerged && !underground`。→ 飞行态（FLYING 或 POPPING）只有含 bit1 的伤害能命中。

### [S] 气球本体 / 飞行血 / 落地

- `Zombie.cpp:622-649`：`mAltitude=25; mZombiePhase=PHASE_BALLOON_FLYING; mFlyingHealth=20; mZombieRect=Rect(36,30,42,115); mZombieAttackRect=Rect(20,30,50,115)`；attach Propeller 到 hat（639-642）。`IsFlying()` 9582-9585 只有 FLYING/POPPING。
- `TakeDamage` 7977-8004：**先 `if (IsFlying()) aDamageRemaining=TakeFlyingDamage(dmg,flags)`；余额再走 shield/helm/body**。`TakeFlyingDamage` 7810-7826：`aDamageActual=min(mFlyingHealth,dmg); mFlyingHealth−=…; if (mFlyingHealth==0) LandFlyer(flags); return dmg−actual`。所以 20 点飞行血打完的那一下，剩余伤害还打本体/护具。
- `LandFlyer` 1647-1664：`if (!(flags & DAMAGE_DOESNT_LEAVE_BODY) && phase==BALLOON_FLYING){SOUND_BALLOON_POP; phase=BALLOON_POPPING; Play "anim_pop" rate24}`；**不论 flags：`if (mBoard->mPlantRow[mRow]==PLANTROW_POOL) DieWithLoot(); else mZombieHeight=HEIGHT_FALLING;`**。→ 池行（fog 2/3 行）飞行血归零直接落水死（连 pop 后走都跳过）。`UpdateZombieFlyer` 1677-1685：POPPING 的 anim loop 完 → `BALLOON_WALKING; StartWalkAnim(0)`。
- `RowCanHaveZombieType` 2530-2533：pool 行只允许 `ZombieTypeCanGoInPool()` 或 **BALLOON**。`CheckForPool` 6929-6932 对 IsFlying 直接 return（飞行不入水）。
- `BlowAwayFliers`（Plant 4259-4277）：只对 `PHASE_BALLOON_FLYING` 设 `mBlowingAway=true`；**POPPING 不算**；`UpdateZombiePosition` 4267-4275：`mPosX+=10/tick; if (mX>850) DieWithLoot();`；没有伤害。它同时写 `mFogBlownCountDown=4000`。

### [S] Ice-shroom 对气球：**只冷，不冻，不伤**

- `Plant::IceZombies`（4204-4211）对所有 zombie 调 `HitIceTrap()`（无 flags 过滤）。`HitIceTrap`（8392-8429）：先 `ApplyChill(true)`，然后 `if (!CanBeFrozen()) return;`（8401-8402）——**在 TakeDamage(20,1U) 之前**。
- `ApplyChill(true)` → `CanBeChilled()`（8039-8063）对 FLYING 为 true（列表不含 balloon）→ `mChilledCounter=max(2000,..)`（7536-7542）→ `IsMovingAtChilledSpeed` 生效（`UpdateZombieWalking` 4120-4127 对 FLYING 也 `aSpeed*=CHILLED_SPEED_FACTOR`）→ **气球飞得慢。**
- 接着 `CanBeFrozen()`（8065-8086）以 `if (!CanBeChilled()) return false;` 开头，**8074 `IsFlying() → false`**。→ **不设 mIceTrapCounter、不扣 20。Ice-shroom 只给飞行气球 2000 tick 的 chilled（减速/变蓝），不 freeze。** 落地 BALLOON_WALKING（IsFlying false）后冰才能冻。

### [S] 灰烬（Cherry / Jalapeno / Doom / Cob）

- Cherry：`DoSpecial` 4309-4321 → `KillAllZombiesInRadius(mRow,aPosX,aPosY,115,1,true,flags=127)` → `KillAllZombiesInRadius` 9390-9393：命中（`EffectedByDamage(127)` 对 IsFlying true）后 `aZombie->ApplyBurn()`。
- Jalapeno：`DoSpecial` 4337-4349 → `DoFwoosh(mRow); BurnRow(mRow)`；`BurnRow`（Plant 4227-4240）对同行且 127 通过的僵尸 `RemoveColdEffects(); ApplyBurn()`。
- Doom：`DoSpecial` 4323-4336 → `KillAllZombiesInRadius(...,250,3,true,127)` → ApplyBurn。Cob 的 flags 也 127（605-615）。
- `Zombie::ApplyBurn`（8668-8816）：若 `mBodyHealth>=1800 || BOSS` → `TakeDamage(1800,18U); return;`；否则 `if (... || IsFlying() || !mHasHead)` 分支（8712-8730）：**不是 Charred 动画，而是 `SetAnimRate(0)`、`mZombiePhase=PHASE_ZOMBIE_BURNED; mPhaseCounter=300; mJustGotShotCounter=0; DropLoot(); if (BALLOON) BalloonPropellerHatSpin(false);`**。之后 `Update` 的 BURNED → `UpdateBurn`（4302-4309）：`mPhaseCounter--; if 0 DieWithLoot()`。对气球 300 tick（3 s）后死。

### [W] 外部证据

- PvZ fandom/wiki.gg Balloon Zombie 概念条目（SCOPE §5.2 的 URL）只作索引，不足以定 flags；flags 全来自 [S] 表。未找到独立一手来源。

### 结论

- **CONFIRMED（[S]）**：可击飞行的有 Cactus 高态(2)、Cattail(11)、Cherry/Jalapeno/Cob/Doom(127)；普通/lobbed/Squash(13) 打不到飞行；Ice-shroom **只 chill 2000、不 freeze、不扣血**；Cherry/Jalapeno/Doom/Cob 对飞行走 ApplyBurn→BURNED(300 tick) 后死；LandFlyer 在 pool 行立刻 DieWithLoot；Blover 只设 FLYING 的 mBlowingAway。
- **UNVERIFIED（[O]）**：1.0.0.1051 的 20 飞行血/这些 flags 未逐条反编译；[S] 与 1.0.0.1051 的 zombie_defs 数值一致是唯一旁证。

### 对实现的具体要求 / 测试

1. 伤害先用 `EffectedByDamage` 判 flags（不是先取血）：只有 `DAMAGES_FLYING` 能选到 `IsFlying()` 的 Balloon；`GetRectOverlap` 是 X-only，不要擅自加 Y 排除。
2. 飞行血 20 独立 body；打空→LandFlyer：非 pool→POPPING→(anim)→WALKING；pool→DieWithLoot。`DAMAGE_DOESNT_LEAVE_BODY` 只决定是否 POPPING，pool 的 DieWithLoot 无条件。
3. Ice-shroom：对 Flying 必须先 ApplyChill 再被 CanBeFrozen 拦下；不要给冰冻或 20 伤害；不要清 mChilledCounter。
4. Ash 用 flags 127 + ApplyBurn（BURNED 300 tick，DieWithLoot），不是直接 Die；BurnRow 时 RemoveColdEffects + 烧 ladder。别把 Squash/lobbed 的 13 误给 flying。
5. Blover 只 FLYING；mBlowingAway 加 +10 px/tick 并在 mX>850 才 DieWithLoot；不要立刻删对象。

测试：flag 表单元组（Cactus 2/1、Squash 13、lobbed 13）；row2/3 的 Balloon 设 flyingHealth=20 用 Cactus 高态打一次→立刻 DieWithLoot（非 pop→walk）；row0→POPPING→WALKING。Ice：mChilledCounter=2000、mIceTrapCounter=0、mFlyingHealth 仍 20，速度减半；落地后再 Ice 才冻。Cherry/Jalapeno/Doom：变 BURNED、counter300，300 tick 后死。Blover：同屏 FLYING 与 POPPING 各一，只 FLYING 得 mBlowingAway；x 每 tick +10；x>850 后才 dead。

---
## 9. H — Stormy Night：DrawWeather / 计时 / 雨 / 闪电视觉精确参数

**问题（SCOPE §7.7、§4.2）**：mChallengeStateCounter 的初值先后是 100 还是 400？雨/闪电的绘制公式与节拍？暂停怎么处理？

### [S] 状态机与初值（顺序很重要）

- 常量 `STORM_FLASH_TIME = 150`（Challenge.cpp:65）；state 枚举 `STATECHALLENGE_STORM_FLASH_1/2/3`（ConstEnums.h:158-160）。
- `Challenge::InitLevel()`（Challenge.cpp:117-129）：`if (IsStormyNightLevel()) { mChallengeState=STATECHALLENGE_STORM_FLASH_2; mChallengeStateCounter=100; PlayFoley(FOLEY_RAIN); }`
- `CutScene::AnimateBoard`（CutScene.cpp:1262-1267）：`if (IsStormyNightLevel() && (mCutsceneTime == TimePanRightEnd−1000 || mCutsceneTime == TimePanLeftEnd)) { mChallengeState=STATECHALLENGE_STORM_FLASH_2; mChallengeStateCounter=310; }`（两个时刻各覆盖一次）
- `Challenge::StartLevel()`（Challenge.cpp:200-204）：`if (IsStormyNightLevel()) { mChallengeState=STATECHALLENGE_STORM_FLASH_1; mChallengeStateCounter=400; }`
- **调用顺序**：Board::InitLevel 末尾 `mChallenge->InitLevel()`（Board 1552）→ intro 的 CutScene → LawnApp::StartPlaying（LawnApp 373-378）→ Board::StartLevel → mChallenge->StartLevel（Board 1660）。**所以 PLAYING 的第一帧是 FLASH_1 / counter=400**；“100”只在 InitLevel 后、被 310/400 覆盖前短暂存在。
- `UpdateStormyNight()`（1712-1762）由 `Challenge::Update()` 开头调用（1890-1893），**在 `if (mBoard->mPaused)` return 之前**（1895-1903）→ 暂停时仍跑（有专特判）。其余 Challenge::Update 的雨/传送带等都在 pause 检查之后。
- 暂停特判（1714-1724）：若 `mBoard->mPaused`：`if (mChallengeStateCounter == 1) return;`（保持 1，不归零不换态）；`if (mChallengeStateCounter == 150 && mChallengeState == FLASH_1) { mChallengeStateCounter = 1; return; }`。否则与运行态一样 decrement 等。
- 每 tick：`mChallengeStateCounter--;` 然后：
  - 若 `counter==300 && state∈{1,2}` 或 `counter==150 && state∈{1,3}` → `PlayFoley(FOLEY_THUNDER)`（1727-1731）。
  - 若 `counter>0` → return。
  - ==0 后：场景 `SCENE_ZOMBIES_WON` → counter = 150 + RandRangeInt(−50,50)（100..200），state=FLASH_3；
  - 否则若 scene≠PLAYING → state=NORMAL, counter=0；
  - 否则（PLAYING）：若场上有 YETI（`CountZombieByType(ZOMBIE_YETI)>0`）→ counter = 150 + RandRangeInt(200,300)（350..450）；否则 `aMaxDur = Rand(2) ? 400 : 750` → counter = 150 + RandRangeInt(300,aMaxDur)（450..550 或 450..900）；state = RandRangeInt(1,3)（1..3 均匀整数）。（1749-1761）
- 单位 100Hz（同上）。注意 `UpdateStormyNight` 在 Board::Update 的 Board::mPaused 分支里也会被调用（Board 5740-5745 → mChallenge->Update()）；而 UpdateGame 的其它逻辑不跑。

### [S] 绘制顺序（Board.cpp）

- `Board::Draw` 的渲染列表：`if (StageHasFog())` 加 `RENDER_ITEM_FOG`，layer `RENDER_LAYER_FOG`（6355-6362）；`if (IsStormyNightLevel() || GAMEMODE_CHALLENGE_RAINING_SEEDS)` 加 `RENDER_ITEM_STORM` 同为 `RENDER_LAYER_FOG, z=3`（6359-6362）→ 渲染 switch: `RENDER_ITEM_FOG → DrawFog`（6548-6550）；`RENDER_ITEM_STORM → mChallenge->DrawWeather(g)`（6552-6554）。因为 4-10 `StageHasFog()==false`（8760-8763：`!IsStormyNightLevel()` 直接 false）→ 没有 fog 层，只有 STORM。**
- `Challenge::DrawWeather`（2777-2784）：`if (IsStormyNightLevel() || RainingSeeds) DrawRain(g); if (IsStormyNightLevel()) DrawStormNight(g);`。

### [S] DrawRain（2786-2834）

- 提前两条件：`if (mBoard->mCutScene->IsBeforePreloading() || !mApp->Is3DAccelerated()) return;` → **software 渲染（非 3D 加速）不画雨**，intro 预载前不画。
- `aBoardOffsetX = mBoard->mX / 100 * -100`（整数除法；把棋盘平移按 100px 取整）。
- `const uint32_t aTime = mBoard->mEffectCounter;`（Board::Update 中在非 time-stop 时 ++，5799；所以 time-stop 冻结雨动画）。
- 远雨（w=100、h=100、不缩放）：`aTimeOffsetXEst = AnimateCurve(0,100, aTime%100, 0,−100,LINEAR)`（即 −(aTime%100)）；`aTimeOffsetYEst = AnimateCurve(0,20, aTime%20, −100,0,LINEAR)`（−100 + 5*(aTime%20)）。for `aHorCnt=9..1, aVerCnt=7..1`（9×7=63张）：`g->DrawImage(IMAGE_RAIN, aTimeOffsetXEst+100*aHorCnt+aBoardOffsetX, aTimeOffsetYEst+100*aVerCnt)`。
- 近雨（scale=1.5）：`aTimeOffsetXCls = AnimateCurve(0,161,aTime%161,0,−100,LINEAR)`；`aTimeOffsetYCls = AnimateCurve(0,33,aTime%33,−100,0,LINEAR)`；for `aHorCnt=0..8, aVerCnt=0..6`：`PvzpDrawImageScaledF(IMAGE_RAIN, (aHorCnt*100+aTimeOffsetXCls)*1.5 + aBoardOffsetX, (aVerCnt*100+aTimeOffsetYCls)*1.5, 1.5,1.5)`。→ 远雨 1 px/tick 横、5 px/tick 纵；近雨 −100/161×1.5 ≈ 0.93 px/tick 横、100/33×1.5≈4.55 px/tick 纵；周期分别 100/20 与 161/33 tick。
- **UpdateRain**（4826-4854）：Challenge::Update 里在 pause 检查之后（1905-1908），所以暂停不 decrement。`mRainCounter--; if (<0 && !IsBeforePreloading()) { …三组 REANIM_RAIN_SPLASH / RAIN_CIRCLE … ; mRainCounter=RandRangeInt(10,20); }`。三组：
  1. x∈[40,740], y∈[90,240]：`REANIM_RAIN_SPLASH`，alpha=RandRangeInt(100,200)，scale=RandRangeFloat(0.7,1.2)；
  2. x∈[40,740], y∈[290,410]：`REANIM_RAIN_CIRCLE`；
  3. x∈[40,740], y∈[450,580]：`REANIM_RAIN_SPLASH`，alpha 100..200，scale .7..1.2。
  **⚠ [S] 的可疑 bug（端口/原版差异待证）**：4826-4852 里第 2 组新建 circle 后，紧接着写的 `aSplashReanim->mColorOverride=Color(255,255,255,RandRangeInt(50,150)); aSplashReanim->OverrideScale(0.7..1.1)` 仍然写给第 1 组的 splash（变量没换成 circle）；所以 [S] 实际把第一个 splash 的 alpha/scale 覆盖成 50..150/.7..1.1，而 circle 用默认。本报告不建议照抄这个覆盖；应记录为“wait for original verification”。**
- 雨全部由 effectCounter 相位驱动；`mRainCounter` 在存档里（SaveGame.cpp:738）。

### [S] DrawStormFlash（2766-2775）与 DrawStormNight（2836-2865）

`DrawStormFlash(g, theTime, theMaxAmount)`：
`~
MTRand aDrawRand = MTRand(mBoard->mMainCounter / 6);
int aDarkness = AnimateCurve(150, 0, theTime, 255 - theMaxAmount, 255, CURVE_LINEAR) + aDrawRand.NextNoAssert(64) - 32;
g->SetColor(Color(0,0,0, clamp(aDarkness,0,255)));
g->FillRect(-1000,-1000,2800,2600);
g->SetColor(Color(255,255,255, AnimateCurve(150,75,theTime,theMaxAmount,0,CURVE_LINEAR)));
g->FillRect(-1000,-1000,2800,2600);
`
- 也就是说：一个（几乎全屏的 2800×2600，原点 −1000,−1000）黑色遮罩 alpha = 线性(从 150 到 0 的时刻) + (以 mMainCounter/6 为 seed 的 MT19937 的 next(64)−32)（**每 6 个主循环 tick 变一次噪点**），clamp 0..255；再叠一层白色遮罩 alpha = 在 theTime 从 150→75 区间里由 theMaxAmount→0（线性）的淡出。注意第一条的 150→0 的时间反向：theTime 小（=0）时 alpha=255−maxAmount? 让我算：PvzpAnimateCurve(aStart=150,aEnd=0, age=theTime): aWarpedAge=(theTime−150)/(0−150)=1−theTime/150；clamp。→ 在 theTime=0：aWarpedAge=1→ end=255；在 theTime=150：0→ start=255−maxAmount。**所以 theTime 越小（倒计时尾声）底色越黑、theTime 接近150时更亮（当 maxAmount=255 时起始 alpha=0）。** 第二条 theTime 150→75 从 maxAmount 到 0（theTime≤75 时 alpha=0）为白色叠层。要按源码原样搬。
- `DrawStormNight` 的分派（2837-2861）：
  - `state==FLASH_1 && counter<300`：若 `counter>150` → `DrawStormFlash(g,counter−150,255)`；否则 → `DrawStormFlash(g,counter,92)`。
  - `state==FLASH_2 && counter<300` → `DrawStormFlash(g, counter/2, 255)`（整数除）。
  - `state==FLASH_3 && counter<150` → `DrawStormFlash(g, counter, 255)`。
  - else → `g->SetColor(Color::Black); FillRect(-1000,-1000, BOARD_WIDTH+2000, BOARD_HEIGHT+2000)`（整屏黑，然后下面重画 UI）。
  - 无论哪支最后都 `mBoard->DrawUIBottom(g); mBoard->DrawTopRightUI(g);`（把 UI 从黑层上救回来）。
- **初值实例**：PLAYING tick1：state=FLASH_1, counter=400 → 到 counter=300（100 tick 后）前，DrawStormNight 走 else → 全黑（在 FOG 层→所以场景全黑，只有 UI 亮）；counter 从 300 开始 `FLASH_1 counter<300` 分支，counter 299..151 → DrawStormFlash(counter−150,255)（theTime 149..1）；counter 150 时 thunder Foley；150..0 → DrawStormFlash(counter,92)（暗场亮度 max92）。counter==0 → 下一次 seed 出新 state/counter。
- 屏幕上 UI 的绘制：在 storm 的 FOG layer z=3 之后还有 RENDER_ITEM_SCREEN_FADE 等；雨/闪都只压在 board 之上，不压 UI（它最后 DrawUIBottom/TopRightUI 重画）。

**外部证据 [W]：0（未找到）**——没有找到 Stormy Night 雨/闪电视觉参数的植吧/PDF/wiki 直接句段；以上均为 [S] 源码。

### 结论

- **CONFIRMED（[S]）**：所有初值顺序、状态机、计时阈值、雨/闪电公式与暂停特判均在上述行；PLAYING 的首态为 FLASH_1/400（不是 100）。雨只有 3D 加速才画；近 1.5× 缩放、9×7 瓦片、周期 100/20 与 161/33；闪电黑 alpha 含 `MTRand(mMainCounter/6)` 的 0..63−32 抖动、白 alpha 150→75 淡出、maxAmount 92/255 两档。4-10 无雾（StageHasFog 在 IsStormyNight 上直接 false）。
- **UNVERIFIED（[O]）**：这些参数未在 1.0.0.1051 exe 中反编译确认；雨的第 2 组 splash/circle 覆盖在 [S] 明显疑似 bug（需原版核对）；[S] 中 mEffectCounter 的递增在 time-stop 外还受 mTimeStopCounter>0 提前 return 影响。

### 对实现的具体要求

1. 不要用“每 N 秒闪电一次”的简化状态机；实现上面四个状态的 countdown、随机区间、YETI 分支、ZOMBIES_WON→FLASH_3、暂停特判（150/1）。
2. 雨是 shader 还是 sprite 瓦片都要满足：9×7 瓦片、远 100px/周期 100 横 & 20 纵、近 ×1.5 且周期 161/33、要用 mEffectCounter 的相位（不是 mMainCounter）。软件渲染不画雨这一条可以按你自己的画质策略决定，但若宣称“原版 1.0.0.1051 一致”就要复现“software 不画雨”的条件。
3. DrawStormNight 的 else 整屏黑与之后重画 UI 的次序要一致；UI 不应被闪电压黑（除非原版 UI 重画前的瞬间）。
4. 雨 splash：每次触发三组（splash/circle/splash）位于三个 y 带；间隔 RandRangeInt(10,20) tick。**不要**复制 [S]4814-4851 的属性覆盖 bug，等原版核对 circle 的参数。
5. 4-10 首帧由 StartLevel 的 FLASH_1/400 开始（不是 InitLevel 的 2/100）；intro 时由 CutScene 的 2/310 覆盖；测试用 tick 级断言。

### 测试建议

- 固定随机种子，断言 StartLevel 后首 tick state=FLASH_1 counter=400；tick 100 → 300（触发 thunder）；tick 250 → 150（再次 thunder）；tick 400 → counter 归 0 后新 state∈1..3 且 counter 落在合法区间（无 Yeti：450..550 或 450..900，Yeti 350..450，ZOMBIES_WON 100..200）。
- 暂停：counter=1 时 pause 30 tick 仍 1；FLASH_1 counter=150 且 pause：设 1 并维持；unpause 后从 1→0→换态。
- 雨：mEffectCounter=0/50/100/161 时两层瓦片的 offset 与周期；9×7 数量；`Is3DAccelerated()==false` 时 0 次 DrawImage(IMAGE_RAIN)。
- 闪电：给出已知 mMainCounter（如 600 → seed 100）、theTime=149/75/1 时的黑 alpha 与白 alpha 值；FLASH_2 的 counter/2 截断；FLASH_1 在 151→150 的 max 切换（255/92）这一帧是重点。

---
## 10. I — Intro / Cutscene / Dave 台词（801/2500/1101）、street preview、背景4行高

**问题（SCOPE §7.10、§4.4）**：4-1/4-5/4-10 的 intro 在首次/重玩怎么分支？Dave 台词何时出现？street preview 的类型与容量？背景 4 的 6 行与行高？

### [S] Dave 台词分支（CutScene.cpp:737-827，核心 778-789）与 first-time 语义

`CutScene::StartLevelIntro()` 从 737 起的 if/else 链（只摘 W4）：
```C++
737 if (IsFirstTimeAdventureMode() && aLevel == 11)       mCrazyDaveDialogStart = 201;
...
753 else if (IsWallnutBowlingLevel() && IsAdventureMode()) { ... }
...
778 else if (IsFirstTimeAdventureMode() && aLevel == 31) mCrazyDaveDialogStart = 801;
782 else if (IsScaryPotterLevel() && IsAdventureMode())   mCrazyDaveDialogStart = 2500;
786 else if (IsStormyNightLevel() && IsAdventureMode())   mCrazyDaveDialogStart = 1101;
790 else if (IsFirstTimeAdventureMode() && aLevel == 41)  mCrazyDaveDialogStart = 1201;
...
798 else if (!IsFirstTimeAdventureMode() && aLevel == 1)   mCrazyDaveDialogStart = 1601;
```
- `IsFirstTimeAdventureMode() = IsAdventureMode() && !HasFinishedAdventure()`（LawnApp.cpp:2456-2459；HasFinishedAdventure 2451-2454=`mFinishedAdventure>0`）→ **“首次”指整轮冒险还没通关，不是“第一次尝试这一关”**。通关一轮（finishedAdventure≥1）后重玩 4-1→不再是 first-time→**801 不再出现**。
- **4-5 的 2500 与 4-10 的 1101 没有 IsFirstTimeAdventureMode 条件**，只要 IsAdventureMode → **每次重玩（含通关后的二周目）都出现**。4-2..4-4、4-6..4-9 没有任何分支 → 永远无 Dave 台词。
- `IsScaryPotterLevel()`（LawnApp 2117-2123）= ScaryPotter 模式或 (IsAdventureMode() && mBoard->mLevel==35) → **含 adventure 4-5，且不限首次**。`IsStormyNightLevel()`（2125-2134）= Stormy 模式或 adventure level==40 → 同理含 4-10 重玩。
- 对话结束后 `mCrazyDaveDialogStart` 被置 −1（CutScene 1098-1102 / 2059-2061），所以下一次 StartLevelIntro 时是 −1（构造初值 113）。`if (mCrazyDaveDialogStart != −1) mCrazyDaveTime = TimeEarlyDaveLeaveEnd − TimePanRightStart = 4000−1500 = 2500`（55-60、828-835）；final boss 额外 +4000（831-834）。
- `mCrazyDaveTime>0` 时 intro 不会 Cancel（859-862 只取消“非滚动且无对话”的场合），因此 4-5 每次进入都会跑完整 Dave 对话（非滚动过场），4-10 每次也会跑完整 Dave 对话（滚动过场）；4-1 首次 801 也一样，但 4-1 重玩无 801 且不是非滚动过场→走普通滚动 intro。**IsNonScrollingCutscene（CutScene 619-633）只对 4-5 为 true**（IsScaryPotterLevel 在列表 627）。**4-10 不在该列表 → false（仍按滚动 intro 走，只是 Dave 1101 的 mCrazyDaveTime>0 使 859-862 不 CancelIntro）**；4-1 也不是非滚动。
- 4-5 的 `mReadySetPlantTime=0`（708-719 列表含 IsScaryPotterLevel）；4-1 首次<=2 才 0；否则 = TimeReadySetPlantEnd−TimeReadySetPlantStart=7830−6000=1830。**→ 4-1 首次不是 0，是 1830（只有 1、2 关是 0）。**
- **house label（871-907）**：Adventure 时若 background 是 DAY 或 NIGHT → `PLAYERS_HOUSE`；POOL 或 FOG → `PLAYERS_BACKYARD`。**所以 4-5（NIGHT，见 §J）是“HOUSE”，4-1..4-4、4-6..4-10（FOG）是“BACKYARD”**——SCOPE 一句“fog→BACKYARD”对，但别把 4-5 也当 BACKYARD。非 adventure 则用 challengeName。
- intro 的音乐（909-932）：4-1..4-4 的普通 intro：`mCrazyDaveTime>0` 则 TITLE_CRAZY_DAVE_MAIN_THEME，否则 CHOOSE_YOUR_SEEDS；注意这里有非 first-time 的差异（由 mCrazyDaveTime 决定）。
- **intro 结束时**：`mCutsceneTime >= aTimeStart` → `ShowShovel(); mApp->StartPlaying();`（1419-1430）；StartPlaying 中 `mBoard->StartLevel(); mGameScene=PLAYING;`（LawnApp 373-378）。`CancelIntro()`（940-1021）只用于 `IsNonScrollingCutscene() && mCrazyDaveTime==0`（859-863）或其它提前取消处；它会把 `mFogBlownCountDown` 清 0、mFogOffset=0（1009-1013），并在非 ChallengeWithoutSeedBank 时把 seedBank 移到 (10,0)。
- **1.0.0.1051 [O] 交叉**：本轮反编译 0x43a900 确认其中的立即数有 `0x321(801)、0x9c4(2500)、0x44d(1101)` 等，和上面的分支数完全同址；并确认 `param_1[6] = (((DAT_006aa26c − mSodTime) − mGrave) − mLawnMower) + 2000`（= mFogTime 的公式，CutScene 837-844）与 final-boss `param_1[7]=4000`。因此 Dave 索引在 1.0.0.1051 也是 801/2500/1101（[O] CONFIRMED）。**重玩/首次的 IsFirstTime 判定函数内部逻辑未在 [O] 逐行核对**；按 [S] 必须用“整轮是否通关”的 flag，不要用“关卡是否第一次见”。

### [S] street preview：类型、容量、4-10 的 18

`CutScene::PlaceStreetZombies()`（496-592）：
1. 统计 `mZombiesInWave[0..mNumWaves)` 里出现的每种僵尸（505-542），**跳过 FLAG_ZOMBIE**（520-523）、**跳过 YETI 除非 IsStormyNightLevel**（524-527）、**跳过 BOBSLED 除非 BOBSLED_BONANZA**（528-531）；BUNGEE/BOBSLED 每类计数强制 ≤1（537-540）。因此它不是“allowed 列表”，而是**本关实际生成的逐波名单**（含随机 spend 选出来的个体）→ 会随 RNG 种子/是否 first-time（波数）变化。
2. Last Stand 额外保证每种 allowed 至少 1（545-554，不含 Yeti）。
3. **若 `StageHasPool()` → `aZombieTypeCount[ZOMBIE_DUCKY_TUBE]=1`（555-558）**：fog 背景 StageHasPool=true（Board 8734-8737）→ **所有雾关（4-1..4-4、4-6..4-10，含 4-10 Stormy FOG 背景；4-5 NIGHT 没有）都额外塞 1 只 Ducky Tube 预览**。它并不在 allowed、也不会真的生成（CanZombieSpawnOnLevel 不含）；只在街道图片里出现。**注意这个增加在 aTotalZombieCount 统计之后**（505-542 的 total 不含它）。
4. **容量**（560-569）：
```C++
560 bool aZombieGrid[5][5] = {{ false }};
561 int aPreviewCapacity = 10;
562 if (IsLittleTroubleLevel()) aPreviewCapacity = 15;
566 else if ((IsStormyNightLevel() && IsAdventureMode()) || IsMiniBossLevel())
568   aPreviewCapacity = 18;
```
→ **4-1..4-4、4-6..4-9：10；4-5：10（不是 LittleTrouble/MiniBoss/Stormy）；4-10：18（Stormy adventure）；4-10 的 Stormy challenge 模式：10**（条件是 `IsStormyNightLevel() && IsAdventureMode()`）。4-1/4-5/4-10 的 preview 容量不是 “18 对所有 4-x”。
5. 名额：2×2 巨人/红眼与 ZAMBONI 先放（574-578）；其余 `aZombiePreviewNum = aZombieTypeCount[type] * aPreviewCapacity / aTotalZombieCount`，clamp 1..count（583-585）；Bungee/Bobsled 计数已压为 1。排布用 5×5 的 `aZombieGrid`（560）→ 25 格是硬上限（2×2 占 4 格）。
6. **4-10 的 Yeti**：首轮无 Yeti → 本来也不在 mZombiesInWave；重玩若 CanSpawnYetis、且 aWave==mNumWaves/2 的 Yeti 被放进去 → preview 才会因为 524 的 Stormy 例外把它算进去。

### [S] 背景 4 / 6-row / 行高

- `PickBackground`（Board 871-1013）：adventure ≤30 用对应背景；**31..40 中，若 IsScaryPotterLevel()（4-5）→ BACKGROUND_2_NIGHT（888-891），否则 ≤40 → BACKGROUND_4_FOG（892-895）**。所以 4-5 NIGHT、无雾无池；4-10 FOG 图但 StageHasFog=false（由 IsStormyNight 使 8760-8763 false）。
- `mPlantRow`（1015-1075）：FOG 与 POOL/ZOMBIQUARIUM 同：`[NORMAL,NORMAL,POOL,POOL,NORMAL,NORMAL]`（1054-1062）→ **6 行，其中 2、3 是 pool（StageHasPool）**；NIGHT（4-5）：`[NORMAL×5, DIRT]`（1045-1052）→ 有效 5 行 + 底部 dirt 行（不可种植）。
- `StageHasPool()` = BACKGROUND_3_POOL || BACKGROUND_4_FOG（Board 8734-8737）→ **fog 是 6 行池图，StageHasPool=true 与 StageHasFog 不同**。
- 行高（Board 8943-8995 的 GridToPixelY/GetPosYBasedOnRow）：`StageHasPool() → aY = row*85 + LAWN_YMIN(=80)`；否则 `row*100 + 80`；Roof 另有斜坡。`GridToPixelX = col*80 + LAWN_XMIN(=40)`（8926-8940）。`PixelToGridY` 对 pool 用 /85 clamp 0..5，对非 pool 用 /100 clamp 0..4（8910-8917）。**背景4：6 行、85px 行距、y=80+85*row（row 0..5）；4-5 NIGHT：y=80+100*row（row 0..5，其中 row5 dirt）。** 横向 80 px、x=40+80*col 两个背景一致。
- fog 的 mGridCelFog 第 7 行（y=6）的绘制位置 = 6*85+20=530（DrawFog 7420）；它与实际植物行的 85 步进一致。别把“6-row”当成“只有 6 个 fog 行”：雾数组是 7 行（6+1）。

**外部证据 [W]：0（未找到）**——街景 preview/行高/首次重玩没有找到直接外部句段；[O] 已确认的只有 Dave 索引（0x43a900）。

### 结论

- **CONFIRMED（[S] + [O] 部分）**：801 仅 first-time（整轮未通关）且 level31；2500/1101 每次 adventure；4-5 2500、4-10 1101；4-1 重玩无对话；house label 4-5=HOUSE，其余 W4= BACKYARD；preview capacity 10（默认）/15（LittleTrouble）/18（Stormy adventure 或 MiniBoss）；fog 关（StageHasPool）preview 额外 1 Ducky Tube；4-10 首轮无 Yeti 也无 Yeti preview；背景 4=6行 85px 行高 y=80+85r，NIGHT=100px。
- **UNVERIFIED（[O]）**：preview 的 Ducky Tube 额外项、容量 18 等没有在 1.0.0.1051 exe 里逐字确认；只在 [S] 读到（1.0.0.1051 的 StartLevelIntro [O] 只覆盖 Dave 索引/计时部分）。进入游戏的具体 intro 数值（camera keyframes、streetZombies 的固定坐标）仍未解；只能按实际 mZombiesInWave+RNG 生成。
- **更正 SCOPE**：SCOPE §4.4/§7.10 说“houseLabel for fog → BACKYARD”对，但要补“4-5 是 HOUSE”；“preview capacity 18”不是所有 4-10 模式（只 stormy adventure；challenge 仍 10）也不是所有 4-x（默认 10）。4-10 首轮 preview 因无 Yeti 不会出现雪人。

### 对实现的具体要求 / 测试

1. intro 的 v3 Dave 索引按 **(isFirstTimeAdventure, level, isAdventure)** 决定（801 依赖 first-time；2500/1101 依赖 isAdventure），不能只看 level。要保存 mFinishedAdventure（或等价）以区分一轮通关后的重玩。
2. 重玩（finishedAdventure≥1）时 4-1 没有 801；4-5/4-10 仍有 2500/1101。测试三种 profile：全新(level31)、通关过一次回到31、直接跳到35/40。
3. 4-5 houseLabel="PLAYERS_HOUSE"；fog关="PLAYERS_BACKYARD"。4-5 的 mReadySetPlantTime=0；4-1 首次不是 0，是 1830（见上）。
4. preview：从实际 mZombiesInWave 统计（排除 FLAG；Yeti 仅 stormy；bobsled 仅 bonanza；bungee/bobsled 上限1）；加 `StageHasPool → ducky_tube+1`；capacity=10/15/18 按上面；5×5 grid 摆放。不要把 allowedZombies 直接当 preview。
5. 背景：4-5 NIGHT 5有效行 100px 行距；其他 W4 FOG 6行 85px；StageHasPool=true 但 StageHasFog 只在 4-10 为 false。x=40+80col，y=80+85row（fog）。
6. 测试固定 preview 种子：4-10 首次前 20 波（容量18）应不会出现 YETI；4-1 必有 DUCKY_TUBE 预览（StageHasPool）且没有 CACTUS/BLOVER 等未解锁僵尸。

---
## 11. J — 4-4 Taco 语义、4-9 note4（v3 字段）、4-10 无 Yeti / CABBAGE_PULT 奖励

**问题（SCOPE §7.11）**：Taco 只是展示吗？note4 的 v3 字段？4-10 首轮无 Yeti 与 Cabbage-pult 元数据？

### [S] 4-4 Taco：一个会被下一关商店兑现的“magic taco”

1. 通关 4-4（mBoard->mLevel==34）→ `UpdatePlayerProfileForFinishingLevel()`（LawnApp.cpp:1302-1327）先 `SetLevel(35)`（1318-1321）；随后 `if (!HasFinishedAdventure() && mBoard->mLevel == 34) mPlayerInfo->mNeedsMagicTacoReward = 1;`（1323-1326）。
2. AwardScreen（aLevel=mPlayerInfo->GetLevel()=35）→ `else if (aLevel == 35) { DrawBottom(g,"[FOUND_TACO]","[TACO]","[TACO_DESCRIPTION]"); DrawImage(IMAGE_TACO, BOARD_WIDTH/2−w/2, 160); }`（AwardScreen.cpp:379-383）。不进入 DrawAwardSeed。**这条只走 AwardScreen 的“新奖励展示”，不会发种子**（4-4 的 GetAwardSeedForLevel(34) 本可=28 Split Pea，但被 35 分支短路）。
3. **真正兑现**：下一次从 GameSelector 开始 level 35 时（注意是 **下一关 4-5 开始前**，不是 4-4 立即）：`if (mPlayerInfo->mNeedsMagicTacoReward && mLevel == 35) { StoreScreen* s = ShowStoreScreen(); s->SetupForIntro(601); s->WaitForResult(true); PreNewGame(ADVENTURE,false); return; }`（GameSelector.cpp:775-782）。StoreScreen 的 Dave 对话走到消息 **603** 时：`mPlayerInfo->mNeedsMagicTacoReward=false; WriteCurrentUserConfig(); PlaySample(SOUND_DIAMOND); AddCoin(80,520,COIN_DIAMOND,COIN_MOTION_FROM_PRESENT);`（StoreScreen.cpp:1110-1118）。→ **Taco = 4-4 的 magic-taco 奖励 flag，在进 4-5 前触发商店对话并换成 1 颗钻石**；不是可种植物/消耗品。若已 HasFinishedAdventure，通关 4-4 不再置 flag（重玩不触发）。
4. 相关原版文案（项目本地 zh_CN 资产可查）：[TACO] 玉米卷；[FOUND_TACO] 你发现了一个玉米卷！；[TACO_DESCRIPTION] 你准备拿这个玉米卷做什么呢？——不是“taco 吃掉加 buff”。（[S] 资源里没有 [FOUND_TACO] 等英文文本；AwardScreen 的 key 是硬编码。）

### [S] 4-9 note4 的 v3 字段

- AwardScreen 判定：`aLevel==40` → 画 `IMAGE_BACKGROUND2` -700,-300 2800x1200；`IMAGE_ZOMBIE_NOTE` 80,80；`IMAGE_ZOMBIE_NOTE4` 102,117；`[FOUND_NOTE]` 顶标题（AwardScreen.cpp:384-390）；`IsPaperNote()`（255-262）对 aLevel==40 为 true。`CheckForGameEnd` 对 4-9：首轮 aLevel39 落 1431-1433 的 ShowAwardScreen，所以首轮会显示。**
- **legacy 4-9.json:390-411 的 reward 已经是 note4 的完整元数据，且与源码逐项对得上**：kind="note"、seeds=[]、money=0、dropTexture "ZombieNoteSmall.png"、dropPickupEffect "award_pickup_arrow"、fade "black"、awardMusic ""、awardTitleKey "FOUND_NOTE"、noteId "note4"、noteBackgroundTexture "background2.jpg"、noteBackgroundX/Y −700/−300、noteBackgroundWidth/Height 2800/1200、notePaperTexture "ZombieNote.png"、notePaperX/Y 80/80、noteTextTexture "ZombieNote4.png"、noteTextX/Y 102/117。**原样迁 v3 即可（v3 reward schema 仍是 LevelRewardDefinition，3-9 已用过这些字段）。**
- 对照 3-9（3-9.json:659-679）：背景 background1、noteText "ZombieNote3.png"、noteTextX 120、noteTextY 117、noteId note3——**4-9 不是照抄 3-9 的数值**（背景/墨迹 X 有差）。AwardScreen 走的是按 aLevel 的硬编码；v3 项目用数据时这三个值必须按 4-9 的数值。

### [S] 4-10 首轮必须无 Yeti；CABBAGE_PULT 奖励元数据

- **无 Yeti**：`CanSpawnYetis()`（LawnApp.cpp:2423-2427）= `HasFinishedAdventure() && (mFinishedAdventure>=2 || mPlayerInfo->mLevel >= 40)`。首轮 mFinishedAdventure=0 → false。`GetIntroducedZombieType`（Board 2381-2397）只有 `(type!=YETI || CanSpawnYetis()) && startingLevel==mLevel` 才返回 → 首轮 level40 → **ZOMBIE_INVALID**（无 intro）。`PickZombieWaves` 的 Yeti 分支（728-734）只有 intro==YETI 才可能；`PutInMissingZombies` 明确跳过 YETI（593）。`AddZombieInRow` 的 Zombologist（2645-2648）只在 level==40 且 Yeti 生成时给，首轮不会。
- 重玩（首轮 FinishedAdventure）时：mLevel>=40 成立 → CanSpawnYetis true；Yeti 在 `aWave == mNumWaves/2` 且 !mSawYeti 时 intro 一个（728-734）；不进 final missing。**重玩波数会 +10**（PickZombieWaves 612-615：20→30）→ 所以二周目 4-10 是 30 波，Yeti 在 index15。
- **4-10 的奖励其实是 in-level 掉落的 seed-packet coin（不是 AwardScreen 的 seed 页）**：
  - 完成 4-10 → `UpdatePlayerProfileForFinishingLevel` FINAL_LEVEL 分支 → `SetLevel(1); mFinishedAdventure++`（LawnApp.cpp:1308-1317）→ AwardScreen 读到的 `mPlayerInfo->GetLevel()` 是 **1**，不是 41 → 走 `else if (aLevel == 1 && HasFinishedAdventure())` → `WIN_MESSAGE1` / `SILVER_SUNFLOWER_TROPHY`（AwardScreen.cpp:403-407），不是 DrawAwardSeed。**SCOPE §2.0 的 “aLevel=41 → DrawAwardSeed(40)=32 Cabbage” 对 AwardScreen 是错的**。
  - 但 Cabbage 奖励仍在：`Zombie::TrySpawnLevelAward`（Zombie.cpp:7190-7281；mLevel<=50 adventure）对 4-10（level40）：不是 9/19/29/39/49（note），不是 50，!HasFinishedAdventure，不是 4/14/24/34/44 → 落到 **else `CoinType::COIN_FINAL_SEED_PACKET`**（7223-7230 的 else）。`Coin::GetFinalSeedPacketType()`（Coin.cpp:792-800）= `GetAwardSeedForLevel(mBoard->mLevel=40)`=**32(CABBAGE_PULT)**；`Coin::Draw` 881-887 用 `DrawSeedPacket(aSeedType)` 画出这张卡；`mWidth/mHeight=IMAGE_SEEDS cel`（Coin 135-140）。→ **4-10 的 Cabbage 奖励是战斗中最终波最后一只掉落的“最终种子包 coin”（在关卡内可见、要点），随后 AwardScreen 才显示银色向日葵奖杯。** 4-4 的 Taco 也同理有 in-level `COIN_TACO`（Zombie.cpp:7219-7221，mLevel==34）**再加** AwardScreen 的 Taco 页与 magic flag。实现时两条都要有，别只做 AwardScreen。
  - 这也修正了我上一版草稿：不是“4-10 没有 Cabbage 奖励”，而是 **Cabbage 不在 AwardScreen 的 seed 页里**（在关卡内 coin）。1.0.0.1051 是否同样走 coin 未反编译，但 [S] 路径自洽。
- 若 v3 需要保留“奖励种子 #32 元数据”：SeedType=`SEED_CABBAGEPULT = 32`（ConstEnums.h:1070）；PlantDefinition（Plant.cpp:82）：cost 100、refresh 750、SUBCLASS_SHOOTER、launchRate 300、mPlantName "CABBAGE_PULT"；dmg 40（Projectile.cpp:42）；legacy 4-10.json:397-403 已是 seeds ["CABBAGE_PULT"]，money 0、text "You got a new plant!"。**v3 的 4-10 reward 若只驱动 AwardScreen 会与源码不符（AwardScreen 是奖杯）；若要同时表达“in-level 最终种子包 coin”，需要奖励模型支持/或由运行时按 mLevel=40 + first-time 自动产生（推荐按关卡跑一次 TrySpawnLevelAward 的通用逻辑：level40→FINAL_SEED_PACKET→GetAwardSeedForLevel(40)=32）**。
- （撤回上一版“SCOPE 需改 4-10 奖励结论”的言过其实的说法：SCOPE 的最终结论“4-10 award=Cabbage”是对的，但**机制/界面路径要改**：不是 AwardScreen 的 aLevel=41，而是 in-level seed coin + 银色奖杯 AwardScreen。仍待 [O] 验证。）

**外部证据 [W]：0（未找到）**——4-4 Taco 兑现链/4-10 奖杯与 Cabbage coin 未找到外部句段；以上 [S] 源码（[O] 未核）。

### 结论

- **CONFIRMED（[S]）**：Taco=magic-taco flag + in-level `COIN_TACO`（lvl34）+ AwardScreen aLevel35 展示；flag 在 4-4 完成且未通关冒险时置，下次进 4-5 前 StoreScreen 601→603 给 1 钻石。4-9 note4 legacy 字段与 AwardScreen 硬编码 384-390 完全一致。4-10 首轮无 Yeti；重玩才可能（且 +10 波→30 波，Yeti index15）。4-10 的 Cabbage 奖励是 `COIN_FINAL_SEED_PACKET`（in-level）而不是 AwardScreen seed 页；AwardScreen 是银色向日葵奖杯。Cabbage-pult seed 元数据（enum32/cost100/refresh750/shooter/launch300/dmg40）正确。
- **更正 SCOPE**：**4-10 首轮 AwardScreen 是 aLevel=1 的银色向日葵奖杯（AwardScreen 403-407 + LawnApp 1308-1317 的 SetLevel(1)）；Cabbage 在最后一波掉落的 `COIN_FINAL_SEED_PACKET`（GetAwardSeedForLevel(40)=32）里。** 不能照 SCOPE §2.0 的 “aLevel=41 → DrawAwardSeed” 写 AwardScreen。**4-4 的 Taco 除了 AwardScreen 还有 in-level COIN_TACO + 商店兑现链**，需实现，否则不完整。
- **UNVERIFIED（[O]）**：上述 award 分支未在 1.0.0.1051 exe 中复核（未找到/未解析 AwardScreen 的 [O] 反编译）；Taco 的商店→钻石也未实机看。

### 对实现的具体要求 / 测试

- Taco：v3 reward kind 至少要表示“taco 展示”；此外独立 story flag（mNeedsMagicTacoReward）在完成 4-4 且 adventure 尚未通关时置位，在进 4-5 的 GameSelector/存档载入路径触发 store intro 601（有存档就必须持久化）。不要把它当 seed reward，也不要按“+金币/加属性”实现。
- note4：直接复制 legacy 的整个 reward 块（note4 原文/坐标）；断言 v3 渲染参数：background2.jpg、-700,-300,2800,1200；ZombieNote.png 80,80；ZombieNote4.png 102,117；awardTitle FOUND_NOTE；fade black、awardMusic 空。
- 4-10 Yeti：首轮 `CanSpawnYetis=false` → intro zombie 无效、无 Yeti；重玩 flag 变 true 后才有 index15。测试首轮 20 波里 `mZombiesInWave` 不含 YETI；重玩 30 波 index15 含 1 个。
- **AwardScreen / 奖励**：4-10 首轮按 [S] 实现 `COIN_FINAL_SEED_PACKET`（Cabbage-pult，最后一只僵尸掉落，拾取）+ AwardScreen = aLevel1+HasFinishedAdventure → SILVER_SUNFLOWER/WIN_MESSAGE；4-4 实现 COIN_TACO + Taco AwardScreen + magic flag 商店 601→603 钻石。测试覆盖 aLevel1+HasFinishedAdventure→trophy，以及 level40 first-time 的最终奖励 coin type=FINAL_SEED_PACKET、seed=32。

---
## 12. K — legacy 逐波 budgets 与原版公式核对（4-1..4-9）与 1.0.0.1051 [O] 反编译

**问题（SCOPE §7.9）**：现有 legacy 的 `waves.points.budgets` 除了已知的 intro index 错外，其余字段（basePoints/plainNormals/pointsAfterFlag/pointsAfterMultiplier/forcedZombies/missingZombies/pointsAfterMissing/spendBudget）是否与原版公式一致？

### [S] 公式（Board.cpp:600-797）

- 波数（611）：adventure = `gZombieWaves[clamp(mLevel-1)]`，首轮不 +10（612-615 只对 !IsFirstTimeAdventureMode 或非 MiniBoss）。4-1..4-9 = 10,20,10,20,20,10,20,10,20（已由 1.0.0.1051 static_tables 的 waves[30..39]=[10,20,10,20,20,10,20,10,20,20] 验证）。
- 旗帜波（549-561）：首轮 mNumWaves≥10 时 `GetNumWavesPerFlag()=10`，`IsFlagWave(i) = i%10==9`。4-1..4-9 的 flagWaves 都是 [9]（10 波）或 [9,19]（20 波）→ legacy 全对。
- 每波基础分（677）：首轮 adventure = `aWave/3 + 1`（整数除法）。
- flag（680-693）：`aPlainZombiesNum=min(points,8); points=int(points*2.5f);` 再放 aPlainZombiesNum 只 NORMAL 与 1 只 FLAG（各 −1/−1，FLAG value=1，Zombie.cpp:85）；pointsAfterFlag = int(base*2.5)−plain−1。
- 倍率（695-715）：4-1..4-9 全为 ×1（只有 1-5/3-5 ×4、1-10/2-10/3-10/4-10 ×3、5-5 ×2）→ legacy pointMultiplier=1、pAM=pAF 全对。
- 登场 intro（717-744）：intro=GetIntroducedZombieType()（2381-2397，按 startingLevel==mLevel，Yeti 还要 CanSpawnYetis）。**Digger(0x11)/Balloon(0x10) 是 `aWave+1==7`（index 6）或末波；Yeti 是 `aWave==mNumWaves/2 && !mSawYeti`；其他 intro 是 `aWave==mNumWaves/2 || 末波`**；被放时加 intro，扣其 mZombieValue。
- 5-10 额外 Garg 只对 mLevel==50（746-750）→ 无关。
- 末波补齐（752-755，589-598）：只对 adventure 最后波；遍历 ZombieType 从 NORMAL 起，若该波 count≤0、不是 YETI、CanZombieSpawnOnLevel() → 加 1 并扣 value。**顺序＝type 枚举升序：NORMAL,FLAG,CONE,POLE,PAIL,NEWS,DOOR,FOOTBALL,DANCER,…,DOLPHIN,JACK,BALLOON,DIGGER,POGO,…**；FLAG 已在 flag 波中故不会再补；不是按字母序。legacy 的 missing 列表都是按此序。
- 然后 `while (points>0 && count<50) PickZombieType(...)`（791-795）；PickZombieType（2427-2512）的候选 = mZombieAllowed[type] 且 `theWaveIndex+1 >= firstAllowedWave` 且 `points>=mZombieValue`，权重=mPickWeight（生存才衰减）。**这一段的逐只随机结果不在 legacy budgets 里（SCOPE §7.8 已说），本报告也不重建 RNG。** legacy 的 spendBudget 就是公式的 pointsAfterMissing（若负则 0）——全表验证 `spendBudget==max(0,pointsAfterMissing)` 成立。
- pointsAfterMissing 的记账：在 forced+missing 都扣完后（可为负）。之后 while(points>0) 会花到负数。

### 我做的机械核对（唯一实际差异）

用 Node 把 `src/Data/Levels/4-{1,2,3,4,6,7,8,9}.json` 的每个 budget 全字段重算（allowed/intro 按 source 表：31→15 JACK；33→16 BALLOON；36→17 DIGGER；38→18 POGO；其余 intro 无；32/34/37/39 无 intro）。结果：

| 关 | 波数 | 与公式不一致的波 | 备注 |
|---|---:|---|---|
| 4-1 | 10 | **0** | 10 波全字段一致（含 w5/w9 的 JACK、w9 missing CONE） |
| 4-2 | 20 | **0** | 含 w19 missing CONE+FOOTBALL+JACK；pAfterMissing −3 / spend 0；全一致 |
| 4-3 | 10 | **w5, w6** | 见下 |
| 4-4 | 20 | **0** | w19 missing CONE+DOLPHIN+BALLOON；pAfterMissing=2/spend2 一致 |
| 4-6 | 10 | **w5, w6** | 见下 |
| 4-7 | 20 | **0** | w19 missing CONE+PAIL+JACK+DIGGER → −4/spend0 一致 |
| 4-8 | 10 | **0** | w5/w9 POGO；w9 missing CONE → −1/spend0 一致 |
| 4-9 | 20 | **0** | w19 missing CONE+PAIL+BALLOON+POGO → −3/spend0 一致 |

（4-5 没有在表中；它 adventure 仍会跑 PickZombieWaves 生成 20 波，但 ScaryPotter 的 UpdateZombieSpawning 直接 return true（Challenge 2653-2670）不消费，所以其 waves 字段没有游戏作用；legacy 4-5 的值不在本轮“对拍通过”的范围内。SCOPE §2.1 的 4-5 “波数 —”在玩法上成立，但生成层不是 0 波。）

**4-3（level 33，BALLOON intro）错位细节**：

| wave | legacy 现在 | 公式应为 |
|---|---|---|
| 5 | forced [BALLOON], introZombie BALLOON, pointsAfterMissing 0, spend 0 | forced [], intro null, pointsAfterMissing **2**, spend **2**（base=2） |
| 6 | forced [], intro null, pointsAfterMissing 3, spend 3 | forced [BALLOON], intro BALLOON, pointsAfterMissing **1**, spend **1**（base=3−2） |

**4-6（level 36，DIGGER intro）**：w5 legacy forced [DIGGER]/pMiss −2/spend0 → 应为无 intro、pMiss 2、spend2；w6 legacy 无/pMiss3/spend3 → 应为 forced [DIGGER]、pMiss **−1**、spend **0**（3−4=−1）。**其余字段全对。** 文档里的 introZombie 也应同步改到 w6。

**4-10（不在 K 的明列范围，但顺手核对）**：legacy 的 pointMultiplier=3 且各波算术（×3）在和首轮无 intro 的公式比较时，除了 **w10 与 w19 各多一个 ZOMBIE_YETI**（forced/intro），其余字段全部一致。把 Yeti 删掉后：w10 pMiss 8→**12**、spend 8→12；w19 pMiss 4→**8**、spend 4→8。另 firstCountdown 1800 应为 200（Challenge::StartLevel 233-238；SCOPE 已记）。首轮 Yeti 不存在的原因见 §J；重玩 30 波另算，legacy 仍是首轮结构。

### [O] 1.0.0.1051 的直接反编译确认（关键，且澄清一处二手报告错误）

`work/pvz_research/wave-re/ghidra_decomp.txt` 第 180 行起 `0x4092e0 PickZombieWaves` 的 decomp（同一 exe 的哈希见 §0）在 412-436 行有：

    412  if ((iVar3 != -1) && (iVar3 != 10)) {              // -1=无 intro；10=DUCKY_TUBE(不计 intro)
    413    if ((iVar3 == 0x11) || (iVar3 == 0x10)) {       // 17=DIGGER, 16=BALLOON
    414      bVar10 = local_12c == 6;                     // aWave index 6 = 第7波
    415      goto LAB_004099c1;
    416    } else {
    419      if (iVar3 != 0x13) {                          // 19=YETI 另走 423
    420        bVar10 = local_12c == *(int *)(unaff_EDI + 0x5564) / 2;  // mNumWaves/2
    421        goto LAB_004099c1;
    422      }
    423      if ((local_12c != .../2) || (*(char *)(iVar4 + 0x88c) != '\0')) goto LAB_00409a23; // mSawYeti==0
    424    }
    425    if ((!bVar10) && (!bVar9)) goto LAB_00409a23;    // bVar9 = isFinalWave
    426    ... PutZombieInWave(intro) ...

→ **1.0.0.1051 也把 Balloon/Digger 放在 index 6 或最终波**（不是 half），且 Yeti 在 half（mSawYeti 检查）。这直接证实了 SCOPE 的“4-3/4-6 legacy index5→6”修正。**但 `wave-re/report.md` 第 54 行的伪代码把 intro 写成“wave==numWaves/2 || final”对 Digger/Balloon 是漏了 413-416 的特例**（报告自己的 ghidra_decomp 才是准的）。同 decomp 也看到 flag 先加 plain/flag 再 × 倍率、末波 PutInMissingZombies、intro iVar3（-1/10 之外）等，与 [S] 一致。4-10 的 ×3（源码 708-711）在该 decomp 有对应分支但本轮未逐位核对。
（引用的行号是 ghidra_decomp.txt 的 412-436；上面对变量名和常量做了注释。原文里还有 1-10/3-5 等倍率分支，不影响 4-x 结论。）

**外部证据 [W]：0（未找到）**——没有外部来源逐波核 budgets；本项以 [S] 公式 + [O] PickZombieWaves decomp 为准。

### 结论

- **CONFIRMED（[S] + [O]）**：4-1、4-2、4-4、4-7、4-8、4-9 的 legacy budgets **逐字段全部等于公式**；4-3/4-6 只有 wave 5/6 的 intro 错位（以及随 intro 扣分而变的 pointsAfterMissing/spendBudget），**不是整表报废**。修正这两关的 4 个波即可。4-10 首轮（去除 Yeti 后）的 ×3 算术也一致；w10/w19 的 points 在删 Yeti 后要改成 12/8。
- **UNVERIFIED**：[O] 反编译只确认了 PickZombieWaves 的 intro 特例/公式；各关 allowed 矩阵用 static_tables（已与 [S]/legacy 对照），4-10 ×3 分支未在 [O] 逐位核对。legacy 的逐只随机结果没有验证（且本身不是确定值）；SCOPE §7.8 的 RNG 重建仍开放。

### 对实现的具体要求 / 测试

1. **先把 4-3 的 w5/w6 与 4-6 的 w5/w6 的 forcedZombies/introZombie/pointsAfterMissing/spendBudget 改正**（值见上），否则消费 budgets 的 WaveDirector 会在这两关的 w5 提前放 BALLOON/DIGGER、w6 少放；w6 的 spend 也会偏大（3 vs 1 / 3 vs 0）。
2. 4-10：删 w10/w19 的 ZOMBIE_YETI（首轮），把两处 spend 改成 12/8；firstCountdown 200；其他不变。重玩时不要把首轮表直接复用（+10 波、Yeti index15、CanSpawnYetis）。
3. 用公式写一个 budget 自测（直接按 Board.cpp:611-795 的首轮路径）对 4-1..4-9 的 8 个 JSON 做全字段 diff：修完后 0 diff。**不要**用 wave-re/report.md 的简化伪代码当 oracle（其 Digger/Balloon index 是错的）。
4. 4-5：不要让 WaveDirector 把 4-5 的 20 波预算真的生成；但数据里保留/或忽略都行；模式 gate（ScaryPotter）优先。
5. “spendBudget==max(0,pointsAfterMissing)” 作为不变量测试；4-2 的 w19（−3）/ 4-7（−4）/ 4-9（−3）等负值只能出现在记账字段，不要在运行时传给 weighted pick。

---
## 13. M — PvZ-Portable（GOTY 1.2.0.1073 目标）与 EN 1.0.0.1051 的差异核查

**结论先行：不能把 [S] 当作 1.0.0.1051 的逐数值原版证据。** 但也不是全无 [O] 交叉；下面是本轮能做到与做不到的边界。

### 已确认的相同/不同（可直接引用的）

| 项目 | [S] PvZ-Portable d8be0dc | EN 1.0.0.1051 [O] | 判定 |
|---|---|---|---|
| 4-1..4-10 波数 | Board 611 → gZombieWaves | static_tables_1051.json waves[30..39] = [10,20,10,20,20,10,20,10,20,20] | **相同（[O] 证实）** |
| 4-x allowed 矩阵 | gZombieAllowedLevels + CanZombieSpawnOnLevel | wave-re/allowed_levels_matrix.json：31→{0,1,2,15}，32→{0,1,2,7,15}，33→{0,1,2,16}，34→{0,1,2,14,16}，35→{0,1,2}，36→{0,1,2,17}，37→{0,1,2,4,15,17}，38→{0,1,2,18}，39→{0,1,2,4,16,18}，40→{0,1,2,4,15,16,17,18}（含 FLAG=1） | **相同** |
| 僵尸 value/starting（相关类型） | Zombie.cpp:84-116 | wave-re/zombie_defs.json | 逐值对过（JACK=3,BALLOON=2,DIGGER=4,POGO=4,YETI=4 等）→ **相同** |
| **Balloon/Digger intro index** | Board 721-727：aWave+1==7（index 6）或末波 | ghidra_decomp 412-436：local_12c==6 或末波 | **相同（[O] 反编译证实）**；wave-re/report.md 54 伪代码漏写特例（二手错误） |
| Dave 索引 801/2500/1101 | CutScene 778-789 | 0x43a900 StartLevelIntro decomp 有 0x321/0x9c4/0x44d 及 mFogTime/mBossTime 公式 | **相同（[O] 反编译证实）** |
| Hammer 锤子 pot 层名 | Challenge.cpp:3810 调 "anim_pot_open" | EN 1.0.0.1051 main.pak Hammer.reanim（asset-pipeline）：层名 **anim_open_pot**；无 anim_pot_open；8帧@12fps | **不同/需以 [O] 为准！** 可能是 1.2.0.1073 改名，也可能 [S] 笔误。1.0.0.1051 实现务必用 anim_open_pot。 |
| 1-1 tutorial 状态常数 | [S] 使用 400/99 等（wave-re report §7：PvZ-Portable GOTY 用 400/99） | wave-re report：1.0.0.1051 用 100/200 等 | **不同（据 wave-re 二手报告；本轮未重核）** → 明确存在版本行为差异，W4 不要假设“GOTY 值=1051”。 |
| 1.0.0.1051 静态表 | — | static_tables_1051.json 来自 “1.0.0.1051 (unpacked ZH build)” exe，sha=678016…；与 EN 解包 0x… | CN/EN 的 .data 相同（wave-re report：.text 只 1122B 差异）；就 wave 值而言可互证。 |

### 没能证实的（必须写 UNVERIFIED，不许脑补）

- **A 的 fog 清格循环/偏移公式**：在本轮用 Ghidra 11.0.3 新建的 1.0.0.1051 EN 解包 exe 工程里做常量扫描（4000/2000/4500/900/1065/745/665/585 等），只找到一批无关/plant-init/cutscene 命中，没能定位 UpdateFog/ClearFogAroundPlant/DrawFog。**1.0.0.1051 的 Plantern 几何与 mFogOffset 曲线仍是 UNVERIFIED（只有 [S]）**。
- **B 的 Blover 计数 4000**：1.0.0.1051 的候选 4000 常量函数都识别为 PlantInitialize / Challenge / 其它，未找到 fog countdown 写点；**4000=40s/20s 回填的结论仅 [S]，不是 [O]**。
- **C 的 4-5 seed bank 隐藏条件、锤子动画时长**：没有在 1.0.0.1051 exe 核对（Hammer.reanim 的名字是解包资产层面确认）；4-5 的 seed bank/sun=0 是 [S] 推导，非实机。
- **D–H 的全部机制数值**（Pumpkin 叠壳、Pogo 地刺、Digger 方向/催眠/冰、Balloon flags、Stormy 状态机/雨闪参数）：[S] 内部一致，但**未与 1.0.0.1051 直接对照**。就 [S] 而言，PVZP_DO_FIX_BUGS 默认 OFF（README 233），它影响的少量 Zombie.cpp 分支（13 处：mind-controlled Gargantuar/Pea/Jalapeno/Squash、Backup Dancer 动画、ladder 手臂）不在本轮所引的 fog/Blover/Pumpkin/Pogo/Balloon 主链；但 4-5 challenge 的 mind-controlled 相关行为可能变化。
- **I 的 preview / house label / 行高 / 首次重玩判定**：StartLevelIntro 的 [O] 只验证 Dave 索引；其余是 [S]。
- **J 的 AwardScreen 分支（首轮 4-10 = 奖杯 + in-level coin）**：没有 [O] AwardScreen 反编译；只按 [S]。
- **“PvZ-Portable=1.0.0.1051 数值一致”这个总体断言：UNVERIFIED，不成立为已知事实。** README 从未列 1.0.0.1051；主目标是 1.2.0.1073；其“其他版本 gameplay identical”的说法只列了 1.2.0.1096、1.2.0.1093、1.1.0.1056 ZH。**1.0.0.1051 不在列**。
- 另一个 [S] 内部可疑点：IsWalkingBackwards 漏了 PHASE_DIGGER_WALKING_WITHOUT_AXE（§F）与 UpdateRain 的 circle 属性覆盖 bug（§H）——这两条可能只是 PvZ-Portable 自身 bug，1.0.0.1051 不一定有。对 W4 的严格还原，遇到它们先标“未确认”，不要自动继承。

### 建议的下一步（若 lead 要把 UNVERIFIED 变 CONFIRMED）

1. 在原版 exe 的 Ghidra 工程里定位 fog 相关函数：可用“读 mGridCelFog 数组的 x*80/mFogOffset 访问”或“GetNumSeedsInBank/ScaryPotter”等入口做 xref；也可以直接录 4-2 等关卡种一株 Plantern，逐格差分清雾格子数（最直观）。现有 Ghidra 工程在系统 TEMP（不是交付物），可在同机复跑。
2. 用原版存档或快速解锁跳转到 4-5/4-10（只在临时副本工作，别动用户的文件夹）抽一帧，验证“4-5 看不见 cherry 卡”、“首轮 4-10 AwardScreen=银色向日葵”、“锤子轨道 anim_open_pot”。
3. 至于 [S] 与 [O] 的数值矛盾：优先以用户指定的 1.0.0.1051 为准；把本条 [S] 行的可信度标注在实现旁。

---
## 14. N — 状态一览 / 仍未证清单 / 本轮没有做什么

| 项 | 状态 | 关键更正或结论 | 仍需（若要对 1.0.0.1051 说“原版”） |
|---|---|---|---|
| A Plantern 几何 | CONFIRMED [S]（[O] 未证） | 31 仅无裁剪；实际上限 15/20/25；k 左移；百科当前也写 7×5−4角 | 实机或 [O] 反编译 |
| B Blover 4000 | CONFIRMED [S] | 100Hz→40s counter；20s 后开始回填、~22–23s 基本回 | [O] 确认 |
| C/L 4-5 卡/锤子 | CONFIRMED [S]（卡隐藏；锤子 anim_open_pot 为 [O] 资产） | adventure 4-5 不显示 cherrybomb；锤子=普通点击→REANIM_HAMMER→约20tick→开 pot；铲子无效 | 1.0.0.1051 实机/反编译 |
| D Pumpkin | CONFIRMED [S] | EATING_ORDER pumpkin→normal→under；DIGGING 不含 pumpkin；4HP/4tick；TangleKelp/Spikeweed 不可咬 | [O] |
| E Pogo vs 刺 | CONFIRMED [S] | 无豁免；X-only，空中也打；Spikerock 2×；不破坏；Tallnut bonk 不受壳影响 | [O] |
| F Digger | CONFIRMED [S] | 出土向右；mower 不触发；隧道不可催眠/冰；WALKING_WITHOUT_AXE 疑似反（待证） | [O]，尤无镐方向 |
| G Balloon | CONFIRMED [S] | flags 表；Ice 只 chill；ash→BURNED 300tick；pool 落地直接 DieWithLoot | [O] |
| H Stormy | CONFIRMED [S] | 初值 FLASH1/400；雨 9×7、近1.5×、周期100/20与161/33；闪黑含 MT19937/6 ±32；Rain circle 覆盖疑似 bug | [O]，尤其 circle 参数 |
| I Intro | 部分 [O]（Dave 索引）+[S] | 801 only first-time；2500/1101 每次 adventure；4-5=HOUSE；capacity 10/15/18；fog=POOL 预览加 ducky；行高85 | 其余 [O]/实机 |
| J Award/Taco/note4 | CONFIRMED [S]；含重要更正 | 4-10 首轮 AwardScreen=银色向日葵，Cabbage 是 in-level COIN_FINAL_SEED_PACKET；4-4 in-level COIN_TACO + Award Taco + magic taco 商店→1 钻石；note4 原 legacy 正确 | [O] AwardScreen/coin |
| K budgets | CONFIRMED [S]+[O] 特例 | 6 关 0 差异；4-3/4-6 仅 w5/6 的 4 波 intro 错位+记账；4-10 去 Yeti 后 w10 12 / w19 8；[O] 证实 index6 | RNG per-seed 组成仍开放（§7.8） |
| L 4-5 cherry | 见 C | 不显示不可用 | — |
| §7.8 逐 seed 组成 | 未做（本轮范围外） | 无 | 需要 GetLevelRandSeed/RNG 流重建 |
| §7.12 web | 只做搜索/摘录，未逐页抓+截图 | 见各节 [W] | — |

**本轮没有做**：没改项目代码/数据（除本文件与 cards）；没 commit；没跑项目/原版测试；没写用户 AppData；Ghidra 工程与中间 decomp 在系统 TEMP（可删，不属于交付）；对 1.0.0.1051 的 [O] 覆盖只到 §M 表里列的（wave/intro 常量等）。

**本轮使用的关键 [S] 文件**（d8be0dc）：Lawn/Board.cpp、Lawn/Plant.cpp、Lawn/Zombie.cpp、Lawn/Challenge.cpp、Lawn/CutScene.cpp、Lawn/Cutscene.h、Lawn/SeedPacket.cpp、Lawn/LawnMower.cpp、PvzpLib/Reanimator.cpp、Lawn/Widget/AwardScreen.cpp、Lawn/Widget/GameSelector.cpp、Lawn/Widget/StoreScreen.cpp、LawnApp.cpp、ConstEnums.h、GameConstants.h、Board.h、SexyAppFramework/SexyAppBase.cpp、PvzpLib/PvzpCommon.{h,cpp}。

**关键 [O] 文件**：samples/popcapgame1_p1.exe（EN 1.0.0.1051 unpacked, sha F5D947…）、work/pvz_research/wave-re/ghidra_decomp.txt（0x4092e0）、work/pvz_research/_src/static_tables_1051.json、work/pvz_research/wave-re/data/{wave_counts.json,allowed_levels_matrix.json,zombie_defs.json}、work/pvz_research/asset-pipeline/out/reanim_all/Hammer.json、本轮新增的 0x43a900 decomp（节选保存于 cards/1051_StartLevelIntro_0x43a900_decomp.txt）。
