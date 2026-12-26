# W5 紫卡九植物（P41..P49）独立视觉验收 — R151

> 验收对象：`D:/all/项目/PVZGodotZP`，基线 HEAD **043f4e3db31102b052e2456a73dfd659f79cda94**（本席开始验收时 tracked 树干净；本席仅新增本文件）。**收尾时（11:52–11:54）主仓 working tree 出现其它席/lead 的未提交改动，晚于本席全部 gate/截图，不在本报告 verdict 内**（见 §1 末注）。
> 本席只读产品/测试/data、未 commit；闸门在真仓跑，额外探针在仓外 scratch 副本（HEAD 全量拷贝 + `src/Dev/R151PurpleVisualProbe.cs/.tscn`，不含于主仓）。全部本轮日志、截图在 `D:/all/项目/DSH工作区/work/w5-research/r151-purple-visual/`。
> 参考源：`D:/all/项目/DSH工作区/work/pvz_research/_src/PvZ-Portable/src`。作者报告只当待核清单，不作通过证据。

## 结论：**FAIL**（还原/可见性缺陷，非仅 polish）

已由本席自己复跑/截图确认的 FAIL：
- **V-F1｜阻断｜Imitater 变形后的 washed-out 滤镜没有上屏。** 材质对象存在、uniform=1.8/0.2，但挂在未激活的 per-track 图层上；实际单遍绘制用的是 `Material=null` 的 ReanimPlayer。两株 Peashooter 并排截图几乎同色同饱和；诊断 `layersActive=False playerMaterial=null`。详见下 V-F1。
- **V-F2｜高｜WINTER_MELON 与 COB_CANNON 的种子包插图越出 50×70 卡框并压住邻卡/价签。** chooser 与种子栏、800×600 与 1280×720 均可见（V-F2）。
- **V-F3｜中高｜Cob READY 闪烁与源不符：整株全轨变暗且明暗相位反相。** 原版只对 `CobCannon_cob` 单轨 `GetFlashingColor`，phase 0 最亮/中点最暗；本仓对整 player 做反向三角波（V-F3）。
- **V-F4｜中｜BlastMark/PopcornSplash/WinterMelonImpact/ImitaterMorph 的渲染层级未按源。** 尤其 BlastMark 源为 GROUND（应在角色之下），本仓放到了行内 particle 槽（在角色之上）。见 V-F4。
- **V-F5｜中｜Imitater 的卡面目标插画、手拿 ghost/格内 preview 没有 washed-out；另自造紫色方块徽标（原版 Imitater 只有灰 cel0+目标图+目标价）。** 见 V-F5。

未验证（不冒充通过）：Spikerock `bigspike2/3` 隐藏的像素级证据（现有截图完全被 Gargantuar 挡住）；BlastMark 单独像素隔离；逐帧动画/眨眼/less-washed targets；除 Peashooter 外的 Imitater 目标。详见末节。

## 1. 独立门禁（真仓 HEAD 043f4e3 实跑）

| 项 | 结果 | 证据 |
| --- | --- | --- |
| `dotnet build PVZGodotZP.sln -c Debug --nologo` | **0 warnings / 0 errors** | [build.log](<D:/all/项目/DSH工作区/work/w5-research/r151-purple-visual/build.log>) #L7-L9；进程返回 BUILD_EXIT=0 |
| `dotnet test tests/PVZGodotZP.Core.Tests ... --no-build` | **通过 2060 / 失败 0 / 跳过 0** | [core-full.log](<D:/all/项目/DSH工作区/work/w5-research/r151-purple-visual/core-full.log>) #L4；CORE_EXIT=0 |
| `--validate-data`（headless，独立 APPDATA） | **exit 0**；`LEVELS OK levels=50 plants=49 zombies=33 actors=82 projectiles=16 almanacPlants=49 cards=50 crossIssues=0` | [validate.log](<D:/all/项目/DSH工作区/work/w5-research/r151-purple-visual/validate.log>) #L11 |

**基线保护说明**：本席开跑 gate、真窗探针与 scratch 复测时 HEAD=043f4e3 且 tracked 树干净（git status 只有 peer 的独立报告）；以上 build/core/validate 与全部截图/日志都是对 043f4e3（及同对象的仓外拷贝）生成。约 11:52–11:54 收尾期间主仓 working tree 被其它席/lead 写入 16 个 tracked 文件改动 + 新增 `src/Core/FilterEffectLumSat.cs`、`ReanimTimedEvent.cs`（从文件名看是对本席/其它席发现项的在途修复）；文件 mtime 11:52:23–11:54:18 晚于本席的 gate 与截图。本席未改这些 production/test/data、未 commit，也未对修复后的树重跑；**报告结论/行号/日志只对基线 043f4e3 成立**。收尾 `git status --short`：上述 16 个 M、2 个新 Core 文件、3 份 `docs/INDEPENDENT_PURPLE_*_R151.md`（DATA/MECH/VISUAL）。

