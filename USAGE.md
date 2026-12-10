# ThingRetro usage

## Atari Studio: RalfAI and external assembly sources

All three Studios (Thing64, Thing65 and 7800) now reference RalfAI.Core 1.0.8 from the local feed. RalfAI is enabled by default in the 7800 Studio. Provider credentials remain required; `-p:EnableRalfAiAssistant=false` builds without the assistant.

Assembly sources default to `.asm`, `.s`, and `.a65` (case insensitive). No `main.asm` is required. With a manifest, `source` selects the build entry. Without a manifest, Build uses the active recognized source or the only discovered source; ambiguous folders require an explicit selection.

Example `thingvcs7800.json`:

```json
{
  "target": "Atari7800",
  "source": "src/game.s",
  "output": "game.a78",
  "editor": {
    "startupFile": "src/game.s",
    "sourceExtensions": [".asm", ".s", ".a65"]
  }
}
```

`startupFile` is the file opened initially, not a replacement for the build entry. Custom extensions replace the defaults. Configure `Studio:ProjectsFolder` to the parent directory of existing projects: folders are opened in place without renaming or copying sources, even without a Thing manifest. Add a manifest to explicitly select an entry when needed. On the Projects page, expand **Import existing project**. Enter an alias and an existing folder path on the Studio server. Leave Source empty to preserve the existing manifest, or provide a relative `.asm`, `.s`, or `.a65` source to explicitly create a new manifest. Registration persists in `.external-projects.json` under the projects root; sources are edited in place. This is a trusted local Studio feature, not a browser upload. Opening `.s` does not translate unsupported assembler dialects or external build systems. The same optional `editor.sourceExtensions` and `editor.startupFile` settings are now supported in `thing64.json` and `thing65.json`. Their existing output lists retain build/run ordering and BASIC tokenization. All three Studios now provide the same **Import existing project** form. Thing64/Thing65 accept an optional assembly or BASIC entry and generate their existing `outputs` manifest format; a new Thing65 manifest explicitly selects CPU 4510. Existing manifests are never overwritten.


## Atari 7800: snapshot-derived MARIA assets (plan7g, bounded subset)

Open **Memory**, take **Snapshot**, select a DLL scanline budget (default **8**, range **1–312**), then click **Export snapshot MARIA**. This exports from the *last detached browser snapshot*, not from the screen PNG and not from a new live read. DPPH/DPPL latches select the DLL. The Captures panel shows the latest assets and an always-saved report; all exports remain in the project tree under `captures/snapshot-maria-<time>-<guid>-NN.maria.json` and `.report.txt`. The existing PNG **MARIA asset** action still performs its separate lossy conversion.

Supported extraction is deliberately narrow: complete **eight-row direct or indirect objects**, **1–32 expanded graphics bytes wide**, one known mode per zone, in **160A/160B/320A/320B/320C/320D**. Indirect objects read each code once from `graphics + index` in detached memory, then fetch `CHARBASE * 256 + code + (zoneOffset - row) * 256`. Captured CTRL bit 4 selects CWIDTH1 (one byte per code) or CWIDTH2 (that address and address + 1). Codes are neither scaled nor ORed with CHARBASE; a CWIDTH2 second byte can carry into the next page. CWIDTH1 supports up to 32 codes; CWIDTH2 up to 16. Expanded bytes are saved as ordinary direct tiles, not a speculative indirect map/character bank. Extended headers establish write mode; short headers may inherit a mode established earlier in the bounded DLL walk, but the initial inherited mode is unknown and never guessed. Each object becomes a one-row tile map with original graphics bytes, eight original palette latch groups, shared BACKGRND and the object's active palette. Rows follow MARIA's descending zone offset. No PNG quantization, decoding/re-encoding, padding, unavailable-byte zero fill or speculative address wrapping occurs. X and source addresses are report provenance, not reconstructed layout. CTRL color-kill is not baked into the captured palette bytes.

Skipped with reports: holey DMA, mixed/unknown-mode zones (including unsupported read mode or uncertain initial inherited write mode), heights other than eight, zones cut by the selected budget, indirect expanded lengths above 32 bytes, out-of-range/unavailable map or graphics bytes, incomplete DLL/display-list parsing, and output beyond **16 assets / 4096 expanded graphics bytes**. A malformed/incomplete list causes the entire walk to produce report only. Reports are bounded; long per-object detail is explicitly truncated. Only derived assets/report cross Blazor interop; raw memory and validity stay in the document. Server validation checks every asset before writing; generated names and exclusive `CreateNew` writes never overwrite existing files.

This is **best effort asset recovery**, not a frame reconstruction. Captured CHARBASE, CTRL and palette latches are assumed constant for the exported rows; raster uncertainty is reported, not silently resolved. Midframe timing, raster/DLI palette, CHARBASE or CTRL changes, clipping, DMA timing/truncation, holey transparency and compositing cannot be inferred reliably from these snapshots. The export may contain nothing but an honest report. For DLLs starting with a non-eight-row zone, increase the budget to include later complete zones; this does not guarantee exportability. Inspect Memory's Display list view first if needed.


## Atari 7800 Studio: advanced MARIA PNG conversion (plan7e)

Use the existing **Make graphics** action in ImageViewer or on a saved capture. No toolbar/layout changes are required. The mode dialog lists **160A, 160B, 320A, 320B, 320C, 320D**; ImageViewer's current mode seeds the dialog. The next dialog accepts four comma-separated choices:

```text
0, 1, none, fixed                     # exact existing defaults
20, 1.2, FloydSteinberg, approximate   # opt-in adjustments/dither/palette
```

Brightness is an integer **-255…255** (default 0); contrast is finite **0…4** (default 1). Dithering choices are `none` / `FloydSteinberg`; palette choices are `fixed` / `approximate` (case-insensitive). Invalid browser entries retry; the server validates again. Cancel at either chooser or decline final confirmation: **no asset is written**. The confirmation includes settings and, for captures, original/target dimensions and explicit opt-in to any whole-image nearest-neighbor resizing. Source PNGs are never modified. Ordinary conversion refuses an existing mode-named `.maria.json`; capture conversion creates a unique `-1`, `-2`, … suffix using exclusive file creation. These policies are unchanged.

### Algorithm and limits

- All-default options use the original converter verbatim, including tile bytes, palettes, quantization counts and transparent-pixel behaviour. Advanced processing is opt-in and can change output even where brightness/contrast are the only selected adjustments.
- For advanced processing, each opaque RGB channel becomes `clamp(roundAwayFromZero((channel - 127.5) * contrast + 127.5 + brightness), 0, 255)`. Alpha below 128 is background and hidden RGB is ignored. Advanced conversion forces affected hardware cells to transparent/background; in paired/shared-cell modes this may also remove a neighbouring opaque pixel. Transparency neither receives nor emits dither error.
- **Approximate palette**: map every adjusted opaque pixel to the nearest of the 256 colors returned by the current `Maria.ApproximateArgb`, using squared RGB distance and lowest Atari byte on ties. Count a bounded 256-bin histogram; rank by descending count, then ascending Atari byte. Keep background `$00`, skip duplicate RGB/background colors, and fill up to three foreground slots in rank order. For 320A fill only slot 2 (one foreground). Unfilled slots retain initial values. This is a deterministic, single-palette frequency heuristic, **not** median cut, a globally optimal palette, perceptual matching, per-tile palettes, or packed-mode slot-layout optimization. Packed modes can still quantize a solid selected color because positions share attributes/use different slots.
- Quantization exhaustively evaluates all 256 possible bytes against this mode's rendered display pixels and chooses the minimum squared RGB residual (lowest byte on ties). This guarantees actual packed-mode representability, including 320D shared pair bits and MARIA transparent-cell rules.
- **FloydSteinberg** is a byte-constrained adaptation: scan the entire display image left-to-right/top-to-bottom, score each candidate byte while simulating within-byte rightward error, then diffuse the chosen byte's residuals with right/down-left/down/down-right weights **7/16, 3/16, 5/16, 1/16**. Error-adjusted channels are clamped before quantization. Error crosses tile boundaries; edges and transparent samples discard incoming error. Shared bytes are selected jointly, not as independent pixel codes, so this is not identical to unconstrained per-pixel Floyd–Steinberg and cannot guarantee lower error for every image.
- Strict conversion still requires height divisible by 8 and width divisible by 8 for 160A/320A/320C or 4 for 160B/320B/320D; **1–256 tiles**, no silent cropping/resizing. Only the capture-confirmed fitting path may resample. Palette approximation remains tied to the emulator preview colors, not a measured television palette; palette/DLL integration in assembly is still manual.

