# 紫卡 P41..P49 数据席 R152 只读复核

> 对象：`D:\all\项目\PVZGodotZP`，基线 **HEAD `9586afef7612ebe423e48b758fce7585260bf08d`**（R151 修复提交），工作树干净。只读：本席未改产品/测试、未 commit；本报告是本席唯一新增文件。原始参考仍是 `work\pvz_research\_src\PvZ-Portable`（HEAD `d8be0dc`）。

## 结论

**功能/数据阻断项：PASS。** 上轮 R151-DATA 的 F1–F4（COBBIG 缩放与阴影、粒子图集列数、Imitater 重选 target 丢失、BlastMark 等层级）已由本次独立读码 + 实跑复核关闭。未发现新的运行阻断问题。

**证据一致性仍有 1 个低风险 FAIL：上轮 F5 只部分关闭。** 顶层 evidence 旧关键词清掉了，但嵌套 evidence 仍有旧文、P49 的 `fps12` 仍在，并新引入了两处错误/含混文字（见下）。它不改变运行数据，但 R151 D4“evidence 重写完成”不能算全关。

## 1. 本次实跑门禁（全部是 R152 自己的新运行）

证据目录：`D:\all\项目\DSH工作区\work\w5-research\r152-purple-data`。

| 门禁/探针 | 本次结果 | 日志/证据 |
|---|---|---|
| `dotnet build` | exit0；**0 errors**，289 条既有 warnings；14.39s | `build.log` |
| Core full（`dotnet test ... --no-build`） | exit0；**通过 2064 / 失败 0 / 跳过 0 / 总 2064**；25s | `core-full.log`（含新 R151 4 条） |
| 隔离 `Godot_..._console.exe --headless --path . -- --validate-data` | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=16 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `validate.log`，`validate.err` 0B |
| `tools\capabilities --check` | exit0，current | `capabilities-check.log` |
| `R150GapProbe --width=800`（窗口化） | exit0；**9 PASS / 0 FAIL**，9张卡片 ghost/preview、Imitater目标ghost/非法池隐藏、Cob READY逐轨脉冲、cue不提前168tick→169 | `gap800.log`、`gap800\*.png` |
| `R149ImitaterProbe --width=800`（窗口化） | exit0；**21 PASS / 0 FAIL**，含 actual Material/上屏HSL、less washed、last-pick target落盘、重选→Let’s Rock→Battle target | `i800.log`、`i800\profile_imitater800.json` |
| `R148CobProbe --width=800`（窗口化） | exit0；**20 PASS / 0 FAIL**，COBBIG 绘制数据/轨迹/爆炸正常；`cob_exploded.png` 目检爆米花不再是整条带 | `cob800.log`、`cob800\cob_exploded.png` |
| `R147P2Probe --width=800`（窗口化） | exit0；**16 PASS / 0 FAIL**，GoldMagnet tick104 首次触发、103不提前、AboutToSuck最后129 | `p2-800.log` |
| `R151TargetLayerProbe --width=800`（窗口化） | exit0；**6 PASS / 0 FAIL**，Imitater LilyPad/Pumpkin模板层位及less-washed实际材质 | `layer800.log` |

本轮 5 个窗口探针均在 800×600 跑；**没有由本席重跑 1280、R147Spikerock、R146P1 或真实 Boss/梯子/高地专项**，那些保留给相应席位/后续门禁，不作为本报告已独立通过。

## 2. 上轮 FAIL 关闭证据

### F1 COBBIG 缩放 + 阴影 — CLOSED PASS
- `src/Data/GameData/actors.json:371-373,385-386` 现值：`lobbedShadowOffsetX=57`、`lobbedShadowOffsetY=0`、`lobbedShadowScale=1`、`drawScale=0.9`、`lobbedShadowStretch=3`。与源 `Projectile.cpp:985-988,1132-1136,1151` 对上（aScale .9；Cob shadow offsetX+57、aScale1、aStretch3）。
- `src/Actors/BattleProjectiles.cs:591` 改为 `DrawScale => Definition.DrawScale`；`:615-622` 用 `scale*LobbedShadowStretch` 做 X、`scale` 做 Y。`ActorDefinitions.cs:2372,2399,2402` 的字段默认值对其它投射物保持 `DrawScale=1 / Stretch=1`，没有发现旧投射物回归。
- `R148CobProbe` 本次20/0，`cob_exploded.png`实测800×600有正常爆米花粒子；`R151PurpleFixTests` 2064全量中对该组data/缩放/shadow stretch断言通过。

### F2 粒子图集 columns — CLOSED PASS（数据；未做独立像素逐格oracle）
- `src/Data/GameData/particles.json:242` WinterMelon=9、`:252` CobCannon_popcorn=5、`:257` ImitaterClouds=2、`:262` ImitaterPuffs=8，均rows1；BlastMark/Puff仍1。与 `asset-pipeline/en/properties/resources.xml:148,184,258,259` 对上。
- 渲染端原有 `ParticleEffectNode.cs:112-117,134-136` 现在会按这些 columns 切cel并保留帧号；`R151PurpleFixTests.cs:52-53` 已补 columns pin。`R148CobProbe` 20/0 的 `cob_exploded.png` 目视为多枚独立爆米花 cel；未发现整条140×30 sheet被当一格的旧现象。Winter/imitater贴图我本轮未单独隔离像素 oracle，数据值按源已正确。

