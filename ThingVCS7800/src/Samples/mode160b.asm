; 160B uses an extended header's write-mode bit, not a different CTRL read mode.
.include "atari7800.inc"
* = $c000
reset:
    sei                ; Protect initialization.
    cld                ; base-two arithmetic.
    ldx #$ff           ; Standard stack setup.
    txs
    jsr init_display   ; Initialize every palette entry: 160B can address more pens.
    lda #$40           ; Read mode zero with DMA enabled.
    sta CTRL
forever:
    jmp forever        ; Static picture: no CPU writes are needed after setup.
.include "zones.inc"
* = $c500
list:
    .byte <pixels, $c0, >pixels, $1c, 40 ; Extended direct header, write mode on, 4 bytes.
    .byte 0, 0         ; End list. 160B packs two four-bit pixels per byte.
.include "display-support.inc"
* = $fffa
    .word reset, reset, reset ; This example generates no interrupts.
