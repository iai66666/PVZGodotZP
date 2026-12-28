# v1.0.16 Dust_Foot 粒子（task=v116-dust-foot）

tree=tree-aee2d71f19e81aee。**未 commit**。按 1051 `Zombie::UpdateZombieWalking`（`Zombie.cpp` 4041-4061）。

## 1. 结论

- 已把 EN 1.0.0.1051 `Dust_Foot.xml.compiled`（265B，sha256 `c4599158…ad8a7`）用 assetforge `decode_particle` 原样解码，加入运行时 `src/Data/GameData/particles.json` 的 `systems.dust_foot`：1 emitter `DustFoot`，EMITTER_BOX，IMAGE_DUST_PUFFS 3cels，spawnMinActive **6..8**，particleDuration 20，box X0..10 Y0..4，颜色 .5/.4/.1，alpha .4-.6→0，scale .2-.3→.6-.8@.7，FIELD_POSITION。贴图复用已存在的 `IMAGE_DUST_PUFFS`（particles/Dust_puffs.png 3×1，无新贴图/音频）。
- `WalkerComponent` 的通用 Walking 分支在 `AdvanceGait` 前后接 `DustFootRules`：FOOTBALL walk `0.03`→`(mX+81,mY+106)`、`0.61`→`(mX+87,mY+110)`；POLE VAULTER `InPreVaultPhase && !Vaulted` `0.16`→`(mX+81,mY+106)`、`0.67`→`(mX+87,mY+110)`；z=`mRenderOrder-1` = row band slot9（row2=209,row3=309）relative sibling。顺序与时序按源 `ShouldTriggerTimedEvent`（本 tick 测试上一 tick 完成区间 `[WalkDustIntervalLast,WalkDustIntervalCurrent)`，含回绕、`last<=0` 不发），移动后发（post-move X/Y）。
- 规则无关卡/波次编号判断（只认 actor 定义/阶段状态），所以所有适用关卡/波次走同一路径；进家 Winner 因 bridge 冻结且由 house-entry 表现时钟另行推进，不触发（对应 1051 的 `mFromWave==WINNER` 排除）。

## 2. 真窗前后（1280×720 真实窗口；LevelScene 真实 5-4/5-2；100Hz `rt.Step()`）

同一探针 `V116DustFootProbe`：**after 主树 103 PASS / 0 FAIL（exit0）**；**before 改前快照 47 PASS / 0 FAIL（exit0，证明 before 无 dust）**。

| 场景 | before | after |
|---|---|---|
| 5-4 Z_08 橄榄球 x=700,row2 走 260 tick | catalog 无 dust_foot，**0** dust（源时间线应 6 次） | **6** dust：step 4,59,98,153,192,247；阈值 .03/.61 交替；中心精确 `(mX+81,mY+106)`/`(mX+87,mY+110)`；z=209；live 6..8；drawn>0 |
| 5-2 Z_05 pre-vault x=700,row2 走 300 tick | **0** dust（应 6 次） | **6** dust：step 17,65,112,161,207,256；阈值 .16/.67 交替；同偏移；z=209；live 6..8 |
| 5-2 Z_05 + col5/col4 Wall-nut 到 Attacking | **0** dust；vault 550、vaulted 730、**attacking 826** | **12** dust 与源时间线完全一致（steps 17,64,111,…,534）；全部 entry=Walking pre-vault；vaulted 后 **0**；vaulted 730→attacking 826 |
| 真实波次 5-4：WavePlan 单 Z_08 波 index22 → `UpdateWaves/SpawnWave` | Z_08 handle114 x782 row2，190tick **0** dust | **4** dust step 4,60,100,156；good=4 bad=0；中心匹配两偏移；z=209；live 6..8 |
| 真实波次 5-2：wave index6 → `SpawnWave` | Z_05 handle146 x870 row3，190tick **0** dust | **4** dust step 17,65,111,159；good=4 bad=0；z=309；live 6..8 |

截图对照：[football 6 行 sheet](evidence/v1.0.16/dust-foot/sheet_football_dust.png)（BEFORE same tick / AFTER +0 / AFTER +6，脚部 crop ×3），[pole 6 行 sheet](evidence/v1.0.16/dust-foot/sheet_pole_dust.png)。after/before 在每次发射 tick 与 +6 tick 全屏 1279×720 都留档；像素差（after−before同tick）football step4 69px（bbox 13×10）→+6 213px（18×17）；pole step17 49px（13×9）→+6 bbox 22×14。

## 3. 回归

- 主树 `dotnet build PVZGodotZP.csproj -c Debug --nologo`：**exit0，0 errors**。
- `--headless -- --validate-data`：**exit0**，`LEVELS OK levels=60 plants=49 zombies=33 ... crossIssues=0`。
- `--headless ... --level=1-1 --selftest --mute`：**exit0**，`LEVEL SELFTEST done passes=240 failures=0`。

## 4. 本轮修改文件（未 commit）

- `src/Data/GameData/particles.json`：+`systems.dust_foot`（60→61 systems）+ source note；sha256 `7a381ad1…c418f`。
- `src/Actors/DustFootRules.cs`（新，sha256 `9d94aca6…d617`）。
- `src/Actors/WalkerComponent.cs`（+15/-1，sha256 `96004a8a…91cf7`）。
- `src/Actors/ActorInstance.cs`（+WalkDustIntervalLast/Current/AdvanceTick + 复位；sha256 `988b20c3…8216`）。
- `src/Dev/V116DustFootProbe.cs/.tscn`（untracked 探针）。
- `docs/evidence/v1.0.16/dust-foot/`（before/、after/、probe/、source/、2 张 sheet、README、SHA256SUMS）与 `docs/V116_DUST_FOOT_REPORT.md`。
- 不新增贴图/音频；不改 RNG；无 commit。

## 5. 证据/复现

详见 [docs/evidence/v1.0.16/dust-foot/README.md](evidence/v1.0.16/dust-foot/README.md)。
- `after/after.log`（103 PASS；`DUST EMIT`/`FOOTBALL expected=6 observed=6`/`POLE expected=6 observed=6`/`POLE_TARGET ... 12/12`/`REAL_WAVE SUMMARY`）、`before/before.log`（47 PASS；`observed=0`）。
- 逐 tick CSV：`after_*_football_walk.csv`、`after_*_pole_prevault_walk.csv`、`after_pole_prevault_to_attacking.csv`、`after_realwave_*.csv` 及 before 同名。
- 源摘录 `source_excerpts.txt`、解码 `source/Dust_Foot.decoded.json`、`source/dust_foot_code.diff`、`source/applicable_levels.txt`、`source/SHA256SUMS.txt`。
