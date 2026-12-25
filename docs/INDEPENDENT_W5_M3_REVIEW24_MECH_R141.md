# W5-M3 第二十四轮独立验证 — 机制 / 音频（R141）

> 验证日期：2026-12-25。验证者：fresh `w5-m3-review24-mech`（只读机制/音频席，未参与 W5-M3 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m3-review24`。
> 项目：`D:\all\项目\PVZGodotZP`；审定 HEAD=`1d0b72d675523ba88828e5fca51bab7daa12e14b`（`1d0b72d`，R126）。开工 `git status --short` 为空；本席未改 production/test/data、未 commit，仓内只新增本文件。仓外证据根 `D:\all\项目\DSH工作区`（下文相对路径默认此根）；本轮 scratch=`work\w5-m3-review24-mech-r141`。
> 范围：只验 **5-3 / 5-2 / 5-1 与 R126 近期改动**，**首通**。W5 finished-adventure replay 按 `WORLD5_SCOPE.md` §8.11 deferred；磁力吸 Z22 Ladder 按 §8.12 defer 到 W5-M4 前，未修、不声称已修，不计 PASS/FAIL。未重扫 4-1 之前或第四大关旧全量。
> 原版对照：`work\pvz_research\_src\PvZ-Portable\src`（下称「源」）。

## 0. 结论（先给 lead）

**FAIL — W5-M3 第二十四轮机制/音频席（HEAD `1d0b72d`，首通范围）：新 FAIL=1，`W5-M3-R24-MECH-01`（中，G2 动画状态 / RNG 顺序）。R126 的两项修复本身经复验成立，但 Z22 的 LADDER 盾只受到未破盾的部分伤害时仍被错误执行 `StartWalkAnim(0)`：盾未掉（500→480）、人仍搬运梯子，却重抽搬运速度、额外吃 1 次 board RNG，并把行走游标从 2.772 硬切回 0。请打回；本轮不能按机制 PASS 合并。**

| 新 FAIL | 严重度 / 门 | 一句话 |
| --- | --- | --- |
| **W5-M3-R24-MECH-01** | 中（G2；同时改变 board RNG 后续序列与移动速度） | `ActorSimulation.cs:615-626` 的 `ladderShieldDrop` 只判命中前 `ShieldType==SHIELDTYPE_LADDER && ShieldHealth>0`，不判本次伤害是否实际把盾打到 0；因此 20 Normal 的 500→480 部分伤害也调用 `StartWalkAnim(0)`。实测盾480、`LadderCarrying=true`、`ShieldType=3`，却速度 `.7981563→.80138636`、`WalkFrame 2→0`、`WalkFrameCursor .7720704→0`、`WalkDeltaX -.49565834→0`、`WalkHardCutPending false→true`、board RNG hash 改变；presented body cursor `2.7720704→0`，下一 tick 只到 `.3479111`（不是从原游标继续）。源 `TakeShieldDamage 7607-7632` 只在 `mShieldHealth==0` 才 `DropShield→DetachShield→StartWalkAnim(0)`，部分伤害不调 StartWalkAnim/RNG/重置游标。 |

- **R126 目标修复复验 PASS**：官方 fresh R105 双窗各 **148/0**；本席独立新 seed、反序 `500 Normal→butter`（首次 Sync 由 butter bridge 执行）、在 **alt≈88 近顶** 的真实双 Z22 已有梯夹具中：破盾后 `LadderClimbActive=true / ComponentOwnsWalk=true`，冻结呈现 `anim_walk cursor0 blend0/false`，5 个冻结 tick 高度不动，解冻后 `maxAlt=89.60005→Falling→Altitude0 / alive`。R126 的 unfrozen pre-beat 假吃 blend 清 0 与 R120 真吃 blend20 保护也均成立。
- **官方全绿不矛盾**：`R105W5M3Probe.cs:566-571` 本来就做过 `200,200,100` 三次命中，但前两次部分伤害只断言了伤害阶段贴图 `DAMAGE1/DAMAGE2` 与 `ShieldHealth=300/100`，没断言速度、WalkFrame/Cursor、pending、RNG 或 body cursor；第三次刚好破盾。故 148 项没有覆盖本缺陷。它是既有 `ladderShieldDrop` 包装的漏检路径，不是 R126 新引入的逻辑。

| fresh 主仓实跑（相对 DSH工作区） | 结果 | 日志大小 / SHA256 |
| --- | --- | --- |
| `runs\w5m3r24mech_m3_800\run.log` | exit0，**148 pass / 0 fail**；R126 E/unfrozen/butter-frozen 新 pin 各 PASS | 161868 B；`7D558629B700593E4523BA7FDA2E11DA7D0D0F5C78DC2570E7697DEEA2C2F830` |
| `runs\w5m3r24mech_m3_1280\run.log` | exit0，**148/0**，与 800 逐项同值 | 161415 B；`CD39E07E14A076F859A6C2A685053D4ABE67F815C077533374AE983D138928C3` |
| `runs\w5m3r24mech_m2_800\run.log` | exit0，**142/0**（R93 5-2/选卡，locale-neutral 同前口径） | 636233 B；`5B37DCF6D5AB82D3B772791E06EF9A18F26D526837656032EEB383561C2C4A69` |
| `runs\w5m3r24mech_m2_1280\run.log` | exit0，**142/0** | 635304 B；`8AF40FECD74C18ADCB7DD9D9DEBB70B5905C106102552F78DC5EDEC8CFFBB66C` |
| `runs\w5m3r24mech_m1_800\run.log` | exit0，**144/0**；battle digest `9C054AD5209480E2` len1068 | 429263 B；`04759F7AFB16AEE2F70CC96F6FA1C32596DED035A3F1E8787FD53903329C08BA` |
| `runs\w5m3r24mech_m1_1280\run.log` | exit0，**144/0**；digest 同 800 | 429277 B；`038FF97599AF998061919C008F6D8C561869CB3D927C1F75AE177F0432237105` |
| `work\w5-m3-review24-mech-r141\core-full-tests.out` | exit0，**1999 passed / 0 failed / 0 skipped** | 334 B；`22F67765D0F66BD4B2F9072DBED961E85DE46CBAA05FC2DD51C6380E5AE4AA5F` |
| ...\`coordinate-gate.out` / ...\`levelid-gate.out` | PASS 205 files / PASS 185 files | `8DBEC905EE1A9E4B4E4148A561EBEA7942F9AF18B0DE1EA97AFE52043AB8A42F` / `76579964643719C87F33821A6738B909D36AC0159D6234904D00A51D5F59D955` |
| ...\`diffcheck.out` | exit0，空文件 | 0 B；`E3B0C44298FC1C149AFBF4C8996FB92427AE41E4649B934CA495991B7852B855` |

