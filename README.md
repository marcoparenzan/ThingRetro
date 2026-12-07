# ThingRetro: Atari foundation

### Indirect MARIA maps

The map editor now supports indirect character objects with CWIDTH 1/2, character-byte references and palette runs. In Map mode enable `indirect`; CWIDTH 2 uses the selected byte and its successor. Save exports `.map.bin` and the eight `.chars.bin` scanline pages in addition to DLL/list/DMA files. Build/Run initializes CHARBASE and CWIDTH for the preview; project builds link the generated segments through the existing `graphics` manifest entry. This adds real indirect rendering, not complete visual parity with Thing64 ScreenEditor.

### MARIA sprite and animation editor

Create a file ending in `.sprites.maria.json` with the existing New file command. It opens the MARIA sprite editor, using the Thing64 SpriteEditor toolbar/gallery/animation/drawing arrangement. Sprite frames have explicit byte width, height, mode and palette. Pencil/Fill, Mirror (right-click for Flip), Slide, Clear, Undo, duplicate/rename/delete and palette editing are available. Animations list sprite references and play in browser previews at `Speed / 50` seconds per frame. Copy/Paste uses PNG clipboard access on localhost/HTTPS; paste quantizes to the sprite's existing approximate palette and requires exact dimensions.

Save writes the asset, assembler data/frame labels and per-frame DLL/display-list/DMA files plus placement metadata. Build/Run previews the selected static sprite through the real core; it does not generate a game's animation routine. The existing preview limits apply and unsupported layouts are rejected before writing. Advanced indirect maps, memory MARIA views and capture-as-asset remain outside this completed increment.

## Current Atari 7800 status

This summary describes the current implementation; the detailed increment notes below also include historical milestones.

### What works

- Desktop Computer with removable SALLY, MARIA, RIOT, TIA, cartridge and BIOS sockets; common monitor, audio and controller connections.
- Timed MARIA DMA and DLI, functional TIA/POKEY sound, two-button input and desktop WAV recording. Hardware accuracy is not certified.
- Studio projects with Monaco editing, assembly builds, Linear 16/32 KiB and SuperGame 64/128 KiB output, imported symbols and explicit farcalls.
- Binary/code section allocation, MARIA graphics linkage, collision checks and ROM layout diagnostics.
- MARIA 160A/320A tiles and static maps with per-cell palettes, PNG conversion, preview and captures.

### Structure

The Atari slice is `ThingVCS7800/src/ThingVCS7800.slnx`. It groups the board, Computer, shared web components, WebComputer, WebStudio and tests with their ThingVCS, ThingMOS and ThingRetroEmu dependencies. One-shot porting tools are excluded and must not be rerun.

### The physical model in code

Chips expose pinout contracts and sit in board sockets. Shared video/audio ports connect through cables; the web and desktop hosts do not introduce alternate emulation cores. Memory inspection uses detached RAM snapshots, not side-effecting I/O reads.

### Building and running

```powershell
dotnet build ThingVCS7800/src/ThingVCS7800.slnx -c Release
dotnet run --project ThingVCS7800/src/ThingVCS7800.Computer
```

### The Atari 7800 in the browser

Standalone WebComputer now uses Blazor WebAssembly with the same Atari core, browser exports and an AudioWorklet ported from Thing64. Its Release AOT site is published under `D:\Dev\BuildArtifacts\ThingVCS7800\web\wwwroot`; browser speed, sound and visual equivalence are not yet manually verified. The Studio's embedded Computer still uses the older Server path pending Phase 4 integration.

### The web studio

WebStudio runs at `http://localhost:5078`. Projects are server folders, normally `%USERPROFILE%\\ThingVCS7800\\Projects`. RalfAI is excluded from standard builds. Original Thing64 components remain the layout authority; visual equivalence has not been manually verified.

### Tests

Current validation: 436 Atari tests (including eight golden fixtures and performance regressions) and 152 web tests. Golden hashes pin present software behavior, not hardware truth. Local Summer Games is optional and is never redistributed.

### Known limits

