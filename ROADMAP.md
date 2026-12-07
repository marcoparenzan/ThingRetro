# Atari / common peripherals roadmap

## Browser advanced conversion dialog acceptance

- Added an isolated browser-generated 8x8 PNG and strict queued dialog responses. Actual mode and advanced-options prompts exercised: cancelling options or final confirmation wrote no asset; confirmed 320A with brightness20/contrast1.2/FloydSteinberg/approximate palette produced one editable tile asset and preserved the original PNG byte-for-byte.
- Confirmation text is checked to include the selected advanced settings; inspected studio-conversion-verified.png. BrowserDiagnostics exited 0 after checker compilation; prior integrated scenarios passed. First attempt used an incorrect confirmation prefix in the checker and failed; corrected to the actual options-prefixed confirmation without weakening the check.
- No production changes. This covers the dialog flow for one PNG/mode/options combination, not perceptual quality, every option/mode or full Thing64 visual parity. Local automated acceptance is not owner-confirmed manual acceptance.

## Browser indirect/CWIDTH transitions and rejected-value display fix

- Real Edge exercises indirect activation, invalid CWIDTH2 with an incomplete pair, adding a third tile, valid CWIDTH2 save and nonempty map/charset exports, Undo to CWIDTH1 and return to direct mode.
- The test exposed a real UI discrepancy: rejected CWIDTH2 remained displayed although the model reverted to 1. Keyed the selector by effective width/error so rejection recreates it with the retained value. No codec, linker or core changes.
- After fix: Studio Release build zero warnings/errors, 438 core and 417 web tests passed; BrowserDiagnostics exited 0 with the expanded integrated scenario. Earlier attempts failed on dynamic module fetch and then the stale selector; they remain recorded.
- This verifies transitions with the controlled 160A map, not every indirect mode/geometry or full ScreenEditor visual parity. Advanced conversion dialogs and remaining visual/performance acceptance remain open.

## Browser map editing and crop safety acceptance

- Real Edge opens an isolated 160A 2x2 map fixture, expands to 3x2 preserving old cell coordinates/palettes, selects tile1/palette1 and paints the added lower-right cell. Saved JSON confirms exact cell values.
- Explicit 1x1 crop confirmation appears; Cancel preserves saved bytes. Confirm persists 1x1, and Undo restores 3x2 including the painted cell/palette. BrowserDiagnostics exited 0 after checker compilation; 10 checker tests and prior workflows passed. Inspected studio-map-edit-verified.png.
- No production changes. This covers direct 160A map editing/crop safety, not every map mode, indirect/CWIDTH UI transitions, conversion dialogs or full Thing64 ScreenEditor visual parity.

## Thing64 sprite structural and rendered geometry audit

- Read Thing64 SpriteEditor as authority. Added six source contracts for the outer host, toolbar, gallery, split/drawing host and surface; 19 layout-parity tests passed after compilation.
- Real Edge at 1440x1000 measured the retained 256px gallery and 16px zoom (64x128 surface for the final 320D 4x8 fixture), gallery contained inside host, drawing after gallery and toolbar above. BrowserDiagnostics exited 0 with 10 checker tests and all integrated scenarios passed. Inspected studio-sprite-layout-verified.png.
- This is structural/dimensional acceptance against source authority, not a runtime Thing64 side-by-side screenshot comparison. The screenshot still shows the intentional clipboard-refusal error from the preceding scenario. Full screen/map editor visual parity, responsive sizes and separate-window behavior remain open.

## Browser sprite Mirror/Flip/Undo in six modes

- Extended every mode's controlled single-pixel fixture with Mirror, contextual Flip and Undo, saving and inspecting exact bytes after each operation. Mirror moves to the opposite horizontal pixel; Flip moves the original byte to row 7; Undo restores row 0. Six modes passed in real Edge.
- BrowserDiagnostics exited 0 after checker compilation; ten checker tests and prior audio/snapshot/clipboard/animation workflows passed. No production change.
- This validates the single-pixel transform fixture, not all shared-color combinations, arbitrary geometry or full Thing64 visual parity. Remaining acceptance is not marked complete.

## Browser sprite drawing/save across all six modes

- Expanded the isolated sprite fixture to all six modes. Existing 160A edit/Undo/persistence remains; real Edge selected each additional frame, painted a visible pixel and saved exact expected bytes: 160B code1=$40; 320A code1=$80; 320B code2=$80; 320C code1=$80; 320D code1=$80. Remaining seven rows stayed zero.
- BrowserDiagnostics exited 0 after correcting tuple names in the checker; ten checker tests and previous audio/snapshot/animation/clipboard scenarios passed. No production changes.
- This is a bounded per-mode pixel/save check, not every code/packed-color combination, transform or clipboard round-trip across all modes. Complete visual parity and sustained browser performance/audio acceptance remain open.

## Browser clipboard refusal and save synchronization

- Origin-scoped denied clipboard permissions in disposable Edge now exercise Paste failure: visible error, unchanged sprite preview and saved bytes, and functional Clear/Undo afterward. BrowserDiagnostics exited 0 after compilation with 10 checker tests passed; previous integrated checks passed.
- The earlier attempts failed before denial acceptance (sprite persistence mismatch, then a read racing an in-progress Save). Checker now waits for Save to finish (disabled Save state) before file comparison. No production code change; these failures remain recorded and do not establish universal test stability.
- Permission refusal coverage is bounded to Edge and this 160A fixture. Other modes, visual parity, sustained device audio and remaining plan acceptance are still open.

## Browser sprite real PNG clipboard round-trip

- Extended the disposable Edge profile acceptance with origin-scoped clipboard permissions, actual Sprite Copy, Clear, Paste and Save. Preview and persisted controlled 160A bytes [0x40,0,0,0,0,0,0,0] were restored from the real PNG clipboard. No mocked clipboard, production permission changes or user projects involved.
- BrowserDiagnostics exited 0 after recompilation; 10 checker tests passed and audio, snapshot, animation, Pencil/Undo/save checks still passed.
- Acceptance covers granted permissions on Edge/localhost and this 160A fixture only. Permission-denied UX, other browsers and lossless round-trips in every packed mode are not established. Earlier clipboard-unverified statements are superseded only for this bounded scenario.

## Browser sprite Pencil, Undo and persistence

- Extended the isolated real Edge animation fixture with actual CDP mouse input on the drawing surface. A first-pixel edit changed the preview, Undo restored the original preview, and repaint plus Studio Save persisted exact bytes [0x40,0,0,0,0,0,0,0]. Verified the other frame remained all 0xFF and the two-frame animation survived.
- BrowserDiagnostics exited 0 after checker compilation; 10 checker tests passed, prior audio/render/snapshot workflows still passed. Inspected studio-sprite-edit-save-verified.png. No production changes in this increment; acceptance files are isolated and removed.
- This covers one 160A Pencil edit, Undo and save, not every drawing mode/transform, clipboard permissions, all six sprite modes or full visual parity.

## Real-browser sprite animation interop correction

- Added a two-frame isolated sprite fixture to BrowserCheck, requiring loaded editor/preview and an actual animation image source change. The scenario exposed `animations is not iterable`, which terminated the Studio circuit: the anonymous array was covariantly expanded as JSInterop params rather than passed as one argument. Cast the animation array to object at the call site; no layout/emulator changes.
- After correction, BrowserDiagnostics exited 0 and animation advancement, TIA delivery/mute/resume, rendering and snapshot export passed. Inspected studio-sprite-animation-verified.png. Ten checker tests and 411 web tests passed; solution Debug build succeeded with two existing ThingMOS nullable warnings.
- Failed attempts before acceptance included main-editor readiness, server startup and a full CaptureBrowser failure; these are not erased or counted as successes. Complete automation stability remains open. Sprite painting/save/clipboard and full visual parity are not covered by this animation check.

## Browser active-ROM audio waveform and delivery controls

- Strengthened test-only PCM observation with finite minimum/maximum and successive-sample changes. Real Edge TIA fixture passed with 10080 nonzero samples, range approximately -0.038025 to +0.037872 and 10079 changes. This rejects constant nonzero blocks; it is not a frequency/spectrum assertion.
- With that ROM running, Sound off stopped new worklet-input blocks over a 750 ms observation after settling; Sound on resumed delivery of at least three blocks. BrowserDiagnostics exited 0 after rebuild; ten checker tests, rendering and snapshot asset export passed.
- Production audio and emulator code are unchanged. These checks do not capture worklet output/device audio, establish audible muting, measure queue underflow/latency or calibrate hardware. Full visual parity and advanced editor acceptance remain open.

## Browser TIA PCM delivery acceptance

- Test-only early-page instrumentation observes Float32 blocks before delegating the original AudioWorklet port transfer unchanged. The isolated indirect Display fixture now initializes a TIA tone through assembly writes to AUDC0/AUDF0/AUDV0; production emulator/audio modules remain unchanged.
- Successful Edge run observed 4 blocks / 9600 samples, 9600 nonzero and zero nonfinite samples at worklet input. Audio running state, rendering and snapshot export passed; BrowserDiagnostics exited 0 and 10 checker tests passed after recompilation.
- First attempt failed on dynamic module fetch during fixture reload, before PCM acceptance. Immediate rerun passed; this intermittent browser loading issue remains recorded and is not treated as proven stability.
- Worklet-input delivery is not speaker-output capture, listening, tone-frequency validation, dropout/latency measurement or hardware calibration. Complete visual parity and advanced-editor browser acceptance remain outstanding.

## Browser audio suspend/resume acceptance

- Extended the real Edge check to click Sound off/on and require both published states within bounded waits after gesture/worklet startup. BrowserDiagnostics exited 0; checker rebuilt and 10 tests passed; integrated rendering and snapshot asset export still passed.
- This tests the control/state path without a cartridge. It does not verify audible muting, PCM delivery, fidelity or latency; those are not marked complete.

## Browser audio startup acceptance

- BrowserCheck now supplies an explicit DevTools user gesture on the standalone Computer canvas and requires `Sound: on` within ten seconds. Production autoplay behavior and emulator code are unchanged. This state is published only after worklet module/node setup and AudioContext running state.
- BrowserDiagnostics exited 0: changed checker compiled, all 10 checker tests passed, audio initialization passed in real headless Edge, and Display rendering/snapshot export regression still passed.
- This is startup acceptance with no cartridge, not captured PCM, audible sound, fidelity, latency, sustained playback or hardware validation. Those remain outstanding along with complete visual parity and advanced editor browser coverage.

