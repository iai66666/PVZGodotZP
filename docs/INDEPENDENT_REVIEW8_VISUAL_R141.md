# W4 独立验证 #8 — 视觉 / 坐标 / 宽屏派（R141）

> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`（本席=视觉/坐标/宽屏，成员 `w4-review8-visual`，fresh 第八轮）。
> 项目：`D:/all/项目/PVZGodotZP`。受审快照：`HEAD=f8f3ec5756d2ca817ecfce91cbcac03b9d91c8cc`（f8f3ec5；`fix(r141): round-7 review — OneShot frame mapping, READY mower/balloon gates, newspaper rip, catapult MowDown, seed boundary, audio cues`）。开工时 `git status --short` 无输出（clean）；收尾时仅 peer 的未跟踪 `docs/INDEPENDENT_REVIEW8_DATA_R141.md` 与本席唯一新增的 `docs/INDEPENDENT_REVIEW8_VISUAL_R141.md`。
> 本席**只读**：未改 production/test、未 commit，主仓只新增本报告。辅助 work-only HEAD 副本/独立探针/运行日志全部在 `D:/all/项目/DSH工作区/work/r8vis*`、`work/r8vis-runs`、`runs/r8v*`、`runs/r8vis_*`（不在主仓）。
> 口径：`[S]`=本地 PvZ-Portable 源码（`D:/all/项目/DSH工作区/work/pvz_research/_src/PvZ-Portable/src`）；`[P]`=本席本轮 fresh 真窗实跑/独立数值或像素。**未运行原版 exe/录像**；不把 `[S]` 写成原版实机录像。

## 0. 结论（先给 lead）

**FAIL（1 个新的产品视觉失败簇，来自 Round16/R7-02 的 `Zombie_surprise` 修复，含两个互证的方面）。** Round16 主修复的其余各项本轮真窗复核 PASS：OneShot 帧位置（R7-V1）、Puff 帧位/寿命、Digger dirt、Zamboni/Catapult MowDown 爆炸（R7-D2）、R129 边界（多 seed）、R7-01/R7-D1 门的官方回归。

- **R8-V1（FAIL，新视觉偏位）**：`src/Actors/ActorSimulation.cs:1125-1126` 发 `Zombie_surprise` OneShot 时把 `VisualRootOffset` 又加进世界坐标：`actor.X + VisualRootOffsetX - 11` / `actor.Y + VisualRootOffsetY`。源 `Zombie.cpp:7589 AddAttachedReanim(-11,0)` 的相对点是 `mPosX/mPosY`（`Zombie.cpp:4399 AttachmentUpdateAndMove(mAttachmentID, mPosX, mPosY)`；`Attachment.cpp:182-220 SetPosition`），**不是**精灵根。Z_06 的 `visualRootOffset=(15,-8)`（`actors.json:7204-7210`，evidence 写明 `Actor state stays raw mPos`）。真窗实测（双窗相同）：state=(140.0037,250)，节点 actual=(144.0037,242)，源期望=(129.0037,250)，**delta=(+15,-8)=vroot**。即 surprise 整幅画偏右 15 px、偏上 8 px。
- **R8-V2（FAIL，源根本不显示 / 端口过绘 125 tick）**：同一 `Zombie_surprise` 在源 `Zombie.cpp:8607-8616` 中是 `DropShield(0)` 后**同一 tick** `DieWithLoot()` → `Zombie.cpp:7327-7331 DieNoLoot` → `7429 AttachmentDie(mAttachmentID)` → `PvpLib/Attachment.cpp:641-648` 对 `EFFECT_REANIM` 调 `ReanimationDie()` → `Reanimator.cpp:1102-1114` 置 `mDead=true` → `933-934 DrawRenderGroup` 直接 return。源这个 reanim 创建即销毁，**一帧都不会画**（同 tick 没有 Update/Draw 间隙）。端口却作为普通 125-tick `OneShotReanimEffect` 播放：本席探针在 12 tick 时 `cursor=1.344`、`LastDrawnPartCount=1`（双窗）。R7-02 该保留的是 `newspaper_rip` 音效（+ 破盾粒子）；可见的 surprise 是过绘。
- 以上两项同源于 R7-02，一条修复（见 §3.3 建议）即可同时关闭。**在修复并 fresh 重验前，按 FIDELITY_GATES §0.2/§4 不能宣布第八轮通过/发布。**
- **R8-V3（新 FAIL / 待定位，R131 像素 oracle 双窗红）**：fresh `R131HitFxLayerProbe` 800×600 **pass=100 fail=3**（`row0/3/4_pea_manual`：`nextOpaqueOverlap=31 nextOpaqueVisible=1`，即被 next-row 僵尸完全遮挡的像素上粒子仍改变 >2 灰度）exit1；1280×720 -Wide **pass=96 fail=7**（row0..4 全 `nextOpaqueOverlap=40 nextOpaqueVisible=1`，另 `row5_puff_manual` / `row5_scaredy_puff_manual` `targetExclusiveVisible/Overlap=49/67=73%` 低于探针 >80% 阈值）exit1。日志 `runs/r8vis_131hitfx_{43,169}/run.log`。层代码自 ed18fd4 未改、该探针在 review7 矩阵未跑；本席未及判定是缩放/抗锯齿的 oracle 边界还是真实 1px 层级回退（4:3 也红，不能记绿）。详见 §4A。
- **其余本轮真窗 PASS**：R164 BurnReview5Probe **48/0 双窗**（800×600；1280×720 -Wide visible 1066×600）；本席独立 work-only 探针 **23 pass / 1 fail 双窗**（唯一 fail 即 B1=R8-V1）；R129 seed 987654321 **408/0 双窗**、default 20261213 **404/0 双窗**、HD+424243 **412/0 双窗**、**本席新选 seed 3141592653 410/0 双窗**；fresh 官方探针矩阵 **冻结于 55/64 runs：53 绿 + 2 红（R131HitFxLayerProbe 43=100/3、169=96/7，见 R8-V3）**（余 9 runs 未回，标未验，§5；后台已在本席落盘前停止）；`dotnet test … --no-build` **1860 passed / 0 failed**；CoordinateGate PASS 189 files / LevelIdGate PASS 170 files。

## 1. 方法 / 基线（本席自己跑）

- 必读并已核对：`docs/FIDELITY_GATES.md`（§0/§2 G1–G7/§4/§7）、`docs/USER_BUG_LEDGER_W1_W3.md` 全 343 行、前七轮 `docs/INDEPENDENT_REVIEW{,2,3,4,5,6,7}_*`（至少全部 VISUAL 与第 7 轮 MECH/DATA 结论）、`W4_REVIEW7_ONESHOT_MOWER_R167.md`、`W4_REVIEW6_ONESHOT_MOWER_R166.md`、`W4_RESUME_REGRESSION_R141.md`、`ROUND16_R129_SOURCE_BOUNDARY_R141.md`、`ROUND16_AUDIO_REDFIX_R141.md`、`W4_GOLDEN_RECORD_R141.md`、`W4_LEVEL410_R141.md` 相关节。
- `git show f8f3ec5` 逐文件读 Round16 生产 diff（`ActorSimulation.cs`、`ActorInstance.cs`、`OneShotReanimRules.cs`、`OneShotReanimEffect.cs`、`CombatDamage.cs`、`LevelRuntime.Mowers.cs`、`ActorSceneBridge.cs`、`ActorSceneContracts.cs`、`particles.json`）。
- 真窗 runner：官方 `D:/all/项目/DSH工作区/work/r142-chooser-rerun.ps1 -Locale en -Resolution 800x600|1280x720 [-Wide] -Scene … -TimeoutSec 300 -NoBuild` 用于 fresh 官方矩阵；`work/r8vis/r8vis-runner.ps1`（本席新建，指向 **work-only HEAD 副本** `work/r8vis/repo`，支持 `-Extra` 传 `--seed=`/`--hd=1`）用于独立探针与 R129 seed 泛化。两者各自 tag 独立 APPDATA/profile。
- 独立探针：`git archive HEAD` → `work/r8vis/repo`（`assets_local` junction 指主仓、`.godot` 复制）。仅在 work-only 副本新增 `src/Dev/R8VisualAuditProbe.cs/.tscn`（**不在主仓**）；dotnet build 0 errors。真实 `LevelScene.tscn` 1-1、`Engine.TimeScale=0` 下 `rt.Step()` 逐 100 Hz tick、`DisplayServer` 真 Windows 窗：4:3 window=800x600 visible=800x600；16:9 window=1280x720 visible=1066x600。双窗日志 `D:/all/项目/DSH工作区/runs/r8v_probe_43/run.log`、`runs/r8v_probe_169/run.log`。
- 静态门禁：`tools/fidelity/CoordinateGate.ps1` → PASS 189 files；`tools/fidelity/LevelIdGate.ps1` → PASS 170 files。Core：`dotnet test tests/PVZGodotZP.Core.Tests/… --no-build --nologo -v q` → **1860 passed / 0 failed / 0 skipped**（exit 0；用 HEAD 后 04:42:30 的测试 dll，未重编）。
- 新方法（§0.6 要求）：(1) 用 work-only 独立探针直接读 OneShot `ReanimPlayer.Cursor`/`LastDrawnPartCount` 比对源公式并**断言新代码事件的 X/Y 与源 `mPos±offset` 的差**（不只看节点存在）；(2) 对 R129 换一个**此前未用过的 seed 3141592653** 双窗泛化；(3) 对 R7-02 surprise 反向追 `DieWithLoot → AttachmentDie → ReanimationDie → DrawRenderGroup` 整链，确认源是否真的会画。

## 2. R8-V1（FAIL）— R7-02 `Zombie_surprise` 事件坐标多加了 `VisualRootOffset`（实测 +15,−8）

### 2.1 源与端口逐行

- [S] `Lawn/Zombie.cpp:7586-7590`（`DropShield` NEWSPAPER, flags=0）：`PlayFoley(FOLEY_NEWSPAPER_RIP); AddAttachedReanim(-11, 0, REANIM_ZOMBIE_SURPRISE);`
- [S] `Lawn/Zombie.cpp:8366-8378`：`AddAttachedReanim` 先 `mApp->AddReanimation(mX + thePosX, mY + thePosY, 0, theReanimType)` 再 `AttachReanim(mAttachmentID, aReanim, thePosX, thePosY)`。
- [S] `Lawn/Zombie.cpp:4396-4399`：每 tick `mX = int(mPosX); mY = int(mPosY); AttachmentUpdateAndMove(mAttachmentID, mPosX, mPosY);`（用 float mPos 复位）；`PvzpLib/Attachment.cpp:182-220 SetPosition` → `aNewPos = mOffset * thePosition` = `(mPosX-11, mPosY+0)`。**源世界锚点 = (mPosX−11, mPosY)**。
- [P] 数据 `src/Data/GameData/actors.json:7204-7210`（Z_06）：`"visualRootOffset": {"x": 15, "y": -8, "evidence": "…Actor state stays raw mPos; sprite/ground shadow/corpse follow state+visualRootOffset."}`；`src/Actors/ActorDefinitions.cs:495-498` 的 `VisualRootOffsetX/Y` 只供 Sprite/Shadow/corpse 用，`Actor.cs:114/126` 把 Actor 根放 `state.X/Y`、Sprite 才加 vroot。
- [P] 端口新代码 `src/Actors/ActorSimulation.cs:1112,1121-1127`：

```csharp
if (droppedShield == ArmorFoley.ShieldNewspaper)
{
    host.PlayCue(ArmorFoley.NewspaperRipCue);
    host.ReportActorEvent(new ActorEvent(ActorEventType.OneShotReanim, actor.Handle, actor.ActorId,
        0, actor.Row * 10 + 2, 0, 0, actor.X + actor.Definition.VisualRootOffsetX - 11f,
        actor.Y + actor.Definition.VisualRootOffsetY, 0, "Zombie_surprise||12|0"));
}
```

  → 事件坐标 `(mPosX+15−11, mPosY−8)` = `(mPosX+4, mPosY−8)`，相对源 **偏 (+15, −8)**。同项目其它 AddReanimation OneShot 都用 raw actor.X/Y：`LevelRuntime.Mowers.cs:426-428` Puff = `snapshot.X-73, snapshot.Y-56`；`World4Digger.cs:252-254,300-302` dirt/surprise = `actor.X+offset`（source `AddAttachedReanim(23,93)` 同式，无 vroot）。所以不是坐标空间整体换算，而是 R7-02 新行混入了 Sprite 的 visual-root 偏移。

### 2.2 真窗实测（[P]，4:3 与 16:9 逐字相同；`runs/r8v_probe_{43,169}/run.log`）

| 量 | 4:3 | 16:9 |
|---|---:|---:|
| 命中时 Z_06 state.X,state.Y | 140.0037, 250 | 140.0037, 250 |
| `Zombie_surprise` OneShot node.Position | **144.0037, 242** | **144.0037, 242** |
| 源期望 `(state.X−11, state.Y)` | 129.0037, 250 | 129.0037, 250 |
| 差（actual−sourceExpected） | **(+15, −8)** | **(+15, −8)** |
| Z_06 `VisualRootOffset` | (15, −8) | (15, −8) |
| node.ZIndex | 22 = row2*10+2 | 22 |

- 日志原文（43）：`R8V B surprise state=(140.0037,250) vroot=(15,-8) actual=(144.0037,242) sourceExpected=(129.0037,250) vrootApplied=(144.0037,242) deltaActualMinusSource=(15,-8) z=22`；`R8V FAIL B1 R7-02 Zombie_surprise node at source AddAttachedReanim(-11,0) from mPos = (X-11,Y); NOT +VisualRootOffset …`。169 同值。
- 独立探针汇总 `R8V SUMMARY tag=r8v_probe_43 pass=23 fail=1 wide=False`、`…169 … pass=23 fail=1 wide=True`；唯一 FAIL 即 B1。
- **为什么 R164 48/0 没抓到**：`src/Dev/R164BurnReview5Probe.cs:625-631` 的 R7-02 断言只查 `npSurpriseNode != null` 与 `GetChildren().OfType<ReanimPlayer>().Any(p => p.Definition != null)`，**没有任何 Position 断言**；它不能证明世界坐标相等。
- 截图/裁切：`runs/r8v_probe_43/r8v_probe_43_B_surprise.png`（真窗，surprise 面在 mower 右侧）、本席标注根锚 `work/r8vis/B_surprise_annotated_43.png`（绿=源期望根、红=端口实际根；标注的是 reanim root，非脸部中心）。

## 3. R8-V2（FAIL）— 源同 tick 杀掉 surprise（`ReanimationDie`），端口却真画 125 tick

### 3.1 源链（同一个 `DropShield(0)` 之后）

- [S] `Zombie.cpp:8607-8616`（MowDown 的 puff 分支，DYING/BURNED/…）：`if (mPlantRow[mRow] != PLANTROW_POOL) { DropHead(0U); DropArm(0U); DropHelm(0U); DropShield(0U); } DieWithLoot(); return;`。
- [S] `Zombie.cpp:7327-7331` `DieWithLoot()` → `DieNoLoot(); DropLoot();`；`Zombie.cpp:7426-7429` `DieNoLoot()` → `StopZombieSound(); AttachmentDie(mAttachmentID);`。
- [S] `PvzpLib/Attachment.cpp:592-670` `AttachmentDie` 对 `EFFECT_REANIM` 调 `aReanimation->ReanimationDie()`（641-648）；`PvzpLib/Reanimator.cpp:1102-1114 ReanimationDie` 置 `mDead=true`；`Reanimator.cpp:931-934 DrawRenderGroup` `if (mDead) return;`。
- `DropShield` 与 `DieWithLoot` 是同一 call stack、同一 tick 同步调用；中间没有 `Reanimation::Update` 或任何 Draw。→ 源的 `Zombie_surprise` 只被创建/挂接随即死亡，**一帧都不可见**。
- 源的可见/可听结果只剩：`FOLEY_NEWSPAPER_RIP`（7588）、`PARTICLE_ZOMBIE_NEWSPAPER`（7581-7582，端口由 `ApplyArmorAppearance` 破盾粒子覆盖）、破盾隐藏/切图。`anim_gasp` 的 body reanim 也因同一 `DieNoLoot` 不显示。

### 3.2 端口实测

- [P] `ActorSimulation.cs:1124-1126` 的 `OneShotReanim` → `OneShotReanimEffect.Configure`（`TimelineFrames=15`→ N=15）→ `_totalUpdates=ceil(15*100/12)=125`（`OneShotReanimRules.cs:20-22`）→ `_Process` 到 125 tick 才 `QueueFree`。
- [P] 真窗探针：`R8V PASS B0b Zombie_surprise advances cursor and draws visible parts after 12 ticks detail=cursor 0->1.344 parts 0->1`（43 与 169 同）。`R8V PASS B0 … rip+1 …` 显示 rip 确已播放（正确要保留）。R164 的 `node=True` 与 `surprise … gate` 也证明节点真实存在并绑定/绘制。
- 结论：端口在源不显示的地方额外画了一幅 125 tick（1.25 s @100 Hz；N15/12 fps）的 surprise 脸。即使把位置改对（R8-V1），也应去掉此可见 OneShot。

### 3.3 修复方向（仅建议，本席未改代码）

在 `ActorSimulation.ApplyMowDownPuffDropParts` 的 `droppedShield == ArmorFoley.ShieldNewspaper` 分支**保留** `PlayCue(ArmorFoley.NewspaperRipCue)`，**删除**这条 `OneShotReanim Zombie_surprise` 事件（源同 tick 由 `AttachmentDie` 销毁，不显示）。若要保留源 `DropShield` 其它调用路径（活僵尸掉盾）的 surprise，那属于另外的现有 path，与本次 MowDown puff 分支无关。加一条真窗 Core/探针断言：该 MowDown puff 命中后 `newspaper_rip` cue +1、盾清 0、**不存在** `OneShotReanim_Zombie_surprise_*`（或存在≤0 tick），并保留 R8-V1 的源坐标公式（`actor.X−11, actor.Y`，不得加 vroot）防再犯。

## 4. Round16 主修复正向复核（本席真窗 [P]）

### 4.1 R7-V1 OneShot 帧位置 — PASS

`runs/r8v_probe_43/run.log`、`runs/r8v_probe_169/run.log`：直接向 Z_01 发 `Puff|anim_puff|12|0`（N=9，rate=12），每点 `hostDelta=elapsed`。端口 Cursor 与独立按源 `mAnimTime*(N-1)` 计的值（`elapsed*12/(9*100)*8`）逐点相同（双窗同字）：

| elapsed | 0 | 1 | 3 | 10 | 20 | 37 | 50 | 60 | 70 | 74 | 75 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---|
| port Cursor | 0 | 0.1067 | 0.32 | 1.0667 | 2.1333 | **3.9467** | **5.3333** | **6.4** | **7.4667** | **7.8933** | node gone |
| 源 framePos | 0 | 0.1067 | 0.32 | 1.0667 | 2.1333 | 3.9467 | 5.3333 | 6.4 | 7.4667 | 7.8933 | mDead |

- A0：Puff node 在 `(X−73,Y−56)`、`ZIndex=row*10+2`；anim_puff、N=9、`LastDrawnPartCount=1`。elapsed=70 仍 `parts=1`（不再提前钳到全透明末帧 8）。A2：75 tick 后 `gone=True`（total=75 正确）。
- A3 frame-range：`Digger_rising_dirt||24|0`（N=25 rate=24, full timeline）3 tick 后 `Cursor=0.6912`（`3*24/(25*100)*24`）、`parts=1`、anim=full。双窗相同。
- 官方 R164 双窗 `R164 BURN PASS R7-V1 … c37=3.947 c50=5.333 c60=6.4 c70=7.467 parts70=1 c74=7.893 alive75=False`；**48 pass / 0 fail**（`runs/r8vis_burn_43`、`runs/r8vis_burn_169`，exit0）。

### 4.2 R7-D2 Catapult / Zamboni MowDown 爆炸 — PASS（真窗，双窗同值）

真实 running mower 命中 Z_13 / Z_23（`runs/r8v_probe_43/run.log`、`…169`）：

| 目标 | 命中 state | fx `CenterX,CenterY` | 期望 (X+80,Y+60) | z | Drawn / Missing | Particle events | explosion cue | removed |
|---|---|---|---|---:|---|---:|---:|---|
| Z_13 zamboni | 129.2499,250 | 209.2499,310 | 209.2499,310 | 21 | 3 / 0 | 0→1 | 0→1 | True (guard42) |
| Z_23 catapult | 221.7706,250 | 301.7706,310 | 301.7706,310 | 21 | 3 / 0 | 1→2 | 1→2 | True (guard62) |

- `ParticleEffect_zamboni_explosion_*` / `ParticleEffect_catapult_explosion_*` 节点存在、`Visible`、`State.LiveParticleCount=3`、`MissingTextureCount=0`（新拷贝的 `Zombie_catapult_pole_damage.png` 等 6 发射器贴图均实际解析，无缺失 warning）。截图 `runs/r8v_probe_43/r8v_probe_43_C_zamboni_explosion.png`、`…_C_catapult_explosion.png`（及 169 同）。
- 4:3 的 C 行数值逐字同 16:9；R164 同时也通过 `R7-D2 … zamboni_explosion+explosion+DieWithLoot … drawn3` / `catapult_explosion` 两条。
- `particles.json` 的 `catapult_explosion` 6 emitters 与 `zamboni_explosion` 6 emitters 的 image key 全部在 images map；在 4:3/16:9 真窗都真实绘制（`DrawnItemCount=3` 是该帧存活粒子数）。

### 4.3 R7-01 / R7-D1 READY gate + Balloon>20 — 官方 fresh 复核 PASS

- `runs/r8vis_burn_43/run.log`、`…169`：`R164 BURN PASS R7-01 READY mower does not trigger on headless alive Z_01 overlap …`、`R7-D1 Balloon overlap=10 (<20) … does not trigger …`、`Balloon overlap=25 (>20) triggers READY mower …`，均 PASS。未发现这些新 gate 造成视觉/坐标回归。
- 注：对 `GetRectOverlap` 已核对源 `Board.cpp:9019-9023` 只返回水平 overlap，端口 `LevelRuntime.Mowers.cs:343-353` 的 `overlapX > minOverlap && overlapY>0` 中阈值只作用在 X，和源 Balloon `>20` 的语义一致；`overlapY` 是项目既有额外条件（非本轮新增）。

### 4.4 R129 边界（R7-P1 修复）— PASS，含本席新 seed

| seed / 配置 | 800×600 | 1280×720 -Wide visible1066×600 | 日志（`D:/all/项目/DSH工作区/runs/`） |
|---|---:|---:|---|
| 987654321 non-HD | **408 pass / 0 fail** | **408 / 0** | `r8vis_s129_seed987_43/run.log`、`…_169` |
| 20261213 default non-HD | **404 / 0** | **404 / 0** | `r8vis_s129_default_43`、`…_169` |
| 424243 HD（-Hd） | **412 / 0** | **412 / 0** | `r8vis_s129_hd424243_43`、`…_169` |
| **3141592653（本席新选，未在文档出现过）** | **410 / 0** | **410 / 0** | `r8vis_s129_new_43`、`…_169` |

- 每项 exit=0、`R129 SUMMARY tag=… pass=… fail=0 seed=… window=… visible=…`。无 boundary FAIL。
- 边界规则仍是探针源码按 slot 列推导（`col == gridColumns−1 && RightHits==BoundaryHits` 才放行右缘），本席只验证不同 seed 下其不会把非最右列/左缘/上缘掩盖；没有改规则。

### 4.5 R7-02 的 rip cue — PASS（保留项）

- 真窗探针：盾 150→0、`newspaper_rip` cue +1、`removed=True`（guard 56）。该音效是源 `Zombie.cpp:7588` 的调用，**不应**随 R8-V2 的修复一起删掉。

## 4A. R8-V3（新 FAIL / 待定位）— fresh `R131HitFxLayerProbe` 在 HEAD 双窗红（4:3 3 fail，16:9 7 fail）

这是 review7 矩阵没有包含的既有历史视觉探针；本席本轮把它加入 fresh 矩阵才看到。**当前 HEAD 的 fresh 实跑结果为红（exit 1），本席未能在此次收敛时间内完成根因归因（oracle 阈值/抗锯齿边界 vs 真实层级回退），不能记 PASS。**

- 800×600：`R131 SUMMARY tag=r8vis_131hitfx_43 pass=100 fail=3 seed=20261213 resolution=(800, 600)`，exit=1。失败 3 条都是 `… PEA hit particle stays BELOW the next-row … zombie` 的 `BelowNextRow` 像素 oracle：`row0_pea_manual`、`row3_pea_manual`、`row4_pea_manual`，每条 `nextOpaqueOverlap=31 nextOpaqueVisible=1 nextOpaqueHidden=30 nextPartialOverlap=62 nextPartialVisible=16 nextPartialHidden=46`（`MaxDiff(both,noParticle)>2` 的不该可见像素=1/31）。row1/2 的同类断言 PASS（opaque 29/0、30/0）。
- 1280×720 `-Wide`：`R131 SUMMARY tag=r8vis_131hitfx_169 pass=96 fail=7 seed=20261213 resolution=(1280, 720)`，exit=1。`row0..row4_pea_manual` **全部**是 `nextOpaqueOverlap=40 nextOpaqueVisible=1 nextOpaqueHidden=39`；另有 `row5_puff_manual` / `row5_scaredy_puff_manual` 失败：`targetExclusiveOverlap=67 targetExclusiveVisible=49 targetExclusiveHidden=18` = **73.1% < 探针要求的 80%**（4:3 同一检查 `36/39=92.3%` PASS）。
- 判定标准来自探针原码（未改）：`src/Dev/R131HitFxLayerProbe.cs:615-617 BelowNextRow` 要求 `NextOpaqueVisible==0`；`:609-612 AboveOwnZombie` 要求 `TargetExclusiveVisible*5 >= TargetExclusiveOverlap*4`（≥80%）；`Classify` `:574-597` 把 `nextOpaqueVisible` 定义为 `MaxDiff(both,noParticle)>2` 且 `noParticle==nextOnly` 的覆盖像素。无阈值被本席调整。
- [S] 源 [F04]：原版 `Zombie` 行 render order 与 hit 粒子层从 r131/r134 起是 `row*10+2`（源逐行顺序），本轮 HEAD 的 `ProjectileParticleLayerRules` 未变；`git log` 显示 `src/Actors/ProjectileParticles.cs` 在 32ac9ca 只新增 Star profile（未改 Pea/Puff 层）；`src/Level/*` hit 层代码自 ed18fd4 后未改。**因此本席没有证据说它是 f8f3ec5 新引入**；它可能早已存在（该探针 review7 矩阵没跑，本席找不到此前 run.log）。若 lead 要归因，请对比 cc0e84f/HEAD 或查 `nextOpaque` 像素（可能是 1.2x 缩放下 alpha≈254 的抗锯齿边被 `noParticle==nextOnly` 误判为完全不透明；4:3 也有 1 px 同级现象）。**即便如此，按本轮验证口径它是一条未解释的当前红探针**。
- 复现：`work/r142-chooser-rerun.ps1 -Tag <新> -Locale en -Resolution 800x600|1280x720 [-Wide] -Scene res://src/Dev/R131HitFxLayerProbe.tscn -TimeoutSec 300 -NoBuild`。日志：`runs/r8vis_131hitfx_43/run.log`（100/3）、`runs/r8vis_131hitfx_169/run.log`（96/7）。

## 5. 本轮 fresh 官方探针矩阵（800×600 与 1280×720 -Wide，各一次）

固定官方 runner（`D:/all/项目/DSH工作区/work/r142-chooser-rerun.ps1`，`-NoBuild`）对每个探针 800×600 与 1280×720 `-Wide` 各一次。**本席落盘前冻结（后台已 kill）于 55/64 runs：其中 53 个绿（EC=0、summary `fail=0/failures=0`、逐日志大小写敏感无 `FAIL` 行），2 个红 = `R131HitFxLayer` 43/169（EC=1，见 R8-V3/§4A）**。`work/r8vis-runs/SUMMARY-ALL-EVALUATED.txt` 已写 55 行（53 PASS / 2 BAD）；`SUMMARY-ALL.txt` 的 `fails=` 列是初稿大小写不敏感误计，不采信。

**未验（9 runs，不记 PASS）**：R139HealthOverlay 的 16:9 半；R137StoreWide ×2、R142ChooserStore ×2、R127ThreepeaterPreviewEdge ×2、R128DuckyLandDeath ×2。后台在落盘前已停，未回；前轮 review7 fresh 全绿不等于本轮。

| Probe（tag 前缀 `r8vis_`） | 800×600 | 1280×720 -Wide |
|---|---:|---:|
| R159 World4 4-10（F-08/N-02/雨雷） | 61/0 | 61/0 |
| R141 Fog | 67/0 | 67/0 |
| R151 SplitStar/Digger | 60/0 | 60/0 |
| R155 Pogo/Magnet | 29/0 | 29/0 |
| R153 Pumpkin | 51/0 | 51/0 |
| R147 Blover/Balloon | 87/0 | 87/0 |
| R144 Cactus | 41/0 | 41/0 |
| R156 BowlingLayer | 33 checks/0 | 33 checks/0 |
| R160 Yeti replay | 47/0 | 47/0 |
| R161 Rake | 33/0 | 33/0 |
| R162 OrdinaryRake | 14/0 | 14/0 |
| R163 RakeBobsled | 9/0 | 9/0 |
| R143 4-1 | 14/0 | 14/0 |
| R145 4-2 | 14/0 | 14/0 |
| R148 4-3 | 14/0 | 14/0 |
| R149 4-4 | 14/0 | 14/0 |
| R146 4-5 Vasebreaker | 54/0 | 54/0 |
| R152 4-6 | 14/0 | 14/0 |
| R154 4-7 | 14/0 | 14/0 |
| R157 4-8 | 14/0 | 14/0 |
| R158 4-9 | 13/0 | 13/0 |
| R113 Dave `-Mode dave` | 18 checks/0 | 18 checks/0 |
| R140 PoolConveyor | 12/0 | 12/0 |
| R132 LittleTrouble | 65/0 | 65/0 |
| R150 Taco E2E | 34/0 | 34/0 |
| R134 ProjectileRowLayer | 101/0 | 101/0 |
| R131 HitFxLayer | **100/3 FAIL（exit1）** | **96/7 FAIL（exit1）** |
| R139 HealthOverlay | 160/0 | **未验（未回）** |
| R137 StoreWide / R142 ChooserStore / R127 PreviewEdge / R128 DuckyLandDeath | **未验（未回）** | **未验（未回）** |

除 R131 2 条红（R8-V3）外，已完成项均 `EC=0`；日志 `D:/all/项目/DSH工作区/runs/r8vis_<probe>_{43,169}/run.log`；矩阵驱动 `work/r8vis-run-all.ps1`。


## 6. 未验 / 限制

- 未跑原版 exe / 原版实机录像；`[S]` 是本地 PvZ-Portable 源码，未做新的 1.0.0.1051 反编译。16:9 无原版逐像素对照。
- 只 en、HD off（除显式 R129 HD424243 两次）、非全屏、800×600 / 1280×720；未 CN、1920×1080、全屏、未整关 20/30 波自然通关、未跑奖励/存档 E2E 与长期高倍速。
- 本席只作视觉/坐标/宽屏结论；机制/数据/音频席的独立结论以他们报告为准。`AudioRngR45Probe`、`FoleyLiveProgressR50Probe` 与 Core 全量不在本席本轮实跑范围（除上面的 R164 回归）；Round16 音频 `Cues` 表修改未由我重新判定。
- 以下前轮既有残项未重新升为 PASS、也非本轮新增：Digger `aRenderOffset=7` 行内压缩、normal-death 停 Digger/Jack 音时序、DIGGER_TUNNEL 逐像素 mask。`Zombie_surprise` follow-attach 语义在本轮 MowDown 路径已无关（见 R8-V2：源同 tick 死）。
- R8-V3（R131HitFxLayer）未完成根因归因（未证实是缩放/AA 的 oracle 边界还是真实 1px 回退）；矩阵余下 9 runs（R139HealthOverlay 169 / R137StoreWide ×2 / R142ChooserStore ×2 / R127PreviewEdge ×2 / R128DuckyLandDeath ×2）在冻结时未回 → 均不记 PASS。
- R164 的 48 条已覆盖 READY head/Bungee gate、Balloon 20、DropArm/DropHelm/DropShield、mower_cloud 等；本席未重写这些探针，只 fresh 复跑官方。
- `work/r8vis-runs/SUMMARY-ALL.txt` 的 `fails=` 列是初稿脚本文本匹配，PowerShell 默认大小写不敏感把 `fail=0` 也计进去（所以多处显示 1）；**不以此列为准**。准确结果（冻结时 55 行）：53 行 EC=0、summary `fail=0/failures=0`；2 行 R131 为 EC=1、fail=3/7 的 BAD；见 §4A/§5 及 `SUMMARY-ALL-EVALUATED.txt`。

## 7. 证据索引（均可复现）

- 主仓 HEAD：`f8f3ec5756d2ca817ecfce91cbcac03b9d91c8cc`；`git status` 收尾：peer `?? docs/INDEPENDENT_REVIEW8_DATA_R141.md`（后又出现 peer `?? docs/INDEPENDENT_REVIEW8_MECHANISM_R141.md`）与本席唯一 `?? docs/INDEPENDENT_REVIEW8_VISUAL_R141.md`；无 tracked 修改。
- 独立 work-only 探针源码/场景：`D:/all/项目/DSH工作区/work/r8vis/repo/src/Dev/R8VisualAuditProbe.cs` + `.tscn`（**仅 work 副本**）；runner `work/r8vis/r8vis-runner.ps1`；构建日志 `work/r8vis/build.log`；HEAD zip `work/r8vis/head.zip`。
- 独立探针结果：`runs/r8v_probe_43/run.log`、`runs/r8v_probe_169/run.log`（各 23 pass/1 fail；B1=R8-V1；B0b 等证据行）；截图 `runs/r8v_probe_43/*.png`、`runs/r8v_probe_169/*.png`；标注 `work/r8vis/B_surprise_annotated_43.png`、`work/r8vis/annotate.py`。
- 官方 fresh R164：`runs/r8vis_burn_43/run.log`、`runs/r8vis_burn_169/run.log`（48/0，exit0）。
- R129：`runs/r8vis_s129_{seed987,default,hd424243,new}_{43,169}/run.log`（408/0、404/0、412/0、410/0）。
- 官方 fresh 矩阵：冻结时已回 55 runs（`runs/r8vis_<probe>_{43,169}/run.log`）；汇总 `work/r8vis-runs/SUMMARY-ALL.txt` / `SUMMARY-ALL-EVALUATED.txt`（55 行：53 PASS / 2 BAD）；脚本 `work/r8vis-run-all.ps1`（后台已停；剩余 9 runs 未在落盘前回来，不判 PASS）。
- R139HealthOverlay 4:3：`runs/r8vis_139health_43/run.log` → `R139 SUMMARY … pass=160 fail=0`（16:9 未回）。
- **R8-V3 红探针**：`runs/r8vis_131hitfx_43/run.log`（pass=100 fail=3，exit1）、`runs/r8vis_131hitfx_169/run.log`（pass=96 fail=7，exit1）；检查码 `src/Dev/R131HitFxLayerProbe.cs:574-617,754-757`。
- 源：`[S]` `work/pvz_research/_src/PvZ-Portable/src/Lawn/Zombie.cpp:7586-7590,8366-8378,4396-4399,8607-8616,7327-7331,7426-7429`；`PvzpLib/Attachment.cpp:182-220,592-670`；`PvzpLib/Reanimator.cpp:931-934,1102-1114`；`Lawn/Board.cpp:9019-9023`；`Lawn/LawnMower.cpp:204-235`。
- 端口：`src/Actors/ActorSimulation.cs:1112-1127`、`src/Presentation/Reanim/OneShotReanimEffect.cs:22-79`、`src/Actors/OneShotReanimRules.cs`、`src/Level/LevelRuntime.Mowers.cs:324-354,370-447`、`src/Dev/R164BurnReview5Probe.cs:608-631`、`src/Data/GameData/actors.json:7204-7210`。

---

## Round18 跟进（修复代理，非原审查结论）

- R8-V3（R131HitFxLayerProbe 双窗红）经修复代理逐像素定位为**探针 oracle 的两处错误假设**（AA 半透明边被 `noParticle==nextOnly` 误判 full-cover；AboveOwnZombie 80% 分母含 1–2 级微弱 footprint），**非产品 hitfx 层 1px 问题**。只改 `src/Dev/R131HitFxLayerProbe.cs`，修复后 R131 双窗 **103 pass / 0 fail**（修前 43 100/3、169 96/7），检查总数/阈值未减。详见 `docs/ROUND18_R131_HITFX_ORACLE_R141.md`。