## 2. 真窗（Windows/OpenGL，非 headless）复跑

命令从真仓以 `--path <repo> -- --scene=res://src/Dev/<Probe>.tscn --out=<...> --width=<800|1280>` 启动，APPDATA/LOCALAPPDATA/TEMP 指向本轮 iso。探针用 `DisplayServer.WindowSetSize(1280,720)` 设真窗；抓图取 `GetViewport().GetTexture().GetImage().SavePng`。日志 `WIDESCREEN attach`（各 gap 日志 L16）：800 为 `visible=(800,600)`，1280 为 `position=(133,0) size=(800,600) visible=(1066,600)`（16:9 画布）。截图尺寸经 PIL 核验：800×600 44 张、1280×720 38 张（含裁剪）。`PERF` L9 的 `window=(800,600)` 是 resize 前启动值，不作为 1280 证据。

| Probe | 800×600 | 1280×720 | 说明 |
| --- | --- | --- | --- |
| R150GapProbe | **7 PASS / 0 FAIL** ([日志](<D:/all/项目/DSH工作区/work/w5-research/r151-purple-visual/gap-800.log>) L444) | **7/0** ([日志](<D:/all/项目/DSH工作区/work/w5-research/r151-purple-visual/gap-1280.log>) L444) | chooser 9、bank 价/图、ghost、Cob pulse、cob_launch |
| R149ImitaterProbe | **14/0** ([日志](<D:/all/项目/DSH工作区/work/w5-research/r151-purple-visual/i-800.log>) L239) | **14/0** ([日志](<D:/all/项目/DSH工作区/work/w5-research/r151-purple-visual/i-1280.log>) L238) | dialog/bank/morph/价格/滤镜 uniform |
| R148CobProbe | **20/0** ([日志](<D:/all/项目/DSH工作区/work/w5-research/r151-purple-visual/cob-800.log>) L258) | **20/0** ([日志](<D:/all/项目/DSH工作区/work/w5-research/r151-purple-visual/cob-1280.log>) L257) | 四态动画、目标准星、爆炸 |
| R146P1Probe | **12/0** ([日志](<D:/all/项目/DSH工作区/work/w5-research/r151-purple-visual/p1-800.log>) L455) | **12/0** ([日志](<D:/all/项目/DSH工作区/work/w5-research/r151-purple-visual/p1-1280.log>) L454) | 5株放置、Twin双sun、Gatling四发、Winter chill、Gloom 4burst、Spikerock |
| R147P2Probe | **13/0** ([日志](<D:/all/项目/DSH工作区/work/w5-research/r151-purple-visual/p2-800.log>) L445) | **13/0** ([日志](<D:/all/项目/DSH工作区/work/w5-research/r151-purple-visual/p2-1280.log>) L445) | Cattail/GoldMagnet |
| R147SpikerockProbe | **5/0** ([日志](<D:/all/项目/DSH工作区/work/w5-research/r151-purple-visual/sr-800.log>)) | **5/0** ([日志](<D:/all/项目/DSH工作区/work/w5-research/r151-purple-visual/sr-1280.log>) L220) | Garg smash、hidden 集合 |
| **R151PurpleVisualProbe（本席 scratch）** | **20/0** ([日志](<D:/all/项目/DSH工作区/work/w5-research/r151-purple-visual/r151-800.log>) L467) | **20/0** ([日志](<D:/all/项目/DSH工作区/work/w5-research/r151-purple-visual/r151-1280.log>) L467) | 9卡 valid ghost+preview、invalid 隐藏 preview、滤镜像素对照 |

所有真窗 run 退出码 0，stdout 无 `not found`/`missing`/`ERROR`/`Exception`/`particle system` 之类；stderr 只有既有 `FinalWave`/`Rake`/`Z`/`Coin_silver`/`Coin_gold`/`Diamond` 的 `no animations found, adding anim_all` 警告（不是 9 株新增）。复跑截图与作者 R150 同场景 SHA256 完全一致（例如 `chooser_all9.png`=8b6dd3f8…、`bank_purple_A/B.png`、`ghost_Cob_Cannon.png` 等），所以缺陷也能在作者自己的证据图上看到。

## 3. 逐项结论（题面逐条）

### 3.1 chooser 卡面 / HD 清晰度 / 紫卡颜色 / Imitater 灰 cel0