## Integrated acceptance rerun after POKEY

- Re-ran `dotnet msbuild ops/atari7800/Verify-Studio.proj -t:CaptureBrowser -verbosity:minimal`: exit 0. Release solution build reported zero warnings/errors; 438 core, 411 web and 10 BrowserCheck tests passed, none skipped. WASM AOT publication and HTTP/MIME smoke succeeded.
- Real Edge verified Display Build/Run rendering, MARIA DLL snapshot and byte-exact indirect snapshot asset persistence, then opened the asset and report. Inspected the resulting run/asset screenshots. Acceptance projects were isolated and deleted.
- SDK selection is currently 11.0.100-rc.3 while projects remain net10.0; the command emits the preview SDK informational notice. Edge also emits task-manager/update-service diagnostics. These are recorded, not proof of hardware or audio correctness.
- Full Thing64 visual comparison, browser listening/performance, advanced-editor interaction coverage and real-hardware acceptance remain outstanding. This rerun verifies the bounded integration scenario, not completion of the whole plan.

## POKEY build capability and sample

- Shared Build now accepts optional pokeyAddress=16384 with Linear16/32KiB and SuperGame64/128KiB, matching existing core/A78 flags; rejects RAM conflicts/unsupported addresses. Default cartridges remain unchanged. Added eleventh educational sample.
- Coordinator Release Atari build: zero warnings/errors; 438 core and 411 web tests passed. Header/core/diagnostic consistency tests and real board-speaker PCM tone, retuning and mute checks pass. Isolated staging smoke passed for all eleven projects and refusal to overwrite. Temporary wrapper removed.
- Browser listening, hardware calibration and complete plan acceptance remain open. Earlier entries saying POKEY project builds were unsupported are historical and superseded here.

## Browser snapshot export acceptance

- Real Edge scenario retained Display Build/Run and DLL snapshot checks, then used a controlled indirect display variant to export from the real captured snapshot. Verified actual persisted bytes/palette, opened the asset editor and saved report through Studio. Temporary projects were isolated and deleted.
- Coordinator BrowserDiagnostics target exited 0; ten BrowserCheck validation/isolation tests passed. Inspected the asset/report screenshots. An earlier smoke run failed; the diagnostic rerun passed, so this is successful bounded acceptance, not a claim of universal stability.
- Edge emitted renderer task-manager/update-service diagnostics; no page-runtime exception was reported by the successful scenario. Full visual parity, listening/audio and real-game snapshot coverage remain open.

## plan7g: snapshot-derived MARIA capture — direct and expanded indirect subset

- Pure browser extractor uses existing validated no-wrap DLL/display-list parsing and detached validity-aware byte reads. Eight-row direct support is unchanged. Indirect expansion follows core `Maria.RunDma`: un-offset map codes, additive captured CHARBASE + code + descending offset page, and consecutive CWIDTH2 bytes (no code scaling). All six modes and captured palettes become genuine editable direct `.maria.json` assets, separate from PNG conversion. No live bus I/O, core, inspection, UI or C# writer contract changes.
- Bounded output: 16 assets, 4096 expanded graphics bytes, eight rows and at most 32 bytes per object (32 CWIDTH1 codes or 16 CWIDTH2 codes). Larger expansions, missing map/graphics bytes, no-wrap overflow, holey DMA, mixed/unknown modes, unsupported heights and cut zones receive explicit skip reports. Existing capped reports, pre-I/O validation and exclusive unique file writes remain unchanged.
- **Actual tested matrix:** executable Node synthetic snapshots cover direct × all six modes and indirect × all six modes × CWIDTH1/2, exact tile/row byte ordering and palettes, code 255 pair page carry, raw code 2 (not scaled), repeated codes and maximum widths, every fetched map/graphics byte missing, map/character/pair overflow, holey/height/budget/mixed/read-mode skips, immutability and expanded output caps. Formula guards compare fixture assumptions to the actual core source and named core indirect tests. C# parses and persists actual JS outputs, comparing every tile and captured palette; bUnit retains Memory action/report checks. Full Web.Tests: 394 passed, none skipped; core MariaIndirectTests: 7 passed; ThingVCS7800 solution build succeeded (existing ThingMOS nullable warnings on clean build).
- **Deferred, not claimed complete:** other heights/sprite formats, indirect expansions over 32 bytes per row, mixed modes/holey DMA, frame reconstruction, raster-write/DMA-timing inference and automatic assembly layout integration. Captured CHARBASE/CTRL/palettes are assumed constant across rows; raster uncertainty and uncertain inherited mode remain explicit. **Browser not tested**: real-browser presentation and representative game/snapshot smoke checks remain coordinator tasks.


## Advanced conversion coordinator verification

- Integrated optional brightness, contrast, byte-constrained Floyd–Steinberg dithering and deterministic nearest-Atari-color histogram palette selection for all six modes. Legacy defaults remain unchanged; image and capture actions share options.
- Coordinator solution build succeeded with zero warnings/errors; 438 core and 391 web tests passed after the final test fixes. Real-browser dialog/presentation validation remains outstanding. Removed an accidentally generated TRX from source; no test artifact retained there.
- Palette selection is frequency-based, not median-cut/k-means or an optimal packed-slot solver. This is an explicit approximation/deviation from the plan's suggested algorithms, not hardware color calibration. The full completion plan remains open, including snapshot-derived object capture distinct from lossy PNG conversion.

## Completed: plan7e advanced MARIA image conversion

- Actual Build-library `MariaImageConverter` supports validated brightness (-255…255 integer), contrast (finite 0…4), optional byte-constrained FloydSteinberg error diffusion, and deterministic bounded nearest-Atari-color histogram palette selection in all six modes. Default options dispatch to the untouched legacy quantizer. No emulator/core or package changes.
- Existing Studio image/capture actions share mode and advanced-choice dialogs plus final lossy confirmation. ImageViewer's selected mode seeds the chooser. Cancellation/invalid settings write nothing; ordinary assets remain non-overwriting and capture assets retain unique exclusive names. No toolbar/layout changes.
- Tests cover default byte/JSON/statistics compatibility, all modes, option combinations/determinism, adjustment/dither effects, limits/invalid values, transparency and packed-byte representability, palette inference, nonoverwrite/unique saves, bUnit image/capture choice propagation/cancellation, and executable JavaScript dialog contracts. See USAGE for the algorithm and limits.
- Deliberately not included: optimal/perceptual palette solving, per-tile palettes, automatic packed palette-slot layout, arbitrary image resizing/cropping, measured TV colorimetry or automatic DLL/assembly integration. Palette selection is a frequency heuristic; dithering is constrained by jointly encoded MARIA bytes, not independent pixels. Full visual/browser parity of the overall Studio completion plan remains a separate acceptance task. Earlier roadmap entries below are historical progress snapshots.


## Educational sample collection

- Added ten commented buildable samples: backdrop, DLL, moving 160A objects, indirect charmap, 160B, 320A, DLI, joystick, TIA sound and SuperGame far calls. Sources live in ThingVCS7800/src/Samples; manifests/index and non-overwriting staging script live in ops/atari7800.
- Coordinator build succeeded with zero warnings/errors; 438 core and 299 web tests passed. Each sample is built through the shared pipeline and executes 120 frames with zero truncated DMA; DLI/SuperGame have additional result checks. This does not yet certify every input/audio behavior, pixel-perfect output or browser presentation.
- POKEY sample remains blocked by the shared manifest's supported mapper set. Staging PowerShell script has not been smoke-tested in this increment. The whole completion plan remains open.

## MARIA snapshot inspection

- MemoryDump now offers palettes/registers, bounded DLL/display-list decoding and graphics byte/pixel inspection in all six modes, preserving the original byte-view host classes.
- Uses detached browser snapshots and validity masks only; unavailable data is shown explicitly. DLL parsing stops at address boundaries, invalid bytes, 312 zones or 64 objects per list. This is inspection, not a reconstructed live frame.
- Coordinator verification: Atari solution build succeeded with zero warnings/errors; 438 core and 289 web tests passed. Browser interaction and full visual parity remain unverified for these controls; the overall completion plan remains open.

## Studio capture-to-asset action

- Implemented direct saved-PNG MARIA action using the existing mode chooser and explicit lossy confirmation. The confirmation now displays original/target dimensions and explicitly requests opt-in to nearest-neighbor whole-image fitting when needed. Preparation only reads/plans; cancellation performs no resampling, conversion or writes.
- Full 320×242 monitor captures become previewable assets in all six modes: 144×112 in 160A/320A/320C, 100×80 in 160B/320B/320D. Fit uses actual codec display widths, tile alignment, ≤256 tiles and preview ≤31 columns/30 rows; aspect ratio approximates the continuous uniform fit. ARGB is retained during resampling, then existing transparent/background quantization applies.
- Strict converter APIs and ordinary ImageViewer conversion remain unchanged. Capture output names use exclusive creation with unique suffixes; source PNGs and existing assets remain unchanged. Thing64-derived panel geometry/classes are retained.
- Verified Release Atari solution build (exit 0; two existing ThingMOS nullable warnings) and Release Web.Tests: **286 passed, 0 failed/skipped**. Coverage includes all-mode 320×242 fitting and preview generation, strict rejection, alpha/nearest-neighbor behavior, geometry boundaries, unique output/source preservation, and bUnit chooser/confirmation/cancellation behavior.
- No browser testing was performed for this change. Cropping, palette inference and automatic DLL/project integration remain out of scope; broader screenshot authoring and visual/browser acceptance remain open.

## Indirect maps — generated and linked