Hardware timing/audio validation, PAL/NTSC review, LightGun, broader 2600 compatibility, browser performance/audio, debugger, animations and additional graphic editor modes remain open. The required `wasm-tools-net10` workload is installed and the repository-wide Release build succeeds. Clean compilation still exposes pre-existing Thing65 nullable/tracing warnings. See [USAGE.md](USAGE.md), [ARCHITECTURE.md](ARCHITECTURE.md) and [ROADMAP.md](ROADMAP.md).

ThingVCS contains Atari-family cartridge contracts. ThingVCS7800.A7800 is a development board scaffold following Thing64's chip/board separation. It uses the existing ThingRetroEmu `Socket<T>`, `VideoPort`, `MonitorCable`, `AudioPort` and `AudioCable`; no Atari-specific monitor or cable is introduced.

## WebComputer and WebStudio (first working foundation)

Two .NET 10 Blazor Server apps share `ThingVCS7800/src/ThingVCS7800.Web/ThingVCS7800.Web`. They reuse the Atari board, sockets and common RGB MonitorCable with BufferedMonitor. This is not WebAssembly: emulation runs on the local server, one scoped board per circuit.

In two terminals from repository root:

```powershell
dotnet run --project ThingVCS7800/src/ThingVCS7800.WebComputer/ThingVCS7800.WebComputer --no-launch-profile --urls http://localhost:7800
dotnet run --project ThingVCS7800/src/ThingVCS7800.WebStudio/ThingVCS7800.WebStudio --no-launch-profile --urls http://localhost:5078
```

Open http://localhost:7800 (Computer) or http://localhost:5078 (Studio). Computer uploads Atari ROMs and provides reset and bounded 10-frames/s execution; focus the canvas for arrows/Ctrl/Shift. Studio uses the Thing64 layout as the porting authority, with Atari branding and without Commodore drives/tapes/printers. Projects are folders on the server (`Studio:ProjectsFolder`); unsaved editor changes still need Save. Rename/delete are blocked while affected files have unsaved changes; deletion requires confirmation. Renaming folders updates open tabs and editor model keys, and deleting folders closes their tabs. Include paths and manifest references are not rewritten automatically. Build generates linear 16 KiB cartridges, runnable in the embedded Computer.

Studio includes PNG/hex inspection and a RAM-only Memory snapshot (I/O and ROM are unavailable, not read). **Capture** saves the displayed monitor as a PNG in the project's `captures/` folder. Preview entries can be opened or downloaded. Clear/Remove only clear the preview list; saved files remain in the project tree. Captures do not infer MARIA tiles, charset or screen codes. Capturing works through the embedded Computer or its own same-origin window; browser transport and visual parity still require manual validation.

The first graphics editor creates `.maria.json` tile sets using the existing new-set button above the file tree. It supports 160A 4×8 two-bit tiles, pencil/fill, mirror/flip/slide, undo, and a four-color approximate preview. Save writes the JSON and a sibling `.inc` (generated tile bytes). Palette/DLL setup and integration into the program remain manual; this is not a full sprite/animation editor. In the PNG viewer, **Make Atari graphics** now offers conversion to 160A using four initial colors ($00/$36/$86/$CE), with confirmation. Displayed pixel pairs are merged and quantized; PNG dimensions must be divisible by 8 and contain at most 256 tiles. A new `.maria.json` stores tiles in row-major order and their column count. The PNG is unchanged and existing tile assets are never overwritten. With a tile asset active, **Build/Run** generates a sibling `.preview.a78`: a synthetic NTSC linear cartridge that displays the tiles through the real MARIA core, including palette and display lists. Preview layouts are limited to 31 columns and 30 rows, with no silent cropping; this does not replace integration into a game.

Project builds now honor `target`, `source` and `output` in `thingvcs7800.json`. Sources can use `.include "tiles.inc"`; paths resolve relative to the including file and remain inside the project. Include depth is limited to 8, count to 64 and expanded source to 32 KiB. Other file-reading directives and assembly loops remain disabled. Errors in included files point to the original file/line, and a failed build preserves the previous cartridge.

