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

    /// <summary>街道预览被抽中的一个网格坐标（尚未加 Y/X 抖动）。</summary>
    public readonly record struct StreetZombieCell(int Column, int Row);

    /// <summary>
    /// CutScene::PlaceStreetZombies / PlaceAZombie 的候选格表：x 外层、y 内层，
    /// 跳过禁格 (4,0)。5x5 原版为 24 格。
    /// </summary>
    public static List<(int X, int Y)> CreateStreetZombieCells(int gridColumns, int gridRows)
    {
        if (gridColumns <= 0 || gridRows <= 0)
            throw new ArgumentException("street grid must be positive");
        var availableCells = StreetGridCellCount(gridColumns, gridRows);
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
        return available;
    }

    /// <summary>
    /// 0x43a625 → 0x439590 → 0x4394a0 → 0x511570：每个预览僵尸先对当前剩余格
    /// 做一次 Rand(available.Count) 均匀抽格并移除（不重复）。只消耗这一抽；
    /// 抖动必须在同一个 preview 的 AddZombieInRow/Zombie::Initialize RNG 之后再由
    /// <see cref="ApplyStreetZombieJitter"/> 抽取（0x439140）。
    /// </summary>
    public static StreetZombieCell PickStreetZombieCell(List<(int X, int Y)> available, Mt19937 rng)
    {
        ArgumentNullException.ThrowIfNull(available);
        ArgumentNullException.ThrowIfNull(rng);
        if (available.Count == 0)
            throw new InvalidOperationException("street preview has no available cells");
        var pick = rng.NextBelow(available.Count);
        var (gridX, gridY) = available[pick];
        available.RemoveAt(pick);
        return new StreetZombieCell(gridX, gridY);
    }

    /// <summary>
    /// r129 type-aware variant of PickStreetZombieCell: within the same x-major candidate
    /// order, first remove the cells that CutScene::CanZombieGoInGridSpot rejects for this
    /// zombie type (pool rules). The chosen cell is then removed from <paramref name="available"/>
    /// exactly like the generic pick. Non-pool callers keep the legacy rule above.
    /// </summary>
    public static StreetZombieCell PickStreetZombieCell(
        List<(int X, int Y)> available,
        Mt19937 rng,
        int actorTypeIndex,
        int gridColumns,
        int gridRows,
        bool poolStage,
        bool roofStage = false)
    {
        ArgumentNullException.ThrowIfNull(available);
        ArgumentNullException.ThrowIfNull(rng);
        var candidates = new List<(int X, int Y)>(available.Count);
        foreach (var cell in available)
        {
            if (StreetPreviewRules.CanUseGridCell(actorTypeIndex, gridColumns, gridRows,
                    cell.X, cell.Y, poolStage, roofStage))
                candidates.Add(cell);
        }
        if (candidates.Count == 0)
            throw new InvalidOperationException($"street preview has no available cell for type {actorTypeIndex}");
        var pick = candidates[rng.NextBelow(candidates.Count)];
        available.Remove(pick);
        return new StreetZombieCell(pick.X, pick.Y);
    }

    /// <summary>抽格后、抖动前的基础落点：x = originX + col*stepX, y = originY + row*stepY (+奇数列偏移)。</summary>
    public static (float X, float Y) StreetZombieBasePosition(
        StreetZombieCell cell, int originX, int originY, int stepX, int stepY, int oddColumnYOffset) =>
        (originX + cell.Column * stepX,
         originY + cell.Row * stepY + (cell.Column % 2 == 1 ? oddColumnYOffset : 0));

    /// <summary>
    /// 0x439140 的抖动阶段：在同一个 preview 的网格抽取与 Initialize RNG 都完成后，
    /// 先 Y 抖动 Rand(jitterY) 再 X 抖动 Rand(jitterX)（原版普通分支顺序）。
    /// x = baseX + jitterX，y = baseY + jitterY。
    /// </summary>
    public static StreetZombieSlot ApplyStreetZombieJitter(
        StreetZombieCell cell,
        int originX,
        int originY,
        int stepX,
        int stepY,
        int oddColumnYOffset,
        int jitterX,
        int jitterY,
        Mt19937 rng,
        int actorTypeIndex = -1,
        bool poolStage = false,
        int jitterMinX = 0,
        int jitterMinY = 0,
        bool roofStage = false,
        bool row4XOnly = false)
    {
        ArgumentNullException.ThrowIfNull(rng);
        var (x, y) = StreetZombieBasePosition(cell, originX, originY, stepX, stepY, oddColumnYOffset);
        // R52 CutScene.cpp 153-157: roof pre-jitter adjustment mPosY -= row*2 - col*7 + 30;
        // mPosX -= 5 (the ordinary Y/X Rand(15) jitter still follows).
        if (roofStage)
        {
            y -= cell.Row * 2 - cell.Column * 7 + 30;
            x -= 5f;
        }
        // r129 CutScene::PlaceAZombie's ZOMBONI branch adjusts the raw slot and skips the
        // Rand(15) Y/X jitter entirely. Only the original pool path opts into this; the
        // legacy generic method/default arguments keep their existing RNG sequence.
        if (StreetPreviewRules.TryGetSpecialSlotOffset(actorTypeIndex, poolStage, out var offsetX, out var offsetY))
            return new StreetZombieSlot(cell.Column, cell.Row, x + offsetX, y + offsetY);
        // r132 LittleTrouble: CutScene.cpp:163-167 adds Rand(50)-25 to Y then X (jitterMin = -25)
        // instead of the ordinary Rand(15) non-negative jitter. The draw order (Y then X) and
        // draw count (2) stay identical; only the offsets differ (data-driven, default 0).
        // R54 W5R2-MECH-01 source CutScene.cpp 172-180: when CanShowAlmanac()/CanShowStore()
        // (unlocked by level>=15/25 or finished adventure), row4 zombies take X-only jitter:
        // no Y draw at all, X uses the FIRST Rand(15) this preview would otherwise spend on Y.
        if (row4XOnly && cell.Row == 4)
        {
            var onlyX = jitterX > 0 ? rng.NextBelow(jitterX) : 0;
            return new StreetZombieSlot(cell.Column, cell.Row,
                x + jitterMinX + onlyX, y + jitterMinY);
        }
        var jitterOffsetY = jitterY > 0 ? rng.NextBelow(jitterY) : 0;
        var jitterOffsetX = jitterX > 0 ? rng.NextBelow(jitterX) : 0;
        return new StreetZombieSlot(cell.Column, cell.Row,
            x + jitterMinX + jitterOffsetX, y + jitterMinY + jitterOffsetY);
    }

    /// <summary>
    /// 纯落点便捷算法（无 Actor RNG 的调用方/单元测试用）：逐个抽格后立即抽 Y/X 抖动。
    /// 真实街景预览由 LevelRuntime 在每个 preview 的抽格与抖动之间插入该 zombie 的
    /// AddZombieInRow/Zombie::Initialize RNG（0x439590：0x4394a0 抽格 → 0x439140 先初始化再抖动），
    /// 所以生产路径使用 <see cref="PickStreetZombieCell"/> + PreviewPosition resolver +
    /// <see cref="ApplyStreetZombieJitter"/>，不能直接调用本方法后再统一 spawn。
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

        var available = CreateStreetZombieCells(gridColumns, gridRows);
        count = Math.Clamp(count, 0, available.Count);
        var slots = new List<StreetZombieSlot>(count);
        for (var i = 0; i < count; i++)
        {
            var cell = PickStreetZombieCell(available, rng);
            slots.Add(ApplyStreetZombieJitter(cell, originX, originY, stepX, stepY,
                oddColumnYOffset, jitterX, jitterY, rng));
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
