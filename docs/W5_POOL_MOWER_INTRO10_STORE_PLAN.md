# 新反馈三项 — 实施方案（先方案后实现）

> 基线 29ca687。本文件先落方案；另写最终验证报告。范围：泳池小推车视觉、Intro10真实runtime、商店木牌时机/输入。

## A. 泳池 PoolCleaner 阴影/本体（只动 pool idle）

疑点：现 shadow 公式直接来自 LawnMower.cpp295-315；用户反馈说明真正可疑的是本体 screen anchor，不是 shadow。现 body 用 live ReanimPlayer 放 (MowerX−4, mowerY−alt+11)，该算式把源 ReanimatorCache::MakeCachedMowerFrame(POOL) 的90x100缓存buffer位置当成了 reanim root位置，且直接画live anim_land而非缓存首帧。

源精确建模：
- MakeCachedMowerFrame POOL：90x100缓存；Graphics scale=.8；DrawReanimatorFrame(10,25,anim=none,VER_NORMAL)，即缓存内 reanim 位于10,25并受.8缩放。
- DrawCachedMower：在aMowerGraphics内画缓存于 (thePosX−20,thePosY)；idle时 LawnMower.cpp323-336 设 mTrans=(mPosX+6,mPosY−alt−33)，调用 DrawCachedMower(...,0,19)。
- 因而先把 pool 本体改为按源缓存首帧几何：建立独立缓存 raster（90×100，reanim origin10,25，scale.8，首帧与源默认frame一致），body顶层位置=mowerX+6−20,mowerY−alt−33+19=mowerX−14,mowerY−alt−14（缓存90×100，不二次缩放）。阴影维持源 top-left(mowerX−24,mowerY−alt+39,86×36)。以可见 ink bbox 核对 body底部中心 vs shadow ink中心及原版参考图；若实际源首帧ink与缓存空边导致等效shifted，记录实测，不再用coder center==shadow center自证。
- Running/in-pool/up/down仍走 live ReanimPlayer（源triggered路径），land/roof body不动；只改POOL idle缓存表现。
- 验收：800/1280真窗3-1（拥有PoolCleaner）截图+图像ink bbox/中心数值；同屏原版参考图目检；旧mower探针回归；加入pin及land/roof位置不变量。

## B. Intro10改接真实 LevelScene/LevelRuntime

不再保留 Intro10自己的 IActorSceneHost、_rng/_projectiles/_nextProjectileId、UpdateProjectiles、手写命中/伤害；这些删除。

### 架构
1. Intro10Scene 只保留 cutscene director/时间线：固定 Intro10Definition(28 plants/16 zombies)、StartupIntroOverlay presents/logo/pan/flash/fade/音乐、13890ms TimeIntro_End与StartupTransition。表现层由内嵌真实 LevelScene提供（3-1 pool），不再自绘diorama actors。
2. 为真实 LevelScene 增受控 IntroDiorama 入口（不改普通关卡路径）：实际走 GameData/LevelInterpreter 的3-1 pool definition/plan → 正常构造 LevelRuntime/真实ActorSceneBridge/真实 Actor/Projectile/particle/audio layer → 进入 diorama模式。复用真实ActorSimulation、Shooter/ProjectileMotion、真实碰撞hitbox/Damage/ApplyDamage/Burn/death/projectile removal、LevelRuntime.UpdateProjectiles → ActorSceneBridge events → LevelScene hit/splat/impact particles/audio/projectile visuals、现有LevelScene ActorNode/投影层/音频动画更新。无独立sim副本。
3. Intro diorama模式只做必要流程闸门：禁用普通选卡/Dave/波次/天降阳光/胜负进度/铲子输入，锁定真实3-1池地形；不修改战斗碰撞/伤害/粒子/音频代码。用 Phase=Battle 真实Step驱动；UpdateBattle对Intro跳过waves/awards/progress，保留actors/projectiles/effects。
4. 固定内容：通过真实 Bridge 按 Intro10Data 顺序 Spawn 28植物+16僵尸（真实definitions/components）；使用该模式固定seed/RNG流；spawn后执行恰好100真实 runtime Steps作为preUpdate（日志计数器）。随后按原100Hz CutScene时钟驱动真实runtime，直到13890ms；若内容提前清零不结束，仍按时间线overlay handoff。
5. 呈现：真实LevelScene的Stage/实体/投影层在世界节点；Intro overlay的board背景/旧street/diorama不重复画。保留overlay的presents/logo/foreground flash/fade/sod/house/音乐与TimeIntroEnd；pan只作用于真实LevelScene世界root同一原常数。HUD/GUI隐藏且不接收input。旧 StartupIntroOverlay._Draw 可增 BoardRenderingSuppressed 模式（仅保留black/presents/logo/flash/fade/foreground），旧Intro10Data不删。
6. 兼容层：保留Intro10Scene公开properties for old selftest/probes (Tick/Layout/Rng?/ActiveActorCount等)从真实runtime读数；更新自测/新probe断言不再有私有Projectile list。删除只被旧实现用的重复代码与旧IActorSceneHost方法；不删除数据/过场timeline字段。

### 验收
- 真窗 Intro10正常路径：日志 counts=28/16, preUpdate=100, timeline fields/presents/logo/pan/flash/fade/music handoff保持；截图与旧一致阶段。
- 专项probe：固定内容数/真实runtime actors；真实projectile hit产生damages、命中特效节点（非只语义计数）、音效cue；同一命中的collision不再提前消失；与真实3-1 LevelScene同类型actor hitbox一致。
- 回归：Intro10旧selftest/相关World tests、LevelScene selftest、validate、双窗。若整块LevelScene嵌入风险大则用其真实runtime+bridge给现有overlay actors绘制，但绝不恢复手写sim。

## C. 商店木牌开始太晚修正（不改下落速度）

用户更正：下落运动速度没被投诉；木牌开始时间too late，其他元素已到位木牌未启动，buttons也仍被入场guard挡。
- 实测（真窗/固定tick时钟）记录 Dave enter、storeTime、hatch timer、signT start/end、IsInteractive/按钮enabled 与首次可点击tick；找出木牌 start(当前storeTime50)与其它ready的gap及实际input gates(StoreOpenTicks120 / _hatchTicks150)。
- 对齐开始时机：提前木牌起始tick到与其它in-store元素到位时一致；保持 sign duration=60 ticks 和 smoothstep 不变（不改速度）。不改PrewarmVisuals、music-before-AddChild、Dave入场速度、hatchback计时语义。
- 解锁随真实过场结束：让button/interactive guards统一由实际开场结束条件决定（sign完成/hatch timer开放实际时点）；如果 _hatchTicks 的150比视觉sign结束晚，则把输入启用从无必要余尾解耦，但继续保留hatchback视觉timer自身时长/音效；不放宽对话框/购买禁用。
- 验收：真窗用真实鼠标事件在木牌落定/首个可交互帧点击from store to menu/back，测从首次可见/要求退出的wall/tick延时；期望不再数秒等待。音乐首音仍先预加载→注册→AddChild，记录music call/prewarm ms与sound started count；旧store probes/回归绿。

## 执行顺序
A mower → C store（可测可快速）→ B Intro10结构替换与回归。每项真窗截图/日志/代码差异写最终报告；不 commit。