首跑主仓 build（`runs\w5m3r24mech_m3_800\build.log`）exit0，`0 个警告 / 0 个错误`；其余官方五跑复用同 DLL。R93 用与上轮相同的 locale-neutral `work\r142-chooser-rerun-r13data.ps1`（只去掉 --locale/--lang 注入）；R105/R49 用 `work\r142-chooser-rerun.ps1 -Locale en -NoBuild`。未跑 validate-data/selftest/golden/capability（不冒称）。

## 1. 新 FAIL 详证 — W5-M3-R24-MECH-01：未破盾的部分 LADDER 盾伤害误触 `StartWalkAnim(0)`

### 1.1 源应然：只有 `mShieldHealth == 0` 才 DropShield / DetachShield / StartWalkAnim

- 源 `Lawn/Zombie.cpp:7977-8002` `TakeDamage` 在 `aDamageRemaining>0 && shieldType!=NONE && !BYPASSES_SHIELD` 时调 `TakeShieldDamage(aDamageRemaining, flags)`（7988-7990）。
- 源 `Zombie.cpp:7607-7632` `TakeShieldDamage`：先 `aDamageActual=min(mShieldHealth,theDamage); mShieldHealth-=aDamageActual; if (mShieldHealth==0) { DropShield(flags); return; }`。**500→480 时 `mShieldHealth != 0`，直接跳过 DropShield 分支；不进入 `DropShield LADDER` 7592-7601，也不进入 `DetachShield` 8846-8887 的 `StartWalkAnim(0)` 8876。** 之后部分伤害仅做 `GetShieldDamageIndex` 贴图阶段覆盖（7658-7667）。
- `DetachShield` LADDER 非吃才 `StartWalkAnim(0)`，`Zombie::StartWalkAnim` 6754-6798 调 `PickRandomSpeed`；`PHASE_LADDER_CARRYING` 选 `anim_ladderwalk` 6759-6763 并返回（不 Rand(2)）。源此刻连 DetachShield 都未进入，所以不应重抽速度、不消费 RNG、不重置 WalkFrame/Cursor、不要求 hard cut。
- 原版对应部分伤害的合法呈现只是 LADDER 盾图档阶段切换（500→300→100 的 DAMAGE1/DAMAGE2），行走连续。

