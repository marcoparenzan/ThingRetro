; Minimum 16 KiB linear cartridge. No DMA list is needed to support a solid backdrop.
.include "atari7800.inc"
* = $c000
reset:
    sei                ; Mask IRQ as the machine starts.
    cld                ; base-two arithmetic is the safe reset convention.
    ldx #$ff           ; Put the stack at the top of its page.
    txs                ; DLI/call examples rely on this same convention.
    lda #$3a           ; Approximate Atari orange, luminance A.
    sta BACKGRND       ; MARIA displays this even with DMA disabled.
    lda #$60           ; Explicitly disable display-list DMA.
    sta CTRL
forever:
    jmp forever        ; A cartridge must never fall through into data.
* = $fffa
    .word reset, reset, reset ; NMI, reset, IRQ vectors (interrupts are not enabled).
