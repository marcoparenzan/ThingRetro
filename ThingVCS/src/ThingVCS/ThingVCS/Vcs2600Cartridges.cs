namespace ThingVCS;

public enum Vcs2600Mapper { Linear, F8, F6, F4 }
public static class Vcs2600Cartridges
{
    public static ICartridgePinout Create(ReadOnlySpan<byte> data,Vcs2600Mapper mapper)=>mapper==Vcs2600Mapper.Linear?new Vcs2600LinearCartridge(data):new Vcs2600BankedCartridge(data,mapper);
}
public sealed class Vcs2600BankedCartridge : ICartridgePinout
{
    readonly byte[] rom;
    readonly int banks,hotspot;
    public int SelectedBank {get;private set;}
    public Vcs2600BankedCartridge(ReadOnlySpan<byte> data,Vcs2600Mapper mapper)
    {
        (banks,hotspot)=mapper switch{Vcs2600Mapper.F8=>(2,0x1ff8),Vcs2600Mapper.F6=>(4,0x1ff6),Vcs2600Mapper.F4=>(8,0x1ff4),_=>throw new ArgumentException("Unsupported 2600 banked mapper")};
        if(data.Length!=banks*4096)throw new ArgumentException($"{mapper} requires {banks*4} KiB without header");
        rom=data.ToArray();Reset();
    }
    void Select(ushort address){int decoded=address&0x1fff;if(decoded>=hotspot&&decoded<hotspot+banks)SelectedBank=decoded-hotspot;}
    public byte Read(ushort address){Select(address);return rom[SelectedBank*4096+(address&0xfff)];}
    public void Write(ushort address,byte value)=>Select(address);
    public void Reset()=>SelectedBank=banks-1;
}
