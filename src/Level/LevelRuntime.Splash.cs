using System;
using System.Collections.Generic;

namespace PVZGodotZP.Level;

/// <summary>
/// r118 residual-b B-01: one original AddReanimation(..., REANIM_SPLASH) instance.
/// PvZ-Portable PvzpLib/Reanimator.cpp: Reanimation() starts mLoopType=REANIM_PLAY_ONCE,
/// mAnimTime=0; ReanimationInitialize sets mAnimRate = definition fps (splash.json
/// format.fps=18, format.timelineFrames=14). Update() adds SECONDS_PER_UPDATE * rate /
/// mFrameCount per 100 Hz update and dies when mAnimTime >= 1.0. The same tick's
/// EffectSystem::Update runs after UpdateGameObjects, so a freshly added splash already
/// receives one update on its spawn tick.
/// </summary>
public sealed class SplashEffect
{
    public int Serial;
    public float X;
    public float Y;
    public int ZIndex;
    public float ScaleX = 1f;
    public float ScaleY = 1f;
    /// <summary>Source Reanimation::mAnimTime after this tick's EffectSystem update.</summary>
    public float AnimTime;
    public int AgeTicks;
}

public sealed partial class LevelRuntime
{
    /// <summary>splash.json format.fps (mirrors the installed overlay; probe-verified).</summary>
    public const float SplashAnimFps = 18f;
    /// <summary>splash.json format.timelineFrames == Reanimation::mFrameCount.</summary>
    public const int SplashTimelineFrames = 14;
    private readonly List<SplashEffect> _splashEffects = new();
    private int _nextSplashSerial;
    public IReadOnlyList<SplashEffect> SplashEffects => _splashEffects;
    public int SplashSpawned { get; private set; }
    public float SplashLastX { get; private set; }
    public float SplashLastY { get; private set; }
    public int SplashLastZIndex { get; private set; }

    /// <summary>Original mApp-&gt;AddReanimation(x, y, renderOrder, REANIM_SPLASH) with optional
    /// OverrideScale. Pure presentation: no board RNG draw, no logical coordinate change.</summary>
    public void RequestSplash(float x, float y, int zIndex, float scaleX = 1f, float scaleY = 1f)
    {
        _splashEffects.Add(new SplashEffect
        {
            Serial = ++_nextSplashSerial,
            X = x,
            Y = y,
            ZIndex = zIndex,
            ScaleX = scaleX,
            ScaleY = scaleY,
            AnimTime = 0f,
            AgeTicks = 0,
        });
        SplashSpawned++;
        SplashLastX = x;
        SplashLastY = y;
        SplashLastZIndex = zIndex;
    }

    /// <summary>One 100 Hz Reanimation::Update for every live splash (NO shared-board RNG).</summary>
    private void AdvanceSplashEffects()
    {
        for (var i = _splashEffects.Count - 1; i >= 0; i--)
        {
            var effect = _splashEffects[i];
            effect.AgeTicks++;
            effect.AnimTime += 0.01f * SplashAnimFps / SplashTimelineFrames;
            if (effect.AnimTime >= 1f)
                _splashEffects.RemoveAt(i);
        }
    }

    private void ClearSplashEffects()
    {
        _splashEffects.Clear();
        SplashSpawned = 0;
    }
}