The Build library exposes the same settings via `MariaImageConverter.Convert(image, mode, options)` / `Save(project, source, mode, options)` with `MariaConversionOptions`; no additional packages are needed.


## Verified Atari 7800 teaching samples

`ThingVCS7800/src/Samples` contains the teaching assembly sources and shared display includes. Manifests and the ten-entry index live in `ThingVCS7800/src/Samples/manifests`; those manifest directories alone are **not** complete buildable projects. Stage them first into a new folder (the script refuses existing destinations):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File ThingVCS7800/tools/Stage-Samples.ps1 -OutputRoot "$env:TEMP\Thing7800Teaching"
dotnet run --project ThingVCS7800/src/ThingVCS7800.Cli/ThingVCS7800.Cli -- build "$env:TEMP\Thing7800Teaching\backdrop\thingvcs7800.json"
```

For Studio, choose a fresh subfolder under its configured Projects root as `OutputRoot`, then open an individual staged project and Build/Run. Staging copies the matching entry source, common `.inc` files, distributed `atari7800.inc`, and all four SuperGame bank sources; it does not build or install anything.

| Sample | Purpose |
| --- | --- |
| backdrop | Solid MARIA background, no DMA |
| dll | Direct object and a full-height display-list list |
| sprites160a | RAM display list; joystick moves a 160A sprite |
| charmap | Indirect character map, one-byte character width |
| mode160b | Extended 160B object |
| mode320 | 320A display control example (not all 320 variants) |
| dli | MARIA NMI/DLI handler changing backdrop; `$2200` counts interrupts |
| joystick | Polls directions, native buttons and console switches into `$2200`–`$2205` |
| tia-sound | Two TIA voices: tone and polynomial noise |
| pokey | POKEY at $4000: tone initialization, tested retuning and muting |
| supergame | Four 16 KiB banks, nested far calls; result `$86` at `$2210`, restored stack `$FF` at `$2211` |

`SampleTests` stages the real manifests and sources into temporary `Project` folders, uses the shared Build library, and runs each cartridge for 120 NTSC frames with zero truncated MARIA DMA lines on every frame. It also checks visible output, DLI execution and SuperGame return/stack/bank state. This is synthetic core verification, not hardware timing certification, browser interaction acceptance, or listening validation of audio.

```powershell
dotnet build ThingVCS7800/src/ThingVCS7800.Web.Tests/ThingVCS7800.Web.Tests/ThingVCS7800.Web.Tests.csproj -c Release
dotnet test ThingVCS7800/src/ThingVCS7800.Web.Tests/ThingVCS7800.Web.Tests/ThingVCS7800.Web.Tests.csproj -c Release --no-build --filter FullyQualifiedName~ThingVCS7800.Web.Tests.SampleTests
dotnet test ThingVCS7800/src/ThingVCS7800.Web.Tests/ThingVCS7800.Web.Tests/ThingVCS7800.Web.Tests.csproj -c Release --no-build
```

**POKEY projects:** set `"pokeyAddress": 16384` ($4000) with `Linear` 16/32 KiB or `SuperGame` 64/128 KiB. This is a cartridge capability, not a separate mapper. `SuperGameRam` with POKEY and other POKEY addresses are rejected. Omitted/zero means no POKEY, preserving old builds. The `pokey` sample uses the chip for a tone; tests check captured PCM near 999 Hz, retuning near 499 Hz and silence after muting/filter settling. These measurements verify the implemented model, not hardware or browser listening. All eleven samples are staged without overwrite by `ThingVCS7800/tools/Stage-Samples.ps1`; its isolated smoke test passed. This collection does not complete the overall completion plan.


## MARIA memory inspection

Capture a memory snapshot from the Computer, then choose **MARIA inspection** in Memory: **Palettes / registers**, **DLL / display lists**, or **Graphics bytes / pixels**. DLL inspection can use captured DPPH/DPPL and a bounded scanline budget. Graphics starts at the navigation address; select mode, palette, byte width, rows and stride. Unknown bytes appear unavailable rather than zero. Colors are approximate; these views do not read live I/O, resolve indirect graphics into a full frame, or reproduce mid-frame register changes.

## Studio capture → MARIA asset

In the Captures panel, choose **▦ MARIA asset** on a saved PNG, then select 160A/B or 320A/B/C/D. Before conversion, the confirmation shows the **original and target pixel dimensions**. If fitting is needed, accepting explicitly opts in to a **lossy nearest-neighbor resize of the whole image, without cropping**, followed by the existing fixed-palette quantization. Cancel either dialog to write nothing. Accepted assets open in the MARIA editor; output is saved beside the PNG, with `-1`, `-2`, … suffixes on collisions. The original PNG and existing assets are never overwritten.

Fit targets are tile aligned, at most **256 tiles, 31 columns and 30 rows**, so they also fit the synthetic MARIA preview. The fitter computes a uniform continuous downscale, then chooses the feasible aligned rectangle closest to it by relative squared distance on both axes. Aspect ratio is approximate because of tile alignment; very small images may need expansion to one tile. Nearest-neighbor sampling retains source ARGB (including transparency) before the strict converter applies its existing transparent/background rules.

| Mode | Display pixels per 8-line tile | 320×242 capture target |
| --- | --- | --- |
| 160A, 320A, 320C | 8 | 144×112 (18×14 = 252 tiles) |
| 160B, 320B, 320D | 4 | 100×80 (25×10 = 250 tiles) |

This fit is opt-in and specific to the capture action. The normal ImageViewer and strict converter APIs retain their alignment/256-tile errors and do not implicitly resize. Palette/DLL integration remains manual. Automated Release/bUnit coverage verifies this flow; it has not been browser-tested.

## Indirect MARIA character maps

In a `.maria.json` asset, enter **Map** mode and enable **indirect**. Choose **CWIDTH** 1 or 2. Each cell references a byte-column tile; CWIDTH 2 also reads the immediately following tile, so the last tile cannot be used as a two-byte character. Paint cells with the existing tile/palette pen. References and deletion of used bytes are guarded; Undo preserves the configuration.

Save generates `.map.bin` character codes, `.chars.bin` with eight 256-byte pages (rows reversed for offset 7→0), and the usual `.dll.bin`, `.dl.bin`, `.dma.bin`, `.display.json` and `.layout.inc`. Map codes are also embedded after the display-list terminators in the list segment, so the linker can include the whole layout without an extra manifest section. Palette changes produce separate indirect objects within the zone.

The generator requires a rectangular map, at most 31 columns/30 rows, eight palette runs per row and 160 line-RAM cells. CWIDTH 2 further limits horizontal capacity. CHARBASE must be page-aligned, fit its bank and avoid enabled holey-DMA suppression on used bytes. Unsafe explicit placement is rejected, not silently relocated. The synthetic preview configures CHARBASE and CTRL; a project program must set `CHARBASE` from the linked `<name>_graphics` address, the DLL pointer and the generated CTRL/CWIDTH value itself. Generation targets the current 242-line NTSC viewport, not PAL hardware validation.

## MARIA sprite sheets and animations

1. In the file tree, use **New file** and name it `hero.sprites.maria.json`.
2. Open it. Use **New** to choose a label, width in bytes, height in scanlines and mode; **Duplicate** clones the selected frame. Labels must be unique assembly identifiers.
3. Paint with Pencil/Fill. Mirror's right-click performs Flip; Slide wraps. Undo restores the complete sheet.
4. Choose palette 0–7; the color swatches open the approximate Atari picker. Background is shared.
5. **Animation** creates a sequence from the selected sprite. Add/remove frames and set speed 1–255, in units of 1/50 second. Browser previews play automatically; emulator animation code remains the program's responsibility.
6. **Save** writes `.inc` labels/data and `<stem>.<index>.dll.bin`, `.dl.bin`, `.dma.bin`, `.display.json` for each sprite. Each frame's placement is independent; these files are not automatically linked as one animated cartridge.
7. **Build/Run** previews the selected frame. Clipboard Copy/Paste requires browser permissions on localhost or HTTPS, accepts PNG and rejects dimension mismatches without cropping. Quantization uses the current sprite palette, not an inferred palette.

Sheets support 1–64 sprites, 1–31 bytes wide and 1–240 lines, at most 64 KiB of raw data and 64 animations. Preview/export via the current tile-backed layout is additionally bounded to 256 tiles per sprite; a larger sprite is rejected for that operation. This is not an unrestricted allocator. Existing `.maria.json` tile/map assets remain unchanged.

## Latest Atari browser verification

The former Monaco initialization failure is fixed. Real Edge/CDP acceptance now creates the Display project, opens main.asm, builds and runs it, and confirms nonblack pixels in the iframe. It uses an isolated temporary project folder and never modifies your existing projects. The deterministic initialization-race regression also passes.

To run the application from the repository root:

```powershell
.\ThingVCS7800\tools\Start-Studio.ps1
```

Open http://localhost:5078. To reproduce the automatic browser workflow, run `dotnet msbuild ThingVCS7800/tools/Verify-Studio.proj -t:CaptureBrowser`. The image `D:/Dev/BuildArtifacts/ThingVCS7800/validation/studio-run-verified.png` is from the real browser run. Earlier failure entries below are retained as diagnosis history, not current acceptance status. This does not validate audible output, gameplay or all advanced editor features.

## Real browser acceptance

`dotnet msbuild ThingVCS7800/tools/Verify-Studio.proj -t:CaptureBrowser` uses installed Edge DevTools Protocol, not a fixed virtual-time screenshot. With Release Studio already built and the Computer already published, run the narrower `dotnet msbuild ThingVCS7800/tools/Verify-Studio.proj -t:Screenshots` (no browser downloads or republish). It validates image loading and standalone WASM canvas, then creates a Display project through the UI, opens Monaco, performs F5 Build/Run, and inspects a real memory snapshot/DLL. Existing screenshots remain under `D:/Dev/BuildArtifacts/ThingVCS7800/validation`.

**Snapshot export acceptance passed with the actual Screenshots target.** After retaining those original checks, the probe changes only the Smoke-owned temporary project's source to a controlled eight-row indirect Display fixture (direct Display generates one-row zones, which are intentionally not exportable). Studio builds/runs this fixture normally; Memory → Snapshot → Export snapshot MARIA captures and exports through the actual browser pipeline. The probe checks the Captures links against real `.maria.json` and `.report.txt` files, verifies exact graphics bytes and all eight original palette latches, opens the asset's loaded tile editor/preview, then opens the saved provenance report in Monaco. No snapshot/store injection or user-project modification occurs. Projects and the temporary Edge profile are deleted after the check.

Additional screenshots: `studio-memory-verified.png`, `studio-snapshot-export-verified.png`, `studio-snapshot-asset-verified.png`, and `studio-snapshot-report-verified.png`. Readiness waits are bounded with stage/page diagnostics; JavaScript exceptions and console errors fail acceptance (Edge's own native stderr warnings are not page-console errors). Smoke also runs the 10 BrowserCheck xUnit isolation/file-validation cases; they can be run independently with `dotnet test ThingVCS7800/src/ThingVCS7800.BrowserCheck.Tests/ThingVCS7800.BrowserCheck.Tests -c Release`. HTTP-only readiness or a screenshot alone is not export acceptance. Audio, gameplay and other editor workflows remain outside this check.

## Atari hardware assistance in Monaco

Hover and completion now include every register from the project's distributed `atari7800.inc`, with address and a brief description. `BACKGRND`, for example, displays `$0020`. This metadata is generated from the embedded include at application startup, so register addresses cannot drift between the include and the editor. Build warnings display yellow and errors red. Actual mouse/hover interaction still requires browser acceptance.

The current asset-v2 codec supports 160A/160B/320A–D, with preview tests against the core. 320D pixel pairs share color attributes; this is an encoding constraint, not an arbitrary editor restriction. See the remaining-plan entries in ROADMAP before treating this as a completed sprite/animation tool.

## Atari command line

The CLI uses the same build library as Studio:

```powershell
dotnet run --project ThingVCS7800/src/ThingVCS7800.Cli/ThingVCS7800.Cli -- build ThingVCS7800/examples/supergame/thingvcs7800.json
dotnet run --project ThingVCS7800/src/ThingVCS7800.Cli/ThingVCS7800.Cli -- inspect ThingVCS7800/examples/supergame/game.a78
dotnet run --project ThingVCS7800/src/ThingVCS7800.Cli/ThingVCS7800.Cli -- asm path/to/main.asm path/to/main.bin
```

`asm` produces raw assembler bytes plus a `.labels` file, not an A78 header; use `build` for complete cartucce and includes. `run file.a78` requires `THINGVCS7800_COMPUTER` set to a desktop Computer executable. CLI package is at `D:\Dev\NuGetLocalFeed\ThingVCS7800.Cli.1.0.0.nupkg`; it has not been globally installed. New Studio projects include a local copy of `atari7800.inc` and README.

For repeatable Release validation including HTTP endpoints:

```powershell
dotnet msbuild ThingVCS7800/tools/Verify-Studio.proj -t:Verify
```

This starts a temporary Studio on port 15078 and stops it after the HTTP checks. It is not a visual browser test.

## Atari Studio: verified local preparation

From the ThingRetro root, in PowerShell:

```powershell
.\ThingVCS7800\tools\Start-Studio.ps1
```

This builds the Atari solution, runs its tests, publishes the WASM Computer with AOT, then starts Studio at `http://localhost:5078`. The standalone Computer is served at `http://localhost:5078/computer/`. Stop with Ctrl+C. The workload must already be installed; the script does not install tools or change package sources.

