using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Presentation.Actors;

namespace PVZGodotZP.Presentation.Reanim;

/// <summary>
/// Draws one reanim instance (body or head) as a custom CanvasItem.
///
/// Each track is a textured quad transformed by the PvZ matrix
///   m00 = cos(-kx)*sx, m10 = -sin(-kx)*sx
///   m01 = sin(-ky)*sy, m11 = cos(-ky)*sy
/// with the image top-left at (x, y).  Because Node2D cannot represent kx != ky
/// shear, the quads are submitted through DrawSetTransformMatrix (UV-correct
/// parallelogram) and the image origin is the matrix translation.
/// Draw order is track index ascending.
/// </summary>
public partial class ReanimPlayer : Node2D
{
    private ReanimDefinition? _definition;
    private ReanimAnimation? _animation;
    private float _cursor;
    private float _speed = 1f;
    private bool _loop = true;
    private bool _paused;
    private Transform2D _overlayTransform = Transform2D.Identity;
    // Original Reanimation::DrawTrack draws the normal quad and then, immediately after
    // it, the extra-additive quad for that same track. A single child pass drawn after
    // the whole parent put every additive copy on top of later opaque tracks (flower
    // face/stem junction glow). While flash is active each renderable track is instead
    // drawn by an ordered pair of leaf CanvasItems: normal, additive, normal, additive...
    private readonly List<ReanimTrackLayer> _trackLayers = new();
    private bool _layersActive;
    // Combined one-layer additive fast path: one CanvasItem per drawable track draws its
    // normal + extra-additive contributions in a single premultiplied canvas pass.
    private bool _combinedLayersMode;
    private ShaderMaterial? _combinedBaseMaterial;
    private ShaderMaterial? _combinedShieldMaterial;
    private bool _combinedColorsValid;
    private Vector3 _combinedBaseMix;
    private Vector3 _combinedShieldMix;
    private float _combinedBaseTintAlpha = 1f;
    private float _combinedShieldTintAlpha = 1f;
    private static Shader? s_combinedLayerShader;
    private const string CombinedLayerShaderCode = @"shader_type canvas_item;
render_mode blend_premul_alpha;
uniform vec3 mix_rgb = vec3(1.0);
uniform float tint_alpha = 1.0;
varying vec4 vertex_color;
void vertex() { vertex_color = COLOR; }
void fragment() {
    vec4 tex = texture(TEXTURE, UV);
    float a = tex.a * vertex_color.a * tint_alpha;
    COLOR = vec4(tex.rgb * a * mix_rgb.rgb * vertex_color.rgb, a);
}
";
    // r60-layers: Reanimation::AttachToAnotherReanimation draws the attached reanim inline
    // at its host attachment track (Reanimation::DrawRenderGroup flushes the pending quads,
    // then draws the attachment before continuing with later tracks). Plant::UpdatePotato
    // attaches the armed red light to the potato-mine body's anim_light track (index 16), so
    // the light must paint after anim_light and before the front rock tracks 18..21.
    private readonly List<InlineReanimAttachment> _inlineAttachments = new();
    private sealed class InlineReanimAttachment
    {
        public int HostTrackIndex;
        public ReanimPlayer Player = null!;
    }
    // RGB of the extra additive copy (black = disabled). Plant eaten flash uses grey;
    // Zombie::DrawReanim 0x52c23b uses blue Color(75,75,255) for normal + additive.
    private Color _extraAdditiveColor = Colors.Black;
    // Zombie::DrawReanim (GOTY 5755-5794) paints the ordinary body in its base render group,
    // then RENDER_GROUP_SHIELD under its own tint/additive and recoil offset, then
    // RENDER_GROUP_OVER_SHIELD restored to the body colours. Track names come from the
    // zombie armorAppearance data (shieldGroupTracks / overShieldGroupTracks); plants and
    // unarmored actors keep every track in the base group and draw exactly as before.
    public const int RenderGroupBase = 0;
    public const int RenderGroupShield = 1;
    public const int RenderGroupOverShield = 2;
    private readonly HashSet<string> _shieldTracks = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _overShieldTracks = new(StringComparer.OrdinalIgnoreCase);
    // R151 V4/F-06: per-track mTrackColor override (CobCannon_cob READY flashing); unlike
    // SetColorOverride/Tint this affects only the named track and leaves all other tracks white.
    private readonly Dictionary<string, Color> _trackColorOverrides = new(StringComparer.OrdinalIgnoreCase);
    // v1.0.10: original ReanimatorTrackInstance::mShakeX/mShakeY (Reanimation::SetShakeOverride +
    // Reanimation::Update). DrawTrack translates the finished track matrix by this screen-space
    // delta. Rolled by the simulation (ReanimShakeRules) on the shared board RNG; empty for
    // every reanim except the DoomShroom explosion state that declares shakeOverrides.
    private readonly Dictionary<string, Vector2> _trackShakeOffsets = new(StringComparer.OrdinalIgnoreCase);
    private Color _shieldTint = Colors.White;
    private Color _shieldAdditiveColor = Colors.Black;
    private float _shieldOffsetX;
    private TrackBlendState[]? _trackBlends;
    // r128: cached "any blend counter > 0". HasActiveBlend used to scan the whole
    // per-track array from DrawTrackOn for EVERY track: O(tracks^2) per _Draw once any
    // StartBlend had allocated the array (e.g. 42 tracks of Zombie = 1764 checks/body/frame).
    private bool _hasActiveBlend;
    private float _blendTickAccumulator;
    private bool _frozen;
    // r65/r87 grave-rise clipping: Zombie::DrawReanim sets a screen-space clip rect at the grave
    // line, i.e. one horizontal line in canvas/world Y shared by every body track. The public
    // ClipBottomLocal value stays the original Body-local bottom (121 - clipHeight); the shader
    // receives that line converted to world Y. r87 fix: VERTEX is only the raw cel quad
    // (0..celW/celH) because each track is drawn with draw_set_transform_matrix; the overlay
    // (translation/rotation/scale) lives in MODEL_MATRIX, so the old local_y=VERTEX.y clipped
    // every cel from its own top edge and never cut at world Y.
    private float? _clipBottomLocal;
    private ShaderMaterial? _clipMixMaterial;
    private ShaderMaterial? _clipAddMaterial;
    private static Shader? _clipMixShader;
    private static Shader? _clipAddShader;
    private static readonly string ClipMixShaderCode = string.Join("\n",
        "shader_type canvas_item;",
        "varying float world_y;",
        "uniform float clip_bottom = 100000.0;",
        "void vertex() { world_y = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).y; }",
        // Godot 4 fragment COLOR already contains texture(TEXTURE, UV) * vertex color; assigning
        // texture * COLOR again would square the texture (r79-colour regression). Keep the default.
        "void fragment() { if (world_y > clip_bottom) { discard; } }");
    // R149 P49 ImitaterMorph FilterEffect washed-out HSL approximation on the final canvas
    // colour: lum'=clamp(lum*lum_mul); saturation blended by sat_mul (.2 normal/.3 less).
    private static Shader? _imitaterFilterShader;
    private ShaderMaterial? _imitaterFilterMaterial;
    private string _imitaterFilterKey = string.Empty;
    // R151 V3: exact RGB->HSL, s*=sat, l*=lum, HSL->RGB from PvZ-Portable FilterEffect.cpp
    // (not a luminance greying approximation). Same formula baked into target card textures.
    private const string ImitaterFilterShaderCode =
        "shader_type canvas_item;\n" +
        "uniform float lum_mul = 1.8; uniform float sat_mul = 0.2;\n" +
        "vec3 rgb2hsl(vec3 c){ float mx=max(max(c.r,c.g),c.b); float mn=min(min(c.r,c.g),c.b); float l=(mn+mx)/2.0; float h=0.0; float s=mx-mn; if(l<=0.0||s<=0.0){return vec3(h,s,l);} s/=(l<=0.5)?(mn+mx):(2.0-mn-mx); float gap=mx-mn; float r2=(mx-c.r)/gap; float g2=(mx-c.g)/gap; float b2=(mx-c.b)/gap; if(mx==c.r){h=(c.g==mn)?(5.0+b2):(1.0-g2);}else if(mx==c.g){h=(c.b==mn)?(1.0+r2):(3.0-b2);}else{h=(c.r==mn)?(3.0+g2):(5.0-r2);} return vec3(h/6.0,s,l);}\n" +
        "vec3 hsl2rgb(float h,float sl,float l){ float v=(l<=0.5)?(l*(1.0+sl)):(l+sl-l*sl); if(v<=0.0){return vec3(0.0);} float y=2.0*l-v; float sv=(v-y)/v; h*=6.0; int sext=int(clamp(h,0.0,5.0)); float vsf=v*sv*(h-float(sext)); float x=y+vsf; float z=v-vsf; if(sext==0){return vec3(v,x,y);} if(sext==1){return vec3(z,v,y);} if(sext==2){return vec3(y,v,x);} if(sext==3){return vec3(y,z,v);} if(sext==4){return vec3(x,y,v);} return vec3(v,y,z);}\n" +
        "void fragment(){ vec3 hsl=rgb2hsl(COLOR.rgb); COLOR.rgb=clamp(hsl2rgb(hsl.x,hsl.y*sat_mul,hsl.z*lum_mul),0.0,1.0); }";
    private static readonly string ClipAddShaderCode = string.Join("\n",
        "shader_type canvas_item;",
        "render_mode blend_add;",
        "varying float world_y;",
        "uniform float clip_bottom = 100000.0;",
        "void vertex() { world_y = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).y; }",
        "void fragment() { if (world_y > clip_bottom) { discard; } }");

    /// <summary>Per-track StartBlend snapshot: ReanimatorTrackInstance::mBlendTransform/Counter/Time.</summary>
    private sealed class TrackBlendState
    {
        public float X, Y, Kx, Ky, Sx, Sy, Alpha = 1f;
        public int Counter;
        public int Time;
    }

    public ReanimDefinition? Definition => _definition;
    public ReanimAnimation? CurrentAnimation => _animation;
    public bool IsPlaying { get; private set; }
    public bool IsFinished { get; private set; }
    public bool AutoAdvance { get; set; } = true;
    /// <summary>Source scene gate helper (house-entry ZombiesWon freezes non-winners):
    /// while frozen neither Advance() nor _Process changes the cursor, blend counters or
    /// shoot pose. Explicit Seek calls remain available to cutscene-owned players.</summary>
    public bool IsFrozen => _frozen;

    /// <summary>
    /// Original Reanimation::mFrameCount override. 0 keeps the animation's authored frame
    /// count. Plant::UpdatePotato forces the armed light's anim_glow (authored as the single
    /// visible frame 20) to mFrameCount=10..3, so GetFrameTime walks frames Start..Start+count-1
    /// while only frame 20 has a cel: a short flash whose duty shrinks as the window grows.
    /// mAnimTime is normalised (GetFrameTime uses mFrameCount-1 intervals), so changing the
    /// override rescales the frame cursor exactly like the source keeps mAnimTime fixed.
    /// </summary>
    public int FrameCountOverride
    {
        get => _frameCountOverride;
        set
        {
            var count = Math.Max(0, value);
            if (_frameCountOverride == count)
                return;
            var oldCount = EffectiveFrameCount;
            _frameCountOverride = count;
            var newCount = EffectiveFrameCount;
            if (oldCount > 1 && newCount > 0 && _animation != null)
                _cursor = _cursor / (oldCount - 1f) * (newCount - 1f);
            QueueRedraw();
            _inlineHost?.QueueRedraw();
        }
    }
    private int _frameCountOverride;
    private int EffectiveFrameCount => _frameCountOverride > 0 ? _frameCountOverride : _animation?.FrameCount ?? 0;
    /// <summary>True while this player is drawn inline inside its host's ordered tracks; its own _Draw is suppressed.</summary>
    public bool InlineAttached { get; private set; }
    private ReanimPlayer? _inlineHost;

    public void SetFrozen(bool frozen)
    {
        if (_frozen == frozen)
            return;
        _frozen = frozen;
        SetProcess(!frozen);
        QueueRedraw();
        SyncAdditivePass();
    }

    /// <summary>Applied in this player's local space before every track matrix (used by the head layer).</summary>
    public Transform2D OverlayTransform
    {
        get => _overlayTransform;
        set
        {
            if (_overlayTransform == value)
                return;
            _overlayTransform = value;
            // r128: an attach-track overlay can move a head/companion without changing the
            // child's own cursor; QueueRedraw here so the player no longer depends on the
            // unconditional every-render-frame redraw that _Process used to issue.
            QueueRedraw();
            SyncAdditivePass();
        }
    }

    /// <summary>Multiplied into every track's alpha/RGB.</summary>
    private Color _tint = Colors.White;
    public Color Tint
    {
        get => _tint;
        set
        {
            if (_tint == value)
                return;
            _tint = value;
            RefreshCombinedMaterialColors();
        }
    }

    /// <summary>Extra global opacity in [0,1].</summary>
    public float Opacity { get; set; } = 1f;

    /// <summary>
    /// r65/r87 Zombie::DrawReanim rising clip: Body-local (reanim overlay) bottom of the visible
    /// region; the shader receives GlobalPosition.Y + this value as the world line, and every
    /// track/cel is discarded below that one line. Null = no clip. Only grave-rising zombies set this.
    /// </summary>
    public float? ClipBottomLocal
    {
        get => _clipBottomLocal;
        set
        {
            if (_clipBottomLocal == value)
                return;
            _clipBottomLocal = value;
            RefreshClipMaterials();
            SyncAdditivePass();
        }
    }

    public bool ClipMaterialActive => _clipBottomLocal.HasValue;

    /// <summary>r120 ReanimIgnoreClipRect(name, bool): flip one track's waterline clip exemption.</summary>
    public void SetIgnoreClipRectTrack(string trackName, bool ignore)
    {
        if (string.IsNullOrWhiteSpace(trackName))
            return;
        var changed = ignore ? IgnoreClipRectTracks.Add(trackName) : IgnoreClipRectTracks.Remove(trackName);
        if (!changed)
            return;
        RefreshClipMaterials();
        SyncAdditivePass();
    }

    private void EnsureClipMaterials()
    {
        _clipMixShader ??= new Shader { Code = ClipMixShaderCode };
        _clipAddShader ??= new Shader { Code = ClipAddShaderCode };
        _clipMixMaterial ??= new ShaderMaterial { Shader = _clipMixShader };
        _clipAddMaterial ??= new ShaderMaterial { Shader = _clipAddShader };
    }

    /// <summary>
    /// r87/r90: the shader works in canvas/world Y, so the uniform is the world line of the clip.
    /// The line is the player-local point (0, ClipBottomLocal) mapped through this item's full
    /// GlobalTransform: parent/ancestor Scale.Y (e.g. Z_10 ActorSprite Scale=.8), translation and
    /// any rotation/skew are all included, so it matches the same MODEL_MATRIX used by the shader.
    /// Only the two shared clip materials hold it; the single-pass draw and every ordered track
    /// layer (normal + additive) reference one of them.
    /// </summary>
    private void SetClipWorldUniform()
    {
        if (!_clipBottomLocal.HasValue || _clipMixMaterial is null || _clipAddMaterial is null)
            return;
        // r90: GlobalPosition.Y alone ignored the parent scale: the rendered vertex Y is
        // (MODEL_MATRIX * VERTEX).y, which is the local point transformed by GlobalTransform.
        var worldClipY = (GlobalTransform * new Vector2(0f, _clipBottomLocal.Value)).Y;
        _clipMixMaterial.SetShaderParameter("clip_bottom", worldClipY);
        _clipAddMaterial.SetShaderParameter("clip_bottom", worldClipY);
    }

