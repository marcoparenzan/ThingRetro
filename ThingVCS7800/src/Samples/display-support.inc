; Shared display plumbing, deliberately readable rather than a generated ROM fixture.
; Caller owns reset at $C000, DLL at $C400 and a display list named 'list'.
* = $c200
init_display:
    lda #$06           ; A dark background makes the colored objects stand out.
    sta BACKGRND       ; MARIA background register, not the TIA color register.
    ldx #1             ; Palette registers occupy offsets 1,2,3 of each group of four.
palette_loop:
    txa                ; Test the register's low two bits.
    and #3             ; Offset zero is a control register: never write it here.
    beq palette_skip   ; Skip control registers between palettes.
    txa                ; Give every palette entry a distinct approximate Atari hue.
    asl                ; Multiply its index by sixteen.
    asl
    asl
    asl
    ora #$0a           ; Keep the luminance bright enough to see.
    sta $20,x          ; Set P0C1 through P7C3, excluding control-register holes.
palette_skip:
    inx                ; Advance to the next register offset.
    cpx #32            ; There are eight groups of four.
    bne palette_loop   ; Finish all eight palettes before enabling DMA.
    lda #<dll          ; DLL pointers are low/high in CPU registers.
    sta DPPL           ; The DLL entries themselves store high/low list pointers.
    lda #>dll
    sta DPPH
    rts                ; Caller sets CTRL after all list data is ready.

* = $c800
pixels:
    .fill 4096, $6c    ; Sixteen 256-byte pages: zone offset adds to graphics high byte.
; Only four bytes per page are fetched by these tiny objects. Padding makes the
; descending offset 15..0 visible without ever fetching outside the ROM.