Use `-NoStart` to prepare and validate without starting a server, `-Port 5079` for another port, or `-Artifacts D:\OtherFolder` to change the external output location. `-SkipTests` explicitly skips test execution and should not be used for acceptance. Build/test/publish logs and TRX reports go to the artifact folder's `logs` directory. The script stops on a failed command. Its `-NoStart` path has been executed successfully; browser interactions remain unverified.

## Installation and Atari development prerequisites

**Latest workload status:** following explicit owner authorization, `wasm-tools-net10` was installed successfully from the official source using `dotnet workload install wasm-tools-net10 --source https://api.nuget.org/v3/index.json`. Workload metadata is 11.0.100-rc.3.26524.4, with .NET 10.0.14 packs. The older local-feed failure below is retained as history. Atari and whole-repository Release builds now pass. Thing64/Thing65 WebComputer Blazor references are aligned to cached version 10.0.11; restore succeeded using only `D:\Dev\NuGetLocalFeed` and the existing package cache. No framework retarget was performed. The Thing65 memory-capture format mismatch is fixed and its suite now passes (546 passed, 258 skipped); see ROADMAP for validation limits.

- Use a .NET 10 SDK and keep existing projects targeting `net10.0`. A repository-wide retarget is outside the completion plan.
- The desktop Computer requires Windows; WebStudio and the current WebComputer use Blazor Server, not WebAssembly.
- From the repository root, build the Atari slice with `dotnet build ThingVCS7800/src/ThingVCS7800.slnx -c Release`.
- Studio projects are local server folders, by default `%USERPROFILE%\\ThingVCS7800\\Projects`; set `Studio:ProjectsFolder` to change the root.
- The whole repository also includes Thing64/Thing65 WebAssembly hosts. Under the selected .NET 11 SDK they require `wasm-tools-net10`, now installed from the owner-authorized official source. The earlier local-feed attempt failed and rolled back; the later official installation succeeded. Keep the existing `net10.0` targets.
- No BIOS or commercial game ROMs are supplied. Use local owner-provided images only.
- Package additions must use the local feed `D:\\Dev\\NuGetLocalFeed`; no package or workload was added in this increment.
- Verification status and unresolved requirements are tracked in [ROADMAP.md](ROADMAP.md); internal design is in [ARCHITECTURE.md](ARCHITECTURE.md).

