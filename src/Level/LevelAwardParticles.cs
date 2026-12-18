using System.Globalization;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Combat;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.Level;

/// <summary>
/// 原版粒子（assets-r6 解码 JSON：r6_native_ui/particles/Starburst.json + Award.json）。
/// - PARTICLE_STARBURST：3 emitter（STAR40×2 + AWARDRAYS_STAR），spawnMinActive 25/20/5，
///   system/particleDuration 50 次 100Hz 更新；半径 1..75、launchSpeed 500..1800 ×0.01 →
///   5..18 px/tick；FIELD_FRICTION 1 x/y=0.05 → v*=0.95/tick（无 ×0.01）；FIELD_ACCELERATION
///   y=0.5 → vy+=0.005/tick；scale 0.1..0.3；spinSpeed 原始 -720..720 → 0.8 时 -90..90，每秒单位
///   ×0.01°/tick（r6 修正：v5 曾把 °/s 当 °/tick，旋转快 100 倍）；alpha 0.8 前 1，之后线性到 0。
///   系统在 (coin.x+30, coin.y+30)，order=coin+1；寿命 0.5 s。
/// - PARTICLE_SEED_PACKET_PICKUP = Award.xml（3D 加速时 attached，order=coin-1，位置=卡包中心）：
///   AwardRay1..8：rays1/2 交替（Ray1,2,5,6=1；Ray3,4,7,8=2），初始 spinAngle
///   0/180/90/270 重复，brightness 0.1/0.2/0.3/0.4 重复；Ray1..4 spinSpeed -30..-60，
///   Ray5..8 -41..-70（均为 原始°/s ×0.01 = °/100Hz tick）；寿命 1500；scale 0.4→10
///   （前 10% 为 CURVE_EASE_IN 二次曲线），alpha 0.7→0.9（前 50%）；spawnMinActive 曲线
///   Ray1..4 1@0.01→4@0.20（出生 15/110/205/300 tick），Ray5..8 1@0.02→4@0.21（30/125/220/315）。
/// 纯 logic-tick 驱动（100Hz），30/60 fps 与 SeekTo 结果一致。
/// 同系统还有 AwardGlow / AwardFlash1..4（r6 已解码，r8b 补画；见下方常量）：
///   AwardGlow (emitter8, flags256 additive, IMAGE_AWARDGLOW 32x32)：systemDuration 未设
///     回退 particleDuration=1500；spawnMinActive 在 t=0.18 起 1 个（systemAge 270）；
///     particleAlpha/RGB 全 1、无 spin；scale 0.1→150 @t0.25 EASE_IN（之后保持 150）。
///   AwardFlash1 (emitter12, flags256 additive)：systemDuration 回退 30；age0 生 1 个，
///     dur30，scale 1→25 linear，particleRGB(1,1,0.5)，alpha .6（t≤.5）→0，brightness .5
///     （PvzpParticle.cpp GetRenderParams: brightness 同时乘 RGB 与 alpha）。
///   AwardFlash2..4 (emitter11/10/9, flags0 normal blend)：systemDuration200；分别
///     age80/120/160（t=.4/.6/.8）生 1 个，dur40，scale1→25 linear，RGB(1,1,.8)，
///     alpha .2（t≤.5）→0，brightness1。Flash1 画在 additive AwardRaysLayer；
///     Flash2..4 画在普通混合的 AwardLayer、卡包之下（源 render order coin-1）。
/// </summary>
public sealed class LevelAwardParticles
{
    private sealed class StarParticle
    {
        public int Emitter;
        public Vector2 Position;
        public Vector2 Velocity;
        public float Spin;
        public float SpinStart;
        public float SpinEnd;
        public float Scale;
        public int Life;
        public float TintR;
        public float TintG;
        public float TintB;
    }

    private sealed class RayParticle
    {
        public int Emitter;
        public int BirthTick;
        public float Spin;
        public float SpinSpeed;
        public float Brightness;
        public int Life = 1500;
    }

