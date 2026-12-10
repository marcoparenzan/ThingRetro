using System.Text.Json;
using System.Text.Json.Nodes;

// This fixture changes project source, never a snapshot/store or emulated memory.
// Both the original Display and this eight-row indirect variant are built/run by Studio.
internal static class SnapshotExportScenario
{
    internal static readonly byte[] Tile = [0x55, 0xAA, 0xFF, 0x1B, 0xE4, 0x36, 0xC9, 0x55];

    public static void ValidateIsolation(string root)
    {
        string name = Path.GetFileName(Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar));
        if (!name.StartsWith("acceptance-projects-", StringComparison.Ordinal) ||
            !Guid.TryParseExact(name["acceptance-projects-".Length..], "N", out _))
            throw new ArgumentException("Only a Smoke-owned acceptance-projects-<GUID> staging directory is permitted");
    }

    public static async Task Run(BrowserProtocol cdp, string root, string screenshots, CancellationToken token)
    {
        ValidateIsolation(root);
        string project = Path.Combine(Path.GetFullPath(root), "BrowserAcceptance");
        if (!Directory.Exists(project)) throw new DirectoryNotFoundException("UI-created isolated BrowserAcceptance project not found: " + project);
        var tiles = JsonNode.Parse(await File.ReadAllTextAsync(Path.Combine(project, "tiles.maria.json"), token))!.AsObject();
        tiles["Indirect"] = true;
        tiles["CharacterWidth"] = 1;
        tiles["Columns"] = 1;
        tiles["Cells"] = JsonSerializer.SerializeToNode(new[] { new { Tile = 0, Palette = 0 } });
        tiles["Tiles"] = JsonSerializer.SerializeToNode(new[] { Convert.ToBase64String(Tile) });
        await File.WriteAllTextAsync(Path.Combine(project, "tiles.maria.json"), tiles.ToJsonString(), token);
        string sourcePath = Path.Combine(project, "main.asm");
        string source = await File.ReadAllTextAsync(sourcePath, token);
        const string control = "    lda #$40";
        if (!source.Contains(control, StringComparison.Ordinal)) throw new InvalidDataException("Unexpected Display source: CTRL initialization missing");
        source = source.Replace(control, "    lda #$04\n    sta $15\n    lda #$08\n    sta $17\n    lda #$0f\n    sta $19\n    lda #$d0\n    sta CHARBASE\n" + control, StringComparison.Ordinal);
        await File.WriteAllTextAsync(sourcePath, source, token);

        // Reload to discard the original Monaco model and load the changed assembly from disk.
        await cdp.Call("Page.reload", new { }, token);
        await Wait(cdp, "project file tree after fixture reload", "location.pathname.startsWith('/project/') && !!document.querySelector('[title=\"main.asm\"]')", token);
        await Evaluate(cdp, "document.querySelector('[title=\"main.asm\"]').dispatchEvent(new MouseEvent('dblclick',{bubbles:true}));true", token);
        await Wait(cdp, "controlled assembly editor", "(()=>{const ready=typeof monaco !== 'undefined' && monaco.editor.getEditors().some(e=>e.getModel()?.getValue().includes('sta CHARBASE'));if(!ready)document.querySelector('[title=\"main.asm\"]')?.dispatchEvent(new MouseEvent('dblclick',{bubbles:true}));return ready;})()", token);
        await Evaluate(cdp, "window.dispatchEvent(new KeyboardEvent('keydown',{key:'F5',bubbles:true}));true", token);
        await Wait(cdp, "controlled indirect Display Build/Run", "(()=>{const c=document.querySelector('iframe')?.contentDocument?.querySelector('canvas');return !!c && c.getContext('2d').getImageData(0,0,c.width,c.height).data.some((v,i)=>i%4!==3&&v!==0);})()", token, 90);
        await cdp.Call("Runtime.evaluate", new { expression = "document.querySelector('iframe').contentDocument.querySelector('canvas').dispatchEvent(new PointerEvent('pointerdown',{bubbles:true}))", userGesture = true }, token);
        await Wait(cdp, "TIA PCM delivered to browser worklet", "(()=>{const w=document.querySelector('iframe')?.contentWindow;const s=w?.__pcmAcceptance;return !!s && s.blocks>=3 && s.nonzero>=100 && s.invalid===0 && s.max-s.min>0.01 && s.changes>=20 && w.document.getElementById('sound')?.textContent==='Sound: on';})()", token);
        var pcm = await Evaluate(cdp, "JSON.stringify(document.querySelector('iframe').contentWindow.__pcmAcceptance)", token);
        Console.WriteLine($"Browser TIA PCM at worklet input: {pcm.GetString()} (not speaker output or listening)");
        await cdp.Call("Runtime.evaluate", new { expression = "document.querySelector('iframe').contentDocument.getElementById('sound').click()", userGesture = true }, token);
        await Wait(cdp, "running ROM sound disabled", "document.querySelector('iframe').contentDocument.getElementById('sound').textContent==='Sound: off'", token);
        await Task.Delay(300, token); // Let any in-flight animation callback complete.
        int mutedBefore = (await Evaluate(cdp, "document.querySelector('iframe').contentWindow.__pcmAcceptance.blocks", token)).GetInt32();
        await Task.Delay(750, token);
        int mutedAfter = (await Evaluate(cdp, "document.querySelector('iframe').contentWindow.__pcmAcceptance.blocks", token)).GetInt32();
        if (mutedBefore != mutedAfter) throw new InvalidDataException("Sound off continued sending PCM to the worklet");
        await cdp.Call("Runtime.evaluate", new { expression = "document.querySelector('iframe').contentDocument.getElementById('sound').click()", userGesture = true }, token);
        await Wait(cdp, "running ROM PCM resumed", $"document.querySelector('iframe').contentWindow.__pcmAcceptance.blocks>{mutedAfter + 2} && document.querySelector('iframe').contentDocument.getElementById('sound').textContent==='Sound: on'", token);
        Console.WriteLine($"Browser TIA delivery mute/resume: no new blocks for 750 ms while off ({mutedAfter}); delivery resumed while on");
        await Click(cdp, "Memory", token, exact: false);
        await Click(cdp, "Snapshot", token, exact: false);
        await Wait(cdp, "captured snapshot export enabled", "[...document.querySelectorAll('button')].some(b=>b.textContent.trim()==='Export snapshot MARIA'&&!b.disabled&&b.getClientRects().length>0)", token);
        await Click(cdp, "Export snapshot MARIA", token);
        await Wait(cdp, "persisted snapshot asset and report links", "[...document.querySelectorAll('aside section button[title]')].filter(b=>b.getClientRects().length>0).some(b=>b.title.endsWith('.maria.json')) && [...document.querySelectorAll('aside section button[title]')].some(b=>b.title.endsWith('.report.txt'))", token);
        string links = (await Evaluate(cdp, "JSON.stringify([...document.querySelectorAll('aside section button[title]')].map(b=>b.title))", token)).GetString()!;
        string[] paths = JsonSerializer.Deserialize<string[]>(links)!;
        string assetPath = paths.Single(p => p.EndsWith(".maria.json", StringComparison.Ordinal));
        string reportPath = paths.Single(p => p.EndsWith(".report.txt", StringComparison.Ordinal));
        ValidateFiles(project, assetPath, reportPath);
        await Screenshot(cdp, screenshots, "studio-snapshot-export-verified.png", token);

        await Evaluate(cdp, $"[...document.querySelectorAll('aside section button[title]')].find(b=>b.title==={JsonSerializer.Serialize(assetPath)}).click();true", token);
        await Wait(cdp, "exported MARIA tile editor ready with loaded preview", $"[...document.querySelectorAll('span')].some(s=>s.getClientRects().length>0&&s.textContent.includes({JsonSerializer.Serialize(assetPath + " · 160A")})&&(()=>{{const editor=s.closest('div').parentElement;return editor.textContent.includes('palette preview approximate')&&[...editor.querySelectorAll('img')].some(i=>i.getClientRects().length>0&&i.complete&&i.naturalWidth>0);}})())", token);
        await Screenshot(cdp, screenshots, "studio-snapshot-asset-verified.png", token);
        await Evaluate(cdp, $"[...document.querySelectorAll('aside section button[title]')].find(b=>b.title==={JsonSerializer.Serialize(reportPath)}).click();true", token);
        await Wait(cdp, "export report opened in text editor", "typeof monaco !== 'undefined' && monaco.editor.getEditors().some(e=>e.getDomNode()?.getClientRects().length>0&&e.getModel()?.getValue().includes('Saved assets:')&&e.getModel()?.getValue().includes('expanded to direct graphics'))", token);
        await Screenshot(cdp, screenshots, "studio-snapshot-report-verified.png", token);
        Console.WriteLine($"Snapshot MARIA export: persisted byte-exact asset {assetPath}; report {reportPath}; asset editor and report opened=True");
        await VerifySpriteAnimation(cdp, project, screenshots, token);
        await VerifyMapEditing(cdp, project, screenshots, token);
        await VerifyConversion(cdp, project, screenshots, token);
    }

    static async Task VerifySpriteAnimation(BrowserProtocol cdp, string project, string screenshots, CancellationToken token)
    {
        const string file = "acceptance.sprites.maria.json";
        var fixture = new
        {
            Version = 1,
            Sprites = new[]
            {
                new { Name = "dark", Mode = "160A", WidthBytes = 1, Height = 8, Palette = 0, Data = Convert.ToBase64String(new byte[8]) },
                new { Name = "light", Mode = "160A", WidthBytes = 1, Height = 8, Palette = 0, Data = Convert.ToBase64String(Enumerable.Repeat((byte)255, 8).ToArray()) }
            }.Concat(new[] { "160B", "320A", "320B", "320C", "320D" }.Select(mode => new { Name = "mode_" + mode, Mode = mode, WidthBytes = 1, Height = 8, Palette = 0, Data = Convert.ToBase64String(new byte[8]) })).ToArray(),
            Animations = new[] { new { Name = "blink", Speed = 5, Frames = new[] { 0, 1 } } }
        };
        await using (var output = new FileStream(Path.Combine(project, file), FileMode.CreateNew, FileAccess.Write))
            await JsonSerializer.SerializeAsync(output, fixture, cancellationToken: token);
        await cdp.Call("Page.reload", new { }, token);
        await Wait(cdp, "sprite fixture file tree", $"!!document.querySelector('[title=\"{file}\"]')", token);
        await Evaluate(cdp, $"document.querySelector('[title=\"{file}\"]').dispatchEvent(new MouseEvent('dblclick',{{bubbles:true}}));true", token);
        await Wait(cdp, "sprite editor with loaded animation preview", "[...document.querySelectorAll('span')].some(s=>s.textContent==='acceptance.sprites.maria.json · sprites'&&s.getClientRects().length>0) && [...document.querySelectorAll('img[id^=\"anim-\"]')].some(i=>i.getClientRects().length>0&&i.complete&&i.naturalWidth>0)", token);
        string? previous = null;
        bool changed = false;
        for (int attempt = 0; attempt < 80; attempt++)
        {
            string? current = (await Evaluate(cdp, "[...document.querySelectorAll('img[id^=\"anim-\"]')].find(i=>i.getClientRects().length>0)?.src", token)).GetString();
            if (previous is not null && current is not null && current != previous) { changed = true; break; }
            previous = current;
            await Task.Delay(75, token);
        }
        if (!changed) throw new InvalidDataException("Sprite animation image never advanced to another frame");
        await Screenshot(cdp, screenshots, "studio-sprite-animation-verified.png", token);
        Console.WriteLine("Browser sprite editor: two-frame asset opened; loaded animation image changed frame=True");
        const string surface = "[...document.querySelectorAll('div.relative.inline-block.select-none')].find(e=>e.getClientRects().length>0)";
        string original = (await Evaluate(cdp, $"{surface}.querySelector('img').src", token)).GetString()!;
        async Task PaintFirstPixel()
        {
            var point = await Evaluate(cdp, $"(()=>{{const r={surface}.getBoundingClientRect();return {{x:r.left+8,y:r.top+8}};}})()", token);
            double x = point.GetProperty("x").GetDouble(), y = point.GetProperty("y").GetDouble();
            await cdp.Call("Input.dispatchMouseEvent", new { type = "mousePressed", x, y, button = "left", buttons = 1, clickCount = 1 }, token);
            await cdp.Call("Input.dispatchMouseEvent", new { type = "mouseReleased", x, y, button = "left", buttons = 0, clickCount = 1 }, token);
        }
        await PaintFirstPixel();
        await Wait(cdp, "sprite painted preview", $"{surface}.querySelector('img').src!=={JsonSerializer.Serialize(original)}", token);
        await Click(cdp, "↶ Undo", token);
        await Wait(cdp, "sprite Undo restored pixels", $"{surface}.querySelector('img').src==={JsonSerializer.Serialize(original)}", token);
        await PaintFirstPixel();
        await Wait(cdp, "sprite repainted preview", $"{surface}.querySelector('img').src!=={JsonSerializer.Serialize(original)}", token);
        await Click(cdp, "Save", token);
        await Wait(cdp, "sprite save completed", "[...document.querySelectorAll('button')].some(b=>b.getClientRects().length>0&&b.textContent.trim()==='Save'&&b.disabled)", token);
        bool persisted = false;
        for (int attempt = 0; attempt < 60; attempt++)
        {
            using var saved = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(project, file), token));
            var sprites = saved.RootElement.GetProperty("Sprites");
            byte[] dark = Convert.FromBase64String(sprites[0].GetProperty("Data").GetString()!);
            byte[] light = Convert.FromBase64String(sprites[1].GetProperty("Data").GetString()!);
            persisted = dark.SequenceEqual(new byte[] { 0x40, 0, 0, 0, 0, 0, 0, 0 }) && light.All(b => b == 255) && saved.RootElement.GetProperty("Animations")[0].GetProperty("Frames").GetArrayLength() == 2;
            if (persisted) break;
            await Task.Delay(250, token);
        }
        if (!persisted) throw new InvalidDataException("Sprite paint/save did not persist expected pixel bytes or preserved frames");
        await Screenshot(cdp, screenshots, "studio-sprite-edit-save-verified.png", token);
        Console.WriteLine("Browser sprite Pencil/Undo/Save: restored preview and persisted exact 0x40 first pixel; other frame and animation preserved=True");
        string painted = (await Evaluate(cdp, $"{surface}.querySelector('img').src", token)).GetString()!;
        string origin = (await Evaluate(cdp, "location.origin", token)).GetString()!;
        await cdp.Call("Browser.grantPermissions", new { origin, permissions = new[] { "clipboardReadWrite", "clipboardSanitizedWrite" } }, token);
        async Task ClipboardClick(string label)
        {
            await cdp.Call("Runtime.evaluate", new { expression = $"[...document.querySelectorAll('button')].find(b=>b.getClientRects().length>0&&b.textContent.trim()==={JsonSerializer.Serialize(label)}).click()", userGesture = true }, token);
        }
        await ClipboardClick("⧉ Copy");
        await Wait(cdp, "sprite PNG copied to real browser clipboard", "document.body.innerText.includes('Copied PNG')", token);
        await Click(cdp, "⌫ Clear", token);
        await Wait(cdp, "sprite cleared before clipboard paste", $"{surface}.querySelector('img').src==={JsonSerializer.Serialize(original)}", token);
        await ClipboardClick("📋 Paste");
        await Wait(cdp, "sprite PNG paste restored painted preview", $"{surface}.querySelector('img').src==={JsonSerializer.Serialize(painted)}", token);
        await Click(cdp, "Save", token);
        await Wait(cdp, "sprite save completed", "[...document.querySelectorAll('button')].some(b=>b.getClientRects().length>0&&b.textContent.trim()==='Save'&&b.disabled)", token);
        bool pasted = false;
        for (int attempt = 0; attempt < 60; attempt++)
        {
            using var saved = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(project, file), token));
            pasted = Convert.FromBase64String(saved.RootElement.GetProperty("Sprites")[0].GetProperty("Data").GetString()!).SequenceEqual(new byte[] { 0x40, 0, 0, 0, 0, 0, 0, 0 });
            if (pasted) break;
            await Task.Delay(250, token);
        }
        if (!pasted) throw new InvalidDataException("Clipboard PNG paste did not preserve the controlled 160A sprite bytes");
        Console.WriteLine("Browser sprite real PNG clipboard: Copy/Clear/Paste/Save preserved controlled 160A pixels=True (permissions granted only in disposable profile)");
        byte[] beforeDenied = await File.ReadAllBytesAsync(Path.Combine(project, file), token);
        // This CDP command grants no permissions and denies the others for this origin only.
        await cdp.Call("Browser.grantPermissions", new { origin, permissions = Array.Empty<string>() }, token);
        await ClipboardClick("📋 Paste");
        await Wait(cdp, "clipboard refusal shown without circuit termination", "[...document.querySelectorAll('p.text-red-300,p')].some(p=>p.getClientRects().length>0 && /clipboard|permission|denied|not allowed/i.test(p.textContent) && p.className.includes('border-red-800'))", token);
        string afterDenied = (await Evaluate(cdp, $"{surface}.querySelector('img').src", token)).GetString()!;
        if (afterDenied != painted || !(await File.ReadAllBytesAsync(Path.Combine(project, file), token)).SequenceEqual(beforeDenied))
            throw new InvalidDataException("Denied clipboard read changed sprite preview or persisted asset");
        await Click(cdp, "⌫ Clear", token);
        await Wait(cdp, "editor still responds after clipboard refusal", $"{surface}.querySelector('img').src==={JsonSerializer.Serialize(original)}", token);
        await Click(cdp, "↶ Undo", token);
        await Wait(cdp, "Undo still responds after clipboard refusal", $"{surface}.querySelector('img').src==={JsonSerializer.Serialize(painted)}", token);
        Console.WriteLine("Browser clipboard denied: visible error, unchanged saved asset/preview and responsive Clear/Undo=True");
        async Task VerifyTransforms(string modeName, int spriteIndex, byte firstPixel, byte mirroredPixel)
        {
            string initial = (await Evaluate(cdp, $"{surface}.querySelector('img').src", token)).GetString()!;
            async Task SaveAndCompare(byte[] expected, string operation)
            {
                await Click(cdp, "Save", token);
                await Wait(cdp, "transform save " + operation, "[...document.querySelectorAll('button')].some(b=>b.getClientRects().length>0&&b.textContent.trim()==='Save'&&b.disabled)", token);
                using var json = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(project, file), token));
                byte[] actual = Convert.FromBase64String(json.RootElement.GetProperty("Sprites")[spriteIndex].GetProperty("Data").GetString()!);
                if (!actual.SequenceEqual(expected)) throw new InvalidDataException($"{modeName} {operation}: unexpected saved pixel bytes");
            }
            await Click(cdp, "⇋ Mirror", token);
            await Wait(cdp, "mirrored sprite " + modeName, $"{surface}.querySelector('img').src!=={JsonSerializer.Serialize(initial)}", token);
            await SaveAndCompare([mirroredPixel, 0, 0, 0, 0, 0, 0, 0], "Mirror");
            await Click(cdp, "↶ Undo", token);
            await Wait(cdp, "Undo Mirror " + modeName, $"{surface}.querySelector('img').src==={JsonSerializer.Serialize(initial)}", token);
            await Evaluate(cdp, "[...document.querySelectorAll('button')].find(b=>b.getClientRects().length>0&&b.title==='Mirror left and right; right-click flips top and bottom').dispatchEvent(new MouseEvent('contextmenu',{bubbles:true,button:2}));true", token);
            await Wait(cdp, "flipped sprite " + modeName, $"{surface}.querySelector('img').src!=={JsonSerializer.Serialize(initial)}", token);
            await SaveAndCompare([0, 0, 0, 0, 0, 0, 0, firstPixel], "Flip");
            await Click(cdp, "↶ Undo", token);
            await Wait(cdp, "Undo Flip " + modeName, $"{surface}.querySelector('img').src==={JsonSerializer.Serialize(initial)}", token);
            await SaveAndCompare([firstPixel, 0, 0, 0, 0, 0, 0, 0], "Undo");
            Console.WriteLine($"Browser sprite {modeName}: Mirror/Flip/Undo exact persisted rows=True");
        }
        await VerifyTransforms("160A", 0, 0x40, 0x01);
        (string Mode, int Code, byte Byte, byte Mirror)[] modes = [ ("160B", 1, (byte)0x40, (byte)0x10), ("320A", 1, (byte)0x80, (byte)0x01), ("320B", 2, (byte)0x80, (byte)0x10), ("320C", 1, (byte)0x80, (byte)0x01), ("320D", 1, (byte)0x80, (byte)0x10) ];
        for (int modeIndex = 0; modeIndex < modes.Length; modeIndex++)
        {
            var mode = modes[modeIndex];
            await Evaluate(cdp, $"[...document.querySelectorAll('span')].find(s=>s.textContent==={JsonSerializer.Serialize("mode_" + mode.Mode)}&&s.getClientRects().length>0).closest('button').click();true", token);
            await Wait(cdp, "sprite mode " + mode.Mode, $"document.body.innerText.includes({JsonSerializer.Serialize("mode_" + mode.Mode + " — " + mode.Mode)})", token);
            await Click(cdp, mode.Code.ToString(System.Globalization.CultureInfo.InvariantCulture), token);
            string blank = (await Evaluate(cdp, $"{surface}.querySelector('img').src", token)).GetString()!;
            await PaintFirstPixel();
            await Wait(cdp, "painted sprite " + mode.Mode, $"{surface}.querySelector('img').src!=={JsonSerializer.Serialize(blank)}", token);
            await Click(cdp, "Save", token);
            await Wait(cdp, "saved sprite " + mode.Mode, "[...document.querySelectorAll('button')].some(b=>b.getClientRects().length>0&&b.textContent.trim()==='Save'&&b.disabled)", token);
            using var saved = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(project, file), token));
            byte[] actual = Convert.FromBase64String(saved.RootElement.GetProperty("Sprites")[modeIndex + 2].GetProperty("Data").GetString()!);
            if (!actual.SequenceEqual(new byte[] { mode.Byte, 0, 0, 0, 0, 0, 0, 0 })) throw new InvalidDataException("Incorrect saved sprite pixel packing in " + mode.Mode);
            Console.WriteLine($"Browser sprite {mode.Mode}: Pencil code {mode.Code}, exact saved first byte ${mode.Byte:X2}, remaining rows unchanged=True");
            await VerifyTransforms(mode.Mode, modeIndex + 2, mode.Byte, mode.Mirror);
        }
        var geometry = await Evaluate(cdp, "(()=>{const label=[...document.querySelectorAll('span')].find(s=>s.textContent==='acceptance.sprites.maria.json · sprites'&&s.getClientRects().length>0);const root=label.parentElement.parentElement;const gallery=root.querySelector('.w-64');const draw=root.querySelector('div.relative.inline-block.select-none');const r=root.getBoundingClientRect(),g=gallery.getBoundingClientRect(),d=draw.getBoundingClientRect();return {galleryWidth:g.width,drawingWidth:d.width,drawingHeight:d.height,galleryInside:g.left>=r.left&&g.right<=r.right,drawingAfterGallery:d.left>=g.right,toolbarAbove:g.top>=label.parentElement.getBoundingClientRect().bottom};})()", token);
        if (Math.Abs(geometry.GetProperty("galleryWidth").GetDouble() - 256) > 1 ||
            Math.Abs(geometry.GetProperty("drawingWidth").GetDouble() - 64) > 1 ||
            Math.Abs(geometry.GetProperty("drawingHeight").GetDouble() - 128) > 1 ||
            !geometry.GetProperty("galleryInside").GetBoolean() || !geometry.GetProperty("drawingAfterGallery").GetBoolean() || !geometry.GetProperty("toolbarAbove").GetBoolean())
            throw new InvalidDataException("Sprite editor geometry no longer matches Thing64 gallery/zoom/toolbar structure: " + geometry);
        Console.WriteLine("Browser sprite geometry (1440x1000 viewport): " + geometry.GetRawText() + " (source-authority dimensions, not full screenshot parity)");
        await Screenshot(cdp, screenshots, "studio-sprite-layout-verified.png", token);
    }

    static async Task VerifyMapEditing(BrowserProtocol cdp, string project, string screenshots, CancellationToken token)
    {
        const string file = "acceptance-map.maria.json";
        var fixture = new
        {
            version = 2, Mode = "160A", Columns = 2,
            Tiles = new[] { Convert.ToBase64String(new byte[8]), Convert.ToBase64String(Enumerable.Repeat((byte)0x55, 8).ToArray()) },
            Palettes = Enumerable.Range(0, 8).Select(i => Convert.ToBase64String(new byte[] { 0, (byte)(0x36 + i), 0x86, 0xCE })).ToArray(),
            Cells = new[] { new { Tile = 0, Palette = 0 }, new { Tile = 1, Palette = 1 }, new { Tile = 1, Palette = 0 }, new { Tile = 0, Palette = 1 } }
        };
        string path = Path.Combine(project, file);
        await using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write))
            await JsonSerializer.SerializeAsync(output, fixture, cancellationToken: token);
        await cdp.Call("Page.reload", new { }, token);
        await Wait(cdp, "map fixture tree", $"!!document.querySelector('[title=\"{file}\"]')", token);
        await Evaluate(cdp, $"document.querySelector('[title=\"{file}\"]').dispatchEvent(new MouseEvent('dblclick',{{bubbles:true}}));true", token);
        await Wait(cdp, "map editor loaded", "[...document.querySelectorAll('button')].some(b=>b.getClientRects().length>0&&b.title==='Switch tile/map editing; selected tile and palette are the map pen')", token);
        await Evaluate(cdp, "document.querySelector('button[title=\"Switch tile/map editing; selected tile and palette are the map pen\"]').click();true", token);
        await Wait(cdp, "map dimension inputs", "!!document.querySelector('[aria-label=\"Map columns\"]')", token);
        async Task Dimensions(int columns, int rows)
        {
            await Evaluate(cdp, $"(()=>{{for(const [label,value] of [['Map columns',{columns}],['Map rows',{rows}]]){{const i=document.querySelector('[aria-label=\"'+label+'\"]');i.value=value;i.dispatchEvent(new Event('change',{{bubbles:true}}));}}return true;}})()", token);
            await Wait(cdp, "map dimension bindings", $"document.querySelector('[aria-label=\"Map columns\"]').value==='{columns}'&&document.querySelector('[aria-label=\"Map rows\"]').value==='{rows}'", token);
        }
        async Task<JsonDocument> SaveMap()
        {
            await Click(cdp, "Save", token);
            await Wait(cdp, "map saved", "[...document.querySelectorAll('button')].some(b=>b.getClientRects().length>0&&b.textContent.trim()==='Save'&&b.disabled)", token);
            return JsonDocument.Parse(await File.ReadAllTextAsync(path, token));
        }
        await Dimensions(3, 2);
        await Click(cdp, "Resize map", token);
        using (var enlarged = await SaveMap())
        {
            var json = enlarged.RootElement;
            var cells = json.GetProperty("Cells");
            if (json.GetProperty("Columns").GetInt32() != 3 || cells.GetArrayLength() != 6 ||
                cells[1].GetProperty("Tile").GetInt32() != 1 || cells[1].GetProperty("Palette").GetInt32() != 1 ||
                cells[3].GetProperty("Tile").GetInt32() != 1 || cells[4].GetProperty("Palette").GetInt32() != 1)
                throw new InvalidDataException("Map resize failed to preserve existing cell coordinates/palettes");
        }
        await Evaluate(cdp, "[...document.querySelectorAll('span')].find(s=>s.textContent==='01'&&s.getClientRects().length>0).closest('button').click();true", token);
        await Click(cdp, "look: palette 0", token);
        await Wait(cdp, "map pen tile and palette", "document.body.innerText.includes('Map · pen tile 01')&&document.body.innerText.includes('look: palette 1')", token);
        var point = await Evaluate(cdp, "(()=>{const d=[...document.querySelectorAll('div.relative.mb-5.inline-block.select-none')].find(e=>e.getClientRects().length>0);const r=d.getBoundingClientRect();return {x:r.left+r.width*5/6,y:r.top+r.height*3/4};})()", token);
        double x = point.GetProperty("x").GetDouble(), y = point.GetProperty("y").GetDouble();
        await cdp.Call("Input.dispatchMouseEvent", new { type = "mousePressed", x, y, button = "left", buttons = 1, clickCount = 1 }, token);
        await cdp.Call("Input.dispatchMouseEvent", new { type = "mouseReleased", x, y, button = "left", buttons = 0, clickCount = 1 }, token);
        using (var painted = await SaveMap())
        {
            var cell = painted.RootElement.GetProperty("Cells")[5];
            if (cell.GetProperty("Tile").GetInt32() != 1 || cell.GetProperty("Palette").GetInt32() != 1)
                throw new InvalidDataException("Map pen did not persist tile/palette in the selected cell");
        }
        byte[] beforeCrop = await File.ReadAllBytesAsync(path, token);
        await Dimensions(1, 1);
        await Click(cdp, "Resize map", token);
        await Wait(cdp, "explicit crop confirmation", "document.body.innerText.includes('Confirm crop cells')", token);
        await Click(cdp, "Cancel crop", token);
        if (!(await File.ReadAllBytesAsync(path, token)).SequenceEqual(beforeCrop)) throw new InvalidDataException("Cancelled crop changed saved map");
        await Click(cdp, "Resize map", token);
        await Click(cdp, "Confirm crop cells", token);
        using (var cropped = await SaveMap())
            if (cropped.RootElement.GetProperty("Columns").GetInt32() != 1 || cropped.RootElement.GetProperty("Cells").GetArrayLength() != 1)
                throw new InvalidDataException("Confirmed map crop not persisted");
        await Click(cdp, "↶ Undo", token);
        using (var restored = await SaveMap())
            if (restored.RootElement.GetProperty("Columns").GetInt32() != 3 || restored.RootElement.GetProperty("Cells").GetArrayLength() != 6 || restored.RootElement.GetProperty("Cells")[5].GetProperty("Palette").GetInt32() != 1)
                throw new InvalidDataException("Undo failed to restore map geometry and painted palette");
        await Screenshot(cdp, screenshots, "studio-map-edit-verified.png", token);
        Console.WriteLine("Browser map Resize/Pencil/palette/Save/crop cancellation/confirmation/Undo: exact persisted cell checks passed=True");
        await Evaluate(cdp, "document.querySelector('label[title=\"Indirect display-list objects using CHARBASE\"] input').click();true", token);
        await Wait(cdp, "indirect CWIDTH selector", "[...document.querySelectorAll('label')].some(l=>l.textContent.startsWith('CWIDTH')&&l.querySelector('select'))", token);
        async Task CharacterWidth(int width)
        {
            await Evaluate(cdp, $"(()=>{{const s=[...document.querySelectorAll('label')].find(l=>l.textContent.startsWith('CWIDTH')).querySelector('select');s.value='{width}';s.dispatchEvent(new Event('change',{{bubbles:true}}));return true;}})()", token);
        }
        await CharacterWidth(2);
        await Wait(cdp, "incomplete indirect character rejected", "[...document.querySelectorAll('p')].some(p=>p.getClientRects().length>0&&p.className.includes('border-red-800'))", token);
        var rejectedWidth = await Evaluate(cdp, "[...document.querySelectorAll('label')].find(l=>l.textContent.startsWith('CWIDTH')).querySelector('select').value", token);
        if (rejectedWidth.GetString() != "1") throw new InvalidDataException("Invalid CWIDTH change was not rolled back");
        await Click(cdp, "＋ Tile", token);
        await CharacterWidth(2);
        await Wait(cdp, "valid CWIDTH2 accepted", "[...document.querySelectorAll('label')].find(l=>l.textContent.startsWith('CWIDTH')).querySelector('select').value==='2'&&!document.querySelector('p.border-red-800')", token);
        using (var indirect = await SaveMap())
        {
            var json = indirect.RootElement;
            if (!json.GetProperty("Indirect").GetBoolean() || json.GetProperty("CharacterWidth").GetInt32() != 2 || json.GetProperty("Tiles").GetArrayLength() != 3)
                throw new InvalidDataException("Valid indirect/CWIDTH2 configuration was not saved");
        }
        string stem = Path.Combine(project, "acceptance-map");
        byte[] mapBytes = await File.ReadAllBytesAsync(stem + ".map.bin", token);
        byte[] characterBytes = await File.ReadAllBytesAsync(stem + ".chars.bin", token);
        if (mapBytes.Length != 6 || characterBytes.Length == 0) throw new InvalidDataException("Indirect map/charset exports missing or empty");
        await Click(cdp, "↶ Undo", token);
        using (var undone = await SaveMap())
            if (undone.RootElement.GetProperty("CharacterWidth").GetInt32() != 1 || !undone.RootElement.GetProperty("Indirect").GetBoolean())
                throw new InvalidDataException("Undo did not restore indirect CWIDTH1");
        await Evaluate(cdp, "document.querySelector('label[title=\"Indirect display-list objects using CHARBASE\"] input').click();true", token);
        using (var direct = await SaveMap())
            if (direct.RootElement.GetProperty("Indirect").GetBoolean()) throw new InvalidDataException("Direct map transition not saved");
        Console.WriteLine("Browser indirect/CWIDTH: incomplete pair rejected, added byte allowed CWIDTH2 exports, Undo restored CWIDTH1 and direct transition saved=True");
    }

    static async Task VerifyConversion(BrowserProtocol cdp, string project, string screenshots, CancellationToken token)
    {
        const string file = "acceptance-conversion.png";
        string png = (await Evaluate(cdp, "(()=>{const c=document.createElement('canvas');c.width=8;c.height=8;const x=c.getContext('2d');for(let y=0;y<8;y++)for(let i=0;i<8;i++){x.fillStyle=`rgb(${i*32},${y*32},${(i+y)*16})`;x.fillRect(i,y,1,1);}return c.toDataURL('image/png').split(',')[1];})()", token)).GetString()!;
        byte[] original = Convert.FromBase64String(png);
        string path = Path.Combine(project, file);
        await using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write)) await output.WriteAsync(original, token);
        await cdp.Call("Page.reload", new { }, token);
        await Wait(cdp, "conversion PNG tree", $"!!document.querySelector('[title=\"{file}\"]')", token);
        await Evaluate(cdp, $"document.querySelector('[title=\"{file}\"]').dispatchEvent(new MouseEvent('dblclick',{{bubbles:true}}));true", token);
        await Wait(cdp, "PNG converter enabled", "[...document.querySelectorAll('button')].some(b=>b.textContent.includes('Make Atari graphics')&&b.getClientRects().length>0&&!b.disabled)", token);
        async Task DialogsConsumed()
        {
            for (int attempt = 0; attempt < 60 && cdp.ExpectedDialogs.Count > 0; attempt++)
            {
                await Evaluate(cdp, "true", token);
                await Task.Delay(100, token);
            }
            if (cdp.ExpectedDialogs.Count != 0) throw new InvalidDataException("Conversion did not present every expected dialog");
            await Task.Delay(500, token);
        }
        cdp.ExpectedDialogs.Enqueue(("MARIA conversion mode:", true, "320A"));
        cdp.ExpectedDialogs.Enqueue(("MARIA advanced conversion:", false, ""));
        await Click(cdp, "▦ Make Atari graphics", token);
        await DialogsConsumed();
        if (Directory.GetFiles(project, "acceptance-conversion*.maria.json").Length != 0) throw new InvalidDataException("Advanced-options cancellation wrote an asset");
        cdp.ExpectedDialogs.Enqueue(("MARIA conversion mode:", true, "320A"));
        cdp.ExpectedDialogs.Enqueue(("MARIA advanced conversion:", true, "20, 1.2, FloydSteinberg, approximate"));
        cdp.ExpectedDialogs.Enqueue(("Brightness: 20; contrast: 1.2; dithering: FloydSteinberg (byte-constrained); palette: approximate nearest-Atari histogram. Convert PNG to MARIA 320A?", false, ""));
        await Click(cdp, "▦ Make Atari graphics", token);
        await DialogsConsumed();
        if (Directory.GetFiles(project, "acceptance-conversion*.maria.json").Length != 0) throw new InvalidDataException("Final conversion cancellation wrote an asset");
        cdp.ExpectedDialogs.Enqueue(("MARIA conversion mode:", true, "320A"));
        cdp.ExpectedDialogs.Enqueue(("MARIA advanced conversion:", true, "20, 1.2, FloydSteinberg, approximate"));
        cdp.ExpectedDialogs.Enqueue(("Brightness: 20; contrast: 1.2; dithering: FloydSteinberg (byte-constrained); palette: approximate nearest-Atari histogram. Convert PNG to MARIA 320A?", true, ""));
        await Click(cdp, "▦ Make Atari graphics", token);
        await DialogsConsumed();
        string[] assets = [];
        for (int attempt = 0; attempt < 60; attempt++)
        {
            assets = Directory.GetFiles(project, "acceptance-conversion*.maria.json");
            if (assets.Length != 0) break;
            await Task.Delay(250, token);
        }
        if (assets.Length != 1 || !(await File.ReadAllBytesAsync(path, token)).SequenceEqual(original)) throw new InvalidDataException("PNG conversion missing, duplicated or changed original image");
        using var asset = JsonDocument.Parse(await File.ReadAllTextAsync(assets[0], token));
        if (asset.RootElement.GetProperty("Mode").GetString() != "320A" || asset.RootElement.GetProperty("Tiles").GetArrayLength() != 1 || Convert.FromBase64String(asset.RootElement.GetProperty("Tiles")[0].GetString()!).Length != 8)
            throw new InvalidDataException("Converted asset mode/geometry differs from confirmed choices");
        await Wait(cdp, "converted MARIA editor opened", "[...document.querySelectorAll('span')].some(s=>s.getClientRects().length>0&&s.textContent.includes('acceptance-conversion')&&s.textContent.endsWith('· 320A'))", token);
        await Screenshot(cdp, screenshots, "studio-conversion-verified.png", token);
        Console.WriteLine("Browser advanced PNG conversion: options/final cancellation wrote nothing; confirmed 320A brightness/contrast/dither/palette asset opened; original PNG unchanged=True");
    }

    internal static void ValidateFiles(string project, string assetPath, string reportPath)
    {
        string Confined(string relative)
        {
            string full = Path.GetFullPath(Path.Combine(project, relative));
            if (!full.StartsWith(Path.GetFullPath(project) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Export path outside isolated project");
            return full;
        }
        using var asset = JsonDocument.Parse(File.ReadAllText(Confined(assetPath)));
        var json = asset.RootElement;
        if (json.GetProperty("version").GetInt32() != 2 || json.GetProperty("Mode").GetString() != "160A" || json.GetProperty("Columns").GetInt32() != 1 || json.GetProperty("Tiles").GetArrayLength() != 1 ||
            !Convert.FromBase64String(json.GetProperty("Tiles")[0].GetString()!).SequenceEqual(Tile) || json.GetProperty("Palettes").GetArrayLength() != 8)
            throw new InvalidDataException("Exported asset did not preserve controlled captured graphics/palettes");
        foreach (var palette in json.GetProperty("Palettes").EnumerateArray())
            if (!Convert.FromBase64String(palette.GetString()!).SequenceEqual(new byte[] { 0, 0x36, 0x86, 0xCE })) throw new InvalidDataException("Captured palette latches differ");
        string report = File.ReadAllText(Confined(reportPath));
        foreach (string text in new[] { "Snapshot-derived", "Best effort", "Exported 1 assets / 8 graphics bytes", "expanded to direct graphics", assetPath })
            if (!report.Contains(text, StringComparison.Ordinal)) throw new InvalidDataException("Snapshot report missing: " + text);
    }

    static async Task<JsonElement> Evaluate(BrowserProtocol cdp, string expression, CancellationToken token)
    {
        var response = await cdp.Call("Runtime.evaluate", new { expression, returnByValue = true }, token);
        return response.GetProperty("result").TryGetProperty("value", out var value) ? value.Clone() : default;
    }

    static async Task Wait(BrowserProtocol cdp, string stage, string expression, CancellationToken token, int attempts = 60)
    {
        for (int i = 0; i < attempts; i++)
        {
            if ((await Evaluate(cdp, expression, token)).ValueKind == JsonValueKind.True) return;
            if (cdp.BrowserErrors.Count > 0) throw new InvalidOperationException(stage + ": browser error " + string.Join("\n", cdp.BrowserErrors));
            await Task.Delay(500, token);
        }
        var body = await Evaluate(cdp, "document.body.innerText", token);
        throw new TimeoutException($"Timed out waiting for {stage} ({attempts / 2}s). Page: {body}");
    }

    static Task Click(BrowserProtocol cdp, string text, CancellationToken token, bool exact = true) => Wait(cdp, "click " + text,
        $"(()=>{{const b=[...document.querySelectorAll('button')].find(b=>b.getClientRects().length>0&&!b.disabled&&{(exact ? "b.textContent.trim()===" + JsonSerializer.Serialize(text) : "b.textContent.includes(" + JsonSerializer.Serialize(text) + ")")});if(!b)return false;b.click();return true;}})()", token);

    static async Task Screenshot(BrowserProtocol cdp, string folder, string name, CancellationToken token)
    {
        var shot = await cdp.Call("Page.captureScreenshot", new { format = "png" }, token);
        await File.WriteAllBytesAsync(Path.Combine(folder, name), Convert.FromBase64String(shot.GetProperty("data").GetString()!), token);
    }
}