## Atari performance benchmark

```powershell
dotnet run --project ThingVCS7800/src/ThingVCS7800.Bench/ThingVCS7800.Bench -c Release --no-restore
```

Measures seven built-in 7800 fixtures and optional root Summer Games for 600 frames after a 30-frame warm-up. Reports wall fps, nominal 60/50 Hz real-time ratio, Board.Tick calls, master clocks, thread allocations and process GC counts, plus process CPU seconds, CPU/wall cores used and CPU-normalized fps. CPU-normalized fps is not a real-time throughput claim; process CPU includes runtime threads and uses coarse OS accounting. Default report: `D:\Dev\BuildArtifacts\logs\vcs7800-bench.txt`. Pass `-- --pal --output=D:\Dev\BuildArtifacts\logs\vcs7800-bench-pal.txt` for a separate PAL run. PAL forcing measures that configuration, not game compatibility. Run benchmarks without concurrent builds/tests; profiling changes timing. Missing local ROM is reported as skipped, never downloaded.

Repeatability and CPU/wall comparison:

```powershell
dotnet run --project ThingVCS7800/src/ThingVCS7800.Bench/ThingVCS7800.Bench -c Release --no-build --no-restore -- --repeat=3 --output=D:\Dev\BuildArtifacts\logs\vcs7800-bench-cpu-wall.txt
```

Add `--pal` and choose a separate report path for PAL. Use `--only=Summer` to measure just the available local Summer Games fixture. Each repetition uses a fresh machine and 30 warm-up frames; even rounds reverse fixture order. Invalid/empty options or no matching fixture return exit code 1. Process CPU/wall is measured in cores, not percentage of all CPU cores; it does not identify frequency changes or background-load causes.

## Browser host migration status

BrowserMachine and the version-1 detached memory snapshot are now connected to the standalone WASM exports. Snapshot layout is documented in ARCHITECTURE. The local Release AOT static site is `D:\Dev\BuildArtifacts\ThingVCS7800\web\wwwroot`; serve that folder over HTTP, not file://. The development WebComputer command below serves the standalone app; development execution is not proof of the published AOT build's speed. WebStudio's embedded Computer still uses Server emulation until Phase 4. Browser audio/speed/visual/manual checks are not done.

## Atari 7800: WebComputer / WebStudio

- WebComputer: `dotnet run --project ThingVCS7800/src/ThingVCS7800.WebComputer/ThingVCS7800.WebComputer --no-launch-profile --urls http://localhost:7800`
- WebStudio: `dotnet run --project ThingVCS7800/src/ThingVCS7800.WebStudio/ThingVCS7800.WebStudio --no-launch-profile --urls http://localhost:5078`

Use two terminals and open the respective URLs. In WebComputer, open Peripherals to load a cartridge or insert the demo. The checkbox permits only the known Summer/Winter Games RAM corrections, not other legacy fallbacks. Click the monitor to use arrows/Ctrl/Shift. Run advances at 10 frames/s nominally, not real-time emulation; Frame and Reset are explicit commands.

Studio projects are server folders, normally `%USERPROFILE%\ThingVCS7800\Projects` (override `Studio:ProjectsFolder`). Save writes the editors; Build/Run uses `thingvcs7800.json`. Use locally only; browser audio and advanced debugging remain unimplemented.

### Build and MARIA assets

- Linear: `romSize` 16384 (default origin `$C000`) or 32768 (origin `$8000`).
- SuperGame / SuperGameRam: `banks` lists four or eight physical 16 KiB sources. Selectable banks start at `$8000`; the final fixed bank starts at `$C000`. `source` is still required; if supplied, `romSize` must match the bank count. Reset is obtained from `reset` in the final bank; the program supplies NMI/IRQ vectors.
- `.export name` / `.import name` resolve symbols across banks in two passes. Exports must identify ROM addresses in their owning bank; duplicate exports, unresolved imports and unstable addresses are rejected. The log reports the physical bank, payload offset and CPU address.
- A normal `JSR` never switches banks. Use `.farcall name` for the generated fixed-bank trampoline, following the ABI documented below: reserve and initialize its RAM state, keep handlers fixed and preserve the stack contract. Bank switches also affect MARIA DMA; the trampoline does not synchronize graphic fetches.
- Do not use imported addresses to determine assembly size, origin or conditional layout: the first pass uses provisional addresses.
- `.include "tiles.inc"`: textual include relative to the source and confined to the project.
- `.incbin "tiles.bin"`: 1–4096 binary bytes relative to the source, with a 32 KiB expanded-text limit per bank. No offset/slice, external imports or assembler loops.
- Editor and PNG conversion: 160A (pixel pairs/four colors) or 320A (individual pixels/two colors), using an approximate palette. Save generates `.maria.json`, `.inc`, `.bin`, `.rows.bin` and `.layout.inc`. `.bin` is tile-major; `.rows.bin` is scanline-major with zero padding. Layout includes contain constants, not addresses or DLL data.

### Mappe MARIA e palette per cella

Un `.maria.json` può contenere `Cells`, lista row-major di `{ "Tile": 0, "Palette": 1 }`. `Columns` è la larghezza della mappa; l'altezza deriva dal numero di celle. Senza `Cells` resta la disposizione precedente: tile consecutivi, palette attiva unica. Le celle possono riutilizzare lo stesso tile. Indici validi: tile della libreria, palette 0–7; massimo 930 celle. Lo sfondo resta condiviso.

