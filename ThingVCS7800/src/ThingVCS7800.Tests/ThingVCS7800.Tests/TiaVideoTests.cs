using ThingVCS;
using ThingVCS7800.A7800;
namespace ThingVCS7800.Tests;

public class TiaVideoTests
{
    static void FirstRow(TiaVideo chip){for(int i=0;i<41*228;i++)chip.Tick();}
    [Theory][InlineData(false)][InlineData(true)]
    public void PlayfieldOrderAndReflection(bool reflect)
    {
        var chip=new TiaVideo();chip.Write(9,0x22);chip.Write(8,0x86);chip.Write(0x0d,0x10);chip.Write(0x0a,reflect?(byte)1:(byte)0);FirstRow(chip);
        Assert.Equal(0x86,chip.Framebuffer.Span[0]);Assert.Equal(0x22,chip.Framebuffer.Span[4]);
        Assert.Equal(reflect?0x22:0x86,chip.Framebuffer.Span[80]);Assert.Equal(reflect?0x86:0x22,chip.Framebuffer.Span[159]);
    }
    [Fact]
    public void CollisionLatchesAreIndependentOfPriorityAndClearExplicitly()
    {
        var chip=new TiaVideo();chip.Write(6,0x36);chip.Write(8,0xce);chip.Write(0x0d,0x10);
        chip.Write(0x1b,0x80);chip.Write(0x1c,0x80);chip.Write(0x1d,2);chip.Write(0x1e,2);chip.Write(0x1f,2);chip.Write(0x0a,4);
        FirstRow(chip);Assert.Equal(0xff,chip.ReadCollision(0,0x3f));Assert.Equal(0xff,chip.ReadCollision(7,0x3f));Assert.Equal(0xce,chip.Framebuffer.Span[0]);
        chip.Write(0x2c,0);Assert.Equal(0x3f,chip.ReadCollision(7,0x3f));
    }
    [Fact]
    public void WsyncBlocksCpuReadsUntilNextLineButAudioContinues()
    {
        var host=new DevelopmentComputer();var rom=new byte[4096];
        byte[] code=[0xe6,0x80,0xa9,0,0x85,2,0x4c,0,0xf0];code.CopyTo(rom,0);rom[0xffd]=0xf0;host.Insert2600(rom);
        for(int i=0;i<200;i++)host.Board.Tick();
        Assert.InRange(host.Board.Read(0x80),2,4);
        var chip=Assert.IsType<TiaInputs>(host.Board.TiaInputSocket.Chip);
        Assert.Equal(host.Board.MasterClocks,chip.Audio.MasterClocks);Assert.Equal(host.Board.MasterClocks/2/228,chip.Video.Scanline);
        Assert.Equal(0,host.Board.MariaSocket.Chip!.Frames);
    }
    [Fact]
    public void SyntheticKernelDrivesCommonMonitorAndRespondsToJoystick()
    {
        var host=new DevelopmentComputer();using var monitor=new ThingRetroEmu.Video.BufferedMonitor();
        using var cable=new ThingRetroEmu.Video.MonitorCable(host.Board.Video,monitor);
        var joystick=new ThingRetroEmu.Ports.Joystick();host.Board.ControlPort1.Plug(joystick);
        host.Insert2600(DevelopmentRoms.Vcs2600Test());var tia=Assert.IsType<TiaInputs>(host.Board.TiaInputSocket.Chip);
        void Frames(int count)
        {
            long target=tia.Frames+count;int budget=100000;
            while(tia.Frames<target&&budget-->0)host.Board.Tick();Assert.True(budget>0);
        }
        Frames(3);Assert.Equal(160,monitor.Width);Assert.Equal(192,monitor.Height);
        Assert.Contains((byte)0xf6,tia.Video.Framebuffer.ToArray());
        joystick.Up=true;Frames(2);Assert.Contains((byte)0xe6,tia.Video.Framebuffer.ToArray());
        Assert.Equal(0,host.Board.MariaSocket.Chip!.Frames);
    }
    [Fact]
    public void VblankSuppressesPixelsAndFrameWatchdogIsBounded()
    {
        var chip=new TiaVideo();chip.Write(9,0x36);chip.Write(1,2);FirstRow(chip);Assert.Equal(0,chip.Framebuffer.Span[0]);
        chip.Reset();for(int i=0;i<262*228;i++)chip.Tick();Assert.Equal(1,chip.Frames);Assert.Equal(0,chip.Scanline);
    }
    [Theory][InlineData(Vcs2600Mapper.F8,2,0x1ff8)][InlineData(Vcs2600Mapper.F6,4,0x1ff6)][InlineData(Vcs2600Mapper.F4,8,0x1ff4)]
    public void HotspotReadWriteAndReset(Vcs2600Mapper mapper,int banks,int hotspot)
    {
        byte[] data=Enumerable.Range(0,banks).SelectMany(b=>Enumerable.Repeat((byte)b,4096)).ToArray();
        var cartridge=new Vcs2600BankedCartridge(data,mapper);Assert.Equal(banks-1,cartridge.Read(0x1000));
        for(int bank=0;bank<banks;bank++){Assert.Equal(bank,cartridge.Read((ushort)(hotspot+bank)));Assert.Equal(bank,cartridge.Read(0x1000));}
        cartridge.Write((ushort)hotspot,0);Assert.Equal(0,cartridge.SelectedBank);cartridge.Reset();Assert.Equal(banks-1,cartridge.SelectedBank);
    }
}
