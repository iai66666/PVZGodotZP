# W5 M1 第三轮独立验证 — 机制 / 音频（R141）

> 独立只读验证代理：fresh `w5-review3-mech`；tree=`tree-e9fc03cd373e4dd5`；task=`w5-review3`。
> 项目：`D:\all\项目\PVZGodotZP`，HEAD=`29fd5e7239e951810593c5fb48b393be43262968`（29fd5e7，R54 第二轮 4 项修复后）；开工及收尾 `git status` 仅本报告。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。
> 权限：未改 production/test、未 commit；仓库唯一新增为本报告。附加日志、复制工程和探针全部在仓库外 `D:\all\项目\DSH工作区\work\w5-review3-mech-r141`、`runs\mech3-*`。

## 0. 结论（先给 lead）

**FAIL / 第三轮仍须打回。** R54 对二轮四项的主路径修复在 5-1 上均能复现：row4 只 X 抖动、Bungee 预览两次丢弃抖动 RNG、Bungee 相对层号/纸靶层和影子 X=−7 都有直接证据。作者探针双窗均 61/0，Core 1926/0。但 R54 的“Bungee 绝对层”修复新引入 **2 个可定位的 FAIL**：

| 编号 | 严重度 | 结果 | 摘要 |
| --- | --- | --- | --- |
| **REVIEW3-MECH-01** | 高（G6 可见层序） | 新 FAIL | Bungee 初始根层被压到 `RowBandZ.Grave(row)`，而本项目按用户要求把地面影子行层放在 `RowBandZ.Plant(row)`；于是 **Bungee 自己的影子现在画在 Bungee 身体、货物、ARMS 之上**（row4：body397<cargo398<arms399<shadow400）。原版影子渲染项在 Bungee 体前；本项目自己的层契约也明确“影子在墓碑上、actor/植物下”。 |
| **REVIEW3-MECH-02** | 中高（层/RNG 条件） | 新 FAIL | `BungeeStealTarget` 在查找/验证植物**之前**就把 `BungeeProjectileLayer=true`。原版只有确实选中可抓植物且非 COBCANNON/GRAVEBUSTER 才改 `mRenderOrder=PROJECTILE`；空目标格、`NotOnGround` 或排除植物必须保持 `GRAVE_STONE+7`。实测空目标格时项目根层 `-3→50`，原版仍 301007。 |

**判定范围**：本席负责 W5-M1 第三轮机制/音频；已对照本轮 R54 diff、原版函数/常量、双窗 fresh 跑，并在仓库外副本添加只读观测。上述 FAIL 不是 R49/R54 探针已自述的旧视觉债：正是 R54 对 `ActorRenderOrderRules.BattleZIndex` 和 `BungeeComponent.StealTarget` 的新改动产生，且作者新增断言没有检查影子行层相对 Bungee 的 z 或空目标格切层。

## 1. 本席独立实跑基线

1. `git rev-parse HEAD` = `29fd5e7239e951810593c5fb48b393be43262968`；`git diff --check` clean。
2. `dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly` → exit 0，**0 warning / 0 error**。
3. 全量 Core `dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --no-build --nologo` → **1926 passed / 0 failed**（13 s）。
4. `pwsh tools\fidelity\CoordinateGate.ps1` → **PASS 202 files**；`LevelIdGate.ps1` → **PASS 183 files**。
5. 用 lead 的 runner（含隔离 APPDATA/profile、`--mute`）fresh 跑作者 `R49W5M1Probe.tscn`：
   - `mech3-r141-800`：exit0，**61 pass / 0 fail**，`R49 VALUES ... pass=56 fail=0`，digest `9C054AD5209480E2 len=1068`；日志 `D:\all\项目\DSH工作区\runs\mech3-r141-800\run.log`，真实 window `800x600`。
   - `mech3-r141-1280 -Wide`：exit0，**61 pass / 0 fail**，同 digest；日志 `...\runs\mech3-r141-1280\run.log`，可见区 `1066x600` @ window `(1280,720)`。