### 1.2 项目实然（file:line 与因果链）

1. **布尔条件漏判实际归零**：`src\Actors\ActorSimulation.cs:611-617`
   - `wasEatingBeforeShieldDrop = actor.EatingActive;`（611）
   - `ladderShieldDrop = actor.IsAlive && actor.Definition.Ladder is not null && actor.ShieldType == ArmorFoley.ShieldLadder && actor.ShieldHealth > 0 && (normalMowerDrop || (amount > 0 && !flags.HasFlag(DamageFlags.BypassShield)));`（615-617）。
   - 这里只记录**命中前**有 LADDER 盾且命中的不是 bypass，没有 `amount >= ShieldHealth` / 命中后 `ShieldHealth==0` 条件。任何正伤害（含 20 Normal）都会令 `ladderShieldDrop=true`。
2. `ActorSimulation.cs:624` 调 `actor.ApplyDamage(...)`；部分伤害时 `ActorInstance.cs:1014-1019` 只扣 ShieldHealth 到480，`shieldDepleted=false`，所以 **1051-1098 的破盾状态复位不执行**：盾类型仍 LADDER、`LadderCarrying=true`、`WalkOverride` 仍 carry gait。
3. 回到 `ActorSimulation.cs:625-626`：`if (ladderShieldDrop && !wasEatingBeforeShieldDrop) actor.GetComponent<WalkerComponent>()?.StartWalkAnim(actor, host);` 未检查实际是否破盾，于是仍调普通无 blend 的 StartWalkAnim。
4. `src\Actors\WalkerComponent.cs:987-1003` `StartWalkAnim` 第一行 `PickRandomSpeed(actor,host)`；因 `LadderCarrying` 仍 true，`PickRandomSpeed`（1039-1043）走搬运 `.79..81` 分支，**额外消耗 1 次 board RNG**。随后 carry 分支 995-1003 写 `WalkAnimation=anim_ladderwalk`、重置 `WalkFrame=0 / WalkFrameCursor=0 / WalkDeltaX=0 / WalkHardCutPending=true` 并 return（这里不抽 Rand(2)）。
5. `src\Presentation\Actors\PlantZombieActors.cs:2401-2404, 2456-2465` 的普通 Walking 呈现见 `WalkHardCutPending=true`，下一 Sync 以 `walkBlend=0` 调 `SeekWalkFrame` 并清 pending；`ActorSprite.cs:868-894` 把新游标拉到状态已归零的 `WalkLocalFrame`。虽然 clip 仍叫 `anim_ladderwalk`（因此不看游标的旧断言全绿），画面却从帧2/frac.772 的位置硬切回帧0。

### 1.3 独立真窗复现（新 seed，非作者探针；双窗逐字同值）

- scratch：`work\w5-m3-review24-mech-r141\scratchproj`，先由 review23 scratch 克隆，再用当前 HEAD 的 `src` 做 `/MIR` 镜像；1394 个 HEAD `src` 文件逐一 SHA256 相同，只多本席 `src\Dev\W5Review24M3MechProbe.cs/.tscn` 与 `W5Review24M3MechExtra.cs` 三文件；`assets_local` 为指向主仓的 junction，不写生产。主仓只新增本报告。
- 探针 `W5Review24M3MechExtra.cs::ScenarioH`，runner `work\r142-review24-m3mech-scratch.ps1`，真窗非 headless、`--mute`、800×600（visible800×600）与1280×720-Wide（visible1066×600），`Engine.TimeScale=0` 手动 rt.Step。全新真实5-3 chooser真pointer六选→Battle（20波，pool35），seed **2026122544**；真 `SpawnZombieAtForTest("Z_22",330,row0)`，带原生 LADDER 盾500，先走8步（未接触植物、未放置、未破盾）。
- **pre（H0 PASS）**：`ShieldHealth=500 / LadderCarrying=true / ShieldType=3 / clip=anim_ladderwalk / Speed=.7981563 / WalkFrame=2 / WalkFrameCursor=.7720704 / WalkLocalFrame=2.7720704 / WalkDeltaX=-.49565834 / WalkHardCutPending=false`。
- 调真实 bridge `ApplyDamageToActor(handle, 20, DamageKind.Normal)`，即普通直射弹级部分盾伤。**H1 FAIL**：`ShieldHealth=480`、`LadderCarrying=true`、`ShieldType=3`（盾/搬运都未掉），但 `Speed=.7981563→.80138636`、`WalkFrame=2→0`、`WalkFrameCursor=.7720704→0`、`WalkDeltaX=-.49565834→0`、`WalkHardCutPending=false→true`、`br.Rng.StateHash()` **改变**。`rt.Audio.CueLog` 增量恰 `[shield_hit]`（部分盾伤本来应响，正确）。
- Sync 后 **H2 FAIL**：presented `clip=anim_ladderwalk`（未换错 clip），`body.Cursor=0`、`State.WalkLocalFrame=0`，而 pre 的游标是 **2.7720704**；pending 已被消费回 false——证明虽掉回同一 clip 名，也从原地被硬切到帧0，不是源的部分盾伤连续行走。
- 再 `rt.Step()` 一活跃 tick **H3 FAIL**：仍盾480/搬运true，但速度=.80138636 不再等于 pre；`WalkLocalFrame=0.3479111`（从0起步），< pre 的2.7720704；X `326.03467→325.53702`；clip 仍 anim_ladderwalk。不是只差内部字段：presented cursor/frame与移动速度都变了。