- **PASS｜9 紫卡都出现在 chooser。** 8 张高级卡 GATLING_PEA/TWIN_SUNFLOWER/GLOOM_SHROOM/CATTAIL/WINTER_MELON/GOLD_MAGNET/SPIKEROCK/COB_CANNON 在末行，Imitater 按钮在右下。见本席 800/1280 `gap-800/chooser_all9.png`、`gap-1280/chooser_all9.png`；`gap-800.log` L186 PASS。
- **PASS｜紫卡底色：** 8 张高级卡的 `packetBackgroundCel=1`，截图为紫色渐变底（与普通绿卡2、Imitater 0 区分）。`plants.json -> packetBackgroundCel`（[RuntimeSeedPacket.cs](<D:/all/项目/PVZGodotZP/src/Level/RuntimeSeedPacket.cs>) L98-L101、L456-L461；[SeedPacketLayout.cs](<D:/all/项目/PVZGodotZP/src/Core/SeedPacketLayout.cs>) L17-L28）。
- **PASS｜HD 清晰度（基础）：** 9 株缓存帧日志均 `hd=240x240`，2x 源渲染后线性落入原 60×60 布局；紫/灰底由 100×140 `SeedPacket_Larger` 派生 mip（不是低清 seeds 放大）。见 `gap-800.log` L383-L397（GatlingPea…CobCannon）与 `i-800.log` L169-L183。目检 800/1280 卡面字形/边缘清晰、无旧 1x 糊图（未做与原版截图逐像素对照）。**注意：下面 V-F2 是布局尺码错误，不是清晰度问题。**
- **PASS｜Imitater 灰 cel0：** dialog 的 40 张目标卡及 bank/HUD 的 Imitater 卡都用 cel0 灰底（实测为浅灰/淡紫灰），目标图+目标价；`chooser` 里 Imitater 仍是原 `ImitaterSeed.png` 按钮（灰色黄瓜脸），不是紫底包。
- **FAIL｜V-F2 卡面尺寸越框**（WinterMelon、CobCannon）。
- **FAIL｜V-F5 Imitater 卡面目标图未 washed-out、紫方块为自造**；对话框为自绘简化（原版 LawnDialog 材质按钮/OK-NO/tooltip/HasSeedType 精确过滤未复现，作者已自认）。

### 3.2 种子栏 / HUD 动态价与目标图 / 手拿 ghost / preview / valid·invalid cell

- **PASS｜种子栏显示 9 张 + 动态费用。** SceneA bank：`GATLING_PEA:250,TWIN_SUNFLOWER:150,GLOOM_SHROOM:150,CATTAIL:225,WINTER_MELON:200,GOLD_MAGNET:50`；SceneB：`SPIKEROCK 125, COB_CANNON 500, IMITATER(target PEASHOOTER) 100`。`gap-800.log` L215、L426；截图 `gap-800/bank_purple_A.png`, `bank_purple_B.png` 与 1280 同名。价目与源 Plant::GetCost 一致（Imitater 取 target 价）。
- **PASS｜HUD Imitater 用 target 图与 target 价。** `imitater_bank_target.png` 与 `imitater_dialog.png`（800/1280）中 Imitater 卡见 Peashooter 图、价 100、底色灰 cel0；R149 probe `cost=100/100 rec=750/750`。HUD 费用实时从 `BattleCardState.Cost` 读（[LevelScene.cs](<D:/all/项目/PVZGodotZP/src/Level/LevelScene.cs>) L6821-L6834）。**但** target 图未 washed、另加紫方块（V-F5）；WinterMelon/Cob 的 bank 图仍越框（V-F2）。
- **PASS（本席独立真窗）｜全部 9 紫卡的手拿 ghost 与合法格内半透明 preview 确实画出来了。** scratch 探针在设置持久 `_demoPointer` 后等 3 帧再截图：GATLING/TWIN/GLOOM/CATTAIL/WINTER/GOLD/SPIKEROCK/COB 的 ghost 与 preview 的 `ReanimPlayer.Definition.Name` 均为本体，IMITATER(target Peashooter) 两者均为 `PeaShooterSingle`；`r151-800.log` 前 20 条 PASS。图：`r151-800/ghost_<CARD>.png`、`r151-1280/...`。
- **PASS（本席独立真窗）｜invalid cell：ghost 仍在、格内 preview 隐藏。** 9 张逐张：空地上用升级卡、Cattail 点陆地(4,1)、Cob 点右侧 Kernel(3,4)、Imitater(PeaShooter) 点水格(4,2) 均 `ghost=True preview=False`（`r151-800.log` 每条 invalid PASS；`invalid_CATTAIL.png`/`invalid_WINTER_MELON.png`/`invalid_COB_CANNON.png`/`invalid_IMITATER.png`）。
- **证据缺陷（非产品）｜作者 R150 的 ghost 截图无效。** R150GapProbe 只调用 `UpdatePlantCursorPreview(forcedMouse)` 后等 2 帧截图，没设 `_demoPointer`；而 [LevelScene.cs](<D:/all/项目/PVZGodotZP/src/Level/LevelScene.cs>) L3047 的 `_Process` 每帧都会用真实鼠标重算（L2510 取 `forcedMouse ?? _demoPointer ?? GetLocalMousePosition()`）。我的复跑 `gap-800/ghost_Cob_Cannon.png` 和 `ghost_Imitater_Peashooter.png` 画面里**根本没有 ghost**（与作者图字节相同）。所以作者报告把这两张当“ghost 视觉验收”不成立；状态同步断言通过才是真。用 `_demoPointer` 重拍后（r151-800/1280）PASS。

