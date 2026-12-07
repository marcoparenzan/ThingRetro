using ThingRetroEmu.Video;
namespace ThingVCS;

public interface ITiaVideoPinout : IVideoSource
{
    bool WaitSync { get; }
    long Frames { get; }
    byte ReadVideoRegister(int register,byte openBus);
    void TickVideo(); // One color clock (two board master clocks).
    void ConfigureVideo(VideoSystem system);
}

/// <summary>Functional TIA raster. Object reset/HMOVE phases and analogue palette are not cycle-exact.</summary>
public sealed class TiaVideo : IVideoSource
{
    readonly byte[] registers=new byte[64], collisions=new byte[8];
    readonly int[] positions=new int[5];
    byte delayed0,delayed1,delayedBall;
    byte[] pixels=new byte[160*192];
    int lines=262,height=192,firstLine=40;
    public int Dot {get;private set;}
    public int Scanline {get;private set;}
    public long Frames {get;private set;}
    public bool WaitSync {get;private set;}
    public ReadOnlyMemory<byte> Framebuffer=>pixels;
    public VideoMode Mode=>new(160,height,lines==262?60:50);
    public void Configure(VideoSystem system)
    {
        int next=system==VideoSystem.Pal?312:262;
        if(next==lines)return;lines=next;height=next==312?228:192;firstLine=next==312?48:40;pixels=new byte[160*height];Reset();
    }
    public void Reset(){Array.Clear(registers);Array.Clear(collisions);Array.Clear(positions);Array.Clear(pixels);Dot=Scanline=0;Frames=0;WaitSync=false;delayed0=delayed1=delayedBall=0;}
    public byte ReadCollision(int index,byte openBus)=>(byte)((openBus&((index&7)==6?0x7f:0x3f))|collisions[index&7]);
    public void Write(int index,byte value)
    {
        index&=63;byte old=registers[index];
        if(index==0 && (old&2)!=0 && (value&2)==0 && Scanline>0){Frames++;Scanline=0;} // frame boundary at VSYNC release
        if(index==2)WaitSync=true;
        if(index==3)Dot=0;
        if(index is >=0x10 and <=0x14)positions[index-0x10]=Wrap(Dot<68?3:Dot-68+5);
        if(index==0x1b)delayed1=registers[0x1c];
        if(index==0x1c){delayed0=registers[0x1b];delayedBall=registers[0x1f];}
        if(index==0x2a)for(int i=0;i<5;i++){int motion=registers[0x20+i]>>4;positions[i]=Wrap(positions[i]-(motion>=8?motion-16:motion));}
        if(index==0x2b)Array.Clear(registers,0x20,5);
        if(index==0x2c)Array.Clear(collisions);
        registers[index]=value;
    }
    static int Wrap(int x)=>(x%160+160)%160;
    bool Playfield(int x)
    {
        int bit=x/4;if(bit>=20)bit=(registers[0x0a]&1)!=0?39-bit:bit-20;
        return bit<4?(registers[0x0d]&(1<<(bit+4)))!=0:bit<12?(registers[0x0e]&(1<<(11-bit)))!=0:(registers[0x0f]&(1<<(bit-12)))!=0;
    }
    static int[] Copies(int mode)=>mode switch{1=>[0,16],2=>[0,32],3=>[0,16,32],4=>[0,64],6=>[0,32,64],_=>[0]};
    bool Player(int player,int x)
    {
        int mode=registers[4+player]&7,scale=mode==5?2:mode==7?4:1;
        byte graphic=(registers[0x25+player]&1)!=0?(player==0?delayed0:delayed1):registers[0x1b+player];
        foreach(int copy in Copies(mode))
        {
            int pixel=Wrap(x-positions[player]-copy);
            if(pixel>=8*scale)continue;
            int bit=pixel/scale; if((registers[0x0b+player]&8)==0)bit=7-bit;
            if((graphic&(1<<bit))!=0)return true;
        }
        return false;
    }
    bool Missile(int player,int x)
    {
        if((registers[0x1d+player]&2)==0)return false;
        int mode=registers[4+player]&7,width=1<<((registers[4+player]>>4)&3);
        int position=(registers[0x28+player]&2)!=0?positions[player]+4*(mode==5?2:mode==7?4:1):positions[2+player];
        return Copies(mode).Any(copy=>Wrap(x-position-copy)<width);
    }
    void Collision(int index,int mask,bool condition){if(condition)collisions[index]|=(byte)mask;}
    void Pixel(int x,int y)
    {
        if((registers[0]&2)!=0||(registers[1]&2)!=0){pixels[y*160+x]=0;return;}
        bool p0=Player(0,x),p1=Player(1,x),m0=Missile(0,x),m1=Missile(1,x),pf=Playfield(x);
        bool ball=(((registers[0x27]&1)!=0?delayedBall:registers[0x1f])&2)!=0&&Wrap(x-positions[4])<(1<<((registers[0x0a]>>4)&3));
        Collision(0,0x80,m0&&p1);Collision(0,0x40,m0&&p0);Collision(1,0x80,m1&&p0);Collision(1,0x40,m1&&p1);
        Collision(2,0x80,p0&&pf);Collision(2,0x40,p0&&ball);Collision(3,0x80,p1&&pf);Collision(3,0x40,p1&&ball);
        Collision(4,0x80,m0&&pf);Collision(4,0x40,m0&&ball);Collision(5,0x80,m1&&pf);Collision(5,0x40,m1&&ball);
        Collision(6,0x80,ball&&pf);Collision(7,0x80,p0&&p1);Collision(7,0x40,m0&&m1);
        byte color=registers[9];
        byte pfColor=(registers[0x0a]&2)!=0?registers[x<80?6:7]:registers[8];
        if(pf)color=pfColor;if(ball)color=registers[8];
        if(p1||m1)color=registers[7];if(p0||m0)color=registers[6];
        if((registers[0x0a]&4)!=0){if(pf)color=pfColor;if(ball)color=registers[8];}
        pixels[y*160+x]=(byte)(color&0xfe);
    }
    public void Tick()
    {
        if(Dot>=68 && Scanline>=firstLine && Scanline<firstLine+height)Pixel(Dot-68,Scanline-firstLine);
        if(++Dot<228)return;Dot=0;WaitSync=false;
        if(++Scanline>=lines){Scanline=0;Frames++;} // watchdog frame for programs omitting VSYNC
    }
    public unsafe void Render(byte* destination)
    {
        int* output=(int*)destination;
        for(int i=0;i<pixels.Length;i++)output[i]=Maria.ApproximateArgb(pixels[i]);
    }
}
