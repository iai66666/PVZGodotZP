using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.Simulation;

namespace PVZGodotZP.Presentation.Battle;

/// <summary>Common interpolation helper: views track the last two simulation tick positions.</summary>
public abstract partial class BattleEntityView : Node2D
{
    public EntityId Id { get; protected set; }
    protected Vector2 Previous;
    protected Vector2 Current;
    protected int LastTick = -1;

    public void Track(float x, float y, int tick, Vector2 offset = default)
    {
        var target = new Vector2(x, y) + offset;
        if (LastTick != tick)
        {
            Previous = LastTick < 0 ? target : Current;
            Current = target;
            LastTick = tick;
        }
    }

    public void ApplyAlpha(float alpha)
    {
        Position = Previous.Lerp(Current, Mathf.Clamp(alpha, 0f, 1f));
    }
}

/// <summary>All eight 1-x plants. The three original reanims are used where available;
/// the remaining seeds get a distinct local fallback until the asset bundle lands.</summary>
public sealed partial class PlantView : BattleEntityView
{
    public int SeedIndex { get; }
    public int Row { get; }
    public ReanimActor? Actor { get; }
    public ManifestPlantActor? BundleActor { get; }
    private readonly Color _fallbackColor;
    private bool _potatoRiseStarted;
    private bool _potatoArmed;
    private string _chomperAnimation = "";
    private bool _sleeping;

    public PlantView(EntityId id, int seedIndex, string plantId, BattleAssets assets, int row)
    {
        Id = id;
        SeedIndex = seedIndex;
        Row = row;
        ZIndex = 10 + row * 10;
        _fallbackColor = seedIndex switch
        {
            SimCombat.SeedPeashooter => new Color(0.30f, 0.75f, 0.20f),
            SimCombat.SeedSunflower => new Color(0.95f, 0.78f, 0.18f),
            SimCombat.SeedCherryBomb => new Color(0.80f, 0.15f, 0.12f),
            SimCombat.SeedWallNut => new Color(0.55f, 0.34f, 0.12f),
            SimCombat.SeedPotatoMine => new Color(0.62f, 0.42f, 0.20f),
            SimCombat.SeedSnowPea => new Color(0.35f, 0.82f, 0.95f),
            SimCombat.SeedChomper => new Color(0.62f, 0.30f, 0.72f),
            SimCombat.SeedRepeater => new Color(0.24f, 0.62f, 0.18f),
            SimCombat.SeedPuffShroom => new Color(0.55f, 0.42f, 0.65f),
            _ => new Color(0.30f, 0.75f, 0.20f),
        };

        if (assets.Manifest?.Plants.TryGetValue(plantId, out var visual) == true &&
            assets.BundleReanim != null)
        {
            try
            {
                var bundleActor = new ManifestPlantActor(visual, assets.BundleReanim);
                AddChild(bundleActor);
                if (seedIndex == SimCombat.SeedPotatoMine)
                {
                    bundleActor.PlayBody("anim_rise", false);
                    _potatoRiseStarted = true;
                }
                else
                {
                    bundleActor.PlayIdle();
                }

                BundleActor = bundleActor;
                return;
            }
            catch (Exception ex)
            {
                GD.PrintErr($"BATTLE bundle plant failed ({plantId}): {ex.Message}");
            }
        }

        if (assets.Reanim == null)
            return;
        var kind = seedIndex switch
        {
            SimCombat.SeedPeashooter => ReanimActorKind.PeaShooter,
            SimCombat.SeedSunflower => ReanimActorKind.SunFlower,
            SimCombat.SeedWallNut => ReanimActorKind.WallNut,
            _ => (ReanimActorKind?)null,
        };
        if (kind == null)
            return;
        try
        {
            var actor = new ReanimActor { Name = "Reanim" };
            AddChild(actor);
            actor.Configure(kind.Value, assets.Reanim,
                kind == ReanimActorKind.PeaShooter ? "PeaShooter" : null);
            actor.PlayIdle();
            Actor = actor;
        }
        catch (Exception ex)
        {
            GD.PrintErr($"BATTLE plant reanim failed ({seedIndex}): {ex.Message}");
        }
    }

