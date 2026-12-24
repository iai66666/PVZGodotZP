# W4 独立验证 #18 — 原版等价 / 机制 / 音频派（R141）

> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`（fresh 第十八轮，成员 `w4-review18-mechanism`）。
> 项目：`D:/all/项目/PVZGodotZP`。受审快照：`HEAD=50b68b57d6c820e2608c3086d1505d9b1bea7a54`（Round40：R17-M01/M02 修复，Round40 报 590<591/591<593<594<595）。
> 开工 `git status --porcelain` 为空；未改 production/test、未 commit。只读边界：本席在主仓唯一新增为本文件（同期其他席位各写自己的 docs，不属于本席）；独立副本/新增探针/日志只在本工作区 `D:/all/项目/DSH工作区/work/r18mech/` 与 `runs/r18mech_*`，不在产品树。
> 记号：`[S]`=`D:/all/项目/DSH工作区/work/pvz_research/_src/PvZ-Portable/src`；`[P]`=本席 fresh 隔离 profile 真窗实跑；`[D]`=读本仓源码/数据。未运行原版 exe、未人耳/波形；音频结论只到 CueLog/源码层。

## 0. 结论（先给 lead）

**R17-M01、R17-M02 的修复成立（独立探针双窗 11/0 ×2，新种子）；R134 双窗 101/0 ×2；但 R139HealthOverlayProbe 1280×720 本席两次 fresh 真窗都红（158/2、157/3），不是稳定绿——按旧“像素采集 flake”定性（非新 z 回归），但不能写“R139 双窗已绿”。本轮未发现新的产品 FAIL；旧 FAIL/可靠性问题 1 条：R139 wide 像素 oracle 不确定。**

1. **R17-M01 [PASS，已修] Real 4-1 Plantern 的 `lantern_shine` 回到 Fog 之上、HUD 之下。**
   - `[S]` `Lawn/Plant.cpp:413-426`（:419）确实用 `RENDER_LAYER_FOG + 1 = 500001` 调 `AddAttachedParticle(mX+40,mY+40, … PARTICLE_LANTERN_SHINE)`；`ConstEnums.h:989-990` FOG=500000 / TOP=400000。
   - `[D]` `src/Level/LevelLayerZ.cs:52-63`：TopParticle=591、CursorPreview=TopParticle=591、Fog=TopParticle+2=593、AboveFog=Fog+1=594、TopUi=AboveFog+1=595（+1 派生 UI 全部随 TopUi）；`src/Presentation/Actors/Actor.cs:825-831`：`>=ZOrder.Fog` 走 AboveFog594，TOP400000/旧 44/45 仍 TopParticle591，`ZAsRelative=!IsTopCanvasParticleZ(z)` 使 500001 仍为 root-absolute。
   - `[P]` **R18MechanismAuditProbe 新种子 20261224，800×600 与 1280×720 -Wide 同值**：真实 4-1 `StageHasFog=true`、FogLayer `z=593 eff=593 rel=True parent=LevelScene idx=5`；HudLayer `z=595 eff=595`；真实 `P_26`（bridge.Spawn，row4/x420，ai）存活，真实 `ParticleEffect_lantern_shine_0` **z=594 / ZAsRelative=false / eff=594 / parent=Actor_P_26_11 / State.LiveParticleCount=20**；`594>593` 且 `594<595` 且 `594>591`。`[D]` `Actor.ParticleCanvasZ(500001)=594`、`(400000)=591`、`(45)=591`。
   - 再跑 30 个真实 runtime tick 后复测：节点仍 z=594、rel=false、eff=594，plantern 存活、StateTimer=17，未被 sync/reparent 重置。
   - 证据：`runs/r18mech_ind43b/run.log`、`runs/r18mech_ind169/run.log` 的 `R18MECH PASS C1/C3/C6`。

2. **R17-M02 [PASS，已修] CursorPreview 恢复与 TOP 同槽 591，且先于 EntityRoot 的树序。**
   - `[S]` `Lawn/GameObject.cpp:26-37`（:36 `mRenderOrder=RENDER_LAYER_TOP`）；`Lawn/CursorObject.cpp:228-237` 不覆写；`Lawn/Board.cpp:6043-6057` preview render item 取 `theGameObject->mRenderOrder`；同 z 的源 tie 是 `mGameObject` 指针（Board.cpp:5954-5962），端口用“preview 层先于 EntityRoot”的确定性树序复刻（上轮已接受的近似，仍未宣称地址级 tie）。
   - `[P]` 真实 4-1：`PlantPreviewLayer z=591 eff=591 rel=True parent=LevelScene idx=4`；`EntityRoot z=5 eff=5 idx=8`；`PlantingParticles z=586 eff=591 rel=True parent=EntityRoot idx=5`；`FogLayer z=593 eff=593 idx=5`。idx 4<8 ⇒ EntityRoot 内所有 eff591 的 TOP 粒子画在 preview 之上；Fog593 画在二者之上。
   - **R16-V02 保留**：真实 4-1 fog 可见、`FogOpacityAt(6,0)=200`；真实 `TryPlant(SUNFLOWER,2,land row)` 生成 `PlantingParticles.ActiveParticles=8` 的 dirt，其图层 eff=591 严格 < Fog593 < Hud595，HighestBoard590 < TOP591。首跑把 SUNFLOWER 误种到水格导致 planted=False，本席已改种陆地 row0 重跑 11/0；这是探针 fixture 修正，不是产品 FAIL。
   - 证据：同上 `C1/C2/C5`。

3. **R134/R139 双窗复核（官方探针，fresh，隔离 profile，seed 20261213，en，-NoBuild）**
   - `R134ProjectileRowLayerProbe`：**800×600 = 101/0 exit0；1280×720 -Wide = 101/0 exit0**（`r18mech_r134_43/169`，24962/40370ms）。
   - `R139HealthOverlayProbe`：**800×600 = 160/0 exit0**（`r18mech_r139_43`）；**1280×720 首跑 = 158/2 exit1**（`r18mech_r139_169`；row3→4 strengthRatio=0.511、row4→5=0.563，`CheckBelow` 门槛 <=0.42）；**隔离重跑 = 157/3 exit1**（`r18mech_r139_169b`；plantHP>own PEASHOOTER 0.349、row0→1 0.646、row4→5 0.563，`CheckAbove` 门槛 >=0.48）。两次失败行不同，结构/Seam 断言全 PASS，只有 `C PIXELS` 半透明覆盖阈值翻红。
   - 对照：lead 当轮 `lead_r40_r139healthoverlayprobe_169` =160/0，但 row4→5 ratio 0.291、overlap 736、footprint 1610；本席同名读数 0.563/974/1788，同一 HEAD/seed 图像足迹本身在漂移。R17 visual 已记录同型（`r17vis_r139_169` 157/3 → `r17vis_r139_169b` 160/0，`docs/INDEPENDENT_REVIEW17_VISUAL_R141.md:107-115`）。
   - **定性：旧验证侧像素 oracle 的 flaky（历史已有，非 Round40 新 z 回归）**；但“R139 双窗已绿”本轮在本席不可复现（2/2 wide fresh 红），应如实降级为“4:3 绿 + 16:9 像素 oracle 不稳定，结构性 z 检查绿”。

4. **R164BurnReview5Probe [PASS，fresh]：800×600 = 89/0 exit0；1280×720 -Wide = 89/0 exit0**（`r18mech_r164_43/169`，17337/17750ms）。覆盖 R17 seam/PCZ、preview tie、真实 4-1 P_26 lantern、Powie TOP、Puff/cloud 等既有断言（随后 R141Fog、R141Audio 批量也在本席跑完：各 67/0 ×2，见 §2）。
5. **音频面**：Round40 production diff 仅 `LevelLayerZ.cs`/`Actor.cs`（及 Dev 探针/docs），无 Audio/Cue/RNG 变更。独立 probe C4：真实 4-1 `P_26` spawn 使 `rt.Audio.CueLog` 的 `plantern` 计数 before=0 → after=1（另有 `sfx:readysetplant.ogg`）；说明 R17-M01 的层位修复没有碰掉 `Plant.cpp:421-424 PlaySample(SOUND_PLANTERN)`。本席 fresh 重跑 R141AudioProbe 双窗均 **67 checks/0 fails、exit0**（见 §2）；但该探针是既有 CueLog/播放状态回归面，不等于人耳/全行为音频重新认证。

### 尚未关闭/需知的风险（非本轮可达 FAIL，留档）

- **AboveFog 映射把 `z >= 500000` 全塞进 594**，而源层序在 FOG 之后还有：FOG+1=500001（Plantern shine）< **FOG+2=500002（`Lawn/Coin.cpp:199` COIN_USABLE_SEED_PACKET）** < **FOG+3=500003（`Board.cpp:6359-6361` STORM）** < COIN_BANK 600000 < UI_TOP 700000 < ABOVE_UI 800000 < SCREEN_FADE 900000。若未来有“Storm 与 Plantern shine 共存”或 FOG+1/+2/+3 同场，594 会让他们同槽（且 Storm 与 Fog 目前本来也只在 593 同槽，Storm 后挂树压过 Fog）。
- **当前不可达（已核）**：4-10 `src/Data/Levels/4-10.json` `fog.enabled=false` 且 conveyor pool 无 PLANTERN（仅 LILY_PAD/SEA_SHROOM/MAGNET_SHROOM/BLOVER/CACTUS/STARFRUIT/SPLIT_PEA/PUMPKIN）；4-5 的 usable-seed 包在独立 `UsableSeedPacketLayer`（`LevelScene.ScaryPotter.cs:131-140`，Fog593，旧设计）。数据扫描（actors.json 所有 `*ZIndex` 字段）：绝对值 >=100000 的只有 `particleZIndex 500001 ×1`（P_26）与 `400000 ×7`（detonation/fire/blast）；另有 `305000 ×2 / 307000 ×1` 属 chewFeedback / cloud 字段，不经 `ParticleCanvasZ`（cloud 运行时走 `RowBandZ.Particle(row)`）。故本轮不立 FAIL，仅作为未来扩关/清映射的提醒：若用 `>=Fog` 单槽，无法表达 500001<500002<500003。

## 1. Round40 变更核对（机制/音频视角）

- `git show --stat HEAD`：10 files，+135/−47；production 仅 `src/Level/LevelLayerZ.cs`、`src/Presentation/Actors/Actor.cs`，其余为 `src/Dev/*` 探针与 docs。
- `[D]` `LevelScene.cs:656-675` 顺序：`PlantPreviewLayer(591)` → `EnsureFogLayer()(593)` → `EnsureStormyLayer()(593)` → `DecorLayer(4)` → `EntityRoot(5)`（之后才 MowerLayer 等）；`LevelScene.cs:797-823` 的 Planting/PoolPlanting/ProjectileTrail 层在 EntityRoot 内 local `TopParticleLocal=586`（eff591）；`LevelScene.cs:858-869` SodRoll/SodParticles 是 root-level 591（preview 之前树序，源 TOP/TOP+1 同层的已接受压缩）。
- `[D]` 生产代码扫描（排除 Dev）：除 `LevelLayerZ.cs` 定义/注释外没有硬编码 59x 的 z；所有 HUD/Tooltip/Dave/Overlay/Award/Pause 均经 `TopUi + (旧50..72差)` 派生（`LevelLayerZ.cs:65-95`，如 Tooltip=603、Pause=615，均>AboveFog594）；`LevelScene.SelfTests.cs:317,1965,2192` 等走常量而非旧绝对值。Core 测试里出现的 591 是 `HighestBoardZ+1` 的 `cursorPreview` 局部常量（`ProjectileHitFxLayerR131Tests.cs:82-85`、`ProjectileRowLayerR134Tests.cs:80-83`），不是因为未跟 R40 改的 594/595 硬编码。
- `[D]` `Actor.cs:772,801` 与 `PlantZombieActors.cs:1013`、`ExplosionFx.cs:38-39` 的 `ZAsRelative = !IsTopCanvasParticleZ(zIndex)` 对 500001 为 false（root absolute），未因新增 AboveFog 家族把普通 TOP 也抬上去：`ParticleCanvasZ(400000)=591` 仍 < Fog593。

## 2. 本轮 fresh 实跑（全部本席启动；隔离 APPDATA/profile/TEMP）

| 检查 | 实测 | 证据（相对 `D:/all/项目/DSH工作区`） |
| --- | --- | --- |
| 主仓 HEAD / 开工状态 | `50b68b57d6c820e2608c3086d1505d9b1bea7a54`，`git status --porcelain` 空 | 本会话 |
| 独立副本 | `git archive HEAD` → `work/r18mech/repo` + 主仓 `.godot`/`assets_local` 复制；探针新增 `src/Dev/R18MechanismAuditProbe.cs/.tscn`（只在副本） | `work/r18mech/head.zip` |
| 副本 probe build（`dotnet build PVZGodotZP.csproj -c Debug`） | **exit0，0 errors / 109 warnings** | `work/r18mech/probe-build.log` |
| 独立 `R18MechanismAuditProbe` 800×600（seed 20261224） | **11 PASS / 0 FAIL，exit0** | `runs/r18mech_ind43b/run.log` |
| 独立 `R18MechanismAuditProbe` 1280×720 -Wide（同 seed） | **11 PASS / 0 FAIL，exit0**（逐值同 4:3） | `runs/r18mech_ind169/run.log` |
| 官方 R134 800×600 / 1280×720 -Wide | **101/0；101/0**，exit0 | `runs/r18mech_r134_43/run.log`、`runs/r18mech_r134_169/run.log` |
| 官方 R139 800×600 | **160/0**，exit0 | `runs/r18mech_r139_43/run.log` |
| 官方 R139 1280×720 -Wide 首跑 | **158/2，exit1**（row3→4 0.511、row4→5 0.563） | `runs/r18mech_r139_169/run.log` |
| 官方 R139 1280×720 -Wide 隔离重跑 | **157/3，exit1**（own PEASHOOTER 0.349、row0→1 0.646、row4→5 0.563） | `runs/r18mech_r139_169b/run.log` |
| 官方 R164 800×600 / 1280×720 -Wide | **89/0；89/0**，exit0 | `runs/r18mech_r164_43/run.log`、`runs/r18mech_r164_169/run.log` |
| 官方 R141Fog 800×600 / 1280×720 -Wide | **67/0；67/0**，exit0 | `runs/r18mech_fog141_43/run.log`、`runs/r18mech_fog141_169/run.log` |
| 官方 R141Audio 800×600 / 1280×720 -Wide | **67 checks/0 fails；67 checks/0 fails**，exit0 | `runs/r18mech_audio141_43/run.log`、`runs/r18mech_audio141_169/run.log` |

**新方法**（相对前 17 轮）：新 work-only `R18MechanismAuditProbe` 用**新 seed 20261224**（非官方 20261213）；除重测 seam/PCZ 外，①真 4-1 `TryPlant(SUNFLOWER, 2, land row)` 产出真实 8 粒 PARTICLE_PLANTING 的层位与 Fog 比较；②真实 `P_26` spawn 后不只是找节点还测 `State.LiveParticleCount=20`、再过 30 次 `rt.Step()` 复测 z 仍 594；③同 spawn 的 `CueLog` 计数验证 `plantern` 音效恰一次（层位修复未碰音频通路）；④显式断言 preview 根 sibling index 4 < EntityRoot index 8 而 TOP dirt 仍是 EntityRoot 的 local 586 子层。

## 3. 最小复现（只读）

1. 独立副本：`work/r18mech/repo` = `git archive HEAD` + 主仓 `.godot`/`assets_local` 拷贝；新增 `src/Dev/R18MechanismAuditProbe.cs/.tscn`；`dotnet build PVZGodotZP.csproj -c Debug` 在副本内 build（exit0）。
2. 运行（cwd=`D:/all/项目/DSH工作区`）：
   `pwsh -File work/r17mech/r17-runner.ps1 -Tag r18mech_ind43b -Locale en -Resolution 800x600 -Scene res://src/Dev/R18MechanismAuditProbe.tscn -TimeoutSec 300 -NoBuild -Project D:\all\项目\DSH工作区\work\r18mech\repo`
   wide：`-Tag r18mech_ind169 -Resolution 1280x720 -Wide`（同 Scene/Project）。
3. 关键日志原文（两窗都出现）：`R18MECH PASS C3 … lantern=z=594 eff=594 rel=False parent=Actor_P_26_11 … live=20 fogEff=593 hud=595 PCZ500001=594`；`R18MECH PASS C2 … preview … idx=4 … entityRoot … idx=8 … planting z=586 eff=591 … fog=z=593`；`R18MECH SUMMARY tag=r18mech_ind43b wide=False pass=11 fail=0 seed=20261224` / `…ind169 … pass=11 fail=0`。
4. 官方复核：`pwsh -File work/r142-chooser-rerun.ps1 -Tag r18mech_r139_169b -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R139HealthOverlayProbe.tscn -TimeoutSec 300 -NoBuild`（本席 exit1，157/3；`R139 FAIL C PIXELS ... strengthRatio=0.563 …`）；R134/R164 以同 runner 对 `R134ProjectileRowLayerProbe.tscn`/`R164BurnReview5Probe.tscn` 分别 800×600 与 1280×720 -Wide。
5. 对照日志：`runs/lead_r40_r139healthoverlayprobe_169/run.log`（160/0；row4→5 0.291 / overlap 736 / footprint 1610）vs 本席 `r18mech_r139_169/run.log`（0.563 / 974 / 1788）——同一 HEAD/seed，截图足迹+ratio 随运行变化 → 像素 oracle 非确定性；`runs/r17vis_r139_169/run.log` 157/3 与 `r17vis_r139_169b` 160/0 同型。

## 4. 证据边界 / 未宣称

- 未运行原版 EN exe、未新反编译；`[S]` 为本地 PvZ-Portable 源码（GOTY 口径）与已解码 EN 资产数据；tie 仍按上轮已接受的“preview 早兄弟”确定性树序，不宣称对象地址级 tie 完全等价。
- 只做了 Round40 指定点的机制/音频复核 + 旧探针 R134/R139/R164/R141Fog/R141Audio 双窗；**未重跑** R131/R120/AudioRngR45，未审计全 50 关/全角色矩阵；未跑 zh/HD/全屏/高倍速长跑；未人耳/波形。R141Audio 本轮双窗 67/0 是既有 CueLog/播放状态回归 + 源码 diff + CueLog 的 plantern 单点，不是全行为/人耳音频重新认证。
- R139 16:9 像素 oracle 首红已在 R17 visual 定性为采集 flaky，本轮同一现象再次出现且本席隔离重跑未绿；这不是产品 z 层 FAIL（结构断言与 R134/R164 中相关层断言均绿），但“R139 双窗已绿”的结论在本轮证据下应改为“4:3 绿；16:9 像素 oracle 不稳定（2/2 红），结构性 z 绿”。建议后续把该探针的覆盖阈值改成对帧/缩放不敏感（或固定投影帧）后再声称双窗稳定绿。
- 未把作者新加的 R164/R131 probe 断言当独立结论；R17-M01/M02 主结论来自本席 work-only probe 真窗的值与源常量对照。
