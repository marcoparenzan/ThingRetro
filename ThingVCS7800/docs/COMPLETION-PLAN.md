# ThingVCS7800 completion plan (WebComputer and WebStudio)

This plan brings ThingVCS7800 to the same shape as Thing64: one board library, a desktop Computer, a **WebComputer
in WebAssembly** and a **WebStudio** that edits, builds and runs projects in that WebComputer. Thing64 is the
reference for structure, layout, wording and documentation. The Atari hardware is the reference for anything the
C64 does not have.

It is written for an AI agent that executes it one phase at a time. Each phase lists the Thing64 files to read
first, the steps, the files it touches, the tests to add and a Definition of Done (DoD). A phase is finished only
when every DoD item is true. If a step cannot be done, stop and report it. Do not skip it in silence.

Snapshot this plan starts from (2026-10-31):

- `ThingVCS7800.Tests`: 367 tests pass. `ThingVCS7800.Web.Tests`: 143 tests pass.
- Much of the work is **not committed**: `git status` shows about 80 untracked or modified files under
  `ThingVCS7800/`, `ThingVCS/`, `ops/`. Phase 0 deals with this.
- Speed: `CartridgeInspector` runs 180 frames of Summer Games (3 s of NTSC time) in about 4.5 s wall time in a
  Release build, including process start. That is **about real time on the desktop JIT, maybe less**. WebAssembly
  AOT is slower than the desktop JIT, so the WebComputer cannot reach real time without the performance phase
  (Phase 2).
- The `WebComputer` is a **Blazor Server** app today: the emulation runs on the server, 10 frames per second, no
  audio. The Studio embeds a server-side page at `/computer/` (`Components/Pages/Computer.razor`) and
  `WebComputerSite` is a stub (`Available => true`).

---

## 0. Rules for the executing agent

Read these before every phase. They come from the owner's global instructions and from what went wrong in earlier
increments.

1. **One phase per session.** Begin by reading this plan, then `README.md`, `ROADMAP.md` and `ARCHITECTURE.md` at the
   repository root, then the Thing64 files the phase names. Do not start the next phase without the owner's go-ahead.
2. **Thing64 is the authority** for layout, CSS classes, component structure, file names, message protocol and how
   the docs are written. When you port something, open the Thing64 file, copy its structure and change only what the
   Atari needs. Do not invent a new layout or a new style.
3. **Code style.** Write new code like the Thing64 code: one statement per line, short comments that explain the
   hardware or the reason. Do not write the dense one-line style of `ComputerSurface.razor.cs`. When you change an
   existing dense file a lot, reformat it in the same change.
4. **Tests.** xUnit for `ThingVCS7800.Tests`, xUnit + bUnit for `ThingVCS7800.Web.Tests`. Run both suites after every
   step that changes code. They must stay green. Never delete or weaken a test to make it pass: if a test is wrong,
   say why in the report.
5. **Honest reporting.** Say what you did, what failed, what you skipped, what you did not test. Never say that a UI
   or the sound works if you did not open it in a browser. Manual checks go into the phase's "Manual checks" list,
   marked *not done* until the owner confirms them.
6. **Documentation in the same change.** Each phase updates `ThingVCS7800/README.md`, `USAGE.md`, `docs/ARCHITECTURE.md`,
   `ROADMAP.md` and `OPENPOINTS.md` (created in Phase 1). Use English for all docs, code comments and commit messages.
7. **No commits, no publishing, no global tools** unless the owner asks. No nuget.org, no Marketplace, no
   `dotnet tool install -g`. If you install a workload (for example `wasm-tools`), say so.
8. **Generated output goes to `D:\Dev\BuildArtifacts`**: logs in `D:\Dev\BuildArtifacts\logs`, published sites in
   `D:\Dev\BuildArtifacts\ThingVCS7800\...`, scratch files in `D:\Dev\BuildArtifacts\tmp`. Never leave logs, reports or
   `.nupkg` files in the repository. To remove something, move it to `D:\Dev\BuildArtifacts\trash` and say so.
9. **Packages**: the only local feed is `D:\Dev\NuGetLocalFeed`. Content change → new version
   (`x.y.z-net11-preview.n`).
10. **Target framework.** The repository is `net10.0` today, while the owner's rule says `net11.0` only. Do not
    retarget anything as part of this plan. Decision D1 below covers this.
11. **No copyrighted ROMs** (BIOS, games) in the repository or in a published site. The two `.a78` files at the
    repository root belong to the owner. Use them only for local diagnostics and never copy them anywhere else.
12. **Accuracy claims.** Do not write "cycle exact", "compatible" or "complete" unless a test or an external
    diagnostic proves it. Existing limits in `ROADMAP.md` stay true until they are fixed.
13. If a step is ambiguous, pick the option that matches Thing64, write the choice in the report and go on. Ask the
    owner only for the decisions listed below.

