using System.Text.RegularExpressions;
using ThingMOS.Asm;
using ThingVCS7800.Web;

namespace ThingVCS7800.WebStudio;

public static class LinearLinker
{
    public static BankLinkResult Link(string source, string title, int capacity, IReadOnlyList<RomSection> sections, int pokeyAddress = 0)
    {
        if (capacity is not (16384 or 32768)) throw new InvalidDataException("Linear capacity must be 16 or 32 KiB");
        if (Regex.IsMatch(source,@"(?m)^[ \t]*\.farcall\b",RegexOptions.IgnoreCase)) throw new InvalidDataException("Linear ROMs have no far-call bank switching");
        var imports=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var exports=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string text=Regex.Replace(source,@"(?m)^[ \t]*\.(import|export)[ \t]+([A-Za-z_][A-Za-z0-9_]*)[ \t]*(?:;[^\r\n]*)?\r?$",m=>
        {
            var names=m.Groups[1].Value.Equals("import",StringComparison.OrdinalIgnoreCase)?imports:exports;
            if(!names.Add(m.Groups[2].Value))throw new InvalidDataException("Repeated symbol declaration");
            return "";
        },RegexOptions.IgnoreCase);
        var namesBySection=new Dictionary<string,RomSection>(StringComparer.OrdinalIgnoreCase);
        foreach(var section in sections)
            if(section.Bank!=0 || !namesBySection.TryAdd(section.Name,section) || exports.Contains(section.Name)) throw new InvalidDataException("Linear section must have unique name and bank 0");
        foreach(string name in imports) if(!namesBySection.ContainsKey(name))throw new InvalidDataException("Unresolved linear section import: "+name);
        int origin=65536-capacity;
        string Resolve(Func<string,int> address)=>text+"\n"+string.Join("\n",imports.Select(name=>$"{name} = ${address(name):X4}\n{name}_bank = 0"));
        var compiler=new StudioCompiler();
        string preliminary=Resolve(_=>origin);
        _=compiler.Build(preliminary,title,capacity); // Same sandbox and origin/vector checks as ordinary Build.
        var first=Assembler.Assemble(preliminary);
        var occupied=new bool[capacity];first.WrittenBytes.CopyTo(occupied,0);
        var placed=RomSectionAllocator.Allocate(sections,[occupied],false);
        var addresses=placed.ToDictionary(s=>s.Name,s=>s.Address,StringComparer.OrdinalIgnoreCase);
        string finalSource=Resolve(name=>addresses[name]);
        var final=Assembler.Assemble(finalSource);
        var finalWritten=new bool[capacity];final.WrittenBytes.CopyTo(finalWritten,0);
        if(!occupied.SequenceEqual(finalWritten))throw new InvalidDataException("Linear code layout changed after section relocation");
        byte[] image=compiler.Build(finalSource,title,capacity);
        int flags=CartridgeOptions.SetHeader(image,"Linear",capacity,pokeyAddress);
        foreach(var section in placed)section.Bytes.CopyTo(image,128+section.Address-origin);
        var symbols=placed.Select(s=>new LinkedSymbol(s.Name,0,s.Address)).ToList();
        foreach(string name in exports)
        {
            var symbol=final.Symbols.FirstOrDefault(s=>s.Key.Equals(name,StringComparison.OrdinalIgnoreCase));
            if(symbol.Key is null || symbol.Value<origin || symbol.Value>0xffff)throw new InvalidDataException("Linear export must identify ROM: "+name);
            symbols.Add(new(name,0,symbol.Value));
        }
        return new(image,symbols){Sections=placed,Diagnostics=RomDiagnostics.Inspect(image,RomDiagnostics.Kinds([finalWritten],placed,false,symbols),placed,[],flags)};
    }
}
