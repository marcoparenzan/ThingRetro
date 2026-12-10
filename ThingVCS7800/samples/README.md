# MARIA mode samples

Six small source projects exercise direct objects in 160A, 160B, 320A, 320B, 320C and 320D. Each has a main.asm, local atari7800.inc, asset and build manifest. The linker places DLL, display lists and graphics; the source initializes the stack, palette registers, DPP and CTRL.

From the ThingRetro root:

```powershell
dotnet run --project ThingVCS7800/src/ThingVCS7800.Cli/ThingVCS7800.Cli -- samples ThingVCS7800/samples/samples.json
```

Copy a project folder from src/ into the Studio project root shown on the Projects page. Open it and use F7/F5. Outputs are generated, not source-controlled. Tests build in isolated temporary directories, execute 120 frames, require no truncated DMA lines and compare framebuffer SHA256 baselines. These hashes pin the current emulator, not hardware accuracy.

- 160A: four two-bit pixels per byte (eight displayed pixels).
- 160B: two four-bit codes per byte; color codes span register palettes.
- 320A: eight one-bit pixels; foreground uses color entry 2.
- 320B: four interleaved two-bit pixels; cell transparency is shared.
- 320C: eight data bits combined with alternating color bits in the palette field.
- 320D: four pixels with shared color bits in adjacent pairs.

The patterns are deliberately small and static. They are not scrolling, animation, joystick, DLI or POKEY tutorials; the full sample set from the completion plan remains open. Palette approximation and initial-zone timing remain properties of the current core.
