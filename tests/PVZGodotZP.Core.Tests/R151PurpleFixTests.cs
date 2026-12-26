using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>R151 independent-review corrections: normalized animation events, exact
/// FilterEffect HSL, CobBig data/shadow, card layout, atlas columns, Catapult reaction,
/// real zombie-rect geometry/Boss/high-ground parity, evidence hygiene.</summary>
public class R151PurpleFixTests
{
    private static readonly ActorCatalog Cat=ActorCatalog.LoadEmbedded();
    private static readonly GameData Data=GameDataLoader.LoadEmbedded();

    [Fact]
    public void TimedEvents_UseNormalizedAnimProgress_SourceTicks104_129_63_169_96()
    {
        Assert.Equal(104,ReanimTimedEvent.FirstTick(31,12f,.4f));
        Assert.Equal(63,ReanimTimedEvent.FirstTick(15,12f,.5f));
        Assert.Equal(169,ReanimTimedEvent.FirstTick(42,12f,.48f));
        Assert.Equal(96,ReanimTimedEvent.FirstTick(31,26f,.8f));
        Assert.True(ReanimTimedEvent.AnimationTime(31,12f,129)<.5f);
        Assert.True(ReanimTimedEvent.AnimationTime(31,12f,130)>=.5f);
        var g=Cat.Get("P_46").FindComponent("goldMagnet")!;
        Assert.Equal(.4f,g.GetFloat("timedEventProgress",0)); Assert.Equal(.5f,g.GetFloat("aboutToSuckProgress",0)); Assert.False(g.TryGet("timedEventTicks",out _));
        var c=Cat.Get("P_48").FindComponent("cobCannon")!; Assert.Equal(.5f,c.GetFloat("chargeCueProgress",0)); Assert.Equal(.48f,c.GetFloat("launchCueProgress",0)); Assert.False(c.TryGet("chargeCueTicks",out _)); Assert.False(c.TryGet("launchCueTicks",out _));
        var i=Cat.Get("P_49").FindComponent("imitater")!; Assert.Equal(.8f,i.GetFloat("timedEventProgress",0)); Assert.False(i.TryGet("timedEventTicks",out _));
    }
    [Fact]
    public void FilterEffectLumSat_ExactSourceHSL_NotLuminanceBlend()
    {
        Assert.Equal((byte)177,FilterEffectLumSat.WashOut(1,210,21,1.8f,.2f).r);
        Assert.Equal((byte)202,FilterEffectLumSat.WashOut(1,210,21,1.8f,.2f).g);
        Assert.Equal((byte)179,FilterEffectLumSat.WashOut(1,210,21,1.8f,.2f).b);
        Assert.Equal((byte)88,FilterEffectLumSat.WashOut(1,210,21,1.2f,.3f).r);
        Assert.Equal((byte)164,FilterEffectLumSat.WashOut(1,210,21,1.2f,.3f).g);
        Assert.Equal((byte)96,FilterEffectLumSat.WashOut(1,210,21,1.2f,.3f).b);
        Assert.Equal((byte)255,FilterEffectLumSat.WashOut(255,255,255,1.8f,.2f).g);
        var rgba=new byte[]{1,210,21,77};FilterEffectLumSat.ApplyWashedOut(rgba);Assert.Equal((byte)77,rgba[3]);Assert.Equal((byte)177,rgba[0]);
    }
    [Fact]
    public void DataCorrections_CobBigScaleShadow_Cards_AtlasColumns_Z23Reaction_NoStaleEvidence()
    {
        var p=Cat.GetProjectile("COBBIG");Assert.Equal(.9f,p.DrawScale);Assert.Equal(57f,p.LobbedShadowOffsetX);Assert.Equal(0f,p.LobbedShadowOffsetY);Assert.Equal(1f,p.LobbedShadowScale);Assert.Equal(3f,p.LobbedShadowStretch);
        var cards=CardCatalog.LoadEmbedded(Data);
        // R152-V1: real wide cache (160/200) + relative=.absolute/.5 and effective anchors.
        Assert.True(cards.TryGet("MELON_PULT",out var melon));Assert.Equal(.70f,melon.ActorArtScaleX);Assert.Equal(.70f,melon.ActorArtScaleY);Assert.Equal(6f,melon.ActorArtOffsetX);Assert.Equal(10f,melon.ActorArtOffsetY);Assert.Equal(160,melon.ActorArtCacheWidth);Assert.Equal(120,melon.ActorArtCacheHeight);Assert.Equal(40f,melon.ActorArtCacheOriginX);Assert.Equal(20f,melon.ActorArtCacheOriginY);
        Assert.True(cards.TryGet("WINTER_MELON",out var winter));Assert.Equal(.70f,winter.ActorArtScaleX);Assert.Equal(.70f,winter.ActorArtScaleY);Assert.Equal(6f,winter.ActorArtOffsetX);Assert.Equal(10f,winter.ActorArtOffsetY);Assert.Equal(160,winter.ActorArtCacheWidth);Assert.Equal(40f,winter.ActorArtCacheOriginX);
        Assert.True(cards.TryGet("COB_CANNON",out var cob));Assert.Equal(.52f,cob.ActorArtScaleX);Assert.Equal(.52f,cob.ActorArtScaleY);Assert.Equal(1f,cob.ActorArtOffsetX);Assert.Equal(13f,cob.ActorArtOffsetY);Assert.Equal(200,cob.ActorArtCacheWidth);Assert.Equal(120,cob.ActorArtCacheHeight);Assert.Equal(20f,cob.ActorArtCacheOriginX);
        // Equivalent source screen frame widths: wideW * absoluteScale (160*.35=56,200*.26=52).
        Assert.Equal(56f,60f*melon.ActorArtScaleX*melon.ActorArtCacheWidth/120f);Assert.Equal(52f,60f*cob.ActorArtScaleX*cob.ActorArtCacheWidth/120f);
        var pc=ParticleCatalog.Default;
        Assert.Equal(9,pc.Images["IMAGE_WINTERMELON_PARTICLES"].Columns);Assert.Equal(5,pc.Images["IMAGE_COBCANNON_POPCORN"].Columns);Assert.Equal(2,pc.Images["IMAGE_IMITATERCLOUDS"].Columns);Assert.Equal(8,pc.Images["IMAGE_IMITATERPUFFS"].Columns);Assert.Equal(1,pc.Images["IMAGE_BLASTMARK"].Columns);Assert.Equal(1,pc.Images["IMAGE_PUFFSHROOM_PUFF1"].Columns);
        foreach(var zid in new[]{"Z_13","Z_23"}){var r=Cat.Get(zid).SpikeReaction;Assert.NotNull(r);Assert.Equal(1800,r!.Damage);Assert.True(r.DestroysPlant);}
        foreach(var zid in new[]{"Z_13","Z_23","Z_24"}){var z=Cat.Get(zid);Assert.NotNull(z.Melee);Assert.True(z.Melee!.BodyHeight>115f);}
        Assert.Equal(140f,Cat.Get("Z_13").Melee!.BodyHeight);Assert.Equal(140f,Cat.Get("Z_23").Melee!.BodyHeight);Assert.Equal(154f,Cat.Get("Z_24").Melee!.BodyHeight);
        // R152 F-09 data: Boss430, Bungee94, Redeye shares Garg154; Boss source zero attackWidth.
        Assert.Equal(94f,Cat.Get("Z_21").Melee!.BodyHeight);Assert.Equal(430f,Cat.Get("Z_26").Melee!.BodyHeight);Assert.Equal(80f,Cat.Get("Z_26").Melee!.BodyTop);Assert.Equal(700f,Cat.Get("Z_26").Melee!.BodyLeft);Assert.Equal(90f,Cat.Get("Z_26").Melee!.BodyWidth);Assert.Equal(0f,Cat.Get("Z_26").Melee!.AttackWidth);Assert.Equal(154f,Cat.Get("Z_33").Melee!.BodyHeight);Assert.Equal(-17f,Cat.Get("Z_33").Melee!.BodyLeft);Assert.Equal(38f,Cat.Get("Z_24").Melee!.BodyTop*-1f);
        var p41=Cat.Get("P_41");Assert.Equal("",p41.Reanim!.Walk);Assert.Equal("",p41.Reanim.Eat);Assert.Equal("",p41.Reanim.Death);
        foreach(var id in new[]{"P_41","P_42","P_43","P_44","P_45","P_46","P_47","P_48","P_49"})
        {
            var json=System.Text.Json.JsonSerializer.Serialize(Cat.Get(id));
            using var doc=System.Text.Json.JsonDocument.Parse(json);
            var allEvidence=new List<string>();
            void Walk(System.Text.Json.JsonElement el){if(el.ValueKind==System.Text.Json.JsonValueKind.Object){foreach(var pr in el.EnumerateObject()){if(string.Equals(pr.Name,"evidence",StringComparison.OrdinalIgnoreCase)&&pr.Value.ValueKind==System.Text.Json.JsonValueKind.String)allEvidence.Add(pr.Value.GetString()!);else Walk(pr.Value);}}else if(el.ValueKind==System.Text.Json.JsonValueKind.Array){foreach(var it in el.EnumerateArray())Walk(it);}}
            Walk(doc.RootElement);Assert.NotEmpty(allEvidence);
            foreach(var ev in allEvidence){Assert.DoesNotContain("pending",ev,StringComparison.OrdinalIgnoreCase);Assert.DoesNotContain("dataOnly",ev,StringComparison.OrdinalIgnoreCase);Assert.DoesNotContain("not yet implemented",ev,StringComparison.OrdinalIgnoreCase);Assert.DoesNotContain("bodyless",ev,StringComparison.OrdinalIgnoreCase);}
        }
        Assert.Contains("launchRate2500",Cat.Get("P_42").Evidence);Assert.DoesNotContain("1500",Cat.Get("P_42").Evidence);
        Assert.Contains("anim_shooting16f@30",Cat.Get("P_44").Evidence);Assert.DoesNotContain("anim_shooting30f",Cat.Get("P_44").Evidence);
        Assert.DoesNotContain("fps12",Cat.Get("P_49").Reanim!.Evidence);Assert.Contains("fps=48",Cat.Get("P_49").Reanim!.Evidence);
        Assert.DoesNotContain("DataOnly",Cat.Get("P_43").PlantSleep!.Evidence);Assert.Contains("implemented",Cat.Get("P_43").PlantSleep!.Evidence);
    }
    [Fact]
    public void ZombieRect_RealHeightTop_And_GloomBossHighGroundParity()
    {
        var garg=Cat.Get("Z_24");var body=ZombieBodySpan.From(garg);var melee=garg.Melee!;
        var cx=100f+melee.BodyLeft+melee.BodyWidth/2f;
        Assert.True(ExplosionGeometry.OverlapsZombieBody(cx,80f,1f,100f,100f,body,0f,melee.BodyTop,melee.BodyHeight));
        Assert.False(ExplosionGeometry.OverlapsZombieBody(cx,80f,1f,100f,100f,body,0f)); // old fixed top/height115 misses Garg upper body
        var spec=new GloomAreaDamageSpec(1,2,0,0,500,500,20);
        Assert.False(GloomAreaDamageFilter.Hits(in spec,200,200,4,body,0,melee.BodyTop,melee.BodyHeight));
        Assert.True(GloomAreaDamageFilter.Hits(in spec,200,200,4,body,0,melee.BodyTop,melee.BodyHeight,isBoss:true));
        Assert.False(GloomAreaDamageFilter.Hits(in spec,200,200,2,body,0,melee.BodyTop,melee.BodyHeight,isBoss:false,sourceOnHighGround:false,zombieOnHighGround:true));
        Assert.True(GloomAreaDamageFilter.Hits(in spec,200,200,2,body,0,melee.BodyTop,melee.BodyHeight,isBoss:false,sourceOnHighGround:true,zombieOnHighGround:true));
        // R152 F-09 residuals: Cattail homing strict vertical containment and Winter splash rect
        // must consume live BodyHeight, not fixed115. Garg top=Y-altitude+bodyTop=-?; choose a
        // point/slab only inside height154 and outside old115 to prove behavior.
        var spike=new HomingSpikeProjectile(99,Cat.GetProjectile("CATTAIL_SPIKE"),100,212f,2,2f,20,250f,false,(DamageRangeFlags)11,77,TerrainKind.Day,6);
        Assert.True(spike.OverlapsLockedTarget(100,100,0,melee.BodyTop,body,melee.BodyHeight));
        Assert.False(spike.OverlapsLockedTarget(100,100,0,melee.BodyTop,body)); // old fixed115 misses upper Garg rect
        // Winter splash rect uses snapshot.BodyHeight in the main Level assembly; it is
        // validated by the real-window/Core geometry path rather than this Core-only test.
    }
}
