; Fixed bank: switching code must not execute in the window it switches.
* = $c000
reset:
    sei
    cld
    ldx #$ff
    txs
    lda #1
    sta $8000
    lda $8000
    sta $2200
    sta $20
    lda #4
    sta $15
    lda $8001
    sta $17
    lda $8002
    sta $19
loop:
    jmp loop
