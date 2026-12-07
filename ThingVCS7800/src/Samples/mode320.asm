; 320A reads each line-RAM cell as two high-resolution pixels (CTRL read mode 3).
; Change this only after studying the codec: 320B/C/D use other write/read pairs.
.include "atari7800.inc"
* = $c000
reset:
    sei                ; Protect setup.
    cld                ; base-two arithmetic.
    ldx #$ff           ; Initialize stack.
    txs
    jsr init_display   ; Same DLL, palette and bytes as the 160A example.
    lda #$43           ; DMA enabled, normal write mode, 320A read mode.
    sta CTRL
forever:
    jmp forever        ; MARIA renders the static high-resolution strip.
.include "zones.inc"
* = $c500
list:
    .byte <pixels, $1c, >pixels, 40 ; Four bytes at line-RAM X=40 (screen X=80).
    .byte 0, 0         ; Terminate after the one direct object.
.include "display-support.inc"
* = $fffa
    .word reset, reset, reset ; No DLI in this picture.
