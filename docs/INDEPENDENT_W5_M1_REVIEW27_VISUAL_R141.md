# W5-M1 第二十七轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-review27-visual`（第二十七轮视觉只读席；未参与 R49–R89 制作，也未参与前二十六轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review27`。
> 项目：`D:\all\项目\PVZGodotZP`。审定基线 HEAD=`1d38975813183b259d42f1b88a151de6104e3aad`（`1d38975`，R89）；开工 `git status --short` 为空；本席未改 production/test、未 commit，只在仓库内新增本文件。独立探针/日志在仓库外 `D:\all\项目\DSH工作区\work\w5-review27-visual-r141`、`work\runs\w5rev27vis_*`。
> 基线说明：本席全部实跑基于 `1d38975`。收束时 lead 告知 HEAD 已到 `299d699`（`test(w5-m1): R91 — sync old Puff/Scaredy muzzle z expectations`，仅改 `src/Dev/PuffFumeR60Probe.cs`、`src/Dev/ScaredySporeR61Probe.cs` 两个旧 dev 探针的 z 期望，3+/3−，无 production/Core 改动；`git show --stat 299d699`）。故下判保持原判；`299d699` 的 Puff49/0、Scaredy34/0 是 lead 实跑，不记作本席结果。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。
> 已读：`FIDELITY_GATES.md` 全文；`USER_BUG_LEDGER_W1_W3.md` §1、§6 V0–V9；`WORLD5_SCOPE.md` §0–§3.3；`W5_M1_R49..R89.md` 各轮标题/修法/残余（R89 全文）；前 26 轮三审各份结论，重点读 REVIEW24–26 VISUAL。
> 执行边界：只做了官方 R49 双窗 fresh、仓外独立探针双窗、真实解码数据/源码核对；未跑 Core/golden/selftest/validate-data/capability/CoordinateGate/LevelIdGate/旧探针/HD/全屏/中文/1920，均不计 PASS。

## 0. 结论（先给 lead）

**FAIL（第二十七轮视觉 / 坐标 / 宽屏席）— R89 对 REVIEW26-VIS-01（flags41 DONT_FOLLOW）、REVIEW26-VIS-02（bit6 RANDOM_START_TIME）以及 REVIEW26-MECH-01（Torchwood 转化立即杀 trail）、REVIEW26-DATA-01（Puff/Scaredy muzzle 行相对 z61）的修复，经官方 R49 双窗 142/0 与本席仓外独立双窗探针逐项复验全部成立；未发现 R89 这些改动的回归。**
**但通过新的 hit-tick 角度发现 1 个新 FAIL：`REVIEW27-VIS-01`（低；G3）：SNOW_PEA / PUFF 的 attached trail 在“命中”当 tick 被多 Step 一次 —— 原版命中 tick 的 `EffectSystem::Update` 因 `mIsAttachment` 跳过它，随后 `Projectile::Die`→`AttachmentCrossFade`+`AttachmentDetach` 把 attachment 置 NULL，`Projectile::Update` 同 tick 的 `AttachmentUpdateAndMove` 不再更新它；下个 tick 起才由 `EffectSystem::Update` 开始 FadeOut。项目在命中同 tick 的 `AdvanceProjectileTrails` 里仍对刚 Detached 的 trail 调 `Step()`，使 FadeOut 提前 1 tick 开始并提前 1 tick 结束。**
该缺陷是既有的 trail 生命周期问题（R60/R88 的 `AdvanceProjectileTrails` 结构；非 R89 引入），但按 FIDELITY_GATES §4“发现任何一处 → 打回修复”与 G3“粒子逐帧 x/y/alpha/scale、停止/残留”应记 FAIL。R89 本身要修的四项均已关闭。

