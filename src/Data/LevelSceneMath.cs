using PVZGodotZP.Core;

namespace PVZGodotZP.Data;

/// <summary>
/// 纯 C# 的关卡场景数学：相机轨道、街道预览落点、铺草裁剪、小推车锚点。
/// 不引用 Godot；LevelScene 与单元测试共用同一实现，避免表现层各写一份。
/// </summary>
public static class LevelSceneMath
{
    /// <summary>相机插值模式。</summary>
    public enum CameraEasing
    {
        Linear,
        EaseInOut,
    }

    public static CameraEasing ParseEasing(string? value) =>
        string.Equals(value, "linear", StringComparison.OrdinalIgnoreCase)
            ? CameraEasing.Linear
            : CameraEasing.EaseInOut;

    /// <summary>
    /// 分段相机轨道。每段独立缓动（原版 CalcPosition = AnimateCurve EASE_IN_OUT）；
    /// tick 超过最后一帧后保持最后一帧 X。第一帧之前保持第一帧 X。
    /// </summary>
    public sealed class CameraTrack
    {
        private readonly int[] _ticks;
        private readonly float[] _values;
        private readonly CameraEasing _easing;

        public CameraTrack(IEnumerable<LevelCameraKeyframeDefinition> keyframes, string? easing)
            : this(
                (keyframes ?? throw new ArgumentNullException(nameof(keyframes)))
                .Select(frame => (frame.Tick, frame.X))
                .ToArray(),
                easing)
        {
        }

        public CameraTrack(IReadOnlyList<(int Tick, float X)> keyframes, string? easing)
        {
            ArgumentNullException.ThrowIfNull(keyframes);
            if (keyframes.Count == 0)
            {
                throw new ArgumentException("camera track needs at least one keyframe", nameof(keyframes));
            }

            _ticks = new int[keyframes.Count];
            _values = new float[keyframes.Count];
            for (var i = 0; i < keyframes.Count; i++)
            {
                if (i > 0 && keyframes[i].Tick <= keyframes[i - 1].Tick)
                {
                    throw new ArgumentException("camera keyframe ticks must be strictly increasing", nameof(keyframes));
                }

                _ticks[i] = keyframes[i].Tick;
                _values[i] = keyframes[i].X;
            }

            _easing = ParseEasing(easing);
        }

        public int Count => _ticks.Length;

        public int FirstTick => _ticks[0];

        public int LastTick => _ticks[^1];

        public float FirstX => _values[0];

        public float LastX => _values[^1];

        /// <summary>
        /// Chooser preview hold: the start of the final pan to the battle camera (the second-last
        /// keyframe; 1-8/1-9: tick 4500, x=380). CutScene freezes here while mSeedChoosing, before
        /// TimePanLeftStart=4500; the same span is the post-confirm pan duration. Data-derived, no ids.
        /// </summary>
        public int ChooserPreviewTick => _ticks.Length >= 2 ? _ticks[^2] : _ticks[0];

        public float ChooserPreviewX => _values.Length >= 2 ? _values[^2] : _values[0];

        // Camera keyframe ticks are CutScene milliseconds (TimelineTick += 10 per 100 Hz tick).
        public int ChooserPanTicks => Math.Max(0, (LastTick - ChooserPreviewTick) / 10);

        public CameraEasing Easing => _easing;

        public float Evaluate(int tick)
        {
            if (tick <= _ticks[0])
            {
                return _values[0];
            }

            if (tick >= _ticks[^1])
            {
                return _values[^1];
            }

            var segment = FindSegment(tick);
            var t0 = _ticks[segment];
            var t1 = _ticks[segment + 1];
            var v0 = _values[segment];
            var v1 = _values[segment + 1];
            var u = (tick - t0) / (float)Math.Max(1, t1 - t0);
            var eased = Ease(u);
            return v0 + (v1 - v0) * eased;
        }

