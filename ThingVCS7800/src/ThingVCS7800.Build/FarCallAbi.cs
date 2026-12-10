using ThingMOS.Asm;

namespace ThingVCS7800.WebStudio;

public static class FarCallAbi
{
    public const int Shadow = 0x2400;
    public const int Start = 0xF000;
    public const int SlotSize = 128;
    public const int MaxTargets = 16;
    public static byte[] Trampoline(int origin, int target, int bank)
    {
        if (origin < Start || origin + SlotSize > 0xF800 || bank is < 0 or > 7 || target is < 0x8000 or > 0xFFFF) throw new ArgumentException("Invalid far-call placement");
        string code = $"""
            * = ${origin:X4}
            php
            pha
            txa
            pha
            tya
            pha
            lda ${Shadow:X4}
            pha
            lda #${bank:X2}
            sta ${Shadow:X4}
            sta $8000
            tsx
            lda $0105,x
            pha
            lda $0104,x
            pha
            lda $0103,x
            pha
            ldy $0102,x
            pla
            tax
            pla
            plp
            jsr ${target:X4}
            php
            pha
            txa
            pha
            tya
            pha
            tsx
            lda $0105,x
            sta ${Shadow:X4}
            sta $8000
            lda $0104,x
            sta $0109,x
            lda $0103,x
            sta $0108,x
            lda $0102,x
            sta $0107,x
            lda $0101,x
            sta $0106,x
            txa
            cld
            clc
            adc #5
            tax
            txs
            pla
            tay
            pla
            tax
            pla
            plp
            rts
            """;
        var bytes = Assembler.Assemble(code).Bytes;
        if (bytes.Length > SlotSize) throw new InvalidOperationException("Far-call trampoline exceeds slot");
        return bytes;
    }
}
