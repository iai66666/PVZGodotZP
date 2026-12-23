# 存档回放兼容与 Golden Gate（r99）

状态：**长期回归契约**。从 r99 起，任何改动 `LevelRuntime` 构造函数、`Step()`、动作回放、奖励/Dave/金币/波次 RNG 来源的提交，都必须先让下面的 golden gate 全绿。

- 冻结快照协议：`LevelMidlevelSnapshot.CurrentVersion = 1`（**未变**；r99 没有给格式加版本号，也没有改存档实现）。
- Fixture：`tests/fixtures/saves/`（30 个 golden payload + 1 个 known-incompatible 反例）。
- Manifest：`tests/fixtures/saves/golden-manifest.json`（seed / phase / target / actions 摘要 / expected / behaviorHash / 来源）。
- 回放探针：`src/Dev/SaveGoldenProbe.cs`，headless：`godot --headless --path . -- --golden-saves`。
- 纯合约测试：`tests/PVZGodotZP.Core.Tests/SaveGoldenManifestTests.cs`（`dotnet test` 自动跑，不需要 Godot 或原版素材）。

## 1. 为什么存在

中期存档不是整块 Board 序列化，而是 `LevelMidlevelSnapshot`：`Seed + TargetTick + Actions[]` 加若干用于校验的摘要。恢复 = 用同一 seed 构造一个全新的 `LevelRuntime`，按同一 tick 流重跑 `Step()` 与录制的用户动作，再对 phase / tick / sun / plants / wave / cards / Dave / award 等摘要逐项校验。

因此旧存档能否继续读取，完全取决于**重放确定性**：所有构造时/每 tick/每个 action 对共享 `Mt19937` 的消费顺序、tick 语义、动作语义、数据表（关卡、波次、卡片费用、Dave 脚本）都变了，旧 payload 就会回放失败或恢复成不同状态。只测「今天新保存的存档能读」发现不了这个问题；这个 gate 用真实历史 payload 从 r14/r69/r70/r85/r88 一路冻结到当前，防的就是这种漂移。

## 2. 怎么跑

```powershell
# 需要 Godot 4.8 mono 与 PVZ_EN_DIR / PVZ_CN_DIR 指向原版素材（与普通探针一致）。
# 探针不读取 UserProfileStore、不碰 user://profile.json，也不需要 PVZ_PROFILE_PATH。
pwsh tools/save_golden/run-save-golden.ps1 -GodotBin D:\all\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe

# 等价直接调用（Boot 的 --golden-saves 钩子会切到 SaveGoldenProbe.tscn）
godot --headless --path . --fixed-fps 60 --mute -- --golden-saves
# 或显式场景（不需要参数也行）
godot --headless --path . -- --scene=res://src/Dev/SaveGoldenProbe.tscn -- --golden-saves

# 只验证 manifest/哈希/动作摘要/覆盖/隐私（不需要 Godot；CI 的 dotnet test 已包含）
dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --filter FullyQualifiedName~SaveGoldenManifestTests
```

探针退出码：`0` = 全部 golden cases 通过；`1` = 金丝雀不匹配/回放失败；`2` = 探针自身异常。最后一行是 `GOLDEN SAVE SUMMARY pass=30 fail=0`。

