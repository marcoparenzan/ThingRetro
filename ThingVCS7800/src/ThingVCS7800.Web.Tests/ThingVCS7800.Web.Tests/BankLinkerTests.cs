using ThingVCS7800.Web;
using ThingVCS7800.WebStudio;

namespace ThingVCS7800.Web.Tests;

public class BankLinkerTests
{
    [Fact]
    public void ExportedAddressRelocatesAndExecutesAfterExplicitSwitch()
    {
        var linked = BankLinker.Link([
            "*=$8000\n.byte 0\n",
            "*=$8000\n.byte 0\n.export data\ndata:\n.byte $58\n",
            "*=$8000\n.byte 0\n",
            ".import data\n*=$c000\nreset:\n lda #1\n sta $8000\n lda data\n sta $2200\nloop:\n jmp loop\n"], "link",false);
        var symbol = Assert.Single(linked.Symbols);
        Assert.Equal(1,symbol.Bank); Assert.Equal(0x8001,symbol.Address);
        using var session = new WebSession(); session.Load(linked.Image,"link",false); session.Step();
        Assert.Equal(0x58,session.Computer.Board.Read(0x2200));
    }
    [Theory]
    [InlineData(".import missing\n*=$8000\n.byte 0\n", "*=$8000\n.byte 0\n")]
    [InlineData(".export same\n*=$8000\nsame:\n.byte 0\n", ".export same\n*=$8000\nsame:\n.byte 0\n")]
    public void InvalidExportsAndImportsAreRejected(string a,string b)
    {
        Assert.Throws<InvalidDataException>(()=>BankLinker.Link([a,b,"*=$8000\n.byte 0\n","*=$c000\nreset:\n jmp reset\n"],"invalid",false));
    }
}
