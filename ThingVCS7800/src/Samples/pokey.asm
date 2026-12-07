; Genuine cartridge POKEY at $4000: Linear 16 KiB ROM, A78 flags $0001.
; Stage with its manifest: pokeyAddress is decimal 16384, NOT a mapper name.
; Only supported simple assembly directives are used; addresses are literal
; because the common hardware constants name TIA/MARIA, not cartridge registers.
.include "atari7800.inc"
* = $c000
reset:
    sei
    cld
    ldx #$ff
    txs
    lda #$86
    sta BACKGRND       ; Visible startup indicator.
    lda #$60
    sta CTRL           ; Disable MARIA DMA; tone requires no display lists.
    lda #0
    sta AUDV0          ; Silence both TIA voices: sound must come from POKEY.
    sta AUDV1
    sta $4008          ; AUDCTL: 64 kHz base clock, no joins/filters.
    lda #3
    sta $400f          ; SKCTL: release polynomial/timer reset.
    lda #31
    sta $4000          ; AUDF1: (31+1)*28 = 896 chip clocks per toggle.
    lda #$af
    sta $4001          ; AUDC1: bypass poly5, pure square wave, volume 15.
    lda #0
    sta $4009          ; STIMER: restart the channel dividers.
forever:
    jmp forever        ; Independent cartridge oscillator keeps tone running.
* = $fffa
    .word reset, reset, reset
; Approximate pitch: 1789773/(2*896) = 999 Hz. Read $4000 is POT0,
; NOT AUDF1 readback. Registers $4000-$400F mirror through $7FFF in this core.
; $0450/$0800 POKEY and POKEY+SuperGameRam are deliberately unsupported.
