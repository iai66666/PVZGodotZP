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
/// 铺草粒子：原版 PARTICLE_SOD_ROLL（compiled/particles/SodRoll.xml.compiled 解码）。
/// - emitter IMAGE_DIRTSMALL，BOX，8 帧随机 cel，随机初始旋转；
/// - system 在 (35,348)，system field 把发射器从 (35,378) 线性移到 (775,348)；
/// - emitter box x 0..25→0..1、y -130..0→-100..0，沿卷草前缘整面发射；
/// - spawnRate 200→100/s，寿命 10..25 帧，launch 100(px/s) 90..180°，friction 0.05/帧、
///   y 加速度 10/帧²，scale 0.7..0.9；
/// - 渲染 TOP order1（高于 SodRoll）；系统在 2s / 2000 tick 结束。
/// 纯进度驱动（无历史状态），seek/截图与 30/60fps 下同一进度得到同一画面。
/// </summary>
public partial class LevelSodParticleNode : Node2D
{
    private const int SystemFrames = 200;
    private const int DirtCelWidth = 40;
    private const int DirtCelHeight = 40;
    private const int DirtFrames = 8;

    private sealed class DirtParticle
    {
        public int BirthFrame;
        public float X0;
        public float Y0;
        public float Vx0;
        public float Vy0;
        public int Life;
        public float Scale;
        public int Cel;
        public float Spin0;
        public float SpinPerFrame;
    }

    private readonly List<List<DirtParticle>> _particleGroups = new();
    private uint _rand = 0x9E3779B9u;
    private bool _built;

    public Vector2 Origin { get; set; } = new(35, 348);
    /// <summary>Additional PARTICLE_SOD_ROLL system origins sharing the same progress (1-2: y=459).</summary>
    public Vector2[] AdditionalOrigins { get; set; } = Array.Empty<Vector2>();
    public bool Active { get; set; }
    public float Progress { get; set; }
    public Texture2D? Texture { get; set; }

    /// <summary>Called when the level runtime is rebuilt with another level/particle list.</summary>
    public void ResetSimulation()
    {
        _built = false;
        _particleGroups.Clear();
    }

    private float NextRand()
    {
        _rand = _rand * 1664525u + 1013904223u;
        return (_rand >> 8) / 16777216f;
    }

    private void Build()
    {
        _built = true;
        _particleGroups.Clear();
        var origins = new List<Vector2> { Origin };
        origins.AddRange(AdditionalOrigins);
        foreach (var origin in origins)
        {
            var group = new List<DirtParticle>();
            // Every original particle system uses its own deterministic LCG from the same
            // seed; resetting here keeps the single 1-1 group bit-identical to the old path.
            _rand = 0x9E3779B9u;
            var accum = 0f;
            for (var frame = 0; frame < SystemFrames; frame++)
            {
                var t = frame / (float)(SystemFrames - 1);
                // spawnRate track is 200/s at t=0 falling linearly to 100/s at t=1.
                accum += (200f - 100f * t) * 0.01f;
                while (accum >= 1f)
                {
                    accum -= 1f;
                    group.Add(CreateParticle(frame, t, origin));
                }
            }
            _particleGroups.Add(group);
        }
    }

    private DirtParticle CreateParticle(int birthFrame, float t, Vector2 origin)
    {
        var center = origin + new Vector2(740f * t, 30f * (1f - t));
        var boxX = NextRand() * Mathf.Lerp(25f, 1f, t);
        var boxY = -NextRand() * Mathf.Lerp(130f, 100f, t);
        var angle = Mathf.DegToRad(Mathf.Lerp(90f, 180f, NextRand()));
        var spinSpeed = Mathf.Lerp(-1720f, 1720f, NextRand());
        return new DirtParticle
        {
            BirthFrame = birthFrame,
            X0 = center.X + boxX,
            Y0 = center.Y + boxY,
            Vx0 = Mathf.Sin(angle),
            Vy0 = Mathf.Cos(angle),
            Life = Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(10f, 25f, NextRand())), 1, 25),
            Scale = Mathf.Lerp(0.7f, 0.9f, NextRand()),
            Cel = Mathf.Clamp((int)(NextRand() * DirtFrames), 0, DirtFrames - 1),
            Spin0 = NextRand() * Mathf.Tau,
            SpinPerFrame = Mathf.DegToRad(spinSpeed * 0.01f),
        };
    }

    public override void _Draw()
    {
        if (!Active || Texture == null)
            return;
        if (!_built)
            Build();
        var progress = Mathf.Clamp(Progress, 0f, 1f);
        var currentFrame = progress * (SystemFrames - 1);
        var systemTime = currentFrame / (SystemFrames - 1);
        var systemAlpha = systemTime <= 0.8f
            ? 1f
            : Mathf.Clamp(1f - (systemTime - 0.8f) / 0.2f, 0f, 1f);
        if (systemAlpha <= 0.001f)
            return;

        foreach (var group in _particleGroups)
        foreach (var particle in group)
        {
            if (particle.BirthFrame > currentFrame)
                break;
            // SpawnParticle calls UpdateParticle once, so a particle born this frame
            // is already one step old.
            var age = (int)(currentFrame - particle.BirthFrame) + 1;
            if (age >= particle.Life)
                continue;
            var x = particle.X0;
            var y = particle.Y0;
            var vx = particle.Vx0;
            var vy = particle.Vy0;
            for (var step = 0; step < age; step++)
            {
                vx *= 0.95f; // FIELD_FRICTION 0.05 per frame
                vy *= 0.95f;
                vy += 0.1f;  // FIELD_ACCELERATION y=10 * 0.01
                x += vx;
                y += vy;
            }
            var u = age / (float)(particle.Life - 1);
            var particleAlpha = u <= 0.7f ? 1f : Mathf.Clamp(1f - (u - 0.7f) / 0.3f, 0f, 1f);
            var alpha = particleAlpha * systemAlpha;
            if (alpha <= 0.001f)
                continue;
            var spin = particle.Spin0 + particle.SpinPerFrame * age;
            DrawSetTransform(new Vector2(x, y), spin, new Vector2(particle.Scale, particle.Scale));
            DrawTextureRectRegion(Texture,
                new Rect2(-DirtCelWidth * 0.5f, -DirtCelHeight * 0.5f, DirtCelWidth, DirtCelHeight),
                new Rect2(particle.Cel * DirtCelWidth, 0f, DirtCelWidth, DirtCelHeight),
                new Color(1f, 1f, 1f, alpha));
        }
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }
}
