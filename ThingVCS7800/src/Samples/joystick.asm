; Two ports, two native buttons each, reset/select/pause and difficulty switches.
; Live RAM results: $2200=SWCHA, $2201..4=button D7, $2205=SWCHB.
; Directions and console buttons are active LOW; native button comparators are HIGH.
.include "atari7800.inc"
* = $c000
reset:
    sei                ; Protect setup.
    cld                ; base-two arithmetic.
    ldx #$ff           ; Initialize stack.
    txs
    lda #0             ; RIOT port A is entirely inputs.
    sta CTLSWA
    sta SWCHB          ; Drive PB2/PB4 low to select two-button mode on both ports.
    lda #$14           ; Only PB2/PB4 are outputs; switches remain inputs.
    sta CTLSWB
    lda #$60           ; This input monitor needs no display-list DMA.
    sta CTRL
poll:
    lda SWCHA          ; P1 directions in high nibble, P2 in low nibble.
    sta $2200          ; Keep the full active-low direction byte to support the monitor.
    lda $08            ; INPT0 = port 1 second button; only D7 is driven.
    and #$80           ; Mask floating/open-bus low bits before storing.
    sta $2202
    lda $09            ; INPT1 = port 1 first button.
    and #$80
    sta $2201
    lda $0a            ; INPT2 = port 2 second button.
    and #$80
    sta $2204
    lda $0b            ; INPT3 = port 2 first button.
    and #$80
    sta $2203
    lda SWCHB          ; PB0 reset, PB1 select, PB3 pause; PB6/7 difficulty A high.
    sta $2205          ; PB2/PB4 read as our driven-low outputs, not switches.
    and #$0b           ; Show the three active-low console contacts as a color.
    asl
    ora #$06           ; Keep a visible luminance even when all three are pressed.
    sta BACKGRND
    jmp poll           ; A debugger can watch the six RAM bytes without any UI code.
* = $fffa
    .word reset, reset, reset ; This poller does not use interrupts.