- Added Indirect/CWIDTH metadata with backward-compatible defaults, map-cell width-aware previews and invalid two-byte pen/deletion guards.
- Generator emits eight-line zones, indirect extended headers, per-run palettes, embedded character codes and eight reversed scanline pages. Checks page alignment, line-RAM capacity, bank/vectors/overlaps and holey-DMA suppression.
- Save exports map codes and charset pages. Preview initializes CHARBASE/CWIDTH; project graphics linking uses the same generated layout.
- Six modes × CWIDTH 1/2 tested through the real core; linked Linear ROM exercised; page layout and invalid placements/pens tested. bUnit covers configuration, save and Undo. No existing tests weakened.
- This is not the full Thing64 ScreenEditor visual port. Memory MARIA views, capture-as-asset, advanced conversion/sample collection and complete visual/browser acceptance remain open.

## MARIA sprites and browser animations

Latest verification: Release build/test/AOT/HTTP/Edge Display workflow passed through CaptureBrowser (exit 0); 228 web tests passed in Release. One prior HTTP-smoke invocation failed before browser checks; subsequent standalone smoke and full rerun passed. That transient is recorded, not counted as proof of stability. Clipboard permissions and sprite animation visuals have not yet received real-browser acceptance.

- Added versioned `.sprites.maria.json` sheets with byte-width/scanline geometry, all six modes, palette selection, named sprite frames and animation references/speed.
- Editor uses the Thing64 SpriteEditor toolbar/gallery/animation/drawing arrangement. Supports Pencil/Fill, Mirror/Flip/Slide/Clear, Undo, duplicate/rename/delete, palette swatches, browser animation previews and PNG clipboard operations.
- Save validates per-frame layouts before writing, exports raw assembler data/animation references and independent DLL/DL/DMA/placement files. Build/Run previews the selected static frame, not an auto-generated animation program.
- Model tests cover packing/transforms for six modes, core preview execution, animation reindexing, fill boundaries/320D coupling, geometry/palette clipboard quantization and validation. bUnit covers duplicate, animation creation, save/export and Undo. Clipboard permissions and timing in the browser still require acceptance.
- Whole completion plan remains open: full indirect map editor, advanced conversion settings, memory MARIA views, capture-as-asset, complete sample set and full visual parity. This entry does not claim those features are complete.

## Verified browser Build/Run — supersedes earlier Monaco failures

- Root cause identified: opening a source while Monaco initialization was pending created the tab but never assigned a model. ProjectPage now replays the active source after editor initialization.
- Added a deterministic delayed-IJSRuntime bUnit regression; it passed. No UI geometry changes.
- Real Edge/CDP acceptance now passes: isolated Display project creation, source opening, Build/Run and nonblack pixels in the same-origin WASM iframe. Studio logos and standalone Computer canvas also pass. Screenshot: ops/atari7800/validation/studio-run-verified.png.
- Source-hosted Release explicitly enables static web asset providers; essential Studio text assets are delivered directly to prevent observed empty responses. Browser tests use real elapsed time, not a virtual-time budget.
- This confirms a synthetic Display template workflow, not game compatibility, audible output, controller gameplay, all tools or full visual identity with Thing64. Other completion-plan work remains open.

## Browser readiness diagnosis (supersedes timed screenshots)

- Added an Edge DevTools Protocol BrowserCheck tool: real-time page readiness, image naturalWidth checks, canvas presence, exception reporting and PNG capture. No browser/runtime installation. Isolated acceptance projects are created under external logs and removed after checks; user projects are untouched.
- Fixed empty Studio SVG responses with explicit text delivery. Reviewed verified screenshots show logo and project icons loaded. Standalone WASM Computer reaches its canvas/control page; the earlier loading-only screenshot was not a reliable readiness check.
- Enabled source-hosted Release static web asset providers and explicit delivery of Studio ES modules. Basic Studio interactivity now creates the isolated Display project and opens main.asm.
- End-to-end Display Build/Run acceptance remains FAILED: Monaco global/loader download is present, but the editor DOM never reaches readiness within the bound; no nonblack iframe frame is confirmed. CaptureBrowser intentionally returns failure for this; HTTP-only Verify is not a substitute.
- BrowserCheck builds successfully. This is not completion of the overall plan. Remaining sprite/animation/map/capture work and browser acceptance are still open. No commit or push.

## Current checkout — all-mode regressions and hardware editor metadata

- Preserved pre-existing MariaModeCodec and asset-v2 implementation: six modes (160A/160B/320A–D). Mode tests round-trip all 256 bytes and compare preview pixels with the real MARIA core; 320D shared-pair constraints are explicit.
- Added hardware hover/completion metadata derived directly from embedded atari7800.inc, supplied with the Monaco language payload; every equate/address/description is regression-tested. No independent handwritten address table.
- Build warnings now render yellow, errors remain red, ordinary messages retain original colors.
- Latest web suite: 216 passed. No tests removed. Corrected the new xUnit analyzer warnings with equivalent predicate assertions.
- Added physical static-file middleware for source-hosted Studio Release runs. HTTP smoke now checks MIME types as well as status codes, and uses a random port to avoid observing an unrelated process on a fixed port.
- Screenshot acquisition completed, but reviewed images still show broken Studio icons and a WASM loading screen in headless Edge. Therefore browser readiness, graphics identity and working icons are NOT accepted on the strength of HTTP 200 or a generated PNG. Further browser diagnosis remains required.
- Remaining plan includes animated sprites, full indirect map editor, richer image-conversion settings, memory Graphics/DLL/Palettes views, capture-as-asset, full sample collection and visual acceptance. The whole plan is NOT complete. No background work is implied by this report.

## Build-library extraction and HTTP acceptance

- Moved compiler/linker/graphics/project-file/template implementation out of WebStudio into ThingVCS7800.Build. Added IProjectFiles and CartridgeBuilder with legacy API compatibility. ASP.NET independence is tested.
- Added ThingVCS7800.Cli (net10.0), shared build, raw asm with labels, A78 inspection and configured desktop launch. Build and inspect exercised with the existing SuperGame example. Packed 1.0.0 to the local feed; not installed globally.
- Added embedded Atari hardware include copied into new Studio projects with README. Include assembly and key addresses tested.
- Release solution build: zero warnings/errors; 438 core and 161 web tests passed. AOT publish passed. HTTP smoke: Studio root, Computer root, WASM bootstrap JS, CSS and logo all returned 200; computer responses had no-cache. No browser execution or visual/audio verification.
- Assistant opt-in compiles after extraction, with the known 12 ImageSharp warnings. Default build remains assistant-disabled.
- Both solutions now list Build and CLI. CLI plain-console UI, retained public namespaces and compatibility RCL are deviations from the full plan. Phase 5 schema/full sample set, remaining Phase 6 features and Phase 7 advanced graphics still pending. Whole plan is not marked complete.

## Revalidated local delivery workflow

- Repository tools are available; earlier claims that file/build tools were unavailable do not describe this session.
- Atari solution build passed with zero warnings/errors. Core: 438 tests passed; web: 158 tests passed.
- WebComputer Release AOT publication succeeded at `D:\Dev\BuildArtifacts\ThingVCS7800\web`.
- `ops/atari7800/Start-Studio.ps1` builds, tests, publishes AOT and starts Studio with the exact published folder at port 5078. Its `-NoStart` path was executed through `Verify-Studio.proj` successfully (exit 0). Logs and TRX files remain outside the repository.
- WebComputerSite availability now tracks index creation/removal; covered by a regression test. Static middleware still requires a restart after first publication.
- This is NOT completion of the whole completion plan. Build-library extraction/CLI, the complete sample set, remaining Phase 6 editor features and Phase 7 advanced modes/sprite/map/capture work remain. The legacy Web RCL is still referenced.
- Browser interaction, audible output, graphical identity and hardware accuracy were not manually verified. No commit or push performed.

## Baseline 2026-10-31 — Completion plan Phase 0 (partial)

- Starting suites: 367 Atari tests and 143 web tests passed.
- Added seven golden regressions in `GoldenFrameTests.cs`: backdrop, direct objects, indirect characters, 160B, 320C, DLI and TIA sound.
- Each runs three NTSC frames through DevelopmentComputer and the common BufferedMonitor/AudioCable. SHA256 pins RGBA output and the first 1024 signed little-endian PCM samples, together with master clocks, truncated lines and DLI counts.
- These expected values record current software behaviour, not hardware correctness. Baselines were captured before any core change.
- Confirmed after addition: build succeeded with zero warnings/errors; 374 Atari tests and 143 web tests passed.
- No core, UI, framework or package changes; no commit or publication.
- Added the optional local Summer Games golden test with the existing known-RAM correction, three frames and identical measurements. The local run passed; no ROM was copied or redistributed. A discovery-time xUnit Skip reason handles an absent local file. The absent-file branch has not been exercised on this checkout.
- Latest validation: 375 Atari tests and 143 web tests passed; build succeeded with zero warnings/errors.
- Git status could not be executed with available tools. The owner's instruction to proceed is treated as permission to continue without committing, not permission to commit. Phase 0's Git prerequisite remains unverified.
- Exported genuine VSTest TRX logs outside the repository to `D:\Dev\BuildArtifacts\logs\vcs7800-tests.trx` and `vcs7800-web-tests.trx`. This uses structured test logs instead of the plan's shell-redirected text logs. Manual browser/hardware checks: not done.
- Phase 1 started with a limited Studio text cleanup; Phase 0 Git prerequisite remains unverified.

## Completion plan Phase 1 — In progress

## Completion plan Phase 3 — WASM export/page validation and AOT publish

- Exploration found the standalone WebComputer migration already present in the checkout: BlazorWebAssembly SDK, board-only project reference, browser exports, App, disposable ComputerController ES module, index and original-style audio worklet. Preserved these files rather than overwriting existing work; no Server backup target rerun in this increment.
- Verified the host now exposes frame count and audio-rate selection used by exports. AudioPort resamples at the AudioContext sample rate; buffer validation/replacement retains the same source clock and clears queued audio. Existing sample-rate tests pass.
- Added lightweight BrowserMachine.CaptureMariaRegisters and switched the browser export to it, avoiding the full 131245-byte memory snapshot for the 32-register capture. Added detached-copy/no-bus-read test.
- Slice Release build succeeds with zero warnings/errors; 436 Atari and 152 web passed. Tests verify actual WASM component rendering/pause interop, byte-identical Thing64 stylesheet, original worklet body except processor name and same-origin peer checks; not screenshot/browser verification.
- Node syntax checks for both modules passed via existing maintenance target.
- Release AOT publish succeeded (exit 0) to D:\Dev\BuildArtifacts\ThingVCS7800\web. Output confirms 38 assemblies AOT pipeline; the initial publish was incremental (nothing to precompile), and final publish was rerun after the capture-export change.
- Verified published index, logo, JS modules and native WASM. Current publish check finds no .a78/.rom files; no proprietary ROM supplied by this work. No global tool/workload/package installation.
- Browser module includes load/focus/memory/capture postMessage with origin AND expected-host checks, PNG capture and MARIA metadata. Standalone keyboard/gamepad/console/sound behavior is implemented but not manually tested. Studio still uses its Server embedded route; Phase 4 not started.
- Phase 3 remains open for real browser render/audio/speed/interaction validation and final portability checks. Publication to local build artifacts is not public deployment. No commit or push.

