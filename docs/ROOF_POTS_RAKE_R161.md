# R161 · 屋顶花盆预置时机（钉耙次数按用户更正保持原版3次）

- 屋顶花盆改走原版 `CutScene::PlaceLawnItems` 同刻路径（与 `PlaceRake` 同源）：无 chooser 在构造期、有 chooser 在确认选卡后的 pan-left 预览刻调用，不再等 `InitializeBattle`。仍只放一次、`Bridge.Spawn` 不放种植音效。
- 钉耙：用户更正“钉耙的改回使用三次，是我记错了”。R161 曾改成单次并钳制旧档，现已全部撤回；`rakeCharges=3` / 默认值3 与原版一致。
- 原版依据：CutScene.cpp 594-612 PlaceLawnItems→InitLawnMowers、AddFlowerPots、PlaceRake；PanLeft 时调用（1227）。
- 验证：dotnet build 0 错；headless `--level=5-1` 日志 25 pots 在 `LEVEL phase=Intro ... reason=constructor` 前（新存档无 chooser 分支），并确认 `PlaceRoofFlowerPots` 仅一次；5-1 selftest 无专属套件。1-1 selftest 待跑。