6. **本轮新方法 / 反例探针**：把 HEAD 工程复制到仓库外 `work\w5-review3-mech-r141\scratchproj`，只在该副本的 `R49W5M1Probe.cs` 增加不改变原断言的 `REVIEW3` 观测行，再用独立 runner `work\r142-review3-scratch.ps1` 在真实 800×600 与 1280×720 窗口各跑一次。两次均 exit0、仍 **61/0**，并双窗逐字打印下列反例：
   ```text
   REVIEW3 BUNGEE_Z row=4 carrier=397 cargo=398 armsAbs=399 shadowLayer=400 targetAbs=453 shadowAboveComposite=True
   REVIEW3 BUNGEE_Z row=2 carrier=197 cargo=198 armsAbs=199 shadowLayer=200 targetAbs=253 shadowAboveComposite=True
   REVIEW3 NO_PLANT row=0 col=8 plants=0 phase=7 handle=0 flag=True initialZ=-3 afterZ=50 sourceExpectedZ=RowBandZ.Grave(0) src301007
   ```
   原始行在 `runs\mech3-review3-800\run.log:348-349,362`，`runs\mech3-review3-1280\run.log:348-349,362`。这证明 61/0 绿只因未断言两处反例，不是产品无问题。

## 2. 新 FAIL / 原版证据 → 项目证据 → 复现

### REVIEW3-MECH-01（高，G6）Bungee 初始层低于本项目影子行层，影子覆盖 Bungee 合成体

**原版顺序**：
- `Zombie.cpp:304-340` 的 Bungee 初始化把 `aRenderLayer=RENDER_LAYER_GRAVE_STONE(301000)`、`aRenderOffset=7`；`Zombie.cpp:898` 写 `mRenderOrder=MakeRenderOrder(aRenderLayer,mRow,aRenderOffset)`，所以初始是 `row*10000+301007`，确实低于植物302000。
- `Board.cpp:6200-6205` 给 Bungee 另建 `RENDER_ITEM_ZOMBIE_SHADOW`，层为 `RENDER_LAYER_GROUND(200000)+row*10000+3`，**比初始 Bungee 体低**；绘制 switch `Board.cpp:6423-6431` 调 `DrawShadow`，Bungee 体另外在 `6412-6419` 画，因此影子先、身体后（`DrawBungeeReanim` 内再 body→cargo/plant→ARMS，`Zombie.cpp:5543-5585`）。R54 同时把 `cargo/ARMS` 放入这个复合体，仍应全部晚于影子。
- 本项目有一个明确的用户要求偏离：`src/Presentation/Combat/GroundShadowLayer.cs:71-85` 文档写“用户明确要 zombie shadow above gravestone, below actors/plants”，所以行影子代理与植物同槽 `ZIndex=RowBandZ.Plant(row)`（同文件 `115-121`；`src/Level/ActorSceneBridge.cs:216-224` 同样约定）。这是当前项目必须遵守的可见层契约。

**项目缺口**：
- `src/Actors/ActorRenderOrderRules.cs:69-83` 把非 projectile 的 Bungee 根层由普通僵尸槽改为 `RowBandZ.Grave(row)=row*100-3`。这低于影子行层的 `row*100`，不是“低于植物、高于影子”。
- 货物/被举植物/ARMS 分别建立在根层 `+1/+2`（`PlantZombieActors.cs:1914-1927,562-594,2691-2712`），最多是 `row*100-1`，仍比影子层小 1。R54 的检查 `carrierZ < RowBandZ.Plant(carrierRow)`（作者探针 `R49W5M1Probe.cs:637-643`）只比了植物，没有比影子；影子测试只比坐标 X/Y/scale，也没有比 z。
- `GroundShadowRowLayer` 的 z 在真实工程实读为400/200；双窗观测见上表。它不是理论推演，而是实际 Godot CanvasItem `ZIndex`。