常用调试参数：`--golden-only=id1,id2` 只跑指定 id；`--golden-report=<abs path>` 写逐 case 的 actual 报告；`--golden-manifest=<path>` 换 manifest。`--golden-record=<path>` 只用于**新增** case 的 bootstrap（跳过 expected 对比，输出 observed JSON），绝不能对已有 case 盲目使用；正确流程见 `6。

## 3. Fixture 里有什么（30 个 gate case）

| 类别 | 数量 | 来源 / 说明 |
|---|---|---|
| r14 最早 payload | 2 | `work/r14-level/*.json`：缺 Foley、金币计数器、Dave、ChooserSelection 属性（TryParse 缺省兼容）；一个空动作、一个 select×3/cancel×2/plant×1 |
| r85 1-1 奖励 | 2 | `work/r85-reward-exit/runs/{leave-landed,base-close}/profiles/profile.json`：奖励卡包已落地，`LevelAwardActive/Landed=true`，441/445 个 ActorEvent；后者是 app-close 保存且带 1 条 legacy FoleyLiveVoices |
| r69/r70 回归产物（pre-r90） | 15 | `work/r85-reward-exit/runs/reg-r69|reg-r70/out/profiles/*.json` 与 `work/r88-regress/runs/r70wallet/out/profiles/flip7_yes_03.json`；覆盖 1-5 铲子教程、2-1..2-9 的 Dave first/upsell tier7/tier8、whack 基线、2-6 wallet(525) 等 |
| r88 whackresume 根快照 | 2 | `work/r88-regress/runs/whackresume/out/whack25_{hammer_snapshot_t705,loot_snapshot_t3618}.json`：hammer 命中 / 22 个 hammer 动作 + 66 events（掉落与阳光 RNG） |
| 真实会话副本 | 1 | `work/r85-reward-exit/real-profile-2110.json` 的 2-7 payload（14 解锁 / 2 植物 / 5 动作）；**只取 payload 与数值/解锁上下文**，不复制姓名、档案 Id、路径 |
| r99 HEAD 补齐基准 | 11 | 1-2/1-3/1-4/1-6/1-7/1-8/1-9/1-10/2-10 的 Battle 基准，以及 1-8 / 2-1 的 Chooser 6 卡基准；由生产 runtime 在 HEAD 802fc35 上捕获，**不是**历史 payload，manifest `provenance.origin=head` 明确标注 |

合起来恰好覆盖 **1-1..1-10 与 2-1..2-10 全部 20 关**，`Battle` 与 `Chooser` 两种 phase，动作类型有 `select/cancel/plant/sun/chooser/shovel/dig/hammer`，以及 `no-foley-fields` / `no-dave-binding` / `no-chooser-selection` / `no-coin-counters` 四类历史缺字段兼容（见每个 case 的 `compat`）。

关键高价值 case：
- `1-1-reward-landed-r85`、`1-1-reward-close-r85`：1-1 奖励态（landed、seed=SUNFLOWER、`awardKind=seed`），回放不能丢奖励/错位。
- `2-1-chooser-legacy-r85`：r85 的 Chooser 阶段旧 payload（**没有 ChooserSelection 属性** → 旧行为=空选择恢复，`RestoredChooserSelection=[]`, `ChooserRequiredCount=6`）。
- `2-1-chooser-six-r99-head`、`1-8-chooser-six-r99-head`：Chooser 冻结阶段带 6 张 `ChooserSelection`（r90 加的字段）的恢复摘要；`2-1` 带 Dave first-201，`1-8` 是无 Dave 路径。
- `2-5-whack-hammer-r88`、`2-5-whack-loot-r88`：hammer 动作与掉落 RNG 的事件摘要。
- `2-7-real-profile-r85`：唯一真实会话副本，无 Dave 绑定，6 张 chooser 动作重放 + 2 株已种植物。
- `2-6-dave-wallet-r70`：Dave YES 钱包 600→525、purchases 1；回放重用同一 context 钱包，不得重复扣款（`walletCoins=525`）。
- `1-8-battle-r99-head`（seed=424242）、`2-10-battle-r99-head`（seed=987654321）：非默认 seed，防「runtime 默认 seed 恰好=20261213」掩盖没传 seed 的回归；2-10 同时是 conveyor 关。

历史来源缺口（诚实记录）：r90 after-flow 的 6 张选卡 payload 在 Continue 时被游戏清槽/覆盖，**原始字节没有留档**（stdout 只有 `bytes=874`、`tick=681`、6 张 id 的摘要）。所以 6 卡 Chooser fixture 是 r99 HEAD 重新捕获（`2-1` 是 tick=675 的等价 runtime 状态，字节数 874、卡序相同），不是伪造成 r90 原文件；r90 的 UI 层保证仍由原 `ChooserSelectionR90Probe` 回归承担。

### Manifest 字段

`cases[]` 每个包含：`id,title,levelId,phase,seed,targetTick,timelineTick,battleTick,fixture,payloadSha256,payloadBytes,context,provenance{origin,era,source,savedAt,notes},compat[],actions{count,byKind,firstTick,lastTick},expected{...}`。
`contexts{}` **只**有 7 个白名单字段：`unlocks,adventureFinished,purchases,level,coins,coinsEarnedTotal,didntPurchasePacketUpgrade`（原捕获 profile 的游戏状态快照；没有姓名/Id/邮箱；Core 测试会拒绝非白名单 key）。
`expected` 摘要包括：`phase,tick,timelineTick,battleTick,sun,plantsPlaced,waveIndex,waveCount,selectedCard,sunCollectedCount,coinsCollected,levelCoinsCollected,diamondsCollected,coinDropMoneyCount,coinDropSunBurstCount,droppedFirstCoin,walletCoins,chooserSelected,restoredChooserSelection,chooserConfirmed,chooserRequiredCount,awardActive,awardLanded,awardCollecting,awardKind,awardSeedId,daveVariantId,daveEvent,daveTutorialState,plantCount,plantDigest,cardDigest,eventCount,eventDigest,rngStateHash,stateDigest,behaviorHash`。

## 4. 探针对每个 case 到底验什么

1. 读 fixture **原始字节** → `SHA-256 == payloadSha256` 且长度一致（任何改写旧 payload 都会挂）。
2. `LevelRuntime.TryParseMidlevelSnapshot(payload, out snap, out err)` 必须 true，且 `Version==1`、`LevelId/Phase/Seed/TargetTick/TimelineTick/BattleTick` 与 manifest 一致；`actions.byKind/count/firstTick/lastTick` 也从 payload 现算交叉校验。
3. 用 manifest 的 `context` 建 `SeedChooserProfile`，调用 `new LevelRuntime(..., seed: snap.Seed, playerName:"Golden", deferStartupAudio:true, chooserProfile:ctx, chooserPolicy:ResolvePolicy(level.Chooser?.Policy,null,null), walletCoins:ctx.coins, purchases:ctx.purchases, coinsEarnedTotal:ctx.coinsEarnedTotal, daveResume:snap.Dave)`。**policy 固定只看关卡数据，故意忽略宿主环境变量 `PVZ_CHOOSER_POLICY`**；不读/写任何 user profile。
4. `ReplayMidlevelSnapshot(snap, out err)` 必须 true（其内部也会校验 phase/timeline/battle/sun/plants/wave/selected/coins/drops/Dave captured state 等）。
5. 回放成功后计算 actual 并与 `expected` 全字段比较：
   - **phase/sun/plantsPlaced/waveIndex/waveCount/cards**：见 expected 字段；`chooserSelected`、`restoredChooserSelection`、`chooserConfirmed`、`chooserRequiredCount` 单列。
   - `plantCount/plantDigest`：`bridge.SnapshotActors()` 中 `IsPlant && IsAlive` 的完整 ActorSnapshot 行按 Handle 排序后 SHA-256。
   - `cardDigest`：chooser enabled/required/pool/selected/confirmed/restored/autoCards + 每个 `BattleCardState` 的全部字段（CardId/SeedId/SeedIndex/ActorId/Cost/RechargeTicks/CooldownTicks/ShowPrice/FromConveyor/OffsetX/Active/Ready）。
   - `eventCount/eventDigest`：`runtime.ActorEvents` 顺序的 `Kind|ActorId|Value|Text` 行 SHA-256（覆盖事件数量与顺序）。
   - `rngStateHash`：`runtime.Rng.StateHash()`（16 位大写 hex）。**只要共享 RNG 消费顺序变了，它就会变**。
   - `stateDigest`：对一份 canonical state 文本做 SHA-256。文本含全部数值字段（sun/spendable、coins、drops、sky sun、wave 倒计时、health、tutorial、award、Dave、chooser、Shovel 等）、`#wavePlan`（预生成波次表逐项 id）、`#battleCards`、`#suns`（SunToken 全字段）、`#projectiles`、`#actors`（**全部** ActorSnapshot 字段按 Handle 排序：血量、护甲、冰、mind-controlled、phase、body span…）、`#events`、`#phaseLog`。
   - `behaviorHash = Sha256("r99-save-golden/1\nstate="+stateDigest+"\nrecapture="+recaptureJson+"\n")`。`recaptureJson` 是回放后 `TryCaptureMidlevelSnapshot` 的序列化，但把唯一故意不稳定的 Foley 字段归一化：`FoleyReleases/FoleyPending/FoleyLiveVoices = []`、`FoleyCapturedUnixMsec = 0`（Chooser 阶段把 `RestoredChooserSelection` 传回作为 `ChooserSelection`）。因此**快照 schema 本身（字段顺序/新增字段/默认值/ChooserSelection 恢复）的变化也会改 behaviorHash**。

30 个 case 的 `behaviorHash`、`stateDigest` 全部互不相同；`rngStateHash` 25 个不同值（相同 tick 的 r69 场景共享 RNG）。

## 5. 冻结规则：怎么防回放格式 / RNG 顺序破坏

**不要为了让红灯变绿而改旧 payload 或旧 expected。** 先看失败类别：

- **解析/校验失败**（`TryParse` false、未知 action kind、版本不支持）：说明你改了协议/校验规则。`Version` 仍为 1 时，旧 v1 payload 必须保持可读。不能通过收紧 v1 校验来排除历史 payload；若真的必须破坏性变更，走 `6 的 version 升级+迁移，绝不能直接改 `CurrentVersion` 让旧档静默失效。
- **回放失败**（某 tick action 被拒、phase/tick/sun/plants/wave/cards 不一致）：说明 tick 语义、动作语义、数据表或 RNG 顺序坏了。先用 `--golden-only=<id> --golden-report=...` 定位 case，对照 git diff 找引入点；**不允许**通过改旧 expected 或伪造旧 fixture 通过。
- **只有 `eventDigest/stateDigest/behaviorHash/rngStateHash` 变了，而 summary 字段全绿**：说明还有隐藏状态/事件/RNG/帧内顺序漂移（很可能在每 tick 的 RNG 消费、sprite 无关的 simulation 字段、ActorEvent 顺序或 recapture schema）。同样先定位；确认是预期行为改变才进入「受审计的重新冻结」。

### 需要升级版本 / 迁移的情形（破坏性）

以下任一情况 **必须** `CurrentVersion` → 2（或显式 v1→v2 迁移层），不得只改 expected：

1. 改 `LevelMidlevelSnapshot` 已有字段的名字/类型/单位/含义（例如 `TargetTick` 从全局 Tick 改为 BattleTick，或 `Seed` 含义改变）。
2. 删除/改名/改变已有 `LevelResumeAction.Kind` 的语义或参数布局（`AtTick,Kind,A,B,C,X,Y,Items`），或 `ApplyResumeActions` 对同一动作的接受条件变化（如 hammer 命中测试）。
3. 旧 tick 上新增/删除/重排共享 `Mt19937` 消费（构造器 grave→wavePlan→…、Step 中任何新随机、预览/阳光/掉落/音效 Foley 的共享 RNG、action 内的 RNG）。**RNG 顺序是存档格式的一部分**。
4. 修改影响重放结果的数据表/规则（关卡 JSON 的 initialSun/cards/Dave 时间线/波次、植物费用/冷却、伤害、掉落概率、金币规则等）。
5. 新增强制字段（缺少就无法恢复），或改变缺失默认值的语义（例如把「旧 ChooserSelection 缺省=空选择」改成「缺省=自动选满」，把旧 Dave null 重新解释，把 Foley timestamp 0 的迁移口径改掉）。

兼容地**追加可选字段**（新字段在旧 payload 缺省时走原逻辑）可以保持 `CurrentVersion=1`——r66 金币计数、r69 `Dave`、r90 `ChooserSelection` 都是这么做的。但注意：这会改变新增字段后的 `recaptureJson` → 既有 `behaviorHash` 会变；这是需要显式审计的 additive contract update：确认所有旧 summary 仍绿、旧 payload 字节未改，然后在同一提交里更新 manifest 的 expected（由 reviewer 检查 diff 只有新增字段/哈希变化）并写清兼容性结论；不要顺带改 `Version`。

### 推荐迁移做法（真的必须破坏兼容时）

- 保留旧结构/旧 pipeline 的 v1 读取与回放路径（或 `MigrateV1ToV2`），v1 fixture 继续按旧规则回放；新保存写当前版本。
- `TryParseMidlevelSnapshot` 面对旧 `Version` 必须显式分支：能无损迁移→迁移后回放；不能迁移→**fail-closed** 给出明确错误（LevelScene 已有清槽重开兜底），不能静默错读。
- 同一 PR 里：旧 fixtures 原字节不动（继续必须过），新增 v2 fixtures；给 v1→v2 和 v2 回放各加 case；`SaveGoldenManifestTests` 里显式断言 `Version` 分支。不要用批量 `--golden-record` 覆盖旧 expected 来「让 CI 绿」。
- 纯展示/表现层改动（reanim、字体、颜色、音量）不应动 simulation digest；若动了，说明你意外改了 simulation state，先排查。

## 6. 新增 fixture / 有审计地更新 expected

1. 把**原始** payload 字节原样放到 `tests/fixtures/saves/payloads/<id>.json`（不得 pretty-print/改 key 顺序/改空白）；在 `golden-manifest.json` 的 `cases` 增加条目：`seed/phase/tick/timelineTick/battleTick` 取 payload、`payloadSha256` 取字节 SHA-256、`context` 追加最小 7 字段 context、`actions` 由 payload 的 Actions 统计、`provenance.origin` 只能 `legacy`（真实历史）或 `head`（本 HEAD 捕获，写明方法），`compat` 用缺字段标签。
2. 新增的 HEAD 基准要尽量包含非默认 seed、非零动作（select/plant/sun）、Chooser 6 卡等；新增 legacy 时保留来源文件与原始 `SavedAtUtc`（见 manifest `provenance`）。**禁止**把用户真实姓名/邮箱/profile Id 写进 fixture/context。
3. 先跑 `godot --headless --path . -- --golden-saves --golden-only=<new-id> --golden-record=build/observed-new.json` 得到新 case 的 actual（如果 manifest 中它的 `expected` 为空，record 模式不会比较）。用 `--golden-only` 限定新 case，避免顺带覆盖旧 case。
4. 人工审阅 `observed-new.json`（phase/sun/plants/wave/cards/rng/eventCount 与业务预期），再把**该新 case** 的 expected 合入 manifest。`--golden-record` 只写你指定的文件，不会自动改 manifest。
5. 全量跑 `dotnet test` + `--golden-saves`；再在 `work/r99-save-golden/REPORT.md` 记录命令、退出码、pass/fail、关键 hash。

本轮生成辅助脚本保留在 `work/r99-save-golden/`：`build-manifest.mjs scaffold|merge`、`inventory-*.ps1`、`run-golden.ps1`、`golden-observed.json`（本地过程证据；work/ 不入库，长期规则以 docs + manifest + tests 为准）。

## 7. Known incompatible（冻结「当前不回放」的事实）

`work/whack-resume-r55/whack25_loot_snapshot_t10178.json`（2-5，r55 时代，`target=10178`，78 个 hammer 动作）在 HEAD 的 `ReplayMidlevelSnapshot` **在第 5522 tick 被拒**：`'hammer' rejected at tick 5522 (a=0,b=0,c=0,x=632.000,y=257.500)`。这是 r55→HEAD 间锤击/命中语义真实漂移的结果，不是本 gate 要假装通过的东西。

- 它被单独放在 `tests/fixtures/saves/known-incompatible/2-5-whack-loot-r55.json`，manifest 的 `knownIncompatible[]` 固定其 SHA-256、context 与拒绝原因，**不进入** `cases` 计数。
- 探针默认仍会用相同 context 尝试回放并在 stdout 打印 `GOLDEN SAVE KNOWN-REJECT id=... rejected=true error=...`（不改变 pass/fail 退出码）；如果将来它变成可回放，会打印 `replay=true (now supported; promote ...)`。
- 若有意修复它：按 `6 把它**提升**成正式 case，人工审阅 expected 后再删除 `knownIncompatible` 条目；不要只改 reason。

## 8. 本轮验证基线（2026-12-18，HEAD 802fc35 + 本提交）

- `dotnet test tests/PVZGodotZP.Core.Tests/PVZGodotZP.Core.Tests.csproj`：全量 **1151 passed / 0 failed / 0 skipped**（本轮新增 6 个 `SaveGoldenManifestTests`；其余为既有 + 其它代理并发新增的测试）。
- `dotnet build PVZGodotZP.csproj`：0 errors（原有 nullable warnings 不变）。
- `godot --headless --path . --fixed-fps 60 --mute -- --golden-saves`：`GOLDEN SAVE SUMMARY pass=30 fail=0`（约 39 s），`golden-gate-run/stdout.log` 有 30 条 `GOLDEN SAVE PASS`。
- 既有探针未改代码：R69DaveResumeProbe、R70WalletSyncProbe、ChooserSelectionR90Harness/R85 harness 原样保留；本轮只加文件 + `src/Boot/Boot.cs` 9 行 `--golden-saves` 钩子。
- 既有探针复跑（独立 run 目录，隔离 APPDATA/PVZ_PROFILE_PATH）：R69DaveResumeProbe **207/207 pass**（headless，118.3 s）；R70WalletSyncProbe **83/83 pass**（44.8 s）。R85/R90 harness 源码未触碰、本轮未重跑。
- 生产代码改动：**没有改** `LevelRuntime*` / `LevelScene*` / 存档版本。

`src/Boot/Boot.cs` 新增：在 `--scene` 钩子之后，`--golden-saves` 时 `CallDeferred("change_scene_to_file", "res://src/Dev/SaveGoldenProbe.tscn")` 并 return；正常启动/其它 CLI 不受影响。

### 复跑 / 回归覆盖

```powershell
# 1) pure contract tests
dotnet test tests/PVZGodotZP.Core.Tests/PVZGodotZP.Core.Tests.csproj --filter FullyQualifiedName~SaveGoldenManifestTests
# 2) replay gate
pwsh tools/save_golden/run-save-golden.ps1 -GodotBin <path to Godot_..._console.exe>
# 3) 既有探针（代码未变，可照旧命令跑）
#    R69DaveResumeProbe: Godot_console.exe --headless --path . -- --scene=res://src/Dev/R69DaveResumeProbe.tscn --r69-out=<dir>
#    R70WalletSyncProbe: 真窗 R70WalletSyncProbe.tscn --r70-out=<dir>
#    R90 chooser/R85 reward harness: 见 work/r90-chooser-selection/REPORT.md、work/r85-reward-exit/REPORT.md
```

## 9. r141 F-08 转场 tick 增量字段（additive，2026-12-24，HEAD=3f30b15 工作区）

- 背景：r141 review6 F-08 让进入 Battle 的转场 tick 同时执行第一个完整 `UpdateBattle`（该 tick `BattleTick=1`，`mMainCounter` 与之相等）。旧 v1 快照是在“转场 tick 仍 `BattleTick=0`、下一 Step 才首次 UpdateBattle”的约定下捕获的。
- 新可选字段 `LevelMidlevelSnapshot.BattleUpdateOnTransitionTick`（bool，`[JsonIgnore(WhenWritingDefault)]`）：新 capture 写 `true`；**缺失/false = 旧转场约定**（旧 payload 保持原语义）。false 时 JSON 不含该字段，所以旧 golden 的 recapture 字节与 `behaviorHash` 不变。`CurrentVersion` 仍为 1，属于 §5“兼容地追加可选字段”，旧 fixtures / manifest / expected 均未改。
- `LevelMidlevelCodec.BattleStartGlobalTick(snapshot)`：Battle 相位且字段 true → `TargetTick - BattleTick + 1`；否则 `TargetTick - BattleTick`（Intro/Chooser 不加偏移）。`ReplayMidlevelSnapshot` 用它做 Dave 冻结等待预算和 shovel 教程动作阈值，并在恢复后的会话中记住该约定（legacy 恢复后 recapture 仍 false→省略；Chooser 旧档之后进入 Battle 也按旧约定）。`Step()` 的 F-08 块只在 `_battleUpdateOnTransitionTick=true` 时执行；false 时保留 `cutsceneFogTick` 旧路径。
- 回归事故：F-08 初次落地时未同步该公式/旧语义 → R69/R70 重放错位（chooser 提前 1 tick 卡死 / battle=4/3），且 golden 3/27 红。修复与实测见 `docs/W4_RESUME_REGRESSION_R141.md`；golden 30/0（未改 manifest）、Core 1857/0、R69 207/0×2、R70 83/0×2、R159 61/0×2。
- 以后改 `Step()` 的转场/冻结/BattleTick 语义时：**先想让旧快照如何在旧语义下重放**，再跑 golden 与 R69/R70（含 16:9）。
