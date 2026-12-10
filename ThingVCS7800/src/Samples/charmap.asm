; Indirect mode reads character codes from a map, then bytes from CHARBASE pages.
; One byte per character (CWIDTH=1), sixteen scanline pages to support the 16-line zones.
.include "atari7800.inc"
* = $c000
reset:
    sei                ; Finish setup before allowing interrupts.
    cld                ; base-two arithmetic.
    ldx #$ff           ; Initialize stack.
    txs
    jsr init_display   ; Palette and DLL setup; pixels contains charset pages here.
    lda #>pixels       ; CHARBASE is a page address, not a full 16-bit pointer.
    sta CHARBASE       ; Zone offset selects pages $C8 through $D7.
    lda #$40           ; DMA enabled, 160A, CWIDTH=1 (bit 4 clear).
    sta CTRL
forever:
    jmp forever        ; MARIA follows the map without CPU assistance.
.include "zones.inc"
* = $c500
list:
    .byte <map, $60, >map, $1c, 40 ; Extended indirect header: four map codes.
    .byte 0, 0         ; End the list.
* = $c600
map:
    .byte 0, 1, 2, 3   ; Offsets within each CHARBASE scanline page, not ROM pointers.
.include "display-support.inc"
* = $fffa
    .word reset, reset, reset ; No interrupt flags in these zones.