        /// <summary>当前 tick 的相机速度（px/tick），用于验收“速度正确”。</summary>
        public float Speed(int tick)
        {
            if (tick <= _ticks[0] || tick >= _ticks[^1])
            {
                return 0f;
            }

            var segment = FindSegment(tick);
            var t0 = _ticks[segment];
            var t1 = _ticks[segment + 1];
            var v0 = _values[segment];
            var v1 = _values[segment + 1];
            var duration = Math.Max(1, t1 - t0);
            var u = (tick - t0) / (float)duration;
            var derivative = _easing == CameraEasing.Linear
                ? 1f
                : 6f * u * (1f - u);
            return (v1 - v0) / duration * derivative;
        }

        public float AverageSpeed(int fromTick, int toTick)
        {
            if (toTick <= fromTick)
            {
                return 0f;
            }

            return (Evaluate(toTick) - Evaluate(fromTick)) / (toTick - fromTick);
        }

        private int FindSegment(int tick)
        {
            var index = 0;
            while (index < _ticks.Length - 2 && tick >= _ticks[index + 1])
            {
                index++;
            }

            return index;
        }

        private float Ease(float u)
        {
            u = Math.Clamp(u, 0f, 1f);
            return _easing == CameraEasing.Linear ? u : u * u * (3f - 2f * u);
        }
    }

    /// <summary>
    /// CutScene::AnimateBoard pan-left after Let's Rock: CalcPosition(4500, 6000, previewX, 0,
    /// CURVE_EASE_IN_OUT). Runtime evaluates this in 100 Hz ticks from ConfirmChooser over
    /// the data-derived ChooserPanTicks (150 for the current intro tracks).
    /// </summary>
    public static float ChooserPanX(float previewX, float battleX, int elapsedTicks, int durationTicks)
    {
        if (durationTicks <= 0 || elapsedTicks >= durationTicks)
            return battleX;
        var u = Math.Clamp(elapsedTicks / (float)durationTicks, 0f, 1f);
        return previewX + (battleX - previewX) * SeedChooserLayout.EaseInOut(u);
    }

    /// <summary>街道预览僵尸的一次落点（舞台坐标）。</summary>
    public readonly record struct StreetZombieSlot(int Column, int Row, float X, float Y);

    /// <summary>原版街道预览网格禁格（CanZombieGoInGridSpot: gridX==4 && gridY==0）。</summary>
    public const int StreetForbiddenColumn = 4;
    public const int StreetForbiddenRow = 0;

    /// <summary>可放置街道预览的实际格数（5x5 原版为 24 格）。</summary>
    public static int StreetGridCellCount(int gridColumns, int gridRows)
    {
        if (gridColumns <= 0 || gridRows <= 0)
            throw new ArgumentException("street grid must be positive");
        var blocked = StreetForbiddenColumn < gridColumns && StreetForbiddenRow < gridRows ? 1 : 0;
        return gridColumns * gridRows - blocked;
    }

    /// <summary>
    /// 原版 CutScene::PlaceStreetZombies / PlaceAZombie 的落点公式：
    /// 在 5x5 网格（禁 (4,0)，共 24 格）里用一次 Rand(available.Count) 均匀抽格，不重复；
    /// x = gridX*56 + 830 + Rand(15)，y = gridY*90 + 70 (+奇数列 30) + Rand(15)。
    /// 随机顺序同原版：先抽格，再加 Y 抖动 Rand(jitterY)，再加 X 抖动 Rand(jitterX)。
    /// 同一个 RNG 种子/状态回放一致。
    /// </summary>
    public static List<StreetZombieSlot> CreateStreetZombieSlots(
        int count,
        int gridColumns,
        int gridRows,
        int originX,
        int originY,
        int stepX,
        int stepY,
        int oddColumnYOffset,
        int jitterX,
        int jitterY,
        Mt19937 rng)
    {
        ArgumentNullException.ThrowIfNull(rng);
        if (gridColumns <= 0 || gridRows <= 0)
        {
            throw new ArgumentException("street grid must be positive");
        }

        var availableCells = StreetGridCellCount(gridColumns, gridRows);
        count = Math.Clamp(count, 0, availableCells);
        var available = new List<(int X, int Y)>(availableCells);
        for (var x = 0; x < gridColumns; x++)
        {
            for (var y = 0; y < gridRows; y++)
            {
                if (x == StreetForbiddenColumn && y == StreetForbiddenRow)
                    continue;
                available.Add((x, y));
            }
        }

        var slots = new List<StreetZombieSlot>(count);
        for (var i = 0; i < count; i++)
        {
            var pick = rng.NextBelow(available.Count);
            var (gridX, gridY) = available[pick];
            available.RemoveAt(pick);
            var jitterOffsetY = jitterY > 0 ? rng.NextBelow(jitterY) : 0;
            var jitterOffsetX = jitterX > 0 ? rng.NextBelow(jitterX) : 0;
            var x = originX + gridX * stepX + jitterOffsetX;
            var y = originY + gridY * stepY + (gridX % 2 == 1 ? oddColumnYOffset : 0) + jitterOffsetY;
            slots.Add(new StreetZombieSlot(gridX, gridY, x, y));
        }

        return slots;
    }