    // Raw Award.xml ray angles (degrees): AwardRay1..8 = 0,180,90,270,0,180,90,270.
    private static readonly float[] RaySpinAngleDeg = { 0f, 180f, 90f, 270f, 0f, 180f, 90f, 270f };
    // Raw spawnMinActive curve crossings of integer 1,2,3,4 (100 Hz ticks, systemDuration 1500).
    private static readonly int[] RayBirthsLow = { 15, 110, 205, 300 };   // Ray1..4: 1@0.01 -> 4@0.20
    private static readonly int[] RayBirthsHigh = { 30, 125, 220, 315 };  // Ray5..8: 1@0.02 -> 4@0.21
    // Award.xml emitter8/12/11/10/9. AwardGlow birth: first systemAge with t>0.18 over
    // systemDuration 1500 (t=age/(1500-1)) => 270. Flashes: ceil(t*199) for t=.4/.6/.8.
    public const int AwardGlowBirthTick = 270;
    public const int AwardGlowSystemTicks = 1500;
    public static readonly int[] AwardFlashBirthTicks = { 0, 80, 120, 160 }; // Flash1..4
    public static readonly int[] AwardFlashDurations = { 30, 40, 40, 40 };

    private readonly Mt19937 _rng = new(0x5EED5EEDu);
    private readonly List<StarParticle> _stars = new();
    private readonly List<RayParticle> _rays = new();
    private int _startTick;

    /// <summary>PARTICLE_SEED_PACKET_PICKUP only exists while 3D Acceleration is on (source).</summary>
    public bool RaysEnabled { get; private set; }
    public int StarCount => _stars.Count;
    public int RayCount => _rays.Count;

    /// <summary>AwardGlow emitter8 is alive for systemAge 270..1499; gated by 3D option like all of Award.xml.</summary>
    public bool GlowAliveAt(int nowTick) =>
        RaysEnabled && nowTick - _startTick >= AwardGlowBirthTick && nowTick - _startTick < AwardGlowSystemTicks;

    /// <summary>Number of AwardFlash1..4 particles alive at this tick (r8 I).</summary>
    public int ActiveFlashCountAt(int nowTick)
    {
        if (!RaysEnabled)
            return 0;
        var systemAge = nowTick - _startTick;
        if (systemAge < 0)
            return 0;
        var count = 0;
        for (var i = 0; i < AwardFlashBirthTicks.Length; i++)
        {
            if (systemAge >= AwardFlashBirthTicks[i] && systemAge < AwardFlashBirthTicks[i] + AwardFlashDurations[i])
                count++;
        }
        return count;
    }

    public void Start(Vector2 systemCenter, int startTick, bool includeRays = true)
    {
        _startTick = startTick;
        RaysEnabled = includeRays;
        _stars.Clear();
        _rays.Clear();

        // Starburst.json emitter 0/1/2 -> spawnMinActive 25/20/5 at t=0, circle radius 1..75.
        for (var i = 0; i < 25; i++)
            _stars.Add(CreateStar(0, systemCenter));
        for (var i = 0; i < 20; i++)
            _stars.Add(CreateStar(1, systemCenter));
        for (var i = 0; i < 5; i++)
            _stars.Add(CreateStar(2, systemCenter));

        if (includeRays)
        {
            for (var emitter = 0; emitter < 8; emitter++)
            {
                var bright = 0.1f + emitter % 4 * 0.1f;
                // AwardRay1..4 (-30..-60 raw) / AwardRay5..8 (-41..-70 raw), in °/s; the engine
                // multiplies particleSpinSpeed by 0.01 per 100 Hz update (PvzpParticle.cpp L654).
                var spinMin = emitter < 4 ? -60f : -70f;
                var spinMax = emitter < 4 ? -30f : -41f;
                var births = emitter < 4 ? RayBirthsLow : RayBirthsHigh;
                foreach (var birth in births)
                {
                    _rays.Add(new RayParticle
                    {
                        Emitter = emitter,
                        BirthTick = birth,
                        Spin = Mathf.DegToRad(RaySpinAngleDeg[emitter]),
                        SpinSpeed = Mathf.DegToRad((spinMin + (float)_rng.NextFloatRange(spinMax - spinMin)) * 0.01f),
                        Brightness = bright,
                    });
                }
            }
        }

        GD.Print($"LEVEL award particles start star={_stars.Count} rays={_rays.Count} " +
                 $"raysEnabled={RaysEnabled} (3D acceleration) tick={startTick}");
    }