    public void UpdateFrom(PlantEntity plant, int tick)
    {
        Track(plant.X - 4, plant.Y - 3, tick);
        if (BundleActor == null)
            return;
        if (SeedIndex == SimCombat.SeedPuffShroom)
        {
            if (plant.Sleeping && !_sleeping)
            {
                BundleActor.PlayBody("anim_sleep", true);
                _sleeping = true;
            }
            else if (!plant.Sleeping && _sleeping)
            {
                BundleActor.PlayIdle();
                _sleeping = false;
            }
        }
        if (SeedIndex == SimCombat.SeedPotatoMine)
        {
            if (plant.State == 0 && !_potatoRiseStarted)
            {
                BundleActor.PlayBody("anim_rise", false);
                _potatoRiseStarted = true;
            }
            else if (plant.State == 1 && !_potatoArmed)
            {
                BundleActor.PlayBody("anim_armed", true);
                _potatoArmed = true;
            }
        }
        else if (SeedIndex == SimCombat.SeedChomper)
        {
            var animation = plant.State switch
            {
                1 => "anim_bite",
                2 => "anim_chew",
                _ => "anim_idle",
            };
            if (!string.Equals(animation, _chomperAnimation, StringComparison.Ordinal))
            {
                BundleActor.PlayBody(animation, true);
                _chomperAnimation = animation;
            }
        }
    }

    public void Shoot()
    {
        if (BundleActor != null)
            BundleActor.PlayShoot();
        else
            Actor?.PlayShoot(1.35f);
    }

    /// <summary>World-space muzzle point from the head reanim, or null if absent.</summary>
    public Vector2? GetMuzzleGlobal()
    {
        if (BundleActor != null)
            return BundleActor.GetMuzzleGlobal();
        var actor = Actor;
        if (actor == null)
            return null;
        var player = actor.Head ?? actor.Body;
        foreach (var marker in new[] { "idle_mouth", "anim_head_idle", "anim_shooting" })
            if (player?.HasTrack(marker) == true)
                return player.GetTrackPointGlobal(marker);
        return null;
    }

    public void Tick()
    {
        if (Actor?.Head is { IsFinished: true })
            Actor.PlayHead("anim_head_idle");
        if (BundleActor?.Head is { IsFinished: true } head)
            head.TryPlay(BundleActor.HeadIdleAnimation, true);
    }

    public override void _Draw()
    {
        if (Actor != null || BundleActor != null)
            return;
        switch (SeedIndex)
        {
            case SimCombat.SeedCherryBomb:
                DrawCircle(new Vector2(30, 34), 18, _fallbackColor);
                DrawCircle(new Vector2(52, 34), 18, _fallbackColor.Lightened(0.1f));
                DrawRect(new Rect2(38, 12, 5, 20), new Color(0.2f, 0.5f, 0.12f));
                break;
            case SimCombat.SeedPotatoMine:
                DrawCircle(new Vector2(40, 46), 26, _fallbackColor);
                DrawCircle(new Vector2(33, 38), 3, Colors.Black);
                DrawCircle(new Vector2(47, 38), 3, Colors.Black);
                DrawRect(new Rect2(30, 58, 20, 8), _fallbackColor.Darkened(0.25f));
                break;
            case SimCombat.SeedSnowPea:
                DrawCircle(new Vector2(40, 34), 24, _fallbackColor);
                DrawCircle(new Vector2(32, 32), 4, Colors.White);
                DrawCircle(new Vector2(48, 32), 4, Colors.White);
                DrawRect(new Rect2(37, 52, 6, 24), _fallbackColor.Darkened(0.3f));
                break;
            case SimCombat.SeedChomper:
                DrawCircle(new Vector2(40, 38), 28, _fallbackColor);
                DrawRect(new Rect2(20, 38, 40, 12), new Color(0.18f, 0.06f, 0.08f));
                DrawRect(new Rect2(27, 40, 4, 8), Colors.White);
                DrawRect(new Rect2(49, 40, 4, 8), Colors.White);
                DrawRect(new Rect2(36, 56, 8, 20), _fallbackColor.Darkened(0.3f));
                break;
            case SimCombat.SeedRepeater:
                DrawCircle(new Vector2(30, 34), 21, _fallbackColor);
                DrawCircle(new Vector2(52, 30), 19, _fallbackColor.Lightened(0.1f));
                DrawRect(new Rect2(36, 50, 8, 26), _fallbackColor.Darkened(0.35f));
                break;
            default:
                DrawCircle(new Vector2(40, 34), 26, _fallbackColor);
                DrawCircle(new Vector2(40, 34), 20, _fallbackColor.Lightened(0.25f));
                DrawRect(new Rect2(36, 50, 8, 26), _fallbackColor.Darkened(0.35f));
                break;
        }
    }
}

