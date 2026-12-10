using System.Buffers.Binary;
using System.Text.Json;

namespace ThingVCS7800.WebStudio;

/// <summary>Only cartridge combinations implemented by the existing core; no mapper inference.</summary>
public static class CartridgeOptions
{
    public static int Flags(string mapper, int romSize, int pokeyAddress = 0)
    {
        if (pokeyAddress is not (0 or 0x4000))
            throw new InvalidDataException("pokeyAddress must be 0 (disabled) or 16384 ($4000); other POKEY addresses are not implemented by the core");
        int flags = mapper switch
        {
            "Linear" when romSize is 16384 or 32768 => 0,
            "SuperGame" when romSize is 65536 or 131072 => 2,
            "SuperGameRam" when romSize is 65536 or 131072 => 6,
            _ => throw new InvalidDataException("Unsupported mapper/romSize combination: Linear 16/32 KiB or SuperGame/SuperGameRam 64/128 KiB required")
        };
        if (pokeyAddress != 0 && mapper == "SuperGameRam")
            throw new InvalidDataException("POKEY at $4000 cannot be combined with SuperGameRam: overlapping RAM window and unsupported core flags $0007");
        return flags | (pokeyAddress == 0 ? 0 : 1);
    }

    public static void ValidateManifest(JsonElement root)
    {
        // Preserve the old validation path for manifests not opting into POKEY.
        if (!root.TryGetProperty("pokeyAddress", out var address)) return;
        string mapper = root.TryGetProperty("mapper", out var m) ? m.GetString()! : "Linear";
        int size = root.TryGetProperty("romSize", out var s) ? s.GetInt32() :
            mapper != "Linear" && root.TryGetProperty("banks", out var banks) ? banks.GetArrayLength() * 16384 : 16384;
        _ = Flags(mapper, size, address.GetInt32());
    }

    public static int SetHeader(byte[] image, string mapper, int romSize, int pokeyAddress)
    {
        int flags = Flags(mapper, romSize, pokeyAddress);
        BinaryPrimitives.WriteUInt16BigEndian(image.AsSpan(53, 2), (ushort)flags);
        return flags;
    }
}
