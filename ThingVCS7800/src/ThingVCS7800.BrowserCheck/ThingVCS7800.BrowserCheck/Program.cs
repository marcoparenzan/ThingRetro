using System.Diagnostics;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

if (args.Length != 3) { Console.Error.WriteLine("Usage: BrowserCheck <Studio URL> <screenshot folder> <isolated acceptance-projects directory>"); return 2; }
SnapshotExportScenario.ValidateIsolation(args[2]);
string[] browsers = [@"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe", @"C:\Program Files\Microsoft\Edge\Application\msedge.exe"];
string edge = browsers.FirstOrDefault(File.Exists) ?? throw new FileNotFoundException("Edge is not installed");
string profile = Path.Combine(Path.GetTempPath(), "atari-browser-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(profile);
Directory.CreateDirectory(args[1]);
using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(5));
var start = new ProcessStartInfo(edge) { UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true };
foreach (string argument in new[] { "--headless=new", "--disable-gpu", "--no-first-run", "--remote-debugging-port=0", "--user-data-dir=" + profile, "about:blank" }) start.ArgumentList.Add(argument);
using var browser = Process.Start(start) ?? throw new InvalidOperationException("Could not start Edge");
Task<string> browserErrors = browser.StandardError.ReadToEndAsync();
Task<string> browserOutput = browser.StandardOutput.ReadToEndAsync();
try
{
    string portFile = Path.Combine(profile, "DevToolsActivePort");
    while (!File.Exists(portFile)) { if (browser.HasExited) throw new InvalidOperationException("Edge exited before opening DevTools"); await Task.Delay(100, timeout.Token); }
    string[] portLines = await File.ReadAllLinesAsync(portFile, timeout.Token);
    using var http = new HttpClient();
    using var targets = JsonDocument.Parse(await http.GetStringAsync($"http://localhost:{portLines[0]}/json/list", timeout.Token));
    string socket = targets.RootElement.EnumerateArray().First(t => t.GetProperty("type").GetString() == "page").GetProperty("webSocketDebuggerUrl").GetString()!;
    await using var cdp = new BrowserProtocol();
    await cdp.Connect(socket, timeout.Token);
    await cdp.Call("Page.enable", new { }, timeout.Token);
    await cdp.Call("Runtime.enable", new { }, timeout.Token);
    // Test-only instrumentation: inspect PCM before transfer, then delegate unchanged.
    await cdp.Call("Page.addScriptToEvaluateOnNewDocument", new { source = "globalThis.__pcmAcceptance={blocks:0,samples:0,nonzero:0,invalid:0,min:null,max:null,changes:0,last:null};const OriginalAudioNode=globalThis.AudioWorkletNode;globalThis.AudioWorkletNode=class extends OriginalAudioNode{constructor(...args){super(...args);const send=this.port.postMessage.bind(this.port);this.port.postMessage=(block,...rest)=>{if(block instanceof Float32Array){const s=globalThis.__pcmAcceptance;s.blocks++;s.samples+=block.length;for(const v of block){if(!Number.isFinite(v))s.invalid++;else{s.min=s.min===null?v:Math.min(s.min,v);s.max=s.max===null?v:Math.max(s.max,v);if(s.last!==null&&Math.abs(v-s.last)>1e-5)s.changes++;s.last=v;if(Math.abs(v)>1e-7)s.nonzero++;}}}return send(block,...rest);};}};" }, timeout.Token);
    await cdp.Call("Emulation.setDeviceMetricsOverride", new { width = 1440, height = 1000, deviceScaleFactor = 1, mobile = false }, timeout.Token);
    bool allLoaded = true;
    foreach (var page in new[] { (Name: "studio", Path: "/"), (Name: "computer", Path: "/computer/") })
    {
        await cdp.Call("Page.navigate", new { url = args[0].TrimEnd('/') + page.Path }, timeout.Token);
        bool loaded = false;
        for (int attempt = 0; attempt < 60; attempt++)
        {
            await Task.Delay(500, timeout.Token);
            string expression = page.Name == "computer"
                ? "document.readyState === 'complete' && !!document.querySelector('canvas')"
                : "document.readyState === 'complete' && !!document.querySelector('form') && [...document.images].every(i => i.complete && i.naturalWidth > 0)";
            var result = await cdp.Call("Runtime.evaluate", new { expression, returnByValue = true }, timeout.Token);
            loaded = result.GetProperty("result").TryGetProperty("value", out var value) && value.ValueKind == JsonValueKind.True;
            if (loaded) break;
        }
        if (loaded && page.Name == "computer")
        {
            // DevTools supplies an explicit user gesture, preserving production autoplay policy.
            await cdp.Call("Runtime.evaluate", new { expression = "document.querySelector('canvas').dispatchEvent(new PointerEvent('pointerdown',{bubbles:true}))", userGesture = true }, timeout.Token);
            bool audioReady = false;
            for (int attempt = 0; attempt < 40; attempt++)
            {
                await Task.Delay(250, timeout.Token);
                var audio = await cdp.Call("Runtime.evaluate", new { expression = "document.getElementById('sound')?.textContent === 'Sound: on'", returnByValue = true }, timeout.Token);
                audioReady = audio.GetProperty("result").TryGetProperty("value", out var enabled) && enabled.ValueKind == JsonValueKind.True;
                if (audioReady) break;
            }
            Console.WriteLine($"Browser audio gesture/worklet initialization: ready={audioReady} (not a listening or PCM fidelity test)");
            if (audioReady)
            {
                foreach (string expected in new[] { "Sound: off", "Sound: on" })
                {
                    await cdp.Call("Runtime.evaluate", new { expression = "document.getElementById('sound').click()", userGesture = true }, timeout.Token);
                    bool transitioned = false;
                    for (int attempt = 0; attempt < 40; attempt++)
                    {
                        await Task.Delay(250, timeout.Token);
                        var state = await cdp.Call("Runtime.evaluate", new { expression = $"document.getElementById('sound')?.textContent === {JsonSerializer.Serialize(expected)}", returnByValue = true }, timeout.Token);
                        transitioned = state.GetProperty("result").TryGetProperty("value", out var matched) && matched.ValueKind == JsonValueKind.True;
                        if (transitioned) break;
                    }
                    Console.WriteLine($"Browser audio transition {expected}: ready={transitioned}");
                    audioReady &= transitioned;
                }
            }
            loaded = audioReady;
        }
        var status = await cdp.Call("Runtime.evaluate", new { expression = "JSON.stringify({url:location.href,text:document.body.innerText,images:[...document.images].map(i=>({src:i.src,width:i.naturalWidth,complete:i.complete}))})", returnByValue = true }, timeout.Token);
        Console.WriteLine($"{page.Name}: ready={loaded} {status.GetProperty("result").GetProperty("value").GetString()}");
        var shot = await cdp.Call("Page.captureScreenshot", new { format = "png" }, timeout.Token);
        await File.WriteAllBytesAsync(Path.Combine(args[1], page.Name + "-verified.png"), Convert.FromBase64String(shot.GetProperty("data").GetString()!), timeout.Token);
        if (!loaded)
        {
            allLoaded = false;
            var details = await cdp.Call("Runtime.evaluate", new { expression = "(async()=>{const p=location.pathname.startsWith('/computer/')?'_framework/blazor.webassembly.js':'img/thingvcs7800-logo.svg';const r=await fetch(p);const t=await r.text();return JSON.stringify({status:r.status,headers:[...r.headers],body:t.slice(0,1000),xmlError:new DOMParser().parseFromString(t,'image/svg+xml').querySelector('parsererror')?.textContent});})()", returnByValue = true, awaitPromise = true }, timeout.Token);
            Console.WriteLine(details.GetRawText());
        }
    }
    if (allLoaded)
    {
        await cdp.Call("Page.navigate", new { url = args[0].TrimEnd('/') + "/" }, timeout.Token);
        await Task.Delay(3000, timeout.Token);
        await cdp.Call("Runtime.evaluate", new { expression = "(()=>{const i=document.querySelector('form input');i.value='BrowserAcceptance';i.dispatchEvent(new Event('input',{bubbles:true}));document.querySelector('form').requestSubmit();})()" }, timeout.Token);
        bool running = false;
        bool opened = false;
        for (int attempt = 0; attempt < 90; attempt++)
        {
            await Task.Delay(500, timeout.Token);
            if (!opened)
            {
                var opening = await cdp.Call("Runtime.evaluate", new { expression = "(()=>{const f=document.querySelector('[title=\"main.asm\"]');if(!f)return false;f.dispatchEvent(new MouseEvent('dblclick',{bubbles:true}));return true;})()", returnByValue = true }, timeout.Token);
                opened = opening.GetProperty("result").TryGetProperty("value", out var openValue) && openValue.ValueKind == JsonValueKind.True;
            }
            var result = await cdp.Call("Runtime.evaluate", new { expression = "location.pathname.startsWith('/project/') && !!document.querySelector('.monaco-editor')", returnByValue = true }, timeout.Token);
            if (!result.GetProperty("result").TryGetProperty("value", out var ready) || ready.ValueKind != JsonValueKind.True) continue;
            await cdp.Call("Runtime.evaluate", new { expression = "window.dispatchEvent(new KeyboardEvent('keydown',{key:'F5',bubbles:true}))" }, timeout.Token);
            for (int frame = 0; frame < 90; frame++)
            {
                await Task.Delay(500, timeout.Token);
                var canvas = await cdp.Call("Runtime.evaluate", new { expression = "(()=>{const d=document.querySelector('iframe')?.contentDocument;const c=d?.querySelector('canvas');if(!c)return false;const a=c.getContext('2d').getImageData(0,0,c.width,c.height).data;return a.some((v,i)=>i%4!==3&&v!==0);})()", returnByValue = true }, timeout.Token);
                running = canvas.GetProperty("result").TryGetProperty("value", out var rendered) && rendered.ValueKind == JsonValueKind.True;
                if (running) break;
            }
            break;
        }
        var shot = await cdp.Call("Page.captureScreenshot", new { format = "png" }, timeout.Token);
        await File.WriteAllBytesAsync(Path.Combine(args[1], "studio-run-verified.png"), Convert.FromBase64String(shot.GetProperty("data").GetString()!), timeout.Token);
        Console.WriteLine($"Studio Display template Build/Run: rendered={running}");
        if (!running)
        {
            var diagnostic = await cdp.Call("Runtime.evaluate", new { expression = "JSON.stringify({monaco:typeof monaco,require:typeof require,editorApi:typeof monaco?.editor,editors:monaco?.editor?.getEditors?.().map(e=>({id:e.getId(),node:e.getDomNode()?.outerHTML.slice(0,500),model:e.getModel()?.uri.toString()})),host:document.getElementById('editor')?.outerHTML.slice(0,500),text:document.body.innerText,resources:performance.getEntriesByType('resource').map(r=>({name:r.name,size:r.transferSize,duration:r.duration}))})", returnByValue = true }, timeout.Token);
            Console.WriteLine(diagnostic.GetRawText());
        }
        allLoaded = running;
        if (running)
        {
            await cdp.Call("Runtime.evaluate", new { expression = "[...document.querySelectorAll('button')].find(b=>b.textContent.includes('Memory'))?.click()" }, timeout.Token);
            await Task.Delay(500,timeout.Token);
            await cdp.Call("Runtime.evaluate",new {expression="[...document.querySelectorAll('button')].find(b=>b.textContent.includes('Snapshot'))?.click()"},timeout.Token);
            bool memoryReady = false;
            for (int attempt=0;attempt<60;attempt++)
            {
                await Task.Delay(500,timeout.Token);
                var ready=await cdp.Call("Runtime.evaluate",new {expression="!!document.querySelector('[aria-label=\"MARIA dll\"]')",returnByValue=true},timeout.Token);
                memoryReady=ready.GetProperty("result").TryGetProperty("value",out var value)&&value.ValueKind==JsonValueKind.True;
                if(memoryReady)break;
            }
            if(memoryReady)
            {
                await cdp.Call("Runtime.evaluate",new {expression="[...document.querySelectorAll('button')].find(b=>b.textContent.trim()==='Display list')?.click()"},timeout.Token);
                for(int attempt=0;attempt<60;attempt++)
                {
                    await Task.Delay(500,timeout.Token);
                    var button=await cdp.Call("Runtime.evaluate",new {expression="(()=>{const b=[...document.querySelector('[aria-label=\"MARIA dll\"]').querySelectorAll('button')].find(b=>b.textContent.includes('As MARIA'));if(!b||b.disabled)return false;b.click();return true;})()",returnByValue=true},timeout.Token);
                    if(button.GetProperty("result").TryGetProperty("value",out var clicked)&&clicked.ValueKind==JsonValueKind.True)break;
                }
                await Task.Delay(1000,timeout.Token);
                var report=await cdp.Call("Runtime.evaluate",new {expression="document.querySelector('[aria-label=\"MARIA dll\"]')?.textContent.includes('DLL $C100')===true",returnByValue=true},timeout.Token);
                memoryReady=report.GetProperty("result").TryGetProperty("value",out var rendered)&&rendered.ValueKind==JsonValueKind.True;
                var picture=await cdp.Call("Page.captureScreenshot",new {format="png"},timeout.Token);
                await File.WriteAllBytesAsync(Path.Combine(args[1],"studio-memory-verified.png"),Convert.FromBase64String(picture.GetProperty("data").GetString()!),timeout.Token);
            }
            Console.WriteLine($"Browser MARIA DLL snapshot: ready={memoryReady}");
            if(!memoryReady){var detail=await cdp.Call("Runtime.evaluate",new {expression="document.body.innerText",returnByValue=true},timeout.Token);Console.WriteLine(detail.GetRawText());}
            allLoaded=memoryReady;
            if (memoryReady) await SnapshotExportScenario.Run(cdp, args[2], args[1], timeout.Token);
        }
    }
    // Drain pending runtime events before declaring acceptance.
    await cdp.Call("Runtime.evaluate", new { expression = "true", returnByValue = true }, timeout.Token);
    if (cdp.BrowserErrors.Count > 0) throw new InvalidOperationException("Browser console/runtime errors: " + string.Join("\n", cdp.BrowserErrors));
    return allLoaded ? 0 : 1;
}
catch (Exception error) { Console.Error.WriteLine(error); return 1; }
finally
{
    if (!browser.HasExited) browser.Kill(entireProcessTree: true);
    await browser.WaitForExitAsync();
    Console.Error.WriteLine(await browserErrors);
    _ = await browserOutput;
    try { Directory.Delete(profile, true); } catch (IOException) { }
}