```text
R24M3 PASS H0 ... clip=anim_ladderwalk shield=500 speed=0.7981563 frame=2 frac=0.7720704 local=2.7720704 pending=False
R24M3 FAIL H1 ... shield=480/True/3 speed 0.7981563->0.80138636 eq=False frame 2->0 ... frac 0.7720704->0 ... delta -0.49565834->0 ... rngSame=False pending False->True ...
R24M3 FAIL H2 ... filter: bodyCursor=0 stateLocal=0 preLocal=2.7720704 frame=0 frac=0 ...
R24M3 FAIL H3 ... speed 0.7981563->0.80138636 local 2.7720704->0.3479111 ...
R24M3 SUMMARY tag=w5r24m3_800b pass=77 fail=3
R24M3 SUMMARY tag=w5r24m3_1280 pass=77 fail=3
```

完整日志：`work\w5-m3-review24-mech-r141\runs\w5r24m3_800b\run.log`（458534 B，SHA256 `134FB6A290F70230EA7B653BC7250681D8EFF9C0DDC465C468E5CF2385C44ED2`；H1/H2/H3 在 stdout `:1817-1819`，SUMMARY `:2040`；stderr 重复于 `:2773-2775`）；`...\runs\w5r24m3_1280\run.log`（458574 B，SHA256 `3BAB35148D899AE8E5037DDC5417F62A1DCC523DA9D5092A01E22B256FA4ED14`；同号 `:1817-1819,2040,2773-2775`）。两窗逐字同值。探针源码 SHA256：`W5Review24M3MechProbe.cs` `50CCEC3ED06B654EDD2D817CB92855065F32FD2A605F8B89FFD4F50898160B48`；`W5Review24M3MechExtra.cs` `676F08D4B1E1A239A5BEDDF201F67D6242396C2F0E4740B30588C733346E6BDB`；runner `4011C50F81C14AE0FB3A67C53A904C94FF67728059F61B7C23C2EB672A6685E5`。

### 1.4 可达性、影响、严重度

- **5-3 首通自然可达**：5-3 允许 Z_22 且 chooser pool35 含 **PEASHOOTER**（SeedType0，普通直射弹每发20）等；用户在 Z22 携 LADDER 盾走向植物（尚未到搭梯目标）时用普通射手射击，每一发未破盾的20伤害都会命中此路径；不需要磁力、Coffee Bean、黄油、finished replay或私有状态改写。官方探针的 500 破盾路径只是其中最终阈值，部分命中早已发生。
- **影响**：每次非破盾的 LADDER 盾受击，源只扣盾血/切 DAMAGE1/2，项目却从当帧0重新走搬运步并额外抽一次 board RNG、把速度重抽到 `.79..81` 内另一值。后续共享 RNG 序列整体偏移、玩家选卡/出怪/其它随机结果可能不同；即使不看后续 RNG，速度与动画游标也直接偏离。属 G2 状态被打断/错误 hard-cut 的可观察产品 FAIL，不是 OBS；不是只改显示，不夸成崩溃。
- **修复方向（只读建议）**：`ActorSimulation.cs:615-617` 的 `ladderShieldDrop` 必须基于命中后实际归零（如捕获命中前是否LADDER且非bypass，调 `actor.ApplyDamage` 后确认 `actor.ShieldHealth==0 && actor.ShieldType==0` 才 `StartWalkAnim`；或让 ActorInstance 返回/暴露真正 `shieldDepleted`）。不要改部分伤害的 DAMAGE1/2、shield_hit、正常500破盾和 R126 的 pre-beat blend/R120 真吃保护。补 pin：在 R105 的 200、200 后立即/下一活跃tick断言 speed、WalkFrame/Cursor、WalkDeltaX、WalkHardCutPending、RNG hash、body.Cursor 与 shield480/300；再补一条清理后完整500破盾的负控。

