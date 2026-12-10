namespace ThingVCS;

/// <summary>Optional debugger contract: no bus effects, register reads or bank selection.</summary>
public interface ICartridgeInspection
{
    byte? Inspect(ushort address);
    int? SelectedBank { get; }
}