Nell'editor clicca la scritta **Tile XX** per passare alla modalità Map (crea la mappa iniziale dalla libreria). Seleziona il tile nella galleria e la palette con `look: palette`; click sinistro dipinge la cella, destro raccoglie tile/palette. Undo ripristina la mappa. In modalità Map, columns/rows e **Resize map** modificano le dimensioni conservando le coordinate; le nuove celle usano tile/palette della penna. Una riduzione richiede **Confirm crop cells**, con **Cancel crop** per annullarla. Fill riempie celle con uguale tile e palette, senza superare i confini della mappa. Mirror/Flip/Slide spostano le celle, Clear le riempie con la penna; Invert resta un'operazione dei pixel e viene rifiutata in Map. Undo ripristina celle e dimensioni. Il porting completo dello ScreenEditor Thing64 e il confronto visivo restano aperti.

Save, esportazione per scanline, Build/Run preview e `graphics` nel manifest usano le celle e le loro palette. Il generatore unisce celle adiacenti con la stessa palette in oggetti diretti. Limiti: 31 colonne, 30 righe di tile, massimo otto gruppi di palette per riga; non taglia i dati. Senza placement esplicito la grafica segue le liste, allineata a 256 byte (con la vecchia disposizione resta `$CA00`). Se segmenti o padding holey non entrano nella ROM, la generazione fallisce. Una mappa statica non aggiunge ancora animazioni, scrolling o modalità oltre 160A/320A.

### Sezioni di codice rilocabili

Per SuperGame/SuperGameRam aggiungi nel manifest:

```json
"codeSections": [
  { "name": "logic", "source": "logic.asm", "alignment": 256 }
]
```

Il sorgente del modulo non deve impostare l'origine. Può dichiarare `.export routine`, `.import simbolo` e `.farcall routine`. Il linker misura il modulo, sceglie il primo intervallo libero allineato nei banchi selezionabili, lo riassembla all'indirizzo assegnato e lo collega agli altri sorgenti. `bank` opzionale forza il banco, anche quello fisso; senza `bank` il banco fisso è escluso dalla scelta automatica. Max 16 moduli, contigui, non suddivisi tra banchi. I sorgenti `banks` restano il punto di avvio con origini esplicite; vettori e handler interrupt vanno mantenuti nel banco fisso.

Dati/grafica vengono posizionati prima dei moduli. Sono rispettati byte già emessi, allineamento, vettori e area farcall. Il report indica nome, banco, intervallo e dimensione del codice. Gli export hanno indirizzo e suffisso `_bank` tramite `.import`, e le farcall vengono risolte dopo la disposizione finale. Simboli locali devono essere unici tra moduli finiti nello stesso banco: non ci sono ancora namespace automatici.

Non usare import o valori dipendenti dall'origine per scegliere dimensioni/condizioni di assemblaggio; i cambi di dimensione e di occupazione sono rifiutati. Branch verso simboli esterni non sono supportati in modo generale: usa chiamate o salti espliciti. I moduli non sono ancora supportati in Linear. Questo non modifica l'analisi prudenziale dei JSR e non aggiunge animazioni/scrolling o altre modalità MARIA.

### Sezioni e grafica collegate nella ROM finale

Nei manifest Linear/SuperGame/SuperGameRam puoi aggiungere sezioni binarie (massimo 32, ciascuna 1–16384 byte):

```json
"sections": [
  { "name": "tiles", "file": "tiles.bin", "bank": 1, "alignment": 256 }
]
```

L'allocatore cerca il primo intervallo libero nel banco indicato; `address` opzionale forza un indirizzo CPU (decimale JSON). Allineamento: potenza di due, 1–4096. Le posizioni esplicite precedono quelle automatiche. Il codice rimane nei sorgenti `banks`, con origine esplicita: per il codice rilocabile e la scelta automatica del banco usa `codeSections`, descritto sopra.

`.import tiles` rende disponibili sia `tiles` (indirizzo CPU) sia `tiles_bank` (numero fisico del banco), utilizzabile ad esempio con `lda #tiles_bank`. Lo stesso suffisso vale per i simboli esportati dai sorgenti. Non dichiarare un simbolo omonimo al suffisso generato.

Per rigenerare e collegare DLL/list/grafica durante Build, senza usare output di Save eventualmente obsoleti:

```json
"graphics": [
  {
    "name": "scene",
    "asset": "scene.maria.json",
    "placement": {
      "DllAddress": 49408, "ListsAddress": 50176,
      "GraphicsAddress": 33024, "FixedBank": 3,
      "GraphicsBank": 1, "Holey": 1
    }
  }
]
```

Questo esempio è per quattro banchi. Esporta `scene_dll`, `scene_lists`, `scene_graphics`, ciascuno importabile con il rispettivo suffisso `_bank`. Massimo otto asset. Senza placement usa il profilo `$C100/$C400/$CA00` nell'ultimo banco fisso. Il generatore rispetta holey DMA prima del collegamento; i segmenti sono poi verificati contro i byte effettivamente emessi dal codice e le altre sezioni. Vettori e area trampoline, quando usata, sono riservati. Un conflitto ferma Build e conserva la ROM precedente. Il linker rifiuta cambi dell'occupazione del codice dopo risoluzione dei simboli. Il log elenca intervalli e dimensioni delle sezioni.

L'inizializzazione palette/DPP/CTRL, la selezione del banco DMA e la sincronizzazione CPU/MARIA restano nel programma. L'integrazione supporta anche Linear 16/32 KiB: le sezioni devono indicare `bank: 0`, gli indirizzi partono rispettivamente da `$C000`/`$8000`, e il suffisso `_bank` vale zero. La grafica nel tratto `$8000–$BFFF` richiede Linear 32 KiB. DLL e liste restano nel tratto superiore. `.farcall` non è ammesso in Linear. Non è ancora disponibile l'allocazione automatica delle sezioni di codice.

### Diagnostica ROM

Dopo una build normale riuscita, **Show ROM layout** nel pannello del build log mostra l'occupazione dei banchi senza aprire nuovi pannelli. Blocchi da 256 byte, tooltip con intervallo CPU e categorie presenti: codice, dati/grafica, trampoline, riservato e libero. Un blocco misto usa un solo colore prioritario; i conteggi sono comunque per byte effettivo. I byte `$FF` emessi dal sorgente contano come usati, non come vuoti. Il riempimento delle lacune non conta come codice.

La diagnostica confronta header/dimensione/mapper e segmenti richiesti con l'immagine costruita. Prima di sostituire la cartuccia precedente il compilatore rilegge il file temporaneo e verifica SHA256. Il confronto vale per quella build, non per successive modifiche esterne del file. Anche Build/Run diretto di tile e mappe 160A/320A espone la vista ROM, con segmenti DLL/list/grafica e verifica SHA256 prima della sostituzione del file preview.

I `JSR nome` diretti verso simboli importati in altri banchi selezionabili generano avvisi: il banco corrente non è dimostrato. Non è analisi di flusso, può segnalare codice che seleziona correttamente il banco in modo manuale; non copre indirizzi numerici, chiamate indirette o macro. `.farcall` e target nel banco fisso non producono questo avviso.

### Chiamate tra banchi: ABI `.farcall`

Esporta la routine con `.export routine`, poi usa `.farcall routine` da qualsiasi banco (non serve `.import` per la sola farcall). Il linker riserva `$F000–$F7FF` nell'ultimo banco fisso, fino a 16 target in slot da 128 byte. Collisioni con byte emessi, anche `$FF`, sono rifiutate. Il report elenca i simboli `__far_nome`.

Riserva RAM `$2400` come shadow del banco selezionato. Prima della prima farcall, nel reset fisso:

```asm
    lda #0
    sta $2400
    sta $8000
```

