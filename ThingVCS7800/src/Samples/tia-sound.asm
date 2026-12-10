; Two CPU-programmed TIA voices: pure tone on channel 0, poly9 noise on channel 1.
; The register values follow DevelopmentRoms.TiaSound, exported here as real assembly.
.include "atari7800.inc"
* = $c000
reset:
    sei                ; Standard reset convention.
    cld                ; base-two arithmetic.
    ldx #$ff           ; Initialize stack even though this example does not call.
    txs
    lda #$3a           ; A backdrop lets us see that the cartridge started.
    sta BACKGRND
    lda #$60           ; No DMA required to support audio.
    sta CTRL
    lda #4             ; AUDC0 mode 4: pure divided tone.
    sta AUDC0
    lda #7             ; AUDF0 divider: frequency field is five bits.
    sta AUDF0
    lda #15            ; AUDV0 maximum volume (four bits).
    sta AUDV0
    lda #8             ; AUDC1 mode 8: nine-bit polynomial noise.
    sta AUDC1
    lda #3             ; Independent noise frequency divider.
    sta AUDF1
    lda #6             ; Quieter noise underneath the tone.
    sta AUDV1
forever:
    jmp forever        ; Hardware audio clocks continue without CPU writes.
* = $fffa
    .word reset, reset, reset ; No interrupts or frame loop required.