### 3.3 本体 reanim / 贴图 / 阴影 / 高度 / 层级（9 株）

共同：9 株的 startup_slice `reanim/json/<Name>.json` 与 pipeline 原始件 SHA256 **逐一相同**（GatlingPea/TwinSunFlower/GloomShroom/Cattail/WinterMelon/GoldMagnet/SpikeRock/CobCannon/Imitater），`unresolvedImages=[]`；探针日志显示 `REANIM loaded` 的 fps/frames/tracks/anims 与抽取一致（如 `GloomShroom fps=12 frames=71 tracks=21 anims=5`、`CobCannon fps=12 frames=100 tracks=20 anims=6`、`Imitater fps=48 frames=84 tracks=12 anims=4`；准确值见 `gap-800.log` 与 `i-800.log`）。无缺图/缺轨告警。以下“世界内”均来自本轮真窗截图。

| 植物 | 世界内贴图/动画（目检） | 阴影数据 vs 源 | 判定 |
| --- | --- | --- | --- |
| P41 GATLING_PEA | `A_upgrades_planted.png`/`A_gatling_winter.png` 可见四管豌豆 idle/射击；数据 muzzle/attachment 用 anim_idle（源 Plant.cpp:3673-3691 缺 anim_stem 回退名一致） | (-3,51) scale1 ✓（源 3822-3824） | **PASS** |
| P42 TWIN_SUNFLOWER | 双头 idle + `A_twin_two_suns.png` 双25 sun + 两次 sun 产出 PASS | (-3,51) scale1 ✓ | **PASS** |
| P43 GLOOM_SHROOM | idle 紫菇+`B_gloom_cloud_burst.png`四burst紫云可见；4×20 3行命中 PASS | (-3,47) scale1.3 ✓（源 3862-3866） | **PASS** |
| P44 CATTAIL | 池面 idle、`A_cattail_homing.png`红色 spike 跨行追踪可见；升级替换 LilyPad PASS | **无影正确**（源 3814） | **PASS** |
| P45 WINTER_MELON | idle/射击蓝冰瓜+`A_gatling_winter.png`命中蓝红冰晶+chill 可见 | (-3,47) scale1 ✓（源 3867-3870；数据正确；`actors.json` evidence 文字误写“1.3”仅注释错，不影响渲染） | **世界内 PASS；卡面 FAIL（V-F2）** |
| P46 GOLD_MAGNET | idle 磁铁 + attract/吸金 `B_goldmagnet_attract.png`/`_coins.png` 可见；三枚 item 图/信用 PASS | (-3,51) scale1 ✓ | **PASS** |
| P47 SPIKEROCK | idle、攻击/白刺可见（`B_gloom_spikerock_planted.png`/`spikerock_hidden_hp300.png`）；高度21 + row5 18/7 与源 3631-3667 一致 | **无影正确**（源 3813-3814） | **世界内 PASS；hidden tracks 未视觉证实** |
| P48 COB_CANNON | 四态 `anim_unarmed_idle→anim_charge→anim_idle→anim_shooting` 真窗日志/截图 PASS；目标准星可见；无影正确（源 3813） | **无影正确** | **部分：卡面越框 FAIL、READY 闪 FAIL** |
| P49 IMITATER | `imitater_morphing.png`灰色黄瓜+`anim_explode`；320tick 后变 Peashooter copy；world copy无滤镜（V-F1） | 初始默认(-3,51) ✓；变形后应取目标影（未逐像素） | **FAIL（V-F1/V-F5）** |

补充：P43/P42 的 blink 轨道映射（Gloom anim_face 5f；Twin anim_face/anim_face2 5f/4f）数据与源 Plant.cpp 2952-2964一致并已由 Core 覆盖，但本轮没截到眨眼帧；逐帧动画未作完整原版对照。

### 3.4 Particles（5 套新增）