**影响 / 触发**：
- 5-1 每个无 cargo 的普通 Bungee 从生成、俯冲、Screaming、AtBottom 到 `StealTarget` 前，根层一直 Grave；落地 `alt=0` 时影子 scale=1.5，正好覆盖脚/腿区域，现在暗椭圆会画在身体之上并压暗四肢。
- 5-1 最终波 +200t 的 sky-drop cargo carrier 在 `BungeeDropZombie` 后从不调用 `StealTarget`，所以 `BungeeProjectileLayer` 始终 false；整个下落（含近地 alt<150）和释放后的 Rising 都处于 `body397<cargo398<arms399<shadow400`（或 row2 的等价199<200）。这是 5-1 必现的空中 Bungee 货物层，不是仅旧关卡风险。
- 结果违背 G6 的阴影/层序硬门槛，也违背本席用户要求的“影子在 actor 下”。R54 把 Bungee 从普通僵尸槽压到 grave 槽，修过了头。可参考实窗 `runs\mech3-r141-1280\mech3-r141-1280_04b_bungee_descending.png`；决定性证据是实际 z 序列而非单张图的透明程度。

**修复建议**：初始 Bungee body/cargo/ARMS 必须同时满足 `shadow row layer <= body < cargo/held < arms < plant`（或把 Bungee 自身的影子作为合成体内部先绘），不能简单落在 Grave(row)。若保留 `Grave(row)`，须给 Bungee 影子和其它地面影子的行层一个严格更低的槽；同时作者探针应断言真实 CanvasItem `shadowLayerZ < carrierZ`，并覆盖 cargo 仍处于 initial layer 的 sky-drop 阶段。

### REVIEW3-MECH-02（中高，层条件）无有效植物时也错误切到 PROJECTILE 层

**原版**：`Zombie.cpp:1234-1248` 的 `BungeeStealTarget()` 里，`mRenderOrder=MakeRenderOrder(RENDER_LAYER_PROJECTILE,mRow,0)` 位于两层有效条件之内：`if (aPlant && !aPlant->NotOnGround())` 且 `if (mSeedType != COBCANNON && mSeedType != GRAVEBUSTER)`。若目标格为空、顶部植物已 `NotOnGround`、或属于被排除类型，函数不会修改 `mRenderOrder`，保持 `301007`。

**项目**：`src/Actors/BungeeComponent.cs:291-304` 的 `StealTarget` 在第296行先无条件 `actor.BungeeProjectileLayer=true`，第298-301行才查找 `top`、检查 `IsNotOnGround`/`BungeeTargetExcluded`。注释294-295“即使没找到 plant 也切”与源不符。`ActorRenderOrderRules.cs:79-83` 随后把根层从 `Grave(row)` 切到 `Projectile(row)`。

**触发范围 / 复现**：
- 5-1 屋顶预置盆只在 col0..4；Bungee `PickBungeeZombieTarget` 遍历全 0..8 列×0..4 行，空目标格权重为1（`BungeeComponent.cs:130-148`），可在自然选格命中 col5..8；若落点植物在300 tick等待/下落期间移除，也进入空目标路径。
- 本席在真实 5-1 Battle 中用真实 Bridge 生成 Z_21，置于 row0 col8 的无植物格，`BungeePhase=AtBottom, StateTimer=0, BungeeTargetPlantHandle=0, BungeeProjectileLayer=false`，调用真实 `rt.Step()` 一次。两条窗口均输出：`plants=0, phase=7(Grabbing), handle=0, flag=True, initialZ=-3, afterZ=50`（日志362）。源在同一情形仍是初始 `301007`（压缩行带应在植物/影子下的 Grave 槽，不带 projectile）。
- 此时 Bungee 并没有抓任何植物，却被项目抬到同行抛射物槽，压过同行植物、其它普通僵尸、影子和所有低槽 actor；后续63 tick Grabbing 及 Rising 都保持错误层。原版绝不改层。