/// <summary>Zombie with walk/eat/death switching. Keeps playing the death animation after the entity is freed.</summary>
public sealed partial class ZombieView : BattleEntityView
{
    public ReanimActor? Actor { get; }
    public ManifestZombieActor? BundleActor { get; }
    public bool Dying { get; private set; }
    public bool Finished { get; private set; }
    private ZombiePhase _phase = (ZombiePhase)(-1);
    private readonly int _typeIndex;
    private bool _poleJumping;
    private ZombieGaitAnimator? _gait;
    private float _gaitX;
    private int _gaitTick = -1;
    private bool _gaitInitialized;
    private bool _paperBroken;
    private int _paperMadTicks;
    private int _paperMadTick = -1;
    private bool _paperNoPaperStarted;
    private float _deathTime;
    private float _flash;

    public ZombieView(EntityId id, BattleAssets assets, int row, int typeIndex, string zombieId)
    {
        Id = id;
        _typeIndex = typeIndex;
        ZIndex = 15 + row * 10;

        if (assets.Manifest?.Zombies.TryGetValue(zombieId, out var visual) == true &&
            assets.BundleReanim != null)
        {
            try
            {
                var bundleActor = new ManifestZombieActor(visual, assets.BundleReanim,
                    typeIndex == SimCombat.ZombiePoleVaulter);
                AddChild(bundleActor);
                bundleActor.PlayWalk();
                BundleActor = bundleActor;
                _gait = ZombieGaitAnimator.TryCreate(bundleActor.BodyDefinition);
                return;
            }
            catch (Exception ex)
            {
                GD.PrintErr($"BATTLE bundle zombie failed ({zombieId}): {ex.Message}");
            }
        }

        if (assets.Reanim == null)
            return;
        try
        {
            var actor = new ReanimActor { Name = "Reanim" };
            AddChild(actor);
            actor.Configure(ReanimActorKind.Zombie, assets.Reanim);
            if (typeIndex == SimCombat.ZombieCone)
                actor.Body?.HiddenTracks.Remove("anim_cone");
            else if (typeIndex == SimCombat.ZombieBucket)
                actor.Body?.HiddenTracks.Remove("anim_bucket");
            else if (typeIndex == SimCombat.ZombieFlag)
                actor.Body?.HiddenTracks.Remove("Zombie_flaghand");

            if (typeIndex == SimCombat.ZombiePoleVaulter)
            {
                AddChild(new Line2D
                {
                    Name = "PoleVaulterPole",
                    Width = 4f,
                    DefaultColor = new Color(0.48f, 0.29f, 0.12f),
                    Antialiased = false,
                    ZIndex = 40,
                    Points = new[] { new Vector2(8, 126), new Vector2(82, 4) },
                });
            }

            actor.PlayWalk();
            Actor = actor;
        }
        catch (Exception ex)
        {
            GD.PrintErr($"BATTLE zombie reanim failed: {ex.Message}");
        }
    }