## Completion plan Phase 3 — Versioned inspection snapshot

- Added BrowserMemorySnapshot version 1 (131245 bytes), detached memory/validity arrays, MARIA register latches, RIOT RAM, CPU A/X/Y/S/P/PC, presence flags and selected cartridge bank (-1 if unbanked/unavailable). Fixed offsets/little-endian format documented in ARCHITECTURE.
- Added Board.InspectMemory and optional ICartridgeInspection to supported 7800 cartridge implementations. ROM/RAM mapping is preserved; POKEY I/O, all board I/O and unknown cartridge implementations remain unavailable without invoking their bus reads. Known BIOS overlay is respected conservatively.
- Added MOS6502.InspectState and Maria.InspectRegisters, both without bus effects. BrowserMachine.CaptureSnapshot/CaptureMemory expose records/encoded payload; no JavaScript export connected yet.
- Eleven tests cover round-trip/endianness, detached arrays, RAM aliases, bank selection, POKEY exclusion, missing/unknown chips, malformed/truncated payload, unchanged before/after state hash and identical future DLI execution against an uninspected reference.
- Slice Release build succeeded with zero warnings/errors on the final incremental run. Earlier recompilation exposed existing ThingMOS assembler nullable warnings CS8604/CS8602; not suppressed or fixed in this increment.
- 433 Atari, 147 web and 140 ThingMOS tests passed; all golden hashes unchanged. External TRX logs refreshed.
- Remaining Phase 3: original page/JS/worklet port, WASM conversion/exports, actual postMessage wiring, publish and browser/manual validation. Existing Server Computer/Studio unchanged; no package/workload installation, commits or publication.

## Completion plan Phase 3 — Testable browser host started

- Owner's proceed instruction after the Phase 2 variability report is treated as permission to begin Phase 3, not proof of guaranteed >=3x. Performance outliers remain documented.
- Added BrowserMachine in the board library, owning DevelopmentComputer, common RGB/audio cables, two common joysticks and console contacts. No browser/Blazor dependencies and no alternate core.
- Frame rejects non-finite/negative elapsed time, bounds catch-up to 50 ms using DevelopmentComputer.Advance and reports emulated/wall speed. Emulator pause is separate from the console pause contact.
- Load validates before replacing the cartridge, detects A78 by extension/signature and allows only fingerprint-confirmed RAM corrections. Failed loads preserve cartridge, clocks, status and queued audio. Reset/load/TV changes reconnect the audio sink to discard pending resampling blocks.
- Added a fixed-capacity 44100 Hz single-owner audio ring (default 17640 samples) that drops oldest samples on overflow. Drain writes only available samples; overflow/counts/reset behavior tested.
- Sixteen tests cover validation/preservation, pause/reset, catch-up, two-button pin mapping for both ports, console contacts, sample count, audio ring behavior, RGB golden equivalence, TV dimensions and cable disposal.
- Corrected the new invalid-A78 test to expect the existing parser's exact InvalidDataException rather than ArgumentException; all preservation assertions retained.
- Slice Release build succeeds with zero warnings/errors; 422 Atari and 147 web passed, original golden hashes unchanged. External TRX logs refreshed.
- This is only part of Phase 3 step 2. Versioned memory/MARIA snapshots, browser exports, WASM project conversion, original page/JS/worklet port, publishing and browser/manual validation remain open. Existing Server WebComputer/Studio unchanged and still used; no site published or package/workload installed.

## Completion plan Phase 2 — CPU/wall-time repeatability report

- Extended only the benchmark: process CPU seconds, wall seconds, CPU cores used (CPU/wall) and CPU-normalized fps. CPU-normalized fps is not real-time speed and includes runtime/JIT/GC thread activity; coarse process accounting may exceed one core slightly.
- Captured allocation/GC counters before process diagnostic calls so monitoring overhead is excluded from frame-loop allocation. Added --repeat=1..5 and --only=prefix; alternating fixture order reduces fixed order bias. No core change.
- Ten diagnostic/options tests added. Slice Release build succeeds, zero warnings/errors; 406 Atari and 147 web passed, golden hashes unchanged.
- Ran three full 600-frame repetitions each in NTSC and forced PAL, without concurrent build/test tool calls: all 48 runs show zero thread allocations and zero GC. CPU/wall is approximately 0.95–1.01 cores; wall and process CPU costs closely track, so observed variability is not solely unaccounted off-CPU waiting. Machine load, frequency and tiered-JIT causes were not measured; no specific cause claimed.
- NTSC median fps/nominal ratio: backdrop 224.46/3.74x; direct 303.30/5.05x; indirect 301.46/5.02x; 160B 264.33/4.41x; 320C 292.25/4.87x; DLI 290.88/4.85x; TIA 288.14/4.80x; Summer Games 245.70/4.10x.
- Forced PAL medians: backdrop 244.57/4.89x; direct 250.44/5.01x; indirect 250.81/5.02x; 160B 249.76/5.00x; 320C 245.44/4.91x; DLI 245.33/4.91x; TIA 242.27/4.85x; Summer Games 231.55/4.63x. Forced PAL is not gameplay validation.
- Every fixture median exceeds 3x, but minima do not: NTSC backdrop round 3 175.63 fps/2.93x and PAL indirect round 1 127.01 fps/2.54x. Do not replace the plan's threshold silently with medians or claim guaranteed >=3x. All unfavorable runs retained.
- Reports: D:\Dev\BuildArtifacts\logs\vcs7800-bench-cpu-wall.txt and vcs7800-bench-cpu-wall-pal.txt. Earlier profile remains valid for unchanged core; comparison to old runs does not isolate any single optimization's speed-up.
- Phase 2 performance/variability report is available; strict every-run threshold remains unproven. Phase 3 is not started and requires owner go-ahead per plan. No commits/publication/packages or UI changes.

## Completion plan Phase 2 — Audio pinout lifetime cache

- Refreshed sampled-thread-time profile after DMA reuse: exclusive Board.Tick 80.63%; MOS6502.SpecialCycle 4.13%; Maria.StepDma 3.42%; VideoPort.Present 2.03%; RunDma.MoveNext 2.03%; MOS6502.Fetch 1.83%; CastHelpers.IsInstanceOfInterface 1.40%; FrameBenchmark.Advance 1.22%; Maria.Tick 1.17%; MOS6502.PreviewBusCycle 0.43%.
- Hoisted optional TIA audio and cartridge audio/master-clock interface casts to socket connection callbacks. Per-phase reads still use live cached contracts; disconnect clears them immediately. No CPU/pin sampling or master-clock ordering changes.
- Added tests for cartridge replacement during the first master clock (replacement receives remaining three), legacy-audio reconnect and TIA self-removal within a slot. Master-clocked audio is not double-clocked by legacy path.
- Slice Release build succeeded with zero warnings/errors; 396 Atari and 147 web passed, all golden hashes unchanged.
- Both 600-frame NTSC runs remain allocation/GC-free. First run fps: backdrop 113.38, direct 96.65, indirect 88.41, 160B 97.15, 320C 148.35, DLI 120.94, TIA 88.05, Summer Games 67.90. Repeat: 172.04, 111.22, 106.37, 106.67, 108.17, 104.69, 106.15, 90.54 respectively. These are below previous runs; no throughput improvement claimed or cause inferred without evidence.
- Traces/reports under BuildArtifacts/logs: vcs7800-dma-reuse.nettrace, vcs7800-bench-dma-profiled.txt, vcs7800-bench-audio-pin-cache.txt and vcs7800-bench-audio-pin-cache-repeat.txt.
- >=3x is not met. Next work needs controlled timing/CPU-time comparison before further structural core changes; keep sampling every master clock. Phase 2 remains open; no Phase 3, UI changes, packages, commits or publication.

## Completion plan Phase 2 — Reusable DMA traversal

- Reused the compiler-generated RunDma iterator across completed lines rather than allocating one per active scanline. A zero-delay completion marker is handled at exactly the previous MoveNext(false) boundary; each positive yield still delays the same live bus operation.
- BeginLine preserves only completed traversal state. Reset, bus removal or interruption during a traversal disposes/discards it. Header, graphic, DLL-successor and DLI code remains in the same coroutine, not prerecorded/replayed.
- Added seven warmed-frame allocation tests (including PAL/direct/DLI), plus three reset tests at active/completed line positions comparing all read addresses/clocks, framebuffer and DMA cost against fresh initialization. Existing sequencer, HALT, reset/bus-removal and golden regressions remain green.
- Slice Release build: zero warnings/errors; 393 Atari and 147 web passed. Golden hashes unchanged.
- All eight NTSC and forced-PAL 600-frame benchmark cases allocate zero current-thread bytes and collect zero GC after warm-up. Startup, reset, mode changes and explicit diagnostic traces are outside this steady-state claim.
- NTSC fps/nominal ratio: backdrop 265.08/4.42x; direct 175.13/2.92x; indirect 174.45/2.91x; 160B 186.82/3.11x; 320C 176.83/2.95x; DLI 180.77/3.01x; TIA 176.73/2.95x; Summer Games 145.04/2.42x.
- Forced PAL fps/ratio: backdrop 200.51/4.01x; direct 141.60/2.83x; indirect 117.09/2.34x; 160B 150.84/3.02x; 320C 141.71/2.83x; DLI 149.11/2.98x; TIA 142.90/2.86x; Summer Games 125.17/2.50x. Forcing PAL is a workload measurement, not game/PAL compatibility validation.
- Reports under BuildArtifacts/logs: vcs7800-bench-dma-reuse.txt and vcs7800-bench-dma-reuse-pal.txt. Sequential timings remain variable; >=3x for every case is not met.
- Phase 2 remains open: next profile/optimize Board.Tick and pin sampling paths without changing master-clock behavior. No Phase 3, UI changes, commits or publication.