    private StarParticle CreateStar(int emitter, Vector2 center)
    {
        var angle = (float)_rng.NextFloatRange(Mathf.Tau);
        var radius = 1f + (float)_rng.NextFloatRange(74f);
        var speed = (500f + (float)_rng.NextFloatRange(1300f)) * 0.01f;
        // particleSpinSpeed raw -720..720 → ±90 at t=0.8, in °/s; ×0.01 gives °/100Hz tick.
        var spinStart = Mathf.DegToRad((-720f + (float)_rng.NextFloatRange(1440f)) * 0.01f);
        var spinEnd = Mathf.DegToRad((-90f + (float)_rng.NextFloatRange(180f)) * 0.01f);
        return new StarParticle
        {
            Emitter = emitter,
            Position = center + new Vector2(Mathf.Sin(angle) * radius, Mathf.Cos(angle) * radius),
            Velocity = new Vector2(Mathf.Sin(angle) * speed, Mathf.Cos(angle) * speed),
            Spin = (float)_rng.NextFloatRange(Mathf.Tau), // PARTICLE_RANDOM_LAUNCH_SPIN (flag bit 0)
            SpinStart = spinStart,
            SpinEnd = spinEnd,
            Scale = 0.1f + (float)_rng.NextFloatRange(0.2f),
            Life = 50,
            TintR = 1f,
            TintG = emitter == 0 ? 0.9f : emitter == 1 ? 1f : 0.6f + (float)_rng.NextFloatRange(0.1f),
            TintB = emitter == 0 ? (float)_rng.NextFloatRange(0.4f)
                : emitter == 1 ? 0.6f + (float)_rng.NextFloatRange(0.2f) : 0f,
        };
    }

    private static void DrawCenteredAwardGlow(CanvasItem canvas, Texture2D glow, Vector2 center,
        float scale, Color color)
    {
        var width = glow.GetWidth() * scale;
        var height = glow.GetHeight() * scale;
        canvas.DrawTextureRect(glow,
            new Rect2(center.X - width * 0.5f, center.Y - height * 0.5f, width, height), false, color);
    }

    /// <summary>Additive part (flags=256): AwardGlow (emitter8) + AwardFlash1 (emitter12).</summary>
    public void DrawAdditiveGlowAndFlash(CanvasItem canvas, int nowTick, Vector2 center, Texture2D? glow)
    {
        if (!RaysEnabled || glow == null)
            return;
        var systemAge = nowTick - _startTick;
        if (systemAge < 0)
            return;
        // AwardGlow emitter8: spawnMinActive 0 -> 1 at t>0.18 (age270); scale
        // 0.1@0 -> 150@t0.25 CURVE_EASE_IN (quadratic) then hold; no spin; white alpha1.
        if (systemAge >= AwardGlowBirthTick && systemAge < AwardGlowSystemTicks)
        {
            var t = (systemAge - AwardGlowBirthTick) / (float)(AwardGlowSystemTicks - 1);
            var u = Mathf.Clamp(t / 0.25f, 0f, 1f);
            var scale = 0.1f + (150f - 0.1f) * u * u;
            DrawCenteredAwardGlow(canvas, glow, center, scale, Colors.White);
        }

        // AwardFlash1 emitter12: flags256 additive, age0 spawn, dur30; scale1->25 linear;
        // RGB(1,1,.5), alpha .6 until t=.5 then linear 0; brightness .5 multiplies both
        // colour and alpha (PvzpParticle.cpp GetRenderParams L903-908).
        if (systemAge < AwardFlashDurations[0])
        {
            var t = systemAge / (float)(AwardFlashDurations[0] - 1);
            var scale = 1f + 24f * t;
            var alpha = t <= 0.5f ? 0.6f : Mathf.Lerp(0.6f, 0f, (t - 0.5f) / 0.5f);
            const float brightness = 0.5f;
            DrawCenteredAwardGlow(canvas, glow, center, scale,
                new Color(brightness, brightness, 0.5f * brightness, alpha * brightness));
        }
    }

    /// <summary>Normal alpha-blend part (flags=0): AwardFlash2..4 (emitters11/10/9), systemDuration 200.</summary>
    public void DrawNormalFlashes(CanvasItem canvas, int nowTick, Vector2 center, Texture2D? glow)
    {
        if (!RaysEnabled || glow == null)
            return;
        var systemAge = nowTick - _startTick;
        if (systemAge < 0 || systemAge >= 200)
            return;
        for (var i = 1; i <= 3; i++)
        {
            var birth = AwardFlashBirthTicks[i];
            var duration = AwardFlashDurations[i];
            if (systemAge < birth || systemAge >= birth + duration)
                continue;
            var t = (systemAge - birth) / (float)(duration - 1);
            var scale = 1f + 24f * t;
            // particleAlpha: .2 for t<=.5, then linear to 0 at t=1; RGB(1,1,.8), brightness1.
            var alpha = t <= 0.5f ? 0.2f : Mathf.Lerp(0.2f, 0f, (t - 0.5f) / 0.5f);
            DrawCenteredAwardGlow(canvas, glow, center, scale, new Color(1f, 1f, 0.8f, alpha));
        }
    }