    public void UpdateFrom(ZombieEntity zombie, int tick)
    {
        if (_typeIndex == SimCombat.ZombieNewspaper && zombie.ShieldState == ZombieShieldState.Mad &&
            !_paperBroken)
            OnShieldBroken();
        if (_paperBroken && tick != _paperMadTick)
        {
            _paperMadTick = tick;
            _paperMadTicks++;
        }

        var gasping = _paperBroken && _paperMadTicks < 40;
        var walking = _gait != null && !gasping && zombie.Phase == ZombiePhase.Walking &&
                      zombie.VaultTicks <= 0;
        if (walking)
        {
            if (!_gaitInitialized)
            {
                _gait!.ResetVisual(zombie.X);
                _gaitX = zombie.X;
                _gaitInitialized = true;
                _gaitTick = -1;
            }
            if (tick != _gaitTick)
            {
                _gait!.Speed = zombie.Speed;
                _gaitX += _gait.Advance(zombie.ChilledTicks > 0);
                _gaitTick = tick;
            }
            Track(_gaitX, zombie.Y, tick, new Vector2(0, -40));
            BundleActor?.SeekWalkPhase(_gait!.Normalized);
        }
        else
        {
            _gaitInitialized = false;
            _gaitTick = -1;
            Track(zombie.X, zombie.Y, tick, new Vector2(0, -40));
        }
        if (Dying)
            return;
        if (gasping)
            return;
        if (_paperBroken && !_paperNoPaperStarted && _paperMadTicks >= 40)
        {
            _paperNoPaperStarted = true;
            if (zombie.Phase == ZombiePhase.Eating)
                BundleActor?.PlayEatNoPaper();
            else
                BundleActor?.PlayWalkNoPaper();
        }
        if (_phase != zombie.Phase)
        {
            _phase = zombie.Phase;
            switch (zombie.Phase)
            {
                case ZombiePhase.Eating:
                    if (_paperBroken)
                        BundleActor?.PlayEatNoPaper();
                    else
                        BundleActor?.PlayEat();
                    Actor?.PlayBody("anim_eat", true);
                    break;
                case ZombiePhase.Dying:
                    BeginDeath();
                    break;
                default:
                    if (_paperBroken)
                        BundleActor?.PlayWalkNoPaper();
                    else
                        BundleActor?.PlayWalk();
                    Actor?.PlayWalk();
                    break;
            }
        }

        if (!Dying && BundleActor != null && _typeIndex == SimCombat.ZombiePoleVaulter)
        {
            var jumping = zombie.VaultTicks > 0;
            if (jumping != _poleJumping)
            {
                _poleJumping = jumping;
                if (jumping)
                    BundleActor.PlayJump();
                else
                    BundleActor.PlayWalk();
            }
        }
    }

    public void BeginDeath()
    {
        if (Dying)
            return;
        Dying = true;
        _deathTime = 0f;
        if (BundleActor != null)
            BundleActor.PlayDeath();
        else
            Actor?.PlayBody("anim_death", false, 1.5f);
    }

    public void OnShieldBroken()
    {
        if (_paperBroken || _typeIndex != SimCombat.ZombieNewspaper)
            return;
        _paperBroken = true;
        _paperMadTicks = 0;
        _paperMadTick = -1;
        _paperNoPaperStarted = false;
        BundleActor?.SetPaperVisible(false);
        BundleActor?.PlayPaperGasp();
    }

    public void Flash() => _flash = 0.08f;

    /// <summary>Returns true when the view can be freed.</summary>
    public bool TickDeath(double delta)
    {
        if (!Dying)
            return false;
        _deathTime += (float)delta;
        if (_deathTime > 1.9f)
        {
            var alpha = Mathf.Clamp(1f - (_deathTime - 1.9f) / 0.6f, 0f, 1f);
            Modulate = new Color(1f, 1f, 1f, alpha);
        }
        Finished = _deathTime > 2.6f;
        return Finished;
    }

