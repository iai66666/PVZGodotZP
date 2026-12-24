# W4 独立验证 #19 — 原版等价 / 机制 / 音频派（R141）

> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`（fresh 第十九轮，成员 `w4-review19-mechanism`）。
> 项目：`D:/all/项目/PVZGodotZP`。受审快照：`HEAD=3d1f5603bb903f20c0775ea1eaa6a4e773cdcd95`（短 `3d1f560`，父 `50b68b5` Round40）。
> 只读边界：开工 `git status --porcelain` 为空；本席未改 production/test、未 commit；主仓唯一新增为本文件。所有 runner 输出/日志只在本工作区 `D:/all/项目/DSH工作区/work/r19mech/`、`runs/r19m_*`。
> 记号：`[S]`=`D:/all/项目/DSH工作区/work/pvz_research/_src/PvZ-Portable/src`（GOTY 口径）；`[D]`=本仓源码/数据静态对照；`[P]`=本席本轮 fresh 隔离 profile 真窗实跑（runner 带 `--mute`，音频只到 CueLog/播放状态，不是人耳/波形）。未运行原版 exe、未新反编译。

## 0. 结论（先给 lead）

**本轮机制/音频视角未发现新的、可坐实的 product FAIL；R17-M01 / R17-M02 仍关闭。**

- 受审快照相对 R18 已验的 `50b68b5` **没有 production/test/tool 改动**：`git diff --stat 50b68b5..HEAD -- src tests tools assets_local project.godot` 为空，`50b68b5..HEAD` 仅 `3d1f560` 一个 docs 提交（R18 三份报告）。Round40 的 production diff 仍仅 `src/Level/LevelLayerZ.cs`、`src/Presentation/Actors/Actor.cs`（另有 `src/Dev/*` 与 docs）。
- 本席 fresh、逐 tag 隔离 profile 的真窗复跑 **12 个进程，全部 exit0、0 FAIL**：R164 **89/0 ×2**、R131 **103/0 ×2**、R134 **101/0 ×2**、R141Fog **67/0 ×2**、R141Audio **67 checks/0 ×2**，另 R45 **33/0**、R50 **20/0**（后两个只跑 800×600）。
- 主链逐项与源常量一致：`HighestBoardZ 590 < TopParticle 591 == CursorPreview 591 < Fog/Storm 593 < AboveFog 594 < TopUi/Hud 595`；真 4-1 Plantern `lantern_shine` 为 root-absolute **594**，真 4-1 dirt 仍 **591** 在 Fog **593** 下；1-5 EXPLODE_O_NUT 的真 Powie 仍 **591**。
- **非阻断观察**（不是新 FAIL，当前内容无合法入口）：① `>=ZOrder.Fog` 一律压到 AboveFog594 仍是 R18-OBS1 的既有口径；② 新发现 `RowBandZ.HitParticle(0)=45` 与 `ParticleCanvasZ` 的 legacy TOP sentinel `44/45` 数值相同，但本席枚举全部生产调用点，目前没有把 `RowBandZ.HitParticle(row)` 送进 `ParticleCanvasZ` 的路径（hit 层节点直接设 z，见 §2.4）；③ 旧测试/旧 pass 文案里还写 HUD592（实际 595，断言按 595 通过）。
- 本报告不是全量发布 PASS：见 §4 未验边界（未重跑 Core/golden/R120/R139、未换 seed、未全 50 关/高倍速/zh/HD、未人耳；未新写 work-only probe）。

## 1. 本轮 fresh 实跑（全部本席启动）

统一 runner：从 `D:/all/项目/DSH工作区` 运行
`pwsh -NoProfile -File work/r142-chooser-rerun.ps1 -Tag <tag> -Locale en -Resolution 800x600|1280x720 [-Wide] -Scene res://src/Dev/<Probe>.tscn -TimeoutSec 300 -NoBuild`。
每 tag 由 runner 新建独立 APPDATA/LOCALAPPDATA/TEMP/profile 并写 `menu_settings.cfg`，`--mute`；无复用 R18 日志。批量驱动：`work/r19mech/run-probes.ps1` + `specs1.txt`/`specs2.txt`/`specs3.txt`。

| 检查 | 800×600 | 1280×720 -Wide | 证据（相对 `D:/all/项目/DSH工作区`） |
| --- | ---: | ---: | --- |
| R164BurnReview5Probe | **89 pass / 0 fail**，exit0 | **89 / 0**，exit0 | `runs/r19m_164_43/run.log`、`runs/r19m_164_169/run.log` |
| R131HitFxLayerProbe | **103 / 0**，exit0 | **103 / 0**，exit0 | `runs/r19m_131_43/run.log`、`runs/r19m_131_169/run.log` |
| R134ProjectileRowLayerProbe | **101 / 0**，exit0 | **101 / 0**，exit0 | `runs/r19m_134b_43/run.log`、`runs/r19m_134b_169/run.log` |
| R141FogProbe | **67 / 0**，exit0 | **67 / 0**，exit0 | `runs/r19m_fog141_43/run.log`、`runs/r19m_fog141_169/run.log` |
| R141AudioProbe | **67 / 0**，exit0 | **67 / 0**，exit0 | `runs/r19m_audio141_43/run.log`、`runs/r19m_audio141_169/run.log` |
| AudioRngR45Probe | **33 / 0**，exit0 | 未跑 | `runs/r19m_r45_43/run.log` |
| FoleyLiveProgressR50Probe | **20 / 0**，exit0 | 未跑 | `runs/r19m_r50_43/run.log` |

- 日志扫描：上述 12 个 `run.log` 用区分大小写的 `\bFAIL\b|fail=[1-9]|fails=[1-9]` 扫描命中 0；每份 `===== META exit=0 timedOut=False ... =====`。
- 一次批量启动在 120 s 外层超时被截断（`r19m_134_43` 目录无 `run.log`、不计入结果）；R134 以完整重跑的 `r19m_134b_*` 为准。
- 与 R18 相同的默认 seed 20261213、en、HD off、非全屏；双窗 R164 单次约 21–22 s，R131 32–44 s，R134 29–41 s，R141Fog 10–11 s，R141Audio 34.7 s。

## 2. 主链 / 边界复核（源码 → 真窗）

### 2.1 R17-M01（Plantern `lantern_shine` 在 Fog 之上）— 关闭仍然成立

- `[S]` `Lawn/Plant.cpp:413-426`（`:419`）对 P_26 用 `RENDER_LAYER_FOG + 1`（500001）`AddAttachedParticle(..., PARTICLE_LANTERN_SHINE)`；`ConstEnums.h:989-990` FOG=500000、TOP=400000。
- `[D]` `LevelLayerZ.cs:52-66`：`TopParticle=591`、`CursorPreview=TopParticle`、`Fog=TopParticle+2=593`、`AboveFog=Fog+1=594`、`TopUi=595`、`TopParticleLocal=586`；`Actor.cs:825-831`：`IsAboveFogCanvasParticleZ(z)=>z>=ZOrder.Fog` 走 AboveFog，`ParticleCanvasZ(500001)=594`、`(400000)/(45)=591`，且两条 actor 发射口 `Actor.cs:772,801` 用 `ZAsRelative=!IsTopCanvasParticleZ(zIndex)`（500001→false，root-absolute）。
- `[D]` Plantern 数据仍在 `actors.json` P_26 `particleZIndex=500001`；`src/Actors/World4Actors.cs:248,266,268` 读取并 `ReportParticle(...,_zIndex)`，`_soundCue` 仍默认 `plantern` 且同路径 `Cue(_soundCue)`。
- `[P]` R164 两份日志均 `R164 BURN PASS R17-M01 real 4-1 P_26 Plantern lantern_shine ... rel/eff594 ZAsRelative=false > FogLayer593 and TOP591, below TopUi595 detail=... lanternRel=594 lanternEff=594 asRelative=False fogEff=593 topEff=591 aboveFog=594 topUi=595`（`r19m_164_43`/`r19m_164_169`）。R141Fog 双窗 67/0 同时覆盖雾层。

### 2.2 R17-M02（CursorPreview 与 TOP 同槽 591、早于 EntityRoot）— 关闭仍然成立

- `[S]` `Lawn/GameObject.cpp:26-37`（`:36` 默认 `mRenderOrder=RENDER_LAYER_TOP=400000`），`Lawn/CursorObject.cpp:228-237` 不覆写；`Board.cpp:6043-6053` preview 用该层，同 z tie 按对象指针（端口沿用已接受的“preview 早兄弟”确定性线性化）。
- `[D]` `LevelLayerZ.cs:54` `CursorPreview=TopParticle=591`（不是 592）；`LevelScene.cs:659` 的 `PlantPreviewLayer` 在 `:671` `EntityRoot` 之前 AddChild；`_plantingParticleLayer` 位于 EntityRoot 内且 local 586（eff 591，`:797` 起），dirt/pool/trail 都在 EntityRoot 内。
- `[P]` R164 真 4-1：`dirt eff=591 == CursorPreview591`、`previewIndex=4 < entityRootIndex=8`、`FogLayer593` 严格在上、`TopUi595` 在最上；`R164 BURN PASS R17-M02/R16-V02` 原文见两份 `run.log`。`R164 BURN PASS R17-M01/M02 ... PCZ(400000)=591 PCZ(500001)=594 PCZ(45)=591 aboveFog500001=True` 同见两窗。

### 2.3 Powie / TOP 与 1-5 EXPLODE_O_NUT

- `[D]` `ExplosionFx.cs:25` `PowieZIndex=400000`（不再用旧 45）；`:30` 默认参、`:38-39` 经 `Actor.ParticleCanvasZ`+`!IsTopCanvasParticleZ`，故为 591、ZAsRelative=false。`LevelRuntime.Modes.cs:453-456` 是该 Powie 唯一生产调用（parent 为 EntityLayer）。
- `[P]` R164 两窗均过 `R16-M01/V01 M01 1-5 conveyor EXPLODE_O_NUT real hit ... rel591/eff591 ZAsRelative=false ... top=591 fog=593`；R164 同时过真实 CherryBomb Powie 与 Dancer/Backup 槽位、`R15-V01/M04` TOP 层等断言（`r19m_164_43/run.log` / `r19m_164_169/run.log`）。

### 2.4 Fog / slot / 数据边界静态复核（新角度）

- `[D]` `RowBandZ.cs:21-70` 的 stride100 关系未变：普通/Dancer 带 ≤14，hit45 < projectile50 < mower60 < particle70/dust75 < health80/82 < fwoosh/fire(最高 effect)85；`LevelLayerZ.HighestBoardZ=5+5*100+85=590`，`TopParticle=591`。`R164` 的 `R14-V01/R15-V01` 等行双窗通过。
- `[D]` 本席独立扫 `src/Data/**/*.json` 的 z 型字段 ≥10000：**12 个**。400000 ×8（plants detonation/fire/blast ×7 + zombies[15].jack explosionParticleZ ×1）、500001 ×1（P_26 particleZIndex）、305000 ×2（plants[3]/[23] chewFeedback.particleZIndex）、307000 ×1（plants[10] cloudParticleZIndex）。≥500000 仍仅 P_26 的 500001（R18 结论复现）。
- `[D]` 两个非 400000 字段没有走 `ParticleCanvasZ` 被误归 TOP 的问题：`PlantZombieActors.cs:993` 的 `ChewParticle` 用 `RowBandZ.Projectile(State.Row)`（等价 305000 的行带槽，非读字段）；`RowAreaAttackComponent.cs:68,80,152` 的 `cloudParticleZIndex=307000` 仅存字段，实际 `ReportParticle(..., RowBandZ.Particle(actor.Row))`（等价 307000 行带）。故当前数据无“绝对 z 中间层被压到 591/594”的可达实例。
- `[D]` `4-1` `fog.enabled=true`（真雾）；`4-10` 唯一 stormy 数据 `fog.enabled=false`，4-10 传送带池无 PLANTERN；`LevelScene.Fog.cs:38`/`LevelScene.Stormy.cs:47` 都仍为 `LevelLayerZ.Fog=593`——R18-OBS1（Storm 源 FOG+3 将来与 FOG+1 同场会次序反）仍是**未来数据才可达**的口径风险，不是当前 FAIL。`UsableSeedPacketLayer` 目前 4-5 无雾层、用 593 承接源 FOG+2 也无现网异常。
- **R19-OBS-新（非 FAIL）**：`RowBandZ.HitParticle(0)=45` 与 `Actor.cs:826-828` 的 legacy sentinel 判别 `zIndex is 44 or 45` 数值相撞（`ParticleCanvasZ(45)=591`）。但 `ProjectileParticleLayer.cs:160` 直接把 hit 行层 node 的 `ZIndex = RowLayerZ(row)`，不经 PCZ；本席枚举所有生产 `ReportParticle`/`SpawnActorParticle`/`OneShotReanim` 的 z 源（ZombieEffectZ 10/11/13/14、RowBandZ.Projectile/Particle/Dust、数据绝对值、缺省 45 取 TOP）后，**当前没有任何调用把 `RowBandZ.HitParticle(row)` 送入 `ParticleCanvasZ`**，无可达症状。建议未来加断言/改为不靠 44/45 魔数，但本轮不立 FAIL。

### 2.5 音频面

- Round40 的 production diff 只有 `LevelLayerZ.cs` 与 `Actor.cs`（纯 z），`50b68b5..HEAD` 只有 docs；没有改 AudioDirector/AudioBridge/音频数据。
- `[P]` fresh `R141AudioProbe` 双窗均 **67 checks / 0 fails、exit0**（`runs/r19m_audio141_43/run.log`、`runs/r19m_audio141_169/run.log`）；其既有覆盖为真实 autoload AudioDirector：Fog route→`fog_rigormormist_layers` scheme1、三层 OGG/LoopOffset、初始 main −6 dB/layers −80、三层流同步、burst marks/50-tick fade/loop wrap、日/池回归与 Stormy Foley CueLog 等（见 `docs/AUDIO_W4_R141.md`）。
- `[P]` fresh `AudioRngR45Probe` 800×600 **33/0**（`runs/r19m_r45_43/run.log`）：Foley 元数据/共享 RNG 抽签次序/恢复后 tokens 不漂移/命中 2 token 等；`FoleyLiveProgressR50Probe` 800×600 **20/0**（`runs/r19m_r50_43/run.log`）：真实 pause→存档→续放进度/释放/重复记账等。两项由 R18 机制席列为未重跑，本轮补跑。
- 未做新的人耳/波形检测；不把 `--mute` 的 CueLog/状态当实际听感验证。

## 3. 与前轮/本轮方法对照

- 相对 R18：本席是新的 fresh 会话；不是复述作者 PASS，12 个进程全部本席新 tag/新隔离 profile 启动，并重新读 HEAD 源码/数据。
- 新静态方法：对全部 12 个 ≥10000 的 z 型数据字段逐一追到真实消费者；对所有 actor 粒子/one-shot z 源做全调用点枚举，发现并界定「HitParticle(0)=45 vs legacy sentinel」边界；确认 `4-10 fog.enabled=false`、P_26 唯一 ≥500000 数据、非 400000/500000 字段不经 PCZ。
- 未新写 work-only probe（本轮没有 `[W]` 数据；R17-M01/M02 的独立真窗结论来自本席 fresh 运行的官方 `R164`/`R141Fog` 断言与源码逐行对照）。

## 4. 未验 / 限制（不得当 PASS）

- 仅 en、HD off、非全屏、默认 seed 20261213；800×600 与 1280×720 `-Wide`（可见约 1066×600）；未 zh、1920×1080、HD on、全屏、高倍速长时完整关。
- 本席**未重跑** Core/golden/validate/selftest/capability/gates（沿用 R18 data/visual 的 fresh 记录，不冒充本席复测）；未重跑 R120ProgressZProbe、R139HealthOverlayProbe（R18 wide 历史 pixel oracle 不稳仍在，本席不宣称其双窗绿）、R159、R127 等其它旧探针。R45/R50 只跑 4:3；R131/R134/R141Fog/R141Audio 均为双窗。
- 未跑全 50 关 / 全角色×全互动矩阵 / 完整 E2E / 高倍速长跑；未跑原版 exe 或反编译 [O]；音频只到 CueLog/播放状态层。
- 历史上 `Intro10Scene` 的 31/1 旧红未在本席复测且不属本席结论；R139 wide 的旧 flake 继续由 lead/visual 决定。

## 5. 判定

**本席第十九轮机制/音频范围：PASS（已跑范围未发现新 product FAIL）。** R17-M01（Plantern lantern_shine AboveFog594 高于 Fog593、低于 TopUi595）与 R17-M02（CursorPreview=TopParticle591、preview 早兄弟）的 Round40 修复经 fresh 双窗复核成立；Powie=591、Fog=593、AboveFog=594、TopUi=595 主链/边界及 12 个绝对 z 数据字段无新的可达偏差；音频探针 R141Audio/R45/R50 全绿。发布前仍需 lead 汇总其它席位和 §4 的所有未验项，本报告不能替代全量发布门禁。

## 6. 证据索引（相对 `D:/all/项目/DSH工作区`，除注明外）

- 受审快照：`D:/all/项目/PVZGodotZP` HEAD `3d1f5603bb903f20c0775ea1eaa6a4e773cdcd95`；`git diff --stat 50b68b5..HEAD -- src tests tools assets_local project.godot` 空；`git log --oneline 50b68b5..HEAD` = `3d1f560 docs(r141): eighteenth review — all seats no new FAIL...`。
- fresh 日志：`runs/r19m_164_43/run.log`、`runs/r19m_164_169/run.log`、`runs/r19m_131_43/run.log`、`runs/r19m_131_169/run.log`、`runs/r19m_134b_43/run.log`、`runs/r19m_134b_169/run.log`、`runs/r19m_fog141_43/run.log`、`runs/r19m_fog141_169/run.log`、`runs/r19m_audio141_43/run.log`、`runs/r19m_audio141_169/run.log`、`runs/r19m_r45_43/run.log`、`runs/r19m_r50_43/run.log`。
- 批量脚本：`work/r19mech/run-probes.ps1`、`work/r19mech/specs1.txt`、`specs2.txt`、`specs3.txt`；z 字段扫描脚本 `work/r19mech-zscan.js`。
- 源码锚点：[S] `work/pvz_research/_src/PvZ-Portable/src/Lawn/Plant.cpp:413-426`、`Lawn/GameObject.cpp:26-37`、`Lawn/CursorObject.cpp:228-237`、`Lawn/Board.cpp:6043-6053`、`ConstEnums.h:976-994`；[D] `src/Level/LevelLayerZ.cs:52-66`、`src/Presentation/Actors/Actor.cs:772,801,825-831`、`src/Presentation/Actors/ExplosionFx.cs:25,30,38-39`、`src/Level/LevelScene.cs:659,671,797,876`、`src/Level/LevelScene.Fog.cs:38`、`src/Level/LevelScene.Stormy.cs:47`、`src/Core/RowBandZ.cs:21-70`、`src/Actors/World4Actors.cs:248,266,268`、`src/Actors/RowAreaAttackComponent.cs:68,80,152`、`src/Presentation/Actors/PlantZombieActors.cs:993`、`src/Presentation/Combat/ProjectileParticleLayer.cs:160`、`src/Presentation/Actors/ExplosionFx.cs:30`、`src/Level/LevelRuntime.Modes.cs:453-456`。
