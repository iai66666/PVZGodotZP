# R154 用户反馈：小推车 / 商店木牌时机 / Intro10真实runtime（阶段报告）

基线 29ca687；未commit。先出的方案：W5_POOL_MOWER_INTRO10_STORE_PLAN.md。

## A PoolCleaner idle — 已修，真窗截图确认
- 根因：旧 live ReanimPlayer anchor 把 source 90x100 cached frame 内origin10,25与.8缩放误当root。源公式：cache内screen=.8*(10+.8*track)，effective .64；缓存top-left global=(mowerX−14,mowerY−alt−14)，故等效 ReanimPlayer root=(mowerX−6,mowerY−alt+6), Scale=.64。
- 修改 LevelScene.cs pool分支：仅 Idle且Land走poolIdle .64/−6/+6；Running/InPool/Down/Up保留原 live .8/−4/+11；land/roof未动。
- 真窗 R145MowerPoolProbe：baseline/旧 `mower/pool_cleaner_idle_full.png` vs新 `mower-fixed/pool_cleaner_idle_full.png` 与 `mower-fixed/mower_crop_x4.png`。旧轮中心约阴影右9px；新图阴影椭圆正位于两轮/车身下方居中，车体也缩为源cached .64大小。

## C Store木牌 — 已改时机，未做真窗点击probe
- 用户澄清不是运动慢而是开始晚。StoreScreenOverlay: 新 StoreSignStartTicks=0，StoreSignDropTicks=60，StoreOpenTicks=60（原50..110，120）。signT=(storeTime−0)/60，smoothstep与60tick时长/速度不变；其他元素入场/PrewarmVisuals/musicBeforeAddChild/Dave enter/hatch timer150均未动。
- 正常菜单商店：storeTime1木牌立即开始下落，tick60落定且IsInteractive解锁（由120提前60tick=0.6s）。Taco intro的_hatchTicks150仍独立保留，未放宽对话框/购买锁。
- 缺口：未新增真窗鼠标点击延时探针、未重跑旧R137/R132 store probes（它们有旧StoreOpenTicks120硬断言会需更新）；不能声称实测点击延时。

## B Intro10 — 已改走真实 LevelRuntime actor/bridge/弹道伤害，但表现层仍不完整
- 新 LevelRuntime.Intro10.cs：构造真实3-1 Pool definition/plan/runtime（seed0x1A10,真实ActorSceneBridge,LevelAudioBridge），准备模式移除constructor street preview后经真实Bridge.Spawn固定28+16；真实Step100 preUpdate；diorama Step只gated waves/rewards等，调用真实Bridge.Tick、RefreshHighGroundStates、EffectSystem advance、UpdateProjectiles（真实碰撞/伤害/命中粒子系统生成）。未复制旧弹道/命中代码。
- Intro10Scene：_Ready真实GameDataLoader+LevelLoader.Find(3-1)+LevelInterpreter.Interpret并 new LevelRuntime；LoadIntroBoard调用PrepareIntro10Diorama；StepBoardTick调用_runtime.Step；ProjectileLayer/Source与shadow改读_runtime.Projectiles；保留原StartupIntroOverlay timeline/logo/pan/flash/fade/music与TimeIntroEnd12–13.89s。
- Headless真场景 smoke（intro10-smoke2.log）：prepared terrain=Pool plants=28/28 zombies=16/16；preUpdate100 tick=100 active44 shots7 hits0；t=5900 active41 plants28 zombies12 shots85 hits146；t=11890 shots164 hits357；t=13890 shots193 hits519 damage519，之后正常handoff到1-1。由此证实真实LevelRuntime碰撞/伤害已经工作，不再是提前消失的旧sim。
- **未完成/风险**：①旧Intro10Scene的字段_private _projectiles/_rng/UpdateProjectiles等方法仍在文件中但已不参与Board tick（死代码，未按计划删除）；②真实runtime的命中粒子系统内部已生成，但Intro10表现层仍只有旧ProjectileLayer/shadow，没有接真实LevelScene的hit/splat粒子层与音效表现，因此“命中特效/音频与真正关卡一致”尚未达；③未跑新真窗截图/音乐回归；④addChild UI/旧Intro10 selftest未验证。

## 追加但本轮未做
- 商店换页实装（Next/Prev页数据/slots/已购售罄真窗）：未做。
- 购买确认弹窗按钮绿色：未做。
- 子弹顶部cull移到视口外：未做。

## 继续收尾（第二轮）
- Intro10 EnsureLayers 现调用 ProjectileParticleLayerInstaller.InstallRowLayers(_entityLayer,... ()=>_runtime.ProjectileParticles.RenderItems)，每Step QueueRedraw 真实runtime命中粒子层；音频由传入的真实 LevelAudioBridge 在真实 UpdateProjectiles/命中 cue 路径间接调用（未逐cue真窗测）。
- headless smoke3（build0）：prepared 28/28+16/16；t5900 shots85 hits147；t11890 shots164 hits358；t13890 shots193 hits520 damage520；无unhandled/exception；至1-1后后台进程已主动终止。
- 此轮未新增真窗800/1280截图或听音探针；旧死代码仍未删。

## Round155 收尾补充（未commit）
- 商店确认弹窗按钮：DrawDialogButton标签色由Colors.White改为StoreDialogButtonTextColor=(0,1,0)，normal/hover/OK/YES/NO及中文共用，按钮底图不改；未真窗截图。
- 商店换页：审查现码已存在完整 Next/Prev `HitChromeButton`/`OnChromePressed`→`ChangePage`→`StoreRules.StepVisiblePage`、VisiblePages页数、slots/GetStatus按_page、售罄status；非空实现。本轮未改、未补真窗换页验证，不能声称实装新功能。
- 子弹顶部边界：StarProjectile.ExpiredAfterMotion Y<40→Y<-80（中心远出600px视口顶部；16:9纵向同界），底部Y>600及命中/落地判定顺序未改。Core旧R150 pin更新为Y41/42仍存活，-79→-82.33才回收，并测16:9 window不提前；Core2066/0含新增2 pricing tests。
- SurvivalEndlessPricing（Core新规则入口）：仅isUpgradePlant&&isSurvivalEndless时 `GetCurrentPlantCost=baseCost+alreadyPlantedSameType*50`，普通Adventure永远baseCost；显式flags不读取不存在模式。测试覆盖正常升级/非升级/普通关。未接实际生存模式（项目无可玩生存），未改变普通关价格。
- 未完成仍：Intro10旧sim死代码删除与真窗800/1280粒子/音频/受击验证；C点击probe/旧store probes；换页真窗；绿色真窗；cull真窗探针。
- 最后门禁：build0，Core2066/0。

## Gates
build0; Core2064/0; validate0 crossIssues0; LevelScene selftest239/0; git diff --check0。
改动：src/Level/LevelScene.cs, src/UI/Menus/StoreScreenOverlay.cs, new src/Level/LevelRuntime.Intro10.cs, modified src/Level/LevelRuntime.Advance.cs, src/Level/Intro10Scene.cs；docs plan/report。