**修复建议**：把 `actor.BungeeProjectileLayer=true` 移到有效 `top` 通过 `NotOnGround/Excluded` 检查之后（仅在确实 `mTargetPlantID` 写入时设）；空目标、NotOnGround、排除类型保持 false。新增至少空目标格实窗/核心反例；有效植物 Grabbing 的50/250层继续保留。

## 3. 二轮 4 项复验（不因新 FAIL 而跳过）

| 二轮项 | 本轮判定 | 独立证据 |
| --- | --- | --- |
| **W5-DATA2-F1 Bungee preview 补回两次丢弃抖动 RNG** | **PASS（5-1 当前数据）** | 源 `CutScene.cpp:139-180`：AddZombieInRow/Initialize 与 roof 修正后不 return，gridY=0 落 else 的 Y `Rand(15)`→X `Rand(15)`；`:183-189` 才覆盖成 (950,50)/row0/GROUND。项目 `LevelRuntime.Advance.cs:371-413` 在 Bungee PreviewPosition 访问同一个 `host.Rng`，以 street.JitterY→JitterX 消耗两次后仍返回(950,50)。fresh 双窗日志105-106：slots最后为 `(0,0)@950,50`，`postHash=F5348FD0556E3620`, `expectedNextSky=591`，进入 BattleTick1 后实际 `SkySunCountdown=590`（591 被首 tick 扣1），旧 hash F53490D0556E37D3 不再出现。两次 RNG 顺序与原版一致。 |
| **W5R2-MECH-01 roof row4 X-only** | **PASS（5-1 当前数据）** | 源 `CutScene.cpp:172-180` 的 `(row==4 && (CanShowAlmanac||CanShowStore))` 只执行一次 `mPosX += Rand(15)`，不抽不加Y。`LevelRuntime.Advance.cs:348-356` 计算 canShow 并在 roof 启用；`LevelSceneMath.cs:309-317` 在 roof 修正后只用一次 `NextBelow(jitterX)`作X。双窗日志105：row4=`c2 baseY406 @940,406`；baseX=830+2*56−5=937，实得 X偏移3=第一抽，Y=406恰等屋顶基准；本 seed 仅这一只 row4，下一槽改成 `(0,1)@827,141` 是少一次共享抽后的正确联立结果（R54 §2口径）。 |
| **W5R2-MECH-02 / VIS2-02 Bungee 绝对层 / 纸靶** | **主路径 PASS；整体 FAIL（见新两败）** | 有效植物路径：初始 row4 `initZ=397`（Grave）<plant400；AtBottom→Step→Grabbing 后 `grabZ=250=Projectile(2)`, held plant=251；`targetAbs=253=ProjectileSlot+53` 且>root+2=252（fresh 日志215）。sky cargo：row4/2 carrier397/197、cargo398/198、arms399/199 均<plant400/200；targetAbs453/253=规则值。纸靶的绝对上移确实修好；但初始根层低于地面影子（MECH-01）且空目标也切层（MECH-02）均为新回归，不能判整体通过。 |
| **VIS2-01 Bungee 影子 X** | **PASS** | 源 `Zombie.cpp:6148-6151` mImageOffsetX−18；`9506-9516` +23；`9537-9539` −12 → world mPosX−7。`actors.json Z_21.shadow.offsetX=-4.0`，visualRootX=−3 → GroundShadowWorldX=state.X−7。fresh 日志359：自然/天空 Bungee stateX200→itemX193，stateX680→itemX673；Y=stateY+92、alt高scale .1，两窗同值。**X数学校准通过，但绘制先后被MECH-01破坏。** |

