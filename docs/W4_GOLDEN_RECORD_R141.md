# golden-manifest 审计重录（r141, R4-D2 capacity fix / R5-D1）

- R4-D2 按 [S] CutScene.cpp 555-569 + LawnApp 2147-2153 将 1-10、3-10 的 intro.streetZombies.capacity 从默认10修为18。该容量影响 1-10/3-10 preview RNG 与后续共享 RNG 状态，故 golden 的 4 个 case 16 个字段发生变化。
- R5-D1 独立审查实跑 golden 30/0→30/16 fail；控制实验确认只因这一行。
- 处理：用 `--golden-record=D:\all\项目\PVZGodotZP\build\golden-observed-round11.json` **全量 30 case** 录制 actual（按 manifest 顺序，避免 golden 的跨case状态依赖）；与旧 manifest 逐字段比较，**恰好16个差异**，全部在以下4 case：
  - 1-10-battle-r99-head：plantDigest, eventCount 19→33, eventDigest, rngStateHash F5350ED0556F0DED→F5334FD0556C1660, stateDigest, behaviorHash
  - 1-8-chooser-six-r99-head：eventDigest, stateDigest, behaviorHash
  - 2-1-chooser-six-r99-head：eventDigest, stateDigest, behaviorHash
  - 2-10-battle-r99-head：plantDigest, eventDigest, stateDigest, behaviorHash
- 只把这4个 expected 更新为录制 actual；其余26 case 原样未改。未改 payload/fixture/version。审计依据=容量18是源值（R4-D2报告/独立review5 data），不是为绿灯盲改。
- 重跑 `run-save-golden.ps1`：GOLDEN SAVE SUMMARY pass=30 fail=0；见本轮日志。