| 系统 | 画面/事件证据 | 判定 |
| --- | --- | --- |
| **GloomCloud** | `p1-800/B_gloom_cloud_burst.png`（及 1280）中 Gloom 周围四簇紫色蘑菇云可见；`actors.json cloudParticle=gloomcloud`；`p1-800.log` L450 等；无 not-found | **PASS（可见）** |
| **WinterMelonImpact** | `p1-800/A_gatling_winter.png`（及 1280）死亡/受伤僵尸周围蓝色冰片+红色碎块可见（放大 `crops/winter_impact_800_x2.png`）；无 not-found | **可见 PASS；层级见 V-F4** |
| **BlastMark** | `cob-800/cob_exploded.png` 只有巨量 Popcorn 覆盖；**没有单独隔离的 BlastMark 像素验收**（作者自认）；且层级错了（V-F4） | **FAIL（层级）/未目视确认** |
| **PopcornSplash** | `cob-800/cob_exploded.png`（1280 同）大量爆米花可见 + 焦黑僵尸；完整可见 | **PASS（可见）；层级见 V-F4** |
| **ImitaterMorph** | `i-800/imitater_morphed_peashooter.png` 变形瞬间大片白色卷云（1280 同）；`imitater_morphing.png` 尚无云（t=60<80 事件点）符合时序 | **可见 PASS；层级见 V-F4** |

### 3.5 Cob READY pulse / cob_launch audio / Imitater washed-out

- **FAIL｜Cob READY 闪烁（V-F3，详见下）。** R150 probe 只证 `Tint.R` 在 80 tick 内出现 ≥3 个值（`gap-800.log` L439），证明“有变化”，不能证明还原。
- **PASS｜cob_launch 音频注册与实际 cue。** `gap-800.log` L443：`cob_launch ... picked=True fired=True newCues=1`；1280 同；`FoleyCueTable.CobLaunch=76`、pitch10、`AudioDirector` 有映射、`coblaunch.ogg` 存在（作者改动的 Core 测试亦覆盖）。**未做扬声器实录/听感。**
- **FAIL｜Imitater washed-out（V-F1，详见下）。** R149 probe 的 PASS 行只读 `ReanimPlayer.ImitaterFilterMaterial` 对象与 uniform（`i-800.log` L235），没验证它是否参与实际 draw。

## 4. 已确认缺陷详证

### V-F1｜阻断｜Imitater 变形后的 washed-out 滤镜没上屏

**源**：`Plant.cpp` L4412-L4433 变形后的 body/head/extra 都设 `mFilterEffect=FILTER_EFFECT_WASHED_OUT`（HYPNOSHROOM/SQUASH/POTATOMINE/GARLIC/LILYPAD 用 LESS）；`FilterEffect.cpp` L109-L141 是逐像素 HSL：`s*=sat; l*=lum; HSL_to_RGB`（1.8/0.2；less 1.2/0.3）。

**本仓实现断点**：
- [ReanimPlayer.cs](<D:/all/项目/PVZGodotZP/src/Presentation/Reanim/ReanimPlayer.cs>) L95-L98 shader 是 `mix(vec3(lum),COLOR.rgb,sat_mul)*lum_mul`（本身就不是源版 HSL，而是近似）；
- L1099-L1108 `ApplyImitaterWashedOutFilter` 只把 `_imitaterFilterMaterial` 赋给 `_trackLayers[i].Material`，**没有赋给 player 自己的 `Material`**；
- L1261-L1265 `SyncAdditivePass()` 在没有 additive/clip-exempt/inline 附件时调用 `SetTrackLayersActive(false)`；L1718-L1722 `_Draw()` 只在 `_layersActive && _trackLayers.Count>0` 时跳过，否则 **ReanimPlayer 本体** 走单遍 `DrawTrackOn(this,...)`（这时 `this.Material==null`）。
- `ApplyImitaterCopyFilter` 每帧调用也无济于事（[PlantZombieActors.R149Imitater.cs](<D:/all/项目/PVZGodotZP/src/Presentation/Actors/PlantZombieActors.R149Imitater.cs>) L43-L56）。

**本席独立诊断（800 与 1280 同一行）**：`R151V FILTERDIAG copy=True layersActive=False layerCount=26 playerMaterial=null filterMaterial=True layer0Material=ReanimTrackLayer` —— [r151-800.log](<D:/all/项目/DSH工作区/work/w5-research/r151-purple-visual/r151-800.log>) L464、[r151-1280.log](<D:/all/项目/DSH工作区/work/w5-research/r151-purple-visual/r151-1280.log>) L464。材质对象在，但不在正在画的 CanvasItem 上。

