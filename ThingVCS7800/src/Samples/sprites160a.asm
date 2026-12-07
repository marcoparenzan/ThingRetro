; Three direct 160A objects. Left/right moves the first object once per vblank.
; The DLL is ROM; the display list is RAM so the CPU can edit its horizontal byte.
.include "atari7800.inc"
list = $2200           ; RAM owned by this sample; first object's X is $2203.
* = $c000
reset:
    sei                ; Keep interrupts out of initialization.
    cld                ; base-two arithmetic to support position updates.
    ldx #$ff           ; Standard stack convention.
    txs
    ldx #13            ; Copy three four-byte headers and the two-byte terminator.
copy_list:
    lda initial_list,x ; ROM template is educational data, not a compiled fixture.
    sta list,x         ; MARIA will fetch this RAM list every visible scanline.
    dex
    bpl copy_list      ; Copy offsets 13 down through zero.
    lda #0             ; Directions are inputs: no output bits in RIOT port A.
    sta CTLSWA
    jsr init_display   ; Set palettes and the ROM DLL pointing to RAM list.
    lda #$40           ; Enable 160A DMA only after the RAM list is complete.
    sta CTRL
wait_visible:
    lda MSTAT          ; Bit 7 is high in vertical blank.
    bmi wait_visible   ; Leave the current blank before looking to support the next one.
wait_blank:
    lda MSTAT          ; Wait to support a new blank, not each CPU loop iteration.
    bpl wait_blank
    lda SWCHA          ; Port 1 left is active-low bit 6; right is bit 7.
    and #$40
    bne try_right      ; Released left contact: never decrement.
    lda list+3         ; Saturate instead of wrapping off the left of the screen.
    beq try_right
    dec list+3         ; One 160A cell is two physical screen pixels.
try_right:
    lda SWCHA
    and #$80
    bne wait_visible   ; Released right contact: next frame.
    lda list+3
    cmp #140           ; Leave space to support the four-byte-wide object.
    bcs wait_visible
    inc list+3         ; Move only the first of the three objects.
    jmp wait_visible
.include "zones.inc"
* = $c500
initial_list:
    .byte <pixels, $1c, >pixels, 40  ; Four bytes, palette 0; this X is editable.
    .byte <pixels, $3c, >pixels, 72  ; Four bytes, palette 1, fixed X.
    .byte <pixels, $5c, >pixels, 104 ; Four bytes, palette 2, fixed X.
    .byte 0, 0         ; End list before MARIA reads unrelated RAM.
.include "display-support.inc"
* = $fffa
    .word reset, reset, reset ; No interrupts; main code synchronizes on MSTAT.
