; Direct MARIA display. The linker allocates DLL, lists and graphics.
.include "atari7800.inc"
.import display_dll
* = $c000
reset:
    sei
    cld
    ldx #$ff
    txs
    lda #$00
    sta BACKGRND
    lda #$36
    sta P0C1
    sta P1C1
    sta P2C1
    sta P3C1
    sta P4C1
    sta P5C1
    sta P6C1
    sta P7C1
    lda #$86
    sta P0C2
    sta P1C2
    sta P2C2
    sta P3C2
    sta P4C2
    sta P5C2
    sta P6C2
    sta P7C2
    lda #$ce
    sta P0C3
    sta P1C3
    sta P2C3
    sta P3C3
    sta P4C3
    sta P5C3
    sta P6C3
    sta P7C3
    lda #<display_dll
    sta DPPL
    lda #>display_dll
    sta DPPH
    lda #$42
    sta CTRL
loop:
    jmp loop