using System.Text.RegularExpressions;
using ThingVCS7800.Web;

namespace ThingVCS7800.WebStudio;

public sealed record LinkedSymbol(string Name, int Bank, int Address);
public sealed record BankLinkResult(byte[] Image, IReadOnlyList<LinkedSymbol> Symbols)
{
    public IReadOnlyList<PlacedSection> Sections { get; init; } = [];
    public RomDiagnostics? Diagnostics { get; init; }
}

// Address linker, not an automatic bank-switching ABI. Imports are ROM addresses only.
public sealed class BankAssemblyException(int bank, ThingMOS.Asm.AssemblerException error) : Exception(error.Message, error)
{
    public int Bank { get; } = bank;
    public ThingMOS.Asm.AssemblerException Error { get; } = error;
}
public static class BankLinker
{
    sealed record Unit(string Text, HashSet<string> Imports, HashSet<string> Exports, HashSet<string> FarCalls);
    public static BankLinkResult Link(IReadOnlyList<string> sources, string title, bool ram, IReadOnlyList<RomSection>? sections = null, int pokeyAddress = 0)
    {
        if (sources.Count is not (4 or 8)) throw new InvalidDataException("Expected four or eight banks");
        Unit Parse(string source)
        {
            var imports = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var exports = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string text = Regex.Replace(source, @"(?m)^[ \t]*\.(import|export)[ \t]+([A-Za-z_][A-Za-z0-9_]*)[ \t]*(?:;[^\r\n]*)?\r?$", m =>
            {
                var set = m.Groups[1].Value.Equals("import",StringComparison.OrdinalIgnoreCase) ? imports : exports;
                if (!set.Add(m.Groups[2].Value)) throw new InvalidDataException("Repeated declaration: " + m.Groups[2].Value);
                return "";
            }, RegexOptions.IgnoreCase);
            if (imports.Overlaps(exports)) throw new InvalidDataException("A bank cannot import its own export");
            var farCalls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            text = Regex.Replace(text, @"(?m)^[ \t]*\.farcall[ \t]+([A-Za-z_][A-Za-z0-9_]*)[ \t]*(?:;[^\r\n]*)?\r?$", m =>
            {
                string name = m.Groups[1].Value; farCalls.Add(name); return "    jsr __far_" + name;
            }, RegexOptions.IgnoreCase);
            if (exports.Concat(imports).Any(n => n.StartsWith("__far_",StringComparison.OrdinalIgnoreCase))) throw new InvalidDataException("__far_ is reserved for linker symbols");
            return new(text,imports,exports,farCalls);
        }
        Unit[] units = sources.Select(Parse).ToArray();
        var owners = new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
        for (int bank = 0; bank < units.Length; bank++) foreach (string name in units[bank].Exports)
            if (!owners.TryAdd(name,bank)) throw new InvalidDataException("Duplicate export: " + name);
        sections ??= [];
        foreach (var section in sections)
            if (!owners.TryAdd(section.Name,section.Bank)) throw new InvalidDataException("Duplicate section/export: " + section.Name);
        string[] farTargets = units.SelectMany(u => u.FarCalls).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).ToArray();
        if (farTargets.Length > FarCallAbi.MaxTargets) throw new InvalidDataException("At most 16 far-call targets are supported");
        var farAddresses = farTargets.Select((name,i) => (name,address: FarCallAbi.Start + i * FarCallAbi.SlotSize)).ToDictionary(p=>p.name,p=>p.address,StringComparer.OrdinalIgnoreCase);
        foreach (var unit in units) foreach (string name in unit.Imports.Concat(unit.FarCalls))
            if (!owners.ContainsKey(name)) throw new InvalidDataException("Unresolved import: " + name);
        string WithImports(Unit unit, Func<string,int> address) => unit.Text + "\n" + string.Join("\n", unit.Imports.Select(name => $"{name} = ${address(name):X4}\n{name}_bank = ${owners[name]:X2}")) + "\n" + string.Join("\n",unit.FarCalls.Select(name => $"__far_{name} = ${farAddresses[name]:X4}"));
        var compiler = new StudioCompiler();
        (byte[] Bytes, IReadOnlyDictionary<string,int> Symbols, bool[] Written) Assemble(int bank, string text, int origin)
        {
            try { return compiler.AssembleBank(text,origin,bank == units.Length - 1); }
            catch (ThingMOS.Asm.AssemblerException error) { throw new BankAssemblyException(bank,error); }
        }
        var symbols = new Dictionary<string,LinkedSymbol>(StringComparer.OrdinalIgnoreCase);
        var emitted = new List<bool[]>();
        for (int bank = 0; bank < units.Length; bank++)
        {
            int origin = bank == units.Length - 1 ? 0xc000 : 0x8000;
            var assembled = Assemble(bank,WithImports(units[bank], _ => 0x8000),origin);
            emitted.Add(assembled.Written);
            foreach (string name in units[bank].Exports)
            {
                var match = assembled.Symbols.FirstOrDefault(s => s.Key.Equals(name,StringComparison.OrdinalIgnoreCase));
                if (match.Key is null || match.Value < origin || match.Value >= origin + 16384)
                    throw new InvalidDataException("Export must identify ROM in its bank: " + name);
                symbols.Add(name,new(name,bank,match.Value));
            }
        }
        var placed = RomSectionAllocator.Allocate(sections,emitted,farTargets.Length != 0);
        foreach (var section in placed) symbols.Add(section.Name,new(section.Name,section.Bank,section.Address));
        var banks = new List<byte[]>();
        bool[] fixedWritten = [];
        for (int bank = 0; bank < units.Length; bank++)
        {
            int origin = bank == units.Length - 1 ? 0xc000 : 0x8000;
            var assembled = Assemble(bank,WithImports(units[bank], name => symbols[name].Address),origin);
            foreach (string name in units[bank].Exports)
            {
                int address = assembled.Symbols.First(s => s.Key.Equals(name,StringComparison.OrdinalIgnoreCase)).Value;
                if (address != symbols[name].Address) throw new InvalidDataException("Unstable export after relocation: " + name);
            }
            if (!assembled.Written.SequenceEqual(emitted[bank])) throw new InvalidDataException("Code layout changed after relocation; imports cannot determine section sizes/origins");
            banks.Add(assembled.Bytes);
            if (bank == units.Length - 1) fixedWritten = assembled.Written;
        }
        if (farTargets.Length != 0)
        {
            byte[] fixedBytes = banks[^1];
            if (fixedWritten.Skip(FarCallAbi.Start - 0xc000).Take(0x800).Any(w => w) ||
                symbols.Values.Any(s=>s.Bank == banks.Count - 1 && s.Address >= 0xf000 && s.Address < 0xf800))
                throw new InvalidDataException("Far calls reserve $F000–$F7FF in the fixed bank; move existing code/data");
            foreach (string name in farTargets)
            {
                var target = symbols[name]; int origin = farAddresses[name];
                FarCallAbi.Trampoline(origin,target.Address,target.Bank).CopyTo(fixedBytes,origin-0xc000);
                symbols.Add("__far_"+name,new("__far_"+name,banks.Count-1,origin));
            }
        }
        foreach (var section in placed)
            section.Bytes.CopyTo(banks[section.Bank],section.Address-(section.Bank == banks.Count-1 ? 0xc000 : 0x8000));
        var warnings=new List<string>();
        for(int bank=0;bank<units.Length;bank++)
            foreach(Match call in Regex.Matches(units[bank].Text,@"(?m)^[ \t]*jsr[ \t]+([A-Za-z_][A-Za-z0-9_]*)[ \t]*(?:;[^\r\n]*)?\r?$",RegexOptions.IgnoreCase))
            {
                string name=call.Groups[1].Value;
                if(units[bank].Imports.Contains(name)&&symbols.TryGetValue(name,out var target)&&target.Bank!=bank&&target.Bank!=banks.Count-1)
                    warnings.Add($"Bank {bank}: JSR {name} targets switchable bank {target.Bank}; selection is not proven. Use .farcall or verify manual selection.");
            }
        byte[] image=compiler.PackSuperGame(banks,title,ram);
        int flags=CartridgeOptions.SetHeader(image,ram?"SuperGameRam":"SuperGame",banks.Count*16384,pokeyAddress);
        var exported=symbols.Values.OrderBy(s=>s.Bank).ThenBy(s=>s.Address).ToArray();
        return new(image,exported) { Sections = placed, Diagnostics=RomDiagnostics.Inspect(image,RomDiagnostics.Kinds(emitted,placed,farTargets.Length!=0,exported),placed,warnings,flags) };
    }
}