## Completion plan Phase 2 — MARIA palette cache

- Replaced per-pixel ApproximateArgb evaluation in Maria.Render with two private, process-wide 256-entry tables (color/monochrome), built with the unchanged formula. No timing, DMA or pixel-index changes; the mode is selected at render time as before.
- Added exhaustive RGB-path comparisons for all 256 colors in both modes and a warmed common VideoPort/BufferedMonitor presentation allocation test. Static tables allocate only at initialization, outside measured frames.
- Slice Release build: zero warnings/errors; 383 Atari and 147 web passed, all golden hashes unchanged.
- Unprofiled NTSC 600-frame results (fps / ratio): backdrop 106.78/1.78x; direct 148.86/2.48x; indirect 115.79/1.93x; 160B 150.44/2.51x; 320C 114.58/1.91x; DLI 152.35/2.54x; TIA 113.14/1.89x; Summer Games 117.72/1.96x. Sequential runs remain variable; no controlled global speed-up claim. >=3x still not reached.
- Allocation remains zero for backdrop/TIA and 15100800 bytes for other fixtures. Maria.BeginLine creates a RunDma iterator per active line; the residual total is consistent with 104 bytes per active line, but allocation-stack attribution has not been captured.
- Refreshed dotnet-trace sampled-thread-time profile: exclusive percentages Board.Tick 80.57%; MOS6502.SpecialCycle 4.13%; Maria.StepDma 3.60%; VideoPort.Present 2.21%; MOS6502.Fetch 1.95%; RunDma.MoveNext 1.61%; CastHelpers.IsInstanceOfInterface 1.39%; Maria.Tick 1.10%; FrameBenchmark.Advance 1.01%; MOS6502.PreviewBusCycle 0.53%. Present was 22.27% in the original profile; percentages are relative sampled attribution, not absolute timings.
- External files: vcs7800-bench-palette-cache.txt, vcs7800-bench-palette-profiled.txt and vcs7800-palette-cache.nettrace under BuildArtifacts/logs. No new tool/package install.
- Next: address residual DMA iterator allocations under sequencer and golden regressions. Phase 2 remains open, PAL/browser measurements and Phase 3 not done.

## Completion plan Phase 2 — First allocation optimization

- Following the sampled Board.Tick hotspot, replaced TIA AudioLevel LINQ Sum with explicit access to its two fixed channels, preserving order and each channel's contribution. No waveform, phase or board timing changes.
- Added a warmed 4096-read allocation regression: zero current-thread bytes, with the expected mixed output. All golden audio/video hashes unchanged.
- 600-frame allocations dropped from 570950400 to zero for backdrop/TIA, and from 586051200 to 15100800 for graphical/DLI/Summer Games fixtures. Residual DMA/other allocations are not eliminated or yet allocation-stack-profiled.
- A first foreach variant showed worse throughput and was replaced by explicit two-channel access. Preserved all measurements, including unfavorable results. Original code was temporarily rebuilt/rechecked for comparison and then replaced by the final direct-access variant.
- Final unrolled-run NTSC fps: backdrop 74.31, direct 109.54, indirect 93.49, 160B 85.28, 320C 121.14, DLI 108.32, TIA 83.43, Summer Games 70.01. Original recheck also varied (37.89–115.42 fps); do not claim a throughput improvement from these sequential, non-isolated runs. >=3x target not met.
- External reports retained: vcs7800-bench-audio-loop.txt, vcs7800-bench-audio-loop-repeat.txt, vcs7800-bench-original-recheck.txt, vcs7800-bench-audio-unrolled.txt in BuildArtifacts/logs. No attribution to background load without evidence.
- Slice Release build succeeded, zero warnings/errors; 380 Atari and 147 web tests passed. No UI changes or Phase 3 work.
- Next: profile residual allocations and optimize MARIA RGB rendering (the existing VideoPort.Present hotspot) under golden-hash protection; repeat controlled throughput measurements.

## Completion plan Phase 2 — Historical baseline and profile

- Phase 1 document-path mismatch is handled by following governing root/fixed-filename instructions; nested documents and OPENPOINTS are not created. The repeated owner proceed instruction is used to begin performance work with that explicit exception, not to claim literal Phase 1 DoD compliance.
- Added ThingVCS7800.Bench to the Atari slice: 30 warm-up frames, 600 measured frames per built-in 7800 golden demo and optional local Summer Games, attached common monitor and 44100 Hz discard speaker. No copyrighted ROM copied.
- NTSC unprofiled results (fps / nominal real-time ratio): backdrop 108.50/1.81x; direct 137.11/2.29x; indirect 139.16/2.32x; 160B 144.23/2.40x; 320C 123.44/2.06x; DLI 107.10/1.79x; TIA 109.78/1.83x; Summer Games 98.51/1.64x.
- Current-thread allocation: 570950400 bytes for backdrop/TIA, 586051200 for the other fixtures over 600 frames. About 91–94 Gen0 collections; steady-state allocation and >=3x targets are not met. PAL benchmark option exists but full PAL measurement not executed.
- Used already-installed dotnet-trace 10.0.750501, `dotnet-sampled-thread-time` profile on Windows. Initial cpu-sampling invocation was rejected (Linux-only profile); corrected capture and report succeeded. No tool installation.
- Exclusive sampled percentages, top ten before core changes: Board.Tick 64.63%; VideoPort.Present 22.27%; MOS6502.SpecialCycle 2.91%; Maria.StepDma 2.67%; MOS6502.Fetch 1.46%; Maria.RunDma iterator MoveNext 1.16%; CastHelpers.IsInstanceOfInterface 0.97%; Maria.Tick 0.93%; FrameBenchmark.Advance 0.75%; Maria.Render 0.59%. Sampling/inlining affects attribution; this is not an allocation-stack profile.
- Reports: `D:\Dev\BuildArtifacts\logs\vcs7800-bench.txt`, separate `vcs7800-bench-profiled.txt`, and `vcs7800-baseline.nettrace`. Baseline timing run was not concurrent with tests/builds; profiled timings are not used as baseline.
- Four benchmark tests added for metrics, NTSC/PAL frame counts and validation. Slice Release build: zero warnings/errors; 379 Atari and 147 web passed, all golden hashes unchanged.
- Next: inspect profiled VideoPort.Present/Board.Tick allocation paths before optimizing; capture allocation stacks as needed. Phase 2 remains open; no Phase 3, UI changes, commits or publication.

### Phase 1 Git prerequisites and placeholder renames — latest increment

- Git execution is now available through the explicit operational MSBuild target `ops/maintenance/AtariRenames.proj`. Earlier claims that Git could not be executed are superseded.
- Ran genuine `git status --short`: numerous existing modified/untracked files span Atari, Thing64/65, shared libraries and ops. No reset, commit, push or unrelated staging performed. The owner's repeated proceed instructions are treated as continuation without commit.
- Executed the three requested `git mv` operations: A7800 Class1.cs to Board.cs, ThingVCS Class1.cs to LinearCartridge.cs, and Atari UnitTest1.cs to BoardTests.cs. Class names/content unchanged. Git cached diff confirms three R100 renames; these renames are staged, existing unstaged source changes retained.
- Whole-repository Release build succeeds, now reports 12 existing NU1902/NU1903 advisories for ImageSharp 3.1.11 in Thing64/Thing65 WebStudio. These are not suppressed or fixed by Atari cleanup; previous zero-warning incremental output did not establish a vulnerability-free repository.
- Atari suites pass: 375 core and 147 web, external TRX logs refreshed. Browser/manual checks not done.
- Remaining Phase 1 literal DoD mismatch: root fixed-name documentation is required by governing instructions rather than nested documents/OPENPOINTS, and provenance/tooling/parity assertions remain in the audit by design. No claim of full plan completion and no Phase 2 work.

### Phase 1 character-viewer cleanup — latest increment

- Removed PETSCII and screen-code options from Atari HexViewer and MemoryDump. Both retain ASCII and their original panel/select classes and positions.
- Removed legacy conversion functions and reverse-screen-code rendering from the memory ES module; binary viewer now renders only printable ASCII and dots. Corrected the RAM snapshot comment to avoid claiming CPU-decoded ROM/I/O inspection.
- Added a regression requiring ASCII and rejecting Commodore encodings in both viewers and the memory renderer. Existing class-parity tests remain green; no test removed or weakened.
- Whole-repository incremental Release build succeeded with zero warnings/errors. 375 Atari and 147 web tests passed; external TRX logs refreshed.
- Browser JavaScript execution and visual comparison remain not done. Historical notes about retained not-Atari encodings below no longer describe active viewers.
- Git-history renames and documentation convention divergence remain unresolved; no Phase 2, commit or publication.

### Phase 1 final source audit — current increment

- Audited Atari Razor, C# and JavaScript for C64/Thing64/PETSCII/KERNAL references. Remaining occurrences are source provenance, parity tests, excluded one-shot tools, assistant instructions explicitly rejecting C64 hardware and text encodings explicitly labelled not Atari. No new C64 bus/drive functionality found in active paths.
- Renamed the internal Monaco theme registration and use to `thingvcs7800`, preserving all colors/options. Added a regression for matching registration/use and absence of the old theme identifier. Visual execution is not tested.
- Corrected README/USAGE claims that the workload was still missing; official installation and successful repository build are now reflected.
- Verified placeholder naming candidates: A7800 Class1.cs contains Board; ThingVCS Class1.cs contains ICartridgePinout/LinearCartridge; UnitTest1.cs contains BoardTests. Git history-preserving renames remain unexecuted because no Git tool is available.
- Slice Release build succeeded with zero warnings/errors; 375 Atari and 146 web tests passed. TRX logs remain outside the repository.
- Phase 1 DoD is not fully met: labelled legacy encodings and tooling/provenance do not satisfy a literal grep-only-comments requirement; root documentation follows higher-priority fixed-filename instructions rather than the plan's nested layout. No silent claim of completion or Phase 2 work.

