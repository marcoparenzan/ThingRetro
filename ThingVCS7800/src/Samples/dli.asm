; Display-list interrupt changes BACKGRND between 16-line zones.
; Unlike the tiny generated diagnostic this handler saves A and returns with RTI.
.include "atari7800.inc"
* = $c000
reset:
    sei                ; IRQ mask does not block MARIA's NMI/DLI.
    cld                ; Standard base-two convention.
    ldx #$ff           ; A working stack is essential to support repeated NMIs.
    txs
    lda #0             ; Low-byte counter to support testing/monitoring DLI execution.
    sta $2200
    lda #$06           ; Handler's current backdrop shadow.
    sta $2201
    jsr init_display   ; Complete palettes and list pointers before DMA.
    lda #$40           ; Enabling DMA also enables the DLL's DLI requests.
    sta CTRL
forever:
    jmp forever        ; All visible changes happen in the NMI handler.
* = $c100
handler:
    pha                ; Preserve the interrupted program's accumulator.
    lda $2201          ; Toggle hue without changing luminance.
    eor #$a0
    sta $2201          ; Keep a RAM shadow: BACKGRND is a write-only register.
    sta BACKGRND       ; Subsequent lines see the new color.
    inc $2200          ; Observable proof that the CPU services the interrupt.
    pla                ; Restore accumulator; RTI restores status and PC.
    rti
* = $c400
dll:
    .byte $0f, >list, <list ; No startup DLI: isolate later zone transitions.
    .byte $8f, >list, <list ; Bit 7 requests a DLI; offset 15 means sixteen lines.
    .byte $8f, >list, <list ; Each following zone flips the backdrop hue.
    .byte $8f, >list, <list
    .byte $8f, >list, <list
    .byte $8f, >list, <list
    .byte $8f, >list, <list
    .byte $8f, >list, <list
    .byte $8f, >list, <list
    .byte $8f, >list, <list
    .byte $8f, >list, <list
    .byte $8f, >list, <list
    .byte $8f, >list, <list
    .byte $8f, >list, <list
    .byte $8f, >list, <list
    .byte $81, >list, <list ; Two final lines complete NTSC's 242-line field.
* = $c500
list:
    .byte <pixels, $1c, >pixels, 40 ; Small direct object stays within DMA budget.
    .byte 0, 0         ; End list.
.include "display-support.inc"
* = $fffa
    .word handler, reset, handler ; NMI vector is the DLI handler, not reset.