### 1.5 诚实的探针校准记录（不是产品 FAIL）

首跑 `w5r24m3_800a` 为 `pass=76 fail=4`：其中 H1-H3 是上述真实故障；B3 是本席把 review23 拷贝探针的 `hash0` 采样点留在 `ApplyDamageToActor` 之前（该模型在 damage 内正确调用 StartWalkAnim 抽速度），却在 Sync 后再比旧 hash，属探针写错（A 路由已是在 damage 后取 hash）。将 B3 基线改为 damage 后、Sync 前 `hashAfterDamageB`（不改变任何产品代码/状态/时序）后，最终 `800b` / `1280` 均为 `77/0 + 3 FAIL(H)`，B3 PASS。`800a` 日志保留（456486 B，SHA `AF0F64C8979F63425B7FD3E5F9FEF9D943D78D100F5F17E8A195313C00BDDCA3`）但只作校准记录，不采信其计数。

## 2. R126 两项修复独立复验（除上述新FAIL外均通过）

### 2.1 R23-MECH-01 pre-beat fake blend 清0 / R120 真吃保护

- 官方 fresh R105 `w5m3r24mech_m3_800/1280` 双窗均 PASS R126 E：pre fake `anim_laddereat`，`preBlend=20/True`，`butterBefore=0`；500 Normal 后 immediate `anim_walk cursor0 blend=0/False auto=false`，State.Walking/EatingActive=false/EatRestartPending=false；下一 unfrozen tick 仍 `anim_walk` `blend0/False`。这两条新 pin 在 148 条内（源码 `R105W5M3Probe.cs:948-952`）。
- 本席 scratch 在 HEAD 重跑 R125 A–G：A 行走→500破盾→butter 反序（先damage后butter同tick，Sync只来自butter）仍 `anim_walk cursor0 blend0/False`、5冻结tick cursor0/butter395、解冻cursor>0、speed不二次抽；B IceTrap pre-beat 500破盾 final immediate `anim_walk cursor0 blend0/False`（修正RNG基线后 PASS）；C PLACING破盾、D unfrozen pre-beat、E（旧编号R120）真吃 `anim_eat cursor0 blend20/true`→下一步冻结19 active、G pre-beat butter冻结→probe打印名虽仍写旧 “stale blend…” 但断言已要求 `!HasActiveBlend && MaxBlendCounter==0`，实测 immediate `blend0/False`，第1个冻结tick后 butter399/仍 blend0/False。**R126 确实只清 fake 姿态旧 blend，没有清掉 R120 真吃 blend20。**
- 未重扫 Almanac 截图之外的新像素工作：本轮沿用旧 F 场景只作为关联回归，全部 PASS（detail 148 changed 仅旧源组反事实）。与 R126 两条逻辑无关的音频未见新FAIL。

### 2.2 R23-VIS-01 爬已有梯中破盾：保留 climb/owns，继续到90/fall