    public void TickFlash(double delta)
    {
        if (_flash <= 0f)
            return;
        _flash -= (float)delta;
        Modulate = _flash > 0f ? new Color(1.6f, 1.6f, 1.6f) : Colors.White;
    }

    public override void _Draw()
    {
        if (Actor != null || BundleActor != null)
            return;
        DrawRect(new Rect2(24, 10, 34, 90), new Color(0.55f, 0.65f, 0.5f));
        DrawCircle(new Vector2(40, 20), 16, new Color(0.75f, 0.82f, 0.62f));
    }
}

/// <summary>Pea projectile: a simple textured node positioned at the simulation value.</summary>
public sealed partial class ProjectileView : BattleEntityView
{
    private readonly Texture2D? _texture;
    private readonly int _projectileType;
    private readonly ReanimPlayer? _puffPlayer;
    private bool _muzzleActive;
    private Vector2 _muzzleOrigin;
    private int _muzzleStartTick;

    public ProjectileView(EntityId id, Texture2D? texture, int projectileType, int row,
        ReanimDefinition? puffDefinition = null)
    {
        Id = id;
        _texture = texture;
        _projectileType = projectileType;
        ZIndex = 18 + row * 10;
        if (puffDefinition != null)
        {
            try
            {
                var player = new ReanimPlayer
                {
                    Name = "PuffReanim",
                    AutoAdvance = true,
                    Scale = new Vector2(0.8f, 0.8f),
                };
                AddChild(player);
                player.Configure(puffDefinition, "anim_puff");
                _puffPlayer = player;
            }
            catch (Exception ex)
            {
                GD.PrintErr($"BATTLE puff projectile reanim failed: {ex.Message}");
            }
        }
    }

    public void SetMuzzleOrigin(Vector2 origin, int tick)
    {
        _muzzleOrigin = origin;
        _muzzleStartTick = tick;
        _muzzleActive = true;
        Previous = Current = origin;
        LastTick = tick;
        Position = origin;
    }

    public void UpdateFrom(ProjectileEntity projectile, int tick)
    {
        var target = new Vector2(projectile.X, projectile.Y + 34);
        if (_muzzleActive)
        {
            if (LastTick != tick)
            {
                Previous = Current;
                Current = target;
                LastTick = tick;
            }
            if (tick - _muzzleStartTick >= 2)
                _muzzleActive = false;
            return;
        }
        Track(projectile.X, projectile.Y + 34, tick);
    }

    public override void _Draw()
    {
        if (_puffPlayer != null)
            return;
        if (_texture != null)
        {
            DrawTextureRect(_texture, new Rect2(-14, -14, 28, 28), false);
        }
        else
        {
            if (_projectileType == SimCombat.ProjectilePuff)
            {
                DrawCircle(Vector2.Zero, 10, new Color(0.55f, 0.42f, 0.65f));
                DrawCircle(new Vector2(-4, -3), 5, new Color(0.72f, 0.62f, 0.8f, 0.8f));
            }
            else
            {
                DrawCircle(Vector2.Zero, 8, new Color(0.55f, 0.9f, 0.2f));
            }
        }
    }
}

/// <summary>Falling/planted sun, rendered with the original Sun.reanim.</summary>
public sealed partial class SunView : BattleEntityView
{
    public ReanimPlayer? Player { get; }

    public SunView(EntityId id, ReanimAssetLibrary library, int phaseSeed)
    {
        Id = id;
        ZIndex = 900;
        try
        {
            var definition = library.LoadDefinition("Sun");
            var player = new ReanimPlayer
            {
                Name = "SunReanim",
                AutoAdvance = true,
                Scale = new Vector2(0.9f, 0.9f),
            };
            AddChild(player);
            player.Configure(definition, "anim_all");
            player.SeekNormalized((phaseSeed * 0.173f) % 1f);
            Player = player;
        }
        catch (Exception ex)
        {
            GD.PrintErr($"BATTLE sun reanim failed: {ex.Message}");
        }
    }