### Decisions the owner must take (ask, do not assume)

| Id | Question | Default if the owner says "go on" |
| --- | --- | --- |
| D1 | Move ThingRetro (all projects) to `net11.0`? | Not part of this plan. It is a separate repository-wide change. |
| D2 | RalfAI assistant: keep it disabled (ImageSharp advisories) or enable it? | Keep it disabled. Phase 9 only keeps it compiling. |
| D3 | Keep the old Blazor Server WebComputer as a fallback after the WASM one works? | No. Remove it in Phase 4, with its tests replaced. |
| D4 | Graphics assets: keep `.maria.json` files or move to Thing64-style `;@` regions inside `.asm` sources? | Keep `.maria.json` (already tested). Regions are not used for Atari. |
| D5 | Add a `thingvcs7800` command line like `thing64`? | Yes, Phase 5b, after the Studio works. |
| D6 | Debugger (breakpoints, stepping) in the WebComputer: Thing64 does not have one. Build it? | Optional Phase 8, only if the owner asks. |

---

## Phase 0 — Baseline and safety net

**Goal**: a known, recorded starting point that can be compared after every phase.

Steps:

1. Run `git status`. Report the uncommitted files to the owner and **ask** whether to commit them before starting.
   Do not commit on your own.
2. Run both test suites and write the counts in the report:
   ```powershell
   dotnet test ThingVCS7800/src/ThingVCS7800.Tests/ThingVCS7800.Tests/ThingVCS7800.Tests.csproj  > D:\Dev\BuildArtifacts\logs\vcs7800-tests.log
   dotnet test ThingVCS7800/src/ThingVCS7800.Web.Tests/ThingVCS7800.Web.Tests/ThingVCS7800.Web.Tests.csproj > D:\Dev\BuildArtifacts\logs\vcs7800-web-tests.log
   ```