| 本轮 fresh 检查（HEAD 1d38975） | 结果 | 证据（除注明外相对 `D:\all\项目\DSH工作区\`） |
| --- | --- | --- |
| 官方 `R49W5M1Probe` 800×600 | exit0；**142 pass / 0 fail**；VALUES 91/0；digest `9C054AD5209480E2` len1068 | `runs\w5rev27vis_r49_800\run.log:535,536,2394-2397,2409,3078` |
| 官方 `R49W5M1Probe` 1280×720 Wide | exit0；**142 pass / 0 fail**；同 digest；同 R89 值 | `runs\w5rev27vis_r49_1280\run.log:535,536,2395,2409,3075` |
| 仓外新探针 `W5Review27VisualProbe` 800×600 | exit1；**20 pass / 3 fail**（C1/C2/C3 同一根因 REVIEW27-VIS-01） | `work\runs\w5rev27vis_p800c\run.log:14-23,170-202,351-357,461-468,479` |
| 同探针 1280×720 Wide | exit1；**20 pass / 3 fail**，逐值与 800 同；visible=1066×600 offset=(133,0) | `work\runs\w5rev27vis_p1280\run.log` 同号 |
| **新 FAIL** | **1：REVIEW27-VIS-01**（3 条断言） | §3 |

## 1. 官方 R49 双窗与 R89 四修复验（均 PASS）

- `git rev-parse HEAD`=`1d38975813183b259d42f1b88a151de6104e3aad`。R89 改 10 文件（333+ / 14−）：`ParticleEffects.cs`（Translate 按 emitter flags bit5；SpawnParticle bit6；KillImmediately）、`LevelRuntime.Particles.cs`（KillProjectileTrail；attached trail 改为 Step→Translate）、`LevelRuntime.World3R118.cs`（TORCHWOOD snow 转化先 KillProjectileTrail）、`actors.json`（P_09/P_14 改 `fireParticleRowZSlot:61`，去 400000）、R49 probe、Core tests、文档。
- 800 fresh 由官方 runner 内置 solution build（`runs\w5rev27vis_r49_800\build.log`：0 warning / 0 error，5.12 s）后运行；1280 Wide 用 `-NoBuild` 同一构建。两窗 `R49 SUMMARY … pass=142 fail=0`；`R49 VALUES … pass=91 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`；battle digest 均 `9C054AD5209480E2 len=1068`。
- R89 新加的两条 R49 检查两窗逐值同（`:2395`）：`shotStep=121`、`shotProj=(104.93,265.7)`、`trailAtShot alive=True updates=1 centerX=112.93`；`convStep=157`、`sameIdPea=True convPrId=PEA`、`trailAliveAtConv=False trailFinishedAtConv=True liveAtConv=0 updatesAtConv=36 totalAtConv=7 frozen=True noReappear=True`；`age20=[16,11,6,1]`、`sawAge1=True`、`pairs=91 movedWithEmitter=0 notFollowed=91`、`centerAdvance=303.03033 particleAdvance=108.844986`。
- 结论：R89 四条（REVIEW26-VIS-01 / VIS-02 / MECH-01 / DATA-01）经官方双窗全量（142 项）通过，且前轮 138 项旧断言无回归（142/0 含旧项）。本轮 R49 的新检查仍不测 hit tick 的 FadeOut 更新次数，故 142/0 不覆盖 §3。

## 2. 仓外独立探针：新角度、独立 oracle 与真窗

- 新 scratch：`work\w5-review27-visual-r141\scratchproj`（从 review26 scratch 复制；`src` / `assets_local` 与 1d38975 主仓逐文件镜像；只新增 `src\Dev\W5Review27VisualProbe.cs` + `.tscn`，随后重新构建；`src\Dev\W5Review27VisualProbe.cs` SHA256 前 16 位 `AC66E8B77A4AADA0`）。不改主仓生产/测试。
- 真窗两档：800 `window=800x600 visible=800x600 offset=(0,0)` rootX=0；1280-Wide `window=1280x720 visible=1066x600 offset=(133,0)` rootX=133。两窗 shot/step/center/digest 级读数逐值同。
- 探针自纠（不计产品 FAIL）：首跑 `w5rev27vis_p800` 里 B5 以“age1 粒子原始 X 更近哪个 center”推测出生点，因 SpawnParticle 末尾的 UpdateParticle 已施加一次 velocity/field，7 个样本 5 个判“旧 center”，是本席 oracle 不成立——已删该判（改为 OBS，不计 PASS/FAIL）；`w5rev27vis_p800b` 的 C0 因 `IDictionary.Contains(int snapshot.Handle)` 对 `Dictionary<long,Actor>` 盒类型不匹配，C0 失败并空引用保护跳过 Sync；两者均探针夹具问题，分别修正后最终 `p800c` 20/3、`p1280` 20/3。三份旧日志保留，不据其计产品 FAIL。

**独立复验成立（双窗逐值同）**：

- **REVIEW26-VIS-01（DONT_FOLLOW/bit5）**：纯 `ParticleEffectState(snowpea_trail)` 20 Step 后 4 颗粒；`Translate(10,-5)` 后 `particles=4 moved=0`，Center (300,200)→(310,195)（A2）；真实 5-1 弹体连续 91 对齐旧粒子对：`movedWithEmitter=0`、`notFollowed=91`、`relX` 全部下降（`relDown=91`）（B4）。`puff_shroom_trail` 同 flags41：20 Step 后 4 颗粒、Translate moved=0（A4）。负控：flags1 的 `puff_shroom_muzzle` 15 Step 后 6 颗粒、Translate 全部 +10/−5（A5）。
- **REVIEW26-VIS-02（RANDOM_START_TIME=bit6）**：snowpea_trail 在 Updates=20 时恰 4 颗 ages `[16,11,6,1]`、live=4（A1）；真实弹体 `age20=[16,11,6,1]`、`sawAge1=True`（B3）；负控 `lantern_shine` flags2137（bit6 set）30 Step 后 20 颗粒且 maxAge=109（随机起始年龄仍工作，A6）。
- **REVIEW26-MECH-01（Torchwood 转化立即杀 trail，无 FadeOut）**：纯态 `KillImmediately`：14 Step live=2 → Finished=true / live0 / emitters0 / TriggerCrossFade("FadeOut")=false / 再 Step Updates、TotalSpawned 不变（A3）。真实 5-1 真卡 SNOW_PEA(0,1)+TORCHWOOD(2,1)+Z_01 row1：shot step121，trail center=proj+(8,13) Updates=1（B2）；converted at step157、同 numeric id 变 PEA； trails 中不再含 state、Finished=true、live=0、`updatesAtConv=36==updateBeforeConv`、total=7 冻结、`crossFadesAtConv=0`（未走 FadeOut）、再 30 Step 不重现（B6）。
- **REVIEW26-DATA-01（Puff/Scaredy muzzle row-relative z61）**：真实夜关 2-7 真选卡 PUFF_SHROOM(2,1)+SCAREDY_SHROOM(0,3)（terrain=Night）; Puff 首枪 `puff_shroom_muzzle` 节点 Center=(254,235)=actor(196,182)+(40+18,40+13)、**ZIndex=161=RowBandZ.At(1,61)、ZAsRelative=true**（D1）；Scaredy Center=(96,414)=actor(40,380)+(29+27,21+13)、**ZIndex=361=RowBandZ.At(3,61)、ZAsRelative=true**（D2）。两窗同值。数据 `actors.json` P_09/P_14 的 shoot 已无 400000，均为 `fireParticleRowZSlot:61`。

## 3. 新 FAIL 证据

### REVIEW27-VIS-01（新发现，低；G3/G6）— SNOW_PEA/PUFF trail 命中 tick 多 Step 一次：FadeOut 提前 1 tick 开始/结束

**原版证据（tick 内顺序）**：
- PvZ `PvzpLib\EffectSystem.cpp:101-114`：`EffectSystem::Update()` 遍历 particle 时 **`if (!aParticle->mIsAttachment)` 才 Update** —— attached 粒子系统不在全局 EffectSystem 更新。
- PvZ `Lawn\Board.cpp:5760`（`mEffectSystem->Update()` 在 `Board::Update` 开头）→ `:5813 UpdateGame` → `:5661 UpdateGameObjects` → `:4997-5002` 逐 projectile `aProjectile->Update()`。
- PvZ `Lawn\Projectile.cpp:942-975`：`Update()` 先 `UpdateMotion()`（973）再 `AttachmentUpdateAndMove(mAttachmentID, …)`（974）。`UpdateMotion`→`UpdateNormalMotion` 在 `:737` 调 `CheckForCollision()`→`DoImpact`→`Die()`。
- PvZ `Lawn\Projectile.cpp:1154-1166` `Die()`：对 PUFF/SNOWPEA 调 `AttachmentCrossFade(mAttachmentID,"FadeOut")` 后 **`AttachmentDetach(mAttachmentID)`**；`PvzpLib\Attachment.cpp:899-911` 的 `AttachmentDetach` 先把 `theAttachmentID` 置 `ATTACHMENTID_NULL` 再 `aAttachment->Detach()`（`:524-590` 置各 effect `mIsAttachment=false`、mDead=true）。因此回到 `Projectile::Update:974` 的 `AttachmentUpdateAndMove` 时 `:727-738` 的 `if (theAttachmentID==NULL) return` 立即返回——**命中 tick 不会再有 `Attachment::Update()`/`PvzpParticleSystem::Update()`；下一次更新是下一 tick 的 `EffectSystem::Update()`（此时已 !mIsAttachment）**。
- 所以源语义：命中 tick 结束时 `Updates` 与上一 tick 相同、`mCrossFadeAge` 仍=0（`AttachmentCrossFade` 只 arm，不 Update）；FadeOut 的 50 次 Update 从 hit+1 到 hit+50，粒子 `age>=duration` 的删除发生在 **hit+51**。

**项目断点（file:line）**：
- `src\Level\LevelRuntime.Update.cs:618-621`：命中分支 `SpawnProjectileHitParticles(...); DetachProjectileTrail(projectile.Id); _projectiles.RemoveAt(i); continue;`；同函数末尾 `:627` 仍调 `AdvanceProjectileTrails()`。
- `src\Level\LevelRuntime.Particles.cs:97-108` `DetachProjectileTrail` 置 `trail.Detached=true` + `TriggerCrossFade("FadeOut")`；`:181-240` `AdvanceProjectileTrails()` 对 `trail.Detached` 的 trail 直接走 `:227 trail.State.Step()`（不区分“刚在命中处理中 detach”还是“上一 tick 已 detach”）。`TriggerCrossFade` 会立即把所有活粒子的 `CrossFadeTotal=50, CrossFadeAge=0`（`ParticleEffects.cs:954-995`），于是 hit 同 tick 的这次 Step 把 `CrossFadeAge` 0→1、粒子又按 VX/VY 走一步、alpha 以 fraction 1/49 开始混合。
- 同类 `owner is null` 的 detach 回合同样在 TriggerCrossFade 后落到同一次 `Step()`（`:200-205` → `:227`）；PuffShroomTrail 共用同一段代码，亦适用。
- 注：**非 R89 引入**；R89 只把 attached 分支改为 Step→Translate（这是正确的），detached 分支的多 Step 自 R60/R88 起既有。此前 26 轮未从“命中 tick 应无 Step”的角度量过。

**独立双窗实测（800×600 与 1280×720 Wide 逐值同）**：
- 真 5-1：真实选卡 SNOW_PEA(0,1)（真实盆、真卡）+ Z_01 在 row1 x=300；首 SNOW_PEA shot step121（`hitcase-shot`: id1 proj=(104.93,265.70) trail=True updates=1）。
- 命中（projectile 从 `rt.Projectiles` 消失且 `ProjectileHitCount` +1 的 tick）：`hitStep=57`；**`preHitUpdates=58 → updatesAtHit=59`（delta=+1）**；`preHitFades=0 → fadesAtHit=1`（Trigger 本身时机正确，这与源同 tick arm 一致）；`preHitLive=4`；**`maxCrossFadeAgeAtHit=1`**。C1/C2 FAIL。
- 从命中 tick 起计到 trail 从 `rt.ProjectileTrails` 消失：**`removedAfterTicks=50`**，源应为 **hit+51**（hit tick 0 次 Step；hit+1..hit+50 把 CrossFadeAge 推到 50；hit+51 的 Step 才 `age>=CrossFadeTotal` 删除）。C3 FAIL。
- 证据：`work\runs\w5rev27vis_p800c\run.log:354-357`（OBS hitcase-hit 在 :354）、`work\runs\w5rev27vis_p1280\run.log:354-357` 同号；两窗 SUMMARY 均 `pass=20 fail=3`（800 :479；1280 :479）。

**影响**：每次 SNOW_PEA/Puff 命中（或由 `owner is null` 离开的 trail）FadeOut 的 alpha/位置相位比源早 1 tick（命中帧即已 `CrossFadeAge=1`、fraction=1/49，并多推进一次粒子 field+velocity）；系统早 1 tick 消失（50 vs 51）。不改变伤害/命中/RNG/玩法。严重度低。G3 要求轨迹逐帧 x/y/alpha/scale、停止/残留与原版一致，故记 FAIL。

**修法方向（只读建议，不实现）**：在 `ProjectileTrailState` 记录 detach 发生的 tick（如 `DetachedAtBattleTick`；`DetachProjectileTrail` 与 `owner is null` 的 arm 点都写），`AdvanceProjectileTrails` 对 `Detached` 的 trail 若 `DetachedAtBattleTick==BattleTick` 则 `continue` 不 Step（下一次 tick 起正常 Step）。**不要**整体去掉 `AdvanceProjectileTrails` 或把它挪到 `UpdateProjectiles` 之前（attached 分支的 shot 同 tick Step 与 Step→Translate 顺序已由 R89 证明为源顺序）。补 Core/R49 回归：命中 tick `Updates` 与上一 tick 相同、`CrossFadeAge==0`、系统在 hit+51 消失；并同测 PuffShroomTrail（同路径）。修后按 FIDELITY_GATES §4 三席 fresh 重验。

## 4. 旧 FAIL / 上轮修项复验边界

- 官方 R49 双窗 142/0 已覆盖其全部既有检查（R87 pot −5、R86 Squash dust、R85 draw height、R81/R84/R87 等无回归；`R49 VALUES` 与 digest 双窗同值）。
- 本轮独立探针的 A/B/D 段复验了 REVIEW26-VIS-01/02、REVIEW26-MECH-01、REVIEW26-DATA-01（§2）；没有重跑前 25 轮各专项旧探针（R74/R80/R92/R105/R120/R139 等）与 Core/golden/selftest 门禁，不把这些写成 PASS。
- 本轮没有发现 R89 的 DONT_FOLLOW/bit6/KillImmediately/row z61 的可见回归；唯一新 FAIL 在既有 `AdvanceProjectileTrails` 的 detached 分支。
- `299d699` 仅同步两旧 dev probe 期望到 z61（leads 自报 Puff49/0、Scaredy34/0）；本席不以它替代自己的 D1/D2 真窗复验，也不把它当 production 改动。

## 5. 诚实残余（未跑/未计 PASS）

- 未跑 Core/golden/validate-data/selftest/capability/CoordinateGate/LevelIdGate/旧 R74/R80/R105/R139 等；未跑 HD=true / 全屏 / 中文 / 1024×768 / 1920×1080；未跑 5-2..5-10、Boss、其他大关；不把这些算本轮 PASS。**本轮“全视觉”指官方 R49 双窗全量 142 项 fresh + 本席独立双窗 A/B/C/D 各项，不等于全游戏全视觉。**
- 未跑 PuffShroomTrail 的真实命中路径（同 `AdvanceProjectileTrails` 代码推断同样早 1 tick，未单独实测其 hit tick；本轮 C 只实测 SNOW_PEA trail）。
- 未改 production/test、未 commit；主仓只新增本文件。探针源码/日志/截图在仓库外。

## 6. 复现命令与证据索引

```powershell
# 官方 R49，双窗 fresh（800 含 runner 内置 solution build；1280 用同一构建 -NoBuild）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev27vis_r49_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 1800
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev27vis_r49_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 1800 -NoBuild
# 本席仓外探针（最终 800：20 pass / 3 fail；1280 同）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-review27-visual-r141\run-scratch.ps1 -Tag w5rev27vis_p800c -Locale en -Resolution 800x600 -Scene res://src/Dev/W5Review27VisualProbe.tscn -TimeoutSec 900
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-review27-visual-r141\run-scratch.ps1 -Tag w5rev27vis_p1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/W5Review27VisualProbe.tscn -TimeoutSec 900 -NoBuild
```

| 证据 | 路径 / 行（相对 `D:\all\项目\DSH工作区\`，另注明者除外） |
| --- | --- |
| 官方 R49 800/1280 log | `runs\w5rev27vis_r49_800\run.log`、`runs\w5rev27vis_r49_1280\run.log`；VALUES :535、DIGEST :536、R89 :2394-2397、SUMMARY :2409、META :3078/:3075；build `runs\w5rev27vis_r49_800\build.log`（0 err） |
| 独立最终探针 800/1280 log | `work\runs\w5rev27vis_p800c\run.log`、`work\runs\w5rev27vis_p1280\run.log`（:14-23 A；:170-202 B；:351-357 C；:461-468 D；:479 SUMMARY） |
| 独立探针源码（仓外） | `work\w5-review27-visual-r141\scratchproj\src\Dev\W5Review27VisualProbe.cs` SHA256（前16）`AC66E8B77A4AADA0`；`.tscn` `47B3F5DE5CA479CD`；runner `work\w5-review27-visual-r141\run-scratch.ps1` `B0BF45F235DE4434` |
| 日志 SHA256（前16） | p800c run.log `7EE20D30FB474402`；p1280 `43421E3358390D2B`；R49 800 `E664E32364C4A81E`；R49 1280 `F071CC2EAF8A73A7` |
| 原版 tick 顺序 | PvZ `PvzpLib\EffectSystem.cpp:101-114`（skip mIsAttachment）；`Lawn\Board.cpp:5760,5813,5661,4997-5002`；`Lawn\Projectile.cpp:942-975,737,1154-1166`；`PvzpLib\Attachment.cpp:899-911,524-590,727-738` |
| 项目断点 | `src\Level\LevelRuntime.Update.cs:618-627`；`src\Level\LevelRuntime.Particles.cs:97-108,181-240`（:227 Step）；`src\Actors\ParticleEffects.cs:954-995`（TriggerCrossFade 设 CrossFadeTotal=50/CrossFadeAge=0） |
| R89 变更/数据 | `git show --stat 1d38975`（10 files 333+/14−）；`src\Data\GameData\actors.json` P_09/P_14 `fireParticleRowZSlot:61`（无 400000）；`src\Actors\ParticleEffects.cs:380-398,415-426,821-825` |
| 新 HEAD | `git show --stat 299d699`（仅 `src\Dev\PuffFumeR60Probe.cs`、`src\Dev\ScaredySporeR61Probe.cs`，3+/3−） |

**最终判定（第二十七轮视觉 / 坐标 / 宽屏席）：FAIL — R89 的 REVIEW26-VIS-01/02（flags41 DONT_FOLLOW、bit6 RANDOM_START_TIME）、REVIEW26-MECH-01（Torchwood 转化立即杀 trail、无 FadeOut）与 REVIEW26-DATA-01（Puff/Scaredy muzzle 行相对 z61：真窗 row1=161、row3=361，ZAsRelative=true）均经官方 R49 双窗 142/0 和本席独立双窗（20 pass / 3 fail）复验成立，无回归；但新发现 1 个 FAIL `REVIEW27-VIS-01`：SNOW_PEA/Puff 的 attached trail 在命中 tick 被多 Step 一次（preHitUpdates 58→59、CrossFadeAge 0→1、删除 hit+50 而非 hit+51；800/1280-Wide 逐值同），FadeOut 提前 1 tick，属既有 detached 分支的 G3 逐帧时序偏差，需修后重跑三席。**
