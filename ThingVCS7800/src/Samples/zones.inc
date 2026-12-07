; NTSC has 242 visible lines: fifteen 16-line zones plus one 2-line zone.
; A zone byte's low nibble is height minus one; no DLI or holey-DMA bits here.
* = $c400
dll:
    .byte 15, >list, <list ; Lines   0- 15; graphics page offset counts 15 down to 0.
    .byte 15, >list, <list ; Lines  16- 31.
    .byte 15, >list, <list ; Lines  32- 47.
    .byte 15, >list, <list ; Lines  48- 63.
    .byte 15, >list, <list ; Lines  64- 79.
    .byte 15, >list, <list ; Lines  80- 95.
    .byte 15, >list, <list ; Lines  96-111.
    .byte 15, >list, <list ; Lines 112-127.
    .byte 15, >list, <list ; Lines 128-143.
    .byte 15, >list, <list ; Lines 144-159.
    .byte 15, >list, <list ; Lines 160-175.
    .byte 15, >list, <list ; Lines 176-191.
    .byte 15, >list, <list ; Lines 192-207.
    .byte 15, >list, <list ; Lines 208-223.
    .byte 15, >list, <list ; Lines 224-239.
    .byte 1, >list, <list  ; Lines 240-241; never walk into uninitialized DLL memory.