Ogni cambio banco manuale deve aggiornare prima `$2400` e poi `$8000`, eseguendo entrambe le scritture dal banco fisso. Non usare quella RAM per DLL, grafica o dati. Durante la coppia di scritture, un handler non deve accedere direttamente alla finestra switchable assumendo che shadow e hardware siano già sincronizzati: può usare farcall per selezionare esplicitamente il proprio banco.

ABI: A/X/Y e i flag vengono passati invariati al target; al ritorno vengono preservati A/X/Y e i flag prodotti dal target. La routine deve terminare con RTS e mantenere bilanciato lo stack. Il banco precedente è salvato nello stack, non in uno scratch globale: sono ammesse chiamate annidate. Ogni chiamata conserva cinque byte di frame, oltre agli indirizzi JSR e ai salvataggi temporanei; non c'è rilevamento runtime dell'overflow stack. Con D impostato la pulizia del frame usa CLD temporaneo e ripristina i flag restituiti.

IRQ/NMI non vengono mascherati dal trampoline. Vettori e handler devono stare nel banco fisso; gli handler devono preservare i registri del codice interrotto e finire con RTI. Possono eseguire farcall, che ripristina il banco interrotto. Il programma deve inizializzare lo shadow prima di abilitare DMA/DLI o IRQ. Il cambio banco riguarda anche le letture MARIA: non chiamare codice in altri banchi mentre il DMA dipende dalla grafica della finestra `$8000`, senza una strategia esplicita di sincronizzazione. Verifica ABI: chiamate annidate e handler che eseguono farcall passano con NMI e IRQ iniettati subito, oppure dopo 16/64 campionamenti del pin CPU dall'attivazione dello shadow del banco 1. Sono verificati argomenti A/X/Y, flag C/D, risultati, stack e ripristino del banco. Non è una scansione esaustiva di ogni fase elettrica; i test CPU sintetici non certificano timing DLI/hardware. Regressioni completate: 118 test web e 140 ThingMOS.

### DLL e display list generate

Save nell'editor MARIA genera anche `.dll.bin`, `.dl.bin`, `.dma.bin` e `.display.json` (indirizzi, banchi e byte). È un layout diretto con 242 zone da una riga, senza DLI, larghezza massima 31 byte e altezza massima 30 tile. Non è un linker né un generatore di codice di avvio.

Per `tiles.maria.json`, la configurazione opzionale è `tiles.placement.json`. I numeri JSON sono decimali. Esempio SuperGame con grafica nel banco 1 e DLL/list nel banco fisso 7:

```json
{
  "DllAddress": 49408,
  "ListsAddress": 50176,
  "GraphicsAddress": 32768,
  "FixedBank": 7,
  "GraphicsBank": 1,
  "Holey": 1
}
```

Default esplicito della preview lineare: DLL `$C100`, liste `$C400`, grafica `$CA00`, banco 0, holey disattivato. Il generatore rifiuta sovrapposizioni tra i suoi segmenti, sconfinamenti nei banchi/vettori e layout non rappresentabili; con holey sposta le righe grafiche e inserisce padding per evitare i fetch soppressi. `.dma.bin` include questo padding; `.rows.bin` no. Il programma deve collocare i segmenti agli indirizzi indicati, selezionare il banco grafico, impostare palette/DPP/CTRL e non sovrapporre il proprio codice: queste operazioni non sono automatiche. La configurazione di esportazione non modifica il profilo fisso usato da Build/Run preview.

### Esempio SuperGame

Copia `ThingVCS7800/examples/supergame` in una nuova cartella nella root progetti mostrata nella pagina Projects. Apri il progetto, poi Build/Run. La routine fissa seleziona bank 1: sfondo Atari `$86`, marker RAM `$2200 = $86` e tono TIA. Per ascoltare usa il Computer desktop con la `game.a78` prodotta; il web non riproduce ancora audio. È una diagnostica statica, non un gioco né una prova di timing hardware.

## Atari 7800: misura delle fasi audio TIA

`dotnet run --project src/CartridgeInspector/CartridgeInspector -- --tia-audio-diagnostic ThingVCS7800/docs/reference/tia-audio-phases` esporta ROM sintetica, WAV NTSC/PAL, risultati JSON e i primi 2048 eventi in CSV (`master_clock,phase,level`). Phase 0 acquisisce il divisore AUDF; phase 1 aggiorna il generatore funzionale. Eventi nel modello a master clock 20/164 e 76/300, periodo 456: intervalli di uscita 224/232, media 228. Il livello è logico normalizzato, non tensione misurata. Una scrittura AUDF tra le due fasi non cancella l'abilitazione già acquisita.

Il riferimento del calendario è Stella Audio.hxx; i suoi file integrali e licenza sono in `ThingVCS7800/docs/reference/tia-clock`, con manifest URL/data/hash. È un confronto con un emulatore, non una misura dell'Atari 7800. Le equazioni dei polinomi restano il generatore funzionale precedente, non una traduzione completa del canale Stella; filtraggio analogico, oscillatore reale e sincronizzazione/reset hardware non sono validati. Il JSON dichiara `HardwareValidated: false`.

Per la validazione hardware servono la stessa ROM eseguita su una scheda identificata (regione/revisione), acquisizioni con frequenza di campionamento e punto di misura documentati, e tracce temporali dei segnali per DMA/HALT/NMI. WAV sintetici e test non sostituiscono queste acquisizioni. Non modificare timing DLI sulla base dell'ascolto o del solo confronto con un altro emulatore.

## Atari 7800: BIOS opzionale

Nel Computer usa **Peripherals → BIOS / boot → Install BIOS (4/16 KiB)…** con un firmware locale di cui disponi legittimamente. L'installazione riavvia la scheda; il vettore reset viene letto dal BIOS. **Remove BIOS / direct cartridge boot** torna all'avvio diretto precedente. Nessun BIOS Atari è incluso o scaricato. Inserisci una cartuccia per avanzare l'esecuzione nel Computer; un BIOS installato senza cartuccia non rende attivo il pacing della finestra.

Il latch di controllo e l'overlay hanno copertura sintetica: non è ancora verificato il boot di un BIOS Atari reale o il controllo delle firme. La modalità 2600 ora ha raster TIA funzionale, WSYNC/RDY, playfield, due player, missili/ball, collisioni, duplicazione/dimensioni NUSIZ, riflessione, priorità, score coloring, latch verticali di base e HMOVE funzionale. Non è ciclo-esatta: posizione RESP/RESM/RESBL, HMOVE/blanking e ritardi interni sono approssimati; viewport NTSC 160×192/PAL 160×228 e palette sono provvisori. Il watchdog produce un frame anche se manca VSYNC. Non è ancora validata su ROM di giochi reali né hardware.

Nel menu **Cartridge → Insert Atari 2600 ROM…** scegli esplicitamente il mapper nel filtro del dialogo: Linear 2/4 KiB, F8 8 KiB, F6 16 KiB o F4 32 KiB. ROM raw, senza header; niente inferenze dal nome. Sono esclusi Superchip RAM e gli altri mapper. Il caricamento 7800, drag/drop e argomento CLI restano 7800. Il percorso BIOS Atari reale resta da verificare.

**Insert 2600 raster/joystick test ROM** esegue una diagnostica sintetica: playfield, sfondo comandato dalle direzioni del joystick e tono TIA. Usa gli stessi monitor, cavi, audio e comandi della finestra. Reset/Select e difficoltà sono contatti RIOT; il contatto Color/B&W 2600 è separato dalla Pause 7800. Gli interrupt RIOT non vengono collegati alla CPU in modalità 2600 (6507 senza ingresso IRQ). WebComputer/Studio non espongono ancora questo caricamento. Il dialogo e l'ascolto Windows richiedono verifica manuale.

