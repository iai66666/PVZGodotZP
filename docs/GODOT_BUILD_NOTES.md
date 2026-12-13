# Godot 4.8 mono 构建/导入注意事项

基于本机 Godot 4.8.stable.mono.official（6b1d9928d）与 .NET 10.0.405 的实测：

## 1. `--headless --import` 会崩溃

- 含任意 `.csproj` 的 Godot C# 项目执行 `godot --headless --path . --import`：
  - 输出数万行 `Object was deleted while awaiting a callback.`
  - 进程以 `0xC0000005` 退出
  - 不生成 `.import`
- 对比：无 csproj 的纯 C# 脚本项目 import 干净；有 csproj 但主场景无 C# 脚本也崩；删除 `.godot` 后仍崩。
- 结论：触发条件是编辑器在 headless 下加载 C# 项目；**不影响 `dotnet build`，也不影响 `--headless` 运行游戏**，只阻断无头导入。

### 采用方案

本地开发使用**窗口化导入**：

```powershell
Godot_v4.8-stable_mono_win64.exe --path . --import
```

`scripts/build.ps1` 已改为窗口化导入。若 CI 必须完全无头，可临时重命名 csproj 完成导入后再改回（不建议人工操作，易中断）。

## 2. 800×600 与窗口缩放

- `stretch/mode=canvas_items` + `aspect=keep` + 1600×1200 窗口 = 2× 整数缩放，像素精确。
- 1920×1080 在 integer 模式下只有 1×，会留下大黑边。
- `aspect=expand` 是左上对齐，不会自动居中；宽屏产品化需要自定义居中容器/侧边美术，不能直接依赖 `expand`。
- 1280×960 不是 800×600 的整数倍。

## 3. UI 缩放陷阱

- `CanvasLayer` 下的 `Control` 不随 `canvas_items` 缩放（root 1600×1200 时 top-left 仍在物理 16,16）。
- 固定 HUD 应放在根画布 800×600 的 Control 中，或对 CanvasLayer 手动缩放。

## 4. 导出模板

本机 `%APPDATA%\Godot\export_templates` 为空；`--export-debug "Windows Desktop"` 会失败。
需要安装 Godot 4.8 stable mono 的 Windows 导出模板后，才能产出可运行 exe。

## 5. 性能参考

- 500 个同纹理 Sprite2D：约 2 draw calls / 60fps。
- 500 个不同纹理：约 501 draw calls / 60fps（RTX 4060，低端机需复测）。
- Reanim 9 节点/11 轨道/41 关键帧的 60/100fps 测试稳定；Atlas RegionRect 换帧与 z_index 切换正常。
