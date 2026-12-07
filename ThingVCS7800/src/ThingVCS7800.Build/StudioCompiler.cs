using System.Buffers.Binary;
using System.Text;
using System.Text.RegularExpressions;
using ThingMOS.Asm;
namespace ThingVCS7800.Web;

// Former StudioCompiler; lives in the non-ASP.NET build library.
public class CartridgeBuilder
{
    public byte[] BuildBank(string source, int origin, bool vectors) => AssembleBank(source, origin, vectors).Bytes;
    public (byte[] Bytes, IReadOnlyDictionary<string, int> Symbols, bool[] Written) AssembleBank(string source, int origin, bool vectors)
    {
        if (string.IsNullOrWhiteSpace(source) || source.Length > 32768) throw new ArgumentException("Bank source must contain 1–32768 characters.");
        if (Regex.IsMatch(source, @"\b(include|source|src|binary|bin|bi|for|while|repeat|do)\b", RegexOptions.IgnoreCase))
            throw new ArgumentException("Unsupported file directives or loops in bank source.");
        var assembled = Assembler.Assemble(source);
        if (assembled.Origin != origin || assembled.Bytes.Length > 16384)
            throw new ArgumentException($"Bank must start at ${origin:X4} and fit 16 KiB.");
        var bank = Enumerable.Repeat((byte)0xff, 16384).ToArray();
        assembled.Bytes.CopyTo(bank, 0);
        if (vectors)
        {
            int entry = assembled.Symbols.TryGetValue("reset", out int address) ? address : origin;
            if (entry < origin || entry > 0xffff) throw new ArgumentException("Reset entry must be in the fixed last bank.");
            bank[0x3ffc] = (byte)entry; bank[0x3ffd] = (byte)(entry >> 8);
        }
        var written = new bool[16384]; assembled.WrittenBytes.CopyTo(written,0);
        return (bank, assembled.Symbols, written);
    }
    public byte[] PackSuperGame(IReadOnlyList<byte[]> banks, string title, bool ram = false)
    {
        if (banks.Count is not (4 or 8) || banks.Any(b => b.Length != 16384))
            throw new ArgumentException("SuperGame requires four or eight banks of 16 KiB.");
        var image = new byte[128 + banks.Count * 16384];
        image[0] = 3; "ATARI7800"u8.CopyTo(image.AsSpan(1));
        Encoding.ASCII.GetBytes(title.PadRight(32)[..32]).CopyTo(image, 17);
        BinaryPrimitives.WriteUInt32BigEndian(image.AsSpan(49), (uint)(image.Length - 128));
        image[54] = ram ? (byte)6 : (byte)2; image[55] = image[56] = 1;
        "ACTUAL CART DATA STARTS HERE"u8.CopyTo(image.AsSpan(100));
        for (int i = 0; i < banks.Count; i++) banks[i].CopyTo(image, 128 + i * 16384);
        return image;
    }
    public const string Template = "* = $c000\nreset:\n    sei\n    cld\n    ldx #$ff\n    txs\n    lda #$3a\n    sta $20\n    lda #4\n    sta $15\n    lda #7\n    sta $17\n    lda #15\n    sta $19\nloop:\n    jmp loop\n";
    public byte[] Build(string source,string title, int romSize = 16384)
    {
        if(string.IsNullOrWhiteSpace(source)||source.Length>32768) throw new ArgumentException("Source must contain 1–32768 characters.");
        // Single-file sandbox: reject file-reading directive names even inside macros/comments.
        if(Regex.IsMatch(source,@"\b(include|source|src|binary|bin|bi|for|while|repeat|do)\b",RegexOptions.IgnoreCase))
            throw new ArgumentException("File includes/binary imports and assembly loops are disabled in the web single-file editor.");
        var assembled=Assembler.Assemble(source);
        if (romSize is not (16384 or 32768)) throw new ArgumentException("Linear ROM size must be 16384 or 32768 bytes.");
        int origin = 65536 - romSize;
        if(assembled.Origin!=origin || assembled.Bytes.Length>romSize) throw new ArgumentException($"Linear {romSize / 1024} KiB ROM must start at ${origin:X4} and fit its capacity.");
        var rom=Enumerable.Repeat((byte)0xff,romSize).ToArray(); assembled.Bytes.CopyTo(rom,0);
        int entry=assembled.Symbols.TryGetValue("reset",out int address)?address:origin;
        if(entry<origin||entry>0xffff) throw new ArgumentException("Reset entry outside cartridge ROM.");
        rom[romSize-4]=(byte)entry;rom[romSize-3]=(byte)(entry>>8);
        byte[] image=new byte[128+romSize];image[0]=3;"ATARI7800"u8.CopyTo(image.AsSpan(1));
        Encoding.ASCII.GetBytes((title??"Untitled").PadRight(32)[..32]).CopyTo(image,17);
        BinaryPrimitives.WriteUInt32BigEndian(image.AsSpan(49),(uint)romSize);image[55]=image[56]=1;
        "ACTUAL CART DATA STARTS HERE"u8.CopyTo(image.AsSpan(100));rom.CopyTo(image,128);
        return image;
    }
}
