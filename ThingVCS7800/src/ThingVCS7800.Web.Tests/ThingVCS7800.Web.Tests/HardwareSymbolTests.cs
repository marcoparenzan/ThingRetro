using ThingVCS7800.WebStudio;

namespace ThingVCS7800.Web.Tests;

public sealed class HardwareSymbolTests
{
    [Fact]
    public void EveryEquateHasOneHoverEntry()
    {
        string[] lines = HardwareInclude.Text.Split('\n').Where(l => l.Contains(" = $")).ToArray();
        Assert.Equal(lines.Length, HardwareSymbols.All.Count);
        Assert.Equal(lines.Length, HardwareSymbols.All.Select(s => s.Name).Distinct().Count());
        foreach (string line in lines)
        {
            var symbol = Assert.Single(HardwareSymbols.All, s => s.Name == line.Split('=')[0].Trim());
            Assert.Equal(Convert.ToInt32(line.Split('$')[1].Trim(), 16), symbol.Address);
            Assert.False(string.IsNullOrWhiteSpace(symbol.Description));
        }
        Assert.Equal(0x20, Assert.Single(HardwareSymbols.All, s => s.Name == "BACKGRND").Address);
    }

    [Theory]
    [InlineData("Warning: bank is unknown", false, true)]
    [InlineData("ordinary message", false, false)]
    [InlineData("Warning: compile failed", true, false)]
    public void WarningClassificationKeepsErrorsDistinct(string text, bool error, bool warning) =>
        Assert.Equal(warning, new BuildMessage(text, error).IsWarning);
}
