# W5 Bugfix R141 — 16:9 Fog 转场边界 + 3-10 SmoothWeight

完整报告、真窗证据与验证见 [W5_BUGFIX_R140.md](W5_BUGFIX_R140.md)。本文件为 R141 两项的索引：

- 16:9 Fog：真窗4-1/4-2 chooser→battle逐帧采样未捕获正gap，最紧margin -1.22px（另采样-0.10px）；`LevelScene.Fog.DrawFog`宽屏右边界加1px安全余量后4-2 maxMargin=-3.55px，探针3/0；4:3不改。
- SmoothWeight：`WaveRowPicker.SmoothWeight`改成PvzpCommon.cpp180-195 float32源式；测试oracle/阈值/文档同步并加3,087状态bit-exact zero-mismatch；Core2028/0；golden1-10的StateDigest/BehaviorHash同步、30/0。

未commit。