    /// <summary>Re-upload the world-space clip line after this player's canvas/ancestor transform moved.</summary>
    public void RefreshClipWorldAnchor() => SetClipWorldUniform();

    /// <summary>Apply/remove the rising clip shader on the single-pass draw and every ordered track layer.</summary>
    private void RefreshClipMaterials()
    {
        if (_clipBottomLocal.HasValue)
        {
            EnsureClipMaterials();
            SetClipWorldUniform();
            Material = _clipMixMaterial;
        }
        else if (ReferenceEquals(Material, _clipMixMaterial))
        {
            Material = null;
        }
        foreach (var layer in _trackLayers)
        {
            if (!GodotObject.IsInstanceValid(layer))
                continue;
            // r123: source RenderParticle always uses g->mClipRect; only a reanim track quad
            // consults mIgnoreClipRect. A particle layer is therefore clipped even when its
            // host track is clip-exempt (ducky tube during a normal in-pool walk).
            var clipped = _clipBottomLocal.HasValue && (layer.ParticleAttachmentIndex >= 0 || !LayerIgnoresClip(layer));
            if (clipped)
                layer.Material = layer.AdditivePass ? _clipAddMaterial : _clipMixMaterial;
            else if (layer.AdditivePass)
                layer.Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
            else if (ReferenceEquals(layer.Material, _clipMixMaterial) || ReferenceEquals(layer.Material, _clipAddMaterial))
                layer.Material = null;
        }
        QueueRedraw();
    }

    /// <summary>True when this ordered layer's track is exempt from the waterline clip.</summary>
    private static bool LayerIgnoresClip(ReanimTrackLayer layer)
    {
        var player = layer.AttachmentPlayer ?? layer.OwnerPlayer;
        var definition = player?.Definition;
        if (player is null || definition is null || layer.TrackIndex < 0 || layer.TrackIndex >= definition.Tracks.Count)
            return false;
        return player.IgnoreClipRectTracks.Contains(definition.Tracks[layer.TrackIndex].Name);
    }

