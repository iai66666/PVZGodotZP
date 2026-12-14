using System;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;

namespace PVZGodotZP.Dev;

/// <summary>Headless actor smoke test: same Actor.Spawn path as battle/preview.</summary>
public partial class ActorSmoke : Node2D
{
    private Actor? _pea;
    private Actor? _zombie;
    private int _frames;
    private bool _failed;
    private Vector2 _firstMuzzle;
    private bool _hasFirst;
    private bool _shotChecked;

    public override void _Ready()
    {
        var assets = new LevelAssets();
        var catalog = ActorCatalog.LoadEmbedded();
        var library = assets.ReanimLibrary;
        if (library is null)
        {
            GD.PrintErr("ACTOR SMOKE FAIL: no reanim library");
            GetTree().Quit(1);
            return;
        }

        var host = new NullActorHost(7);
        _pea = Actor.Spawn(ActorId.Parse("P_01"), catalog, library, 200f, 300f, 2,
            aiEnabled: false, isPreview: true, host: host, idleAnimation: "anim_idle", parent: this);
        _zombie = Actor.Spawn(ActorId.Parse("Z_01"), catalog, library, 400f, 300f, 2,
            aiEnabled: false, isPreview: true, host: host, idleAnimation: "anim_idle",
            hideTracks: new[] { "Zombie_mustache", "anim_tongue" }, parent: this);

        GD.Print($"ACTOR SMOKE spawned pea={_pea.ActorId} zombie={_zombie.ActorId} " +
                 $"peaSprite={_pea.Sprite?.Visual?.Body} zombieSprite={_zombie.Sprite?.Visual?.Body}");
    }

    public override void _Process(double delta)
    {
        _ = delta;
        _frames++;
        if (_frames == 5)
        {
            _pea?.OnShot();
            GD.Print($"ACTOR SMOKE shot head={_pea?.Sprite?.Head?.CurrentAnimation?.Name}");
        }
        if (_frames == 12)
        {
            var animation = _pea?.Sprite?.Head?.CurrentAnimation?.Name;
            _shotChecked = string.Equals(animation, "anim_shooting", StringComparison.Ordinal);
            GD.Print($"ACTOR SMOKE shot hold frame={_frames} head={animation} ok={_shotChecked}");
        }
        if (_pea is { State.HasVisualMuzzle: true })
        {
            var muzzle = new Vector2(_pea.State.MuzzleLocalX, _pea.State.MuzzleLocalY);
            if (!_hasFirst)
            {
                _firstMuzzle = muzzle;
                _hasFirst = true;
            }
            else if (_frames % 10 == 0)
            {
                GD.Print($"ACTOR SMOKE muzzle frame={_frames} local={muzzle} delta={(muzzle - _firstMuzzle).Length():F3}");
                if ((muzzle - _firstMuzzle).Length() < 0.01f)
                    _failed = true;
            }
        }

        if (_frames < 60)
            return;

        var headOk = _pea?.Sprite?.Head is not null;
        var muzzleOk = _pea is { State.HasVisualMuzzle: true };
        var moved = _hasFirst && (_pea!.State.MuzzleLocalX - _firstMuzzle.X) is not 0f;
        GD.Print($"ACTOR SMOKE done frames={_frames} head={headOk} muzzle={muzzleOk} moved={moved} shotHold={_shotChecked} failed={_failed}");
        GetTree().Quit(_failed || !headOk || !muzzleOk || !_shotChecked ? 1 : 0);
    }
}
