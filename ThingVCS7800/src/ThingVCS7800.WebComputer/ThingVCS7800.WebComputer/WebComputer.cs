using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using ThingRetroEmu.Video;
using ThingVCS;
using ThingVCS7800.A7800;

namespace ThingVCS7800.WebComputer;

// Export shape follows Thing64; all machine behavior stays in BrowserMachine.
[SupportedOSPlatform("browser")]
public static partial class WebComputer
{
    static BrowserMachine? machine;
    public static string Status => machine?.Status ?? "Starting...";

    [JSExport]
    public static void Start() => machine ??= new BrowserMachine();

    [JSExport]
    public static double Frame(double milliseconds) => machine?.Frame(milliseconds) ?? 0;

    [JSExport]
    public static double FrameCount() => machine?.Frames ?? 0;

    [JSExport]
    public static int Width() => machine?.Width ?? 320;

    [JSExport]
    public static int Height() => machine?.Height ?? 242;

    [JSExport]
    public static byte[] FrameRgba() => machine?.FrameRgba() ?? [];

    [JSExport]
    public static byte[] CaptureMemory() => machine?.CaptureMemory() ?? [];

    [JSExport]
    public static byte[] CaptureMaria() => machine?.CaptureMariaRegisters() ?? [];

    [JSExport]
    public static bool NeedsKnownCorrection(byte[] bytes) => CartridgeImage.HasKnownMissingRam(bytes);

    [JSExport]
    public static string Load(string name, byte[] bytes, bool correction)
    {
        try
        {
            return machine?.Load(bytes, name, correction) ?? "Computer is not started";
        }
        catch (Exception error) when (error is ArgumentException or InvalidDataException or NotSupportedException or InvalidOperationException)
        {
            return "Error: " + error.Message;
        }
    }

    [JSExport]
    public static void Joystick(int port, int bits) => machine?.Joystick(port, bits);

    [JSExport]
    public static void SetSwitch(string name, bool down) => machine?.SetSwitch(name, down);

    [JSExport]
    public static void SetTvSystem(int system) => machine?.SetTvSystem((VideoSystem)system);

    [JSExport]
    public static void Pause(bool paused) => machine?.Pause(paused);

    [JSExport]
    public static void Reset() => machine?.Reset();

    [JSExport]
    public static void EnableAudio(int sampleRate) => machine?.SetAudioSampleRate(sampleRate);

    [JSExport]
    public static byte[] TakeAudio()
    {
        if (machine is null)
            return [];
        // WebAssembly is little endian; byte arrays are supported by source-generated exports.
        var samples = new byte[machine.QueuedSamples * 2];
        machine.TakeAudio(System.Runtime.InteropServices.MemoryMarshal.Cast<byte, short>(samples.AsSpan()));
        return samples;
    }

    [JSExport]
    public static string GetStatus() => Status;

    [JSExport]
    public static void Stop()
    {
        machine?.Dispose();
        machine = null;
    }
}
