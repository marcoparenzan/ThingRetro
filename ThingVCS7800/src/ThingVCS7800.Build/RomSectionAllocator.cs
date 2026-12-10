namespace ThingVCS7800.WebStudio;

public sealed record RomSection(string Name, int Bank, byte[] Bytes, int? Address = null, int Alignment = 1);
public sealed record PlacedSection(string Name, int Bank, int Address, byte[] Bytes);
public static class RomSectionAllocator
{
    public static IReadOnlyList<PlacedSection> Allocate(IReadOnlyList<RomSection> sections, IReadOnlyList<bool[]> emitted, bool farCalls)
    {
        var used = emitted.Select(m => (bool[])m.Clone()).ToArray();
        bool linear = used.Length == 1;
        if (linear ? used[0].Length is not (16384 or 32768) : used.Length is not (4 or 8) || used.Any(m => m.Length != 16384)) throw new InvalidDataException("Invalid bank occupancy map");
        Array.Fill(used[^1],true,used[^1].Length-6,6);
        if (farCalls && linear) throw new InvalidDataException("Far calls require bank switching");
        if (farCalls) Array.Fill(used[^1],true,0x3000,0x800);
        var result = new List<PlacedSection>();
        // Explicit placements take priority, regardless of manifest order.
        foreach (var section in sections.OrderBy(s=>s.Address is null ? 1 : 0))
        {
            if (!System.Text.RegularExpressions.Regex.IsMatch(section.Name,@"^[A-Za-z_][A-Za-z0-9_]*$") || section.Name.StartsWith("__far_",StringComparison.OrdinalIgnoreCase) ||
                section.Bank < 0 || section.Bank >= used.Length || section.Bytes.Length is < 1 or > 16384 || section.Alignment is < 1 or > 4096 || (section.Alignment & (section.Alignment-1)) != 0)
                throw new InvalidDataException("Invalid ROM section: " + section.Name);
            int capacity = used[section.Bank].Length;
            int origin = linear ? 65536-capacity : section.Bank == used.Length-1 ? 0xc000 : 0x8000;
            bool Fits(int offset) => offset >= 0 && offset + section.Bytes.Length <= capacity &&
                (origin + offset) % section.Alignment == 0 && !used[section.Bank].Skip(offset).Take(section.Bytes.Length).Any(b=>b);
            int start = section.Address is int address ? address-origin : Enumerable.Range(0,capacity).FirstOrDefault(Fits,-1);
            if (!Fits(start)) throw new InvalidDataException($"Section {section.Name}: no space or collision in bank {section.Bank}");
            Array.Fill(used[section.Bank],true,start,section.Bytes.Length);
            result.Add(new(section.Name,section.Bank,origin+start,section.Bytes));
        }
        return result;
    }
}
