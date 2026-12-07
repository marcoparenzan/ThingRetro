using System.Buffers.Binary;
using System.Security.Cryptography;

namespace ThingVCS7800.WebStudio;

public sealed record RomBankUsage(int Bank,int Origin,int Used,int Reserved,int Free,byte[] Blocks);
public sealed record RomDiagnostics(string Sha256,bool LayoutMatches,IReadOnlyList<RomBankUsage> Banks,IReadOnlyList<string> Warnings)
{
    public static RomDiagnostics Inspect(byte[] image,IReadOnlyList<byte[]> kinds,IReadOnlyList<PlacedSection> sections,IReadOnlyList<string> warnings,int? expectedMapper=null)
    {
        int payload=kinds.Sum(k=>k.Length);
        bool matches=image.Length==128+payload && image.AsSpan(1,9).SequenceEqual("ATARI7800"u8) && BinaryPrimitives.ReadUInt32BigEndian(image.AsSpan(49,4))==payload;
        if(expectedMapper is int flags)matches &= image.Length>=128 && BinaryPrimitives.ReadUInt16BigEndian(image.AsSpan(53,2))==flags;
        var banks=new List<RomBankUsage>();int offset=128;
        for(int bank=0;bank<kinds.Count;bank++)
        {
            var map=kinds[bank];int origin=kinds.Count==1?65536-map.Length:bank==kinds.Count-1?0xc000:0x8000;
            foreach(var section in sections.Where(s=>s.Bank==bank))
            {
                int start=section.Address-origin;
                matches &= start>=0 && start+section.Bytes.Length<=map.Length && offset+start+section.Bytes.Length<=image.Length &&
                    image.AsSpan(offset+Math.Max(0,start),start>=0&&start+section.Bytes.Length<=map.Length&&offset+start+section.Bytes.Length<=image.Length?section.Bytes.Length:0).SequenceEqual(section.Bytes);
            }
            int used=map.Count(k=>(k&7)!=0),reserved=map.Count(k=>(k&7)==0&&(k&8)!=0);
            var blocks=Enumerable.Range(0,(map.Length+255)/256).Select(i=>map.Skip(i*256).Take(256).Aggregate((byte)0,(a,b)=>(byte)(a|b))).ToArray();
            banks.Add(new(bank,origin,used,reserved,map.Length-used-reserved,blocks));offset+=map.Length;
        }
        return new(Convert.ToHexString(SHA256.HashData(image)),matches,banks,warnings);
    }
    public bool MatchesFile(byte[] image)=>Convert.ToHexString(SHA256.HashData(image))==Sha256;
    public static byte[][] Kinds(IReadOnlyList<bool[]> written,IReadOnlyList<PlacedSection> sections,bool farCalls,IReadOnlyList<LinkedSymbol> symbols)
    {
        var maps=written.Select(w=>w.Select(b=>b?(byte)1:(byte)0).ToArray()).ToArray();
        for(int i=maps[^1].Length-6;i<maps[^1].Length;i++)maps[^1][i]|=8;
        maps[^1][^4]|=1;maps[^1][^3]|=1; // reset vector patched by compiler
        foreach(var section in sections)
        {
            int origin=maps.Length==1?65536-maps[0].Length:section.Bank==maps.Length-1?0xc000:0x8000;
            for(int i=0;i<section.Bytes.Length;i++)maps[section.Bank][section.Address-origin+i]|=2;
        }
        if(farCalls)
        {
            for(int i=0x3000;i<0x3800;i++)maps[^1][i]|=8;
            foreach(var symbol in symbols.Where(s=>s.Name.StartsWith("__far_",StringComparison.OrdinalIgnoreCase)))
                for(int i=0;i<FarCallAbi.Trampoline(symbol.Address,0x8000,0).Length;i++)maps[^1][symbol.Address-0xc000+i]|=4;
        }
        return maps;
    }
}
