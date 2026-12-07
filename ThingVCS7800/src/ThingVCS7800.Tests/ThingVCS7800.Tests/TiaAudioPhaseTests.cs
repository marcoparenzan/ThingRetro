using ThingVCS;

namespace ThingVCS7800.Tests;

public class TiaAudioPhaseTests
{
    static void Tick(TiaAudio chip,int count){for(int i=0;i<count;i++)chip.Tick();}
    [Fact]
    public void DividerAndOutputHaveSeparateEdgesAndNonuniformSpacing()
    {
        var chip=new TiaAudio();chip.WriteRegister(0x15,4);chip.WriteRegister(0x19,15);
        var divider=new List<int>();var output=new List<int>();
        for(int clock=1;clock<=912;clock++)
        {
            long before0=chip.DividerClocks,before1=chip.AudioClocks;chip.Tick();
            if(before0!=chip.DividerClocks)divider.Add(clock);
            if(before1!=chip.AudioClocks)output.Add(clock);
        }
        Assert.Equal(new[]{20,164,476,620},divider);Assert.Equal(new[]{76,300,532,756},output);
        Assert.Equal(0,chip.MasterPosition);Assert.Equal(912,chip.MasterClocks);
    }
    [Fact]
    public void AudfAfterDividerDoesNotCancelPendingOutput()
    {
        var chip=new TiaAudio();chip.WriteRegister(0x15,4);chip.WriteRegister(0x19,15);
        Tick(chip,20);Assert.Equal(0,chip.AudioLevel);
        chip.WriteRegister(0x17,31);Tick(chip,55);Assert.Equal(0,chip.AudioLevel);
        Tick(chip,1);Assert.Equal(.5,chip.AudioLevel);
        Tick(chip,224);Assert.Equal(.5,chip.AudioLevel);
    }
    [Theory]
    [InlineData(0,0)][InlineData(75,0)][InlineData(76,1)][InlineData(299,1)][InlineData(300,2)][InlineData(456,2)][InlineData(532,3)]
    public void DiagnosticCountUsesRealEdges(int clocks,int expected)
    {
        var chip=new TiaAudio();Tick(chip,clocks);
        Assert.Equal(expected,chip.AudioClocks);Assert.Equal(expected,TiaAudio.ExpectedAudioClocks(clocks));
    }
    [Fact]
    public void ResetClearsPendingDividerAndPhaseCounters()
    {
        var chip=new TiaAudio();chip.WriteRegister(0x15,4);chip.WriteRegister(0x19,15);Tick(chip,20);chip.Reset();Tick(chip,76);
        Assert.Equal(0,chip.AudioLevel);Assert.Equal(1,chip.AudioClocks);Assert.Equal(76,chip.MasterClocks);
    }
}
