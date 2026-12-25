using System;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using Xunit;

namespace PVZGodotZP.Core.Tests;

public class W5M10R137Tests
{
    private sealed class M10Host : NullActorHost
    {
        public M10Host(uint seed) : base(seed) { Terrain = TerrainKind.Roof; }
        public override long SpawnSummonedZombie(ActorInstance leader, string actorId, int row, float x, int slot) => 0;
    }
    [Fact]
    public void Level510_FinalBoss_Data_Background6Night_Conveyor6_SilverSunflower_ReplayCredits()
    {
        var data = GameDataLoader.LoadEmbedded(); var l = data.GetLevel(50).Definition;
        Assert.Equal("5-10", l.Id); Assert.Equal(50, l.Index); Assert.Equal(3, l.SchemaVersion); Assert.True(l.Capabilities?.LevelScene == true);
        Assert.True(LevelSceneRoute.IsImplemented(l, data)); Assert.Equal(50, data.Levels.Count(x => LevelSceneRoute.IsImplemented(x.Definition, data)));
        Assert.Equal("BACKGROUND_6_BOSS", l.Background!.Id); Assert.True(l.Background.Night); Assert.Equal("background6.jpg", l.Background.Texture);
        Assert.True(l.Boss!.Enabled); Assert.True(l.Boss.SuppressNormalWaves); Assert.Equal("Z_26", l.Boss.ZombieActorId); Assert.Equal(3, l.Boss.FirstClearDiamonds);
        Assert.Equal("conveyor", l.SeedBank.Mode); Assert.Equal(6, l.SeedBank.Capacity); Assert.Equal("weighted_pool", l.ConveyorMode); Assert.True(l.Conveyor!.Enabled && l.Conveyor.Free);
        Assert.Equal(6, l.Conveyor.SlotCapacity); Assert.Equal(1000, l.Conveyor.StartCountdownTicks); Assert.Equal(0.875, l.Conveyor.SpeedMultiplier);
        Assert.Equal(new[]{"CABBAGE_PULT","JALAPENO","CABBAGE_PULT","ICE_SHROOM"}, l.Conveyor.InitialCards.ToArray());
        Assert.Equal(new[]{"FLOWER_POT","MELON_PULT","JALAPENO","CABBAGE_PULT","KERNEL_PULT","ICE_SHROOM"}, l.Conveyor.Pool.Select(p=>p.CardId).ToArray());
        Assert.Equal(new[]{55,10,12,10,5,8}, l.Conveyor.Pool.Select(p=>p.Weight).ToArray());
        Assert.Equal(1, l.Conveyor.Pool[0].CountWeightRamp!.EndWeight); Assert.Equal(3, l.Conveyor.CrowdWeightRule!.MinCountFor5); Assert.Equal(4, l.Conveyor.CrowdWeightRule.MinCountFor1);
        Assert.Equal("trophy", l.Reward!.EffectiveKind); Assert.Equal("SILVER_SUNFLOWER_TROPHY", l.Reward.AwardNameKey); Assert.Equal("WIN_MESSAGE1", l.Reward.AwardTitleKey); Assert.Equal("WIN_MESSAGE2", l.Reward.AwardDescriptionKey); Assert.Equal("Sunflower_trophy.png", l.Reward.AwardArt);
        Assert.Equal("note", l.Boss.ReplayReward!.EffectiveKind); Assert.Equal("credits", l.Boss.ReplayReward.NoteId); Assert.Equal("Credits_ZombieNote.png", l.Boss.ReplayReward.NoteTextTexture); Assert.Equal("background6.jpg", l.Boss.ReplayReward.NoteBackgroundTexture);
        Assert.Equal("", l.NextLevel); Assert.True(l.Completion!.FinishesAdventure);
    }
    [Fact]
    public void Zomboss_Z26_Implemented_40000HP_BossComponent_EnterIdle_ThresholdMode1Mode2_Defeated()
    {
        var cat = ActorCatalog.LoadEmbedded(); var d=cat.Get("Z_26"); Assert.Equal(ActorImplementationStatus.Implemented,d.Status); Assert.Equal(40000,d.Health); Assert.True(d.HasComponent("boss")); Assert.Equal("Zombie_boss",d.Reanim!.Body);
        var host=new M10Host(0x13701u); var b=ActorSimulation.Spawn(cat,d,0x137A,700f,100f,2,2,true,host); host.Zombies.Add(b); var c=b.GetComponent<BossComponent>()!;
        Assert.Equal(BossComponent.Enter,b.State); Assert.Equal(40000,b.Health); Assert.Equal(0,c.BossMode); Assert.Equal(500,c.SummonCounter); Assert.Equal(5000,c.HeadCounter);
        for(var i=0;i<170;i++)ActorSimulation.Step(b,host); Assert.Equal(BossComponent.Idle,b.State);
        b.ApplyDamage(9000); Assert.Equal(31000,b.Health);
        var g=0; while(c.BossMode!=1&&g++<500)ActorSimulation.Step(b,host); Assert.Equal(1,c.BossMode); Assert.Equal(BossComponent.BungeesEnter,b.State);
        for(var i=0;i<800;i++)ActorSimulation.Step(b,host);
        b.ApplyDamage(12000); Assert.Equal(19000,b.Health); g=0; while(c.BossMode!=2&&g++<1200)ActorSimulation.Step(b,host); Assert.Equal(2,c.BossMode); Assert.Equal(BossComponent.DropRv,b.State);
        b.ApplyDamage(30000); Assert.Equal(1,b.Health); g=0; while(b.State!=BossComponent.Defeated&&g++<2000)ActorSimulation.Step(b,host); Assert.Equal(BossComponent.Defeated,b.State); Assert.True(host.BossWasDefeated); Assert.False(b.ApplyDamage(999));
    }
}
