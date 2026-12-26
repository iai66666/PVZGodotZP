# 紫卡 P41..P49 数据席独立验收（R151）

> 只读独立验收。审计对象：`D:\all\项目\PVZGodotZP`，HEAD `043f4e3db31102b052e2456a73dfd659f79cda94`。本席未改产品/测试、未 commit；本报告是本席唯一新增文件。以下行号、哈希、门禁结果均绑定到审计时干净的 HEAD `043f4e3` 快照。原始参考：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable`（HEAD `d8be0dc0223d95e0758337a4bf2f091cc1441bfd`；与 `asset-pipeline/ref/PvZ-Portable` 同头）。
> 数据快照 SHA-256：actors `636ab274...b6705`、plants `e7795abb...6c7`、particles `7fa62e7e...c34`、cards `d766f8f1...5b4`。作者的五份实现报告只作待核对清单，以下数值均从代码、JSON、原始 C++/资源描述和本次运行结果重新取得。

## 0. 结论（先给阻断项）

**数据席结论：FAIL，不能按“49 株全部数据完成”签收。** 构建/全量 Core/validate 全绿是真的，但它们没有抓到下列确定的源差异：

1. **FAIL（高）— 新粒子图集列数被填成 1，4 个新系统的帧切分必然错误。** `particles.json:240-264` 把五张新图全部写成 `columns:1, rows:1`；其中 `WinterMelon_particles` 应为 9 列、`CobCannon_popcorn` 5 列、`ImitaterClouds` 2 列、`ImitaterPuffs` 8 列（`asset-pipeline/en/properties/resources.xml:148,184,258,259`）。渲染端按该列数算 cel 宽、把帧号 clamp 到 `columns-1`（`src/Presentation/Actors/ParticleEffectNode.cs:112-117,134-136`，`ParticleStateLayer.cs:49-54`），于是会把整条雪片当成一格画，并把动画帧永远压到帧 0；既是动画错误也是贴图裁切错误。
2. **FAIL（高）— COBBIG 的绘制缩放和地面阴影数据与源码不符。** 原始 `Projectile.cpp:985-988` 对 `PROJECTILE_COBBIG` 明确 `aScale=0.9f`，但 `actors.json:385` 写 `drawScale:1`，且 `CobBigProjectile.cs:591` 硬编码 `DrawScale => 1f`，data 也救不回来。原版 COBBIG 阴影是 `aScale=1, aStretch=3, aOffsetX+=57`（`Projectile.cpp:1132-1136,1151`），但 `actors.json:371-373` 照抄甜瓜的 `offsetX=3, offsetY=10, scale=1.6`，`CobBigProjectile.cs:612-618` 还只做统一缩放、不支持 x 三倍 stretch。尺寸与影子几何均错。
3. **FAIL（高）— Imitater“重选上次卡牌”丢 target。** 历史只存字符串 id（`LevelScene.SeedChooser.cs:1396-1415`）；运行时实际落盘的 `profile_B_800.json:76-83` 只有 `"IMITATER"`、没有任何 target 字段。重选时 `ChooserPickSeed` 对无 target 的 Imitater 直接 return（`SeedChooser.cs:773-775`），而 `LaunchChooserReselectPick` 仍给它 `launched++`（`:413-427`），结果是静默漏选/假报已发车，不是“可选可用”。
4. **FAIL（中，跨席确认项）— BlastMark/PopcornSplash 的层级与原版不一致。** 源 `Projectile.cpp:857-861` 把 BlastMark 发到 `MakeRenderOrder(RENDER_LAYER_GROUND, mCobTargetRow, 2)`（地面层，低于所有植物/僵尸），但当前 `LevelRuntime.Update.cs:500-502` 把 blastmark 发到 `RowBandZ.Particle(targetRow)`（行带 70，见 `RowBandZ.cs:54-64,86-90`，高于僵尸/投射物）。注释还写“ground row slot”，实际参数不是。请视觉/机械席用真窗截图像素复核影响；源差异已确定。
5. **FAIL（低，数据自证一致性）— 多条 evidence 仍是旧轮文本/错值。** `actors.json:5046` 仍写 P43 “DataOnly plant…not yet implemented”；`:5128` 写 GloomCloud pending / cloudParticle intentionally empty（实际 `:5108` 已是 `gloomcloud`）；`:5328` 写 WinterMelonImpact pending（实际已接）；`:5531` 写 Spikerock 隐藏轨 presentation pending（实际组件已有 hidden tracks）；`:5338` 写 P45 shadow “base scale=1.3”（实际同项 `scaleX/Y=1`，源 `Plant.cpp:3867-3869` 也是 1.0）；`:5702` 写 Imitater.json “fps12”（实际 `format.fps=48.0`，运行时用 baseFps 换算所以功能不等同出错，但证据句错误）。这些会误导读数据和后续审计。

**通过的主干：** 9 个 actor 的 status/组件/生命值/费用/冷却/基础动画区间/bodyRate/blink/阴影字段（值本身，除 COBBIG 外）与源可对上；所有 9 个 reanim JSON、114 个图片引用映射、3 个新投射物图片、两张阴影图在当前 `assets_local` 都存在；新粒子 system 的 sourceEntry SHA 和 emitter 参数与源提取逐项相同，6 张粒子贴图字节哈希等于源；CapabilityReport 49/49 current。完整逐条见下。

## 1. 本次实跑门禁（不是引用作者日志）

证据目录：`D:\all\项目\DSH工作区\work\w5-research\r151-purple-data`。

| 项 | 本次结果 | 日志/备注 |
|---|---|---|
| `dotnet build` | exit0；0 warning / 0 error；2.51s | `build.log`，编译三个目标 |
| `dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --no-build` | **通过 2060 / 失败 0 / 跳过 0 / 总 2060**，17s | `core-full.log` 末尾 |
| `Godot_v4.8-stable_mono_win64_console.exe --headless --path . -- --validate-data`（隔离 APPDATA/LOCALAPPDATA/TEMP + `PVZ_STARTUP_ASSET_ROOT`） | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=16 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `validate.log:11`，`validate.err` 0 字节 |
| `dotnet run --project tools\capabilities\CapabilityReport.csproj -- --check` | exit0，`capability report is current (docs/CURRENT_CAPABILITIES.md + .json).` | `capabilities-check.log`；只证明生成物与 status 一致，不证明下面 fidelity 项 |

说明：第一次用 GUI 入口 exe 的 stdout 重定向得到空日志，改为官方 `_console.exe` 并隔离运行后重跑，以上为后一次的 exit0 完整结果；不把空日志计作通过。

## 2. actors.json P41..P49 — 值核对 PASS（除单列 COBBIG）

所有行来自 `src/Data/GameData/actors.json` 的以下块（行号是本次快照）：P41 `4814-4932`、P42 `4933-5025`、P43 `5026-5166`、P44 `5167-5265`、P45 `5266-5366`、P46 `5367-5463`、P47 `5464-5574`、P48 `5575-5671`、P49 `5672-5762`。九者 **status 全为 `implemented`**。

| Actor / legacyId | 组件(类型) | HP | body reanim；shoot | bodyRate (generic / override) | blink | shadow（缺省指正字段） | height / 特殊 |
|---|---|---:|---|---|---|---|---|
| P_41 GATLING_PEA | health, shooter | 300 | GatlingPea；head `anim_shooting` 54..92=39f@38，counter100；`shotCounters[68,51,35,18]`→elapsed 32/49/65/82；attachment/muzzle track=`anim_idle`，muzzle +34,-33 | 10..15 / 15..20 | 3f `anim_blink` @15 attachTo=head, track anim_face | `plantshadow.png`/`plantshadow2.png` (-3,51) 1.0×1.0 | 0 |
| P_42 TWIN_SUNFLOWER | health, sunProducer(interval2350..2500, sunCount2, value25) | 300 | TwinSunFlower；无 shoot | 10..15 / 无 | `clipRoll:2`；`anim_blink` 5f→anim_face、`anim_blink2` 4f→anim_face2，@15 | (-3,51) 1.0×1.0 | 0 |
| P_43 GLOOM_SHROOM | health, rowAreaAttack | 300 | GloomShroom；body `anim_shooting` 43..70=28f@14，counter200；fireTicks[74,102,130,158]、cloudTicks[64,92,120,148]；nocturnal | 10..15 / 无 | 5f anim_blink @15 anim_face | **(-3,47) 1.3×1.3** | 0；plantSleep(Zzz) + placement.inheritSleepOnUpgrade=true |
| P_44 CATTAIL | health, shooter | 300 | Cattail；body `anim_shooting` 24..39=16f@30，counter50；origin +20,-3；shotCounters[19]→elapsed31；extraLaunchCounter50 | 10..15 / 无 | 5f anim_blink @15, attachTo=body, anim_face | **null（无）** | 0 |
| P_45 WINTER_MELON | health, shooter | 300 | WinterMelon；body `anim_shooting` 36..73=38f@35，counter36；origin +25,-46；holdShotAfterRelease | 10..15 / 无 | 5f anim_blink @15 anim_face | **(-3,47) 1.0×1.0** | 0 |
| P_46 GOLD_MAGNET | health, goldMagnet | 300 | GoldMagnet；无 shoot；params maxItems5/suckRateFps12/31f/timed40/charge200..300/idle14/suckBlend20 | 10..15 / 无 | 3f anim_blink @15 body anim_face | (-3,51) 1.0×1.0 | 0；无 nocturnal / plantSleep |
| P_47 SPIKEROCK | health, spikeweed | **450** | SpikeRock；无 shoot；damageAtCountdowns[70,32]，attackTicks100，attack15f@18fps，damage20 flags33 range1，vehicleSelfDamage50，hiddenTracksBelow300/150 | 10..15 / 无 | 3f anim_blink @15 anim_face | **null（无）** | **21**；row5 col0..6=18，col7..8=7；onlyOnGround |
| P_48 COB_CANNON | health, cobCannon | 300 | CobCannon；无 shooter；arming500/loading125/fireCounter206/reload3000/origin-44,-184/cues shoop,cob_launch；plantRect 0,0,140×80 | 10..15 / 无 | 3f anim_blink @15 body anim_face | **null（无）** | 0；blocksPumpkin |
| P_49 IMITATER | health, imitater | 300 | Imitater；无 shoot；morphCountdown200/anim_explode31f@26/timedEvent80 | 10..15 / **25..30** | 3f anim_blink @15 body anim_face | (-3,51) 1.0×1.0 | 0 |

独立源核对：
- 种子表、费用、recharge、subclass、launchRate：`PvZ-Portable/src/Lawn/Plant.cpp:90-98`，逐项与 plants.json 一致（见第 3 节）。HP 初始 300、Spikerock 强制 450、Cob arming500：同文件 `134,443-451,461-464`。
- bodyRate：通用 `RandRangeFloat(10,15)` `:162-168`；pea family（含 P41）二次 `RandRangeFloat(15,20)` `:220-237`；Imitater `RandRangeFloat(25,30)` 并 `mStateCountdown=200` `:316-320`。P49 的 `format.fps=48.0` 是实际 JSON 值；`PlantZombieActors.cs:952-972` 以 `BodyDefinition.Fps` 为 base 做 `fps/baseFps`，所以 25..30 按真实时间生效，不能按作者证据“fps12”判成 48fps 快 4 倍。
- shoot 帧/速率/counter：P41 `:765-769`；Gloom `:776-780`；Cattail `:781-785`；普通 body 分支及 Winter counter36 `:786-798`；P41/Gloom/Cattail 的计数时刻：`:3218-3247`。P41 GatlingPea.json 无 `anim_stem`，`:3673-3691` 和 `:234-237` 的 `anim_idle` fallback 与 attachment/muzzle data 一致。
- blink：`Plant.cpp:184` 400+Rand400；`:2990-3000` @15fps 并按 attach track；Twin 双 clip及各自 track `:2952-2964`；pea head attach `:2965-2976`。九个 JSON 的 blink动画及 attachTrack 全部存在（第 4 节）。
- 阴影：`Plant.cpp:3812-3816` 明确无阴影的是 Cob/Spikeweed/Spikerock/Cattail 等，所以 P44/P47/P48=null；默认(-3,51) scale1；`:3862-3869` Gloom(-3,47) scale1.3、Winter(-3,47) scale1。其余 P41/42/46/49 用默认。**值 PASS**（P45 的 evidence 文本写错 scale，见 F5）。
- Spikerock 高度：`Plant.cpp:3631-3667` Spikerock 先 +6，普通地面 +15→21；6行场地底 row5：col<7 +12→18，col≥7 +1→7。actor 的 `plantRowDrawOffsets` 与源一致。
- bodyRate RNG/动画启动顺序另有 Core `PlantRateRngR56Tests`、`PlantBlink` tests 全量通过；本次 2060 全跑覆盖，非仅数据断言。

**P41 附注（轻度数据不一致，不阻断）：** `reanim.walk=anim_walk`、`eat=anim_eat`、`death=anim_death` 在 GatlingPea.json 的 animations 里不存在（只有 blink/idle/head_idle/face/shooting）。这些字段不是文件路径；当前植物运行路径未见读取这三项，故列 WARN 而非主 FAIL。建议清掉，免得被未来通用逻辑使用。

## 3. plants.json 卡数据 — PASS

`src/Data/GameData/plants.json:530-647` 共 49 株。九行实际值：

| id | actor | seedIndex | cost | rechargeTicks | subclass | launchRateTicks | health | damage | projectile | packetBackgroundCel |
|---|---|---:|---:|---:|---:|---:|---:|---:|---|---:|
| GATLING_PEA | P_41 | 40 | 250 | 5000 | 1 | 150 | 300 | 20 | PEA | 1 |
| TWIN_SUNFLOWER | P_42 | 41 | 150 | 5000 | 0 | 2500 | 300 | 0 | NONE | 1 |
| GLOOM_SHROOM | P_43 | 42 | 150 | 5000 | 1 | 200 | 300 | 20 | FUME | 1 |
| CATTAIL | P_44 | 43 | 225 | 5000 | 1 | 150 | 300 | 20 | CATTAIL_SPIKE | 1 |
| WINTER_MELON | P_45 | 44 | 200 | 5000 | 1 | 300 | 300 | 80 | WINTER_MELON | 1 |
| GOLD_MAGNET | P_46 | 45 | 50 | 5000 | 0 | 0 | 300 | 0 | NONE | 1 |
| SPIKEROCK | P_47 | 46 | 125 | 5000 | 0 | 0 | 450 | 0 | NONE | 1 |
| COB_CANNON | P_48 | 47 | 500 | 5000 | 0 | 600 | 300 | 0 | COBBIG | 1 |
| IMITATER | P_49 | 48 | 0 | 750 | 0 | 0 | 300 | 0 | NONE | 0 |

- 对比 `PvZ-Portable/src/Lawn/Plant.cpp:90-98`：cost/recharge/subclass/launchRate 9 行全匹配；`mSubClass=SUBCLASS_SHOOTER(1)` 仅 P41/P43/P44/P45，P42/P46/P47/P48/P49 为 0，匹配。Imitater 的 0/750 是模板原值不是实际价格：原版 `GetCost/GetRefreshTime` 在 `GetSeedTypeInCursor` 为 mImitaterType 时取目标；本仓 `LevelRuntime.Battle.cs:108-145` 的 `AddBattleCard` 同样把目标价/冷却复制到 BattleCardState。
- 紫底/Imitater 特底：源 `SeedPacket.cpp:308-316` 写 `IMITATER?0:IsUpgrade?1:2`。P41..P48 是八张升级紫卡 cel1、P49 cel0，与 `plants.json` 一致；`AlmanacR80DisplayTests` 的 8紫+IMITATER0 断言未变。
- 原卡表改动仅 CATTAIL.projectile SPIKE→CATTAIL_SPIKE、COB_CANNON.projectile NONE→COBBIG（`git diff 6439f0c..HEAD -- plants.json`），正好与新 projectile 交叉校验对齐；`validate-data` crossIssues0。

## 4. Reanim / shadow / projectile 素材路径 — PASS（在当前机器）

实际资产根：`D:\all\项目\PVZGodotZP\assets_local\generated\startup_slice`（ignored，本地原版提取包）。经 `manifest.json` 的 `jsonRoot=reanim/json`、`imagePathTemplate=reanim/textures/{rel}` 与 `ReanimAssetLibrary.cs:52-65,129-145` 解析：

| Actor | reanim JSON | format.fps | animations/关键帧范围（JSON 实测） | JSON image 引用数 / 缺失 |
|---|---|---:|---|---:|
| P_41 | GatlingPea.json | 12 | blink1-3(3), idle4-28(25), head_idle29-53(25), face29-92(64), shooting54-92(39) | 16 / 0 |
| P_42 | TwinSunFlower.json | 12 | blink2 0-3(4), blink4-8(5), idle/face2/face9-33(25) | 13 / 0 |
| P_43 | GloomShroom.json | 12 | blink0-4(5), idle5-23(19), face5-70, sleep24-42(19), shooting43-70(28) | 14 / 0 |
| P_44 | Cattail.json | 12 | blink0-4(5), idle5-23(19), face5-39, shooting24-39(16) | 13 / 0 |
| P_45 | WinterMelon.json | 12 | blink0-4(5), idle5-35(31), face5-73, shooting36-73(38) | 11 / 0 |
| P_46 | GoldMagnet.json | 12 | blink1-3(3), idle5-51(47), face5-82, attract52-82(31) | 17 / 0 |
| P_47 | SpikeRock.json | 12 | blink0-2(3), idle3-17(15), face3-32, attack18-32(15) | 7 / 0 |
| P_48 | CobCannon.json | 12 | blink1-3(3), unarmed_idle5-23(19), charge24-38(15), idle39-57(19), shooting58-99(42) | 10 / 0 |
| P_49 | Imitater.json | **48** | blink0-2(3), idle/face3-52(50), explode53-83(31) | 13 / 0 |

- 九文件共 **114 个唯一图片引用**，逐个在 `reanim/textures/{rel}` 换算后 `File.Exists` 均真（`unresolvedImages` 均空）。`reanim.body` 文件名与 JSON 同名；shoot/bodyIdle/blink clip/track、attachment.track、muzzle.track 所引名称均在对应 JSON 存在（除上一节 P41 三个未用 walk/eat/death 字段）。
- 两张 shadow 纹理 `images/plantshadow.png`、`images/plantshadow2.png` 都存在，均 86×36（manifest 与 ActorShadow.cs:69-95 的解析路径）。无阴影三株在数据中直接无 shadow，不去加载不存在纹理。
- projectile 图片：`reanim/textures/reanim/WinterMelon_projectile.png` 55×48；`reanim/textures/reanim/CobCannon_cob.png` 162×78；`images/ProjectileCactus.png` 30×16。`images/CobCannon_target.png` / `_shadow.png` 也与 asset-pipeline/en/images 源文件 SHA 一致。
- **注意：** `assets_local/` 是 ignored 本地资产，上述存在性只在当前机器成立，不在 Git 中；clean clone 没有素材是项目既定许可/分发布局，不是本轮新增缺陷。

## 5. 新 projectile definitions 对源 — 2 PASS / 1 FAIL

### WINTER_MELON — PASS
`actors.json:303-337`。family=melon、damage80、speed3.33、hitRadius60、splash26/max560、rangeFlags13、motion lobbed、lobbedMinCollisionZ-35/groundZ80、rotationStart -2π/5、rotSpeed(-.08..-.02)、lob shadow(+3,+10,1.6)、acc .115、rangeDivisor120/minRange40/velZBase -7、image55×48、fireCues throw+snow_pea_sparkles、chill1000×0.4 cue frozen。逐项见源 `Projectile.cpp:45,110-112,392-423,462-509,554-556,800-804,1025-1031,1119-1127` 与 `Plant.cpp:4528-4530,4544-4547`；未发现数值不合。

### CATTAIL_SPIKE — PASS
`actors.json:338-353`。family=spike、damage20、speed2、hitRadius30、rangeFlags11、image Cactus(30×16)、fireCues throw、motion homing。对照 `Plant.cpp:4752-4757`（projectile类型SPIKE、velX2、MOTION_HOMING、锁定目标、flags11）及 `Projectile.cpp:648-671,1189-1192,999-1001`，无发现错值；Cactus 的 SPIKE 数据仍 straight/3.33/flags1，未被覆盖。

### COBBIG — 数值主体 PASS，**绘制缩放与阴影 FAIL**
主体：damage300、speed.001、rangeFlags127、motion lobbed（专用轨迹）、minZ-60、groundZ-40、rotStartπ/2、rotSpeed0、acc0、velZBase-8、image162×78、fireCues throw：与 `Projectile.cpp:45,51,127-131,513-522,562-565,588-593,625-635,985-988,1132-1136` / `Plant.cpp:4758-4767` 对得上。**不合项**：
- `actors.json:385 drawScale:1` + `src/Actors/BattleProjectiles.cs:591 DrawScale=>1f` vs 源 `Projectile.cpp:985-988 aScale=0.9f`。当前无论 JSON 或运行时覆盖都是 1.0，原版炮弹应 0.9 倍；是真窗可见大小差。
- `actors.json:371-373 lobbedShadowOffsetX=3, offsetY=10, scale=1.6` vs 源 `Projectile.cpp:1132-1136` `aOffsetX+=57,aScale=1,aStretch=3`，并 `:1151` 用 `aScale*aStretch` 作 X scale、`aScale` 作 Y scale。当前 `BattleProjectiles.cs:612-618` 把同一 `scale` 同时赋给 X/Y，`ProjectileShadow.Anchor`（`ProjectileShadow.cs:7,124-136`）也不带 stretch。高 0 时当前应画 21×9 底 cel→33.6×14.4、源为 63×9；整条飞行轨迹的阴影位置横向少 54px、比例也不对。**这直接命中用户“无阴影错误”要求。**

## 6. 新 particles definitions / 素材 — 数据结构 PASS，图集切分 FAIL，层级 FAIL

`particles.json` systems 43→**48**，新增 `gloomcloud`(8 emitters, GloomCloud), `wintermelonimpact`(1, WinterMelonImpact), `blastmark`(1, BlastMark), `popcorn_splash`(1, PopcornSplash), `imitater_morph`(2, ImitaterMorph)。逐一比对 `work/pvz_research/asset-pipeline/out/particles/{GloomCloud,WinterMelonImpact,BlastMark,PopcornSplash,ImitaterMorph}.json`：
- `sourceEntry`、`sourceEntrySha256`、`sourceName`、emitterCount 相同；五条 `sourceEntrySha256` 还对 `asset-pipeline/en/compiled/particles/*.xml.compiled` 重算实际字节 SHA-256，全部匹配。
- `emitters` 全部字段深比较仅见允许的路径规范化：源 Winter/Popcorn 写 `images/...png`，落盘改 `particles/...png`，当前 `ParticleCatalog` 文件根规范本就要求 `particles/...`（`ParticleEffects.cs:11-16`）；Gloom/Blast/Imitater 连路径也一致。未发现 emitter 数值被改。
- 新图片文件：`images/particles/{PuffShroom_puff1,WinterMelon_particles,BlastMark,CobCannon_popcorn,ImitaterClouds,ImitaterPuffs}.png` 均存在；六个 SHA-256 与 `asset-pipeline/en/particles` 或 `en/images` 的原提取文件全部一致。

**FAIL（图集列数）实际值：**

| 新 system | image symbol | 当前 `columns×rows`（particles.json 行） | 原版应有 | 结果 |
|---|---|---|---|---|
| wintermelonimpact | IMAGE_WINTERMELON_PARTICLES | 1×1（`:240-244`） | cols=9（resources.xml:184） | FAIL；334×37 整条被当 1 cel，9 帧全被 clamp 到0 |
| popcorn_splash | IMAGE_COBCANNON_POPCORN | 1×1（`:250-254`） | cols=5（:148） | FAIL；140×30 整条当 1 cel |
| imitater_morph | IMAGE_IMITATERCLOUDS | 1×1（`:255-259`） | cols=2（:258） | FAIL；240×120 两帧图集当1 cel，animated帧0 |
| imitater_morph | IMAGE_IMITATERPUFFS | 1×1（`:260-264`） | cols=8（:259） | FAIL；400×50 八帧图集当1 cel |
| gloomcloud | IMAGE_PUFFSHROOM_PUFF1 | 1×1 | 32×27单体，resources.xml:243 无cols（默认1） | PASS |
| blastmark | IMAGE_BLASTMARK | 1×1 | 200×200单体、无分格记录 | PASS（无证据显示多格） |

`ParticleEffectNode.cs:114-116` 用 `texture.GetWidth()/columns` 当 cel 宽、`Clamp(frame+ImageCol,0,columns-1)`；`:134-136` 用该 `celW/celH` 直接决定源矩形与绘制大小。故这不是“少动了几帧”的纯动画瑕疵，而是整张条带被作为一个粒子反复画（明显贴图错误），且 `animated:1` 的 ImitaterClouds 永远只取0帧。第二条绘制通路 `ParticleStateLayer.cs:49-54` 同样按相同元数据切/夹，不能规避。

**层级（跨席）：** 上述 `LevelRuntime.Update.cs:500-502` 与源 `Projectile.cpp:857-864` 不符：BlastMark 原本走 GROUND 层（枚举 `ConstEnums.h:976-990`，GROUND=200000 低于 PLANT302000/ZOMBIE303000/PARTICLE307000）；当前传 Particle(70) 会盖到僵尸上。PopcornSplash 原本只比 projectile renderOrder 高1（305001），当前也用 Particle+1（70+1）明显靠后层；请视觉席按实际截图复核。`WinterMelonImpact` 在 `LevelRuntime.Particles.cs:292-296,321-325` 也传 `RowBandZ.Particle(row)+1`，而源 `Projectile.cpp:854-855` 是 `mRenderOrder+1`（投射物层+1）；同列待视觉确认，不把它另算一个已证实像素 FAIL。

**测试为什么会放过列数：** `tests/PVZGodotZP.Core.Tests/R150GapCloseTests.cs:17-24` 只断言 name/sourceName/emitterCount/sourceEntry/hash非空、`cat.Images.ContainsKey` 的 Key 及 File非空；完全没验 `columns/rows`、imageFile是否同 image symbol 的实际图、也没按列宽对渲染做断言。该测试全绿不能证明图集正确。

## 7. 升级关系 / 花盆 / 墓碑 placement data — PASS（静态规则）

- 原始升级映射全部正确：`PvZ-Portable/src/Lawn/Plant.cpp:2603-2638` 与 actors placement：P41←REPEATER、P42←SUNFLOWER、P43←FUME_SHROOM、P44←LILY_PAD、P45←MELON_PULT、P46←MAGNET_SHROOM、P47←SPIKEWEED、P48←KERNEL_PULT；P49无upgradeFrom。没有把 Imitater 错写成普通升级。
- P44 `requiresWater:true, hostsPumpkinWithoutLilypad:true, upgradeFrom:LILY_PAD, upgradesUnderPlant:true`（actors.json:5233-5238）：与源 `Plant.cpp:2633-2637`、Board.cpp:2823-2829,2865-2874 的水中LilyPad升级/允许无LilyPad荷包覆盖Cattail一致；data 未置 isAquaticBase，符合“升级后只剩普通Cattail”。`PlantPlacementRules.CanPlant` (`src/Core/PlantPlacementRules.cs:27-32`) 只接受 water+有under且under legacy匹配。
- P48 `upgradeFrom:KERNEL_PULT, upgradePartnerOffsetX:1, blocksPumpkin:true`（actors.json:5634-5636）：与源 `Board.cpp:2322-2341`（两格Kernel、无pumpkin、两侧都是FLOWER_POT或都不是）一致；`CobCannonRules.CanUpgrade` 及 `LevelRuntime.Battle.cs:569-584,667-694` 读这些data，升级移除两棵normal而保留under pot。`blocksPumpkin` 到 `PlantPlacementRules.cs:48-50`。
- P47 `onlyOnGround:true` + advice + upgradeFrom SPIKEWEED：符合源 Spikeweed/Rock 禁止水池/盆下（`PlantPlacementRules.cs:40-41`）；P44 hostsPumpkin flag已由 `Battle.cs:471-473,636-637` 读取。
- P43 只有它 `inheritSleepOnUpgrade:true`；P46 数据 `nocturnal:false` 且无 plantSleep、`inheritSleepOnUpgrade` 未设置。与源 `Plant.cpp:187-188`、`Board`升级睡眠继承范围及R147报告一致；代码 `Battle.cs:712-719` 只在此flag时赋值到新actor。
- 墓碑：九个 actor 都没有 `requiresGrave:true`，`CanPlantSeedAt` `Battle.cs:544-551` 会对 live grave 拒绝普通植物，P49 target rules 走 `EffectivePlacementActorId` 同一条路。无额外“紫卡能无视墓碑”的错数据。花盆：普通占用格的匹配升级会透传 `FlowerPotRules`（`:593-625`）且 P48 只接受两侧花盆状态相同；Data/Pure rules PASS。
- **边界未全验：** 真实窗口 roof×8张升级卡、墓碑旁选中态/提示、P48 南瓜+花盆组合、Cattail被Bungee抢时禁止升级等没有本次独立重跑；原版对抓取中（GETTING_GRABBED_BY_BUNGEE）还会拒绝升级，当前 `PlantPlacementRules` 不带这一输入，属于潜在边缘缺口和未验证项，而不是本席已视为通过。

## 8. Capability / CapabilityReport — PASS，但只是 status 计数

- `tests/PVZGodotZP.Core.Tests/CapabilityReportTests.cs:135` 期望 `expectedImplemented:49,total:49`；helper `:178-194` 同时比较实际/生成 implementedIds 与 dataOnlyIds 次序；`docs/CURRENT_CAPABILITIES.json:869-871` 实值 total49/implemented49/dataOnly0；`docs/CURRENT_CAPABILITIES.md:99` 明列 P41..P49都 implemented。
- 本次 `tools/capabilities --check` exit0 current。全量 Core 中该测试通过。没有把 status继续写 dataOnly 或误留40。**注意**：该表由 actors.status 机械生成，不能拿它反驳上文数据错误；它只证明状态与生成物一致。

## 9. 旧测试夹具 / 计数 / 新测试质量

- **计数更新方向正确，未发现为了绿灯直接删断言。** `git diff 6439f0c..HEAD -- tests`: implemented/bodyReanim 40→49（PlantMechanismsR24Tests/PlantRateRngR56Tests/ShadowR41Tests/NightShadowR56Tests 等）；plants implemented 49；shadows declared 50→56（新增6个有影者：P41/42/43/45/46/49）；plant shadowed 30→36；projectiles 13→16；particles43→48；KnownComponentTypes50→53；`World3Pool` water-only列表新增P44；`World5M1R87` shooters新增P41/43/44/45（按Shoot字段，非仅shooter组件）。这些新增量与9株实际数据一一对应。
- 数据闸门里仍保留 dataOnly 负例：`DataCrossValidatorTests.cs:446-459`及 `World3Jalapeno/SeaShroom` 改成只在 test-local 把 P49.Status 改为 DataOnly 后再喂 validator；不是把 gate 删除，且 `Assert.Contains` 仍检查 `route.plant.dataOnly`/IMITATER/P_49。合格。`PlantSleepR59` 把已无自然 dataOnly 的旧 P43 占位测试改为 implemented 元数据检查，精确RNG契约被删但由新plant behaviors/总RNG tests承担；属测试迁移，记观察项不是放水事实。
- `BlinkClipsR58Tests.cs:184-189` 给 GoldMagnet 测试前强制 `StateCharging` 隔离其 READY 每 tick `Rand50`，这是为隔离新增源 RNG 的合理处理；没有发现它放宽其他植物断言。
- **弱测/漏测（已造成真实漏检）：** 见第6节 R150粒子grid。另 `R146PurpleP1Tests.cs:118-120` 的严格边界断言是 `Assert.False(Hits(...) && (4+span.Left+Width<=40))`，其中 x=4 并非“结束恰在攻击左边界”；右支为假的可能使整句永远真，没真正测 strict 边界。`R148PurpleP3aTests.cs:87` 的 `CobBigClass` 只是对已构造的 CobBigProjectile 判 `is BattleProjectile && Motion==Lobbed`，没有测工厂产物/缩放/阴影，故COBBIG两项错误测试全绿。`R149`存档测试仅序列化 roundtrip，不跑真实midlevel重放。
- 没有发现旧测试因“太严”而应改判产品FAIL的案例；上述是过松/缺检。

## 10. Imitater target：初始 PASS（代码链），重选 FAIL，存档/重放未验证

**初始选择（数据结构/流程 PASS）：**
- `ChooserSeed.ImitaterTargetId`（`LevelScene.SeedChooser.cs:43`）在对话框点击目标时写入（`:1634`）；未选目标的 Imitater 不能入bank（`:773-775`）；点目标会关闭modal/正常 pick。源对应的 `ImitaterDialog.cpp:52-66,99-107,166-182` 仅列 `HasSeedType` 的 seed<GATLINGPEA；当前实现以 `_chooserSeeds` 中 SeedIndex<40 组成网格，实际弹窗能否在各种池/解锁集完全复刻需要UI席，而数据链本身存在。
- `ChooserImitaterTargetId` 由 `ConfirmChooser` 传 `LevelRuntime.ConfirmChooser(selection,target)`（`:1358-1366`）；`LevelRuntime.Advance.cs:294-306` 规范化并写resume chooser action，`ImitaterR149.cs:18-28` 限定选中含IMITATER、目标在实际Data存在、SeedIndex 0..39不是Imitater；`Battle.cs:38-44,108-145` 把target写BattleCardState、费用/冷却用目标值、ActorId仍P49模板。`EffectivePlacementActorId` `:37-47` 用目标SeedIndex在真实规则里换成目标ActorId。Core R149 tests通过，但**未独立重跑窗口 chooser对话框**，不把作者真窗PASS当自己的证据。

**重选上次卡牌（FAIL）：**
- `PersistChooserLastPicks` 只把 string列表传给 `UserProfileStore.SaveLastSeedChoice`（`SeedChooser.cs:1396-1415`），数据结构本身也只有 List<string>。实际R150保存的 `work/w5-research/r150-gapclose/gap-800/profile_B_800.json:76-83` 中只有 `SPIKEROCK, COB_CANNON, IMITATER, KERNEL_PULT, LILY_PAD, PEASHOOTER`，无 target。
- `BeginChooserReselect`/`ChooserReselectPlan` 仅从这些 id 生成 ChooserSeed（`:369-411`），`LaunchChooserReselectPick` 调用 `ChooserPickSeed(seed)`，Imitater target为空在 `:773-775` 立即return；但调用方无条件 `_chooserReselectLaunched++` `:425-426`，随后 `FinishChooserReselectIfDone` 会记录 launched/planned 看似完成。Imitater 不会进入bank，重选无法复制上次 Imitater 选择。作者 R150报告也列此缺口，代码和实际profile独立确认。

**存档/恢复（字段与重放路径已接，验收不足 = 未验证）：**
- `LevelResumeAction.ImitaterTargetId`（`src/Core/Level/LevelMidlevelSnapshot.cs:18-29`）和 `LevelMidlevelSnapshot.ChooserImitaterTargetId`（`:162-165`）存在且 WhenWritingNull 保持旧JSON；`LogResumeAction("chooser",...,imitaterTargetId)` 写 target（`LevelRuntime.Advance.cs:306`），`ReplayMidlevelSnapshot` 的 chooser action 调 `ConfirmChooser(action.Items, action.ImitaterTargetId)`（`LevelRuntime.Midlevel.cs:562-565`）。
- 但 `TryCaptureMidlevelSnapshot` 只有在 Phase==Chooser 才写 `ChooserImitaterTargetId`（`Midlevel.cs:90-95`）；Battle阶段对 target 的依赖完全在 `Actions` 中；本次全量 Core 只有 R149 `ChooserSnapshot...RoundTrip` 序列化测试，无真实 `ReplayMidlevelSnapshot` battlefield / mid-morph 回归证据。作者 R150也明说未跑。**因此“存档/恢复能正确带靶并完成重放”只能算未验证，不能给通过勾。** 另 mid-morph/已 morph 的逐帧timeline、中途重选历史只存id这一已知缺陷前述，均应保留为缺口。

## 11. 用户“种植预览”的卡面/预览数据 — 数据路径 PASS，真窗观感未独立验收

- `cards.json` 的 `actorCardArt`：紫卡7个专用项——TWIN_SUNFLOWER(`:112`) scale.9/offset(2,6)/packet_plants cel6；COB_CANNON(`:124`) sheet cel7；WINTER_MELON(`:164`) sheet cel11；SPIKEROCK(`:172`) scale.8/offset(3,4)/sheet cel12；GLOOM_SHROOM(`:232`) scale.9/offset(2,6)；CATTAIL(`:260`) scale.9/offset(3,5)；GATLING_PEA(`:291`) offset(-3,0)。分别对应源 `SeedPacket.cpp:252-279` 的 <=1x sheet（Twin6,Cob7,Winter11,Rock12）与 `:373-393,450-454` 的缓存绘制参数。
- GOLD_MAGNET 无专用条目→用默认（源 `SeedPacket.cpp:327-331` 默认 aScale.5,offset5,8，切换表内没有GOLDMAGNET）；IMITATER无actorCardArt→走特殊灰底/目标图逻辑。不是漏了紫卡覆写。
- `LevelScene.cs:2252-2303` EnsurePlantPose 以 `CardIdentity.ActorArt*`（卡面缓存变换）调 ReanimLibrary；`UpdatePlantCursorPreview` `:2454-2564` 对选中的 IMITATER+target 把 seedId 换为target identity、actorId用target SeedIndex取得真实target actor（`:2474-2485`），所以手拿ghost/合法格内半透明预览不是P49临时模板。`RuntimeSeedPacket.cs` 也按target读取价格/美术（R150报告指向；本席验了卡表与调用链）。数据层 PASS。
- **未独立重验：** 所有9张ghost/grid preview、手持动画一帧的缩放/偏移、800/1280实际卡面像素、Imitater washed-out的卡面灰化与target预览实际HSL，本次没有重跑窗口探针；R150GapProbe只判 Body.Definition.Name/Visible/IsConfigured，不足以证明位置/滤波/数值正确。作者R150自述这些观感仍为简化/未证；继续列为视觉席U项。

## 12. 未验证缺口 / 建议阻断排序

- **必须修后再收：** F1 粒子图集 columns（更改4项元数据并加逐像素/列宽或至少对每symbol断言 columns/rows与源resources.xml一致的测试）；F2 COBBIG drawScale=.9、COBBIG专用 shadow offset/stretch（并更新测试验真实数值/渲染）；F3 Imitater last-pick必须存target或明确禁用重选路径且不得假报成功；F4 BlastMark来源层级回归（并复核 Winter/Popcorn z）；F5 清理错/旧 evidence。
- **未独立验证的gaps（非本席PASS）：** 窗口探针R146/R147/R148/R149/R150原作者日志本次未重跑；真实chooker对话框/target全0..39灰显、800/1280截图、Imitater目标滤镜、全部9张预览位置、屋顶/墓碑/花盆/Bungee边缘真实窗口；R149/R150说过的 midlevel真实replay、mid-morph保存、保存后target重选均未实测；GoldMagnet `Plant.cpp:312-314 SetTruncateDisappearingFrames` 当前 `ReanimPlayer.TruncateDisappearingFrames` 在src中无任何赋值（只声明在`ReanimPlayer.cs:351`，使用在`:651,759,835,1491,1660,1809`），即P46该源保真点未接；这是源代码层缺口不是像素实测结论。
- **范围声明：** 本席只对这一轮紫卡数据补丁做独立读码/构建/全量Core/validate；没有查全游戏其它回归，也没有因build/Core全绿而给上述F项开例外。产品/测试未由本席改动。

## 13. 审计快照后记（非本席改动）

本报告写完前后，其他席位已开始在**同一工作树**上做未提交修复：2026-12-26 11:52 左右至报告定稿的 `git status` 观察到 `ActorDefinitions.cs`、`BattleProjectiles.cs`、`CobCannonComponent.cs`、`ComponentParameterRules.cs`、`GoldMagnetComponent.cs`、`ImitaterComponent.cs`、`cards.json`、`particles.json` 被修改，并新增 `src/Core/ReanimTimedEvent.cs`（工作树仍在并发变化，不作穷举）。其中本次 `git diff` 已看到 `particles.json` 的四个 columns 被改成 9/5/2/8。**这些是审计完成后的并发补丁，不属于本报告所判的 HEAD 043f4e3 基线；本席没有应用/回滚/提交它们，也没有为补丁后的状态重开验收。** 主代理合并后须重跑本报告列出的检查，并特别确认真窗像素与新增回归；不能拿这些未提交修改抹掉基线 FAIL 记录。
