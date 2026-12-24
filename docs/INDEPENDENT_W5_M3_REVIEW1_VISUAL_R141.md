# W5-M3 第一轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-m3-review1-visual`（未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review1`。
> 项目：`D:\all\项目\PVZGodotZP`；审定生产基线 HEAD=`d0e2307ffd1ba25095c8760b3a8aeffcfbf9e50d`（`d0e2307`，W5-M3 首实现）。开工 `git status --porcelain` 为空。落盘期间 lead 已把三席首轮报告 docs-only 提交为 `645945c`；`git diff d0e2307..645945c -- src tests tools` 为空，生产代码未变。本席只读 production/test/data、未 commit；仓内仅新增本报告。
> 已读/核对：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` §2（含 §2.1/§2.3 逐关表、屋顶 15 盆、intro）、§3.1 KERNEL_PULT/LADDER_ZOMBIE、§3.3；`docs\W5_M3_R105.md`、`docs\W5_M2_R104.md` 全文；WORLD5_SCOPE §6 M3 表；`INDEPENDENT_W5_M2_REVIEW15/16/17_{VISUAL,MECH,DATA}_R141.md` 标题/结论/方法；`W5_M1_R49..R93.md` 29 份标题与近期视觉修复 R75/R84/R85/R87/R88/R89/R90/R92/R93 摘要；并行首轮 `INDEPENDENT_W5_M3_REVIEW1_DATA_R141.md` / `_MECH_R141.md` 结论与 FAIL 表。
> 范围：只验 5-3 / 5-2 / 5-1 / 近期改动；首通范围；W5 finished-adventure replay 按 `WORLD5_SCOPE`/R96 明确 deferred，不重开；不重扫 4-1 之前或第四大关旧全量。仓外证据根=`D:\all\项目\DSH工作区`（下文相对路径默认相对此根）；原版对照=`work\pvz_research\_src\PvZ-Portable\src`。

## 0. 结论（先给 lead）

**FAIL（本轮视觉 / 坐标 / 宽屏席，W5-M3 首轮，审定生产基线 d0e2307）— 新视觉 / 坐标 / 宽屏产品 FAIL = 4 条（W5-M3-R1-VIS-01..04）。请打回 M3 修复后再复审；本轮不能按“视觉 PASS”合并。**

官方 M3 专项探针 `R105W5M3Probe` 在本席 fresh 构建下 **800×600 与 1280×720-Wide 各 42 pass / 0 fail（exit0，各 5 PNG）**。官方全绿只证明它已有 42 条断言；下面 4 条都是它没有覆盖的、原版有明确实现/常量的产品级视觉/坐标缺陷。另有 2 条同源缺陷被并行 DATA/MECH 席独立发现（KERNEL 旋转、Z_22 护盾损坏图/破盾粒子），本席独立核实但不重复计数（§4）。

| ID | 严重度 | 一句话（新 FAIL） | 项目位置 vs 原版证据 |
| --- | --- | --- | --- |
| **W5-M3-R1-VIS-01** | 高（层级） | LADDER 的 GridItem 层放在同行僵尸之上；原版在同行所有僵尸之下。 | `src/Level/LevelScene.cs:736-742`、`src/Core/RowBandZ.cs:44-46` vs 原版 `Board.cpp:477-490` + `ConstEnums.h:983-984` + `Zombie.cpp:8188` |
| **W5-M3-R1-VIS-02** | 高（缺可见贴图/400t） | Butter 命中后只冻结姿势，缺原版 `Zombie::DrawButter` 的头顶黄油贴图 `IMAGE_REANIM_CORNPULT_BUTTER_SPLAT`（持续 400t）。 | `PlantZombieActors.cs:2169-2176`、全 src 无 DrawButter、slice 无该 PNG vs 原版 `Zombie.cpp:6247-6295,6327-6330` |
| **W5-M3-R1-VIS-03** | 中（宽/高/大小） | KERNEL/BUTTER 抛体绘制 scale 丢失：原版 `aScale=.95/.8`，项目永远 1.0，用原始 21×22 / 49×50 贴图。 | `LevelProjectileLayer.cs:158-175`、`BattleProjectiles.cs:758-759` vs 原版 `Projectile.cpp:1013-1024,1057-1063` |
| **W5-M3-R1-VIS-04** | 中（状态+外观） | 搬运中的 LADDER 护盾被伤害清零后，项目仍 `LadderCarrying=true`、仍播 `anim_ladderwalk`（手里有梯）且仍会走到目标继续放梯；原版 DropShield→DetachShield 回 `PHASE_ZOMBIE_NORMAL` + `StartWalkAnim(0)`，不再能放梯。 | `ActorInstance.cs:961-1001`、`LadderComponent.cs:118-132,141-154` vs 原版 `Zombie.cpp:7592-7601,8859-8877` |

## 1. 本轮 fresh 官方双窗证据（本席实跑，不是引用作者/前轮）

| 检查 | 结果 | 证据（相对 `D:\all\项目\DSH工作区`） |
| --- | --- | --- |
| 主仓 fresh Debug solution build（官方 800 runner 内，HEAD d0e2307） | exit0；0 errors；16.90s | `runs\w5m3r1vis_800\build.log` |
| `R105W5M3Probe` 800×600 | exit0；**42 pass / 0 fail**；5 PNG；19.66s 总耗时 | `runs\w5m3r1vis_800\run.log`（513 行；SUMMARY `:513`；SHA256 `15960D09A005C323EAB0D4A0CABA5AB1ABCCA67A0839619A3C8FE8ADC82CB67B`）；关键行 `:14-15` window visible=800×600；`:165` chooser pool35 Interactive；`:227-228` Battle 20 波/15 盆/6 卡（含 KERNEL_PULT）；`:240` KERNEL/BUTTER 实际发射；`:244` Butter=400；`:462,465` Z_22 放梯 50t/爬梯 |
| `R105W5M3Probe` 1280×720-Wide（同一 fresh DLL，`-NoBuild -Wide`） | exit0；**42 pass / 0 fail**；5 PNG；7.93s 总耗时 | `runs\w5m3r1vis_1280\run.log`（SHA256 `414F506C14D9B769BC0F3552F29D0E19C855626A135B64EF182156DF71311DF2`；SUMMARY `:513`）；`:14-15` visible=1066×600；`:28` `WIDESCREEN attach root=LevelScene position=(133, 0) size=(800, 600) visible=(1066, 600)`；`:165,227-228` 同 800 的 chooser/Battle/15 盆；`:462,465` 同 800 的 ladder 结果 |
| 新视觉/坐标/宽屏产品 FAIL | **4 条（VIS-01..04）** | §2 |

复现命令（本轮实际执行；runner=`work\r142-chooser-rerun.ps1`，800 首次 fresh build，1280 复用同一 DLL）：

```powershell
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5m3r1vis_800 -Locale profile -Resolution 800x600 -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5m3r1vis_1280 -Locale profile -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 600
```

## 2. 官方截图目检 / 双窗画面观察（已通过的部分，不冒称新 FAIL）

- **800×600 chooser**：`runs\w5m3r1vis_800\w5m3r1vis_800_01_53_chooser35_kernel.png`（本席目检）——左锚 8 列卡池，4 整行 + 末行 3 张 = 35 张；末张 KERNEL_PULT 卡价格 100、可见玉米插画；无拉伸/越框；右侧屋顶街景及僵尸预览存在。
- **双窗 Battle 15 盆**：`..._02_53_battle15pots.png`（800 本席目检，1280 由同项官方 PASS 与 1280 同状态截图支撑）——盆只占 cols0..2 × rows0..4 共 15 个，屋顶斜坡逐列下移，cols3..8 无盆；6 卡含 KERNEL_PULT(100)。日志 `:228` 两窗口均 `pots=15 maxX=200 cellsOk=True`。
- **宽屏**：1280×720-Wide 真实 viewport 1066×600、root position=(133,0)、content 800×600；与 800 的 chooser/battle 数值逐项相同。`..._1280_04_53_ladder_on_wallnut.png` 目检 1280 画面：屋顶底图铺满、UI 左上锚定、无内容裁切；梯子在 WALL_NUT 上可见、位置正确（见 §3 的另一面：它不是层级正确）。
- **已放梯位置**：两窗 04 图显示 `Zombie_ladder_5.png` 在 cell(2,0) 以 `GridToPixelX(2)+25, GridToPixelY(2,0)−4` 绘制、约 77×121×0.8=61.6×96.8，贴图干净、无白边；文字对应的原版 `GridItem.cpp:403-408` 与项目 `LevelScene.cs:4478-4491` 位置/scale 一致（**层级是另一条 FAIL：VIS-01**）。
- **Butter 命中截图**：`..._03_kernel_butter_hit.png`（日志 `:244` 证明截图时 `ButteredCounter=400 now=107`）本席用最近邻 3× 放大目检 zombie 头顶（`runs\w5m3r1vis_800\crop_butter_hit.png`）：**头部/全身没有任何黄油贴图**，只有普通僵尸（没有 `IMAGE_REANIM_CORNPULT_BUTTER_SPLAT`）；这正是 VIS-02 的可视证据。

## 3. 新 FAIL 详证（原版原文 / 项目位置 / 复现）

### W5-M3-R1-VIS-01（高，层级）— LADDER GridItem 在同行僵尸之上，原版在同行僵尸之下

- **原版**：`Board.cpp:477-480` `MakeRenderOrder(layer,row,offset)=row*10000+layer+offset`；`Board.cpp:482-490` `AddALadder` 设 `mRenderOrder = MakeRenderOrder(RenderLayer::RENDER_LAYER_PLANT, theGridY, 800)`。`ConstEnums.h:983-984`：`RENDER_LAYER_PLANT = 302000`，`RENDER_LAYER_ZOMBIE = 303000`，`PROJECTILE=305000`。`Zombie.cpp:8183-8189` `SetRow` 设 `mRenderOrder = MakeRenderOrder(RENDER_LAYER_ZOMBIE, mRow, 4)`。因此同行梯子序 = row×10000+**302800**，普通僵尸 = row×10000+**303004**（Dancer 更高到 303008 级别）→ **梯子在同行所有僵尸之下**，只在植物(302000+)之上。
- **项目**：`LevelScene.cs:736-742` 给每行 LadderLayer：`ZIndex = RowBandZ.At(row, RowBandZ.HighestActorSlot + 1)`。`RowBandZ.cs:44-46` `HighestActorSlot = DancerArmSlot = 14`；同行僵尸 body slot=10（`RowBandZ.cs:41` `ZombieBodySlot`）、Dancer body=13、arm=14，`ActorRenderOrderRules.cs:97-104` 的 `BattleZIndex` 对普通僵尸返回 `RowBandZ.At(row,10)`。所以项目梯子=row×100+**15**，高于同行僵尸 10..14。R105 报告 `W5_M3_R105.md:39` 自写的“置于PLANT层offset800（RowBandZ.At(row,15)，高于该行actor/低于projectile）”把原版关系说反了：**原版 PLANT+800=302800 仍低于 ZOMBIE 303000**。
- **复现**：5-3 真窗官方流程走完 `Z_22` 在 (2,0) 放梯（`w5m3r1vis_800\run.log:462`），场景存在 `LadderLayer_0.ZIndex == 0*100+15 == 15`，同行 Z_22 的 `Actor.ZIndex == 10`（同一 `_entityLayer` 下）；只要 Z_22 开始爬梯（日志 `:465`：X 184.757→170.263、Altitude 0→89.6），二者像素范围必然重叠，后来者按 Godot Z 规则画在僵尸身上。原版应将梯子画在僵尸身体之后。
- **为什么是 FAIL**：`FIDELITY_GATES` G6 明定“层公式固定 … 逐对比较”。项目自己在 `RowBandZ` 也把 plant 0 / zombie 10 压缩，本应把 ladder 放在 plant 与 zombie 之间（例如 plant+1 或 zombie 之前），却放到 HighestActor+1，是新的、可复现的层级回归。

### W5-M3-R1-VIS-02（高，缺失可见贴图）— Butter 命中僵尸后缺原版头顶黄油 `DrawButter`

- **原版**：`Zombie::Draw` 在 `Zombie.cpp:6327-6330` `if (mButteredCounter > 0) DrawButter(g, aDrawPos);`；`Zombie::DrawButter`（`Zombie.cpp:6247-6295`）：正常僵尸取 `GetTrackPosition("anim_head1", aOffsetX, aOffsetY)`，`aOffsetX = mPosX + mImageOffsetX + mHeadX + 11`、`aOffsetY = mPosY + mImageOffsetY + mHeadY + mBodyY + 21`，再减 `(mPosX+29, mPosY+36)` 的基准，最后 `PvzpDrawImageScaledF(g, IMAGE_REANIM_CORNPULT_BUTTER_SPLAT, aOffsetX, aOffsetY, aScale, aScale)`（POGO 另有 y−5、Garg 另外 1.2×等特例）。`mButteredCounter=400`（`:8532`）逐 tick 递减、0 时 `RemoveButter()`（`:4634-4641`）。所以它是**持续 400t 的僵尸头顶黄油贴图**，不是只有命中瞬间的 ButterSplat 粒子。
- **项目**：`PlantZombieActors.cs:2169-2176` 只有 `if (State.IceTrapTicks > 0 || State.ButteredCounter > 0) { HoldBodyForIceTrap(); return; }`（冻结身体姿势），全 src 无 `DrawButter` / `Cornpult_butter_splat` 任何引用；`assets_local\generated\startup_slice` 无 `Cornpult_butter_splat.png`（仅原版资产 `work\pvz_research\asset-pipeline\en\reanim\Cornpult_butter_splat.png` 52×49 存在），reanim JSON 也无该字串（本席 grep：src 0 命中、slice reanim 0 命中、PNG 不存在）。
- **实测证据**：`runs\w5m3r1vis_800\run.log:244` `BUTTER ApplyButter sets ButteredCounter400 exactly on hit zombie | applied=400 now=107 hp=49940`，紧随的 `:246` 截图 `..._03_kernel_butter_hit.png`；本席放大（`runs\w5m3r1vis_800\crop_butter_hit.png`，3× nearest，原图 580,330 起 230×230 → 690×690）确认头部无黄油；1280 同帧 `w5m3r1vis_1280_03_kernel_butter_hit.png` 也是同一产品状态。
- **为什么是 FAIL**：`FIDELITY_GATES` G6“贴图：原版解包真实贴图…图鉴/卡包同 source；错位要查 pivot/origin”，G2 状态表现。但项目连该贴图/绘制路径都没有，玩家在 400t 内看不到“僵尸头上粘着黄油”的原版最直观反馈；R105 探针只断言了 `ButteredCounter=400` 和 ButterSplat 粒子，不检查这个持续贴图。

### W5-M3-R1-VIS-03（中，绘制大小）— KERNEL/BUTTER 抛体丢原版 Draw scale 0.95 / 0.8

- **原版 `Projectile::Draw`（`Projectile.cpp:977-1024`）**：`PROJECTILE_CABBAGE` `aScale=1.0f`；**`PROJECTILE_KERNEL` `aImage=IMAGE_REANIM_CORNPULT_KERNAL; aScale=0.95f`**；**`PROJECTILE_BUTTER` `aImage=IMAGE_REANIM_CORNPULT_BUTTER; aScale=0.8f`**（melon 1.0 等另议）。随后 `:1057-1063` 对旋转/非 1 缩放分支以 `mPosX+aCelWidth*.5, mPosZ+mPosY+aCelHeight*.5` 为中心调用 `PvzpScaleRotateTransformMatrix(..., mRotation, aScale, aScale)`。
- **项目**：`ActorDefinitions.ProjectileDefinition` 没有 draw-scale 字段（`src\Actors\ActorDefinitions.cs:2327-2360` 仅 Image/Tint/旋转/阴影/加速度等），`LevelProjectileLayer.cs:158-175`：`var frame = projectile.ResolveDraw(texture.GetWidth(), texture.GetHeight());` 后旋转分支 `DrawSetTransform(center, rotation, Vector2.One)`，非旋转分支 `DrawTextureRectRegion(texture, new Rect2(frame.X, frame.Y, frame.Width, frame.Height), …)`——**scale 永远是 1.0，宽高永远是原生贴图宽高**。`LobbedProjectile.ResolveDraw` 在 `BattleProjectiles.cs:758-759` 直接返回 `(X, Y+Z, textureWidth, textureHeight)`。
- **尺寸实测（PNG IHDR，本席读）**：`assets_local/generated/startup_slice/reanim/textures/reanim/Cornpult_kernal.png`=**21×22**（与原版 asset-pipeline 的 21×22 相同）；`Cornpult_butter.png`=**49×50**。原版绘制应为 kernel **19.95×20.9**、butter **39.2×40**；项目实际分别画 21×22（约 5% 偏大）、49×50（线性 25% 偏大，面积约 1.56×）。`Projectile.cpp` 的 `mWidth/mHeight=40` 是碰撞矩形，不是绘制大小。
- **复现**：任意 5-3 真实 KERNEL/BUTTER 抛体存活时读 `LobbedProjectile.ResolveDraw(textureW,textureH)` → 返回原生宽高；观看 `LevelProjectileLayer._Draw`（所有行层共用）即可确认 `Vector2.One`；无需新 seed。
- **为什么是 FAIL**：这是玩家可见的贴图尺寸错误 + 与源 `aScale` 常量不一致，属 `FIDELITY_GATES` G6 的“贴图大小/原版常量”项。并行 DATA-02/MECH-01 只指出 KERNEL 旋转错误（见 §4），**未覆盖 Draw scale**；两种抛体都受影响。

### W5-M3-R1-VIS-04（中，状态 + 外观）— 搬运护盾被打破后仍 `anim_ladderwalk` 并仍可放梯

- **原版**：`TakeShieldDamage`（`Zombie.cpp:7624-7632`）护盾归零调用 `DropShield(theDamageFlags)`；`DropShield` 的 ladder 分支 `Zombie.cpp:7592-7601`：`DetachShield();`，非 `DAMAGE_DOESNT_LEAVE_BODY` 时在 `(mPosX+31, mPosY+80, mRenderOrder+1)` 加 `PARTICLE_ZOMBIE_LADDER`。`DetachShield`（`:8846-8887`）的 ladder 分支 `:8859-8877`：显示 `Zombie_outerarm` 正常组、`mZombiePhase = PHASE_ZOMBIE_NORMAL`，若在吃 `PlayZombieReanim("anim_eat"…)` 否则 `StartWalkAnim(0)`。源 `UpdateLadder` 的 `PHASE_LADDER_CARRYING` 前置（`Zombie.cpp:4074-4109`）因此不再满足，Z_22 不再放梯；`anim_walk`/`anim_eat` 的轨道中不含梯子。
- **项目**：`ActorInstance.ApplyDamage` 护盾段 `src\Actors\ActorInstance.cs:961-1001`：扣 `ShieldHealth`、设 `ShieldJustGotShotCounter/ShieldRecoilCounter`、归零只 `ShieldType=0`（:998-999），**不触碰 `LadderCarrying` / `WalkOverride` / `Phase` / 行走 clip**。`LadderCarrying` 全 src 只在 `LadderComponent.cs:97` 置 true、`:121` 放梯成功分支置 false，另仅 `ActorInstance.cs:693` 重置——**无任何护盾归零响应**。`WalkerComponent.cs:78-89` 出生时 `spawnWalk = actor.WalkOverride ?? _walk`，`WalkAnimation=spawnWalk.Animation`，搬运时是 `anim_ladderwalk`（`LadderComponent.cs:75-104`）；`LadderComponent.Tick:141-154` 的放梯条件只看 `LadderCarrying/ClimbActive/Falling/Altitude/Phase`，**不看 ShieldHealth/ShieldType**，所以仍会走到 WALL_NUT/TALL_NUT/PUMPKIN 处进入 PLACING 并 `AddLadderAt`。
- **复现（静态可复算，未及实窗）**：fresh 5-3，先放 WALL_NUT(2,0)；`SpawnZombieAtForTest("Z_22", 330f, 0)` 仍在 carrying 时对 handle 调 `IActorCombatBridge.ApplyDamageToActor(handle, 600, DamageKind.Normal)`（500 吸收→ShieldHealth 0，余 100 进入 body：Health 500→400、仍活）；此时读 `ShieldHealth==0 && ShieldType==0`，但 `LadderCarrying==true`、`WalkOverride.Animation=="anim_ladderwalk"`、`WalkAnimation=="anim_ladderwalk"`；继续 `rt.Step()` 至走到 (2,0) 仍会 `LadderPlacing=true`、最终 `AddLadderAt(2,0)=true`。原版同一输入（`TakeShieldDamage`→`DropShield`→`DetachShield`→`StartWalkAnim(0)`）此时已回普通僵尸并只能啃植物。**本条本轮没有取得临时探针实窗日志（lead 叫停扩跑）；结论来自源码逐行/数据与上述可执行步骤，不是凭旧日志。**
- **为什么是 FAIL**：G2 状态机（断盾后的 clip/状态必须回到原版）与 G6（缺 `Zombie_ladder_1_damage1/2` 护盾阶段图、破盾 `PARTICLE_ZOMBIE_LADDER` 粒子、盾组受击 recoil）叠加；本席独立确认了并行 `M3-MECH-06` 的护盾外观/粒子缺失（§4 不重复计数），但 **“破盾后仍搬梯且仍可放梯”是项目状态层的新后果**：`ShieldType=0` 与 `LadderCarrying/WalkOverride` 脱节，形成“空气梯”可放、手持梯贴图继续显示的玩家可见错乱。

## 4. 与并行席重叠的独立确认（不重复计新 FAIL）

- **KERNEL 旋转**：并行 DATA-02 / MECH-01；本席独立复核 `actors.json:196-198`（`lobbedRotationStart=-0.879645943`, speed −0.08..−0.02）vs 原版 `Projectile.cpp:102-117`（KERNEL `mRotation=0.0f`, `RandRangeFloat(-0.2f,-0.08f)`；CABBAGE/BUTTER 才 −7π/25、−0.08..−0.02），消费点 `LevelRuntime.Host.cs:39-45` 直接使用定义字段，真实 `LobbedProjectile.Rotation/RotationSpeed`。这是本轮视觉角度也确认的可见旋转/轨迹问题（与 DATA/MECH 同源，不另给 VIS 编号）。
- **Z_22 护盾损坏阶段图/破盾粒子缺失**：并行 M3-MECH-06；本席确认 Z_22 块 `actors.json:13619-13920` 无 `armorAppearance`（0 命中），`Actor.cs:509-517` 无数据即直接 return；`PlantZombieActors.cs:1683-1684` 仅在 `ArmorAppearance?.Shield` 存在时 `ConfigureShieldGroups`；全 src 无 `Zombie_ladder_1_damage` / `PARTICLE_ZOMBIE_LADDER` 的 production 消费。视觉后果：护盾 500→<333→<167 时 `Zombie_ladder_1` 不换 `…_damage1/2`，破盾无梯子掉落粒子，且 SHIELD 组受击闪灰/12t +3px recoil 不适用于 Z_22（`Zombie.cpp:7658-7667,7592-7601,8833-8843`）。不另计 VIS 编号。
- **ButterSplat 粒子参数**：并行 MECH-07（漏 `particleSpinSpeed −200..200`）、MECH-08（命中僵尸时 `kind != Cabbage` 错套 −60 X；LOBBED 不应套）。本席复核与 Butter 视觉粒子相关，按并行席编号，不重复计数。
- **OBS（不计产品 FAIL）**：`src/Presentation/Actors/Actor.cs:271-284` 用 `State.Definition.LegacyId == "KERNEL_PULT"` 与硬编码轨道名切换 `Cornpult_kernal/Cornpult_butter`，不是数据驱动。虽非 LevelIdGate 检查的关卡 id 字面量，也暂未造成可见错误，但属“一处还原、所有角色一起证明”的通用性债务，建议改为 actors.json 的 hiddenTracks/状态切换数据。

## 5. 已做 / 未做 / 边界（诚实边界）

- **已做**：开工 HEAD d0e2307 clean；fresh build + 官方 `R105W5M3Probe` 800×600 / 1280×720-Wide 各 42/0（exit0，各 5 PNG，日志/路径/哈希见 §1）；本席实际目检 800 chooser、800 battle15pots、800 butter-hit（3× 最近邻放大）、1280 ladder-on-wallnut；逐项对照 `FIDELITY_GATES`、`WORLD5_SCOPE` §2/§3.1/§3.3、原版 `Board.cpp/GridItem.cpp/ConstEnums.h/Zombie.cpp/Projectile.cpp/Plant.cpp` 与项目 `LevelScene.cs/RowBandZ.cs/ActorRenderOrderRules.cs/PlantZombieActors.cs/Actor.cs/ActorInstance.cs/LadderComponent.cs/WalkerComponent.cs/LevelProjectileLayer.cs/BattleProjectiles.cs/LevelRuntime.Host.cs/actors.json`；grep 确认缺资产/缺调用（DrawButter 0、Cornpult_butter_splat 0、slice 无 PNG、Z_22 无 armorAppearance）。
- **未做 / 不冒称 PASS**：按 lead“立即落盘、不再扩跑”指令，未跑 R93/R49、Core、golden、selftest、validate-data、capability、CoordinateGate/LevelIdGate（本轮只取得上面 R105 双窗实跑与只读源码证据；不把前轮或并行席数字当本席新证据）；没有自然打完 20 波/奖励流程；没有重扫 1-1..4-10 或 W4 旧全量；没有跑 CN/HD/全屏；W5 finished replay 按范围 deferred；所有 Godot 进程 `--mute`，未做听感/录波。
- **未完成的独立实窗**：为 VIS-01/03/04 取证曾在仓外 `work\w5-m3-review1-visual-r141\scratchproj` 复制了一份主仓 scratch（仅仓外、未改主仓 production/test），但按 lead 停跑令**没有**运行/编译该 scratch，也未写任何新探针结果；它不作为任何 PASS/FAIL 实测证据。主仓未受影响（`git status --porcelain` 仅本报告 untracked）。
- **与并行席的关系**：`INDEPENDENT_W5_M3_REVIEW1_DATA_R141.md`（4 FAIL：街景 types、KERNEL 旋转、BUTTER minZ、ApplyButter 门）与 `INDEPENDENT_W5_M3_REVIEW1_MECH_R141.md`（9 FAIL）由 lead 于本轮期间 docs-only 提交进 `645945c`；本席独立确认其中与视觉/坐标相关的 DATA-02、MECH-01、MECH-06、MECH-07、MECH-08，不改变它们编号、也不把同源项重复计入 VIS 新 FAIL。

## 6. 最终判定

**W5-M3 第一轮视觉 / 坐标 / 宽屏席，审定生产基线 HEAD d0e2307（落盘时 HEAD 645945c 仅 docs，生产源未变），首通范围：FAIL — 新视觉 / 坐标 / 宽屏产品 FAIL = 4（W5-M3-R1-VIS-01..04）。** 官方 R105 双窗各 42/0 是真实的，但它没测 LADDER 的同行 z 相对僵尸、Butter 头顶贴图、KERNEL/BUTTER 绘制 scale、以及破盾后搬运状态复位；需要打回 M3 修复后按 FIDELITY_GATES §4 重新自审 + 三席独立复审。本席未改 production/test、未 commit，仓内仅新增本文件。