sealed class BrowserProtocol : IAsyncDisposable
{
    readonly ClientWebSocket socket = new();
    int sequence;
    public List<string> BrowserErrors { get; } = [];
    public Queue<(string Prefix, bool Accept, string Text)> ExpectedDialogs { get; } = new();
    public Task Connect(string endpoint, CancellationToken token) => socket.ConnectAsync(new Uri(endpoint), token);
    public async Task<JsonElement> Call(string method, object parameters, CancellationToken token)
    {
        int id = ++sequence;
        byte[] request = JsonSerializer.SerializeToUtf8Bytes(new { id, method, @params = parameters });
        await socket.SendAsync(request.AsMemory(), WebSocketMessageType.Text, true, token);
        while (true)
        {
            using var bytes = new MemoryStream();
            var buffer = new byte[32768];
            ValueWebSocketReceiveResult response;
            do { response = await socket.ReceiveAsync(buffer.AsMemory(), token); if (response.MessageType == WebSocketMessageType.Close) throw new IOException("Browser disconnected"); bytes.Write(buffer, 0, response.Count); } while (!response.EndOfMessage);
            using var message = JsonDocument.Parse(bytes.ToArray());
            var root = message.RootElement;
            if (root.TryGetProperty("method", out var name))
            {
                if (name.GetString() == "Runtime.exceptionThrown" ||
                    (name.GetString() == "Runtime.consoleAPICalled" && root.GetProperty("params").GetProperty("type").GetString() == "error"))
                {
                    BrowserErrors.Add(root.GetRawText());
                    Console.Error.WriteLine(root.GetRawText());
                }
                if (name.GetString() == "Page.javascriptDialogOpening")
                {
                    string prompt = root.GetProperty("params").GetProperty("message").GetString() ?? "";
                    bool accept = prompt.StartsWith("Project template:", StringComparison.Ordinal);
                    string text = "Display";
                    if (ExpectedDialogs.TryDequeue(out var expected))
                    {
                        if (!prompt.StartsWith(expected.Prefix, StringComparison.Ordinal)) throw new InvalidDataException("Unexpected browser dialog: " + prompt);
                        accept = expected.Accept;
                        text = expected.Text;
                    }
                    byte[] dialog = JsonSerializer.SerializeToUtf8Bytes(new { id = ++sequence, method = "Page.handleJavaScriptDialog", @params = new { accept, promptText = text } });
                    await socket.SendAsync(dialog.AsMemory(), WebSocketMessageType.Text, true, token);
                }
            }
            if (!root.TryGetProperty("id", out var reply) || reply.GetInt32() != id) continue;
            if (root.TryGetProperty("error", out var error)) throw new InvalidOperationException(error.GetRawText());
            var result = root.GetProperty("result");
            if (result.TryGetProperty("exceptionDetails", out var exception))
                throw new InvalidOperationException($"{method}: {exception.GetRawText()}");
            return result.Clone();
        }
    }
    public ValueTask DisposeAsync() { socket.Dispose(); return ValueTask.CompletedTask; }
}
