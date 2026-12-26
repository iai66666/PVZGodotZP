# R164 僵王原版动画 / 呈现 / 血条 HUD 重做

范围：5-10 最终 Boss，Z_26 + Zombie_Boss 四层渲染、Zombie_Boss_driver、fireball/iceball。
权威源码：`D:\all\项目\DSH工作区\r163_orig1051\Zombie.cpp`（1051）；参考 PvZ-Portable `Lawn/Board.cpp`、`Lawn/Zombie.cpp`、`SexyAppFramework/imagelib/ImageLib.cpp`。
R163 已提交的僵王伤害门、火/冰球压植物/割草机、爆炸/灰烬交互保持原样；本线没有给灰烬/爆炸新增任何网格特例，也没有修改圆心+半径判定。

## 结论（用户四项）

1. **黑底/黑块**：根因是三个素材缺 alpha，不是姿势问题。
   - `Zombie_boss_upperbody.jpg`、`Zombie_boss_neck.jpg` 是无 alpha 的 JPEG；原版 ImageLib::GetImage 会用同尺寸的 **`Zombie_boss_upperbody_.png` / `Zombie_boss_neck_.png`** 作为 alpha companion 做 ComposeAlpha（Portable ImageLib.cpp 1233-1263）。R163 的 startup_slice 只拷贝了 JPG，没有拷贝这两个 mask，JPEG 黑底被当不透明像素整块绘制。
   - `Zombie_boss_innerjaw.png` 是无 tRNS 的 palette PNG，纯黑区域原本不是图像；R164 按亮度对纯黑取 alpha（只用于这一个 innerjaw 资源）。
   - 在 `ReanimAssetLibrary.TryAttachImage` 的原始图加载阶段统一做 alpha companion 合成；另拷贝 ice 专用的 `Zombie_boss_eyeglow_blue.png`、`Zombie_boss_mouthglow_blue.png`。**assets_local 不入库，部署的 startup_slice 必须包含这 4 个新文件**（见 assets_added.txt）。
2. **吐球不是博士小本体、是机器人嘴**：
   - R163 的 `BossReanimRepair` 把 upright clip 的 13 条上体轨全部硬改为 frame382，是非原版补丁。原版 `Zombie_boss` 时间线本来就是稀疏的：idle/enter 仅腿/下身，head-enter 325-381 才把机身/头降下，head-idle/attack 才有头、颚、发光。**R164 已停用并删除 BossReanimRepair，恢复原始时间线。** 对照原版 5-10 攻略截图（3dmgame 275499_11 的 117/118 图）确认 upright 画面右侧只看到腿/脚。
   - 身体动画改为 **100Hz PhaseTicks 驱动**（不再让 AutoAdvance 和模拟时钟各自跑）；HeadSpit 在正常化时间 0.42 的接触帧触发，球出现在张开的机器人下巴左侧；driver 同帧切到 anim_laugh，球是机器人头/口部特效，不是 driver 的吐物。
3. **球大小/速度/深度/alpha**：
   - R163 固定 `FireballX -= 4` 是拍脑袋值，400px/s 约是原版的 20 倍；球还很小就飞出，故视频里像小黄点。
   - 原版 `GetTrackVelocity("_ground") = (x[after]-x[before]) * 0.01 * mAnimRate`。fireball/iceball 的 `_ground` 在 anim_form 段位移为零，anim_role 2fps 每 tick 约 **0.37px**（fire 与 ice 的逐帧 x 不同，逐帧数组从原 JSON 提取）。
   - anim_form 16f@16fps=100 tick 在 x=455 **原地生长**：fire 主图 169x169，sx 0.109→1.0（contact 截图约 18px；form 满帧恢复 169px 原尺寸）；anim_role 在 age=101 切换并循环，2fps。没有人为 scale override。
   - 初始深度：`BossHeadSpitContact` 用 `mRenderOrder+1`（boss mRenderOrder=ZOMBIE row2 offset4，即 port ZombieBody(2)+1 = 211）。role 开始后源码改 `MakeRenderOrder(PARTICLE, row, 0)`，port 映射 RowBandZ.At(row,70)。
   - `DrawBossFireBall`：base normal 组 → ADDITIVE 组 → TOP 组。fire 的 additive+superglow、ice 的 ice_highlight 现在从正常 player 隐藏，由同 Z 的 BlendMode.Add sibling 在 base 后绘制；正常图不再被 additive 重复叠亮。
   - ice 吐球时按 1051 Zombie.cpp 10132-10146，把 Boss_eyeglow_red/Boss_mouthglow_red 图片 override 为原始 blue 图；火球保持默认红色，吐球 clip 结束后清除 override。