### Thing65 snapshot regression resolved — latest validation

- Aligned legacy Thing65 Board.CaptureMemory with the Thing64/shared MemoryCapture format: append BASIC and KERNAL ROMs, leaving RAM, Color RAM, VIC registers, character ROM, bank and CPU-port offsets unchanged. No CPU memory decoder or emulation timing change.
- Extended the existing integration test to compare first/last bytes of both ROM snapshots with CPU-visible ROM reads; existing RAM-under-ROM assertions remain.
- Targeted MemoryViewTests: 10 passed. Full Thing65 suite: 546 passed, 258 skipped, zero failures. Skipped external diagnostics are not validated.
- Whole-repository incremental Release build succeeded with zero warnings/errors. Recompiling Thing65 earlier exposed existing nullable warnings CS8618/CS8600 and tracing warning CS0649; the incremental build does not demonstrate a warning-free clean build.
- Atari regression suites: 375 core and 145 web passed. External TRX/error logs refreshed under `D:\Dev\BuildArtifacts\logs`.
- Phase 1 final audit/Git/documentation constraints remain open. No Phase 2, commit, publication or browser validation.

### Repository build unblocked — latest validation

- Found Blazor WebAssembly and DevServer 10.0.11 in the existing global package cache. Aligned both Thing64 and Thing65 WebComputer references to 10.0.11, keeping net10.0 and their existing WebAssembly structure.
- `dotnet restore ThingRetro.slnx --source D:\Dev\NuGetLocalFeed` succeeded without an external source. No new package downloads or workload installations.
- Corrected another 33 obsolete MSTest assertions in ThingMOS and Thing65 to `ThrowsExactly`, preserving exact exception checking.
- Whole-repository Release build now succeeds (exit code 0); one pre-existing CS0649 warning in Thing65 TestC65Boot tracing remains. Earlier build-failure notes below are historical.
- Release test results: 375 Atari, 145 Atari web and 140 ThingMOS passed.
- Thing65 suite: 545 passed, 258 skipped, 1 failed. Repeated execution confirmed `MemoryViewTests.Board_ShouldHandOverItsMemory` fails because Board.CaptureMemory returns 70722 bytes while the shared MemoryCapture reader requires 87106 (includes BASIC/KERNAL ROMs). This is independent of the assertion API changes; no assertion removed, skip added or core format changed to hide it.
- TRX and error logs remain under `D:\Dev\BuildArtifacts\logs`. Browser execution not tested.
- Phase 1 is not declared complete: Git renames, documentation convention divergence and final audit remain open. No Phase 2, commit or publication.

### Resumed repository build diagnosis

- Confirmed `wasm-tools-net10` remains installed; no reinstall or framework change.
- Repository build errors identify two independent problems: obsolete MSTest `Assert.ThrowsException` calls and net11 Blazor package references in the net10 Thing64/Thing65 WebComputer projects.
- Migrated 21 assertions in eight Thing64 test files to MSTest 4 `Assert.ThrowsExactly`, preserving exact exception-type checking and returned exception assertions.
- Thing64 test project Release build succeeded with zero warnings/errors. Its suite passed 339 tests and skipped 257; skipped tests were not validated.
- Atari regression suites passed 375 core and 145 web tests in Release. TRX files are outside the repository in `D:\Dev\BuildArtifacts\logs`.
- Whole-repository Release build still fails after the assertion fix. External error log refreshed at `D:\Dev\BuildArtifacts\logs\thingretro-build-errors.log`.
- Exact package search for Microsoft.AspNetCore.Components.WebAssembly in `D:\Dev\NuGetLocalFeed` returned no results. No package reference changed or external package feed used: the authorization was for the workload, not a repository dependency migration.
- Phase 1 remains open; no Phase 2 work, commits, publication or manual browser validation.

### Official workload installation — latest status

- Owner explicitly authorized installation of wasm-tools-net10 from official Microsoft sources.
- Installed using `dotnet workload install wasm-tools-net10 --source https://api.nuget.org/v3/index.json`; exit code 0. The installer updated workload metadata to 11.0.100-rc.3.26524.4 and installed .NET 10.0.14 WebAssembly/AOT/Emscripten packs under SDK 11 RC3. No project framework changed.
- `dotnet workload list` confirms wasm-tools-net10 is installed. Earlier missing-workload/no-workload notes below are historical.
- Atari slice Release build: exit code 0, zero warnings/errors. Release suites: 375 Atari and 145 web passed; external TRX logs refreshed.
- Whole-repository Release build still returns exit code 1 after installation. Error log saved outside the repository at `D:\Dev\BuildArtifacts\logs\thingretro-build-errors.log`. Remaining repository build errors have not been resolved; successful workload installation does not satisfy the whole-repository build DoD.
- Git prerequisites, documentation-convention divergence and manual visual validation remain open. No commit, publication or Phase 2 work.

### Binary viewer cleanup

- Removed PRG load-address detection, address translation and first-byte coloring from Atari HexViewer. Every extension now uses file offsets; A78 metadata remains independent of CPU mapping.
- Preserved original class expressions and panel order. Corrected remaining PRG/C64 comments and ProjectStore Run comment.
- Added bUnit regression for a `.prg` file beginning with $01/$08: raw bytes are displayed without an invented $0801 load address.
- Slice Release build passed with zero warnings/errors; 375 Atari and 145 web tests passed. Browser/manual validation not done.
- No Git operations, workloads, package changes or Phase 2 work.

### Usage and final targeted audit

- Translated the WebComputer/Studio introduction and build/asset instructions in root USAGE to English. Corrected stale wording to distinguish plain JSR from generated farcalls and explain their MARIA DMA constraint.
- Targeted searches found no C64/Thing64/KERNAL references in WebComputer C#, Razor or JavaScript, and none in shared web C#. No PRG load-address or removed VIC/ROM decoder paths remain in the active Studio source.
- Remaining Thing64 references include provenance, source-parity tests, intentionally retained one-shot tooling and the shared Monaco theme identifier; not-Atari text encodings are explicitly labelled.
- Slice Release build rechecked: zero warnings/errors. No source behavior changes in this documentation increment; last complete suite results remain 375 Atari and 145 web.
- SDK inventory: .NET 10 RC1 and .NET 11 RC3 are installed, with no repository global.json. SDK selection was not changed to work around missing workloads.

### Current open requirements

- Git status and history-preserving renames: blocked by unavailable Git execution tooling.
- Whole-repository build: blocked by missing wasm-tools-net10. Attempted `dotnet workload install wasm-tools-net10 --source D:\Dev\NuGetLocalFeed --skip-manifest-update`; installation failed because `microsoft.net.runtime.webassembly.sdk.msi.x64` version `10.0.14` is absent from that feed. Installer rolled back; subsequent `dotnet workload list` confirms no workloads installed. No external feed or retarget used.
- Atari slice Release build rechecked after the failed installation: zero warnings/errors. Whole-repository build remains unverified as successful; Phase 1 cannot meet its DoD in this environment.
- To unblock, provision the required workload and its complete dependency set locally for the selected SDK, or obtain explicit authorization for a different source. Merely retrying with the same local feed cannot resolve the missing package.
- Documentation follows the governing root/fixed-filename convention, not the plan's nested files. README now includes current-state sections matching the Thing64 organization; historical increment details are retained.
- Full source audit and manual visual/browser comparison remain open.
- Replaced the existing xUnit2012 Any/Assert.True assertion with the equivalent predicate Assert.Contains assertion; coverage unchanged.
- Latest slice Release build: zero warnings/errors. Both suites passed: 375 Atari, 144 web. External TRX logs refreshed.
- No Phase 2 performance work started.

### RAM renderer and installation documentation

- Removed unused Commodore ROM decoder and CPU-port region logic from the ported RAM renderer. Region labels now reflect known RAM versus unavailable bytes; default text encoding is ASCII.
- Corrected ProjectStore comments about PRG/CRT and the nonexistent Atari CLI.
- Added a source-contract regression against BASIC/KERNAL overlays and Commodore port decoding. No existing test was removed or weakened; web count increases to 144.
- Added installation prerequisites and slice build instructions to root USAGE; documented the RAM snapshot boundary and solution structure in root ARCHITECTURE.
- Slice Release build passed with the existing xUnit2012 warning; 375 Atari and 144 web tests passed. JavaScript browser execution/manual comparison: not done.
- Removed the disabled VIC-II Memory view buttons (Charset/Sprites/Screen/Bitmap) and their unused JavaScript rendering, Pepto palette and charset-region export. Bytes navigation, row layout and copy-as-byte behavior remain original.
- Updated the old test requiring disabled VIC views to require their absence and an enabled Bytes view; Snapshot/Close assertions remain. This is a corrected product contract, not removal of coverage.
- Source-contract regression now also rejects VIC charset, bitmap, Pepto palette and charset-export code.
- Slice Release build and both suites re-run successfully: 375 Atari and 144 web tests; existing xUnit2012 warning remains. Browser/JavaScript runtime validation: not done.
- Full audit still open: explicit not-Atari legacy text encodings remain, shared Monaco theme identifiers intentionally preserve the Thing64 theme. Repository build/workload and Git rename prerequisites remain unresolved. No Phase 2 work.

- Read the Thing64 README, architecture and sample documentation before editing.
- Removed the incorrect Thing64.WebComputer publish command and described the current server-side host honestly.
- Capture tooltip now describes a PNG saved in the project, not Commodore character/screen files.
- Hex viewer comment describes A78 offsets; retained legacy PETSCII/screen-code options explicitly labelled `not Atari`, as permitted by the plan. Image comment refers to approximate Atari colors.
- No layout classes or component order changed. Browser comparison: not done.
- Release WebStudio build succeeded with zero warnings/errors; 375 Atari and 143 web tests passed.
- Added `ThingVCS7800/src/ThingVCS7800.slnx` with seven Atari projects and ThingMOS/ThingVCS/common peripheral dependencies; both one-shot porting utilities stay outside both solutions and now warn not to run again.
- Renamed the image viewer's local `c64` variable to `atari`; corrected stale cartridge and CSS comments without layout changes.
- Slice Release build succeeded (one pre-existing xUnit2012 warning); 375 Atari and 143 web Release tests passed. Updated external TRX logs in BuildArtifacts.
- Whole-repository Release build attempted and blocked by NETSDK1147: `wasm-tools-net10` is missing for Thing64/Thing65 WebComputer under the selected .NET 11 SDK. No workload installed and no projects retargeted. This DoD item is not satisfied.
- Remaining: full leftover-text audit, history-preserving source-file renames, documentation consolidation and successful whole-repository build. Phase 2 has not started.
- Documentation stays at the repository root under the required fixed filenames; the plan's nested documentation and OPENPOINTS filename conflict with the governing project conventions. No new nested documents were created.
- No porting tools were deleted; Git history-preserving renames cannot be executed with the available tools. No commit or publication.