No browser audio, USB, BIOS menu, composite decode or debugger/source maps yet. Other graphics modes remain unimplemented. **The default build excludes RalfAI and ImageSharp.** The assistant panel retains its position but is disabled; configuration alone cannot enable it. The legacy assistant is an explicit compilation opt-in (`-p:EnableRalfAiAssistant=true`) and still carries the vulnerability warnings below. When enabled, it uses the original Thing64 assistant panel with an Atari project context. Configure `Assistant__ConfigPath` to an existing RalfAI configuration outside the repository and optionally `Assistant__ContextKey` (default `thingvcs7800`). Without it, Send stays disabled. The assistant can read/write bounded project text files, build and request Run; unsaved editor changes block its writes/builds. Chat history lives under `.ralfai/` in the project. Attachments are limited to 512 KiB each. Real provider calls and browser chat interaction are not yet validated.

RalfAI.Core 1.0.6 comes from the local feed. For an opt-in restore: `dotnet restore ThingVCS7800/src/ThingVCS7800.WebStudio/ThingVCS7800.WebStudio -p:EnableRalfAiAssistant=true --configfile ops/nuget.config` (adjust the local feed path if needed). **Security limitation:** RalfAI brings ImageSharp 3.1.11 with known moderate/high vulnerability advisories. These warnings are not suppressed. A 3.2.0 override removed the audit findings, but its build requires a Six Labors license not available here; the override was removed rather than bypassing enforcement. Dependency remediation remains blocked pending a valid license or an alternative dependency strategy. Do not deploy this development Studio publicly. Tailwind/Monaco browser CDNs need internet access. Do not expose these development apps publicly: no authentication, quotas or production isolation. This is not a multi-tenant compiler sandbox. Desktop is unchanged.

## Verify

```powershell
dotnet build ThingVCS7800/src/ThingVCS7800.Tests/ThingVCS7800.Tests/ThingVCS7800.Tests.csproj
dotnet test ThingVCS7800/src/ThingVCS7800.Tests/ThingVCS7800.Tests/ThingVCS7800.Tests.csproj
dotnet test ThingNES/src/ThingNES.Tests/ThingNES.Tests/ThingNES.Tests.csproj
```

## Windows Computer

```powershell
dotnet run --project ThingVCS7800/src/ThingVCS7800.Computer -- [development.bin]
```

The Computer window uses the exact shared MonitorControl and VideoMenu classes used by Thing64: centered window, fill-docked monitor, Peripherals/Video menu and right-click actions. Insert/Eject are under Cartridge; Ctrl+O opens a raw ROM, F5 pauses and F2 resets through the monitor menu. Single-file .a78/.bin/.rom drag/drop is supported. A78 legacy versions 1–3 are accepted only for linear 16/32/48 KiB NTSC ROMs with zero mapper/expansion flags, joystick-or-disconnected controller metadata and no save peripheral. Header signature and big-endian payload size are validated; malformed or unsupported images leave the existing cartridge installed. A78 v4, PAL, bank switching and expansions are rejected, not guessed. It can also be hosted as an MDI child.

