using ThingVCS7800.Web;
using ThingVCS7800.WebStudio;

namespace ThingVCS7800.Web.Tests;

public class FarCallTests
{
    static string[] Sources() => [
        """
        .export outer
        *=$8000
        outer:
            sta $2200
            stx $2201
            sty $2202
            php
            pla
            sta $2203
            .farcall inner
            lda $8000
            sta $2204
            lda #$aa
            ldx #$bb
            ldy #$cc
            sec
            sed
            rts
        """,
        ".export inner\n*=$8000\ninner:\n inc $2208\n rts\n",
        ".export interrupted\n*=$8000\ninterrupted:\n inc $2209\n rts\n",
        """
        *=$c000
        reset:
            sei
            cld
            ldx #$ff
            txs
            lda #0
            sta $2400
            sta $8000
            lda #$12
            ldx #$34
            ldy #$56
            sec
            sed
            .farcall outer
            sta $2210
            stx $2211
            sty $2212
            php
            pla
            sta $2213
            tsx
            stx $2214
        loop:
            jmp loop
        *=$c200
        handler:
            pha
            txa
            pha
            tya
            pha
            .farcall interrupted
            pla
            tay
            pla
            tax
            pla
            rti
        *=$fffa
        .word handler, reset, handler
        """
    ];
    [Fact]
    public void EmittedFfInReservedAreaIsNotMistakenForPadding()
    {
        var sources=Sources(); sources[^1]=sources[^1].Replace("*=$fffa", "*=$f000\n.byte $ff\n*=$fffa");
        Assert.Throws<InvalidDataException>(()=>BankLinker.Link(sources,"collision",false));
    }
    [Theory]
    [InlineData(false, false, 0)]
    [InlineData(true, false, 0)]
    [InlineData(false, true, 0)]
    [InlineData(true, false, 16)]
    [InlineData(true, false, 64)]
    [InlineData(false, true, 16)]
    [InlineData(false, true, 64)]
    public void NestedCallsPreserveArgumentsResultsStackAndBank(bool injectNmi, bool injectIrq, int delay)
    {
        var sources = Sources();
        if (injectIrq) sources[^1] = sources[^1].Replace("lda #$12", "cli\n    lda #$12");
        var linked = BankLinker.Link(sources,"far",false);
        using var session = new WebSession(); session.Load(linked.Image,"far",false);
        var board=session.Computer.Board;
        bool sent=false, armed=false;
        int samples=0;
        bool Trigger()
        {
            if (sent) return false;
            if (board.Read(0x2400)==1) armed=true;
            if (armed && samples++ >= delay) { sent=true; return true; }
            return false;
        }
        if (injectNmi) board.CpuSocket.Chip!.NmiInput=()=>
        {
            return Trigger();
        };
        if (injectIrq) board.CpuSocket.Chip!.IrqInput=()=>
        {
            _ = Trigger();
            return sent && board.Read(0x2209)==0;
        };
        session.Step();
        Assert.Equal(0x12,board.Read(0x2200)); Assert.Equal(0x34,board.Read(0x2201)); Assert.Equal(0x56,board.Read(0x2202));
        Assert.Equal(9,board.Read(0x2203)&9);
        Assert.Equal(0x8d,board.Read(0x2204)); // first opcode of outer after returning from bank 1
        Assert.Equal(0xaa,board.Read(0x2210)); Assert.Equal(0xbb,board.Read(0x2211)); Assert.Equal(0xcc,board.Read(0x2212));
        Assert.Equal(9,board.Read(0x2213)&9); Assert.Equal(255,board.Read(0x2214));
        Assert.Equal(0,board.Read(0x2400)); Assert.Equal(1,board.Read(0x2208));
        Assert.Equal(injectNmi||injectIrq?1:0,board.Read(0x2209));
    }
}
