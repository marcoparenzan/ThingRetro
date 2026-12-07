using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using ThingVCS7800.WebStudio.Graphics;
namespace ThingVCS7800.WebStudio.Components.Pages;
public partial class ProjectPage
{
    [Parameter] public string Name{get;set;}="";
    Project? project;ProjectEntry? tree;string? error,selected,active,editMode;
    readonly HashSet<string> expanded=[],dirty=[];readonly List<string> tabs=[];
    readonly List<BuildMessage> log=[];
    RomDiagnostics? romDiagnostics;
    bool showRomUsage;
    bool showAssistant=true,showComputer,computerOn,computerWindow,showCaptures,showMemory;
    string computerStatus="",editName="";
    ElementReference editInput;
    IJSObjectReference? module,editor;DotNetObjectReference<ProjectPage>? self;
    string EditLabel=>editMode??"";
    string ComputerUrl=>"computer/?embedded";
    EditorSettings settings = EditorSettings.Default;
    protected override async Task OnParametersSetAsync()
    {
        if (project?.Name == Name) return;
        try
        {
            if (editor is not null) foreach (var tab in tabs) await editor.InvokeVoidAsync("close", tab);
            tabs.Clear(); dirty.Clear(); expanded.Clear(); active = selected = null; error = null;
            project = Store.Open(Name); tree = project.Tree(); settings = project.Editor;
            if (settings.StartupFile is { } startup) await Open(startup);
        }
        catch(Exception ex){error=ex.Message;}
    }
    protected override async Task OnAfterRenderAsync(bool first)
    {
        if(!first||project is null)return;
        try{
            module=await JS.InvokeAsync<IJSObjectReference>("import","./js/editor.js");self=DotNetObjectReference.Create(this);
            editor=await module.InvokeAsync<IJSObjectReference>("create","editor",self,new { mnemonics=ThingMOS.Asm.Assembler.Mnemonics,directives=ThingMOS.Asm.Assembler.Directives,descriptions=ThingMOS.Asm.InstructionSet.Descriptions,hardware=HardwareSymbols.All });
            // A file can be opened while Monaco/CDN loading is pending; replay the active source after initialization.
            if (active is not null && IsMonaco(active)) await editor.InvokeVoidAsync("open", active, project.ReadText(active), settings.Language(active));
        }catch(Exception ex){log.Add(new("Monaco: "+ex.Message,true));StateHasChanged();}
    }
    RenderFragment Entry((ProjectEntry entry,int depth) item)=>builder=>
    {
        builder.OpenComponent<FileTreeEntry>(0);builder.AddAttribute(1,"Entry",item.entry);builder.AddAttribute(2,"Depth",item.depth);
        builder.AddAttribute(3,"Expanded",expanded);builder.AddAttribute(4,"Selected",selected);builder.AddAttribute(5,"Active",active);
        builder.AddAttribute(6,"OnSelect",EventCallback.Factory.Create<ProjectEntry>(this,Select));
        builder.AddAttribute(7,"OnOpen",EventCallback.Factory.Create<ProjectEntry>(this,Activate));builder.CloseComponent();
    };
    void Select(ProjectEntry entry){selected=entry.Path;if(entry.IsFolder){if(!expanded.Add(entry.Path))expanded.Remove(entry.Path);}}
    async Task Activate(ProjectEntry entry){Select(entry);if(!entry.IsFolder)await Open(entry.Path);}
    async Task Open(string path){settings = project!.Editor; if(!tabs.Contains(path))tabs.Add(path);active=path;showComputer=false;
        if(editor is not null&&IsMonaco(path))await editor.InvokeVoidAsync("open",path,project.ReadText(path),settings.Language(path));}
    async Task Show(string path){active=path;showComputer=false;if(editor is not null&&IsMonaco(path))await editor.InvokeVoidAsync("show",path);}
    static string TabName(string path)=>Path.GetFileName(path);
    bool IsBinary(string? path)=>path is not null&&!settings.IsText(path);
    static bool IsGraphics(string? path) => path?.EndsWith(".maria.json", StringComparison.OrdinalIgnoreCase) == true;
    bool IsMonaco(string? path)=>path is not null&&!IsBinary(path)&&!IsGraphics(path);
    readonly Dictionary<string, MariaTileEditor> tileEditors = [];
    readonly Dictionary<string, MariaSpriteEditor> spriteEditors = [];
    static bool IsSprites(string? path) => path?.EndsWith(".sprites.maria.json", StringComparison.OrdinalIgnoreCase) == true;
    async Task CloseTab(string path)
    {
        if (dirty.Contains(path) && (editor is null || !await editor.InvokeAsync<bool>(IsGraphics(path) ? "confirmDiscard" : "confirmClose", path))) return;
        tabs.Remove(path); dirty.Remove(path); tileEditors.Remove(path); spriteEditors.Remove(path);
        if (editor is not null) await editor.InvokeVoidAsync("close", path);
        if (active == path)
        {
            active = tabs.LastOrDefault();
            if (active is not null && !showComputer) await Show(active);
        }
    }
    [JSInvokable] public void Changed(string path, bool changed)
    {
        if (!tabs.Contains(path)) return;
        if (changed) dirty.Add(path); else dirty.Remove(path);
        StateHasChanged();
    }
    [JSInvokable] public async Task Command(string command)
    {
        if (command == "save") { if (active is not null) await SavePath(active); }
        else if (command is "build" or "run") await Build(command == "run");
        StateHasChanged();
    }
    async Task SaveAll()
    {
        if(project is null||editor is null)return;
        foreach (var path in dirty.ToArray()) await SavePath(path);
        Refresh();
    }
    async Task SavePath(string path)
    {
        if (project is null || editor is null || !dirty.Contains(path)) return;
        try
        {
            if (IsGraphics(path))
            {
                if (IsSprites(path) && spriteEditors.TryGetValue(path, out var spriteEditor)) await spriteEditor.Save();
                else if (tileEditors.TryGetValue(path, out var tileEditor)) await tileEditor.Save();
                else throw new IOException("Graphics editor is not available");
                Refresh(); StateHasChanged(); return;
            }
            project.WriteText(path, await editor.InvokeAsync<string>("text", path));
            await editor.InvokeVoidAsync("saved", path);
            dirty.Remove(path);
            Refresh();
            StateHasChanged();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JSException) { log.Add(new("Save: " + ex.Message, true)); }
    }
    async Task Build(bool run)
    {
        if(project is null)return;
        await SaveAll();
        if (dirty.Count > 0) { log.Add(new("Build stopped: unsaved files remain.", true)); return; }
        BuildReport report;
        if (IsGraphics(active))
        {
            try
            {
                string output = active![..^".maria.json".Length] + ".preview.a78";
                var tiles = IsSprites(active)
                    ? Graphics.MariaSpriteSheet.Parse(project.ReadText(active)).TileSet(spriteEditors.TryGetValue(active, out var spriteEditor) ? spriteEditor.Selected : 0)
                    : Graphics.MariaTileSet.Parse(project.ReadText(active));
                var preview=PreviewBuilder.BuildWithDiagnostics(tiles,$"MARIA {tiles.Mode} preview");
                VerifiedRomWriter.Write(project.FullPath(output),preview.Image,preview.Diagnostics!);
                var messages=new List<BuildMessage>{new($"{output}: synthetic NTSC MARIA {tiles.Mode} {(tiles.Cells is null?"tile":"map")} preview, not a game")};
                foreach(var section in preview.Sections)messages.Add(new($"{section.Name}: ${section.Address:X4}–${section.Address+section.Bytes.Length-1:X4}, {section.Bytes.Length} bytes"));
                foreach(var bank in preview.Diagnostics!.Banks)messages.Add(new($"Bank {bank.Bank}: {bank.Used} used, {bank.Reserved} reserved, {bank.Free} free bytes"));
                report = new(true,messages,output){Diagnostics=preview.Diagnostics};
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or System.Text.Json.JsonException)
            { report = new(false, [new BuildMessage(ex.Message, true)], null); }
        }
        else report = Compiler.Build(project, active);
        romDiagnostics=report.Diagnostics;showRomUsage=false;
        log.Clear();log.AddRange(report.Messages);Refresh();
        if (editor is not null)
            foreach (string path in tabs.Where(IsMonaco))
                await editor.InvokeVoidAsync("markers", path, report.Messages.Where(m => m.IsError && m.File == path && m.Line > 0).Select(m => new { message = m.Text, line = m.Line }).ToArray());
        if (run && report.Succeeded && report.Run is not null)
        {
            computerOn = showComputer = true;
            if (!Computer.Available)
            {
                computerStatus = "Publish the WebComputer before running cartridges";
                StateHasChanged();
                return;
            }
            computerStatus = "Running Atari cartridge";
            StateHasChanged();
            if (editor is not null)
                await editor.InvokeVoidAsync("run", report.Run, project.ReadBytes(report.Run));
        }
    }
    void Refresh(){if(project is not null)tree=project.Tree();}
    void StartEdit(string mode){editMode=mode;editName=mode=="rename"?Path.GetFileName(selected)??"":"";}
    bool fileOperationBusy;
    async Task ApplyEdit()
    {
        if (project is null || fileOperationBusy) return;
        fileOperationBusy = true;
        try
        {
            string folder = selected is null ? "" : Directory.Exists(project.FullPath(selected)) ? selected : Path.GetDirectoryName(selected) ?? "";
            if (editMode == "rename")
            {
                if (selected is null) return;
                string old = selected;
                if (dirty.Any(p => ProjectPathChanges.Affects(old, p))) { log.Add(new("Save modified files before renaming this path.", true)); return; }
                string renamed = project.Rename(old, editName);
                for (int i = 0; i < tabs.Count; i++)
                {
                    string path = tabs[i];
                    if (!ProjectPathChanges.Affects(old, path)) continue;
                    string next = ProjectPathChanges.Rename(old, renamed, path);
                    tabs[i] = next;
                    tileEditors.Remove(path); spriteEditors.Remove(path);
                    if (editor is not null && IsMonaco(path))
                    {
                        if (IsMonaco(next)) await editor.InvokeVoidAsync("rename", path, next);
                        else await editor.InvokeVoidAsync("close", path);
                    }
                }
                active = active is null ? null : ProjectPathChanges.Rename(old, renamed, active);
                selected = renamed;
                var folders = expanded.Select(p => ProjectPathChanges.Rename(old, renamed, p)).ToArray();
                expanded.Clear(); foreach (string path in folders) expanded.Add(path);
                if (active is not null && !showComputer) await Open(active);
            }
            else
            {
                string path = editMode == "folder" ? project.CreateFolder(folder, editName) : project.CreateFile(folder, editName);
                if (File.Exists(project.FullPath(path))) await Open(path);
            }
            editMode = null; Refresh();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or JSException) { log.Add(new(ex.Message, true)); Refresh(); }
        finally { fileOperationBusy = false; }
    }
    void EditKey(KeyboardEventArgs e){if(e.Key=="Escape")editMode=null;}
    async Task DeleteSelected()
    {
        if (project is null || selected is null || editor is null || fileOperationBusy) return;
        string root = selected;
        if (dirty.Any(p => ProjectPathChanges.Affects(root, p))) { log.Add(new("Save modified files before deleting this path.", true)); return; }
        fileOperationBusy = true;
        try
        {
            if (!await editor.InvokeAsync<bool>("confirmDelete", root)) return;
            project.Delete(root);
            foreach (string path in tabs.Where(p => ProjectPathChanges.Affects(root, p)).ToArray())
            {
                tabs.Remove(path); dirty.Remove(path); tileEditors.Remove(path); spriteEditors.Remove(path);
                if (IsMonaco(path)) await editor.InvokeVoidAsync("close", path);
            }
            expanded.RemoveWhere(p => ProjectPathChanges.Affects(root, p));
            if (active is not null && ProjectPathChanges.Affects(root, active))
            {
                active = tabs.LastOrDefault();
                if (active is not null && !showComputer) await Show(active);
            }
            selected = null; Refresh();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or JSException) { log.Add(new(ex.Message, true)); Refresh(); }
        finally { fileOperationBusy = false; }
    }
    bool convertingImage;
    Task ConvertCaptureImage(string path) => ConvertImage(path, "160A", true);
    async Task ConvertImage(string path, string mode, bool uniqueCaptureAsset = false)
    {
        if (convertingImage || project is null || editor is null) return;
        convertingImage = true;
        try
        {
            string? chosen = await editor.InvokeAsync<string?>("chooseConversionMode", mode);
            if (chosen is null) return;
            mode = chosen;
            if (!MariaModeCodec.Supported(mode)) throw new InvalidDataException("Select one of the six MARIA modes");
            var options = await editor.InvokeAsync<MariaConversionOptions?>("chooseConversionOptions");
            if (options is null) return;
            options.Validate();
            var prepared = uniqueCaptureAsset ? CaptureAssetWriter.PrepareFit(project, path, mode) : null;
            string settings = FormattableString.Invariant($"Brightness: {options.Brightness}; contrast: {options.Contrast}; dithering: {(options.FloydSteinberg ? "FloydSteinberg (byte-constrained)" : "none")}; palette: {(options.ApproximatePalette ? "approximate nearest-Atari histogram" : "fixed")}. ");
            bool confirmed = await editor.InvokeAsync<bool>("confirmConversion", mode, (prepared?.Dimensions.Confirmation ?? "") + settings);
            if (!confirmed) return;
            var converted = prepared is not null
                ? CaptureAssetWriter.Save(project, prepared, Converter, options)
                : Converter.Save(project, path, mode, options);
            if (prepared is not null) log.Add(new(prepared.Dimensions.Confirmation));
            Refresh(); await Open(converted.Path);
            log.Add(new($"{mode}: {converted.Result.Columns}×{converted.Result.Rows} tiles, {converted.Result.ChangedPairs} {(mode == "160A" ? "pixel pairs" : "pixels")} quantized. PNG unchanged; palette/DLL integration remains manual."));
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException or ArgumentException or JSException)
        { log.Add(new("Convert: " + ex.Message, true)); }
        finally { convertingImage = false; }
    }
    bool imageImportBusy;
    async Task ImportImage(Microsoft.AspNetCore.Components.Forms.InputFileChangeEventArgs args)
    {
        if (project is null || imageImportBusy) return;
        imageImportBusy = true;
        try
        {
            string folder = selected is null ? "" : Directory.Exists(project.FullPath(selected)) ? selected : Path.GetDirectoryName(selected) ?? "";
            using var input = args.File.OpenReadStream(ImageImporter.MaxBytes);
            using var buffer = new MemoryStream();
            await input.CopyToAsync(buffer);
            string path = Images.Import(project, folder, args.File.Name, buffer.ToArray());
            if (folder.Length > 0) expanded.Add(folder.Replace('\\', '/'));
            Refresh();
            await Open(path);
            log.Add(new("Imported PNG: " + path));
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        { log.Add(new("Import: " + ex.Message, true)); }
        finally { imageImportBusy = false; }
    }
    async Task NewImageSet()
    {
        if (project is null) return;
        try
        {
            string path = "tiles-" + Guid.NewGuid().ToString("N")[..8] + ".maria.json";
            project.WriteText(path, new Graphics.MariaTileSet().Json());
            Refresh(); await Open(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { log.Add(new(ex.Message, true)); }
    }
    void Unsupported(string feature)=>log.Add(new(feature+": Atari adapter not yet ported.",true));
    void ShowComputer(){showComputer=computerOn=true;}
    async Task TurnComputerOff()
    {
        computerOn = computerWindow = showComputer = false;
        if (editor is not null) await editor.InvokeVoidAsync("stopComputer");
    }
    [JSInvokable]
    public Task ComputerStatus(string text) => InvokeAsync(() =>
    {
        computerStatus = text;
        StateHasChanged();
    });
    [JSInvokable]
    public Task ComputerWindowClosed() => InvokeAsync(() =>
    {
        computerWindow = false;
        showComputer = computerOn;
        StateHasChanged();
    });
    CapturePanel? capturePanel;
    bool captureBusy;
    async Task CaptureScreen()
    {
        if (captureBusy || editor is null || project is null || !computerOn) return;
        captureBusy = true;
        try
        {
            string png = await editor.InvokeAsync<string>("captureScreen");
            var capture = Captures.Save(project, png);
            capturePanel?.Add(capture);
            showCaptures = true;
            Refresh();
            log.Add(new("Saved " + capture.RelativePath));
        }
        catch (Exception ex) when (ex is JSException or IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        { log.Add(new("Capture: " + ex.Message, true)); }
        finally { captureBusy = false; }
    }
    MemoryViewer? memoryViewer;

    bool snapshotExportBusy;
    IReadOnlyList<string> snapshotFiles = [];
    string snapshotReport = "";
    async Task ExportSnapshotMaria(int lines)
    {
        if (snapshotExportBusy || project is null || lines is < 1 or > 312) return;
        var target = project;
        snapshotExportBusy = true;
        try
        {
            // Import this document's store; preserve editor message origin/source checks unchanged.
            await using var extractor = await JS.InvokeAsync<IJSObjectReference>("import", "./js/snapshot-maria-assets.js");
            var extraction = await extractor.InvokeAsync<SnapshotMariaExtraction>("exportCurrent", lines);
            if (project != target) return;
            var saved = SnapshotMariaAssetWriter.Save(target, extraction);
            snapshotFiles = saved.Assets.Append(saved.ReportPath).ToArray();
            snapshotReport = extraction.Report;
            showCaptures = true;
            showMemory = false;
            Refresh();
            log.Add(new($"Snapshot MARIA: {saved.Assets.Count} assets; report {saved.ReportPath}"));
        }
        catch (Exception ex) when (ex is JSException or IOException or UnauthorizedAccessException or ArgumentException or System.Text.Json.JsonException)
        { log.Add(new("Snapshot MARIA: " + ex.Message, true)); }
        finally { snapshotExportBusy = false; }
    }

    void OpenMemory(){showMemory=true;}
    async Task SnapshotMemory()
    {
        if (editor is null || !computerOn) return;
        try
        {
            int length = await editor.InvokeAsync<int>("snapshotRam");
            if (length != 65536) throw new InvalidDataException("Invalid Computer memory snapshot size");
            memoryViewer?.SnapshotTaken();
        }
        catch (Exception ex) when (ex is JSException or InvalidDataException) { log.Add(new("Memory: " + ex.Message, true)); }
    }
    async Task OpenComputerWindow(){computerWindow=true;computerOn=true;if(editor is not null)await editor.InvokeVoidAsync("ownWindow",ComputerUrl);}
    async Task FocusComputerWindow(){if(editor is not null)await editor.InvokeVoidAsync("focusWindow");}
    async Task GoTo(string path, int line)
    {
        await Open(path);
        if (editor is not null && IsMonaco(path)) await editor.InvokeVoidAsync("goto", path, Math.Max(1, line));
    }
    public async Task<bool> HasUnsavedChangesAsync(string path)
    {
        bool result = false;
        await InvokeAsync(() => result = path.Length == 0 ? dirty.Count > 0 : dirty.Contains(path));
        return result;
    }
    public Task FilesChangedAsync(IReadOnlyCollection<string> paths) => InvokeAsync(async () =>
    {
        Refresh();
        foreach (string path in paths)
        {
            if (dirty.Contains(path)) { log.Add(new("External change conflicts with unsaved file: " + path, true)); continue; }
            if (!tabs.Contains(path) || project is null) continue;
            if (IsSprites(path) && spriteEditors.TryGetValue(path, out var spriteEditor)) spriteEditor.Reload();
        else if (IsGraphics(path) && tileEditors.TryGetValue(path, out var tileEditor)) tileEditor.Reload();
            else if (IsMonaco(path) && editor is not null) await editor.InvokeVoidAsync("reload", path, project.ReadText(path));
        }
        StateHasChanged();
    });
    public Task RunAsync(string path) => InvokeAsync(async () =>
    {
        if (project is null || editor is null || !Computer.Available) throw new InvalidOperationException("Studio Computer unavailable");
        computerOn = showComputer = true;
        computerStatus = "Running " + path;
        StateHasChanged();
        await editor.InvokeVoidAsync("run", path, project.ReadBytes(path));
    });
    public async ValueTask DisposeAsync()
    {
        try{if(editor is not null){await editor.InvokeVoidAsync("dispose");await editor.DisposeAsync();}if(module is not null)await module.DisposeAsync();}catch(JSDisconnectedException){}
        self?.Dispose();
    }
}