This is a **development Computer shell**, not a playable Atari emulator. MARIA now produces a provisional 320×242 NTSC backdrop raster from the BACKGRND register, through the shared VideoPort/cable. Choose **Peripherals → Cartridge → Insert backdrop test ROM** to run a real short 6502 program that writes the background color. A first functional display-list renderer now supports normal-header direct 160A objects, DLL zone offsets, palette indices, transparent pixels and bounded object traversal. **Insert direct-object test ROM** in the same Cartridge menu executes a CPU program with DLL, display list and graphics in the cartridge. Line graphics are captured at line start; this is not cycle-exact DMA. Extended headers and indirect 160A character graphics now use CHARBASE and CWIDTH (one or two data bytes per map entry). The Cartridge menu includes **Insert indirect-character test ROM**. 160B write mode is now supported: two line-RAM cells per graphics byte with MARIA bit-pair composition, high palette-bit selection and transparency. Extended headers latch write mode; subsequent normal headers retain it. **Insert 160B test ROM** is available in the Cartridge menu. Holey DMA now suppresses graphics reads using DLL-selected $8800/$9000 address masks, including indirect CHARBASE fetches. Suppressed data does not advance line RAM; indirect map reads still occur and CWIDTH pairs are gated together. SuppressedGraphicsFetches is exposed for diagnostics. DLI now pulses the logical MARIA NMI output when a DLL zone with bit 7 is loaded; the board connects it to the CPU NMI pin and reset clears it. The provisional pulse lasts eight master clocks. DisplayListInterrupts counts generated pulses. MARIA CTRL read modes 2 and 3 now decode each half-cell separately, providing functional 320A/B/C/D when combined with normal or 160B writes. **Insert 320C test ROM** is available in the same Cartridge menu. Read mode and palette are sampled at pixel output time. This still does not model DMA timing or CPU arbitration. Low RAM aliases $0040–$00FF ↔ $2040–$20FF and stack aliases $0140–$01FF ↔ $2140–$21FF now share canonical main RAM storage. Push/pull, JSR/RTS and repeated DLI/RTI are tested directly on the board. **Insert DLI test ROM** is available in the Cartridge menu; its NMI handler increments RAM while normal graphics continue. Full low I/O mirroring, deep-stack behavior below $0140 and hardware timing validation remain pending. Mapping reference: https://github.com/libretro/prosystem-libretro/blob/master/core/Memory.c. Diagnostics are exposed as UnsupportedLines/TruncatedLines counters in the core. Format reference: https://github.com/mamedev/mame/blob/master/src/mame/atari/maria.cpp. Palette conversion and active-dot timing are provisional. WSYNC is connected to CPU RDY; SALLY CPU slots now advance four master clocks normally or six on CPU accesses to the currently decoded TIA ($0000–$001F) and RIOT ($0280–$029F) windows. MasterClocks and SlowCpuAccesses expose timing; debugger/direct board accesses and MARIA reads do not charge CPU slow slots. Computer pacing consumes actual elapsed master clocks. These are functional access slots, not electrical phase-accurate clock generation; mirror windows and interleaved DMA remain pending. Computer now installs a Sally CPU adapter with a HALT pin; MARIA DmaBusy/WSYNC halt execution while the CPU core keeps sampling NMI. An estimated startup/header/graphics budget creates the occupied window, rounded to four master clocks and bounded to one scanline. Fetches still occur together at line preparation: this is functional cycle stealing, not interleaved or electrically accurate arbitration. LastDmaClocks exposes the estimated window. DMA traversal now stops at a 426-master-clock functional budget before extra header/map/graphics operations; overloaded lists keep HALT/WSYNC asserted to the next scanline and increment TruncatedLines. CWIDTH pairs are budgeted together. This bounds bus work but does not make fetch timing cycle-exact. TIA audio remains disabled. The monitor context menu now uses Thing64's shared ControlPortSelector for keyboard/USB joysticks and port swapping. Port 1 defaults to arrows. Directions are wired to RIOT SWCHA. Single-button fire is now wired to partial TIA inputs INPT4/5 ($000C/$000D), with VBLANK ($0001) D6 latching. Arrows + Ctrl and numeric keypad fire use the same simulator as Thing64. Native two-button 7800 controls, analog inputs, TIA audio/video and full decode remain unimplemented. Mouse/paddles options are hidden because they are not supported by this board. The Computer now installs a functional RIOT 6532 with port direction/latches, internal RAM and interval timer in its own socket; board registers $0280-$029F route to it and IRQ reaches the CPU. RIOT PA7 edge detection is now implemented with selectable polarity, independent flag/IRQ and clock sampling of the effective pin level (including output direction). Flag reads acknowledge the edge flag; timer reads acknowledge the timer flag. Full mirroring and native two-button cabling remain pending. Sub-cycle edge timing is not modeled. Timer behavior currently has synthetic test coverage only, not external diagnostic validation. No C64 keyboard, IEC drives or Commodore-specific peripherals are copied into Atari. A compatible development ROM can execute on the CPU scaffold; commercial-game compatibility is not claimed. UI and audio-device behavior still need manual Windows verification.

The board is a library, not a playable emulator. Insert a MOS6502-compatible development CPU and LinearCartridge in the exposed sockets, Reset, then Tick. Main RAM at $1800-$27FF and raw linear ROM are implemented; unmapped reads retain the transaction-level open bus. This is not yet a complete Atari 7800 memory map or a SALLY implementation.

NES now exposes Video and VideoSource and presents frames through the shared video port. A MonitorCable can connect the same RGB or composite monitor used by Thing64. The existing NES desktop still uses its previous direct framebuffer path; audio migration is pending.
