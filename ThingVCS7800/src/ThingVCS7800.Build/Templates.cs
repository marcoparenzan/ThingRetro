namespace ThingVCS7800.WebStudio;
public static class Templates
{
    public static IReadOnlyDictionary<string, string> Create(string name, string template = "Empty", string graphicsMode = "160A")
    {
        if (template is not ("Empty" or "Display" or "SuperGame")) throw new ArgumentException("Unknown project template", nameof(template));
        var files = template == "SuperGame" ? new Dictionary<string, string>(SuperGameExample()) : new Dictionary<string, string>
        {
            ["main.asm"] = MainAsm(name), [Project.ManifestName] = Manifest(name)
        };
        files["atari7800.inc"] = HardwareInclude.Text;
        files[Project.StructureName] = Structure(name) + "\n## Memory map\nLinear: ROM $C000–$FFFF. SuperGame: switchable $8000–$BFFF, last bank fixed $C000–$FFFF.\n\n## Conventions\nReset initializes the stack. IRQ/NMI vectors and DMA bank synchronization are the program's responsibility.\n";
        files[Project.StructureName] += "\n## Optional POKEY\nManifest pokeyAddress: 16384 enables $4000 POKEY with Linear 16/32 KiB or SuperGame 64/128 KiB only. Omitted/0 preserves normal cartridges. SuperGameRam and $0450/$0800 POKEY are unsupported. A78 flags: $0001/$0003. Registers $4000–$400F mirror through $7FFF; read and write registers differ.\n";
        files.TryAdd("README.md", "# " + name + "\n\nBuild: F7. Run: F5. Hardware names: atari7800.inc.\n");
        if (template == "Display")
        {
            if (!Graphics.MariaModeCodec.Supported(graphicsMode)) throw new ArgumentException("Unknown MARIA mode", nameof(graphicsMode));
            files["tiles.maria.json"] = new Graphics.MariaTileSet { Mode = graphicsMode, Tiles = [Enumerable.Repeat((byte)0x55, 8).ToArray()] }.Json();
            files[Project.ManifestName] = System.Text.Json.JsonSerializer.Serialize(new
            {
                target = "Atari7800", source = "main.asm", output = "game.a78", mapper = "Linear", romSize = 16384,
                graphics = new[] { new { name = "display", asset = "tiles.maria.json" } }
            });
            files["main.asm"] = """
                ; Direct MARIA display. The linker allocates DLL, lists and graphics.
                .include "atari7800.inc"
                .import display_dll
                * = $c000
                reset:
                    sei
                    cld
                    ldx #$ff
                    txs
                    lda #$00
                    sta BACKGRND
                    lda #$36
                    sta P0C1
                    sta P1C1
                    sta P2C1
                    sta P3C1
                    sta P4C1
                    sta P5C1
                    sta P6C1
                    sta P7C1
                    lda #$86
                    sta P0C2
                    sta P1C2
                    sta P2C2
                    sta P3C2
                    sta P4C2
                    sta P5C2
                    sta P6C2
                    sta P7C2
                    lda #$ce
                    sta P0C3
                    sta P1C3
                    sta P2C3
                    sta P3C3
                    sta P4C3
                    sta P5C3
                    sta P6C3
                    sta P7C3
                    lda #<display_dll
                    sta DPPL
                    lda #>display_dll
                    sta DPPH
                    lda #$40
                    sta CTRL
                loop:
                    jmp loop
                """;
            files["main.asm"] = files["main.asm"].Replace("lda #$40", "lda #$" + Graphics.MariaModeCodec.Control(graphicsMode).ToString("X2"));
        }
        return files;
    }

    public static IReadOnlyDictionary<string, string> SuperGameExample(bool ram = false)
    {
        return new Dictionary<string, string>
        {
            ["thingvcs7800.json"] = System.Text.Json.JsonSerializer.Serialize(new
            {
                target = "Atari7800", source = "fixed.asm", output = "game.a78",
                mapper = ram ? "SuperGameRam" : "SuperGame", romSize = 65536,
                banks = new[] { "bank0.asm", "bank1.asm", "bank2.asm", "fixed.asm" }
            }, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }),
            ["bank0.asm"] = "* = $8000\n.byte $36\n",
            ["bank1.asm"] = "* = $8000\n; Background color, TIA frequency and volume.\n.byte $86, $07, $0f\n",
            ["bank2.asm"] = "* = $8000\n.byte $ce\n",
            ["fixed.asm"] = """
                ; Fixed bank: never execute the switching routine from the window it switches.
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
                """,
            ["README.md"] = """
                # SuperGame example
                Build and Run fixed.asm in ThingVCS7800 Studio.
                The manifest orders four physical 16 KiB banks. The last is fixed at $C000.
                Bank 1 is selected at $8000; its first byte becomes MARIA's background
                and a RAM marker at $2200. The following bytes program a pure TIA tone.
                Expected background: approximate Atari $86; RAM $2200: $86.
                The web monitor may not play audio; use the desktop Computer for listening.
                No cross-bank linker, graphics objects, game loop or interrupts are demonstrated.
                The compiler patches reset only; supply NMI/IRQ vectors for programs using interrupts.
                """
        };
    }
    public static string MainAsm(string name)=>ThingVCS7800.Web.StudioCompiler.Template;
    public static string EmptyAsm(string name)=>"; "+name+"\n";
    public static string Manifest(string name)=>"{\n  \"target\": \"Atari7800\",\n  \"source\": \"main.asm\",\n  \"output\": \"game.a78\"\n}\n";
    public static string Structure(string name)=>"# "+name+"\n\nmain.asm: 6502 source\ngame.a78: built cartridge\n";
}