## WebStudio assistant dependency security — ISOLATED BY DEFAULT, LEGACY UPGRADE BLOCKED
- Standard builds exclude RalfAI/Markdig and their ImageSharp dependency (`EnableRalfAiAssistant=false`). The panel remains in place but is disabled.
- Explicit opt-in builds (`EnableRalfAiAssistant=true`) retain the original assistant and the unresolved legacy advisories. This is dependency isolation, not a repair of RalfAI or a production security certification.
- RalfAI.Core updated to 1.0.6; its transitive ImageSharp remains 3.1.11 with known moderate/high advisories.
- Tested direct ImageSharp 3.2.0: vulnerability audit reported none, but build requires an unavailable Six Labors license.
- Removed the override rather than bypassing license enforcement. No license was acquired or included.
- Next: provide a valid license according to vendor terms, or replace/isolate the RalfAI image dependency. Do not publish the current development Studio as a secure service.
- Evaluation recorded in `ops/references/imagesharp-upgrade-evaluation.json`; real provider compatibility is still unvalidated.

## Implemented in this increment
- ThingVCS logical cartridge connector and immutable raw linear ROM.
- ThingVCS7800.A7800 board with removable CPU socket, cartridge connector, RAM and development CPU execution.
- Shared ThingRetroEmu video/audio ports; NES video adapter and frame presentation.

## Next
- Implemented functional RIOT 6532 ports, RAM, interval timer and IRQ in ThingVCS; removable board socket, register decode and CPU IRQ wiring.
- Implemented shared DE-9 control ports, RIOT direction-input wiring and shared keyboard/USB selector in the unchanged Computer window organization. Analog/Commodore mouse choices are disabled for Atari only; existing Thing64 defaults are unchanged.
- Implemented partial TIA digital input chip in its own socket: single-button INPT4/5, VBLANK D6 latch, D7-only bus output and reset/clock wiring. Synthetic coverage only.
- Implemented clock-sampled RIOT PA7 positive/negative edge detection, address-selected IRQ enable, independent edge/timer acknowledgements and board IRQ integration. Synthetic regression coverage; no sub-cycle race validation.
- Pending full board mirrors, diagnostic validation, native two-button/analog inputs and manual frontend/controller verification.
- Implemented first MARIA register/raster stage in a removable socket: BACKGRND output, MSTAT vblank, DPP/CTRL latches, WSYNC-to-RDY and shared video presentation. CPU-driven backdrop test ROM is available in the Computer Cartridge menu.
- Implemented functional normal-header direct 160A object traversal, DLL zones and line RAM with transparency/palette lookup; cartridge-backed CPU demo in Computer. Up to 64 objects per line; unsupported modes are not reinterpreted as 160A.
- Implemented extended headers, indirect 160A map/character fetches, CHARBASE and CWIDTH, with a CPU-driven indirect test cartridge in Computer.
- Implemented 160B write-mode cell composition, palette selection and persistent extended-header write-mode latch; CPU-driven 160B demo in Computer.
- Implemented DLL holey-DMA masks for direct and indirect graphics, CWIDTH-pair suppression and diagnostic counters, with synthetic bus-read tests.
- Implemented functional zone-load DLI pulses and MARIA NMI pin connected through the board CPU socket, including reset/disconnection tests and handler execution in a flat-memory test harness.
- Implemented low RAM/stack aliases backed by canonical main RAM, with board-level push/pull, JSR/RTS and repeated DLI/RTI tests. DLI demo is now available in Computer.
- Implemented 320 read-mode half-cell palette decoding, combined 320A/B/C/D functional coverage and a CPU-driven 320C demo in Computer.
- Implemented Sally HALT adapter using the core's bus-disable gate while retaining NMI sampling; Computer installs it by default. Board connects HALT to MARIA DmaBusy/WSYNC. Estimated startup/header/data budget creates a bounded busy window; synthetic HALT/NMI tests exist.
- Implemented bounded 426-clock functional DMA traversal with pre-fetch cost checks, CWIDTH-pair budgeting and HALT/WSYNC until next line on saturation; overloaded direct/indirect lists have bus-read regressions.
- Implemented functional 4/6-master-clock CPU slots for decoded TIA/RIOT accesses, separate master-clock/slow-access counters and Computer pacing based on elapsed clocks. Bus accesses from MARIA or direct inspection do not charge slow CPU slots.
- Pending full low I/O mirroring/deep-stack cases, exact DLI timing/width, interleaved cycle-exact DMA fetches, precise visible timing/palette and SALLY phase-accurate clocks/electrical handoff. Fixed 4:1 clock ratio and backdrop-only output are provisional, not game rendering.
- Hardware documentation validation and TIA audio/video remain pending.
- Implemented conservative A78 legacy v1-v3 parser and Computer loading/title integration for linear NTSC images; unsupported metadata is rejected. Reference: a7800 cartridge loader https://github.com/7800-devtools/a7800/blob/master/src/devices/bus/a7800/a78_slot.cpp. Coverage uses synthetic headers, not externally validated games.
- Pending A78 v4, board-specific decoding, BIOS/control latch and cartridge mappers.
- Common monitor and speaker wiring in NES desktop and Atari Computer frontend.
- Implemented: ThingVCS7800.Computer WinForms shell using Thing64's shared monitor/video components and window organization; cartridge loading, pause/reset and bounded development CPU pacing.
- Next for Computer: real Atari chips, video/audio and controller wiring; manual Windows UI verification.
- ThingVCS7800.WebStudio: shared 6502 assembler, cartridge build/export, debugger, source mapping and project workspace after the core is usable.
- Diagnostic ROM validation before game compatibility claims.

## Allineamento ThingNES.Computer

- Rinominato Desktop in Computer sotto ThingNES/src e nelle soluzioni. ComputerForm con MonitorControl/VideoMenu comuni, menu Peripherals/Video e contestuale, senza toolbar/status/help personalizzati.
- Video e audio via contratti comuni; registrazione/ascolto simultanei con AudioSplitter/WaveRecorder/PcSpeakers. PCM APU adattato ad AudioPort, CLI WAV invariato. 97 test NES superati, inclusi tre nuovi test di cablaggio.
- Verifica manuale Windows ancora da fare; nessun cambio ai mapper/CPU/PPU o nuova certificazione giochi. NesMachine resta API esistente, zoccoli chip NES e controller comuni nativi sono futuri; nessun WebComputer/Studio NES aggiunto in questa fase.

## WebComputer e WebStudio — base avviata

- Due host Blazor Server, RCL condivisa e test sotto ThingVCS7800/src/, aggiunti alla soluzione ThingRetro.slnx: sessioni isolate, caricamento cartucce/dimostrazione, monitor RGB via cavi comuni, joystick browser, step/reset e run limitato a 10 frame/s.
- Studio con sorgente 6502 singolo, template, build reale ThingMOS, cartuccia lineare 16 KiB/A78 v3, download sorgente e ultima build, prova sullo stesso monitor. Non ancora uno Studio equivalente a Thing64 completo.
- Da completare: persistenza/import progetti, debugger/source mapping, editor grafici, audio browser, pacing/trasporto più efficiente, menu video/BIOS/periferiche completi e validazione manuale browser. App locali senza autenticazione; non pubblicate.

## BIOS / control lock / 2600

- BIOS ROM rimovibile 4/16 KiB, overlay delle letture in alto e installazione/rimozione dalla form esistente. Nessun firmware Atari distribuito. Avvio diretto rimane default; HardwareBoot abilita BIOS e reset del latch.
- INPTCTRL funzionale D0 lock, D2 BIOS disable, D1 selezione 7800/2600; alias delle scritture TIA prima del lock. Test CPU BIOS sintetico → trampoline RAM → cartuccia, reset/relock e validazione senza sostituzione su errore.
- 2600 funzionale iniziale: bus 13 bit, RAM/registri RIOT specchiati, CPU 6 master clock senza ingresso IRQ, MARIA esclusa. Raster TIA, playfield/player/missili/ball, collisioni, WSYNC/RDY, NUSIZ e HMOVE funzionali. Cartucce Linear 2/4 KiB e F8/F6/F4 8/16/32 KiB tramite API e caricamento desktop esplicito. Diagnostica con VSYNC/VBLANK/WSYNC e joystick verificata sul monitor comune.
- Ancora aperti: verifica giochi reali/Windows, timing oggetti/HMOVE/blanking ciclo-esatto, palette e viewport PAL/NTSC calibrati, mapper/Superchip/ingressi analogici aggiuntivi, caricamento web e boot/autenticazione BIOS reali. Il nuovo percorso non equivale a compatibilità 2600 completa.

## POKEY periferiche e oscillatore indipendente

- Pin logici opzionali POT, matrice tastiera/modificatori/Break, seriale con clock esterno e uscita. POTGO/ALLPOT con conversione lenta/rapida, KBCODE e debounce funzionale, SERIN/SEROUT 8N1 ed errori/IRQ, SKREST e SKCTL break/reset.
- STIMER ritardato quattro clock senza cancellare IRQ pendenti. Oscillatore cartuccia nominale configurabile con accumulatore razionale guidato dai master clock, indipendente da PAL e slot CPU lenti. Dieci nuove regressioni, 339 test Atari superati.
- Ancora aperti: seriale con clock interno/asynchronous/two-tone (`UnsupportedSkctlModes`), rollover tastiera e circuito analogico POT, cablaggio esterno delle periferiche, validazione elettrica delle fasi timer/IRQ, calibrazione oscillatori reali, TIA completa a due fasi e risposta analogica. Questo incremento NON chiude tutto l'obiettivo né certifica POKEY completo.