    /// <summary>铺草进度（0..1000 → 0..1）。原版 mSodPosition 线性 0..1000。</summary>
    public static float SodProgress(int sodPosition, int startTick, int endTick, int tick)
    {
        if (endTick <= startTick)
        {
            return tick >= startTick ? 1f : 0f;
        }

        var value = Math.Clamp((tick - startTick) / (float)(endTick - startTick), 0f, 1f);
        // mSodPosition itself is the 0..1000 linear curve; keep the argument for readability.
        _ = sodPosition;
        return value;
    }

    /// <summary>草皮行从左到右显现的像素宽度（0..textureWidth）。</summary>
    public static float SodRevealWidth(float progress, float textureWidth) =>
        Math.Clamp(progress, 0f, 1f) * Math.Max(0f, textureWidth);

    /// <summary>小推车待机阴影锚点：x = mPosX - 7，y = mPosY - mAltitude + 47。</summary>
    public static (float X, float Y) MowerShadowAnchor(float mowerX, float mowerY, float altitude = 0f) =>
        (mowerX - 7f, mowerY - altitude + 47f);

    /// <summary>小推车本体缓存绘制锚点：transX = mPosX + 6，transY = mPosY + 19。</summary>
    public static (float X, float Y) MowerIdleDrawAnchor(float mowerX, float mowerY) =>
        (mowerX + 6f, mowerY + 19f);

    /// <summary>小推车初始 Y：rowY + 23。</summary>
    public static float MowerRowY(int rowY) => rowY + 23f;

    /// <summary>原版 OverrideScale(0.85,0.85)。</summary>
    public const float MowerIdleScale = 0.85f;

    /// <summary>intro 推车入场：-80 → -21，250 tick，线性。</summary>
    public static float MowerIntroX(int tick, float startTick)
    {
        const int duration = 250;
        const float from = -80f;
        const float to = -21f;
        var progress = Math.Clamp((tick - startTick) / (float)duration, 0f, 1f);
        // Source CalcPosition uses CURVE_EASE_IN_OUT for the mower roll-in.
        var eased = progress * progress * (3f - 2f * progress);
        return from + (to - from) * eased;
    }

    /// <summary>铺草 reanim/粒子的渲染层基础值；reanim order 0，粒子 order 1（粒子在上）。</summary>
    public static int SodRenderZ(string layer, int order) => layer switch
    {
        "ground" => ZOrder.Make(ZOrder.Ground, 0, order),
        "lawn" => ZOrder.Make(ZOrder.Lawn, 0, order),
        _ => ZOrder.Make(ZOrder.Top, 0, order),
    };

    /// <summary>
    /// 阳光收集反馈（用户 bug：收集阳光不得生成 +25 文本 / 粒子）。
    /// 新 LevelScene 不实现这两类反馈；自测断言常量 false，防止回潮。
    /// </summary>
    public static class SunCollect
    {
        public const bool SpawnsFloatingPlus25 = false;
        public const bool SpawnsParticles = false;
    }
}
