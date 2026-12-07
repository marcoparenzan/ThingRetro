; Physical bank one: data and executable code can coexist in a switchable bank.
.export inner          ; Used by bank zero's nested .farcall.
* = $8000
inner:
    inc $2203          ; Observable marker: this bank's routine ran exactly once.
    lda color          ; Absolute load must see bank 1's own window.
    rts                ; Return through the fixed trampoline with A=$86.
color:
    .byte $86          ; Same bank-1 backdrop value as Templates.SuperGameExample.