    public void UpdateFrom(CoinEntity coin, int tick) => Track(coin.X, coin.Y, tick);

    public override void _Draw()
    {
        // No placeholder: a missing Sun.reanim must fail the self-test instead of
        // drawing an empty/fake sun.
    }
}

/// <summary>Lawn mower, rendered with the original LawnMower.reanim.</summary>
public sealed partial class MowerView : BattleEntityView
{
    public static readonly Vector2 DrawOffset = new(4f, 19f);
    public ReanimPlayer? Player { get; }
    private bool _triggered;

    public MowerView(EntityId id, ReanimAssetLibrary library, int row)
    {
        Id = id;
        ZIndex = 5 + row * 10;
        try
        {
            var definition = library.LoadDefinition("LawnMower");
            var player = new ReanimPlayer
            {
                Name = "MowerReanim",
                AutoAdvance = false,
                Scale = new Vector2(0.85f, 0.85f),
            };
            AddChild(player);
            player.Configure(definition, "anim_normal");
            player.SeekNormalized(0f);
            Player = player;
        }
        catch (Exception ex)
        {
            GD.PrintErr($"BATTLE mower reanim failed: {ex.Message}");
        }
    }

    public void UpdateFrom(MowerEntity mower, int tick)
    {
        if (mower.Triggered && !_triggered)
        {
            _triggered = true;
            if (Player != null)
            {
                Player.Play("anim_normal", true);
                Player.AutoAdvance = true;
            }
        }
        Track(mower.X, mower.Y, tick, DrawOffset);
    }

    public override void _Draw()
    {
        // No placeholder: a missing LawnMower.reanim must fail the self-test.
    }
}

/// <summary>Small procedural particle field for shoot/hit/death/collect feedback.</summary>
public sealed partial class ParticleField : Node2D
{
    private struct Particle
    {
        public Vector2 Position;
        public Vector2 Velocity;
        public float Life;
        public float MaxLife;
        public float Radius;
        public Color Color;
    }

    private readonly List<Particle> _particles = new();
    private readonly RandomNumberGenerator _rng = new();

    public ParticleField()
    {
        ZIndex = 500;
        _rng.Seed = 0xC0FFEE;
    }

    public void SpawnBurst(Vector2 position, Color color, int count, float speed = 45f, float life = 0.5f, float radius = 3f)
    {
        for (var i = 0; i < count; i++)
        {
            var angle = _rng.RandfRange(0f, Mathf.Tau);
            var velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * _rng.RandfRange(speed * 0.4f, speed);
            _particles.Add(new Particle
            {
                Position = position,
                Velocity = velocity,
                Life = life * _rng.RandfRange(0.7f, 1.2f),
                MaxLife = life,
                Radius = radius * _rng.RandfRange(0.7f, 1.3f),
                Color = color,
            });
        }
    }

    public void Clear() => _particles.Clear();

    public void Update(double delta)
    {
        var step = (float)delta;
        for (var i = _particles.Count - 1; i >= 0; i--)
        {
            var particle = _particles[i];
            particle.Life -= step;
            if (particle.Life <= 0f)
            {
                _particles.RemoveAt(i);
                continue;
            }
            particle.Position += particle.Velocity * step;
            particle.Velocity += new Vector2(0f, 180f) * step;
            _particles[i] = particle;
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        foreach (var particle in _particles)
        {
            var alpha = Mathf.Clamp(particle.Life / Mathf.Max(0.01f, particle.MaxLife), 0f, 1f);
            DrawCircle(particle.Position, particle.Radius * (0.4f + alpha * 0.6f),
                new Color(particle.Color.R, particle.Color.G, particle.Color.B, particle.Color.A * alpha));
        }
    }
}