**像素**（`r151-800/imitater_filter_after.png`）：同场景 row1 col4=普通 Peashooter(x=360)、col5=Imitater 变来的 copy(x=440)，320tick 完成 morph 后再等 260tick 让 morph 云散尽。放大图 `crops/imitater_compare_800_x3.png` 两株均饱和鲜绿；整框 HSV 平均：普通 sat 0.934/val 0.703，copy sat 0.907/val 0.666；选中像素均 luma 114.66 vs 117.12（几乎相同，甚至 copy 略暗）。若 shader 生效，普通株某像素 `[1,210,21]` 应变为约 `[181,255,188]` 的淡薄荷（公式算得），实际 copy 同位 `[2,174,10]`。故不是“肉眼没看出来”，是**没有应用**。

**影响**：用户点名要求用户可见的 Imitater washed-out 还原；此为视觉唯一识别特征，R149/R150 的 `uniform=1.8/0.2` PASS 是假阳性（对象未参与渲染）。需把材质挂到单遍 player draw 实际路径（或强制走活跃图层并正确合成），并考虑改成源版 HSL。

### V-F2｜高｜WINTER_MELON / COB_CANNON 种子包图过大，越框压邻卡

**可见**（我复跑；作者原图同 SHA）：
- 800 `gap-800/chooser_all9.png`、1280 `gap-1280/chooser_all9.png`：底行 WINTER_MELON(200) 的蓝色冰帽冲出 50×70 紫卡顶边，压到上一行卡片价签区域；COB_CANNON 卡靠 chooser 右侧也被截/挤；
- 800 `gap-800/bank_purple_A.png` / 1280 同：种子栏第5张 WINTER_MELON 的冰帽越过卡头并侵入左邻 Cattail 卡右缘；
- 800 `gap-800/bank_purple_B.png` / 1280 同：COB_CANNON(500) 的玉米炮车+轮子巨大，向左盖住 SPIKEROCK(125) 卡右侧和其价签。放大 `crops/bankA800_x2.png`、`crops/bankB800_x2.png`、`crops/chooser1280_bottomrow_x2.png`。

**根因（读码）**：`cards.json` 的 actorCardArt 里 `COB_CANNON`（L124-L130）与 `WINTER_MELON`（L164-L170）只有 `sheetTexture/sheetColumn/sheetMaxScale`，**没有像 Twin(.9,2,6) 那样填 scaleX/Y、offsetX/Y**（MELON_PULT L156-L162 同样缺，P40 非九卡）。原版 >1x 布局要求 COB `.26/(6,22)`、WINTER `.35/(18,19)`（PvZ-Portable SeedPacket.cpp L345-L349、L413-L418）。本仓 [RuntimeSeedPacket.cs](<D:/all/项目/PVZGodotZP/src/Level/RuntimeSeedPacket.cs>) L511-L531 只要 `TryGetCardArt` 有 reanim 就优先画 2x `HighResolutionFrame`，不走 `packet_plants` sheet；L393 `hasAuthoredLayout = ... || identity.HasSheetArt` 因这两个条目有 sheet 信息即为 true，L396+ 的 `CardArtFit` 安全兜底不启用 → 用默认 `.5/(5,9)` 画 120×120 cache。结果图被 1x 默认尺码放大。MELON_PULT 同病（非9紫卡，不计入本席9卡结论但同根须修）。

### V-F3｜中高｜Cob READY 闪烁还原错误

- **源** `Plant.cpp` L1692-L1696：只在 READY 取 `CobCannon_cob` 单轨，`aCobTrack->mTrackColor = GetFlashingColor(mBoard->mMainCounter,75)`。`PvzpCommon.cpp` L973-L981：`aGrayness=clamp(200*abs(37-counter%75)/37+55,0,255)` → **counter%75=0 时 255（最亮白），≈37 时 55（最暗）**。`CobCannon.json` 有 20 条轨道（车轮/backwheels/log/fuse/husk/...），cob 只是其中一条。
- **本仓** [PlantZombieActors.R148Cob.cs](<D:/all/项目/PVZGodotZP/src/Presentation/Actors/PlantZombieActors.R148Cob.cs>) L41-L48：`brightness=0.55+0.45*wave`，`wave` 在 phase0=0、phase37=1（**相位反转**）；对整个 `body.SetColorOverride(Tint)`（[ReanimPlayer.cs](<D:/all/项目/PVZGodotZP/src/Presentation/Reanim/ReanimPlayer.cs>) L1005-L1011 写 `Tint`，L881-883 对除 shield 外所有轨用 `Tint`）→ **整株/所有轨道一起变暗**，不只 `CobCannon_cob`。
- 现有 probe 断言 `colors=[0.55,0.56,...,0.67]`（`gap-800.log` L439）只证明“有变色”；实测颜色循环与源**反相**且范围应用对象错（全株）；属可见的还原错误。