## Atari 7800: joystick a due pulsanti

Il selettore controller comune usa ora entrambi i pulsanti nel Computer 7800:

- Frecce: **Ctrl = fire 1**, **Shift = fire 2**.
- Tastierino: **0/5 = fire 1**, **Decimal = fire 2**.
- USB: pulsanti 1 e 2.

La ROM sceglie la modalità tramite RIOT: PB2 per porta 1, PB4 per porta 2, configurati come uscite basse per due pulsanti. Il reset lascia inizialmente la compatibilità a un pulsante; in quella modalità entrambi i fire confluiscono nell'ingresso fire tradizionale. Non occorre uno switch nella form. La prova tastiera/USB e la compatibilità con giochi reali restano da verificare manualmente. Gli altri Computer mantengono i default dei simulatori comuni.

## Atari 7800: registrazione WAV dal Computer

Avvia `dotnet run --project ThingVCS7800/src/ThingVCS7800.Computer`, inserisci una cartuccia e scegli **Peripherals → Audio recording → Start WAV recording…** (anche nel menu contestuale). Il titolo mostra REC WAV. **Stop and finalize WAV** chiude il file PCM16 mono a 44,1 kHz.

Puoi ascoltare e registrare contemporaneamente; mute disabilita solo l'ascolto. La registrazione funziona anche senza dispositivo audio Windows. Pausa non registra silenzio aggiuntivo. Reset, cambio cartuccia riuscito, espulsione, cambio standard video e chiusura finalizzano automaticamente. Il caricamento rifiutato non interrompe la registrazione. Il registratore cattura l'audio dopo i filtri comuni, non il DAC grezzo; confini iniziali/finali approssimati ai blocchi da 10 ms.

Per una prova senza giochi: **Cartridge → Insert TIA tone/noise test ROM**. Per esportare la diagnostica headless: `dotnet run --project src/CartridgeInspector/CartridgeInspector -- --tia-audio-diagnostic ThingVCS7800/docs/reference/tia-audio-diagnostic`. L'interfaccia Windows e l'ascolto restano da verificare manualmente.

## Atari 7800: diagnostica DLI post-render

Dalla radice, con .NET 10:

```powershell
dotnet run --project src/CartridgeInspector/CartridgeInspector -- --dli-diagnostic ThingVCS7800/docs/reference/dli-diagnostic
```

Esegue una **diagnostica sintetica NTSC**, restituisce exit code 0 solo se le verifiche passano e salva ROM raw generata e risultato JSON nella cartella indicata. Attesi su due frame: 482 eventi DLI, contatore handler 226 (482 modulo 256), 8194 master clock di overhead e zero clamp/troncamenti.

La ROM è `ThingVCS7800/docs/reference/dli-diagnostic/post-render-dli-ntsc.bin`, apribile nel Computer con standard Auto/NTSC. Non è una ROM diagnostica esterna: esclude il DLI iniziale per isolare le transizioni post-render. La durata dell'impulso NMI e il timing iniziale restano provvisori. Il test separato con startup DLI attivo documenta una coalescenza nel modello corrente (242 segnali, 241 handler per frame), non un comportamento hardware certificato.

## ThingNES usage

Requires the .NET 10 SDK. Run from the repository root:

```powershell
dotnet build ThingNES/src/ThingNES.slnx
dotnet test ThingNES/src/ThingNES.slnx
dotnet run --project ThingNES/src/ThingNES.Cli/ThingNES.Cli -- --help
dotnet run --project ThingNES/src/ThingNES.Cli/ThingNES.Cli -- path/to/test.nes 100000 frame.ppm
dotnet run --project ThingNES/src/ThingNES.Cli/ThingNES.Cli -- path/to/test.nes 1789773 - audio.wav
```

The optional count is a positive number of CPU cycles (default 29781). The runner prints PRG size, elapsed cycles and PPU position, then exits. An optional third argument writes the live 256x240 framebuffer as a P6 PPM image (open with a PPM-capable viewer). If execution stops mid-frame, the buffer contains a mixture of the current and previous frame. The first power-on frame starts without a primed background pipeline; allow at least one pre-render line before judging the image (for example run 100000 cycles). An optional fourth argument streams mono PCM16 audio to WAV at 44.1 kHz; use `-` instead of the image path to export audio only. It has no interactive frontend or real-time playback. Use the separate diagnostic mode below for ROMs implementing the Blargg RAM protocol. Unsupported mappers and NES 2.0 files fail explicitly. Use legally obtained NTSC iNES mapper-0/2/3 images; no ROM downloads are needed for the synthetic unit tests.

Library users construct `NesMachine(Cartridge.Load(bytes))`, set `Controller1.Pressed` using `Buttons`, and advance with `Tick()` or `RunCycles(count)`. Read `Ppu.Framebuffer` for live NES palette indices, or call `FrameImage.WritePpm(stream, machine.Ppu.Framebuffer.Span)` for RGB export. Subscribe to `Apu.SampleProduced` to receive synchronous PCM16 samples on the emulation thread. `WaveWriter` streams samples to a writable, seekable stream and finalizes its header on disposal, leaving the stream open. Create a new machine to power-cycle it.

## Windows desktop

Requires Windows and the .NET 10 Windows Desktop runtime/SDK:

```powershell
dotnet run --project ThingNES/src/ThingNES.Computer/ThingNES.Computer
dotnet run --project ThingNES/src/ThingNES.Computer/ThingNES.Computer -- path/to/test.nes
```

**Peripherals → Cartridge → Insert cartridge…** loads a local iNES mapper-0/2/3 image and primes the pipelines; startup arguments and drag/drop remain supported. Unsupported cartridges preserve the current machine. ThingNES.Computer replaces the former Desktop project: the window now uses the same common MonitorControl and VideoMenu as Thing64/7800, with top Peripherals/Video menus and screen context menu, no toolbar/help/status strips.

Controller 1: **Z = A**, **X = B**, **Shift = Select**, **Enter = Start**, **arrow keys = D-pad**. Input is cleared when the window loses focus. **Ctrl+O** opens a ROM, **F5** toggles pause, **F10** pauses and advances one frame, **F2** power-cycles the machine. Power-cycle recreates the cartridge and clears volatile PRG RAM; this is not a hardware reset or battery-save implementation.

**Peripherals → Audio recording** starts/stops a common WaveRecorder, with AudioSplitter allowing simultaneous PC speakers and WAV. Toggle **Audio** in the screen context menu; speaker mute does not mute recording. The core exposes AudioPort at the existing 44.1 kHz APU PCM source rate. Computer recordings now include the common AudioPort filter/gain; CLI WaveWriter raw exports remain unchanged. Pause stops sample generation; frame stepping generates audio if enabled and still records. ROM replacement, reset/power-cycle, eject or close finalizes WAV. Speaker queue draining at pause is not explicitly flushed in this migration. Device initialization errors do not prevent emulation/recording. NTSC FramePacer remains elapsed-time and bounded; no audio-clock synchronization. Controller 2 remains library-only; no DE-9 pin mapping is invented for NES controllers.

Automated tests cover core frame stepping, palette conversion, audio serialization, scheduler credit/catch-up and playback filter behavior, not actual window/key or audio-device interactions. Desktop visual/input behavior and speaker playback require manual verification. Audio uses a bounded queue; starvation produces silence and overflow drops samples instead of growing memory. No game compatibility certification is claimed.

## Diagnostic ROMs