## Accuratezza audio TIA / POKEY

- TIA: confronto AUDF e wrap a 31 su cambio frequenza in corso; divisore per tre separato; AUDC $0B costante; regressioni dei periodi polinomiali 15/31/511.
- POKEY: rumore 4/5/9/17 bit e gating, RANDOM, AUDCTL clock 28/114 e fast +4, concatenazione 16 bit (+7 fast), filtri CH3/4, STIMER funzionale e timer IRQ 1/2/4 attivi bassi. IRQ esposto sul chip opzionale, non collegato alla CPU della scheda in assenza di un cablaggio documentato.
- 15 nuovi casi, totale 329 test Atari. Da completare: seriale, tastiera, POT, SKCTL esteso, fasi timer/IRQ/STIMER misurate, oscillatore cartuccia indipendente, TIA a due fasi e confronto analogico/hardware. Non POKEY completo, non ciclo-esatto.

## Controller nativi a due pulsanti

- Collegato ITwoButtonJoystick comune alla TIA: INPT0/1 = P1 fire2/fire1, INPT2/3 = P2 fire2/fire1; D7 attivo alto, bit bassi open bus. Modalità controllata da RIOT PB2/PB4 e DDR, fallback a un pulsante con fire combinati.
- Computer abilita l'opzione twoButtons già presente nei simulatori comuni; nessun nuovo pin universale, nessuna toolbar. Otto nuovi casi sintetici, totale 314 test Atari e 50 comuni superati. Tastiera/USB e giochi da validare manualmente; LightGun e ingressi analogici ancora da collegare.

## Diagnostica audio e registratore comune

- ROM 6502 TIA tone/noise disponibile nel menu Cartridge esistente e via CLI `CartridgeInspector --tia-audio-diagnostic`. Esportati WAV NTSC/PAL da un secondo e risultato JSON; entrambi 44100 campioni, registri programmati dalla CPU verificati.
- `ThingRetroEmu.Audio.WaveRecorder` implementa ISpeaker e si collega tramite AudioCable comune: PCM16 mono, header RIFF finalizzato su Dispose, validazione stream/rate e limite dimensioni RIFF. Copertura xUnit nella suite Atari anche per il componente comune. Integrato come registrazione arbitraria nella form tramite `AudioSplitter` comune, senza sostituire implicitamente il writer NES. Menu Peripherals/contestuale Audio recording; ascolto e WAV simultanei, registrazione disponibile anche senza dispositivo audio Windows. Stop/cambio cartuccia/reset/cambio standard/chiusura finalizzano il file; pausa non aggiunge campioni. UI da verificare manualmente.
- Nessun ascolto manuale o confronto con hardware: è verifica sintetica del percorso completo. AudioPort consegna blocchi da 10 ms, coda parziale non esportata a durate arbitrarie.

## Audio TIA funzionale

- Due canali nello zoccolo TIA esistente; registri AUDC/AUDF/AUDV, volume-only, toni puri/divisi e rumore polinomiale/gated funzionale. Clock master/228 indipendente da HALT e raster MARIA. Campioni verso AudioPort comune ogni quattro master clock, con miscela TIA/POKEY e headroom fisso.
- Da validare/completare: fasi audio e polinomi hardware, transizioni dei registri, risposta analogica, guadagni e confronto con registrazioni/diagnostiche esterne. Audio TIA implementato funzionalmente, non ciclo-esatto; video TIA resta assente. Ascolto Windows non ancora verificato.

## Decodifica e mirroring scheda 7800

- Decoder unico di chip-select/offset condiviso da letture, scritture e preview degli slot CPU: mirror TIA/MARIA su A8/A9; mirror registri RIOT su A5/A6/A8; RAM RIOT $0480–$04FF/$0580–$05FF collegata al chip nello zoccolo.
- RAM principale $1800–$27FF e alias bassi con overlay I/O; RAM alta sottostante non alterata da scritture ai mirror dei registri. RIOT/TIA, incluse finestre specchiate e RAM RIOT, seguono il modello lento 6 clock.
- 14 nuovi casi automatici, inclusa scansione dei 65536 indirizzi, tutte le combinazioni dei mirror RIOT, rimozione chip/open bus e accessi CPU lenti. Totale 271 test superati. Matrice DLI invariata; Summer Games rieseguito per 180 frame senza troncamenti/clamp.
- Limiti espliciti: BIOS/lock di controllo e modalità 2600 non implementati; alias $2800 dipendente da revisione non inventato; spazio $2800–$3FFF non assegnato in assenza di future periferiche. Non una decodifica elettrica completa di tutte le revisioni 7800.

## Consolidamento MARIA / SALLY

- Implementato sequenziatore DMA a master clock: acquisizione DLL/header/grafica distribuita, dati letti dal bus al momento del fetch, HALT con avvio/rilascio allineati a quattro clock, deadline di riga e cancellazione su reset/rimozione bus.
- DLI della DLL successiva dopo acquisizione post-render; NMI conservata durante HALT. Il DLI iniziale ora viene emesso dopo grafica e terminatore, con overhead conteggiato di 17 master clock. Test dedicati coprono ordine dei fetch, reset durante overhead, livello NMI mantenuto e nuovo fronte dopo RTI. Corretto bootstrap DLL: la prima riga non decrementa l'offset né acquisisce il successore. Il fixture denso ora serve tutte le richieste su righe distinte, senza introdurre una coda NMI artificiale. Confronto con MAME come riferimento funzionale, non certificazione hardware. Validazione elettrica/diagnostiche esterne ancora aperte.
- Summer Games e Winter Games: esecuzioni corrette da 180 frame ancora senza righe troncate.
- Implementate fasi logiche PHI1/PHI2: preview senza side effect del prossimo accesso SALLY, selezione anticipata dello slot 4/6 clock, accesso all'ultimo clock PHI2 e pin di consenso MARIA al confine PHI1. Test su tutti i 256 opcode e su handoff/ritorno di accessi lenti.
- Driver MAME completo archiviato e consultato per DLI: impulso NMI come evento scheduler, non misura elettrica. Nessuna diagnostica DLI esterna eseguita in questo incremento.
- Matrice sintetica NTSC/PAL con/senza DLI iniziale esportata: su due frame NTSC 480/480 senza startup e 482/482 con startup; PAL 580/580 senza startup e 582/582 con startup. Zero richieste non servite, distanza minima 452 clock. Il precedente doppio evento a 23 clock è eliminato correggendo il bootstrap. Tutti i casi passano. Dettagli in `ops/references/dli-matrix/README.md`; non validazione hardware esterna.
- Implementati caricamento DLL successiva nei sei clock post-render e overhead DLI di 17 master clock, con cache, conteggio dei clock trascorsi, deadline e WSYNC su clamp. Diagnostica NTSC post-render aggiornata: 480 eventi serviti/RTI su due frame, 8160 clock di overhead, zero clamp/troncamenti; bootstrap e ultimo successore invisibile esclusi dal conteggio delle transizioni.
- Secondo riferimento ProSystem archiviato e confrontato: diverge da MAME sul bootstrap e usa NMI come chiamata immediata, non pin. Nessuna misura elettrica ricavabile. Matrice estesa con latenza osservata dell'incremento handler: 76–84 clock senza startup, 74–84 con startup in NTSC/PAL; osservazioni dopo Board.Tick, non RTI né timestamp elettrici. Quattro regressioni verificano ordine e completamento dell'incremento prima del prossimo DLI.
- Da completare: validazione elettrica delle fasi/clock stretching, temporizzazione DMA, durata dell'impulso NMI, confronto indipendente del bootstrap e regole di overflow/defer della DLL; diagnostiche esterne. La nuova diagnostica è sintetica, non una prova hardware indipendente. Non dichiarato ciclo-esatto.

## PAL / NTSC comune — DA RIVEDERE

**Promemoria richiesto dall'utente:** il supporto attuale è provvisorio; rivedere architettura e comportamento Auto/PAL/NTSC prima di considerarlo consolidato. Verificare la distinzione tra standard della macchina, segnale video, cavo e monitor, oltre a rilevamento automatico, override e conseguenze del cambio di modalità.

- Implementati Auto/PAL/NTSC nel VideoPort comune, Composite Auto nel VideoMenu e switch console opt-in nel Computer 7800.
- A78 PAL accettato; clock, raster MARIA e pacing cambiano in base alla regione; il cambio effettivo riavvia la macchina. Il cavo composito rimane distinto dalla configurazione hardware.
- Da completare: palette PAL misurata, area attiva calibrata, timing DMA/DLI e audio precisi, prove con ROM PAL reali e verifica manuale dei menu/cavi Windows. Nessuna modifica ai clock di Thing64/NES implicita in questo incremento.

## Da vedere dopo — Atari Development Card

- [ ] Documentare ed emulare la scheda Atari 7800 Development Card (C300358), prima di tentare l'esecuzione di **Symbolic Debugger & Downloader (1988) (Atari)**.
- ROM allegata identificata come `Devcard`: A78 v1, 16 KiB, flag originali `$0006`, NTSC. SHA1 del payload: `4df3657f57e3086bee26fb5c6ea946c509d08553`.
- Riferimento archiviato: `ops/references/mame-a7800-software.xml`, voce `devcard`, dichiarata `supported="no"`; il tipo POKEY assegnato è annotato come errato. Non usare questa voce per inferire il cablaggio.
- [ ] Reperire schemi/manuali e verificare decodifica ROM/RAM, registri e protocollo dell'interfaccia di download.
- [ ] Implementare l'hardware verificato dietro il connettore cartuccia comune, mantenendo pin e zoccoli separati dalla form.
- [ ] Aggiungere test e valutare in seguito l'integrazione con lo Studio per debugger e download di programmi.
- Stato: riconoscimento per impronta e diagnostica specifica implementati; esecuzione e hardware non supportati. Nessun override o modifica del file ROM. Attività rinviata, non prioritaria rispetto al core della console.

## Not claimed
Playable 7800 emulation, 2600 compatibility, electrical pin-number simulation, native composite output, working Studio or Atari audio/video synthesis.
