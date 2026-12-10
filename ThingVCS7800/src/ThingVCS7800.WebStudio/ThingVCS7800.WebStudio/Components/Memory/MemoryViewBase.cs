using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace ThingVCS7800.WebStudio.Components.Memory;

// Same host/settings contract as Thing64, with a per-view ES module instance and RAM-only snapshots.
public abstract class MemoryViewBase : ComponentBase, IAsyncDisposable
{
    [Inject] protected IJSRuntime JS { get; set; } = null!;
    [Parameter] public bool Active { get; set; }
    [Parameter] public byte?[]? Snapshot { get; set; }
    [Parameter] public bool BrowserSnapshot { get; set; }
    protected ElementReference Host;
    protected string Message = "";
    protected abstract string Kind { get; }
    protected abstract Dictionary<string, object?> Settings();
    IJSObjectReference? module, renderer;
    byte?[]? sent;

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!BrowserSnapshot && Snapshot is not { Length: 65536 }) return;
        if (renderer is null)
        {
            module = await JS.InvokeAsync<IJSObjectReference>("import", "./js/memory-view.js");
            renderer = await module.InvokeAsync<IJSObjectReference>("create", Host, Settings(), Snapshot);
            sent = Snapshot;
        }
        else if (!ReferenceEquals(sent, Snapshot))
        {
            await PushAsync();
            sent = Snapshot;
        }
    }
    protected async Task PushAsync()
    {
        if (renderer is not null) await renderer.InvokeVoidAsync("update", Settings(), Snapshot);
    }
    protected async Task CopyAsync(string what)
    {
        if (renderer is not null) Message = await renderer.InvokeAsync<string>("copy", what);
    }
    public async ValueTask DisposeAsync()
    {
        try
        {
            if (renderer is not null) { await renderer.InvokeVoidAsync("dispose"); await renderer.DisposeAsync(); }
            if (module is not null) await module.DisposeAsync();
        }
        catch (JSDisconnectedException) { }
    }
}