    /// <summary>Track names that are never drawn (e.g. zombie cone/bucket/screendoor parts).</summary>
    public HashSet<string> HiddenTracks { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// v1.0.8 TOW hover: original Reanimation::mEnableExtraOverlayDraw / mExtraOverlayColor.
    /// For every visible image track, immediately after its normal quad, the white-filtered image
    /// (same alpha, RGB=255) is drawn with ExtraOverlayColor (RGB must be white; alpha is the
    /// source hover alpha, e.g. 48/255 or 32/255). Opt-in (default off): nothing else changes.
    /// </summary>
    public bool ExtraOverlayEnabled { get; set; }
    public Color ExtraOverlayColor { get; set; } = Colors.White;
    /// <summary>v1.1.0 I,Zombie Challenge::IZombieDrawPlant 4850-4884: before the normal pass,
    /// three white-filtered silhouette passes are drawn at screen-space offsets (+4,+4) RGB
    /// (122,86,58), (+2,+2) RGB (171,135,107) and (-2,-2) RGB (171,135,107). The normal pass
    /// then uses the body tint (255,201,160). Opt-in; all other modes unchanged.</summary>
    public bool IZombieGhostPassesEnabled { get; set; }
    private static readonly (Vector2 Offset, Color Color)[] IZombieGhostPasses =
    {
        (new Vector2(4f, 4f), new Color(122f / 255f, 86f / 255f, 58f / 255f, 1f)),
        (new Vector2(2f, 2f), new Color(171f / 255f, 135f / 255f, 107f / 255f, 1f)),
        (new Vector2(-2f, -2f), new Color(171f / 255f, 135f / 255f, 107f / 255f, 1f)),
    };
    private readonly Dictionary<Texture2D, Texture2D?> _whiteOverlayTextures = new();

    private Texture2D? GetWhiteOverlayTexture(Texture2D source)
    {
        if (_whiteOverlayTextures.TryGetValue(source, out var cached)) return cached;
        Texture2D? result = null;
        try
        {
            var image = source.GetImage();
            if (image != null && !image.IsEmpty())
            {
                if (image.IsCompressed() && image.Decompress() != Error.Ok) image = null;
                if (image != null)
                {
                    if (image.GetFormat() != Image.Format.Rgba8) image.Convert(Image.Format.Rgba8);
                    var w = image.GetWidth(); var h = image.GetHeight();
                    var data = image.GetData();
                    for (var i = 0; i + 3 < data.Length; i += 4) { data[i] = 255; data[i + 1] = 255; data[i + 2] = 255; }
                    image.SetData(w, h, false, Image.Format.Rgba8, data);
                    result = ImageTexture.CreateFromImage(image);
                }
            }
        }
        catch (Exception exception)
        {
            GD.PushWarning("ReanimPlayer white overlay texture failed: " + exception.Message);
        }
        _whiteOverlayTextures[source] = result;
        return result;
    }

    /// <summary>
    /// r120 Reanimation track-instance flags used by Zombie::SetupWaterTrack (10690-10697):
    /// the two pool whitewater tracks keep their authored colours even when the zombie is
    /// chilled / mind-controlled / shot-flashing, and never receive the extra additive pass.
    /// These are the source mIgnoreColorOverride / mIgnoreExtraAdditiveColor bits. They are
    /// set only on a plain zombie's body player whose pool appearance is active; ordinary
    /// tracks keep the existing EffectiveTintForTrack / EffectiveAdditiveForTrack results.
    /// </summary>
    public HashSet<string> IgnoreColorOverrideTracks { get; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> IgnoreExtraAdditiveTracks { get; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>
    /// r120 Zombie::ReanimIgnoreClipRect / SetupWaterTrack mIgnoreClipRect=true: while a
    /// waterline clip shader is active these tracks keep their authored pixels below the line.
    /// The source sets it for Zombie_duckytube, Zombie_outerarm_hand, (Zombie_innerarm3: no
    /// such image track in the shipped Zombie.json) and both whitewater tracks on a pool-row
    /// plain zombie. A clip-ignored track cannot share the single body-wide CanvasItem
    /// material, so while such a track exists the player switches to its ordered per-track
    /// layers (same render order) and gives the clip material only to the other tracks.
    /// </summary>
    public HashSet<string> IgnoreClipRectTracks { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// r128 USER-REQUESTED DEVIATION (see LandDeathKeepDefinition): when set, the named
    /// accessory track (Zombie_duckytube) is kept visible on the listed land death clips
    /// even though the original reanim has f=-1/no cel on those frames. Its pose is the last
    /// visible rest frame carried rigidly by the live anchor body track. Only pool-activated
    /// zombies configure this; it never applies to anim_waterdeath, land spawns or previews.
    /// </summary>
    public LandDeathKeepDefinition? LandDeathKeep { get; set; }

    /// <summary>
    /// Optional original SetImageOverride: track name -&gt; reanim image symbol. Used by
    /// Zombie::SetupReanimForLostArm (Zombie_outerarm_upper -&gt; IMAGE_..._UPPER2).
    /// </summary>
    public Dictionary<string, string> TrackImageOverrides { get; } = new(StringComparer.OrdinalIgnoreCase);
    // r123 Reanimation::AttachParticleToTrack (PvZ-Portable Reanimator.cpp:1015-1023;
    // Attachment.cpp:709-725/403-422; DrawRenderGroup 931-955). Each attached 100 Hz particle
    // system is owned by the ReanimPlayer it was attached to, drawn inline right after its
    // host track normal+additive passes, and only while the host track render group is
    // drawn (i.e. not in HiddenTracks). A blank cel on the host track does NOT hide it:
    // AttachParticle effects have mDontDrawIfParentHidden=false. See ReanimTrackParticleAttachment.
    private readonly List<ReanimTrackParticleAttachment> _trackParticles = new();
    private readonly List<ParticleRenderItem> _trackParticleItems = new();
    private readonly Dictionary<string, Texture2D?> _trackParticleTextures = new(StringComparer.OrdinalIgnoreCase);
    private ReanimAssetLibrary? _trackParticleLibrary;
    /// <summary>Particle systems attached to this reanim (source AttachParticleToTrack).</summary>
    public IReadOnlyList<ReanimTrackParticleAttachment> TrackParticles => _trackParticles;
    public int TrackParticleCount => _trackParticles.Count;
    /// <summary>Normal passes are always drawn; the additive pass follows HasExtraAdditiveColor.</summary>
    public bool HasTrackParticleAdditivePass => HasExtraAdditiveColor && _trackParticles.Count > 0;
    /// <summary>Diagnostic / pixel-oracle switch: suppress only the inline track-particle quads.</summary>
    public bool ShowTrackParticles { get; set; } = true;
    /// <summary>Actor library used to resolve particles.json image files (HD mirror aware).</summary>
    public ReanimAssetLibrary? ParticleTextureLibrary { get => _trackParticleLibrary; set => _trackParticleLibrary = value; }

    /// <summary>Engine flag for skipping the blend into a disappearing cel.</summary>
    public bool TruncateDisappearingFrames { get; set; }

    /// <summary>Number of image quads submitted by the last _Draw (useful for validation).</summary>
    public int LastDrawnPartCount { get; private set; }

    public float Cursor => _cursor;

    /// <summary>
    /// Source Reanimation::mAnimTime for a PLAY_ONCE clip: cursor / frameCount, clamped to
    /// 0..1. Plant::DrawShadow's growing Sun-shroom shadow reads the body reanim's mAnimTime,
    /// so one 100 Hz Advance(0.01) at its configured 12 fps adds 12 * .01 / 12 = .01.
    /// </summary>
    public float SourceAnimTime => _animation is null || _animation.FrameCount <= 0
        ? 0f
        : Mathf.Clamp(_cursor / _animation.FrameCount, 0f, 1f);

    /// <summary>
    /// Bumped whenever <see cref="Play"/> (re)starts a clip. State-driven sprites use it
    /// to notice an external forced replay (the preview spawn path forces PlayBody once)
    /// and restore their chosen variant, rate and random start instead of losing them.
    /// </summary>
    public long PlaySerial { get; private set; }

    /// <summary>Playback rate multiplier (definition FPS * Speed). Used by actor idle/walk variants.</summary>
    public float Speed
    {
        get => _speed;
        set => _speed = value;
    }

    /// <summary>
    /// r122 ReanimLoopType::REANIM_LOOP_FULL_LAST_FRAME: GetFrameTime uses aFrameCount = mFrameCount
    /// (instead of mFrameCount-1), so the last authored cel is a real displayed frame for one
    /// full interval at the end of every loop. Without this flag SeekFramePosition clamps a
    /// loop cursor to count-1 and the last frame can never become the before-frame (its image is
    /// never drawn). Set only by the Snorkel anim_swim / Dolphin anim_ride seek path; Play()
    /// clears it so every other clip keeps the ordinary REANIM_LOOP behaviour.
    /// </summary>
    public bool FullLastFrameLoop { get; set; }

    public void Configure(ReanimDefinition definition, string initialAnimation, bool loop = true, float speed = 1f)
    {
        _definition = definition;
        TextureFilter = TextureFilterEnum.Linear;
        Play(initialAnimation, loop, speed);
    }

    /// <summary>
    /// r141 review F-01: configure a definition that has no named anim_* clips (original
    /// Rain_splash / Rain_circle reanims: animations map empty) and play its full global
    /// timeline as a frame range. Same assignment sequence as Configure(), without Play(name).
    /// </summary>
    public bool ConfigureFrameRange(ReanimDefinition definition, string name, int startFrame, int endFrame,
        bool loop = true, float speed = 1f)
    {
        _definition = definition;
        TextureFilter = TextureFilterEnum.Linear;
        return PlayFrameRange(name, startFrame, endFrame, loop, speed);
    }

    public bool TryPlay(string animationName, bool loop = true, float speed = 1f)
    {
        if (_definition?.FindAnimation(animationName) == null)
        {
            GD.PushWarning($"ReanimPlayer: animation '{animationName}' not found in '{_definition?.Name ?? "<none>"}'");
            return false;
        }
        Play(animationName, loop, speed);
        return true;
    }

    public void Play(string animationName, bool loop = true, float speed = 1f)
    {
        if (_definition == null)
            throw new InvalidOperationException("ReanimPlayer.Configure() must be called before Play()");
        var animation = _definition.FindAnimation(animationName)
                        ?? throw new ArgumentException(
                            $"animation '{animationName}' not found in '{_definition.Name}'", nameof(animationName));
        _animation = animation;
        _loop = loop;
        _speed = speed;
        _cursor = 0f;
        FullLastFrameLoop = false;
        PlaySerial++;
        _paused = false;
        IsFinished = false;
        IsPlaying = true;
        QueueRedraw();
        SyncAdditivePass();
    }

    public void Pause()
    {
        _paused = true;
        IsPlaying = false;
    }

    /// <summary>
    /// Original Reanimation::SetFramesForLayer(trackName): play the global timeline range in
    /// which the named track has visible frames (f &gt;= 0). Only the loop range comes from that
    /// layer; every other track is still sampled at the same global frame cursor (so Wallnut
    /// _ground 43..55 also poses anim_face 43..55 with its kx 0..360 spin).
    /// </summary>
    public bool PlayLayer(string trackName, bool loop = true, float speed = 1f)
    {
        if (_definition?.FindTrack(trackName) is not { } track)
            return false;
        var first = -1;
        var last = -1;
        var limit = Mathf.Min(track.Frames.Length, _definition.TimelineFrames);
        for (var i = 0; i < limit; i++)
        {
            if (track.Frames[i].F < 0f)
                continue;
            if (first < 0)
                first = i;
            last = i;
        }
        if (first < 0)
            return false;
        return PlayFrameRange(track.Name, first, last, loop, speed);
    }

    /// <summary>Play an explicit global timeline frame range with the same sampling as an authored animation.</summary>
    public bool PlayFrameRange(string name, int startFrame, int endFrame, bool loop = true, float speed = 1f)
    {
        if (_definition == null)
            return false;
        var maxFrame = Math.Max(0, _definition.TimelineFrames - 1);
        startFrame = Math.Clamp(startFrame, 0, maxFrame);
        endFrame = Math.Clamp(endFrame, startFrame, maxFrame);
        _animation = new ReanimAnimation(name, startFrame, endFrame);
        _loop = loop;
        _speed = speed;
        _cursor = 0f;
        FullLastFrameLoop = false;
        PlaySerial++;
        _paused = false;
        IsFinished = false;
        IsPlaying = true;
        QueueRedraw();
        SyncAdditivePass();
        return true;
    }

    /// <summary>v1.0.25 credits: original Reanimation::mIsLooping is assigned directly by
    /// CreditScreen's attacher tag changes without restarting the clip.</summary>
    public void SetLoop(bool loop) => _loop = loop;

    public void Resume()
    {
        if (_animation == null || IsFinished)
            return;
        _paused = false;
        IsPlaying = true;
    }

    /// <summary>Set normalized time in [0,1] of the current animation.</summary>
    public void SeekNormalized(float normalized)
    {
        if (_animation == null)
            return;
        _cursor = Mathf.Clamp(normalized, 0f, 0.999999f) * Mathf.Max(1f, EffectiveFrameCount - 0.0001f);
        QueueRedraw();
        SyncAdditivePass();
    }

    /// <summary>
    /// Seek to an animation-local frame position (0..FrameCount-1). For REANIM_LOOP the
    /// source frame position is mAnimTime * (FrameCount - 1) (Reanimation::GetFrameTime).
    /// This differs from <see cref="SeekNormalized"/>, whose cursor-over-FrameCount mapping is
    /// kept for existing level/UI callers.
    /// </summary>
    public void SeekFramePosition(float framePosition)
    {
        if (_animation == null)
            return;
        var limit = _loop
            ? (FullLastFrameLoop ? Mathf.Max(1f, EffectiveFrameCount) : Mathf.Max(0f, EffectiveFrameCount - 1f))
            : EffectiveFrameCount;
        _cursor = Mathf.Clamp(framePosition, 0f, Mathf.Max(0f, limit - 0.0001f));
        QueueRedraw();
        SyncAdditivePass();
    }

    /// <summary>Advance playback by delta seconds. Loops wrap; one-shots hold the last frame.</summary>
    public void Advance(float delta)
    {
        if (_animation == null)
            return;
        if (_frozen)
            return;
        // Reanimation::Update decrements every track's mBlendCounter once per 100 Hz
        // update. Auto-advanced players receive real time; convert it to source ticks.
        if (!_paused && delta > 0f && HasActiveBlend)
            ConsumeBlendTime(delta * 100f);
        if (!IsPlaying || _paused || IsFinished)
        {
            SyncAdditivePass();
            return;
        }
        var count = EffectiveFrameCount;
        if (count <= 0)
            return;
        var rate = delta * (_definition?.Fps ?? 12f) * _speed;
        if (_loop)
        {
            // Original Reanimation::Update adds rate / mFrameCount per second to the
            // normalized mAnimTime, and GetFrameTime maps mAnimTime over mFrameCount-1
            // intervals for REANIM_LOOP (only *_FULL_LAST_FRAME uses mFrameCount). The
            // last frame is therefore the interpolation target of the final interval and
            // playback wraps straight back to frame 0. Advancing a FrameCount-long cursor
            // and clamping the target to EndFrame instead held the last frame for one
            // extra interval and produced the visible loop-end hitch.
            if (count <= 1)
            {
                _cursor = 0f;
                SyncAdditivePass();
                return;
            }
            var span = FullLastFrameLoop ? (float)count : count - 1f;
            _cursor += rate * (span / count);
            _cursor %= span;
            if (_cursor < 0f)
                _cursor += span;
        }
        else
        {
            _cursor += rate;
            if (_cursor >= count)
            {
                _cursor = Mathf.Max(0f, count - 0.0001f);
                IsPlaying = false;
                IsFinished = true;
            }
            else if (_cursor < 0f)
            {
                _cursor = 0f;
                IsPlaying = false;
                IsFinished = true;
            }
        }
        SyncAdditivePass();
    }

    public override void _Process(double delta)
    {
        if (AutoAdvance)
            Advance((float)delta);
        else
            SyncAdditivePass();
        // r128: a hidden player cannot show _Draw output, and a paused/finished one keeps a
        // fixed cursor here. Keep Advance()/SyncAdditivePass() above (clocks and layer state
        // stay identical) but do not queue a full per-track redraw for an unchanged picture.
        // Explicit Play/Seek/color/visibility changes already queue their own redraws.
        if (!Visible || _paused || IsFinished)
            return;
        QueueRedraw();
    }

    public int CurrentGlobalFrame
    {
        get
        {
            if (_animation == null)
                return 0;
            return _animation.StartFrame +
                   Mathf.Min((int)Mathf.Floor(_cursor), Mathf.Max(0, EffectiveFrameCount - 1));
        }
    }

    public bool HasTrack(string trackName) => _definition?.FindTrack(trackName) != null;

    public bool SetTrackImageOverride(string trackName, string imageSymbol)
    {
        if (_definition?.FindTrack(trackName) is null || _definition.GetTexture(imageSymbol) is null)
            return false;
        TrackImageOverrides[trackName] = imageSymbol;
        QueueRedraw();
        SyncAdditivePass();
        return true;
    }

    /// <summary>
    /// Remove a SetImageOverride so the track draws its authored image again. Original
    /// Plant::AnimateNuts clears the anim_face override when health is back at/above 2/3 max.
    /// </summary>
    public bool ClearTrackImageOverride(string trackName)
    {
        if (string.IsNullOrWhiteSpace(trackName) || !TrackImageOverrides.Remove(trackName))
            return false;
        QueueRedraw();
        SyncAdditivePass();
        return true;
    }

    /// <summary>
    /// v1.0.10: original ReanimatorTrackInstance::mShakeX/mShakeY. DrawTrackOn adds this
    /// screen-space offset to the finished quad matrix (after the overlay matrix, exactly like
    /// Reanimator.cpp 715 SexyMatrix3Translation(aMatrix, mShakeX, mShakeY)). Values come from
    /// the simulation-rolled actor fields (ReanimShakeRules); presentation never draws RNG.
    /// </summary>
    public void SetTrackShakeOffset(string trackName, float x, float y)
    {
        if (_definition?.FindTrack(trackName) is not { } track)
            return;
        var value = new Vector2(x, y);
        if (x == 0f && y == 0f)
        {
            if (_trackShakeOffsets.Remove(track.Name))
            {
                QueueRedraw();
                SyncAdditivePass();
            }
            return;
        }
        if (_trackShakeOffsets.TryGetValue(track.Name, out var old) && old == value)
            return;
        _trackShakeOffsets[track.Name] = value;
        QueueRedraw();
        SyncAdditivePass();
    }

    /// <summary>Current simulated track shake offset (Vector2.Zero when the track is not shaken).</summary>
    public Vector2 GetTrackShakeOffset(string trackName)
    {
        if (_trackShakeOffsets.Count == 0 || string.IsNullOrWhiteSpace(trackName))
            return Vector2.Zero;
        return _trackShakeOffsets.TryGetValue(trackName, out var value) ? value : Vector2.Zero;
    }

    /// <summary>Drop every per-track shake offset (state clip ended / actor no longer carries overrides).</summary>
    public void ClearTrackShakeOffsets()
    {
        if (_trackShakeOffsets.Count == 0)
            return;
        _trackShakeOffsets.Clear();
        QueueRedraw();
        SyncAdditivePass();
    }

    /// <summary>True when the track would currently submit a visible quad (respects hidden-track rules).</summary>
    public bool IsTrackVisibleNow(string trackName)
    {
        if (_definition?.FindTrack(trackName) is not { } track || HiddenTracks.Contains(track.Name))
            return false;
        var (before, after, fraction) = CurrentPair();
        var frame = track.Frames[before];
        var f = frame.F;
        if (TruncateDisappearingFrames && frame.F >= 0f && track.Frames[after].F < 0f && fraction > 0f)
            f = -1f;
        if (Mathf.RoundToInt(f) >= 0 && !string.IsNullOrEmpty(frame.Image) &&
            _definition.GetTexture(frame.Image) != null)
            return true;
        // r128: a land-death-kept accessory track has no cel on the original death frames but
        // is still drawn by DrawTrackOn's rigid body-anchor overlay.
        return TryResolveLandDeathKeepPose(track, before, after, fraction, out _, out var keepImage, out _, out var keepAlpha) &&
               keepAlpha > 0.001f && _definition.GetTexture(keepImage) != null;
    }

    /// <summary>
    /// r128 USER-REQUESTED DEVIATION: keep an already-visible accessory track (ducky tube)
    /// on the land death clips. The original reanim has f=-1/no cel on those frames; here the
    /// track takes its last visible rest frame (ReferenceFrame) and is carried rigidly by the
    /// live (StartBlend-included) transform of the anchor body track:
    ///   quad = T_anchor(current) * inverse(T_anchor(ref)) * T_track(ref).
    /// Returns false for every clip not listed in LandDeathKeep.Clips (anim_waterdeath etc.),
    /// for any other track, and when the anchor/reference data is missing.
    /// </summary>
    private bool TryResolveLandDeathKeepPose(ReanimTrack track, int before, int after, float fraction,
        out Transform2D quad, out string image, out int cel, out float alpha)
    {
        quad = default; image = string.Empty; cel = 0; alpha = 1f;
        if (LandDeathKeep is not { Enabled: true } keep || _definition is null || _animation is null)
            return false;
        if (!string.Equals(track.Name, keep.Track, StringComparison.OrdinalIgnoreCase))
            return false;
        var clipAllowed = false;
        for (var i = 0; i < keep.Clips.Count; i++)
            if (string.Equals(keep.Clips[i], _animation.Name, StringComparison.OrdinalIgnoreCase)) { clipAllowed = true; break; }
        if (!clipAllowed)
            return false;
        var anchor = _definition.FindTrack(keep.AnchorTrack);
        if (anchor is null)
            return false;
        var refIndex = Math.Clamp(keep.ReferenceFrame, 0, _definition.TimelineFrames - 1);
        if (refIndex >= anchor.Frames.Length || refIndex >= track.Frames.Length)
            return false;
        var trackRef = track.Frames[refIndex];
        var anchorRef = anchor.Frames[refIndex];
        var refCel = Mathf.RoundToInt(trackRef.F);
        if (refCel < 0 || string.IsNullOrEmpty(trackRef.Image) || _definition.GetTexture(trackRef.Image) is null)
            return false;
        var ab = anchor.Frames[Mathf.Clamp(before, 0, anchor.Frames.Length - 1)];
        var aa = anchor.Frames[Mathf.Clamp(after, 0, anchor.Frames.Length - 1)];
        var ax = Mathf.Lerp(ab.X, aa.X, fraction);
        var ay = Mathf.Lerp(ab.Y, aa.Y, fraction);
        var akx = Mathf.Lerp(ab.Kx, aa.Kx, fraction);
        var aky = Mathf.Lerp(ab.Ky, aa.Ky, fraction);
        var asx = Mathf.Lerp(ab.Sx, aa.Sx, fraction);
        var asy = Mathf.Lerp(ab.Sy, aa.Sy, fraction);
        var aAlpha = Mathf.Lerp(ab.A, aa.A, fraction);
        // The visible body track is itself in StartBlend on the death switch; the ring must
        // ride the blended body, not the raw keyframe.
        if (HasActiveBlend)
            TryApplyBlend(IndexOfTrack(anchor), 0, ref ax, ref ay, ref akx, ref aky, ref asx, ref asy, ref aAlpha);
        quad = BuildMatrix(ax, ay, akx, aky, asx, asy) *
               BuildMatrix(anchorRef.X, anchorRef.Y, anchorRef.Kx, anchorRef.Ky, anchorRef.Sx, anchorRef.Sy).AffineInverse() *
               BuildMatrix(trackRef.X, trackRef.Y, trackRef.Kx, trackRef.Ky, trackRef.Sx, trackRef.Sy);
        image = trackRef.Image;
        cel = refCel;
        alpha = trackRef.A;
        return true;
    }

    /// <summary>Probe hook: the rigid body-anchor overlay matrix for the kept track, if active.</summary>
    public bool TryGetLandDeathKeepMatrix(string trackName, out Transform2D quad)
    {
        quad = default;
        if (_definition?.FindTrack(trackName) is not { } track) return false;
        var (before, after, fraction) = CurrentPair();
        return TryResolveLandDeathKeepPose(track, before, after, fraction, out quad, out _, out _, out _);
    }

    /// <summary>Pure reanim-space matrix for a track at the current playback time (or its base pose).</summary>
    public Transform2D GetTrackTransform(string trackName, bool basePose = false)
    {
        if (_definition?.FindTrack(trackName) is not { } track)
            throw new ArgumentException($"track '{trackName}' not found in '{_definition?.Name ?? "<none>"}'", nameof(trackName));

        int before;
        int after;
        float fraction;
        if (basePose)
        {
            before = _animation?.StartFrame ?? 0;
            after = Mathf.Min(before + 1, _definition.TimelineFrames - 1);
            fraction = 0f;
        }
        else
        {
            (before, after, fraction) = CurrentPair();
        }

        var start = track.Frames[Mathf.Clamp(before, 0, track.Frames.Length - 1)];
        var end = track.Frames[Mathf.Clamp(after, 0, track.Frames.Length - 1)];
        var x = Mathf.Lerp(start.X, end.X, fraction);
        var y = Mathf.Lerp(start.Y, end.Y, fraction);
        var kx = Mathf.Lerp(start.Kx, end.Kx, fraction);
        var ky = Mathf.Lerp(start.Ky, end.Ky, fraction);
        var sx = Mathf.Lerp(start.Sx, end.Sx, fraction);
        var sy = Mathf.Lerp(start.Sy, end.Sy, fraction);
        if (!basePose && HasActiveBlend)
        {
            // Reanimation::GetCurrentTransform blends the current (new) transform toward
            // the StartBlend snapshot; attach overlays and muzzle sampling must see it.
            var f = start.F;
            if (TruncateDisappearingFrames && start.F >= 0f && end.F < 0f && fraction > 0f)
                f = -1f;
            var alpha = 1f;
            TryApplyBlend(IndexOfTrack(track), Mathf.RoundToInt(f),
                ref x, ref y, ref kx, ref ky, ref sx, ref sy, ref alpha);
        }
        return BuildMatrix(x, y, kx, ky, sx, sy);
    }

    /// <summary>
    /// Overlay matrix used by AttachToAnotherReanimation: current attach-track
    /// transform * inverse(base-pose transform at the current animation start).
    /// </summary>
    public Transform2D GetAttachOverlayTransform(string attachTrackName)
    {
        var current = GetTrackTransform(attachTrackName, basePose: false);
        var basePose = GetTrackTransform(attachTrackName, basePose: true);
        return current * basePose.AffineInverse();
    }

    /// <summary>Attach delta relative to an explicit frame; the head layer must use
    /// the head animation's start frame, not the body animation's start frame.</summary>
    public Transform2D GetAttachOverlayTransform(string attachTrackName, int baseFrame)
    {
        if (_definition?.FindTrack(attachTrackName) is not { } track)
            throw new ArgumentException($"track '{attachTrackName}' not found in '{_definition?.Name ?? "<none>"}'", nameof(attachTrackName));

        var current = GetTrackTransform(attachTrackName, basePose: false);
        var before = track.Frames[Mathf.Clamp(baseFrame, 0, track.Frames.Length - 1)];
        var after = track.Frames[Mathf.Clamp(baseFrame + 1, 0, track.Frames.Length - 1)];
        var basePose = BuildMatrix(before.X, before.Y, before.Kx, before.Ky, before.Sx, before.Sy);
        return current * basePose.AffineInverse();
    }

    /// <summary>Track origin in this node's local draw space (overlay applied unless base pose is requested).</summary>
    public Vector2 GetTrackPointLocal(string trackName, Vector2 localOffset = default, bool basePose = false)
    {
        var matrix = GetTrackTransform(trackName, basePose);
        var point = matrix.BasisXform(localOffset) + matrix.Origin;
        return basePose ? point : OverlayTransform.BasisXform(point) + OverlayTransform.Origin;
    }

    /// <summary>v1.0.21: raw current track transform origin (mTransX/mTransY) without the
    /// player's OverlayTransform. Source Zombie::UpdateZombiePeaHead uses ReanimatorTransform
    /// mTransX/mTransY directly (no attachment / visual-root overlay).</summary>
    public Vector2 GetRawTrackOriginLocal(string trackName)
    {
        if (_definition?.FindTrack(trackName) is not { } track)
            return Vector2.Zero;
        var matrix = GetTrackTransform(track.Name, basePose: false);
        return matrix.Origin;
    }

    /// <summary>
    /// Image centre of the track at the current time: the original GetTrackMatrix() applies
    /// the track's half-cel pivot before the transform, so GetTrackPosition() returns this
    /// point. Used by DropHead/DropArm particle spawning (including the mower overlay pose).
    /// </summary>
    public Vector2 GetTrackCenterLocal(string trackName)
    {
        if (_definition?.FindTrack(trackName) is not { } track)
            throw new ArgumentException($"track '{trackName}' not found in '{_definition?.Name ?? "<none>"}'", nameof(trackName));
        var (before, _, _) = CurrentPair();
        var frame = track.Frames[Mathf.Clamp(before, 0, track.Frames.Length - 1)];
        var info = string.IsNullOrEmpty(frame.Image) ? null : _definition.GetTexture(frame.Image);
        var halfCel = info is null
            ? Vector2.Zero
            : new Vector2(info.CelWidth * 0.5f, info.CelHeight * 0.5f);
        return GetTrackPointLocal(trackName, halfCel);
    }

    /// <summary>Track origin in world space (node transform included).</summary>
    public Vector2 GetTrackPointGlobal(string trackName, Vector2 localOffset = default, bool basePose = false) =>
        ToGlobal(GetTrackPointLocal(trackName, localOffset, basePose));

    public List<string> GetVisibleTrackNames()
    {
        var names = new List<string>();
        if (_definition == null)
            return names;
        var (before, after, fraction) = CurrentPair();
        foreach (var track in _definition.Tracks)
        {
            if (HiddenTracks.Contains(track.Name))
                continue;
            var frame = track.Frames[before];
            var f = frame.F;
            if (TruncateDisappearingFrames && frame.F >= 0f && track.Frames[after].F < 0f && fraction > 0f)
                f = -1f;
            if (Mathf.RoundToInt(f) >= 0 && !string.IsNullOrEmpty(frame.Image) &&
                _definition.GetTexture(frame.Image) != null)
                names.Add(track.Name);
            else if (TryResolveLandDeathKeepPose(track, before, after, fraction, out _, out var keepImage, out _, out var keepAlpha) &&
                     keepAlpha > 0.001f && _definition.GetTexture(keepImage) != null)
                names.Add(track.Name);
        }
        return names;
    }

    /// <summary>Red channel of the extra additive pass (grey flash strength, 0 = off).</summary>
    public float ExtraAdditiveStrength => _extraAdditiveColor.R;
    public Color ExtraAdditiveColor => _extraAdditiveColor;

    /// <summary>True while this player is drawing the inline normal+additive per-track passes.</summary>
    public bool HasExtraAdditivePass => _layersActive && HasExtraAdditiveColor;
    private bool HasExtraAdditiveColor =>
        _extraAdditiveColor.R > 0f || _extraAdditiveColor.G > 0f || _extraAdditiveColor.B > 0f;
    private bool HasShieldAdditiveColor =>
        _shieldAdditiveColor.R > 0f || _shieldAdditiveColor.G > 0f || _shieldAdditiveColor.B > 0f;
    private bool HasAnyAdditiveColor => HasExtraAdditiveColor || HasShieldAdditiveColor;

    /// <summary>True while the shield flash contributes an extra white pass of its own.</summary>
    public bool HasShieldExtraAdditivePass => _layersActive && HasShieldAdditiveColor;
    public Color ShieldTint => _shieldTint;
    public Color ShieldAdditiveColor => _shieldAdditiveColor;
    public float ShieldOffsetX => _shieldOffsetX;
    public bool HasShieldRenderGroups => _shieldTracks.Count > 0 || _overShieldTracks.Count > 0;

    /// <summary>Original render group of a track (base / shield / over-shield).</summary>
    public int TrackRenderGroup(string trackName)
    {
        if (string.IsNullOrWhiteSpace(trackName))
            return RenderGroupBase;
        if (_shieldTracks.Contains(trackName))
            return RenderGroupShield;
        if (_overShieldTracks.Contains(trackName))
            return RenderGroupOverShield;
        return RenderGroupBase;
    }

    private int RenderGroupOf(ReanimTrack track) => TrackRenderGroup(track.Name);

    /// <summary>R151: set/clear source mTrackColor on one named track. The override is
    /// returned directly by EffectiveTintForTrack (normal and additive passes both consume it).</summary>
    public void SetTrackColor(string trackName, Color color)
    {
        if (string.IsNullOrWhiteSpace(trackName)) return;
        _trackColorOverrides[trackName] = color;
        QueueRedraw();
        for (var i = 0; i < _trackLayers.Count; i++)
            if (GodotObject.IsInstanceValid(_trackLayers[i])) _trackLayers[i].QueueRedraw();
    }
    public void ClearTrackColor(string trackName)
    {
        if (_trackColorOverrides.Remove(trackName)) { QueueRedraw(); for (var i = 0; i < _trackLayers.Count; i++) if (GodotObject.IsInstanceValid(_trackLayers[i])) _trackLayers[i].QueueRedraw(); }
    }
    public bool HasTrackColorOverride(string trackName) => _trackColorOverrides.ContainsKey(trackName);

    /// <summary>Effective normal-pass tint for a track (shield group override or body tint).</summary>
    public Color EffectiveTintForTrack(string trackName) =>
        _trackColorOverrides.TryGetValue(trackName, out var trackColor) ? trackColor
        : IgnoreColorOverrideTracks.Contains(trackName) ? Colors.White
        : TrackRenderGroup(trackName) == RenderGroupShield ? _shieldTint : Tint;

    /// <summary>Effective additive RGB for a track (shield white flash or body status additive).</summary>
    public Color EffectiveAdditiveForTrack(string trackName) =>
        IgnoreExtraAdditiveTracks.Contains(trackName) ? Colors.Black
        : TrackRenderGroup(trackName) == RenderGroupShield ? _shieldAdditiveColor : _extraAdditiveColor;

    /// <summary>Effective X offset applied only to RENDER_GROUP_SHIELD tracks by the recoil.</summary>
    public float EffectiveOffsetXForTrack(string trackName) =>
        TrackRenderGroup(trackName) == RenderGroupShield ? _shieldOffsetX : 0f;

    /// <summary>
    /// Declares the original shield render groups from armor data. Must be called before the
    /// additive layer children are built; if they already exist they are rebuilt in the new
    /// group order (base tracks, then shield tracks, then over-shield tracks).
    /// </summary>
    public void SetShieldGroupTracks(IEnumerable<string>? shieldTracks, IEnumerable<string>? overShieldTracks)
    {
        _shieldTracks.Clear();
        _overShieldTracks.Clear();
        if (shieldTracks is not null)
            foreach (var track in shieldTracks)
                if (!string.IsNullOrWhiteSpace(track))
                    _shieldTracks.Add(track);
        if (overShieldTracks is not null)
            foreach (var track in overShieldTracks)
                if (!string.IsNullOrWhiteSpace(track))
                    _overShieldTracks.Add(track);
        if (_trackLayers.Count > 0)
        {
            var wasActive = _layersActive;
            foreach (var layer in _trackLayers)
            {
                if (!GodotObject.IsInstanceValid(layer))
                    continue;
                layer.Visible = false;
                layer.SetProcess(false);
                layer.QueueFree();
            }
            _trackLayers.Clear();
            _layerTrackOrder.Clear();
            _layersActive = false;
            if (wasActive)
                SyncAdditivePass();
        }
        QueueRedraw();
    }

    /// <summary>
    /// R124 source Zombie::DetachShield (Zombie.cpp 8859-8868) for LADDER:
    /// ReanimShowPrefix("Zombie_outerarm", RENDER_GROUP_NORMAL). Remove matching tracks from
    /// SHIELD/OVER_SHIELD render-group membership (normal = neither set), rebuild the inline
    /// groups if active, and leave every non-matching track (e.g. hidden Zombie_ladder_1)
    /// untouched. Returns the number of tracks whose render group changed.
    /// </summary>
    public int ResetShieldRenderGroupPrefixToNormal(string prefix)
    {
        if (string.IsNullOrWhiteSpace(prefix)) return 0;
        var removed = _shieldTracks.RemoveWhere(t => t.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
        removed += _overShieldTracks.RemoveWhere(t => t.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
        if (removed == 0) return 0;
        // Copy before SetShieldGroupTracks clears both sets.
        SetShieldGroupTracks(_shieldTracks.ToArray(), _overShieldTracks.ToArray());
        return removed;
    }

    /// <summary>
    /// Colours and recoil used while drawing the shield render group only
    /// (Zombie::DrawReanim 5763-5785): shield flash = grey tint + white additive, offsetX =
    /// +3 * counter/12 linear. Passing white + black + 0 restores the ordinary shield look.
    /// </summary>
    public void SetShieldAppearance(Color tint, Color additiveColor, float offsetX)
    {
        var newTint = new Color(Mathf.Clamp(tint.R, 0f, 1f), Mathf.Clamp(tint.G, 0f, 1f),
            Mathf.Clamp(tint.B, 0f, 1f), Mathf.Clamp(tint.A, 0f, 1f));
        var newAdditive = new Color(Mathf.Clamp(additiveColor.R, 0f, 1f), Mathf.Clamp(additiveColor.G, 0f, 1f),
            Mathf.Clamp(additiveColor.B, 0f, 1f), Mathf.Clamp(additiveColor.A, 0f, 1f));
        var newOffset = float.IsFinite(offsetX) ? offsetX : 0f;
        if (newTint == _shieldTint && newAdditive == _shieldAdditiveColor &&
            MathF.Abs(newOffset - _shieldOffsetX) < 0.00001f)
            return;
        _shieldTint = newTint;
        _shieldAdditiveColor = newAdditive;
        _shieldOffsetX = newOffset;
        SyncAdditivePass();
        QueueRedraw();
    }

    /// <summary>Number of ordered track-layer CanvasItems used while additive flash is active (0 = normal single-pass draw).</summary>
    public int InlineAdditiveLayerCount => _trackLayers.Count;

    /// <summary>Track indexes of the normal layers in draw order (for additive order checks).</summary>
    public IReadOnlyList<int> AdditiveLayerTrackOrder => _layerTrackOrder;
    private readonly List<int> _layerTrackOrder = new();

    /// <summary>
    /// Original Reanimation::mEnableExtraAdditiveDraw / mExtraAdditiveColor. DrawTrack
    /// emits normal then additive for each track in index order; the additive copy is
    /// therefore interleaved with the normal tracks, never painted over the whole model.
    /// Plant::UpdateReanimColor sets the gray channel to clamp(EatenFlashCountdown*3,0,255);
    /// strength is that value/255. 0 restores the ordinary single-pass draw.
    /// </summary>
    public void SetExtraAdditive(float strength)
    {
        var gray = Mathf.Clamp(strength, 0f, 1f);
        SetExtraAdditiveColor(new Color(gray, gray, gray, 1f));
    }

    /// <summary>
    /// Sets the per-track additive copy to an explicit RGB color. The original
    /// Reanimation::DrawTrack emits the normal quad and immediately the additive quad;
    /// Zombie::DrawReanim's chill branch sets the same Color(75,75,255,alpha) for both.
    /// Black disables the additive pass and restores single-pass drawing.
    /// </summary>
    public void SetExtraAdditiveColor(Color color)
    {
        var next = new Color(Mathf.Clamp(color.R, 0f, 1f), Mathf.Clamp(color.G, 0f, 1f),
            Mathf.Clamp(color.B, 0f, 1f), Mathf.Clamp(color.A, 0f, 1f));
        if (next == _extraAdditiveColor)
            return;
        _extraAdditiveColor = next;
        SyncAdditivePass();
    }

    /// <summary>Original color override (normal pass tint) plus optional additive copy color.</summary>
    public void SetColorOverride(Color tint, Color extraAdditiveColor)
    {
        var nextTint = new Color(Mathf.Clamp(tint.R, 0f, 1f), Mathf.Clamp(tint.G, 0f, 1f),
            Mathf.Clamp(tint.B, 0f, 1f), Mathf.Clamp(tint.A, 0f, 1f));
        var nextAdditive = new Color(Mathf.Clamp(extraAdditiveColor.R, 0f, 1f), Mathf.Clamp(extraAdditiveColor.G, 0f, 1f),
            Mathf.Clamp(extraAdditiveColor.B, 0f, 1f), Mathf.Clamp(extraAdditiveColor.A, 0f, 1f));
        var tintChanged = nextTint != Tint;
        var additiveChanged = nextAdditive != _extraAdditiveColor;
        if (!tintChanged && !additiveChanged)
            return;
        if (tintChanged)
            Tint = nextTint;
        if (additiveChanged)
        {
            _extraAdditiveColor = nextAdditive;
            SyncAdditivePass();
            if (!_layersActive)
                QueueRedraw();
        }
        else if (tintChanged)
        {
            QueueRedraw();
        }
    }

    /// <summary>
    /// Original Reanimation::AttachToAnotherReanimation: draw <paramref name="child"/> inline at
    /// the host attachment track (Reanimation::DrawRenderGroup flushes the tracks drawn so far,
    /// draws the attachment, then continues with the later tracks). The child keeps its own
    /// reanim definition/animation/cursor and OverlayTransform (host-local attach delta); it
    /// must not submit its own _Draw while attached. Source: Plant::UpdatePotato attaches the
    /// armed red light to body track anim_light (index 16), below PotatoMine_rock* (18..21).
    /// </summary>
    public bool AttachInline(ReanimPlayer child, string hostTrackName)
    {
        if (_definition == null || child == null)
            return false;
        var hostTrack = _definition.FindTrack(hostTrackName);
        if (hostTrack == null)
            return false;
        var hostTrackIndex = IndexOfTrack(hostTrack);
        if (hostTrackIndex < 0)
            return false;
        if (!ReferenceEquals(child._inlineHost, this))
            child._inlineHost?.DetachInline(child);
        _inlineAttachments.RemoveAll(a => ReferenceEquals(a.Player, child));
        _inlineAttachments.Add(new InlineReanimAttachment { HostTrackIndex = hostTrackIndex, Player = child });
        child.InlineAttached = true;
        child._inlineHost = this;
        child.SetTrackLayersActive(false);
        if (_trackLayers.Count > 0)
            RebuildTrackLayers();
        SyncAdditivePass();
        QueueRedraw();
        return true;
    }

    /// <summary>Remove an inline attachment (original RemoveReanimation of the attached reanim).</summary>
    public bool DetachInline(ReanimPlayer child)
    {
        if (child == null || _inlineAttachments.RemoveAll(a => ReferenceEquals(a.Player, child)) == 0)
            return false;
        if (ReferenceEquals(child._inlineHost, this))
        {
            child._inlineHost = null;
            child.InlineAttached = false;
            child.SyncAdditivePass();
            child.QueueRedraw();
        }
        if (_trackLayers.Count > 0)
            RebuildTrackLayers();
        SyncAdditivePass();
        QueueRedraw();
        return true;
    }

    /// <summary>Rebuild ordered leaf layers after an inline attachment joins or leaves.</summary>
    private void RebuildTrackLayers()
    {
        var wasActive = _layersActive;
        _layersActive = false;
        foreach (var layer in _trackLayers)
        {
            if (!GodotObject.IsInstanceValid(layer))
                continue;
            layer.Visible = false;
            layer.SetProcess(false);
            layer.GetParent()?.RemoveChild(layer);
            layer.QueueFree();
        }
        _trackLayers.Clear();
        _layerTrackOrder.Clear();
        EnsureTrackLayers();
        if (wasActive)
        {
            _layersActive = true;
            foreach (var layer in _trackLayers)
            {
                layer.Visible = true;
                layer.SetProcess(false);
            }
        }
        QueueRedraw();
    }

    /// <summary>R149 P49: apply the source washed-out filter to every draw layer of this reanim.
    /// NORMAL = lum*1.8,sat*0.2; LESS_WASHED_OUT = lum*1.2,sat*0.3. This is a fragment-level
    /// luminance/saturation approximation (not a palette bake); called again after clip material
    /// refreshes so all active body/head draw layers carry the filter.</summary>
    public ShaderMaterial? ImitaterFilterMaterial => _imitaterFilterMaterial;
    /// <summary>R152 N-01: clear the washed filter from this player and all track layers
    /// when a cached cursor/preview pose is reused by an ordinary card. Restores normal
    /// additive/clip materials; never leaves a previous Imitater ghost tinted.</summary>
    public void ClearImitaterWashedOutFilter()
    {
        if (_imitaterFilterMaterial == null) return;
        if (ReferenceEquals(Material, _imitaterFilterMaterial)) Material = null;
        for (var i = 0; i < _trackLayers.Count; i++)
            if (GodotObject.IsInstanceValid(_trackLayers[i]) && ReferenceEquals(_trackLayers[i].Material, _imitaterFilterMaterial))
                _trackLayers[i].Material = null;
        RefreshClipMaterials();
        QueueRedraw();
    }
    public void ApplyImitaterWashedOutFilter(bool lessWashedOut)
    {
        _ = EnsureTrackLayersSafe();
        _imitaterFilterShader ??= new Shader { Code = ImitaterFilterShaderCode };
        _imitaterFilterMaterial ??= new ShaderMaterial { Shader = _imitaterFilterShader };
        _imitaterFilterMaterial.SetShaderParameter("lum_mul", lessWashedOut ? 1.2f : 1.8f);
        _imitaterFilterMaterial.SetShaderParameter("sat_mul", lessWashedOut ? 0.3f : 0.2f);
        // R151 V-F1 BLOCKER: normal plants draw in the single-pass _Draw on this ReanimPlayer
        // (the ordered _trackLayers are inactive). Assign the same material to the player
        // itself so the filter actually reaches the on-screen draw, not only dormant layers.
        Material = _imitaterFilterMaterial;
        for (var i = 0; i < _trackLayers.Count; i++) _trackLayers[i].Material = _imitaterFilterMaterial;
    }
    private bool EnsureTrackLayersSafe() { if (_trackLayers.Count == 0) EnsureTrackLayers(); return true; }

    private bool CanUseCombinedTrackLayers()
    {
        if (_definition == null || _inlineAttachments.Count != 0 || _trackParticles.Count != 0 ||
            _clipBottomLocal.HasValue || _trackColorOverrides.Count != 0 || _imitaterFilterMaterial != null)
            return false;
        if (IgnoreColorOverrideTracks.Count != IgnoreExtraAdditiveTracks.Count)
            return false;
        foreach (var name in IgnoreColorOverrideTracks)
            if (!IgnoreExtraAdditiveTracks.Contains(name))
                return false;
        return true;
    }

    private void EnsureCombinedMaterials()
    {
        if (s_combinedLayerShader == null)
            s_combinedLayerShader = new Shader { Code = CombinedLayerShaderCode };
        _combinedBaseMaterial ??= new ShaderMaterial { Shader = s_combinedLayerShader };
        _combinedShieldMaterial ??= new ShaderMaterial { Shader = s_combinedLayerShader };
    }

    private void RefreshCombinedMaterialColors()
    {
        if (!_combinedLayersMode || _combinedBaseMaterial == null || _combinedShieldMaterial == null)
            return;
        var baseMix = CombinedMix(_tint, _extraAdditiveColor);
        var shieldMix = CombinedMix(_shieldTint, _shieldAdditiveColor);
        if (!_combinedColorsValid || baseMix != _combinedBaseMix || _tint.A != _combinedBaseTintAlpha)
        {
            _combinedBaseMaterial.SetShaderParameter("mix_rgb", baseMix);
            _combinedBaseMaterial.SetShaderParameter("tint_alpha", _tint.A);
            _combinedBaseMix = baseMix;
            _combinedBaseTintAlpha = _tint.A;
        }
        if (!_combinedColorsValid || shieldMix != _combinedShieldMix || _shieldTint.A != _combinedShieldTintAlpha)
        {
            _combinedShieldMaterial.SetShaderParameter("mix_rgb", shieldMix);
            _combinedShieldMaterial.SetShaderParameter("tint_alpha", _shieldTint.A);
            _combinedShieldMix = shieldMix;
            _combinedShieldTintAlpha = _shieldTint.A;
        }
        _combinedColorsValid = true;
    }

    private static Vector3 CombinedMix(Color tint, Color additive) => new(
        tint.R + additive.R * additive.A,
        tint.G + additive.G * additive.A,
        tint.B + additive.B * additive.A);

    /// <summary>One ordered normal/additive CanvasItem pair per non-marker reanim track.</summary>
    private void EnsureTrackLayers()
    {
        var wantCombined = CanUseCombinedTrackLayers();
        if (_trackLayers.Count > 0)
        {
            if (_combinedLayersMode == wantCombined)
                return;
            // Additive mode changed (clip/filter/inline attachment): dispose the old topology
            // and rebuild it for the new mode. The caller reactivates via SyncAdditivePass.
            _layersActive = false;
            foreach (var oldLayer in _trackLayers)
            {
                if (!GodotObject.IsInstanceValid(oldLayer)) continue;
                oldLayer.Visible = false;
                oldLayer.SetProcess(false);
                oldLayer.QueueFree();
            }
            _trackLayers.Clear();
            _layerTrackOrder.Clear();
        }
        if (_definition == null)
            return;
        _combinedLayersMode = wantCombined;
        if (wantCombined)
            EnsureCombinedMaterials();
        if (wantCombined)
        {
            // Fast path: one CanvasItem per contiguous run of tracks sharing a material.
            // All combined tracks of this player therefore often live in one draw layer,
            // while preserving the original render-group / track order.
            for (var group = RenderGroupBase; group <= RenderGroupOverShield; group++)
            {
                List<int>? run = null;
                var runNormalOnly = false;
                for (var trackIndex = 0; trackIndex < _definition.Tracks.Count; trackIndex++)
                {
                    var track = _definition.Tracks[trackIndex];
                    if (RenderGroupOf(track) != group || !HasDrawableCel(track))
                        continue;
                    _layerTrackOrder.Add(trackIndex);
                    var normalOnly = IgnoreColorOverrideTracks.Contains(track.Name);
                    if (run != null && normalOnly != runNormalOnly)
                    {
                        AppendCombinedBatchLayer(group, run, runNormalOnly);
                        run = null;
                    }
                    if (run == null)
                    {
                        run = new List<int>();
                        runNormalOnly = normalOnly;
                    }
                    run.Add(trackIndex);
                }
                if (run != null)
                    AppendCombinedBatchLayer(group, run, runNormalOnly);
            }
            RefreshClipMaterials();
            RefreshCombinedMaterialColors();
            return;
        }
        // Draw order is the original render-group order: all base-group tracks by index, then
        // the shield group, then the over-shield group. For plants every track is base-group,
        // so the historical ascending-index order is unchanged.
        for (var group = RenderGroupBase; group <= RenderGroupOverShield; group++)
        {
            for (var trackIndex = 0; trackIndex < _definition.Tracks.Count; trackIndex++)
            {
                var track = _definition.Tracks[trackIndex];
                if (RenderGroupOf(track) != group)
                    continue;
                // Note: in shipped reanims an anim_* track can also be a render track (SunFlower's
                // head lives on track anim_idle). Filter by actual image cels, not by name.
                if (HasDrawableCel(track))
                {
                    _layerTrackOrder.Add(trackIndex);
                    if (wantCombined)
                    {
                        var normalOnly = IgnoreColorOverrideTracks.Contains(track.Name);
                        var layer = new ReanimTrackLayer
                        {
                            Name = $"Track_{trackIndex:00}_{(normalOnly ? "Norm" : "Combined")}",
                            OwnerPlayer = this,
                            TrackIndex = trackIndex,
                            AdditivePass = false,
                            Combined = !normalOnly,
                            Visible = false,
                        };
                        if (!normalOnly)
                            layer.Material = group == RenderGroupShield ? _combinedShieldMaterial : _combinedBaseMaterial;
                        AddChild(layer);
                        layer.SetProcess(false);
                        _trackLayers.Add(layer);
                    }
                    else
                    {
                        for (var pass = 0; pass < 2; pass++)
                        {
                            var additive = pass == 1;
                            var layer = new ReanimTrackLayer
                            {
                                Name = $"Track_{trackIndex:00}_{(additive ? "Add" : "Norm")}",
                                OwnerPlayer = this,
                                TrackIndex = trackIndex,
                                AdditivePass = additive,
                                Visible = false,
                            };
                            if (additive)
                                layer.Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
                            AddChild(layer);
                            layer.SetProcess(false);
                            _trackLayers.Add(layer);
                        }
                    }
                }
                // r60-layers: an inline attachment is drawn immediately after its host
                // track, even when the host track itself has no drawable cel.
                for (var a = 0; a < _inlineAttachments.Count; a++)
                {
                    var attachment = _inlineAttachments[a];
                    if (attachment.HostTrackIndex == trackIndex)
                        AppendInlineAttachmentLayers(attachment);
                }
                // r123 Reanimation::DrawRenderGroup: after DrawTrack (normal + additive) and
                // its attachment flush, AttachmentDraw paints the attached particles. Two
                // ordered leaf layers keep that position and let the particle get its own
                // clip material independently from the host track clip exemption.
                for (var p = 0; p < _trackParticles.Count; p++)
                {
                    if (_trackParticles[p].TrackIndex != trackIndex)
                        continue;
                    for (var pass = 0; pass < 2; pass++)
                    {
                        var additive = pass == 1;
                        var layer = new ReanimTrackLayer
                        {
                            Name = "TrackParticle_" + trackIndex.ToString("00") + "_" + p.ToString("00") + (additive ? "_Add" : "_Norm"),
                            OwnerPlayer = this,
                            TrackIndex = trackIndex,
                            ParticleAttachmentIndex = p,
                            AdditivePass = additive,
                            Visible = false,
                        };
                        if (additive)
                            layer.Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
                        AddChild(layer);
                        layer.SetProcess(false);
                        _trackLayers.Add(layer);
                    }
                }
            }
        }
        RefreshClipMaterials();
        if (wantCombined)
            RefreshCombinedMaterialColors();
        // R149: track layers may be built lazily on first draw after the filter was requested.
        if (_imitaterFilterMaterial is not null)
            for (var fi = 0; fi < _trackLayers.Count; fi++) _trackLayers[fi].Material = _imitaterFilterMaterial;
    }

    private void AppendCombinedBatchLayer(int group, List<int> indices, bool normalOnly)
    {
        if (indices.Count == 0)
            return;
        var layer = new ReanimTrackLayer
        {
            Name = $"Batch_{_trackLayers.Count:00}_G{group}_{(normalOnly ? "Norm" : "Combined")}",
            OwnerPlayer = this,
            TrackIndex = indices[0],
            AdditivePass = false,
            Combined = !normalOnly,
            BatchTrackIndices = indices,
            BatchGroup = group,
            Visible = false,
        };
        if (!normalOnly)
            layer.Material = group == RenderGroupShield ? _combinedShieldMaterial : _combinedBaseMaterial;
        AddChild(layer);
        layer.SetProcess(false);
        _trackLayers.Add(layer);
    }

    /// <summary>Ordered normal/additive leaf layers for one attached reanim, after its host track.</summary>
    private void AppendInlineAttachmentLayers(InlineReanimAttachment attachment)
    {
        var child = attachment.Player;
        if (child._definition == null)
            return;
        for (var childTrackIndex = 0; childTrackIndex < child._definition.Tracks.Count; childTrackIndex++)
        {
            var childTrack = child._definition.Tracks[childTrackIndex];
            if (child.HiddenTracks.Contains(childTrack.Name) || !child.HasDrawableCel(childTrack))
                continue;
            for (var pass = 0; pass < 2; pass++)
            {
                var additive = pass == 1;
                var layer = new ReanimTrackLayer
                {
                    Name = $"Attach{attachment.HostTrackIndex:00}_Track_{childTrackIndex:00}_{(additive ? "Add" : "Norm")}",
                    OwnerPlayer = this,
                    AttachmentPlayer = child,
                    TrackIndex = childTrackIndex,
                    AdditivePass = additive,
                    Visible = false,
                };
                if (additive)
                    layer.Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
                AddChild(layer);
                layer.SetProcess(false);
                _trackLayers.Add(layer);
            }
        }
    }

    private bool HasDrawableCel(ReanimTrack track)
    {
        foreach (var frame in track.Frames)
        {
            if (Mathf.RoundToInt(frame.F) >= 0 && !string.IsNullOrEmpty(frame.Image) &&
                _definition?.GetTexture(frame.Image) != null)
                return true;
        }
        return false;
    }

    private void SetTrackLayersActive(bool active)
    {
        if (_layersActive == active)
            return;
        _layersActive = active;
        foreach (var layer in _trackLayers)
        {
            layer.Visible = active;
            // The owner's _Process/Advance already calls SyncAdditivePass and queues every
            // active layer. Letting each leaf also run _Process doubled node dispatch for up
            // to ~1,300 active layers per frame; the owner-driven redraw is equivalent.
            layer.SetProcess(false);
        }
        QueueRedraw();
    }

    /// <summary>Keep the inline per-track passes on the owner's current pose.</summary>
    private void SyncAdditivePass()
    {
        if (InlineAttached)
        {
            // Painted by the host's ordered layers at the attachment track; never draw here.
            _inlineHost?.QueueRedraw();
            return;
        }
        // r60-layers: inline attachments need ordered leaf layers even without any additive
        // flash, so the attached tracks can sit between host track 16 and host tracks 18..21.
        // r120: a clip-exempt track also needs the ordered per-track layer path while the
        // waterline clip shader is active (one body-wide material cannot exempt a single track).
        var needLayersForClip = _clipBottomLocal.HasValue && IgnoreClipRectTracks.Count > 0;
        if ((!HasAnyAdditiveColor && _inlineAttachments.Count == 0 && !needLayersForClip) || _definition == null || _animation == null)
        {
            SetTrackLayersActive(false);
            return;
        }
        EnsureTrackLayers();
        if (_trackLayers.Count == 0)
            return;
        SetTrackLayersActive(true);
        RefreshCombinedMaterialColors();
        foreach (var layer in _trackLayers)
        {
            if (GodotObject.IsInstanceValid(layer))
                layer.QueueRedraw();
        }
    }

    // ------------------------------------------------------------------------------
    // r123 AttachParticleToTrack: a particle system bound to the current transform of one
    // reanimation track. Source PvZ-Portable: Reanimation::AttachParticleToTrack 1015-1023,
    // GetAttachmentOverlayMatrix 1025-1038, AttachmentUpdateAndSetMatrix 709-725,
    // Attachment::SetMatrix 403-422 (EFFECT_PARTICLE -> SystemMove), Reanimation::DrawRenderGroup
    // 931-955 (AttachmentDraw right after the host track, even when the track itself did
    // not draw because its cel is blank).
    // ------------------------------------------------------------------------------

    /// <summary>Attach a live ParticleEffectState to a track. Its centre is set to the current
    /// track point (track transform * OverlayTransform * offset).</summary>
    public bool AttachParticleToTrack(string trackName, Vector2 trackOffset, ParticleEffectState state)
    {
        if (state is null || _definition?.FindTrack(trackName) is not { } track)
            return false;
        var trackIndex = IndexOfTrack(track);
        if (trackIndex < 0)
            return false;
        var attachment = new ReanimTrackParticleAttachment
        {
            TrackName = track.Name,
            TrackIndex = trackIndex,
            Offset = trackOffset,
            State = state,
        };
        _trackParticles.Add(attachment);
        SyncTrackParticlePosition(attachment);
        if (_trackLayers.Count > 0)
            RebuildTrackLayers();
        SyncAdditivePass();
        QueueRedraw();
        return true;
    }

    public void ClearTrackParticles()
    {
        if (_trackParticles.Count == 0)
            return;
        _trackParticles.Clear();
        if (_trackLayers.Count > 0)
            RebuildTrackLayers();
        SyncAdditivePass();
        QueueRedraw();
    }

    private void SyncTrackParticlePosition(ReanimTrackParticleAttachment attachment)
    {
        var anchor = GetTrackPointLocal(attachment.TrackName, attachment.Offset);
        attachment.State.Translate(anchor.X - attachment.State.CenterX, anchor.Y - attachment.State.CenterY);
    }

    /// <summary>Source reanimation Update: step the attached particle systems once at 100 Hz,
    /// then move every emitter to its track anchor (Attachment::SetMatrix -> SystemMove). The
    /// PvzpParticleEmitter::SystemMove delta also moves the live particle, so the seaweed
    /// keeps its small random orbit offset while staying glued to the host part.</summary>
    public void StepTrackParticles()
    {
        for (var i = 0; i < _trackParticles.Count; i++)
        {
            var attachment = _trackParticles[i];
            attachment.State.Step();
            SyncTrackParticlePosition(attachment);
        }
    }

    /// <summary>AttachmentUpdateAndSetMatrix position-only sync for visual frames (no 100 Hz Step).</summary>
    public void SyncTrackParticlePositions()
    {
        for (var i = 0; i < _trackParticles.Count; i++)
            SyncTrackParticlePosition(_trackParticles[i]);
    }

    private Texture2D? ResolveTrackParticleTexture(string relative)
    {
        if (_trackParticleTextures.TryGetValue(relative, out var cached))
            return cached;
        var texture = LimbParticleTextures.Load(relative, _trackParticleLibrary);
        if (texture is null)
            GD.PushWarning($"REANIM track particle texture missing: {relative}");
        _trackParticleTextures[relative] = texture;
        return texture;
    }

    /// <summary>Single-pass host draw: particles attached at this track index, after its quad.</summary>
    private int DrawTrackParticlesOn(CanvasItem canvas, int trackIndex)
    {
        if (!ShowTrackParticles || _definition is null || _trackParticles.Count == 0)
            return 0;
        if (HiddenTracks.Contains(_definition.Tracks[trackIndex].Name))
            return 0;
        var drawn = 0;
        for (var i = 0; i < _trackParticles.Count; i++)
            if (_trackParticles[i].TrackIndex == trackIndex)
                drawn += DrawTrackParticleItems(canvas, _trackParticles[i], additive: false);
        return drawn;
    }

    /// <summary>Ordered particle leaf layer: normal or additive pass of one attached system.</summary>
    internal int RenderTrackParticleLayer(ReanimTrackLayer layer, int trackIndex, int attachmentIndex, bool additive)
    {
        if (!ShowTrackParticles || _definition is null || attachmentIndex < 0 || attachmentIndex >= _trackParticles.Count)
            return 0;
        if (HiddenTracks.Contains(_definition.Tracks[trackIndex].Name))
            return 0;
        if (additive && !HasExtraAdditiveColor)
            return 0;
        return DrawTrackParticleItems(layer, _trackParticles[attachmentIndex], additive);
    }

    /// <summary>Draw one ParticleEffectState in this player's local space (same maths as
    /// ParticleEffectNode / ParticleStateLayer). Normal colour is the particle colour * the
    /// reanim mColorOverride (Tint) * Opacity; the additive pass uses the same colour
    /// (source Attachment::PropogateColor copies mColorOverride and the additive-enable bit
    /// to attached particle systems; RenderParticle passes that same colour to DRAWMODE_ADDITIVE).</summary>
    private int DrawTrackParticleItems(CanvasItem canvas, ReanimTrackParticleAttachment attachment, bool additive)
    {
        _trackParticleItems.Clear();
        attachment.State.FillRenderItems(_trackParticleItems);
        if (_trackParticleItems.Count == 0)
            return 0;
        var catalog = ParticleCatalog.Default;
        var tint = Tint;
        var globalAlpha = Mathf.Clamp(tint.A, 0f, 1f) * Mathf.Clamp(Opacity, 0f, 1f);
        var drawn = 0;
        foreach (var item in _trackParticleItems)
        {
            if (!catalog.Images.TryGetValue(item.ImageSymbol, out var image))
                continue;
            var texture = ResolveTrackParticleTexture(image.File);
            if (texture is null)
                continue;
            var columns = Math.Max(1, image.Columns);
            var rows = Math.Max(1, image.Rows);
            var celW = texture.GetWidth() / (float)columns;
            var celH = texture.GetHeight() / (float)rows;
            var frame = Math.Clamp(item.Frame + item.ImageCol, 0, columns - 1);
            var row = Math.Clamp(item.ImageRow, 0, rows - 1);
            var alpha = Mathf.Clamp(item.Alpha, 0f, 1f) * globalAlpha;
            if (alpha <= 0.001f)
                continue;
            var color = new Color(Mathf.Clamp(item.Red * tint.R, 0f, 1f), Mathf.Clamp(item.Green * tint.G, 0f, 1f),
                Mathf.Clamp(item.Blue * tint.B, 0f, 1f), alpha);
            var clipL = Mathf.Clamp(item.ClipLeft, 0f, 1f);
            var clipT = Mathf.Clamp(item.ClipTop, 0f, 1f);
            var trimL = Mathf.RoundToInt(celW * clipL);
            var trimT = Mathf.RoundToInt(celH * clipT);
            var drawW = celW - Mathf.RoundToInt(celW * Mathf.Clamp(clipL + Mathf.Clamp(item.ClipRight, 0f, 1f), 0f, 1f));
            var drawH = celH - Mathf.RoundToInt(celH * Mathf.Clamp(clipT + Mathf.Clamp(item.ClipBottom, 0f, 1f), 0f, 1f));
            if (drawW <= 0f || drawH <= 0f)
                continue;
            // PvzpScaleRotateTransformMatrix rotates by +spin in y-down coordinates; Godot's
            // Node2D/CanvasItem rotation is the opposite sign (same as ParticleEffectNode).
            canvas.DrawSetTransform(new Vector2(item.X + trimL, item.Y + trimT), -item.SpinRadians,
                new Vector2(Mathf.Max(0.0001f, item.ScaleX), Mathf.Max(0.0001f, item.ScaleY)));
            canvas.DrawTextureRectRegion(texture,
                new Rect2(-drawW * 0.5f, -drawH * 0.5f, drawW, drawH),
                new Rect2(frame * celW + trimL, row * celH + trimT, drawW, drawH), color);
            drawn++;
        }
        canvas.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        return drawn;
    }

    /// <summary>True while any track has an active StartBlend interpolation.</summary>
    public bool HasActiveBlend => _hasActiveBlend;

    /// <summary>Remaining source ticks of the longest active track blend (0 = none).</summary>
    public int MaxBlendCounter
    {
        get
        {
            var max = 0;
            if (_trackBlends is not null)
                foreach (var state in _trackBlends)
                    if (state.Counter > max) max = state.Counter;
            return max;
        }
    }

    /// <summary>Remaining blend ticks of one track (list index), for acceptance probes.</summary>
    public int TrackBlendCounter(int trackIndex) =>
        _trackBlends is not null && trackIndex >= 0 && trackIndex < _trackBlends.Length
            ? _trackBlends[trackIndex].Counter
            : 0;

    /// <summary>
    /// Original Reanimation::StartBlend(blendTicks) (Reanimator.cpp:1083-1100): snapshot
    /// the current transform of every track that is on a visible frame. After the caller
    /// switches animation, drawing blends from the new pose toward this recorded pose
    /// with factor mBlendCounter/mBlendTime; every 100 Hz update decrements the counter.
    /// Plant::FindTargetAndFire calls aHeadReanim-&gt;StartBlend(20) before entering
    /// anim_shooting, and Plant::UpdateShooting calls it again before anim_head_idle.
    /// </summary>
    public bool StartBlend(int blendTicks)
    {
        if (_definition is null || _animation is null || blendTicks <= 0)
            return false;
        var count = _definition.Tracks.Count;
        if (count == 0)
            return false;
        if (_trackBlends is null || _trackBlends.Length != count)
        {
            _trackBlends = new TrackBlendState[count];
            for (var i = 0; i < count; i++)
                _trackBlends[i] = new TrackBlendState();
        }
        var (before, after, fraction) = CurrentPair();
        for (var i = 0; i < count; i++)
        {
            var track = _definition.Tracks[i];
            var frameBefore = track.Frames[Mathf.Clamp(before, 0, track.Frames.Length - 1)];
            var frameAfter = track.Frames[Mathf.Clamp(after, 0, track.Frames.Length - 1)];
            var f = frameBefore.F;
            if (TruncateDisappearingFrames && frameBefore.F >= 0f && frameAfter.F < 0f && fraction > 0f)
                f = -1f;
            var cel = Mathf.RoundToInt(f);
            var state = _trackBlends[i];
            if (cel < 0 || string.IsNullOrEmpty(frameBefore.Image) ||
                _definition.GetTexture(frameBefore.Image) is null)
            {
                state.Counter = 0;
                state.Time = 0;
                continue;
            }
            var x = Mathf.Lerp(frameBefore.X, frameAfter.X, fraction);
            var y = Mathf.Lerp(frameBefore.Y, frameAfter.Y, fraction);
            var kx = Mathf.Lerp(frameBefore.Kx, frameAfter.Kx, fraction);
            var ky = Mathf.Lerp(frameBefore.Ky, frameAfter.Ky, fraction);
            var sx = Mathf.Lerp(frameBefore.Sx, frameAfter.Sx, fraction);
            var sy = Mathf.Lerp(frameBefore.Sy, frameAfter.Sy, fraction);
            var alpha = Mathf.Lerp(frameBefore.A, frameAfter.A, fraction);
            // StartBlend records GetCurrentTransform(), i.e. a blend already in progress
            // is folded into the new snapshot before its counter is restarted.
            if (state.Counter > 0 && state.Time > 0)
            {
                var oldFactor = Mathf.Clamp(state.Counter / (float)state.Time, 0f, 1f);
                BlendTrackValues(ref x, ref y, ref kx, ref ky, ref sx, ref sy, ref alpha, state, oldFactor);
            }
            state.X = x;
            state.Y = y;
            state.Kx = kx;
            state.Ky = ky;
            state.Sx = sx;
            state.Sy = sy;
            state.Alpha = alpha;
            state.Time = blendTicks;
            state.Counter = blendTicks;
        }
        _hasActiveBlend = false;
        for (var i = 0; i < count; i++)
            if (_trackBlends[i].Counter > 0)
            {
                _hasActiveBlend = true;
                break;
            }
        _blendTickAccumulator = 0f;
        QueueRedraw();
        SyncAdditivePass();
        return true;
    }

    /// <summary>R112: a blendTicks==0 PlayZombieReanim hard cut clears any active blend
    /// snapshot (e.g. the spurious pre-beat anim_eat blend when returning to original walk).</summary>
    public void ClearBlend()
    {
        _trackBlends = null;
        _hasActiveBlend = false;
        _blendTickAccumulator = 0f;
        QueueRedraw();
        SyncAdditivePass();
    }

    /// <summary>
    /// One 100 Hz Reanimation::Update tick for a seek-driven player (head anim_shooting
    /// whose cursor is driven from the simulation's ShotTick rather than Advance(delta)).
    /// </summary>
    public void StepBlendTick()
    {
        if (_paused || !HasActiveBlend)
            return;
        DecrementBlend(1);
        QueueRedraw();
        SyncAdditivePass();
    }

    private void ConsumeBlendTime(float sourceTicks)
    {
        _blendTickAccumulator += sourceTicks;
        var ticks = (int)_blendTickAccumulator;
        if (ticks <= 0)
            return;
        _blendTickAccumulator -= ticks;
        DecrementBlend(ticks);
    }

    private void DecrementBlend(int ticks)
    {
        if (_trackBlends is null || ticks <= 0)
            return;
        foreach (var state in _trackBlends)
            if (state.Counter > 0)
                state.Counter = Math.Max(0, state.Counter - ticks);
        _hasActiveBlend = false;
        foreach (var state in _trackBlends)
            if (state.Counter > 0)
            {
                _hasActiveBlend = true;
                break;
            }
    }

    private bool TryApplyBlend(int trackIndex, int cel, ref float x, ref float y, ref float kx,
        ref float ky, ref float sx, ref float sy, ref float alpha)
    {
        if (cel < 0 || _trackBlends is null || trackIndex < 0 || trackIndex >= _trackBlends.Length)
            return false;
        var state = _trackBlends[trackIndex];
        if (state.Counter <= 0 || state.Time <= 0)
            return false;
        var factor = Mathf.Clamp(state.Counter / (float)state.Time, 0f, 1f);
        BlendTrackValues(ref x, ref y, ref kx, ref ky, ref sx, ref sy, ref alpha, state, factor);
        return true;
    }

    /// <summary>Reanimator::BlendTransform: linear lerp of x/y/scale/alpha/skew toward the recorded pose.</summary>
    private static void BlendTrackValues(ref float x, ref float y, ref float kx, ref float ky,
        ref float sx, ref float sy, ref float alpha, TrackBlendState old, float factor)
    {
        x = Mathf.Lerp(x, old.X, factor);
        y = Mathf.Lerp(y, old.Y, factor);
        sx = Mathf.Lerp(sx, old.Sx, factor);
        sy = Mathf.Lerp(sy, old.Sy, factor);
        alpha = Mathf.Lerp(alpha, old.Alpha, factor);
        // When the recorded skew differs by more than 180 degrees from the new one, the
        // original ignores (collapses to the new value) instead of rotating the long way.
        var oldKx = old.Kx;
        while (oldKx > kx + 180f) oldKx = kx;
        while (oldKx < kx - 180f) oldKx = kx;
        var oldKy = old.Ky;
        while (oldKy > ky + 180f) oldKy = ky;
        while (oldKy < ky - 180f) oldKy = ky;
        kx = Mathf.Lerp(kx, oldKx, factor);
        ky = Mathf.Lerp(ky, oldKy, factor);
    }

    private int IndexOfTrack(ReanimTrack track)
    {
        if (_definition is not null)
            for (var i = 0; i < _definition.Tracks.Count; i++)
                if (ReferenceEquals(_definition.Tracks[i], track))
                    return i;
        return -1;
    }

    /// <summary>
    /// r139: conservative current-frame ink AABB in this player's canvas-local space
    /// (OverlayTransform applied), used only to anchor the optional health readout above an
    /// actor. Mirrors the normal DrawTrackOn transform math; misses only hidden/invisible
    /// tracks, so it can over- but never under-approximate the visible silhouette for placement.
    /// Pure presentation query: no RNG, no simulation state, no draw-side effects.
    /// </summary>
    public bool TryGetCurrentInkBoundsLocal(out Rect2 bounds)
    {
        bounds = default;
        if (_definition == null || _animation == null || !Visible || InlineAttached || Opacity <= 0.001f)
            return false;
        var (before, after, fraction) = CurrentPair();
        var minX = float.MaxValue;
        var minY = float.MaxValue;
        var maxX = float.MinValue;
        var maxY = float.MinValue;
        var any = false;
        for (var ti = 0; ti < _definition.Tracks.Count; ti++)
        {
            var track = _definition.Tracks[ti];
            if (HiddenTracks.Contains(track.Name) || track.Frames.Length == 0)
                continue;
            if (before < 0 || after < 0 || before >= track.Frames.Length || after >= track.Frames.Length)
                continue;
            var frameBefore = track.Frames[before];
            var frameAfter = track.Frames[after];
            var f = frameBefore.F;
            if (TruncateDisappearingFrames && frameBefore.F >= 0f && frameAfter.F < 0f && fraction > 0f)
                f = -1f;
            var cel = Mathf.RoundToInt(f);
            if (cel < 0 || string.IsNullOrEmpty(frameBefore.Image))
                continue;
            var sizedInfo = _definition.GetTexture(frameBefore.Image);
            var info = sizedInfo;
            if (TrackImageOverrides.TryGetValue(track.Name, out var overrideSymbol) &&
                _definition.GetTexture(overrideSymbol) is { } overrideInfo)
                info = overrideInfo;
            if (info == null)
                continue;
            var alpha = Mathf.Lerp(frameBefore.A, frameAfter.A, fraction) *
                        EffectiveTintForTrack(track.Name).A * Mathf.Clamp(Opacity, 0f, 1f);
            if (alpha <= 0.01f)
                continue;
            var x = Mathf.Lerp(frameBefore.X, frameAfter.X, fraction) + EffectiveOffsetXForTrack(track.Name);
            var y = Mathf.Lerp(frameBefore.Y, frameAfter.Y, fraction);
            var kx = Mathf.Lerp(frameBefore.Kx, frameAfter.Kx, fraction);
            var ky = Mathf.Lerp(frameBefore.Ky, frameAfter.Ky, fraction);
            var sx = Mathf.Lerp(frameBefore.Sx, frameAfter.Sx, fraction);
            var sy = Mathf.Lerp(frameBefore.Sy, frameAfter.Sy, fraction);
            var rx = -Mathf.DegToRad(kx);
            var ry = -Mathf.DegToRad(ky);
            var xAxis = new Vector2(Mathf.Cos(rx) * sx, -Mathf.Sin(rx) * sx);
            var yAxis = new Vector2(Mathf.Sin(ry) * sy, Mathf.Cos(ry) * sy);
            var inkOrigin = new Vector2(x, y);
            if (sizedInfo is not null && !ReferenceEquals(info, sizedInfo))
                inkOrigin += xAxis * ((sizedInfo.CelWidth - info.CelWidth) * 0.5f) +
                             yAxis * ((sizedInfo.CelHeight - info.CelHeight) * 0.5f);
            var quad = new Transform2D(xAxis, yAxis, inkOrigin);
            var xf = OverlayTransform * quad;
            var w = info.CelWidth;
            var h = info.CelHeight;
            for (var corner = 0; corner < 4; corner++)
            {
                var localPoint = new Vector2((corner & 1) == 0 ? 0f : w, (corner & 2) == 0 ? 0f : h);
                var p = xf * localPoint;
                minX = MathF.Min(minX, p.X);
                minY = MathF.Min(minY, p.Y);
                maxX = MathF.Max(maxX, p.X);
                maxY = MathF.Max(maxY, p.Y);
                any = true;
            }
        }
        if (!any)
            return false;
        bounds = new Rect2(minX, minY, maxX - minX, maxY - minY);
        return true;
    }

    public override void _Draw()
    {
        LastDrawnPartCount = 0;
        if (_definition == null || _animation == null)
            return;
        // r60-layers: an inline-attached reanim never draws itself; the host paints its tracks
        // at the attachment track point through the ordered layer children (or DrawInlineInto).
        if (InlineAttached)
            return;
        // While flash is active the ordered child track layers draw both the normal and
        // the additive copy of each track. The owner itself must not draw an extra normal
        // pass underneath them.
        if (_layersActive && _trackLayers.Count > 0)
        {
            LastDrawnPartCount = GetVisibleTrackNames().Count;
            return;
        }

        TextureFilter = TextureFilterEnum.Linear;
        var drawn = 0;
        for (var group = RenderGroupBase; group <= RenderGroupOverShield; group++)
        {
            for (var trackIndex = 0; trackIndex < _definition.Tracks.Count; trackIndex++)
            {
                if (RenderGroupOf(_definition.Tracks[trackIndex]) != group)
                    continue;
                if (DrawTrackOn(this, trackIndex, additive: false))
                    drawn++;
                drawn += DrawInlineAttachmentsOn(this, trackIndex);
                // r123 single-pass (no additive pass, no clip exemption): particles inline.
                drawn += DrawTrackParticlesOn(this, trackIndex);
            }
        }
        DrawSetTransformMatrix(Transform2D.Identity);
        LastDrawnPartCount = drawn;
    }

    /// <summary>v1.1.10 I,Zombie: one whole-composite silhouette pass of this player into the
    /// shared PlantActor overlay canvas (body + its inline attachments + this player's own
    /// tracks). whiteSilhouette=true for body/head1..3 (FILTER_EFFECT_WHITE); inline
    /// attachments keep their normal texture and are only multiplied by the pass color
    /// (source IZombieSetPlantFilterEffect only touches body+head1/2/3). The pass offset is
    /// the original g->mTransX/Y shift (+4,+4 / +2,+2 / -2,-2).</summary>
    internal int DrawIZombieCompositePass(CanvasItem canvas, Vector2 offset, Color color, bool whiteSilhouette, Transform2D? parentOverlay = null)
    {
        if (_definition == null || _animation == null || !Visible || InlineAttached || !IsVisibleInTree())
            return 0;
        var drawn = 0;
        var hostOverlay = parentOverlay ?? Transform2D.Identity;
        for (var group = RenderGroupBase; group <= RenderGroupOverShield; group++)
        {
            for (var trackIndex = 0; trackIndex < _definition.Tracks.Count; trackIndex++)
            {
                if (RenderGroupOf(_definition.Tracks[trackIndex]) != group)
                    continue;
                if (DrawTrackOn(canvas, trackIndex, additive: false, hostOverlay, false, offset, color, whiteSilhouette))
                    drawn++;
                drawn += DrawInlineIZPassOn(canvas, trackIndex, offset, color, hostOverlay);
            }
        }
        return drawn;
    }

    /// <summary>v1.2.3: additive copy of one whole-composite ghost pass (IZ eaten flash / highlight).
    /// Drawn on the IZPlantOutlineAdditive CanvasItem (CanvasItemMaterial.Add). Body/head1-3 use the
    /// white-filtered silhouette texture (FILTER_EFFECT_WHITE); companion/inline attachments keep
    /// their normal texture. Colour = the player's mExtraAdditiveColor, alpha = imageAlpha * a.
    /// Residual boundary: the port paints the three additive sets after the three silhouette sets
    /// instead of interleaving normal+additive per track inside each pass (see README).</summary>
    internal int DrawIZombieCompositeAdditivePass(CanvasItem canvas, Vector2 offset, bool whiteSilhouette, Transform2D? parentOverlay = null)
    {
        if (_definition == null || _animation == null || !Visible || InlineAttached || !IsVisibleInTree())
            return 0;
        var drawn = 0;
        var hostOverlay = parentOverlay ?? Transform2D.Identity;
        for (var group = RenderGroupBase; group <= RenderGroupOverShield; group++)
        {
            for (var trackIndex = 0; trackIndex < _definition.Tracks.Count; trackIndex++)
            {
                if (RenderGroupOf(_definition.Tracks[trackIndex]) != group)
                    continue;
                if (DrawTrackOn(canvas, trackIndex, additive: true, hostOverlay, false, offset, Colors.White, whiteSilhouette))
                    drawn++;
                drawn += DrawInlineIZAdditivePassOn(canvas, trackIndex, offset, hostOverlay);
            }
        }
        return drawn;
    }

    private int DrawInlineIZAdditivePassOn(CanvasItem canvas, int hostTrackIndex, Vector2 offset, Transform2D hostOverlay)
    {
        var drawn = 0;
        var parentOverlay = hostOverlay * _overlayTransform;
        for (var i = 0; i < _inlineAttachments.Count; i++)
        {
            var attachment = _inlineAttachments[i];
            if (attachment.HostTrackIndex != hostTrackIndex)
                continue;
            drawn += attachment.Player.DrawInlineIZAdditivePassInto(canvas, offset, parentOverlay);
        }
        return drawn;
    }

    private int DrawInlineIZAdditivePassInto(CanvasItem canvas, Vector2 offset, Transform2D hostOverlay)
    {
        if (_definition == null || _animation == null || !Visible)
            return 0;
        var drawn = 0;
        for (var group = RenderGroupBase; group <= RenderGroupOverShield; group++)
        {
            for (var trackIndex = 0; trackIndex < _definition.Tracks.Count; trackIndex++)
            {
                if (RenderGroupOf(_definition.Tracks[trackIndex]) != group)
                    continue;
                if (DrawTrackOn(canvas, trackIndex, additive: true, hostOverlay, false, offset, Colors.White, izWhiteSilhouette: false))
                    drawn++;
                drawn += DrawInlineIZAdditivePassOn(canvas, trackIndex, offset, hostOverlay);
            }
        }
        return drawn;
    }

    private int DrawInlineIZPassOn(CanvasItem canvas, int hostTrackIndex, Vector2 offset, Color color, Transform2D hostOverlay)
    {
        var drawn = 0;
        var parentOverlay = hostOverlay * _overlayTransform;
        for (var i = 0; i < _inlineAttachments.Count; i++)
        {
            var attachment = _inlineAttachments[i];
            if (attachment.HostTrackIndex != hostTrackIndex)
                continue;
            drawn += attachment.Player.DrawInlineIZPassInto(canvas, offset, color, parentOverlay);
        }
        return drawn;
    }

    /// <summary>Inline-attached reanim inside an IZ silhouette pass: its own filter is NONE
    /// (not white), only the pass color multiplies its normal textures.</summary>
    private int DrawInlineIZPassInto(CanvasItem canvas, Vector2 offset, Color color, Transform2D hostOverlay)
    {
        if (_definition == null || _animation == null || !Visible)
            return 0;
        var drawn = 0;
        for (var group = RenderGroupBase; group <= RenderGroupOverShield; group++)
        {
            for (var trackIndex = 0; trackIndex < _definition.Tracks.Count; trackIndex++)
            {
                if (RenderGroupOf(_definition.Tracks[trackIndex]) != group)
                    continue;
                if (DrawTrackOn(canvas, trackIndex, additive: false, hostOverlay, false, offset, color, izWhiteSilhouette: false))
                    drawn++;
                drawn += DrawInlineIZPassOn(canvas, trackIndex, offset, color, hostOverlay);
            }
        }
        return drawn;
    }

    /// <summary>Single-pass host draw: paint inline attachments attached at this track index.</summary>
    private int DrawInlineAttachmentsOn(CanvasItem canvas, int hostTrackIndex, Transform2D? accumulatedHostOverlay = null)
    {
        var drawn = 0;
        // v1.0.16 credits MV: nested attachments (Credits_Main2 -> Credits_Infantry ->
        // Sunflower etc). The child receives the accumulated parent overlay, so grandchild
        // tracks compose hostOverlay * childOverlay * trackMatrix, like Attachment matrices.
        var parentOverlay = (accumulatedHostOverlay ?? Transform2D.Identity) * _overlayTransform;
        for (var i = 0; i < _inlineAttachments.Count; i++)
        {
            var attachment = _inlineAttachments[i];
            if (attachment.HostTrackIndex != hostTrackIndex)
                continue;
            drawn += attachment.Player.DrawInlineInto(canvas, parentOverlay);
        }
        return drawn;
    }

    /// <summary>Draw all visible tracks of this attached reanim directly onto the host canvas.</summary>
    private int DrawInlineInto(CanvasItem canvas, Transform2D hostOverlay)
    {
        if (_definition == null || _animation == null || !Visible)
            return 0;
        var drawn = 0;
        for (var group = RenderGroupBase; group <= RenderGroupOverShield; group++)
        {
            for (var trackIndex = 0; trackIndex < _definition.Tracks.Count; trackIndex++)
            {
                if (RenderGroupOf(_definition.Tracks[trackIndex]) != group)
                    continue;
                if (DrawTrackOn(canvas, trackIndex, additive: false, hostOverlay))
                    drawn++;
                drawn += DrawInlineAttachmentsOn(canvas, trackIndex, hostOverlay);
            }
        }
        return drawn;
    }

    internal int RenderTrackLayer(ReanimTrackLayer layer, int trackIndex, bool additive) =>
        DrawTrackOn(layer, trackIndex, additive, null, layer.Combined) ? 1 : 0;

    internal int RenderCombinedBatchLayer(ReanimTrackLayer layer)
    {
        var drawn = 0;
        var indices = layer.BatchTrackIndices;
        if (indices == null)
            return 0;
        for (var i = 0; i < indices.Count; i++)
            if (DrawTrackOn(layer, indices[i], false, null, layer.Combined))
                drawn++;
        return drawn;
    }

    /// <summary>Draw one track of an inline attachment into the host's ordered leaf layer.
    /// r92: an inline-attached reanim keeps its own Visible flag; hiding the child (probe /
    /// layer-isolation or gameplay visibility) suppresses its contribution inside the host.</summary>
    internal int RenderAttachmentTrackLayer(ReanimTrackLayer layer, int trackIndex, bool additive) =>
        Visible && DrawTrackOn(layer, trackIndex, additive, _inlineHost?.OverlayTransform ?? Transform2D.Identity) ? 1 : 0;

    /// <summary>
    /// Draws one track on the given CanvasItem. Normal: original tint/alpha. Additive:
    /// the same transform/alpha but the flat grey Reanimation::mExtraAdditiveColor on a
    /// CanvasItemMaterial(Add), mirroring DrawTrack's immediate second quad.
    /// </summary>
    private bool DrawTrackOn(CanvasItem canvas, int trackIndex, bool additive, Transform2D? parentOverlay = null, bool combined = false,
        Vector2? izPassOffset = null, Color? izSilhouetteColor = null, bool izWhiteSilhouette = false)
    {
        if (_definition == null || _animation == null)
            return false;
        var track = _definition.Tracks[trackIndex];
        if (HiddenTracks.Contains(track.Name))
            return false;
        var group = RenderGroupOf(track);
        // Original DrawReanim restores body colours for the base and over-shield groups;
        // only the shield group uses its own tint / additive / recoil.
        var tint = EffectiveTintForTrack(track.Name);
        var extraAdditive = EffectiveAdditiveForTrack(track.Name);
        if (!combined && additive && extraAdditive.R <= 0f && extraAdditive.G <= 0f && extraAdditive.B <= 0f)
            return false;

        var (before, after, fraction) = CurrentPair();
        var frameBefore = track.Frames[before];
        var frameAfter = track.Frames[after];
        var f = frameBefore.F;
        if (TruncateDisappearingFrames && frameBefore.F >= 0f && frameAfter.F < 0f && fraction > 0f)
            f = -1f;
        var cel = Mathf.RoundToInt(f);
        var missingCel = cel < 0 || string.IsNullOrEmpty(frameBefore.Image);
        Transform2D keepQuad = default;
        float keepAlpha = 1f;
        if (missingCel)
        {
            // r128 USER-REQUESTED DEVIATION: the original reanim has f=-1/no cel for the ducky
            // track on anim_death/anim_death2. A pool-activated zombie keeps it via the rigid
            // body-anchor overlay (same Sprite alpha/tint/order); every other state returns false.
            if (!TryResolveLandDeathKeepPose(track, before, after, fraction, out var kq, out var keepImage, out var kc, out var ka))
                return false;
            keepQuad = kq; keepAlpha = ka; cel = kc;
            frameBefore = new ReanimFrame { A = ka, Image = keepImage };
        }

        var sizedInfo = _definition.GetTexture(frameBefore.Image);
        var info = sizedInfo;
        if (TrackImageOverrides.TryGetValue(track.Name, out var overrideSymbol) &&
            _definition.GetTexture(overrideSymbol) is { } overrideInfo)
            info = overrideInfo;
        if (info == null)
            return false;
        _definition.EnsureAtlas();

        var alpha = missingCel ? keepAlpha : Mathf.Lerp(frameBefore.A, frameAfter.A, fraction);
        alpha *= tint.A * Mathf.Clamp(Opacity, 0f, 1f);
        Transform2D quad;
        if (missingCel)
        {
            if (alpha <= 0.001f)
                return false;
            cel %= info.Columns;
            if (cel < 0)
                cel += info.Columns;
            quad = keepQuad;
        }
        else
        {
            var x = Mathf.Lerp(frameBefore.X, frameAfter.X, fraction);
            // Zombie::DrawReanim: g->mTransX += recoil only around RENDER_GROUP_SHIELD.
            x += EffectiveOffsetXForTrack(track.Name);
            var y = Mathf.Lerp(frameBefore.Y, frameAfter.Y, fraction);
            var kx = Mathf.Lerp(frameBefore.Kx, frameAfter.Kx, fraction);
            var ky = Mathf.Lerp(frameBefore.Ky, frameAfter.Ky, fraction);
            var sx = Mathf.Lerp(frameBefore.Sx, frameAfter.Sx, fraction);
            var sy = Mathf.Lerp(frameBefore.Sy, frameAfter.Sy, fraction);
            // StartBlend: blend the new clip's pose toward the recorded old transform.
            if (HasActiveBlend)
                TryApplyBlend(trackIndex, cel, ref x, ref y, ref kx, ref ky, ref sx, ref sy, ref alpha);
            if (alpha <= 0.001f)
                return false;

            cel %= info.Columns;
            if (cel < 0)
                cel += info.Columns;

            var rx = -Mathf.DegToRad(kx);
            var ry = -Mathf.DegToRad(ky);
            var xAxis = new Vector2(Mathf.Cos(rx) * sx, -Mathf.Sin(rx) * sx);
            var yAxis = new Vector2(Mathf.Sin(ry) * sy, Mathf.Cos(ry) * sy);
            // Original 0x4723B0 builds Overlay*A*T(halfCel) and 0x512650 draws centred
            // vertices ±halfCel: local q -> A*(q+half) = A*(0..celW,0..celH), so track
            // (x,y) is the image top-left and Rect2(0,0,celW,celH) is the equivalent quad.
            var origin = new Vector2(x, y);
            // R164 v1.0.6 — original SetImageOverride pivot. PvZ-Portable Reanimation::DrawTrack
            // 696-744 reads the half-cel pivot from the ORIGINAL track image (aPivotImage before
            // mImageOverride) and then centres the override quad by its OWN srcRect dimensions
            // (PvzpBltMatrix → BltTransformed startx=-w/2,starty=-h/2). The override top-left is
            // therefore track + A*((origCel − overrideCel)/2). The grossout head is 53x76 over
            // the 53x48 head, so it must rise 14 px; keeping the plain head top-left put it 14px
            // too low, which is the reported grossout misalignment.
            if (sizedInfo is not null && !ReferenceEquals(info, sizedInfo))
                origin += xAxis * ((sizedInfo.CelWidth - info.CelWidth) * 0.5f) +
                          yAxis * ((sizedInfo.CelHeight - info.CelHeight) * 0.5f);
            quad = new Transform2D(xAxis, yAxis, origin);
        }
        if (_trackShakeOffsets.Count > 0 && _trackShakeOffsets.TryGetValue(track.Name, out var shakeOffset) &&
            (shakeOffset.X != 0f || shakeOffset.Y != 0f))
        {
            // Reanimation::DrawTrack applies the track shake as the LAST screen-space translation
            // (after the animated transform and the overlay matrix): translate the final quad origin.
            quad.Origin += shakeOffset;
        }
        var destination = new Rect2(Vector2.Zero, new Vector2(info.CelWidth, info.CelHeight));
        var source = new Rect2(cel * info.CelWidth, 0f, info.CelWidth, info.CelHeight);
        canvas.DrawSetTransformMatrix((parentOverlay ?? Transform2D.Identity) * OverlayTransform * quad);
        var drawTexture = info.AtlasTexture ?? info.Texture;
        if (info.AtlasTexture != null)
        {
            source.Position += new Vector2(info.AtlasOffsetX, info.AtlasOffsetY);
        }
        if (combined)
        {
            // The layer's ShaderMaterial (blend_premul_alpha) folds this track's normal and
            // immediate extra-additive passes into one quad. alpha already contains tint.A;
            // the shader's tint_alpha uniform supplies that factor again.
            var vertexAlpha = tint.A > 0.0001f ? alpha / tint.A : 0f;
            canvas.DrawTextureRectRegion(drawTexture, destination, source, new Color(1f, 1f, 1f, vertexAlpha));
        }
        else
        {
            // v1.1.10 I,Zombie: the three white silhouette passes are no longer interleaved per
            // track/player here (that produced internal outlines between body/head/companion
            // parts). IZombiePlantOutlineLayer is drawn before all normal players and renders
            // the whole composite three times (body + inline attachments + attached heads),
            // exactly like CN_V2 0x42B690 IZombieDrawPlant → body Reanimation::DrawRenderGroup
            // (Reanimation::DrawRenderGroup 859-879 paints attached reanims inline).
            // v1.2.3 I,Zombie eaten/highlight flash: 1051 Reanimation::DrawTrack emits, in EVERY
            // pass of IZombieDrawPlant (including the three FILTER_EFFECT_WHITE ghost passes),
            // the normal quad followed immediately by an additive quad using aImage (already
            // white-filtered) and aExtraAdditiveColor = mExtraAdditiveColor * imageAlpha. The
            // g->SetColor tint is NOT multiplied into the additive colour. The caller paints
            // these on the Add-material IZPlantOutlineAdditive child layer.
            if (additive && izSilhouetteColor is not null)
            {
                var addTex = izWhiteSilhouette ? (GetWhiteOverlayTexture(drawTexture) ?? drawTexture) : drawTexture;
                var addBase = (parentOverlay ?? Transform2D.Identity) * OverlayTransform * quad;
                canvas.DrawSetTransformMatrix(new Transform2D(0f, izPassOffset ?? Vector2.Zero) * addBase);
                canvas.DrawTextureRectRegion(addTex, destination, source,
                    new Color(extraAdditive.R, extraAdditive.G, extraAdditive.B, alpha * extraAdditive.A));
                canvas.DrawSetTransformMatrix(Transform2D.Identity);
                return true;
            }
            if (!additive && izSilhouetteColor is { } silhouetteColor)
            {
                var silTex = izWhiteSilhouette ? (GetWhiteOverlayTexture(drawTexture) ?? drawTexture) : drawTexture;
                var baseMatrix = (parentOverlay ?? Transform2D.Identity) * OverlayTransform * quad;
                canvas.DrawSetTransformMatrix(new Transform2D(0f, izPassOffset ?? Vector2.Zero) * baseMatrix);
                var silColor = izWhiteSilhouette
                    ? new Color(silhouetteColor.R, silhouetteColor.G, silhouetteColor.B, alpha)
                    : new Color(silhouetteColor.R * tint.R, silhouetteColor.G * tint.G, silhouetteColor.B * tint.B, alpha * tint.A);
                canvas.DrawTextureRectRegion(silTex, destination, source, silColor);
                return true;
            }
            var color = additive
                ? new Color(extraAdditive.R, extraAdditive.G, extraAdditive.B,
                    alpha * extraAdditive.A)
                : new Color(tint.R, tint.G, tint.B, alpha);
            canvas.DrawTextureRectRegion(drawTexture, destination, source, color);
            // v1.0.8 TOW: original DrawTrack paints the FilterEffect WHITE copy immediately after
            // the track's normal quad (Reanimator.cpp:758-762) with mExtraOverlayColor alpha.
            if (!additive && ExtraOverlayEnabled && ExtraOverlayColor.A > 0.0001f)
            {
                var whiteOverlay = GetWhiteOverlayTexture(drawTexture);
                if (whiteOverlay != null)
                {
                    canvas.DrawTextureRectRegion(whiteOverlay, destination, source,
                        new Color(1f, 1f, 1f, alpha * ExtraOverlayColor.A));
                }
            }
        }
        canvas.DrawSetTransformMatrix(Transform2D.Identity);
        return true;
    }

    private (int Before, int After, float Fraction) CurrentPair()
    {
        if (_animation == null)
            return (0, 0, 0f);
        var count = EffectiveFrameCount;
        if (count <= 0)
            return (_animation.StartFrame, _animation.StartFrame, 0f);
        var local = Mathf.Clamp(_cursor, 0f, count - 0.0001f);
        var offset = Mathf.Min((int)Mathf.Floor(local), count - 1);
        var fraction = Mathf.Clamp(local - offset, 0f, 1f);
        // Original GetFrameTime: mFrameStart..mFrameStart+mFrameCount-1 (mFrameCount may be
        // overridden), with the last frame clamped to itself. Never walk past the timeline.
        var last = Mathf.Min(_animation.StartFrame + count - 1,
            _definition == null ? _animation.EndFrame : _definition.TimelineFrames - 1);
        var before = Mathf.Min(_animation.StartFrame + offset, last);
        var after = Mathf.Min(before + 1, last);
        return (before, after, fraction);
    }

    /// <summary>Build the PvZ transform matrix. Public so attach-point users can share it.</summary>
    public static Transform2D BuildMatrix(float x, float y, float kx, float ky, float sx, float sy)
    {
        var rx = -Mathf.DegToRad(kx);
        var ry = -Mathf.DegToRad(ky);
        var xAxis = new Vector2(Mathf.Cos(rx) * sx, -Mathf.Sin(rx) * sx);
        var yAxis = new Vector2(Mathf.Sin(ry) * sy, Mathf.Cos(ry) * sy);
        return new Transform2D(xAxis, yAxis, new Vector2(x, y));
    }
}

/// <summary>
/// One track pass inside ReanimPlayer's inline additive drawing. Layers are siblings in
/// exact Reanimation::DrawTrack order (normal, additive for each track), so an additive
/// copy is still occluded by every later normal track exactly like the original.
/// </summary>
internal partial class ReanimTrackLayer : Node2D
{
    public ReanimPlayer OwnerPlayer = null!;
    public ReanimPlayer? AttachmentPlayer;
    public int TrackIndex;
    public bool AdditivePass;
    public bool Combined;
    public List<int>? BatchTrackIndices;
    public int BatchGroup;
    /// <summary>r123: index into ReanimPlayer.TrackParticles when this leaf draws an attached particle system (not a reanim track).</summary>
    public int ParticleAttachmentIndex = -1;

    public override void _Process(double delta)
    {
        _ = delta;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (BatchTrackIndices != null)
            OwnerPlayer?.RenderCombinedBatchLayer(this);
        else if (AttachmentPlayer != null)
            AttachmentPlayer.RenderAttachmentTrackLayer(this, TrackIndex, AdditivePass);
        else if (ParticleAttachmentIndex >= 0)
            OwnerPlayer?.RenderTrackParticleLayer(this, TrackIndex, ParticleAttachmentIndex, AdditivePass);
        else
            OwnerPlayer?.RenderTrackLayer(this, TrackIndex, AdditivePass);
    }
}
