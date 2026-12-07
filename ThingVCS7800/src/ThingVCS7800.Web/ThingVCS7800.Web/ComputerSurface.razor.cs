using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;
namespace ThingVCS7800.Web;
public partial class ComputerSurface
{
    [Inject] public WebSession Session{get;set;}=default!;
    [Inject] public IJSRuntime JS{get;set;}=default!;
    const int MonitorWidth=320,MonitorHeight=242;
    string status="Insert Atari cartridge",joystickPort="1",joystickKeys="arrows";
    bool embedded;
    string? romError;
    IJSObjectReference? module,display;DotNetObjectReference<ComputerSurface>? self;
    readonly CancellationTokenSource stop=new();Task? pump;bool running;
    protected override void OnInitialized()=>embedded=new Uri(Navigation.Uri).Query.Contains("embedded",StringComparison.OrdinalIgnoreCase);
    protected override async Task OnAfterRenderAsync(bool first)
    {
        if(!first)return;
        module=await JS.InvokeAsync<IJSObjectReference>("import","./_content/ThingVCS7800.Web/monitor.js");self=DotNetObjectReference.Create(this);
        display=await module.InvokeAsync<IJSObjectReference>("create",new Microsoft.AspNetCore.Components.ElementReference(),self,"screen");
        pump=Pump();
    }
    async Task Pump()
    {
        using var timer=new PeriodicTimer(TimeSpan.FromMilliseconds(100));
        try{while(await timer.WaitForNextTickAsync(stop.Token))if(running)await InvokeAsync(async()=>{try{Session.Step();await Paint();}catch(Exception ex){running=false;status=ex.Message;}StateHasChanged();});}
        catch(OperationCanceledException){}catch(JSDisconnectedException){}
    }
    async Task Paint(){if(display is not null&&Session.Width>0)await display.InvokeVoidAsync("draw",Session.Frame,Session.Width,Session.Height);}
    async Task LoadProgram(InputFileChangeEventArgs e)
    {
        try{using var stream=e.File.OpenReadStream(16*1024*1024+128);using var memory=new MemoryStream();await stream.CopyToAsync(memory);
            byte[] data=memory.ToArray();bool allow=false;
            if(ThingVCS.CartridgeImage.HasKnownMissingRam(data)&&display is not null)allow=await display.InvokeAsync<bool>("confirmCorrection");
            Session.Load(data,e.File.Name,allow);Session.Step();await Paint();running=true;status=e.File.Name;romError=null;
        }catch(Exception ex){status=ex.Message;romError=ex.Message;}
    }
    async Task Reset(){Session.Computer.Reset();Session.Release();Session.Present();await Paint();}
    void ChangeJoystickPort(ChangeEventArgs e){Session.Release();joystickPort=e.Value?.ToString()=="1"?"1":"0";}
    void ChangeJoystickKeys(ChangeEventArgs e){Session.Release();joystickKeys="arrows";}
    [JSInvokable]public void Key(string code,bool down){if(joystickPort=="1")Session.Key(code,down);}
    [JSInvokable]public void Release()=>Session.Release();
    [JSInvokable]public byte?[] SnapshotRam()=>Session.SnapshotRam();
    [JSInvokable]public async Task LoadImage(string base64){try{Session.Load(Convert.FromBase64String(base64),"Studio build",false);Session.Step();await Paint();running=true;status="Studio build";}catch(Exception ex){status=ex.Message;}StateHasChanged();}
    public async ValueTask DisposeAsync(){running=false;stop.Cancel();if(pump is not null)await pump;stop.Dispose();Session.Release();try{if(display is not null){await display.InvokeVoidAsync("dispose");await display.DisposeAsync();}if(module is not null)await module.DisposeAsync();}catch(JSDisconnectedException){}self?.Dispose();}
}