### F3 Imitater last-pick target / 重选 — CLOSED PASS
- `UserProfileStore.cs:805-815,823-848` 新增 `LastImitaterTargetId`：Load只在落盘 picks 含 IMITATER 时返回；Save在 cleaned picks含 IMITATER 时存目标并大写规范化，否则写null保持旧档兼容；默认参数保留旧调用。
- `LevelScene.SeedChooser.cs:341-355` 载入同时读target；`:386-396` 重选计划只给IMITATER恢复已存且仍合法(seed<40、当前chooser存在)的target，stale则跳过Imitater不入队；`:427-445` `ChooserPickSeed`改bool，只有成功才`launched++`。初始 ChooserSeed target→ConfirmChooser→Battle 链不变。
- 本次实跑 `R149ImitaterProbe` **21/0**：新场景重选6/6成功，重选→Let’s Rock→Battle card=IMITATER/PEASHOOTER/cost100；我们自己的落盘 `r152-purple-data\i800\profile_imitater800.json:84` 为 `"LastImitaterTargetId": "PEASHOOTER"`，且 `picks` 顺序含IMITATER。旧的静默丢target/假launched++路径关闭。

### F4 BlastMark/Popcorn/Winter/Imitater层序 — CLOSED PASS（代码映射；像素遮挡未独立实测）
- `LevelScene.SeedChooser`无关；层序修在：`RowBandZ.cs`新增 `Ground(row,offset)`（映射至地面低于 actor 槽）；`LevelRuntime.Update.cs:511-512` BlastMark→`RowBandZ.Ground(TargetRow,2)`、Popcorn→`RowBandZ.Projectile(TargetRow)+1`；`LevelRuntime.Particles.cs:296,325` WinterMelon→`RowBandZ.Projectile(row)+1`；`ImitaterComponent.cs:82`→`ZOrder.Top`（RENDER_LAYER_TOP400000）。分别对上 `Projectile.cpp:857-861,854-855,854` 和 `Plant.cpp:4452` 的源层级意图，修复了上轮 `Particle(70)` 抬高。
- 本次 `R148CobProbe`、`R149ImitaterProbe`、`R150GapProbe` 未报错/未出现粒子缺失，cob截图有正常粒子；**未做逐粒子遮挡像素实验**，只确认源映射与常规可见性，保守残余为低风险验证缺口。

## 3. 残余 FAIL（低）：evidence 文字未清干净，并新引入两处错值

上轮F5所指旧关键词在顶层 `evidence` 已清，但：
1. `src/Data/GameData/actors.json:5047`（P43 的 `plantSleep.evidence`，嵌套字段）仍写 **“DataOnly plant: … reanim/runtime body is not yet implemented.”**；与已实现、有reanim/bodyRate/blink矛盾。
2. `actors.json:5704`（P49 的 `reanim.evidence`）仍写 **Imitater.json “fps12”**。实际 `Imitater.json format.fps=48.0`；运行按 `PlantZombieActors.cs` 的 `BodyDefinition.Fps` 做 `fps/baseFps` 所以不算功能错，但文本仍错。
3. 新写入的 `actors.json:4982` P42 evidence 写 **`launchRate1500 with interval2500`**；实际 `plants.json` P42 `launchRateTicks=2500`（源 `Plant.cpp:91` 也是2500），1500是错值。
4. 新写入的 `actors.json:5242` P44 evidence 写 **`anim_shooting30f counter50`**；实际 `actors.json` P44 `shoot.frameCount=16, rate=30, counter=50`，`Cattail.json` anim_shooting24..39=16f。若写的是rate30应写16帧@30fps，当前文字与既有“帧数f”约定冲突。

`R151PurpleFixTests.cs:58` 只遍历 `Cat.Get(id).Evidence`（顶层），没有扫 `Reanim.Evidence` / `PlantSleep.Evidence` / `Shadow.Evidence`，所以按旧关键词 pin 没抓到 `:5047,5704`；`:4982,5242` 是新错误更不会被关键词测试发现。**这是文档/数据自证的低风险FAIL，不影响本次构建运行与上面功能关闭结论，但 D4 不应宣告全关。**

## 4. 残余风险 / 未验证

- 本轮只重跑800窗口门禁/探针；1280、R146P1实际尺寸修正、R147Spikerock车辆/Catapult、真实Boss/梯子/高地等均未由本席复跑，不能称为独立通过。
- `R151 D3` 只实测新场景载入/Reselect/Battle卡片目标链；**完整 `ReplayMidlevelSnapshot`（Battle含Imitater target动作重放）与mid-morph存档**仍无本次独立真窗证据，作者也列为未做；保留U。
- 层序F4是源代码映射+常规截图，不是隔离遮挡像素oracle；F2同理，仅验证元数据正确与截图无条带，未逐格比对。
- 未发现新运行阻断；本轮产品/测试/commit未由本席修改，审计后 `git status` 干净（只有本报告待新增）。
