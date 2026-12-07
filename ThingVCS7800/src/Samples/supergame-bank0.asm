; Physical bank zero: executable routine in the switchable $8000-$BFFF window.
.export outer          ; The linker needs an export to resolve .farcall outer.
* = $8000
outer:
    sta $2200          ; Record argument A=$12 before the nested call.
    .farcall inner     ; Visit bank 1, then automatically restore bank 0.
    sta $2201          ; Record inner's return value ($86).
    lda $2400          ; Prove that the nested call restored bank zero.
    sta $2202
    lda $2201          ; Return the value from bank 1 to the fixed-bank caller.
    rts                ; The trampoline restores the caller's original bank.
