using System.Linq;
using PVZGodotZP.Actors;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>R150 gap close: five source-decoded particle systems merged verbatim; official
/// FOLEY_COB_LAUNCH row76 registered with coblaunch.ogg and pitch10.</summary>
public class R150GapCloseTests
{
    [Theory]
    [InlineData("gloomcloud","GloomCloud",8,"compiled/particles/GloomCloud.xml.compiled")]
    [InlineData("wintermelonimpact","WinterMelonImpact",1,"compiled/particles/WinterMelonImpact.xml.compiled")]
    [InlineData("blastmark","BlastMark",1,"compiled/particles/BlastMark.xml.compiled")]
    [InlineData("popcorn_splash","PopcornSplash",1,"compiled/particles/PopcornSplash.xml.compiled")]
    [InlineData("imitater_morph","ImitaterMorph",2,"compiled/particles/ImitaterMorph.xml.compiled")]
    public void R150_NewParticleSystems_AreMergedVerbatim_WithResolvableImages(string name,string source,int emitters,string sourceEntry)
    {
        var cat=ParticleCatalog.Default;
        Assert.True(cat.Systems.TryGetValue(name,out var s),name);
        Assert.Equal(source,s!.SourceName); Assert.Equal(emitters,s.Emitters.Count); Assert.Equal(emitters,s.EmitterCount);
        Assert.Equal(sourceEntry,s.SourceEntry); Assert.False(string.IsNullOrEmpty(s.SourceEntrySha256));
        Assert.All(s.Emitters,e=> { Assert.Contains(e.Image,cat.Images.Keys); Assert.False(string.IsNullOrWhiteSpace(cat.Images[e.Image].File)); });
    }
    [Fact]
    public void R150_CobLaunch_IsRegisteredPitch10SingleRealSample()
    {
        Assert.True(FoleyCueTable.TryGet("cob_launch",out var spec));
        Assert.Equal(76,spec!.FoleyType); Assert.Equal(10f,spec.PitchRange); Assert.Equal(new[]{"coblaunch.ogg"},spec.Candidates); Assert.Equal(0,spec.VariantCount-1);
        Assert.Equal(76,FoleyCueTable.CobLaunch);
    }
}