### 音频 / RNG 限制说明
- R54 diff 未改任何 foley/音乐 cue 名称、样本、调度或混音代码；本席实跑的 target 是 `--mute` 真实窗口，只核对 RNG/cue 路径不是扬声器听感。
- 本轮两项 RNG 修正（row4单抽、Bungee两次丢弃抽）恢复的是共享 board RNG 的位置，因而对后续 foley pitch/candidate、天降阳光倒计时等所有消费者是前置正确性；fresh 日志中 shared hash/next sky 与实际倒计时对得上，未发现 R54 新引入的音频顺序问题。
- 第一/二轮已通过的 Cabbage THROW→rotation、整数 target、Z_21 rect、burn/ice 等机制本轮只作为回归背景读码；作者 61/0 和 Core 1926/0 仍保持。它们不能抵消上述两个新视觉层 FAIL。

## 4. 范围残差（记录但不另列本轮新 FAIL）
- R54 的 `row4XOnly` 明确只在 `roofStage` 启用（`LevelRuntime.Advance.cs:353-356`）；源 `CutScene.cpp:172-180` 并无地形限定。因此非屋顶旧关仍沿用旧 RNG。作者以 pre-W5 golden 为冻结理由；本轮 M1 5-1 路径实测正确，本席只提示这是仍在的源偏差，不把它另计为 R54 新回归。
- Bungee 预览两次 draw 用配置 `street.JitterY/JitterX` 且为0就跳过（`Advance.cs:411-412`）；源字面是 `Rand(15)` 两次。5-1 数据均15故本轮PASS，未来若改数据为0会少抽，属于后续通用化风险。
- 5-5 BungeeBlitz、5-7 Umbrella/HitOuchy、黄油 immobilize、RoofCleaner cache 像素等仍不是 M1 已闭合范围；本报告未把它们冒充通过。

## 5. 复现命令 / 证据索引
```powershell
# 作者探针双窗（本席实跑，新 tag）；见各 run.log R49 SUMMARY
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag mech3-r141-800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600 -NoBuild
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag mech3-r141-1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600 -NoBuild
# 全量 Core 与两静态门禁（本席实跑）
dotnet test D:\all\项目\PVZGodotZP\tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --no-build --nologo
pwsh D:\all\项目\PVZGodotZP\tools\fidelity\CoordinateGate.ps1
pwsh D:\all\项目\PVZGodotZP\tools\fidelity\LevelIdGate.ps1
# 仓库外 HEAD 副本 + 仅 REVIEW3 观测，跑真实窗口；结果行见下两项日志
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review3-scratch.ps1 -Tag mech3-review3-800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600 -NoBuild
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review3-scratch.ps1 -Tag mech3-review3-1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600 -NoBuild
```

- 主仓 fresh 日志：`D:\all\项目\DSH工作区\runs\mech3-r141-800\run.log`、`runs\mech3-r141-1280\run.log`。
- 反例日志：`runs\mech3-review3-800\run.log:348-349,362`、`runs\mech3-review3-1280\run.log:348-349,362`（同样行号）。
- 仓库外副本、仅观察用探针、截图裁区：`work\w5-review3-mech-r141\scratchproj\src\Dev\R49W5M1Probe.cs`、`work\w5-review3-mech-r141\r3_04b_crop_right_2x.png`。
- 原版引用相对 `work\pvz_research\_src\PvZ-Portable\src\Lawn\`：`Zombie.cpp:304-340,898,1234-1248,5543-5585,6148-6151,9372-9390,9506-9539`；`Board.cpp:477-479,6200-6215,6423-6438`。项目引用均相对仓库根，行号按 HEAD `29fd5e7`。

**退回结论**：打回修 REVIEW3-MECH-01（Bungee body/cargo/ARMS 不得低于本项目影子行层）与 REVIEW3-MECH-02（只有有效抓到植物时才切 PROJECTILE）。修复后按 FIDELITY_GATES §4 重新做自审，并重新安排三席 fresh 验证；本报告不判绿。