4. **右下角僵王血条 HUD**：原版就是 `IMAGE_FLAGMETER` 进度条，不是新皮肤。
   - `Board::UpdateProgressMeter 5447-5460`：final boss 时 `width=150*(maxHealth-health)/maxHealth`（整数除法）；死亡/无 boss 固定 150。R164 在 `LevelRuntime.UpdateProgressMeter` 的普通波次早退前增加 boss 分支。
   - `Board::HasProgressMeter` 对 final boss 无条件 true，所以 **满血 width=0 也要显示空条**；`ProgressMeterHasFlags` 对 boss 恒 false（不画波次旗、不画僵尸头 cel）。
   - `LevelScene.DrawFlagMeter` 继续画 FlagMeter.png cel（600,575,158x27）+ 本地化 FlagMeterLevelProgress 名牌（638,589）；绿色条 width 驱动，右对齐从右往左增长（原版就是受伤越多越满）。`ProgressMeterVisible` 只在 Battle 且 (boss level 或 width>0) 为真，非 boss 行为不变。

## 额外还原的动画/机制细节

- **原版 BossSetupReanim 分组 + Board::AddBossRenderItem 深度**：不再用一个 ActorSprite 混画所有轨。
  - back leg（Boss_innerleg*）source row1 -> port row1/pool slot20；
  - front leg（Boss_outerleg* + Boss_body2）row3 -> slot21；
  - main（其余）row4/offset2 -> slot22；
  - back arm（Boss_innerarm* + Boss_RV*）row4/offset3 -> slot23（死亡时 row1）。
  - Stomp 的 animTime .25..0.75 内，targetRow=1 时 back leg 改 row2；targetRow=3 时 front leg 改 row4；其余时间按原行。实测主缩略：upright 的腿能出现在正确层次，head/spit 遮住植物。
  - **DrawBossBackArm 9714-9732**：DropRV 后臂偏移 (TargetCol*80, (TargetRow-1)*85 - TargetCol*20)；BungeesEnter/Drop/Leave 偏移 (TargetCol*80-23,0)。只动 back-arm player，其他层不动。
- **精确动画事件 tick**（1051 ShouldTriggerTimedEvent = normalized time；port 以 PhaseTicks 反算）：
  - anim_spawn_1(row0) 22f，其余21f@12fps；event .6 -> 110/105 tick；完 184/175（原 R163 写死105/175，row0 会漏尾帧）。
  - anim_stomp_1/2 31f（row0/1），3/4 29f（row2/3）@12fps；event row<2 .5 ->130 tick，row>=2 .55 ->133 tick；完 259/242（R163 写143/260）。
  - anim_bungee_1_leave 18f@18fps ->100 tick 完成（R163 150）。
  - anim_RV_1 38f@16fps，event .65 ->155 tick，完成238 tick（R163 208/320）。
  - anim_head_enter 57f@12 ->475 tick；HeadIdle before 500；after 300；head_leave普通45f@12->375。
  - anim_head_attack_1..4 40f@12fps，event .42 ->140 tick，完成334；**row4 / anim_head_attack_5 是43f**，event .42 ->151 tick，完成359。R163 固定142/338 对 row4 既早出球又切尾。
  - 吐球后的 HP=1：原版 HeadSpit 不立刻死；HeadIdleBefore/After 在 HP=1 走 **BossStartDeath**：切 HeadLeave 以 **24fps** 播 45f -> ceil(45*100/24)=188 tick，清冷/球，之后才进 anim_death。R164 增加了这条 retract→death 路径（Idle HP=1 仍直接 anim_death，和源码一致）。R163 的“HeadIdleAfter 下一 tick 直接死”已删除。
- **Boss 球/爆炸/踩踏原样边界**：火球 SquishAllInSquare 仍按原版 ball center PixelToGridX + FireRow drive_over（Spikeweed/Spikerock 免疫，普通植物压扁）；mower 仍是 fireX < mowerX < fireX+50 同行；踩踏/RV 是按原版格子范围的直 Squish。没有灰烬/爆炸范围改动。

## 主要改动文件

