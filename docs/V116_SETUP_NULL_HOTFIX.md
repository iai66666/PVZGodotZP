# v1.0.16 热修：store-loot 5-10 BOSS presentation setup NullRef

## 定性
真实 NullRef，不是并发半成品。调用栈：LevelRuntime.AdvanceBossIntroTimeline → InitializeBossBattle → SpawnZombieActor → ActorSceneBridge.Spawn → Actor.Spawn → Actor.Bind → ZombieActor.OnBound → SetupBossPresentation。

v1.0.15 为 F wide-only 外臂拆分在 SetupBossPresentation 第179行直接调用 GetViewport().GetVisibleRect()；在 OnBound 时刻 Actor 尚未 AddChild/进入 SceneTree，GetViewport()==null，抛 NullReferenceException，被 Setup 的 catch 包成 “BOSS presentation setup failed: Object reference not set…” 并截断后续 Setup（包括 wide outer-arm split）。此 WARNING 在我们此前 v115/v116 wide 日志中已有（每次新建 boss 一条，共5条），之前grep漏掉；不是其它并行线造成。

## 修复（src/Presentation/Actors/PlantZombieActors.Boss.cs）
- 删除 Setup 内无条件 GetViewport() 调用，改 `TrySetupBossWideOuterArm(def, body)`：仅当 IsInsideTree() 且 GetViewport()!=null 才判定 visible width>800.5，并按原逻辑拆 Boss_outerarm*/Boss-outerarm*；不在树里时不标记 checked，留待首次 ApplyBossVisual（已在树内）lazy 重试。
- 新增 _bossWideOuterArmChecked（Reset重置）与 BossWideVisibleWidth() 安全helper；ApplyBossVisual 的 wide entrance offset 用该helper，不再直接 GetViewport()。
- 4:3 800宽：TrySetup看到≤800.5直接mark checked，不改任何 track/像素；wide：lazy拆分仍生效，Spawning offsetX=(width-800)*(1-phase/80)保持。

## 验证
- 原始 report 场景 store-loot V116GiftBossProbe（从 work/v116_gift_boss 复制到 src/Dev；tscn script path改成res://src/Dev）以 --resolution 1280x720 真窗重跑：exit0；V116GIFT DONE pass=25 fail=0；BOSS presentation setup failed 计数0；^ERROR/SCRIPT ERROR 计数0。日志：work/v116b_hotfix_giftboss.log（docs/evidence/v1.0.16/setup-null-hotfix/）。只余既存无关的 FinalWave/Rake reanim warnings。
- 全wide V114BossProbe（旧28+v11521+v11612）：SUMMARY pass=61 fail=0；BOSS presentation setup failed 计数0（修前5条）；wide outerarm lazy split仍生效（r4 t1无臂→滑入截图 timestamp 03:01）；build0err。日志：work/v116b_hotfix_wide.log。
- 热修仅改 src/Presentation/Actors/PlantZombieActors.Boss.cs；未commit。
