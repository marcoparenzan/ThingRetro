using Bunit;
using ThingVCS7800.WebStudio;
using ThingVCS7800.WebStudio.Components.Pages;

namespace ThingVCS7800.Web.Tests;

public class RomDiagnosticTests
{
    [Fact]
    public void EmittedFfIsUsedAndFilledGapsAreFree()
    {
        var result=LinearLinker.Link("*=$c000\nreset:\n.byte $ff\n*=$c100\n.byte 0\n","usage",16384,[]);
        var diagnostic=Assert.IsType<RomDiagnostics>(result.Diagnostics);var bank=Assert.Single(diagnostic.Banks);
        Assert.Equal(4,bank.Used);Assert.Equal(4,bank.Reserved);Assert.Equal(16376,bank.Free);
        Assert.True(diagnostic.LayoutMatches);Assert.True(diagnostic.MatchesFile(result.Image));
        byte[] changed=(byte[])result.Image.Clone();changed[128]^=1;Assert.False(diagnostic.MatchesFile(changed));
    }
    [Fact]
    public void UnsafeImportedJsrWarnsButFarcallDoesNot()
    {
        string[] banks=[".export routine\n*=$8000\nroutine:\n rts\n","*=$8000\n.byte 0\n","*=$8000\n.byte 0\n",".import routine\n*=$c000\nreset:\n jsr routine\n jmp reset\n"];
        Assert.Single(BankLinker.Link(banks,"calls",false).Diagnostics!.Warnings);
        banks[^1]=banks[^1].Replace("jsr routine",".farcall routine");
        Assert.Empty(BankLinker.Link(banks,"far",false).Diagnostics!.Warnings);
    }
    [Fact]
    public void ChangedSectionFailsLayoutComparisonAndPanelShowsCounts()
    {
        var result=LinearLinker.Link("*=$c000\nreset:\n jmp reset\n","data",16384,[new("data",0,[1,2],0xc100)]);
        var section=Assert.Single(result.Sections);byte[] changed=(byte[])result.Image.Clone();changed[128+256]=9;
        bool[][] written=[new bool[16384]];
        var diagnostic=RomDiagnostics.Inspect(changed,RomDiagnostics.Kinds(written,result.Sections,false,[]),result.Sections,[]);
        Assert.False(diagnostic.LayoutMatches);
        using var context=new BunitContext();var cut=context.Render<RomUsagePanel>(p=>p.Add(x=>x.Diagnostics,result.Diagnostics));
        Assert.Contains("Bank 0",cut.Markup);Assert.Contains("free bytes",cut.Markup);Assert.Equal(64,cut.FindAll("span[title]").Count);
    }
}
