# R165 世界5找茬 + 小游戏 / 砸罐子 / 生存模式 验收总报告

最终代码：HEAD 73f429c（已 push）。build 0 errors；干净 APPDATA 1-1 headless selftest 239/0；--validate-levels LEVELS OK levels=60 ... crossIssues=0。

## 模式与选关
- 新增 ChallengeMenuScreen（原版 ChallengeScreen 三页；4:3 原版 Challenge_Background；16:9 用 MoreSettings 同款 WidescreenArt.DrawOriginalChallengeWide，content offset133；原版字体/颜色/坐标/瓷砖104x115/奖杯20-18-10/锁定/Back/Esc/hover/真实点击）。
- 三页：MiniGames 20格，仅3项可玩（MG-WALLNUT_BOWLING, MG-LITTLE_TROUBLE, MG-WHACK_A_ZOMBIE），其余17按原版锁定外观+明确未收录（不假可玩）；Puzzle 仅10个砸罐子（SP1..9+ENDLESS，5x2，下空白）；Survival 11项=5普通(Day..Roof)+5困难+唯一可见Pool Endless（r2c2）。原版默认不显示底部页签（ShowPageButtons仅 mTodCheatKeys），只保留显式 --challenge-cheat-pages debug（默认关）。
- 主菜单三石牌解锁可点；选关→LevelScene对应 id；结束/返回自动回原页；UserProfile ChallengeRecords；本轮按用户范围让3入口+3MG+10SP+11Survival都可直接点（原版解锁算法在数据/selftest保留、范围例外写明）。未实装17不进入。

## MiniGames（与冒险同类分开，非鲁莽复用）
- Wallnut Bowling: 20波、5类池、flags 9/19、原版20波预算末波不补missing；独立挑战名称/无Intro/预种；Yeti稀有池（AdventureFinished && AdventureClears>=2||Level>=40）。
- Whack a Zombie: 12波、第3卡 ICE_SHROOM（非冒险樱桃）、9墓碑、无Dave/铲子；关卡/结算。
- Big Trouble Little Zombie: 30波、flags9/19/29、原版spend36/64、0.5缩放/healthDiv4、池预览jitter、过场时间线6000/6550/8380；标题等。
- 奖杯/钱袋/金向日葵 fanout 金币、AutoCollect 排除FROM_PRESENT、ChallengeRecords记录、AwardScreen/钱袋、返回minigames页；154/154探针，失局4/4、watchdog PASS。

## 砸罐子（Scary Potter = Vasebreaker）
- P-SP-1..9 + P-SP-ENDLESS 10关完整；无mower、无铲子提示、固定CHERRY_BOMB；SP1 Dave 3000开场；SUN罐、Plantern、LEFTPEATER、右向豌豆；
- ENDLESS stage scaling/每10奖、四种奖励币 Rand100、fanout、Potted/Chocolate计数、连胜/死亡文案、HUD原版关名、Plantern真实全身僵尸、复通钱袋；ChallengeRecords/返回Puzzle。
- 独立找茬A：10关 coinDropEnabled 原版应为true（fresh profile 也会掉钱）已修；真僵尸fresh/finished 120? RNG同、掉币一致；125/0。
- 已知范围残：Zen Garden系统不在本工程，奖励只记Potted/Chocolate计数；Plantern为真实ReanimPlayer非缓存逐像素；Dave为在Battle中对话呈现。

## Survival（原版全部可选项 11）
- 5普通Day/Night/Pool/Fog/Roof（5阶段，每阶段10波5旗）+5困难（20波10旗）+唯一可见Endless=Pool (stage3)；其它Endless只原版LIMBO隐藏页，不列。
- SurvivalCatalog 独立(11)。原版InitZombieWavesSurvival/PickZombieType/权重、阶段选卡(必弹)、sun50、卡槽 min(6+purchases,available)、5阶段延续、500tick清场、5500/200倒计时、repick原版Intro时间线(500→Timeline0、选卡4000..4250、Ready...)、清场/墓地/屋顶花盆/雾左侧/泳池rasie、夜间末波额外墓、生存专属GameOver文案、首通奖杯/复胜钱袋/Endless无奖杯、AdventureClears。
- 独立找茬修复B：stage>=5 flags=2s+1（原版mCurrentWave仍20→GetSurvivalFlagsCompleted减1）→Garg/Zamboni caps与权重正确（stage4..8 flags 9,11,13,15,17；Normal4000..3370 etc）。
- 独立找茬修复第2轮：Redeye非旗波全阶段总数上限 allWavesCounts 被每波重置 → 移到循环外；stage5..12每100 seed 之前35/35/30/21等越界 → 全0；800 stage-seed全0越界。
- 奖杯统计仅Survival页计数（非全部ChallengeRecords）；clean selftest239/0。仍有一项未验证：stage>=1 snapshot自然完整 replay（测试用清场非Actions无法回放）；未冒充通过。

## 世界5屋顶R165找茬（除既有R162-R164签收）
- FIX: 5-10 漏原版 introduced BOSS：wave15 forcedBOSS spend0、wave29 FLAG后BOSS前GARG、introduction/zombie/points；5-10波 counts 与 oracle一致。
- FIX: 5-5 旗波缺 ADVICE_BUNGEES_INCOMING (500 tick)，补英文默认。
- FIX: 5-10 BGM Brainiac Maniac（原版 mainmusic.mo3 subsong8/order158合法渲染 brainiac.ogg 2,351,909B, sha…；track=brainiac切歌）。
- FIX: 通关后世界5重玩：WaveReplayRules/10关JSON opt-in，5-1 20波, 5-5 30波, 5-10 40波 BOSS@20,39+GARG；池49、Chooser自动锁3张、5-5 Dave 1304。
- FIX: 重玩奖励/结算：B1/B2/B4 (money bag/5 gold, no AwardScreen→next, 5-4 tap2 only；5-10 replay moneybag+credits override)。
- FIX: B3 5-10 Dave 2300 首通/重玩，mCrazyDaveTime+4000 / mBossTime=4000，bossEnter 13050、music 16500、ready 17050、battle 18880；R165探针99/0。
- 已知范围：B5非W5重玩 opt-in 未做；R164旧探针2条时序断言已诊断过期；R164BossProbe 87/2 not product regression（new BossIntro8/0）。
- CHECKLIST 未逐行重验项沿用R162-R164既有签收，不冒称复验。

## 独立找茬循环（直到无新项）
- 第1轮：build/selftest/menu83/validate/roof99/mower53；发现A coinDropEnabled false、B flags少1 → owner修 → 重测。
- 第2轮：发现 Redeye cap每波重置，A/B复测PASS；发现页签“缺失”经原版 ShowPageButtons 证实为误判 → UI按原版回退（默认无页签，24张截图hash不变）。
- 最终短复核 signoff：Redeye stage5..12 0/100越界，Oracle114/0；UI默认无页签、selftest144/0；build 0err；clean selftest239/0；validate OK。
- 残余：Survival stage>=1自然回放尚未端到端；C/D/E范围取舍（Puzzle 只10SP、原版锁门放开、16:9沿用原宽屏调用）已在报告。

## 证据
docs/evidence/R165/{roof-audit,survival,vasebreaker,minigame,menus,independent_verify_1,independent_verify_2,FINAL_VIDEO}。最终视频/索引在 DSH deliverables/R165_final_evidence_videos*。