### V-F4｜中｜新粒子渲染层级与源不符

| 粒子 | 源 | 本仓 | 结论 |
| --- | --- | --- | --- |
| BlastMark | `Projectile.cpp` L859-L860：`MakeRenderOrder(RENDER_LAYER_GROUND, mCobTargetRow, 2)`（GROUND 200000 族，**在植物/僵尸之下**） | [LevelRuntime.Update.cs](<D:/all/项目/PVZGodotZP/src/Level/LevelRuntime.Update.cs>) L501：`RowBandZ.Particle(TargetRow)`（=row*100+70，在行内角色之上） | **层级错**；会盖在同排 plant/zombie 上而不是地面焦痕。`cob_exploded.png` 被 Popcorn 覆盖，未隔离目检。 |
| PopcornSplash | 同 L861：`mRenderOrder+1`（impact 时 projectile 行带 =305000+row*10000+1，即本项目压缩后的 `RowBandZ.Projectile(row)+1`=51） | L502：`RowBandZ.Particle(TargetRow)+1`（71） | 层级偏高（越过 mower/其它 particle 槽），数值不等 |
| WinterMelonImpact | `Projectile.cpp` L854-L855：`aLastPos+(30,30)`，`mRenderOrder+1`（应同 projectile 行带+1=51） | [LevelRuntime.Particles.cs](<D:/all/项目/PVZGodotZP/src/Level/LevelRuntime.Particles.cs>) L292-L296 与 L321-L325：`RowBandZ.Particle(row)+1`（71） | 位置/坐标对，层级偏高 |
| ImitaterMorph | `Plant.cpp` L4450-L4452：`AddPvzpParticle(..., RENDER_LAYER_TOP, ...)`（400000 顶层，应在所有行带上） | [ImitaterComponent.cs](<D:/all/项目/PVZGodotZP/src/Actors/ImitaterComponent.cs>) L79：`RowBandZ.Particle(actor.Row)`（70） | 源应 TOP，现仅行内 particle；会被后续行/前景盖住 |

这些在压缩 row-band 体系里应分别映射到 GROUND 下置槽/Projectile(row)+1/TOP 槽；当前代码未等价，归类“层级错误”。本席没有为每条做像素级遮挡实验（只有代码层证据 + Gloom/Winter/Popcorn 可见的截图）。

### V-F5｜中｜Imitater 卡面/ghost 目标图未 washed-out，自造紫方块非原版

- **源**：`SeedPacket.cpp` L214-L226 在 `SeedPacketDrawSeed` 里对 IMITATER+target 先 `FilterEffectGetImage(...,WASHED_OUT/LESS)` 再画插画（1x 特殊 packet_plants 路径也一样）；`Plant::DrawSeedType` L4110-L4116 设 `VARIATION_IMITATER`（让 reanim cache 使用 Imitater 变体）；`CursorObject.cpp` L204 对 cursor 也 `DrawSeedType(mType,mImitaterType,...,VARIATION_NORMAL)`（mType=IMITATER → 同样送 IMITATER variation）。
- **本仓** `RuntimeSeedPacket.DrawCore` 对 Imitater 只换 `artIdentity=imitationTarget` 换目标图/目标价，**无 FilterEffect**；`UpdatePlantCursorPreview`（LevelScene.cs L2478-L2485）直接把 seedId/actorId 换成 target，对 ghost/preview 也无滤镜。截图 `imitater_bank_target.png`（800/1280）的 Peashooter 与旁边普通卡同鲜绿；`r151-800/ghost_IMITATER.png` 的 ghost/preview 是饱和绿 Peashooter（不是 washed）。
- **自造紫方块**：`RuntimeSeedPacket.cs` L326-L333 在 IMITATER 卡 (origin+2,2) 画 10×10 紫色实心方块+浅紫描边。PvZ-Portable 的 `DrawSeedPacket` 无这个徽标；Imitater 的辨识是灰 cel0 底 + washed 目标图 + 目标价。灰 cel0 本身 PASS；但此徽标是新增的非原版视觉，应删或明确为产品自定 UI（用户要求还原原版时不接受冒充）。
- 对话框为自绘矩形+黄字标题（LevelScene.SeedChooser.cs L1605-L1627），无原版 LawnDialog 按钮/图片材质、OK-NO、tooltip warnings、HasSeedType 等（作者 R149/R150 自认；本轮目检确实如此）。不在九卡核心视觉里另立阻断，但属未还原。

## 5. 未验证缺口 / 不计产品失败项

