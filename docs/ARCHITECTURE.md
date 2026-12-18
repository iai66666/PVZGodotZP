# 架构草案（M0 版）

> **历史设计草案（r99 注）**：本文件是 M0 时写的设计意图，不是当前实现清单；例如“渲染插值”目前没有接入逻辑位置（Reanim 自身仍插值），`src/Simulation` 的旧大系统已删除，Mod API 也尚未实装。当前能力/范围统一见 [docs/CURRENT_CAPABILITIES.md](CURRENT_CAPABILITIES.md)。
>
> 本文件会随技术侦察结果更新。核心原则：**模拟与表现分离，逻辑可无头测试，素材可替换。**

## 分层

```
src/Core/          纯 C# 模拟（不引用 Godot）
  100Hz 固定步长；确定性 RNG；实体/状态机/碰撞/波次/经济
src/Data/          数据定义 + JSON 加载 + schema 校验
  plants / zombies / levels / waves / drops / shop / almanac
src/Level/         统一关卡场景/阶段机/输入/HUD（LevelScene/LevelRuntime）
src/Actors/        纯 Actor 状态机/组件/数据目录（无 Godot 场景依赖）
src/Presentation/  Godot 表现层
  Reanim 播放器、Actor Sprite、关卡绘制
src/UI/            Control 界面（800×600 逻辑坐标，宽屏扩展）
src/Modding/       资源覆盖、数据补丁、Mod API
src/Boot/          启动、资源校验、首次运行向导
```

## 时间模型

- 模拟：固定 100 Hz（`physics_ticks_per_second=100`）。
- 渲染：默认 60 FPS，使用上一/当前模拟状态插值。
- 表现事件（音效、粒子、动画触发）由模拟层发事件，表现层消费，不反向依赖。

## 坐标系

- 逻辑画布 800×600；草坪/UI 使用原版坐标。
- 宽屏：在 800×600 逻辑区域外绘制扩展背景与 HUD；不改变草坪列/行、碰撞与波次。
- 4:3 模式：内容居中，左右黑边（pillarbox）。

## 资源管线

1. `tools/PvzAssetForge` 读取 EN `main.pak`（XOR 0xF7）与 CN 解包目录。
2. 解码 compiled reanim/particle；导出 JSON + 纹理/音频到 `assets_local/generated`。
3. Godot 启动时校验哈希，加载本地缓存。
4. 公开仓库只含代码与空目录说明。

## 数据驱动与 Mod

- 植物/僵尸/掉落/商店条目用 JSON 表定义，代码只实现“行为原语”。
- **关卡一关一文件**：`src/Data/Levels/{id}.json`（schema v2/v3，见 `docs/LEVEL_FORMAT.md`）。`LevelLoader` 加载 + `LevelValidator` 校验 + `LevelInterpreter` 解释成 `LevelPlan`；LevelScene/Actor 运行时只消费 `LevelPlan`/`LevelDefinition`，不按关卡 id 分支。1-1 使用 v3 intro/lawn 数据。
- 关卡覆盖优先级：嵌入基线 < `--level-dir` < `--level-file`（按 `index` 整体替换）；`--validate-levels` 可在启动前单独校验。
- 资源覆盖按优先级：Mod > 本地化 > 基准。
- Mod API 先做加载/补丁/资源覆盖，稳定后再开放脚本级扩展。

## 测试

- `tests/Core.Tests`：纯 C# 数据/几何/Actor 运行时单元测试（关卡 schema、波次预算、RNG、Actor 状态机）。
- `LevelScene --selftest`：Godot GUI 集成自测（相机/街道/铺草/音乐/1-1 战斗）。
- 回放录制：输入 + 初始种子 + 关卡，可重放对比。
- 视觉对比：本地截图对比工具，不提交素材截图。