    public void DrawRays(CanvasItem canvas, int nowTick, Vector2 center,
        Texture2D? rays1, Texture2D? rays2)
    {
        if (!RaysEnabled || (rays1 == null && rays2 == null))
            return;
        foreach (var ray in _rays)
        {
            var age = nowTick - _startTick - ray.BirthTick;
            if (age < 0 || age >= ray.Life)
                continue;
            var t = age / (ray.Life - 1f);
            // particleScale track: 0.4 @0 (CURVE_EASE_IN → quadratic) to 10.0 @0.1, linear after?
            // (track ends at 0.1; after last node the last value 10 holds).
            var scale = t < 0.1f
                ? 0.4f + (10f - 0.4f) * Mathf.Pow(t / 0.1f, 2f)
                : 10f;
            var alpha = t < 0.5f ? Mathf.Lerp(0.7f, 0.9f, t / 0.5f) : 0.9f;
            var texture = ray.Emitter is 2 or 3 or 6 or 7 ? rays2 : rays1;
            if (texture == null)
                continue;
            var tint = new Color(ray.Brightness, ray.Brightness, ray.Brightness, alpha);
            var width = texture.GetWidth() * scale;
            var height = texture.GetHeight() * scale;
            // Spin at age a: initial particleSpinAngle + spinSpeedPerTick*(a+1); spinSpeed is already
            // ×0.01°/tick. v5 used the raw °/s as °/tick (100× too fast).
            canvas.DrawSetTransform(center, ray.Spin + ray.SpinSpeed * (age + 1), Vector2.One);
            canvas.DrawTextureRect(texture,
                new Rect2(-width * 0.5f, -height * 0.5f, width, height), false, tint);
        }
        canvas.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    public void DrawStars(CanvasItem canvas, int nowTick, Texture2D? star40, Texture2D? raysStar)
    {
        foreach (var star in _stars)
        {
            var age = nowTick - _startTick;
            if (age < 0 || age >= star.Life)
                continue;
            // Simulate the original per-tick field order: friction -> acceleration ->
            // position. At most 50 steps, so the loop is cheap and exact at any render fps.
            var x = star.Position.X;
            var y = star.Position.Y;
            var vx = star.Velocity.X;
            var vy = star.Velocity.Y;
            var spin = star.Spin;
            var t = age / (star.Life - 1f);
            for (var step = 0; step <= age; step++)
            {
                var u = star.Life <= 1 ? 0f : step / (star.Life - 1f);
                // particleSpinSpeed: -720..720 → ±90 at t=0.8; ×0.01 → °/tick (was 100× too fast).
                var spinSpeed = u <= 0.8f
                    ? Mathf.Lerp(star.SpinStart, star.SpinEnd, u / 0.8f)
                    : star.SpinEnd;
                spin += spinSpeed;
                vx *= 0.95f;       // FIELD_FRICTION x=0.05 -> v *= 1-0.05 (no ×0.01 for friction)
                vy *= 0.95f;
                vy += 0.005f;      // FIELD_ACCELERATION y=0.5 * 0.01
                x += vx;
                y += vy;
            }

            var alpha = t <= 0.8f ? 1f : Mathf.Clamp(1f - (t - 0.8f) / 0.2f, 0f, 1f);
            var texture = star.Emitter == 2 ? raysStar : star40;
            if (texture == null)
                continue;
            var red = star.TintR;
            var green = star.TintG;
            var blue = star.TintB;
            var width = texture.GetWidth() * star.Scale;
            var height = texture.GetHeight() * star.Scale;
            canvas.DrawSetTransform(new Vector2(x, y), spin, Vector2.One);
            canvas.DrawTextureRect(texture,
                new Rect2(-width * 0.5f, -height * 0.5f, width, height), false,
                new Color(red, green, blue, alpha));
        }
        canvas.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }
}