- 官方 fresh R105 双窗 PASS 新夹具（`R105W5M3Probe.cs:956-975`）：第一只Z22真放梯；第二只z22走到已有梯，alt6.4000006 时500 Normal；immediate `shield0/carryfalse`，但 `LadderClimbActive=true/ComponentOwnsWalk=true/Falling=false`，`anim_walk cursor0 blend0/False` groups1/0/0/0；继续至 `maxAlt=89.60005`、sawFalling=true，落地 `finalAlt=0/Falling=false/LadderClimbActive=false/alive=true`。buttered：冻结 pre clip anim_ladderwalk，500后 immediate 相同，5冻结 tick alt恒6.4000006/butter395/cursor0/blend0，解冻同样 maxAlt89.60005→fall→land alive。
- **本席新增角度/新seed（ScenarioI，最终日志 `I1-I5` PASS，双窗同值）**：seed **2026122545**；真实 `PlantOnPreset WALL_NUT col2 row0` 活着；第一只Z22 guard273自然放真实梯；移走第一只后第二只Z22带着自己的500盾从330走到已有梯，**不放置**，guard334 达 `alt=88.000046`，`LadderCarrying=true/ShieldType3/ShieldHealth500/LadderClimbActive=true/ComponentOwnsWalk=true`，pre clip anim_ladderwalk cursor24.589499 speed.80405605。
- **反序同 tick（不是作者 butter→sync→damage）**：先 `ApplyDamage500 Normal`，此刻无 Sync（`WalkHardCutPending=true` 已待消费）；紧接着 `ApplyButterToActor`（bridge 内 Sync 是 damage 后首次 Sync）。结果：`shield0/type0/carryfalse`，**climbActive=true/ownsWalk=true**，冻结400，`anim_walk cursor0 AutoAdvance=false MaxBlendCounter0/HasActiveBlendfalse`，detached groups1/0/0/0，pending清，cue增量恰 `shield_hit`。5个 `rt.Step` 冻结 tick `alt=88.000046` 不动、X/速度不变、clip/cursor0/blend0、butter→395、仍 climbActive/owns。解冻后 `sawThaw=true`、`maxAlt=89.60005`、sawFalling=true、`finalAlt=0/Falling=false/LadderClimbActive=false/ComponentOwnsWalk=false/IsAlive=true`、速度保持.24274993、呈现anim_walk。**这覆盖了 R126 未直接测的 damage→butter 顺序与 alt≈88 近顶边界，未发现新缺陷。**
- **音频**：同一 Scenario I 先500破盾再butter步，`rt.Audio.CueLog` 增量仅一次 `shield_hit`（LADDER TakeShieldDamage 的 FOLEY_SHIELD_HIT），R126 的保留climb/视觉sync无额外cue/无RNG抽取。本次 `ScenarioH` 部分20伤害也正确只有一次 `shield_hit`（音效本身不是FAIL）。所有 Godot `--mute`，只证 cue 表/时机，不冒称人耳实听。

## 3. 已读 / 证据边界 / 未做

- 已读：`docs/FIDELITY_GATES.md` 全文；`docs/WORLD5_SCOPE.md` 关键范围/§8.11/§8.12；`docs/W5_M3_R105.md`–`W5_M3_R126.md` 各轮标题、最终门禁、历史更正与 R120/R125/R126 关键原文（仓内无题述合并文件 `W5_M3_R105-R126.md`，按逐轮原文读）；`docs/INDEPENDENT_W5_M3_REVIEW1..23_{DATA,MECH,VISUAL}_R141.md` 共69份的结论/FAIL 主判定已全量扫描，重点全文读 REVIEW23 三席与 MECH 前轮机制结论。核对当前实现/原版原文见正文行号。
- 新方法：① 直接对 Z22 的 LADDER 盾做 **20 点未破盾部分伤害**，在 800/1280 双窗读命中前后状态、cursor、pending、RNG hash、cue并跟一活跃tick（旧官方只断言图档/DAMAGE阶段）；② R126 反序同 tick damage→butter 且让 bridge 内首次 Sync，在 alt≈88 近顶复验保留climb至fall；③ 从 review23 探针扩充并独立校准 B 的 RNG 基线，非只复述作者 148/0。
- 未做/不冒称：未自然打完整20波/奖励/存档；未跑 validate-data/selftest/golden/capability；未HD/全屏第三窗；未实声听感；未重扫4-1之前或第四大关旧全量；磁力×Z22 Ladder与W5 finished replay deferred、未修、不计 PASS/FAIL。官方构建/六跑/Core/gates为fresh自跑，其余历史作者声明不作本轮PASS证据。
- 主仓最终只新增本文件，无 production/test/data 改动、无 commit。

## 4. 最终判定

**FAIL — W5-M3 第二十四轮机制 / 音频席（审定 HEAD `1d0b72d`，首通范围）：新 FAIL=1，`W5-M3-R24-MECH-01`。** R126 两项修复通过独立复验，所有官方 fresh 门禁/Core/gates 全绿；但部分 LADDER 盾伤害错误触发 `StartWalkAnim(0)`，使未破盾的 Z22 重抽速度/耗 board RNG/游标从2.7720704硬切回0且画面可见，违反源 `TakeShieldDamage` 仅在盾归零才 DropShield→DetachShield 的机制。请修复该布尔条件并补非破盾部分伤害 pin，再按 FIDELITY_GATES §4 重走三席独立验证。