3. Add **golden-frame regression tests** in `ThingVCS7800.Tests` (new file `GoldenFrameTests.cs`). Each one runs a
   built-in ROM from `ThingVCS.DevelopmentRoms` (backdrop, direct objects, indirect characters, 160B, 320C, DLI,
   TIA tone) for a fixed number of frames on `DevelopmentComputer`. It records a SHA-256 of the framebuffer
   (`BufferedMonitor`) and of the first N audio samples, plus `MasterClocks`, `TruncatedLines` and `DisplayListInterrupts`.
   The expected values are the ones the current code produces (they pin today's behaviour, not hardware truth). Say
   so in a comment.
4. Add one *optional* test that does the same with the root `Summer Games` image when the file exists, and is
   skipped otherwise (xUnit `Skip` with a reason when the file is missing). It must never fail because the file is
   absent.

DoD:

- [ ] Both suites green. Counts written in `ROADMAP.md` under a new heading "Baseline 2026-xx-xx".
- [ ] Golden tests exist and pass. They are the safety net for Phase 2.
- [ ] The owner answered the commit question.

---

## Phase 1 — Project hygiene and its own documentation

**Goal**: ThingVCS7800 looks like a Thing64 sibling: its own docs, no leftover C64 text, clear file names.

Read first: `Thing64/README.md`, `Thing64/docs/ARCHITECTURE.md` (headings and tone), `Thing64/samples/README.md`.

Steps:

1. Create the project documents (today the Atari text sits in the repository root files):
   - `ThingVCS7800/README.md`: same sections as `Thing64/README.md` ("What works", "Structure", "The physical model
     in code", "Building and running", "The Atari 7800 in the browser", "The web studio", "Tests", "Known limits").
     Write only what is true today, and move the Atari parts of the root `README.md` into it. The root `README.md`
     keeps a short paragraph and a link.
   - `ThingVCS7800/USAGE.md`: installation first (SDK, workloads, where projects live), then the desktop Computer,
     the WebComputer, the Studio.
   - `ThingVCS7800/docs/ARCHITECTURE.md`: move the Atari sections of the root `ARCHITECTURE.md` here, unchanged in
     substance, ordered like Thing64 (dependencies, chips and pinouts, the board, the clock, CPU, MARIA, TIA, RIOT,
     POKEY, cartridges, desktop, browser, studio). Leave a link in the root file.
   - `ThingVCS7800/ROADMAP.md` and `ThingVCS7800/OPENPOINTS.md`: move the Atari parts of the root `ROADMAP.md`;
     OPENPOINTS lists open questions and known limits, one bullet each.
   - Write all new text in English. Translate the Italian sections you move.
2. Rename placeholder files with `git mv`, so that history follows them. Change only the file names, not the class
   names:
   - `ThingVCS7800/src/ThingVCS7800.A7800/ThingVCS7800.A7800/Class1.cs` → `Board.cs`
   - `ThingVCS/src/ThingVCS/ThingVCS/Class1.cs` → name it after the type it holds (open it first)
   - `ThingVCS7800/src/ThingVCS7800.Tests/ThingVCS7800.Tests/UnitTest1.cs` → name it after what it tests
3. Remove C64 leftovers in the Atari Studio (they come from the port). Search with:
   `grep -rn -i "c64\|thing64\|petscii\|kernal" ThingVCS7800/src --include=*.razor --include=*.cs --include=*.js`
   (skip `obj/`). Comments that say "copied from Thing64 X" are fine. Fix user-visible text and wrong comments, for
   example:
   - `ProjectPage.razor`: the "publish" hint says `src/Thing64.WebComputer`; the Capture tooltip speaks of
     "Thing64 files".
   - `HexViewer.razor`: header comment about `.prg`/`.crt`; PETSCII/screen-code options. Keep ASCII and hex. Remove
     PETSCII and screen codes, or label them "not Atari".
   - `ImageViewer.razor`: variable `c64` → `atari`; "nearest C64 color" comment.
   - `App.razor`: CSS comments.
4. Delete the one-shot porting tools `ThingVCS7800/src/StudioPorting` and `ThingVCS7800/src/UiPortTool` **only if
   the owner agrees**. They rewrite Studio files from Thing64 and would overwrite later work if anyone ran them
   again. If they stay, add a header comment "one-shot tool, do not run again" and keep them out of the solution.
   Move `ops/thing64-ui-port.json` with them (to `D:\Dev\BuildArtifacts\trash` if deleted).
5. Add `ThingVCS7800/src/ThingVCS7800.slnx` with only the ThingVCS7800 projects and their dependencies, like
   `Thing64/src/Thing64.slnx`, so that the slice builds alone.

DoD:

- [ ] `dotnet build ThingVCS7800/src/ThingVCS7800.slnx` and `dotnet build ThingRetro.slnx` succeed with no new warnings.
- [ ] Both suites green, same counts as Phase 0.
- [ ] The grep in step 3 finds only "copied from Thing64" comments.
- [ ] The five documents exist. The root docs link to them.

---

## Phase 2 — Performance (required before WebAssembly)

**Goal**: the board runs at **3 times real time or more** on the desktop JIT in Release. Then WebAssembly AOT has a
chance to reach real time. Thing64 measured 2.9× real time in AOT for a C64. The 7800 does more work per second (a
7.16 MHz master clock, a 1.79 MHz CPU, MARIA DMA every line), so it starts from a worse place.

**Accuracy must not change**: the golden tests from Phase 0 must give the same hashes after every step.

Steps:

1. Add a benchmark: a console project `ThingVCS7800/src/ThingVCS7800.Bench` (not a test). It runs each built-in demo
   ROM and, when the file is present, Summer Games, for 600 frames. It prints frames per second, the ratio to real
   time (60 NTSC / 50 PAL frames per second) and `Board.Tick` calls per second. Release build. Results go to
   `D:\Dev\BuildArtifacts\logs\vcs7800-bench.txt`.
2. Profile (`dotnet-trace` or the Visual Studio profiler, if installed. Say what you used). Write the 10 hottest
   methods in the report before you change anything.
3. Optimise only what the profile shows. Likely candidates, to check rather than assume:
   - `Board.Tick` / `DevelopmentComputer.Advance`: the per-master-clock loop, `BoardAddressDecoder` called more than
     once per access, socket indirection (`Socket<T>.Chip` null checks) on every clock.
   - `Maria`: the line pipeline and DMA iterator (`IEnumerator` allocations per line), palette lookup per pixel,
     `ApproximateArgb` called per pixel instead of a 256-entry table built once.
   - `TiaAudio` / `Pokey`: per-clock work that could be done once every N clocks, *without* changing the output
     samples (the golden audio hash protects this).
   - Allocations per frame: check with `dotnet-counters` (GC count during a 600-frame run should be close to zero).
4. After each optimisation run the golden tests and the benchmark and write the before/after numbers in the report.
5. Write the final numbers in `docs/ARCHITECTURE.md` ("Speed") and in `ROADMAP.md`.

DoD:

- [ ] Golden hashes unchanged. Both suites green.
- [ ] Benchmark ≥ 3× real time for every demo ROM and Summer Games in Release on the development PC, **or** a
      written report of what blocks it, with the profile, then stop and ask the owner before Phase 3.
- [ ] No allocation in the steady-state frame loop (or the remaining ones listed with their reason).

---

## Phase 3 — WebComputer in WebAssembly

**Goal**: `ThingVCS7800.WebComputer` becomes what `Thing64.WebComputer` is: a static Blazor WebAssembly site that
runs the board in the browser at real time, with canvas video, AudioWorklet sound, keyboard and gamepad joysticks,
console switches, drag and drop of `.a78`/`.bin`, and the `postMessage` protocol the Studio uses.

Read first (all of them, completely):

- `Thing64/docs/WEBASSEMBLY.md`
- `Thing64/src/Thing64.WebComputer/Thing64.WebComputer.csproj`
- `Thing64/src/Thing64.WebComputer/Program.cs`, `App.razor`, `WebComputer.cs`, `Script.cs`, `WebKeyboardLayout.cs`
- `Thing64/src/Thing64.WebComputer/wwwroot/index.html`, `js/computer.js`, `js/audio-worklet.js`, `css/app.css`
- Today's Atari: `ThingVCS7800.Web/ComputerSurface.razor(.cs)`, `WebSession.cs`, `wwwroot/monitor.js`

Steps:

1. **New project, same folder**: rewrite
   `ThingVCS7800/src/ThingVCS7800.WebComputer/ThingVCS7800.WebComputer/ThingVCS7800.WebComputer.csproj` as
   `Microsoft.NET.Sdk.BlazorWebAssembly`, copying the property groups of the Thing64 csproj: `AllowUnsafeBlocks`,
   `RunAOTCompilation` in Release, invariant globalization, and the trimming settings Thing64 uses. References:
   `ThingVCS7800.A7800` only (and through it ThingVCS, ThingMOS, ThingRetroEmu). **No** reference to
   `Microsoft.AspNetCore.App` and none to the `ThingVCS7800.Web` RCL. Delete the Blazor Server files (`Components/`,
   `appsettings*.json`, `Properties/launchSettings.json` server profile): move them to
   `D:\Dev\BuildArtifacts\trash\ThingVCS7800.WebComputer-server\` and say so.
2. **Machine host, testable**: create `ThingVCS7800.A7800/BrowserMachine.cs` (in the board library, so it can be
   unit-tested without a browser). It owns a `DevelopmentComputer`, a `BufferedMonitor` + `MonitorCable`, an
   audio sink that collects samples into a ring buffer (an `ISpeaker` implementation, like the Thing64 web one), two
   joysticks plugged in the control ports and the console switches. Methods:
   - `Frame(double elapsedMs)` → advances with `DevelopmentComputer.Advance`, bounded like Thing64.
   - `Load(byte[] bytes, string name, bool allowKnownCorrection)` → returns title or throws with the parser message.
     Keep the rule: an invalid image leaves the previous cartridge in place.
   - `Reset()`, `Pause(bool)`, `SetSwitch(string name, bool down)` (Pause, Select, Reset, left/right difficulty, TV
     system), `Joystick(int port, int bits)` (up/down/left/right/fire1/fire2 as bits).
   - `FrameRgba()`, `Width`, `Height`, `TakeAudio(Span<short>)`.
   - `CaptureMemory()` → bytes in a documented layout (see step 6).
   - `Status` → text like Thing64's status line.
3. **JS exports**: `ThingVCS7800.WebComputer/WebComputer.cs`, a `static partial class` with `[JSExport]` methods
   that forward to one static `BrowserMachine`, exactly like `Thing64.WebComputer/WebComputer.cs`. No logic of its
   own.
4. **Page**: `App.razor` ported from Thing64's `App.razor`. Keep its layout: canvas, a row of buttons, the joystick
   selectors, the sound button, the speed text. Drop drives, tape and printer (the Atari has none). Add:
   - Cartridge: *Load* button and drop on the screen (`.a78`, `.bin`, `.rom`). The Summer/Winter Games RAM
     correction asks for confirmation, as in the desktop app.
   - Console switches: Pause, Select, Reset buttons. Left/right difficulty A/B toggles. TV system Auto/NTSC/PAL.
   - Joystick per port: none / arrows + Ctrl/Shift / numeric keypad / gamepad N. One button and two buttons.
   - `?embedded` hides everything except screen and the small control row (as Thing64).
5. **JavaScript**: `wwwroot/js/computer.js` ported from Thing64: `requestAnimationFrame` loop calling `Frame`,
   canvas `putImageData`, keyboard → joystick bits, Gamepad API polling, drag and drop, `localStorage` keys
   `thingvcs7800.sound`, `thingvcs7800.joystick.*`. `wwwroot/js/audio-worklet.js` ported unchanged except names
   and the sample rate the board produces (`Board.Audio` rate, resampled to the AudioContext rate in the worklet as
   Thing64 does).
6. **Message protocol** (same origin, same shape as Thing64; document it in `docs/WEBASSEMBLY.md`):

   | Direction | Message | Meaning |
   | --- | --- | --- |
   | computer → host | `{ type: 'ready' }` | loaded, can receive |
   | computer → host | `{ type: 'status', text }` | after each load or error |
   | host → computer | `{ type: 'load', name, bytes }` | an `.a78`/`.bin`; reset and run |
   | host → computer | `{ type: 'focus' }` | keyboard to the monitor |
   | host → computer | `{ type: 'capture' }` | asks for the screen |
   | computer → host | `{ type: 'capture', png, width, height, maria }` | PNG of the frame + MARIA state (registers, palettes, DPP) |
   | host → computer | `{ type: 'memory' }` | asks for memory |
   | computer → host | `{ type: 'memory', bytes }` | layout below |

   Memory layout (fixed, versioned, little endian. Write it as a C# record with a `Version` byte): version (1 byte),
   64 KiB CPU view with unreadable addresses (I/O, open bus) set to 0 and a 64 KiB "valid" mask (1 = real byte),
   MARIA registers $20–$3F as last written, RIOT RAM 128 bytes, CPU registers A X Y S P PC, cartridge bank selection
   if banked. Use `Board.InspectRam` and add side-effect-free inspection methods where needed. **Reading must never
   change the machine state** (test it).
7. **Publish** (development PC):
   ```powershell
   dotnet workload install wasm-tools        # once; say that you installed it
   dotnet publish ThingVCS7800/src/ThingVCS7800.WebComputer/ThingVCS7800.WebComputer -c Release -o D:\Dev\BuildArtifacts\ThingVCS7800\web
   ```
   `<base href="./">` in `index.html` so that it works under `/computer/`.
8. **Tests** (in `ThingVCS7800.Tests`, since `BrowserMachine` is in the board library):
   - Load valid / invalid image (invalid keeps the old one), reset, pause.
   - `Frame` with large elapsed time is bounded. With zero time nothing runs.
   - Joystick bits reach RIOT SWCHA and TIA INPT; switches reach the console switch lines.
   - Audio ring buffer: samples produced at the expected rate, overflow drops the oldest.
   - `CaptureMemory` layout and the "no side effects" rule (machine state hash before == after).
   - Frame output equals the golden hash for the same ROM and frame count (same machine, same result).
9. Write `ThingVCS7800/docs/WEBASSEMBLY.md` by copying the structure of `Thing64/docs/WEBASSEMBLY.md`: what it is,
   publishing, how the Studio serves it, the protocol, when to publish again, troubleshooting, speed table measured
   in a real browser (*only if you measured it*, otherwise "not measured").

DoD:

- [ ] `dotnet publish` Release succeeds. The folder layout is the same as Thing64's.
- [ ] New tests green, old tests green.
- [ ] Manual checks (owner): page opens from a static server (`dotnet serve` or the Studio in Phase 4); a demo ROM
      and Summer Games run; speed shown ≥ 1.0× in Edge/Chrome; sound plays after a click; arrows + Ctrl move/fire;
      a gamepad works; drop of a `.a78` works. Mark each *not done* until confirmed.

---

## Phase 4 — Studio ↔ WebAssembly computer

**Goal**: the Studio serves the published WebComputer at `/computer/` and talks to it exactly as Thing64's Studio
does. The server-side Atari page is removed.

Read first: `Thing64/src/Thing64.WebStudio/Program.cs`, `WebComputerSite.cs`, `Components/Pages/ProjectPage.razor`
(the computer tab, own window, capture and memory parts), `wwwroot/js/studio.js` (message handling).

Steps:

1. `Program.cs`: replace the stub with Thing64's code: read `Studio:ComputerFolder`, serve it at `/computer` with
   `UseDefaultFiles` + `UseStaticFiles`, `Cache-Control: no-cache`, the `.wasm` MIME type, and log a warning when the
   folder is missing. Default in `appsettings.json`: `D:\\Dev\\BuildArtifacts\\ThingVCS7800\\web\\wwwroot`.
2. `WebComputerSite`: move it out of `Templates.cs` into its own `WebComputerSite.cs`, a port of Thing64's (real
   `Available` and `Folder`).
3. Remove `Components/Pages/Computer.razor`, `Components/Layout/ComputerLayout.razor`, `wwwroot/css/computer.css` and
   the `WebSession`/`StudioCompiler` scoped registrations that only served them (`StudioCompiler` moves in Phase 5).
   Per decision D3, retire the `ThingVCS7800.Web` RCL: move what is still used to the Studio or to the build library,
   then remove the project from both solutions. Replace its bUnit tests with tests against the new code. **Do not
   lower the number of behaviours covered**: list removed tests and their replacements in the report.
4. `ProjectPage.razor(.cs)` and `wwwroot/js/editor.js`: speak the Phase 3 protocol.
   - Run: `{ type: 'load', name, bytes }` (bytes as `Uint8Array`, not base64), waiting for `ready` as Thing64 does.
   - Memory viewer: `{ type: 'memory' }`. Remove the `SnapshotRam` JS-invokable path and the 1 MiB hub message size
     override in `Program.cs` if nothing else needs it.
   - Capture: `{ type: 'capture' }`.
   - Own window, focus, turn off: as Thing64.
   - The "not published" box shows the exact Phase 3 publish command.
5. bUnit tests: computer tab when folder missing / present; Run posts a `load` (check the JS interop call); memory
   and capture time out with Thing64's message after five seconds.

DoD:

- [ ] No server-side emulation is left in the Studio (`grep -rn "DevelopmentComputer" ThingVCS7800/src/ThingVCS7800.WebStudio`
      finds only build/preview code that does not render to the browser).
- [ ] Suites green.
- [ ] Manual checks (owner): F5 builds and runs in the iframe; own window works and closing it brings the computer
      back; memory and capture answer; Ctrl+F5 after a new publish loads the new computer.

---

## Phase 5 — Build library, manifest, samples

### 5a. Build library

**Goal**: the assembler pipeline lives in a library with no ASP.NET dependency, like `ThingCommodore.Tools` Build
for Thing64. Then the Studio, the tests and a command line share it.

Steps:

1. New class library `ThingVCS7800/src/ThingVCS7800.Build/ThingVCS7800.Build.csproj` (`net10.0`, references
   ThingMOS, ThingVCS, ThingVCS7800.A7800).
2. Move with `git mv`, changing only namespaces: `StudioCompiler.cs` (rename the class `CartridgeBuilder`; keep a
   comment with the old name), `ProjectCompiler.cs`, `LinearLinker.cs`, `BankLinker.cs`, `FarCallAbi.cs`,
   `CodeSectionPlanner.cs`, `RomSectionAllocator.cs`, `RomDiagnostics.cs`, `VerifiedRomWriter.cs`, `Graphics/*`
   (everything that does not render Razor). `Project` (file access) gets an interface `IProjectFiles` so that the
   build library does not depend on the Studio's `ProjectStore`.
3. Document the manifest `thingvcs7800.json` in `USAGE.md` with every key the compiler accepts today (`target`,
   `source`, `output`, `romSize`, `mapper`, `banks`, `sections`, `codeSections`, …). Read `ProjectCompiler.cs` to
   get them all. Add a JSON schema file `ThingVCS7800/docs/thingvcs7800.schema.json` and use it in a test that
   validates every template and sample manifest.
4. Hardware equates: add `ThingVCS7800/src/ThingVCS7800.Build/Include/atari7800.inc` with the register names
   (TIA, MARIA: `BACKGRND`, `P0C1`…`P7C3`, `WSYNC`, `CTRL`, `DPPH`/`DPPL`, `CHARBASE`, `OFFSET`, `MSTAT`; RIOT:
   `SWCHA`, `SWCHB`, `CTLSWA`, `CTLSWB`, timers; `INPTCTRL`; POKEY at $4000 for POKEY carts). Take the addresses
   from `BoardAddressDecoder.cs` and `ops/references/mame-maria.cpp`, not from memory, and cite the source in the
   file. The Studio offers it to every new project (copied, not linked) so that `.include "atari7800.inc"` works.

### 5b. Command line (decision D5)

Port `Thing64/src/Thing64` (Spectre.Console) as `ThingVCS7800/src/ThingVCS7800.Cli` with `run` (starts the desktop
Computer with a file), `asm`, `build <manifest>`, `inspect <file.a78>` (move the useful parts of
`src/CartridgeInspector`). Pack to `D:\Dev\NuGetLocalFeed`, do **not** install it globally unless asked.

### 5c. Samples

**Goal**: like `Thing64/samples`: small commented programs, one topic each, that also serve as tests.

Create `ThingVCS7800/samples/` with `README.md`, `samples.json` (a manifest building all of them) and `src/`:

| Sample | Topic |
| --- | --- |
| `backdrop.asm` | the minimum cartridge: reset, stack, BACKGRND, endless loop |
| `dll.asm` | one DLL, one display list, one 160A object |
| `sprites160a.asm` | several direct objects moving with the joystick |
| `charmap.asm` | indirect (character) mode with CHARBASE, a map of tiles |
| `mode160b.asm`, `mode320.asm` | the other write/read modes |
| `dli.asm` | display list interrupt changing a color mid-screen |
| `joystick.asm` | both ports, two buttons, console switches |
| `tia-sound.asm` | TIA tone and noise |
| `pokey.asm` | POKEY cartridge (manifest with the POKEY mapper) |
| `supergame.asm` | banks, far calls (use the existing `Templates.SuperGameExample` and `ops/examples/atari7800-supergame`) |

Every source is commented line by line in the tone of `Thing64/samples/src/*.asm`. The `.a78` outputs are built,
not committed (check `.gitignore`).

Tests (`SampleTests.cs` in `ThingVCS7800.Tests` or a new `ThingVCS7800.Build.Tests`): every sample builds; every
sample runs 120 frames with `TruncatedLines == 0` and a non-backdrop framebuffer where it should draw something
(hash pinned like the golden tests).

DoD for Phase 5:

- [ ] Studio, CLI and tests use `ThingVCS7800.Build`. The Studio project has no compiler code left.
- [ ] Manifest documented, schema test green.
- [ ] Samples build and pass their tests. `samples/README.md` describes each one.

---

## Phase 6 — Studio editor and project experience

**Goal**: the parts of Thing64's Studio that are not graphics: project creation, editor, build feedback, project map.

Read first: `Thing64/src/Thing64.WebStudio/Projects.cs`, `Templates.cs`, `Components/Pages/Home.razor`,
`ProjectPage.razor`, `wwwroot/js/studio.js`, `ThingMOS/src/ThingMOS/Asm/Editor/asm6502.js`.

Steps:

1. **New project templates** (`Templates.cs`): *Empty*, *Display list starter* (from `samples/src/dll.asm`),
   *SuperGame banks* (existing). Each creates `main.asm`, `atari7800.inc`, `thingvcs7800.json`, `_structure.md`
   (copy the Thing64 `_structure.md` sections: files, memory map, conventions) and `README.md`.
2. **Monaco**: 6502 highlighting is there (`asm6502.js`). Add hover text and completion for the names in
   `atari7800.inc` (name, address, one-line description). Keep the data in one JSON file generated from the
   include, so they cannot drift (test: every equate in the include has a hover entry).
3. **Build feedback**: errors on their line (present); add warnings in yellow; F7/F5/Ctrl+S as Thing64; the ROM
   layout panel (`RomUsagePanel`) stays.
4. **Labels/symbols**: write `game.labels` (VICE format, like `thing64 asm --labels`) next to the output. The memory
   viewer (Phase 7) and the debugger (Phase 8) use it.
5. **Import**: drop files on the tree (Thing64 behaviour), import `.a78`/`.bin` into the project.

DoD:

- [ ] bUnit tests for template creation, hover data consistency, labels file written.
- [ ] Manual checks (owner): create each template, build, run; hover on `BACKGRND` shows its address.

---

## Phase 7 — Graphics, memory viewer and capture (MARIA)

**Goal**: the Atari counterpart of Thing64's graphics editor, charset/screen/sprite editors, memory viewer and
capture, built around MARIA concepts (palettes, 160A/160B/320A–D, direct objects, indirect character maps, DLL).

Existing pieces to build on: `Graphics/MariaTileSet.cs` (modes 160A and 320A, map cells with palette, multiple
palettes), `MariaImageConverter.cs`, `MariaDisplayLayout.cs` (DLL + display lists generation), `MariaAssetExporter.cs`,
`MariaPreviewBuilder.cs` (preview cartridge), `MariaTileEditor.razor`, `ImageViewer.razor`, `MemoryViewer.razor`,
`CapturePanel.razor`.

Read first: Thing64 `GraphicsEditor.razor`, `SpriteEditor.razor`, `CharsetEditor.razor`, `ScreenEditor.razor`,
`MemoryViewer.razor` + `Components/Memory/*`, `CapturePanel.razor`, `wwwroot/js/memory-view.js`.

Do these as separate sub-phases, each with its own tests and DoD:

**7a. Asset format v2.** Add `"version": 2` to `.maria.json` and the modes `160B`, `320B`, `320C`, `320D` to
`MariaTileSet` (encode/decode per mode, with unit tests built from the MARIA rules in `ThingVCS/Maria.DisplayLists.cs`:
the same bytes decoded by the Studio and rendered by the emulator must give the same pixels. Write a test that
renders an asset through `MariaPreviewBuilder` + the real board and compares with `MariaTileSet.Decode`). Version 1
files still load.

**7b. Palette editor.** The 8 palettes × 3 colors + background, the 256-color Atari palette picker (use
`Maria.ApproximateArgb`, labelled approximate), saved in the asset, exported as `.byte` lines and as equates.

**7c. Sprite editor** (port of Thing64 `SpriteEditor.razor`): a sprite is a direct object of W bytes × H lines, in
one mode. It has frames, animations with speed, preview playing, add/duplicate/rename/delete, slide, mirror/flip,
copy as image / paste image. Export: graphics data laid out as MARIA reads it (one page per line, the
`OFFSET`/zone layout `MariaDisplayLayout` already uses) and a `.inc` with labels per frame.

**7d. Map editor** (port of Thing64 `ScreenEditor.razor`): an indirect character map over a tile set, with CWIDTH
1/2, palette per cell (already in `MariaCell`), resize without silent cropping (`MariaMapOperations.WouldCrop`),
export of the map bytes and the display list for each zone.

**7e. Image conversion.** `MariaImageConverter` for every mode, with dithering/resample/brightness/contrast like
Thing64's graphics editor settings, and an approximate palette choice from the picture (k-means or median cut;
document which). Never overwrite an existing asset without confirmation.

**7f. Memory viewer** with the Phase 3 memory layout: *Bytes* (present), *Graphics* (decode bytes at an address in
any mode, width in bytes, height in lines), *Display list* (walk the DLL from DPP: zones, offsets, DLI flags,
holey DMA; for each zone the display list headers decoded, with links to the graphics address), *Palettes* (from
the MARIA registers). *As MARIA shows it* sets the address from DPP and CTRL. Unreadable bytes are shown as `--`, not
as zero.

**7g. Capture.** Keep the PNG capture. Add *Capture as asset*: from the capture's MARIA state and memory, walk the
DLL/display lists and write a `.maria.json` with the tiles/objects found and their palettes, plus a report of what
could not be converted (mixed modes in one zone, holey DMA, writes during the frame). This is a best effort: the
report says so. Thing64's capture is the model for how files appear in the Captures panel.

DoD for each sub-phase: unit tests for the model and the conversion; bUnit tests for the editor's main actions;
docs updated with a short user guide in `README.md` "The web studio"; manual checks listed for the owner.

---

## Phase 8 — Debugger (optional, decision D6)

Only if the owner asks. Thing64 has no debugger, so there is no layout to copy. Keep the Thing64 look.

- WebComputer: `{ type: 'break', addresses }`, `{ type: 'step' }`, `{ type: 'continue' }`, `{ type: 'state' }` messages;
  breakpoints checked at instruction fetch in `BrowserMachine` (no cost when the list is empty: check with the
  benchmark).
- Studio: gutter breakpoints in Monaco mapped with the labels/source map from the assembler (ThingMOS must give
  address → file/line; check `Assembler` for what it already returns before adding anything), a registers panel,
  "run to cursor", the current line highlighted.
- Tests: break at address, step over JSR, NMI during stepping (DLI), state message content.

---

## Phase 9 — Assistant (decision D2)

Default: keep RalfAI disabled in the default build. Only:

- Keep the opt-in build compiling (`-p:EnableRalfAiAssistant=true`) after the moves of Phases 4–5. Update
  `AtariAgentContext.cs` so that the tools point to the new build library and to the WASM computer messages (run =
  `load` message through the page).
- Update the `_structure.md` instructions in the agent context for the new templates.
- Do not touch the ImageSharp issue. It stays in `OPENPOINTS.md`.

---

## Phase 10 — Final validation and documentation

1. Run both suites, the benchmark and a Release publish. Write numbers in `ROADMAP.md`.
2. Walk through the manual check lists of all phases with the owner. Only the items the owner confirms become
   "verified" in the docs.
3. Re-read `README.md` "What works" and "Known limits" against the code: remove any claim that is not tested.
4. Compare the ThingVCS7800 README, USAGE and ARCHITECTURE with Thing64's. Every Thing64 section either has an Atari
   counterpart or a line in "Known limits" saying why it does not apply (for example: no drives, no tape, no BASIC).
5. Update the root `README.md`, `ARCHITECTURE.md` and `ROADMAP.md` links and the `ThingRetro.slnx` project list.

---

## Feature parity map (Thing64 → ThingVCS7800)

Use it to check that nothing was forgotten. Status is at the date of this plan.

| Thing64 | ThingVCS7800 today | Phase |
| --- | --- | --- |
| WebComputer in WASM AOT, real time | Blazor Server, 10 fps | 2, 3 |
| Web Audio (AudioWorklet) | none | 3 |
| Gamepad API, joystick selector | arrows only, port 1 | 3 |
| Drag and drop, Load button | Load button | 3 |
| Studio serves `/computer/` from `ComputerFolder` | stub, server page | 4 |
| `postMessage` protocol (ready/status/load/focus/capture/memory) | partial, custom (`run`, base64) | 3, 4 |
| Projects, file tree, tabs, Monaco, F5/F7/Ctrl+S | present | — |
| Build manifest | present (`thingvcs7800.json`), undocumented | 5a |
| Build library shared with CLI | inside the Studio | 5a |
| CLI `thing64 run/asm/build` | none | 5b |
| Samples with commented sources | none (one SuperGame example) | 5c |
| Templates, `_structure.md` | minimal | 6 |
| Labels file | none | 6 |
| Graphics editor / image conversion | 160A/320A tiles, PNG → 160A | 7a, 7e |
| Sprite editor with animations | none | 7c |
| Screen / charset editors | tile editor with map cells | 7d |
| Palette handling | 4 colours / palettes in asset | 7b |
| Memory viewer with decoded views | RAM bytes only | 7f |
| Capture into project files | PNG only | 7g |
| Hex viewer, PNG viewer | present | — |
| RalfAI assistant | disabled by default | 9 |
| Own docs (README, docs/ARCHITECTURE, docs/WEBASSEMBLY) | in the repository root | 1, 3 |
| Debugger | — (Thing64 has none) | 8, optional |
