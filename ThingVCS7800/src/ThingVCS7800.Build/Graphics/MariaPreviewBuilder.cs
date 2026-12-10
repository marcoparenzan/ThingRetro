using System.Buffers.Binary;
using System.Text;

namespace ThingVCS7800.WebStudio.Graphics;

// Synthetic linear cartridge for inspecting the asset in the real MARIA path, not a game generator.
public sealed class MariaPreviewBuilder
{
    public byte[] Build(MariaTileSet tiles, string title) => BuildWithDiagnostics(tiles,title).Image;
    public BankLinkResult BuildWithDiagnostics(MariaTileSet tiles, string title)
    {
        tiles.Validate();
        int columns = tiles.Columns, rows = tiles.RowCount;
        if (columns > 31 || rows > 30) throw new InvalidDataException("Preview supports at most 31 tile columns and 30 tile rows; no tiles are silently cropped");
        byte[] rom = Enumerable.Repeat((byte)0xFF, 16384).ToArray();
        var program = new List<byte>([0x78, 0xD8, 0xA2, 0xFF, 0x9A]); // SEI, CLD, LDX #$FF, TXS
        void Set(byte address, byte value) => program.AddRange([0xA9, value, 0x8D, address, 0]);
        Set(0x20, tiles.Colors[0]);
        for (int p = 0; p < 8; p++)
        {
            var colors = tiles.Palettes is null ? tiles.Colors : tiles.Palettes[p];
            for (int c = 1; c <= 3; c++) Set((byte)(0x20 + p * 4 + c), colors[c]);
        }
        var layout = MariaDisplayLayout.Generate(tiles);
        Set(0x2C, (byte)(layout.Dll.Address >> 8)); Set(0x30, (byte)layout.Dll.Address);
        if (tiles.Indirect) Set(0x34, (byte)(layout.Graphics.Address >> 8));
        Set(0x3C, (byte)(MariaModeCodec.Control(tiles.Mode) | (tiles.Indirect && tiles.CharacterWidth == 2 ? 0x10 : 0)));
        int loop = 0xC000 + program.Count;
        program.AddRange([0x4C, (byte)loop, (byte)(loop >> 8)]);
        program.ToArray().CopyTo(rom, 0);
        foreach (var segment in new[] { layout.Dll, layout.Lists, layout.Graphics })
            segment.Bytes.CopyTo(rom, segment.Address - 0xC000);
        rom[0x3FFA] = rom[0x3FFC] = rom[0x3FFE] = 0;
        rom[0x3FFB] = rom[0x3FFD] = rom[0x3FFF] = 0xC0;
        byte[] image = new byte[128 + rom.Length]; image[0] = 3;
        "ATARI7800"u8.CopyTo(image.AsSpan(1));
        Encoding.ASCII.GetBytes(title.PadRight(32)[..32]).CopyTo(image, 17);
        BinaryPrimitives.WriteUInt32BigEndian(image.AsSpan(49), (uint)rom.Length);
        image[55] = image[56] = 1; // joystick, NTSC, linear mapper
        "ACTUAL CART DATA STARTS HERE"u8.CopyTo(image.AsSpan(100));
        rom.CopyTo(image, 128);
        var written=new bool[rom.Length];
        Array.Fill(written,true,0,program.Count);Array.Fill(written,true,0x3ffa,6);
        PlacedSection[] sections=[new("preview_dll",0,layout.Dll.Address,layout.Dll.Bytes),new("preview_lists",0,layout.Lists.Address,layout.Lists.Bytes),new("preview_graphics",0,layout.Graphics.Address,layout.Graphics.Bytes)];
        foreach(var section in sections)
            if(section.Address<0xc000+program.Count)throw new InvalidDataException("Preview layout overlaps its boot code");
        LinkedSymbol[] symbols=[new("reset",0,0xc000),..sections.Select(s=>new LinkedSymbol(s.Name,0,s.Address))];
        var diagnostic=RomDiagnostics.Inspect(image,RomDiagnostics.Kinds([written],sections,false,symbols),sections,[],0);
        if(!diagnostic.LayoutMatches)throw new InvalidDataException("Preview cartridge differs from requested layout");
        return new(image,symbols){Sections=sections,Diagnostics=diagnostic};
    }
}
