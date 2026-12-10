# mode320c

main.asm: 6502 source
game.a78: built cartridge

## Memory map
Linear: ROM $C000–$FFFF. SuperGame: switchable $8000–$BFFF, last bank fixed $C000–$FFFF.

## Conventions
Reset initializes the stack. IRQ/NMI vectors and DMA bank synchronization are the program's responsibility.