- **Spikerock hidden tracks 像素未验证。** `sr-1280/spikerock_hidden_hp300.png` 与 `..._hp150.png`：Gargantuar 整个站在 Spikerock 正中，把刺全部遮住，肉眼完全看不到 bigspike3/2 有没有被隐藏；只有 probe 的 hidden 集合（`hp=300 hidden=[bigspike3]`、`hp=150 hidden=[bigspike3,bigspike2]`）与 `sr-1280.log` PASS。不能把这两张截图算作“视觉通过”。
- **BlastMark 未单独目检**（`cob_exploded.png` 被 Popcorn 覆盖）；只能由代码判层级错。
- **逐帧动画/眨眼未全量对照**：未截 Blink 的 anim_blink / Twin anim_blink2；Cattail 双发/射击帧、Gatling 四发帧只看状态日志与结果帧截图；未做 pixel-diff。高度（Cattail 浮动/Spikerock row5）数据与源一致，未逐像素测量。
- **Imitater 只测 target=PEASHOOTER**：其余 0..39 targets、LESS_WASHED 的 HYPNOSHROOM/SQUASH/POTATOMINE/GARLIC/LILYPAD 未跑；mid-morph 存档回放/重选历史 target/南瓜睡莲层叠（作者列缺）本席未复验。
- **声音**只验证 `cob_launch` cue 计数=1（+样件/映射文件存在），没有实际扬声器录音/听感；未跑其它新植物全部音效。
- **“HD 清晰度”**：只证 log `hd=240x240`、紫灰底 2x 派生 mip 与目检不糊；没有原始游戏 1280 截图的像素级锐度比对。
- **未做完整自然整场游玩/录屏**；所有图是 LevelScene 真窗 + 探针 tick 驱动的定格。1280 的 38 张未逐张放大目检（进行了关键图/同源探针和尺寸核验）。
- 附：`actors.json` 中 P45 WINTER_MELON 的 `shadow.evidence` 抄了 `base scale=1.3` 文字但 `scaleX=1` 正确（源 3867-3870 无1.3）；仅说明文字错误，不是渲染缺陷。
- 附：作者 R149 报告写 `Imitater.json fps12`，实际 `format.fps=48`（`i-800.log` `REANIM loaded Imitater fps=48 frames=84 tracks=12 anims=4`）。本仓以 `explodeRateFps/baseFps` 换算，实际动画速率仍为 26 帧/秒，未发现由此造成的可见错误；只是报告文字不实。

## 6. 主要证据位置

- 门禁：`build.log`、`core-full.log`、`validate.log`（本证据根目录）。
- 真窗探针日志/截图：`gap-800`/`gap-1280`、`i-800`/`i-1280`、`cob-800`/`cob-1280`、`p1-800`/`p1-1280`、`p2-800`/`p2-1280`、`sr-800`/`sr-1280`，及同名 `.log`。
- 本席独立：`r151-800/`、`r151-1280/`、`r151-800.log`/`r151-1280.log`；探针源在仓外 `scratchproj/src/Dev/R151PurpleVisualProbe.cs`；对比裁剪 `crops/chooser800_bottom_x2.png`、`crops/chooser1280_bottomrow_x2.png`、`crops/bankA800_x2.png`、`crops/bankB800_x2.png`、`crops/imitater_compare_800_x3.png`、`crops/winter_impact_800_x2.png`、`crops/r151_800_contact.png`。
- 关键源码证据：[RuntimeSeedPacket.cs](<D:/all/项目/PVZGodotZP/src/Level/RuntimeSeedPacket.cs>) L98-L101、L326-L333、L393、L456-L461、L511-L533、L606-L618；[ReanimPlayer.cs](<D:/all/项目/PVZGodotZP/src/Presentation/Reanim/ReanimPlayer.cs>) L95-L98、L1005-L1011、L1099-L1108、L1261-L1265、L1718-L1722；[PlantZombieActors.R148Cob.cs](<D:/all/项目/PVZGodotZP/src/Presentation/Actors/PlantZombieActors.R148Cob.cs>) L38-L53；[LevelRuntime.Update.cs](<D:/all/项目/PVZGodotZP/src/Level/LevelRuntime.Update.cs>) L500-L505；[LevelRuntime.Particles.cs](<D:/all/项目/PVZGodotZP/src/Level/LevelRuntime.Particles.cs>) L288-L333；[LevelScene.cs](<D:/all/项目/PVZGodotZP/src/Level/LevelScene.cs>) L2454-L2565、L3047、L6821-L6834；源 PvZ-Portable `Lawn/Plant.cpp` L1692-L1696、L3810-L3936、L4412-L4433；`Lawn/Projectile.cpp` L825-L865；`PvzpLib/FilterEffect.cpp` L109-L141；`PvzpLib/PvzpCommon.cpp` L973-L981；`Lawn/SeedPacket.cpp` L214-L226、L345-L349、L413-L418。