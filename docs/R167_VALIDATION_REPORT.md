# R167 矿工出土特效 / 解锁礼盒表现 / 杨桃溅射与索敌 / 标题真实预加载 验收报告

最终代码：HEAD 见 git log（基于 d6b80a1）。build 0 errors；干净 APPDATA 1-1 selftest 239/0；R165_MENU_SELFTEST 161/0；LEVELS OK 60/crossIssues=0。

## 1 矿工出土特效（按源码核对，no-change）
用户截图对应自然出土第0帧：Z_18 normal digger rise，X=9.729 state32→33 alt=-120。横带是 TodParticle DiggerRise 初始 burst（def emitterBoxX[-35,35], emitterBoxY[-14,-14]，anchor mPosX+60,mPosY+118 → 69.7,368；输出带 y≈354）；白帽灯是 digger body 因 GetDrawPos mBodyY=-alt=+120 被下移、只露头盔；小土堆=REANIM_DIGGER_DIRT @ (mPosX+13,mPosY+97)，z=mRenderOrder+1。全部按原版源码与数据；网上原版素材合成 GIF 的 f0 同构图。已核白天/夜/泳池陆行/屋顶坡/顶底行/磁铁拔镐上升；池水行 Digger 不可入池，无 Splash。结论：原版设计，未改坐标。证据 docs/evidence/R167/digger/（对比图与~40 张 shot）。

## 2 解锁礼盒发光/字幕/音效
- 发光：原版 Coin::Draw AWARDPICKUPGLOW 不用于 unlock present；其光来自 CoinGetsBouncyArrow→PARTICLE_AWARD_PICKUP_ARROW：AwardPickupGlow.png 176×176 + DownArrow.png 32×26（40tick 0→10→0 弹跳、tint）。CoinSprite 已对 PresentMinigames/PresentPuzzleMode 实现，画在礼盒下。
- 字幕：拾取=PRESENTOPEN，礼盒飞向 (35,487)，first distance<15 时 DisplayAdvice(UNLOCKED_MINIGAMES | UNLOCKED_PUZZLE_MODE, HINT_TALL_UNLOCKMESSAGE=500tick, band y476 h100, HouseofTerror28, (253,245,173), 75tick pulse, text -4) 一次。EN/CN 原表文本；字幕期间礼盒停留，500tick后清提示移除。未拾取时不再15s消失。
- 音效：掉落先 FOLEY_ART_CHALLENGE(type15 diamond.ogg，新转) 再 FOLEY_CHIME(94 chime.ogg)；拾取 FOLEY_PRIZE(71 prize.ogg 新复制)；落地无礼盒专属音。AudioDirector/FoleyCueTable 注册；日志各一次 audible=True。
- 验证：3-2 EN/CN、4-6 EN/CN 四组合 focused 31/0；菜单161/0；截图 docs/evidence/R167/unlock_present_fx/。
- 残余：原版 Coin::Collect 的 PARTICLE_PRESENT_PICKUP 星粒 emitter 参数未解码，未做（不拿近似冒充）；AwardPickupArrow 无淡出直接隐藏，随后 PRESENTOPEN；R166 flag 仍下一tick写。

## 3 杨桃屋顶溅射 & 全子弹溅射审计
- 根因：Star/Butter 的 splat 贴图写裸名 'Star_splats.png'/'Star_particles.png'，LevelAssets 加 images/ 前缀，但实际在 images/particles/ → null；同时 Star SplatOffsetX=0，原版 mPosX+12。修为 'particles/...' 与 +12。修后真窗 5-1 坡面 STAR 在 delta22.52 命中产生 diff d0 226px（原版4cel splat+3cel bits，20tick），d19=0。
- 系统审计后补：MELON 的 PARTICLE_MELONSPLASH 完全缺失（particles.json melonimpact 复刻 WinterMelonImpact，补 images/particles/Melonpult_particles.png 334×37 原版 hash）；LevelRuntime Family==Melon 按 ChillTicks 选 wintermelonimpact/melonimpact。FOLEY_MELONIMPACT 缺（cue62,pitch-5, melonimpact/2），按装甲有/无发 melonimpact + helmet cue；COBBIG 落点 splice 前先 FOLEY_SPLAT。ZombieAttachedPosition 补 MOTION_BACKWARDS localX-80 和 Snorkel/Dolphin WalkingInPool localY+60。
- 其余审计：Pea/SnowPea/Puff/Cabbage 贴图与实现已存在；Kernel/Spike/Basketball 原本无 DoImpact 粒子；Fireball JalapenoFire+splash、CobBig BlastMark+PopcornSplash、WinterMelon impact 既有保留。ZOMBIE_PEA 本作无定义未做。
- 证据 docs/evidence/R167/projectile-splash/；截图 after_star_slope_d4_x4.png, after_melon_hit_d3_x2.png。

## 4 杨桃南瓜壳内索敌 = 原版行为（no-change）
原版 Plant::FindStarFruitTarget(Plant.cpp843-895)：mRecentlyEatenCountdown>0→true；同排仅当 zombie rect right < mX+40 才开火（异排行角度窗，Boss col≥5例外）。
南瓜壳被啃时只有被咬的南瓜壳 RecentlyEaten=50，杨桃本体=0；僵尸右侧 body right=337 > 杨桃 centerX 240 → targetRule=False →不开火。真窗 600tick 星HP300/南瓜HP4000→3388；左来僵尸 targetRule=True→66tick发5粒；南瓜破后星本体被咬→eaten50→+264tick发5粒；无壳星被咬→+151tick发5粒。结论原版盲区，不修。证据 docs/evidence/R167/star-target/。

## 5 标题界面真实预加载 + 真进度条/花随草皮
- 原先标题条是假进度。新 StartupPreloader + AssetCache：Title Ready 即真实分帧预加载 2102 项 = 图片409 + locale美术78 + reanim定义106 + reanim纹理1315(逐张走原alpha/sanding管线) + 常用短音效157 + BMFont27 + wide10；约25%时间片主线程轮询，真实 loaded 驱动进度；旧花预演触发器全去掉，花只在草皮实际绘制宽度过11/32/54/72/91% 阈值才生成；没加载完/草皮没铺完不能点击。加载完成且草皮铺满才开放。
- 60fps实窗：2102/2102 failed0，CPU1.41-1.47s/墙钟5.15-5.20s，最大帧间隔16:9 38.8-39.5ms、4:3 57.1-58.6ms（只2-4帧>25ms）。花触发示例 1132/2102→1392→1561→1808→2006 之后才2102/2102 条满。
- 收益：240fps基线→最终：主菜单点击→selector ready 491.0→94.5ms(-80.8%)；changing scene→LevelScene _Ready 1255.3→593.9ms(-52.7%)；changing scene→NotifyBattleReady 1352.1→668.6ms(-50.6%)。60fps最终 menu prepare 89.6/91.4ms，scene→Notify 632.3/629.7ms。cold/warm独立进程两轮。
- 验证：1-1 selftest239/0、menu161/0、validate OK；4:3/16:9标题加载序列+主菜单+1-1选卡截图。证据 deliverables/R167_prefetch/README.md + evidence。

## 共享改动/注意
- 新增 src/Presentation/AssetCache.cs, src/UI/Startup/StartupPreloader.cs。
- 共享资产：Melonpult_particles.png、melonimpact.ogg、melonimpact2.ogg、prize.ogg、diamond.ogg等在 assets_local/generated（gitignore），必须随资源zip与PVZ_ZP。
- 本轮无独立“找茬”复核（上一轮机制保留）；已做各线真窗探针与集成 selftest/build。
