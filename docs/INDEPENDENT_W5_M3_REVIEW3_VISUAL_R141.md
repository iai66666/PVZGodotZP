# W5-M3 第三轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-m3-review3-visual`（未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review3`。
> 项目：`D:\all\项目\PVZGodotZP`；审定生产基线 **HEAD=`96e94cc8cbe73d5c9d252fbe6f9c2a8593aec70e`**（`96e94cc`，W5-M3 第二轮 FAIL 全修 / R107）。开工与落盘前 `git status --porcelain` 为空；本席只读 production/test/data、未 commit；仓内只新增本报告。
> 仓外证据根=`D:\all\项目\DSH工作区`（下文相对此根）；原版对照=`work\pvz_research\_src\PvZ-Portable\src`（下称“源”）。

已读/核对：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` §2（逐关表/屋顶盆数/intro）、§3.1（KERNEL_PULT、LADDER_ZOMBIE）、§6（M3）、§8（首通范围、W5 finished-adventure replay deferred）；`docs\W5_M3_R105.md`、`W5_M3_R106.md`、`W5_M3_R107.md` 全文；`INDEPENDENT_W5_M3_REVIEW1_{VISUAL,DATA,MECH}_R141.md` 与 `INDEPENDENT_W5_M3_REVIEW2_{VISUAL,DATA,MECH}_R141.md` 的结论/FAIL 表；`W5_M2_R104.md`、`INDEPENDENT_W5_M2_REVIEW15/16/17_VISUAL_R141.md` 标题/结论/方法摘要；R107 生产 diff（`git show HEAD -- src`）全部；原版 `Zombie.cpp`（`DrawButter` 6247-6295、`Draw` 6297-6330、`GetTrackPosition` 9565-9580、`UpdatePlaying` 4583-4700、`Animate` 4938）与 `GameObject.cpp::BeginDraw`。

范围：只验 **5-3 / 5-2 / 5-1 / R106→R107 近期改动**；**首通**范围；W5 finished-adventure replay 按 WORLD5_SCOPE/R96 明确 deferred，未据此判定；未重扫 4-1 之前 / 第四大关旧全量。

## 0. 结论（先给 lead）

**FAIL（W5-M3 第三轮 视觉 / 坐标 / 宽屏席，审定 HEAD 96e94cc，首通范围）— 新视觉产品 FAIL = 1 条：`W5-M3-R3-VIS-01`（低~中，像素级错位；第二轮 W5-M3-R2-VIS-01 的 R107 修复未修对，误差反而扩大）。**

| ID | 严重度 | 一句话 |
| --- | --- | --- |
| **W5-M3-R3-VIS-01** | 低~中（G6 错位，玩家可见 52×49 贴图） | R107 `SyncButterOverlay` 把 `VisualRootOffset(15,-8)` **又加了一次**：overlay 是 `Sprite` 子节点（`Sprite.Position` 已含这 15,-8），R107 却在 Sprite-local 位置里再 `+(VisualRootOffset-29, VisualRootOffset-36)`。fresh 800 截图全图模板匹配 top-left=**(682,354)**，按项目自身轨迹中心套源公式应为 **(666.99,362.0)** → 偏 **(+15.0,-8.0) px**（= VisualRootOffset）；R106 旧值 (670,366) 本只偏 (+3,+4.5)，R107 移位 (+12,-12.5) 把它移得更远。1280-Wide 一致（降采样到 1066×600 后同为 (815,354)=内容根(133,0)+(682,354)）。 |

**除这一条外，R107 对第二轮其余 FAIL 的修复经本席 fresh 双窗实跑通过**（§2），官方三探针双窗全绿（M3 63/0、M2 136/0、M1 144/0，均 exit0）。但官方 M3 的 DrawButter 断言把 expected **用与产品相同的错误公式算出**（`R105W5M3Probe.cs:300`），是循环自证，所以 63/0 抓不到本条。W5-M3 需再打回修这一处定位并复审，不能按“视觉 PASS”合并。

## 1. 本轮 fresh 官方双窗证据（本席实跑，不是引用作者/前轮）

runner=`work\r142-chooser-rerun.ps1`（M3 用官方原版，`-Locale profile`；M2/M1 用 R2 的 locale-neutral 副本 `work\r142-chooser-rerun-r13data.ps1`，与官方只差删 `--locale/--lang`）。800 本次首跑触发 fresh `dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly`：**0 warnings / 0 errors / 6.81 s**（`runs\w5m3r3vis_800\build.log`，84 B）；其余 5 跑 `-NoBuild` 复用同一 freshly built DLL。

| 检查 | 结果 | 证据（相对 DSH工作区） |
| --- | --- | --- |
| `R105W5M3Probe` 800×600 | exit0；**63 pass / 0 fail**；713 行；5 PNG；`:15 visible=800x600`；`:32 root=(0,0) size=(800,600)`；SHA256 `08CBD53E07E8C28A6EB4CB9721D3DEBC8E9ED6128EE5477A9833BB94C45F478C` | `runs\w5m3r3vis_800\run.log`（SUMMARY `:553`） |
| `R105W5M3Probe` 1280×720-Wide（同 DLL，`-NoBuild -Wide`） | exit0；**63 pass / 0 fail**；713 行；5 PNG；`:15 visible=1066x600`；`:32 WIDESCREEN attach root=LevelScene position=(133, 0) size=(800, 600) visible=(1066, 600)`；SHA256 `B2B2CCD1CFA9A471220FF92825F78FCF3F46866C093EFE7D2F150F0F421A96F5` | `runs\w5m3r3vis_1280\run.log`（SUMMARY `:553`） |
| `R93W5M2Probe` 800×600 | exit0；**136 pass / 0 fail**；3951 行；24 PNG；SHA256 `8B822BEC35B79B7872C524987BD2F924E04FA201315B2B66716399F1EECA4CD6` | `runs\w5m3r3vis_m2_800\run.log`（SUMMARY `:3160`） |
| `R93W5M2Probe` 1280×720-Wide | exit0；**136 pass / 0 fail**；3953 行；24 PNG；SHA256 `189E16DA434065A275E54CA9A5799D61B4E1C56FDDF0998D2554A7D4D786535B` | `runs\w5m3r3vis_m2_1280\run.log`（SUMMARY `:3168`） |
| `R49W5M1Probe` 800×600 | exit0；**144 pass / 0 fail**；VALUES **91 / 0**（potCount=25、FLOWER_POT、savedLevel=42）；3095 行；37 PNG；battleHash=9C054AD5209480E2 len1068；SHA256 `1DC4D668701EAEF19F5E7E3682A42C7A4E1CA7A0067A84C7BF0944A271B7BBEE` | `runs\w5m3r3vis_m1_800\run.log`（VALUES `:537`、DIGEST `:538`、SUMMARY `:2426`） |
| `R49W5M1Probe` 1280×720-Wide | exit0；**144 pass / 0 fail**；VALUES **91 / 0**；3092 行；37 PNG；battleHash=9C054AD5209480E2 len1068；SHA256 `71B0885C3229DE5A4CD4BBBD1E860EB99B03A3275D87D0CED6C085340A839040` | `runs\w5m3r3vis_m1_1280\run.log`（VALUES `:537`、DIGEST `:538`、SUMMARY `:2426`） |

两窗日志的 R107 关键实测值逐字一致（只差 tag/输出路径/根 root 行）：`:255` DrawButter pos=(11.618368,-18.034817)；`:250` KERNEL start=0 speed=-0.105579846 scale=.95 / BUTTER start=-.879645943 speed=-.051554598 scale=.8；`:475` spawnSpeed=0.79291046 afterDetachSpeed=0.30200636 placedAt=274；`:518` eatBefore=.03→0/ eatLast−1→−1 / clip=anim_eat；`:530` 破盾粒子 pos=(361,477.5)==expected；`:549` fallback speed=.8021319→.80218166 / clip=anim_ladderwalk。

复现命令（本轮实际执行）：

```powershell
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5m3r3vis_800 -Locale profile -Resolution 800x600 -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5m3r3vis_1280 -Locale profile -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R105W5M3Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun-r13data.ps1 -Tag w5m3r3vis_m2_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun-r13data.ps1 -Tag w5m3r3vis_m2_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun-r13data.ps1 -Tag w5m3r3vis_m1_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun-r13data.ps1 -Tag w5m3r3vis_m1_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600
```

截图 SHA256（`runs\w5m3r3vis_800\` / `runs\w5m3r3vis_1280\` 的 01..05）：800 = `9F62792D…1D82`(01) `60BB2BE1…09C4`(02) `13BDF8DE…A7B`(03) `58379D87…DC7B`(04) `86544C11…8285`(05)；1280 = `3A61D219…B055`(01) `DFF8D862…BA1C`(02) `9074BADB…A970`(03) `82F710A9…C6B`(04) `B903622F…6944`(05)。**800 的 01 chooser 与 02 battle 与第二轮 800 同图逐字节相同**（`runs\w5m3r2vis_800` 同名 SHA256 相同）；03/04/05 因 R107 改动而变化（见 §2/§3）。

## 2. 新 FAIL：W5-M3-R3-VIS-01 — R107 DrawButter 把 VisualRootOffset 加了两次，偏移 (+15,-8) px

### 2.1 项目路径（HEAD 96e94cc）

- `src\Presentation\Actors\Actor.cs:518-537` `SyncButterOverlay`：`_butterSplatOverlay` 是 **`Sprite` 的子节点**（`:529 Sprite.AddChild(_butterSplatOverlay)`），`Centered=false`（顶-left 语义），`:535-537` 设

  ```csharp
  _butterSplatOverlay.Position = body.GetTrackCenterLocal("anim_head1") +
      new Vector2(State.Definition.VisualRootOffsetX - 29f, State.Definition.VisualRootOffsetY - 36f);
  ```

- 但 `Sprite` 的 Godot 节点位置**已经包含** VisualRootOffset：`src\Presentation\Actors\ActorSprite.cs:144-145` `_basePosition = new Vector2(visual.OffsetX + visualRootOffset.X, visual.OffsetY + visualRootOffset.Y + drawHeightOffsetY);`，`:165 Position = _basePosition;`。Z_01/Z_22 的 `visualRootOffset` 都是 **(15,-8)**（`src\Data\GameData\actors.json:4677-4679` Z_01、`:13623-13625` Z_22）。`GetTrackCenterLocal` 返回的是 **ReanimPlayer(Sprite-local) 坐标**（`src\Presentation\Reanim\ReanimPlayer.cs:797-807` 的 `GetTrackPointLocal`，不是 actor-root 坐标）。
- 所以 Sprite-local 的**正确**顶-left 是 `body.GetTrackCenterLocal("anim_head1") + (-29,-36)`；R107 的写法把 (15,-8) 再加一遍。**换算**：overlay 实际 stage 顶-left = State + Sprite.Position(15,-8) + overlay.Position(11.618,-18.035) = State + (26.618,-26.035)；源应为 State + (15,-8) + bodyLocal(25.618,25.965) − (29,36) = State + (11.618,-18.035)。差 = **(+15,-8) = VisualRootOffset**。

### 2.2 原版（与第二轮 VIS-01 相同，本席重读原文确认）

- `Zombie.cpp:6247-6295 DrawButter`：普通有 body reanim 的僵尸（5-3 的 Z_01/Z_02/Z_22 全是）`:6253-6263` 由 `GetTrackPosition("anim_head1", aOffsetX, aOffsetY)` **整体改写**为轨迹点（`Zombie.cpp:9565-9580`：`aMatrix.m02 + mPosX` / `aMatrix.m12 + mPosY`，即世界轨迹中心）；`:6264-6265 aOffsetX -= mPosX + 29; aOffsetY -= mPosY + 36;`；`:6294 PvzpDrawImageScaledF(..., aOffsetX, aOffsetY, 1, 1)` 以**左上角**画。`Zombie::Draw` `:6327-6329` 在 body 之后、`mButteredCounter>0` 时调用。合起来：**贴图左上角 = 轨迹中心世界坐标 − (29,36)**（这是第二轮视觉报告 §3 已确立、本轮复读原文确认的公式）。
- 没有 POGO/Garg/Squash/Wallnut/Tallnut 等特例适用（5-3 allowed=Z_01/Z_02/Z_22，全走默认分支）。

### 2.3 实测定量（fresh 800 + 1280 双窗，像素级）

1. fresh 800 日志 `runs\w5m3r3vis_800\run.log:255`：`visible=True size=52x49 centered=False z=0 pos=(11.618368, -18.034817) ... counter=101`；`:258` 同一次运行 `startX=655.37274 ... movedWhileButtered=False`（目标被 butter 冻结，X 不变）。`runs\w5m3r3vis_1280\run.log:255` 的 pos 与 counter **逐字相同**。
2. 对 `runs\w5m3r3vis_800\w5m3r3vis_800_03_kernel_butter_hit.png` 做**全图模板匹配**（原图 `assets_local\generated\startup_slice\reanim\textures\reanim\Cornpult_butter_splat.png` 52×49，alpha≥128 的 1498 个采样点，平均绝对差）：**唯一命中 top-left=(682,354)**，err=3.63；次优 err=17.4（脚本 `work\w5-m3-review3-visual-r141\tm.py`）。
3. 该值与本席独立算的源公式一致地反推出 State：`682 − 15 − 11.618368 = 655.38` ≈ 日志 State.X=655.37274 ✓；`354 + 8 + 18.034817` → State.Y=380.0348。轨迹中心 = State + Sprite(15,-8) + bodyLocal(25.618368,25.965183) = **(695.9911, 398.0)**；源顶-left = **(666.9911, 362.0)**。实测 (682,354) − 应为 (666.99,362.0) = **(+15.009, −8.0)**，恰好是 Z_01 的 `visualRootOffset=(15,-8)`。
4. **1280-Wide 同样错**：把 `w5m3r3vis_1280_03_kernel_butter_hit.png` 用 bilinear 降回 1066×600（宽屏实际 visible=1066×600、window=1280×720 → 1.2 拉伸），模板匹配 top-left=**(815,354)**，err=9.31，次优 17.77；815 − 内容根 133 = **682**，Y=354 → **与 800 内容坐标完全一致**（`work\w5-m3-review3-visual-r141\tm_wide.py`）。即不是宽屏多/漏偏移，而是两窗同一个 Sprite-local 重复加。
5. 对照：本席同法重测第二轮 800 截图 `runs\w5m3r2vis_800\w5m3r2vis_800_03_kernel_butter_hit.png` → top-left=**(670,366)**（err=2.93），与 REVIEW2 §3 的 (670,366) 一致。R107 把 top-left 移了 **(+12,−12.5)**（正是新加 `(15,-8)` 替换旧 `(0,-7)` 的差）；相对源的误差由 R106 的 (+3,+4.5) 变成 **(+15,−8)**，没有修好、反而更偏。

### 2.4 为什么官方 63/0 没抓到（循环自证）

`src\Dev\R105W5M3Probe.cs:300`：

```csharp
var butterExpectedPos = targetNode?.Sprite?.Body?.GetTrackCenterLocal("anim_head1") + new Vector2(target.Definition.VisualRootOffsetX - 29f, target.Definition.VisualRootOffsetY - 36f);
```

与产品 `Actor.cs:535-537` 是**同一个错误表达式**；`:301-302` 只断言 `overlay.Position == 这个 expected`，没有把 Sprite 自己的 `Position`（VisualRootOffset）计入世界变换、也没有用原版 `GetTrackPosition` + 左上角公式做独立 oracle。故其 PASS 只证明“overlay.Position 等于自己算的 expected”，不证明它与源 DrawButter 的画面位置一致。本席的模板匹配才有独立地像素证据。

### 2.5 为什么计 FAIL / 建议修法

`FIDELITY_GATES` G6：“贴图…错位要查 pivot/origin”；§0.2“不接受看起来差不多…逐项要原版常量/函数”。这是玩家可见的 52×49 持续贴图（400t），R107 新改的定位与源公式差整整一个 VisualRootOffset（15,8 px，量级大于 R2 的 3/4.5 px）。严重度低~中（不影响任何玩法/坐标/宽屏逻辑），按门禁仍属产品错位，须修后复审。

**建议一行级修法（保持 `Sprite` 子节点、`Centered=false`）**：Sprite-local 顶-left 直接用代码

```csharp
_butterSplatOverlay.Position = body.GetTrackCenterLocal("anim_head1") + new Vector2(-29f, -36f);
```

（即去掉 `VisualRootOffsetX/Y` 两个加项；正确值应为 (−3.381632,−10.034817)，而当前是 (11.618368,−18.034817)。若坚持把 offset 写进 actor-root 坐标，则必须挂到 `Actor` 根下而不是 `Sprite` 下，并注意 Sprite 的 scale 变换；更简单是前者。）同时把官方探针的 oracle 改成按世界坐标：`overlay 顶-left 世界 = State + Sprite.Position + overlay.Position` 与 `trackCenterWorld − (29,36)` 比较，而不是拿同一个产品表达式当 expected。

## 3. 第二轮 FAIL 的 R107 修复复核（本席 fresh 双窗实跑）

| 第二轮项 | R107 修 | 本席复核（fresh 800 & 1280 日志同值） | 判定 |
| --- | --- | --- | --- |
| **W5-M3-R2-VIS-01** DrawButter 定位 | `VisualRootOffset−29/−36` 作为 Sprite-local | 见 §2：实偏 (+15,−8)（R106 为 +3,+4.5） | **未修好（= R3-VIS-01，FAIL）** |
| R2-VIS-01 同块的 Centered/Z | `Centered=false`、`ZIndex=0`（相对 body 同层） | 日志 `:255 centered=False z=0`、两窗同；Godot `z_as_relative` 默认 true、overlay 是 Sprite 最后加的 child ⇒ 与 body 同 effective z，修正 R106 的 ZIndex=1 | PASS（Z/中心部分） |
| **M3-R2-VIS-01** LADDER 破盾粒子固定点 | `particleActorOffsetX/Y=31/80`，绕 track 中心 | `:530 pos=(361,477.5)==expected=(361,477.5) posOk=True` 两窗同；State 330/397.5 → State+(31,80) 与源 `Zombie.cpp:7597-7599` 一致，且 widescreen 未加 133 | PASS |
| R2-DATA-01 Z_22 damageStates 素材 | armUpperImage=`...LADDER_OUTERARM_UPPER2`、armTrack=`Zombie_outerarm_hand`、armParticle=`reanim/Zombie_outerarm_hand.png`、headParticle=`particles/ZombieLadderHead.png` | `:24` 探针精确 pattern 通过；资产存在（`startup_slice\reanim\textures\reanim\Zombie_outerarm_hand.png` 1771B、`startup_slice\images\particles\ZombieLadderHead.png`）；`Zombie_ladder.json` images 含该 LADDER 符号。**本席只做数据/资产/探针层面复核，未另跑掉臂掉头动态** | PASS（数据/资产） |
| R2-MECH-01 搬梯速度 .79..81 | `PickRandomSpeed` carrying 分支 | `:475 spawnSpeed=0.79291046 afterDetachSpeed=0.30200636 placedAt=274` 两窗同（R106 是 540t） | PASS |
| R2-MECH-02 Butter 全局冻结+停声 | `butterFrozen` 跳过全组件；ApplyButter StopZombieSound | `:27` 60 Steps：Jack/Digger/Newspaper/Dancer/Pogo/Balloon 计时全冻结、counters=340（Bungee 370）、停止 cue=[jackinthebox,foley_digger] 两窗同 | PASS（机制/音频席另有详证） |
| R2-MECH-03 放梯目标消失回退 | carrying=true 后 `StartWalkAnim(0)` → .79..81 / anim_ladderwalk | `:549 speed .8021319→.80218166, override/walkAnim/clip=anim_ladderwalk, hasLadder=False` 两窗同 | PASS |
| R2-MECH-04 死亡清 Butter | MowDown/ApplyBurn/PlayDeathAnim/DieWithLoot 清 counter | `:28` mower/burn/death/dieLoot 4 路 `butter=0` 两窗同 | PASS |
| R2-DATA-01 吃中盾破 EatAnimTime 残留 | 保持 Attacking，EatAnimTime=0/EatAnimLastTime=−1 | `:518 eatBefore=.03 eatLastBefore=.015 → eatTimeAfter=0 eatLastAfter=−1，speed 不变，clip=anim_eat` 两窗同 | PASS |
| R2-OBS-01 KERNEL 首帧中心缩放 | LevelProjectileLayer 条件加 `|drawScale−1|>1e−6` | `src\Level\LevelProjectileLayer.cs:165-174` 现对 rot0/scale.95 走 native-centre DrawSetTransform；另一分支 :178 才 top-left。` :250 start=0 scale=.95` 两窗同。本席只静态复核代码分支（亚像素项） | PASS（代码）/不计独立像素断言 |

首轮 4 条 VIS（ladder z、butter 贴图/400t、DrawScale、盾破搬梯复位）仍由 63/0 与日志 `:27/:28/:250/:255/:258/:475/:518/:530` 覆盖，未发现回归。

## 4. 5-3 UI / 宽屏 / 坐标复核（无新的其它 FAIL）

- **5-3 chooser / battle（800）**：`w5m3r3vis_800_01_53_chooser35_kernel.png` 本席目检：左侧 35 张池（8 列×4 整行 + 末行 3 张），KERNEL_PULT(100) 卡在末行，6 张已选槽含 KERNEL(100)，右街景有 Z_22 持梯预览；`..._02_53_battle15pots.png`：15 个预置盆仅 cols0..2 × row0..4、6 卡（含 KERNEL 100 与 FLOWER_POT 25）。**01/02 两张的 SHA256 与第二轮 800 完全相同**，UI 视觉未回归。
- **1280×720-Wide**：`window=(1280,720)`、`visible=1066x600`、root `LevelScene position=(133,0) size=(800,600)`；本席目检 1280 的 01 chooser（35 卡、街景、HUD 左上锚定，无越框/拉伸）、02 battle（15 盆/6 卡，屋顶铺满）、03（黄油在头，见 §2）、04/05（梯子/后续，正常）。`w5m3r3vis_1280_03` 降采样后内容坐标与 800 逐项同（§2.3）。两窗日志 `:255/:475/:518/:530/:549` 数值逐字相同；未用 screen pixel 参与玩法。
- **已放梯与层级**：63/0 中 `:472` ladder layer Z=9 < zombie body Z=10；800 `..._04_53_ladder_on_wallnut.png` 目检梯子在 WALL_NUT 上且在同排 Z_22 身体之后（R106 已有 6× 放大证据），本轮 04 图在 R107 快速度下仍正常（placedAt=274，盾 0，开始爬）。1280 04 同画面、位置一致。
- **5-2 / 5-1**：fresh R93 双窗 136/0、R49 双窗 144/0 + VALUES 91/0 + battleHash 9C054AD5209480E2 len1068 未变；5-1 25 盆/FLOWER_POT/savedLevel42；5-2 池 34。仅看视觉/宽屏范围无回归（本席未重扫旧全量）。
- **坐标/宽屏**：R107 未引入任何 `GetViewport/Widescreen` 参与玩法；新增的是 Sprite-local 偏移（错在叠加 VisualRootOffset，见 §2）和固定 actor 原点粒子（正确按 State+offset，两窗同）。

## 5. OBS（不计 FAIL，供修 R3-VIS-01 时一并处理）

- **OBS-01（探针自证）**：`R105W5M3Probe.cs:300` 的 `butterExpectedPos` 与产品表达式相同（上文 §2.4），应改为独立世界坐标 oracle，否则以后再改错位置仍会绿。
- **OBS-02**：`Actor.cs:533-534` 的注释“Sprite local adds the visual-root offset”是这次误解的根源；Sprite-local 的 `GetTrackCenterLocal` 已经在 Sprite 的（含 root offset 的）坐标系内，不应再加 VisualRootOffset。
- **OBS-03（仅提醒，未计新 FAIL）**：`SyncButterOverlay` 仍只有默认 `anim_head1` 分支（无源 `DrawButter` 的 Newspaper/Catapult/POGO/Garg/Squash/Wallnut/Tallnut 特例）；5-3 allowed 只有 Z_01/Z_02/Z_22（全默认）故不影响本关，是第二轮已记录的通用性债务。

## 6. 已做 / 未做（诚实边界）

- **已做**：HEAD 96e94cc clean 下 fresh build + 官方 `R105W5M3Probe` 800×600 / 1280×720-Wide 各 63/0；`R93W5M2Probe` 双窗各 136/0；`R49W5M1Probe` 双窗各 144/0 + VALUES 91/0；读 R107 全部 production diff 与 R107 文档；对 fresh 800/1280 03 截图做全图模板匹配、对照第二轮 800 03 截图、4× 最近邻放大目检（`work\w5-m3-review3-visual-r141\crop_r3_800_butter_4x.png`）；目检 800/1280 的 01/02/04/05；读源 `DrawButter/Draw/GetTrackPosition/UpdatePlaying/Animate` 与 `GameObject::BeginDraw`、`ActorSprite.Configure`、`ReanimPlayer.GetTrackCenterLocal`。
- **未做/不冒称 PASS**：未重跑 Core/golden/selftest/validate-data/capability/CoordinateGate/LevelIdGate（只取证官方三探针双窗；不引用作者或前轮数字当本席新证据）；未自然打完 20 波/奖励；未跑 CN/HD/全屏/第三窗；未另建临时探针（所有新结论来自 fresh 官方日志 + 只读源码 + 截图模板匹配）；未动态复跑掉臂/掉头；未重扫 4-1 前或 W4 旧全量。
- **与并行席关系**：本轮并行 DATA/MECH 席结论以他们自己的报告为准；本席只报视觉/坐标/宽屏新发现，不重复计他们的编号。

## 7. 最终判定

**FAIL — W5-M3 第三轮视觉 / 坐标 / 宽屏席，审定生产基线 HEAD 96e94cc（工作树 clean），首通范围：新视觉 FAIL = 1 条（`W5-M3-R3-VIS-01`，R107 DrawButter Sprite-local 位置重复加 VisualRootOffset，fresh 800/1280 双窗实测偏 (+15.0,−8.0) px；R106 旧值为 +3,+4.5）。第二轮其余 FAIL 的 R107 修复经本席 fresh 双窗及日志复核通过；未发现其它新的视觉/坐标/宽屏 FAIL。请打回按 §2.5 去掉 VisualRootOffset 两个加项（Sprite-local 用 `+(-29,-36)`）并同步官方探针 oracle，再按门禁进入下一轮完整三席复审。** 本席未改 production/test、未 commit，仓内仅新增本文件。