```powershell
dotnet run --project ThingNES/src/ThingNES.Cli/ThingNES.Cli -- --diagnostic path/to/01-basics.nes 30000000
dotnet run --project ThingNES/src/ThingNES.Cli/ThingNES.Cli -- --diagnostic https://raw.githubusercontent.com/christopherpow/nes-test-roms/master/instr_test-v5/rom_singles/01-basics.nes
```

Budget defaults to 30 million CPU cycles. HTTPS URLs are fetched only when explicitly supplied, kept in memory, limited to 1 MiB, and printed with a SHA256 fingerprint. Ordinary runs and unit tests require no network. Ctrl+C cancels. Only legally usable iNES mapper-0/2/3 test images are supported; mapper rejection is not a diagnostic failure.

The runner requires the `$DE $B0 $61` signature at `$6001-$6003`, interprets `$6000`, and reads zero-terminated text at `$6004` without changing CPU open bus. Exit codes: 0 passed; 1 input/download error; 2 ROM reports failure; 3 cycle timeout; 4 reset requested; 5 cancelled/download timeout. Reset requests are reported rather than simulated because board reset timing is not implemented. No signature means timeout, never a false pass. Output is bounded to cartridge RAM and terminal control bytes are sanitized.

### External validation evidence

Source: [Blargg instr_test-v5 mirror](https://github.com/christopherpow/nes-test-roms/tree/master/instr_test-v5). All four runs below returned result code 0 after the Ricoh LXA correction. URLs use a moving branch; fingerprints identify the actual tested bytes. These are instruction-behavior checks, not full PPU/APU/timing or game-compatibility certification.

| ROM | CPU cycles to result | SHA256 |
| --- | ---: | --- |
| 01-basics.nes | 537364 | `4DD1CDD406BC3F747972E7DA314CE8CA89321EB7A836C1CED569EE54AE44A384` |
| 02-implied.nes | 2886549 | `1C4D4FA130CF6FEEBC072543A5CD3627AE71063B56B08642BF43E9A6C6F44996` |
| 03-immediate.nes | 2588740 | `6F7AD8FF31C762C37DEAEE0F323DF03EB94025CF1F3B0343EBE6FE567DA0E943` |
| 04-zero_page.nes | 3452383 | `7A8FEADA4BB4460250C8F05401E5D728878BBE71956756D0B11D488E57EB12FD` |

`03-immediate` initially failed on unofficial opcode `$AB` (ATX/LXA). Ricoh now uses a deterministic `$FF` LXA magic model matching this test; the MOS6502 default remains `$EE`. Unstable instructions can vary on real silicon. No external ROM binaries are bundled.

### Audio validation

`apu_test/rom_singles/1-len_ctr.nes` from the same mirror passed with code 0 after 596921 CPU cycles. SHA256: `AACF86C1D773BADD11392E54506A43A06A3DD0B67A4C255909D1DAF770A4A1E2`. `instr_test-v5/03-immediate.nes` was rerun after APU integration and still passed after 2588740 cycles. Additional DMC validation is listed below; full APU/DMA timing coverage is not claimed.

Audio export now includes DMC sample playback and direct DAC output. It remains a functional approximation: analog filtering, band-limited resampling, held triangle DAC output and exact $4017 delays/IRQ races are not modeled. WAV files may contain DC offset and aliasing and are not reference-quality recordings.

DMC validation from `apu_test/rom_singles/` returned code 0:

| ROM | CPU cycles | SHA256 |
| --- | ---: | --- |
| 7-dmc_basics.nes | 716047 | `547324867EE0BA2AA11401001D8D1288530AA4E0ECAAAC1667CE79980A388EC1` |
| 8-dmc_rates.nes | 835168 | `5D9A79A505B37FA277CACC95A362F7E2A56E59ACE7A698213D78432CC06A8867` |

The rates test initially failed at rate 13; its period was corrected from 85 to 84 CPU cycles and both ROMs were rerun successfully. DMC DMA still uses a simplified fixed four-cycle fetch and pauses OAM DMA. Passing these ROMs does not validate exact DMA arbitration or controller read side effects.

### PPU pipeline validation

Nine new synthetic cases cover packed scroll registers, coarse-X wrap, dot-257 transfer, vertical row-29/31 wrapping, pre-render transfer, PPUDATA axis increments, pattern bit ordering and prefetched CHR data. Existing sprite/background tests now wait for a pre-render line before checking pixels.

The external `ppu_vbl_nmi/rom_singles/01-vbl_basics.nes` returned code 0 after 4230166 CPU cycles, SHA256 `06AEA5AF4EDAB4E3141C939CD5AC9936F8758203B25DCAF84AE1A09DB49E024A`. This validates basic vblank behavior, not the complete background pipeline or NMI races. `instr_test-v5/03-immediate.nes` was rerun successfully (2588740 cycles). Background fetch timing has synthetic coverage; broad external PPU compatibility remains unvalidated.

### Sprite pipeline

Seven added synthetic tests verify secondary OAM copy cadence, next-line activation, primary OAM priority, separate low/high pattern fetches, no wrap of Y=255 onto row zero, and that post-fetch CHR/post-evaluation OAM changes do not alter latched data. Sprites now use the previous line's selection and fetches rather than live CHR/OAM reads at every pixel.

The overflow scan remains simplified and does not reproduce the hardware diagonal n/m bug. OAMADDR/corruption and rendering-toggle races remain unmodeled. These tests are synthetic pipeline checks, not external sprite-ROM certification.

## Cartridge boards

| Mapper | Supported standard layout |
| --- | --- |
| 0 / NROM | 16 or 32 KiB fixed PRG, 8 KiB CHR ROM or RAM |
| 2 / UxROM | 32/64/128/256 KiB PRG, selected 16 KiB low bank + fixed last high bank, 8 KiB CHR RAM |
| 3 / CNROM | 16/32 KiB fixed PRG, 8/16/32 KiB banked CHR ROM |

Horizontal/vertical mirroring is header-defined. Four-screen, NES 2.0 and other layouts are rejected. Extra board-specific RAM/open-bus behavior and CNROM copy-protection variants are not modeled; the existing 8 KiB cartridge RAM remains available.

Bus conflicts are enabled by default in CLI and desktop. For boards known not to have conflicts, use the CLI override:

```powershell
dotnet run --project ThingNES/src/ThingNES.Cli/ThingNES.Cli -- path/to/uxrom.nes 100000 frame.ppm --no-bus-conflicts
```

The override also works in diagnostic mode. Library users can pass `Cartridge.Load(bytes, busConflicts: false)`. The desktop currently always uses the default conflict model. Bank selection resets on a new cartridge/power-cycle.

Fifteen new synthetic mapper cases cover fixed/switched banks, masks, bus conflicts, CHR ROM/RAM, trainer alignment, invalid layouts, PPU wiring and an actual 6502 program jumping into a newly selected UxROM bank. External `03-immediate` NROM regression still passes; UxROM/CNROM games or external mapper-specific ROMs have not yet been validated.







## Desktop computer windows

Thing64, Thing65, ThingNES and ThingVCS7800 have no menu bar and no title bar. They open in the middle of the screen,
covering at least half of it, with a 4:3 picture and with pure black see-through. Everything is in the context menu: right
click the picture, click the small handle in the top right corner, or press the Menu key or Shift+F10. Its **Window** item
shows the title bar (needed to resize by dragging), turns the transparency, the 4:3 picture or the handle off, and
maximizes, minimizes or closes the window. Move the window by dragging the picture or the handle (only the handle when the
PC mouse is plugged into the machine as paddles or 1351). Transparent pixels do not take the mouse: a click on them reaches
the window behind. Composite video modes may not produce pure black, which then stays opaque. These choices are not saved.
