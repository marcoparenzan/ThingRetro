using System.Text.RegularExpressions;
using ThingVCS7800.Web;

namespace ThingVCS7800.WebStudio;

public sealed record CodeSection(string Name,string Source,int? Bank=null,int Alignment=1);
public sealed record CodeSectionPlan(IReadOnlyList<string> Sources,IReadOnlyList<RomSection> Data,IReadOnlyList<PlacedSection> Code);

// Bounded, contiguous code modules. No bank splitting or load-time relocation.
public sealed class CodeSectionAssemblyException(string name,ThingMOS.Asm.AssemblerException error):Exception(error.Message,error)
{
    public string SectionName {get;}=name;
    public ThingMOS.Asm.AssemblerException Error {get;}=error;
}
public static class CodeSectionPlanner
{
    static readonly Regex Declaration = new(@"(?m)^[ \t]*\.(import|export)[ \t]+([A-Za-z_][A-Za-z0-9_]*)[ \t]*(?:;[^\r\n]*)?\r?$",RegexOptions.IgnoreCase);
    static string MeasureSource(string source,int origin)
    {
        var imports=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string text=Declaration.Replace(source,m=>{if(m.Groups[1].Value.Equals("import",StringComparison.OrdinalIgnoreCase))imports.Add(m.Groups[2].Value);return "";});
        text=Regex.Replace(text,@"(?m)^[ \t]*\.farcall[ \t]+[A-Za-z_][A-Za-z0-9_]*[ \t]*(?:;[^\r\n]*)?\r?$","jsr $f000",RegexOptions.IgnoreCase);
        return text+"\n"+string.Join("\n",imports.Select(n=>$"{n} = ${origin:X4}\n{n}_bank = 0"));
    }
    public static CodeSectionPlan Prepare(IReadOnlyList<string> banks,IReadOnlyList<CodeSection> code,IReadOnlyList<RomSection> data)
    {
        if(banks.Count is not(4 or 8)||code.Count>16)throw new InvalidDataException("Code sections require four/eight banks and at most 16 modules");
        var compiler=new StudioCompiler();var occupied=new List<bool[]>();
        for(int bank=0;bank<banks.Count;bank++)
        {
            int origin=bank==banks.Count-1?0xc000:0x8000;
            try{occupied.Add(compiler.AssembleBank(MeasureSource(banks[bank],origin),origin,bank==banks.Count-1).Written);}
            catch(ThingMOS.Asm.AssemblerException error){throw new BankAssemblyException(bank,error);}
        }
        bool far=banks.Concat(code.Select(c=>c.Source)).Any(s=>Regex.IsMatch(s,@"(?m)^[ \t]*\.farcall\b",RegexOptions.IgnoreCase));
        var placedData=RomSectionAllocator.Allocate(data,occupied,far);
        foreach(var section in placedData)
        {
            int origin=section.Bank==banks.Count-1?0xc000:0x8000;
            Array.Fill(occupied[section.Bank],true,section.Address-origin,section.Bytes.Length);
        }
        var output=banks.ToArray();var placedCode=new List<PlacedSection>();
        var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var module in code)
        {
            if(!names.Add(module.Name)||string.IsNullOrWhiteSpace(module.Name))throw new InvalidDataException("Duplicate/empty code section name");
            if(Regex.IsMatch(module.Source,@"(?m)^[ \t]*(\*\s*=|\.(org|pseudopc)|!(org|pseudopc))",RegexOptions.IgnoreCase))throw new InvalidDataException("Relocatable module must not set origin: "+module.Name);
            string measured="*=$8000\n"+MeasureSource(module.Source,0x8000);
            (byte[] Bytes,IReadOnlyDictionary<string,int> Symbols,bool[] Written) assembly;
            try{assembly=compiler.AssembleBank(measured,0x8000,false);}
            catch(ThingMOS.Asm.AssemblerException error){throw new CodeSectionAssemblyException(module.Name,error);}
            int size=Array.FindLastIndex(assembly.Written,b=>b)+1;
            if(size<=0||assembly.Written.Take(size).Any(b=>!b))throw new InvalidDataException("Code module must emit a nonempty contiguous section: "+module.Name);
            PlacedSection? placement=null;
            IEnumerable<int> candidates=module.Bank is int selected?[selected]:Enumerable.Range(0,banks.Count-1);
            foreach(int candidate in candidates)
            {
                if(candidate<0||candidate>=banks.Count)throw new InvalidDataException("Invalid code bank: "+module.Name);
                try
                {
                    placement=RomSectionAllocator.Allocate([new(module.Name,candidate,new byte[size],Alignment:module.Alignment)],occupied,far).Single();
                    break;
                }
                catch(InvalidDataException) when(module.Bank is null) { }
            }
            if(placement is null)throw new InvalidDataException("No bank fits code section: "+module.Name);
            var relocated=compiler.AssembleBank($"*=${placement.Address:X4}\n"+MeasureSource(module.Source,0x8000),placement.Address,false);
            if(Array.FindLastIndex(relocated.Written,b=>b)+1!=size)throw new InvalidDataException("Code section size depends on its origin: "+module.Name);
            int baseAddress=placement.Bank==banks.Count-1?0xc000:0x8000;
            Array.Fill(occupied[placement.Bank],true,placement.Address-baseAddress,size);
            output[placement.Bank]+=$"\n* = ${placement.Address:X4}\n"+module.Source+"\n";
            placedCode.Add(placement);
        }
        return new(output,placedData.Select(s=>new RomSection(s.Name,s.Bank,s.Bytes,s.Address)).ToArray(),placedCode);
    }
}
