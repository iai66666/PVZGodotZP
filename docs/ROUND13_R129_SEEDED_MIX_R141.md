# ROUND13 — R129PoolPreviewProbe：去掉 default-seed 硬编码 mix 期望（R6-P1）

状态：HEAD 85c6e5a，未 commit；仅改探针，不改产品逻辑。对应 INDEPENDENT_REVIEW6_VISUAL_R141 §4 R6-P1。

## 问题
HD + seed 424243 跑 R129（r6vis_h129_169）：394/18 exit1。18 条 = 9 条 `plan mix is the source-rule snapshot`
+ 9 条 `close/reopen same preview`。根因：`R129PoolPreviewProbe.ExpectedPoolMix` 与 `ExpectedIds(levelId)`
是 seed 20261213 的默认快照；新 seed 的 `rt.WaveZombiePlan` 实际改变了配比（如 3-1 实际
Z_01x7,Z_02x2,Z_11x1 vs 旧硬编码 Z_01x5,Z_02x4,Z_11x1），而 reopen 的 observation.Ids 也用了同一旧
ExpectedIds（所以 count/actors/ui/slots 都对仍 fail）。默认 seed 双窗 404/0 且产品无问题。
（docs/ROUND11_PROBE_FIXES_R141.md 自列限制“未逐种子重跑 R129”即此处闭合。）

## 修复（src/Dev/R129PoolPreviewProbe.cs only）
- 删除静态 `ExpectedPoolMix`（default snapshot 表）与 `ExpectedIds`。
- 新增 `ExpectedPoolMixForCurrentSeed(LevelRuntime rt)`，从本次 seed 的真实合成波表
  `rt.WaveZombiePlan` 按原版 CutScene::PlaceStreetZombies 505-591 重新独立计算：
  1) 遍历所有 wave；跳过 FLAG、非 stormy 的 YETI、pool 的 BOBSLED（`IsSkippedPoolCandidate`）；
     `total++`、该类型 count++；BUNGEE/BOBSLED cap count=1（与 source 537-540）。
  2) StageHasPool（3-* 池关）：在 total 固定后把 DUCKY_TUBE count 强制=1（source 555-558，count不计 total）。
  3) capacity = 本关 streetZombies.capacity（3-5 data=15，3-10=18，其它 pool=10；source LittleTrouble/MiniBoss/默认）。
  4) large pass：`StreetPreviewRules.IsLargeStreetPreviewZombie`（Zamboni）若 candidate count>0 先放 1 只。
  5) small pass：非-large、count>0 的类型按 TypeIndex 升序：
     `n=Math.Clamp(count*capacity/total,1,count)`（source 584-585）。`data.GetZombie(typeIndex).ActorId` 映射 ActorId。
- `VerifyPoolAsync` 的 expectedIds/expectedMix 改用该独立 source 重算结果；断言名改为
  “plan mix equals source-formula recomputation for current seed”（detail 带 seed）。`observation.Ids`
  来自上述 expected，所以 close/reopen 的真实 plan ActorIds 与当前 seed一致即可通过（不再是默认seed表）。
- 不改 plan.Entries/实际 preview 比较逻辑、不改其它 player/actor/geometry/pixel 断言；没有动生产代码或其它
  agent 的 F-08/N-02/burn mower 工作。

## 实跑
| seed / 配置 | 窗口 | 结果 |
|---|---|---|
| 20261213 non-HD | 800x600 | **404 pass / 0 fail exit0**（work/r13-r129-default-43.log） |
| 20261213 non-HD | 1280x720 wide | **404 pass / 0 fail exit0**（work/r13-r129-default-169.log） |
| 424243 HD（r5vis-runner isolated） | 800x600 | **412 pass / 0 fail exit0**（runs/r13v_h129_43/run.log） |
| 424243 HD（r5vis-runner isolated） | 1280x720 wide | **412 pass / 0 fail exit0**（runs/r13v_h129_169/run.log） |

- seed424243 动态重算样例（HD 169 log）：3-1 实际/期望均 `[Z_01x7,Z_02x2,Z_11x1]`；3-5 `[Z_01x5,Z_02x5,Z_08x2,Z_11x1,Z_12x1]`；
  3-10 `[Z_13x1,Z_01x7,Z_02x4,Z_03x2,Z_11x1,Z_12x1,Z_15x1]`（均 PASS）。seed424243 的预览 actors 更多，故 pass 数 412 vs default 404。
  `3-1 close/reopen... detail=oldCount=10 newCount=10 actors=10 ui=Interactive sameSlots=True` PASS。
- 4 个 final log ERROR=0。Core 全量（本轮最终）**1852/0**（本轮只改探针；Core 计数含其它席位并行增量）。
- 本轮未重跑 validate/gates/selftest（无生产/数据改动；上一轮结果仍成立）。未 commit。

## 改动文件
M `src/Dev/R129PoolPreviewProbe.cs`；新增 `docs/ROUND13_R129_SEEDED_MIX_R141.md`。

## 限制
- 只实测 seed 20261213 与 424243 的 pool 全 3-* 两窗；动态公式按 source 推导，其余 seed 未逐一枚举（理论适用）。
- 未跑其它 HD 组合/1920x1080；未动 F-08/N-02/burn mower 等其它席位。


Round16 后续（R7-P1）：R129 的边界豁免已由 Z_05 actor-id 特例改为按源格位派生：仅最右街格列的右边缘可接触视口；seed987654321 双窗已由 406/2 修为 408/0；见 docs/ROUND16_R129_SOURCE_BOUNDARY_R141.md。


Round22 后续（R10-P1）：R129 边界谓词按源行位补上“底行底边”合法接触（并记录 Left/Top/Bottom hits）；seed1618033988 双窗 402/2→404/0，default 404/0、987654321 408/0、HD424243 412/0；见 docs/ROUND22_R129_SOURCE_BOTTOM_BOUNDARY_R141.md。
