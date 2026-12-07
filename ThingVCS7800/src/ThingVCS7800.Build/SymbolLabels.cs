namespace ThingVCS7800.WebStudio;

public static class SymbolLabels
{
    // Bank-qualified aliases prevent identical switchable CPU addresses from hiding their bank.
    public static string Format(IEnumerable<LinkedSymbol> symbols) => string.Join("\n", symbols
        .OrderBy(s => s.Bank).ThenBy(s => s.Address).ThenBy(s => s.Name, StringComparer.Ordinal)
        .Select(s => $"al C:{s.Address:X4} .bank{s.Bank}_{s.Name}")) + "\n";
}
