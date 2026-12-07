; Four-bank SuperGame, based on Templates.SuperGameExample/ops/examples.
; Last bank remains fixed at $C000. Calls use the real linker's .farcall ABI.
; $2400 is the bank shadow; $F000-$F7FF in the fixed bank is reserved to support stubs.
* = $c000
reset:
    sei                ; Protect bank/stack initialization.
    cld                ; base-two arithmetic to support the banked routine's ADC.
    ldx #$ff           ; Far-call stubs save registers and the old bank on the stack.
    txs
    lda #0             ; Shadow and cartridge bank latch must always agree.
    sta $2400
    sta $8000          ; Switch from FIXED code, never the window being changed.
    lda #$12           ; Argument in A; outer saves it then calls a second bank.
    .farcall outer     ; Linker generates a fixed-bank trampoline, not a local JSR.
    sta $2210          ; Returned A should be $86 (loaded from bank 1 data).
    sta $20            ; Show that result as MARIA BACKGRND.
    tsx                ; All trampoline stack frames must have been removed.
    stx $2211          ; Expected $FF.
    lda #$60           ; This bank-call example uses no graphics DMA.
    sta $3c
forever:
    jmp forever        ; Restored bank shadow/latch should both be zero.
* = $fffa
    .word reset, reset, reset ; No interrupting bank switches in this example.
