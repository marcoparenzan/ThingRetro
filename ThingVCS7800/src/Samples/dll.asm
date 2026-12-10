; One DLL, one direct 160A object. Start here before the moving-sprite example.
.include "atari7800.inc"
* = $c000
reset:
    sei                ; Initialization must finish before an interrupt.
    cld                ; Use base-two arithmetic.
    ldx #$ff           ; Initialize the CPU stack.
    txs
    jsr init_display   ; Palette, BACKGRND, DPPL/DPPH (see shared setup file).
    lda #$40           ; Enable DMA, normal write mode, 160A read mode.
    sta CTRL
forever:
    jmp forever        ; MARIA autonomously traverses the lists each frame.
.include "zones.inc"
* = $c500
list:
    .byte <pixels, $1c, >pixels, 40 ; Short header: four bytes, palette zero, X=40.
    .byte 0, 0         ; A zero second byte terminates the display list.
.include "display-support.inc"
* = $fffa
    .word reset, reset, reset ; No DLI flags are set in this DLL.