- `src/Presentation/Reanim/ReanimAssetLibrary.cs`：源图 alpha companion 加载 + innerjaw 黑键（仅无 alpha 图）。
- 删除 `src/Presentation/Reanim/BossReanimRepair.cs`（及 .uid），移除 LoadDefinition 调用。
- `src/Presentation/Actors/PlantZombieActors.Boss.cs`：四层 part player、tick 驱动身体/driver/球、原版 additives、蓝光 override、back arm 偏移、球深度。
- `src/Actors/BossComponent.cs`：逐帧 _ground 速度（`BossBallGroundTrack`）、FireballAgeTicks、原版 HeadSpit 分行 timer、其它 event tick 修正、HP1 retract death。
- `src/Actors/BossBallGroundTrack.cs`（新）：从原 JSON 提取的精确 fire/ice _ground x 数组 + GetTrackVelocity 等价公式。
- `src/Actors/ActorRenderOrderRules.cs`：boss actor root Z=0，四个 part player 自持原版 row-band slot。
- `src/Level/LevelRuntime.Update.cs` / `LevelRuntime.cs` / `LevelScene.cs`：原版 boss 血条（满血可见、HP 驱动、无旗/无头）。
- 临时探针 `src/Dev/R164BossProbe.cs/.tscn`；证据在 `docs/evidence/R164/boss/`。

## 验证

- **R164BossProbe（真实窗口 800x600，Engine.TimeScale=0 + 手工 rt.Step，确定性）**：`SUMMARY pass=89 fail=0`，退出0，无 ERROR/Exception。覆盖：
  - 四层 RGBA；upperbody/neck 角落 alpha0 中心1；innerjaw 角 alpha0；
  - Enter/Idle 原版稀疏；HeadIdleBefore 11 条 main 轨 + driver inline；idle 的腿部轨在分组 player 上；
  - 火 row2：contact=140、body=anim_head_attack_3、animTime=.420、driver=laugh、ball anim_form、Z=211；form100 tick 原地，age101→anim_role，Z=270；再20 tick dx=7.4（公式 expected 7.4），不是400px/s；
  - 冰 row4：contact=151、attack_5；blue 两个 override=true；iceball 资产；form 满尺寸；age101→role Z=470；总359 tick 才 HeadIdleAfter；override 清除；
  - additive sibling 材质 BlendMode.Add、同 Z、隐藏 base 正确；back arm RV/bungee 偏移数值；
  - HUD：全血0但可见，22000/40000→67，10000/40000→112；boss 无 flags；截图有绿色条；
  - R163 的 squish/cancel/exposure/charmed/freeze/clear/ash+armor 检查一并回归通过（freeze/clear 的计时按原版 retract 调整）。
- **Realtime probe**：`PVZ_R164_LIVE=1` 时 Engine.TimeScale=1，让真实 _Process 走 100Hz。实测 contact phase142 age2 body=.426->driver laugh/ball anim_form；1秒后 age108 x=452.41（原版约0.37px/tick）ball anim_role Z=270。`SUMMARY pass=2 fail=0`。
- **R163MowerProbe（headless）**：最终重建后重跑 `SUMMARY pass=53 fail=0`（日志 `docs/evidence/R164/boss/r164_mower_regression.log`）。途中一次重跑曾遇到并行代理正在改 Walker schema 导致的 actors.json validation failed（unknown parameter hasYuckyFaceImage）；该并发改动完成后已恢复通过。
- 构建：`dotnet build PVZGodotZP.sln -c Debug --no-restore` 通过（0 errors）。

## 原版对照截图索引（docs/evidence/R164/boss/）

- `r164_boss_idle_fullhp.png`：原版稀疏 upright（只腿），右下角空血条可见。
- `r164_boss_head_idle.png`：俯身完整机器人头，无黑块。
- `r164_boss_fire_contact.png`：contact tick 140，小 anim_form 在机器人下巴左侧，driver 在上方笑。
- `r164_boss_fire_form_full.png`：x455 原地长成 169px 原尺寸大火球。
- `r164_boss_fire_role_moving.png`：anim_role 缓移 + additive 高光。
- `r164_boss_ice_contact.png`：row4 冰球 + 蓝色眼/口发光。
- `r164_boss_ice_form_full.png` / `r164_boss_ice_role_start.png`：冰球满尺寸/role。
- `r164_boss_hud_full.png` / `hud_67.png` / `hud_112.png`：0 / 67 /112 宽度绿色血条。
- `r164_live_contact.png` / `r164_live_role.png`：真实 Engine.TimeScale=1 的证据。

## 未纳入本次改动的边界

- `BossHeadSpitEffect` 的独立口部火星粒子和 anim_role 循环中每10tick随机生成的 trail particles（PARTICLE_*_TRAIL 等）仍没有 port 的粒子发射器数据；球 reanim 本身及 additive 组已完整还原。
- 关卡开场 Intro 的镜头/音乐和 UI 其他层不属于本线；现有开场流程未改。
- 未提交 git（由 lead 统一提交/录最终视频）；工作树中还有其它代理并行修改（ActorSimulation/LevelRuntime.Waves 等），不是本线碰的。
