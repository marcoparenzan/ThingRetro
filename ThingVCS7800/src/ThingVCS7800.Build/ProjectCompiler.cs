using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ThingMOS.Asm;

namespace ThingVCS7800.WebStudio;

public sealed class ProjectCompiler
{
    sealed record Location(string File, int Line);
    sealed record CodeInput(string Name,string File,int? Bank,int Alignment);
    public BuildReport Build(IProjectFiles project, string? activeFile)
    {
        var map = new List<Location>();
        var bankMaps = new List<Location[]>();
        IReadOnlyList<LinkedSymbol> linkedSymbols = [];
        IReadOnlyList<PlacedSection> placedSections = [];
        RomDiagnostics? diagnostics=null;
        string source = "";
        string output = "game.a78";
        int romSize = 16384;
        string mapperName = "Linear";
        int pokeyAddress = 0;
        string[]? bankSources = null;
        var linkSections = new List<RomSection>();
        var codeInputs=new List<CodeInput>();
        var codeMaps=new Dictionary<string,Location[]>(StringComparer.OrdinalIgnoreCase);
        IReadOnlyList<PlacedSection> codePlacements=[];
        string? temporary = null;
        try
        {
            var settings = EditorSettings.Load(project);
            if (File.Exists(project.FullPath(Project.ManifestName)))
            {
                string manifest = project.ReadText(Project.ManifestName);
                if (manifest.Length > 8192) throw new InvalidDataException("Manifest exceeds 8 KiB");
                ManifestSchema.Validate(manifest);
                using var document = JsonDocument.Parse(manifest);
                var root = document.RootElement;
                if (root.TryGetProperty("pokeyAddress", out var pokey)) pokeyAddress = pokey.GetInt32();
                if (root.TryGetProperty("romSize", out var capacity)) romSize = capacity.GetInt32();
                if (root.TryGetProperty("mapper", out var mapper)) mapperName = mapper.GetString() ?? "Linear";
                if (mapperName is not ("Linear" or "SuperGame" or "SuperGameRam")) throw new InvalidDataException("Unsupported project mapper");
                if (mapperName != "Linear")
                {
                    bankSources = root.GetProperty("banks").EnumerateArray().Select(b => b.GetString() ?? throw new InvalidDataException("Bank source is required")).ToArray();
                    if (bankSources.Length is not (4 or 8)) throw new InvalidDataException("SuperGame requires four or eight bank sources");
                    int capacityBytes = bankSources.Length * 16384;
                    if (root.TryGetProperty("romSize", out _) && romSize != capacityBytes) throw new InvalidDataException("romSize disagrees with bank count");
                    romSize = capacityBytes;
                }
                if (root.GetProperty("target").GetString() != "Atari7800") throw new InvalidDataException("Manifest target must be Atari7800");
                source = root.GetProperty("source").GetString() ?? throw new InvalidDataException("Manifest source is required");
                output = root.GetProperty("output").GetString() ?? throw new InvalidDataException("Manifest output is required");
                if(root.TryGetProperty("codeSections",out var codeItems))
                {
                    if(bankSources is null||codeItems.GetArrayLength()>16)throw new InvalidDataException("Code sections require banked build; maximum 16");
                    foreach(var item in codeItems.EnumerateArray())
                        codeInputs.Add(new(item.GetProperty("name").GetString()!,item.GetProperty("source").GetString()!,item.TryGetProperty("bank",out var bank)?bank.GetInt32():null,item.TryGetProperty("alignment",out var align)?align.GetInt32():1));
                }
                if (root.TryGetProperty("sections", out var sectionItems))
                {
                    if (sectionItems.GetArrayLength() > 32) throw new InvalidDataException("Maximum 32 sections");
                    foreach (var item in sectionItems.EnumerateArray())
                    {
                        string file = item.GetProperty("file").GetString() ?? throw new InvalidDataException("Section file is required");
                        string full = project.FullPath(file);
                        if (!file.EndsWith(".bin",StringComparison.OrdinalIgnoreCase) || new FileInfo(full).Length is < 1 or > 16384) throw new InvalidDataException("Section binary must contain 1–16384 bytes");
                        linkSections.Add(new(item.GetProperty("name").GetString()!,item.GetProperty("bank").GetInt32(),System.IO.File.ReadAllBytes(full),
                            item.TryGetProperty("address",out var address) ? address.GetInt32() : null,
                            item.TryGetProperty("alignment",out var alignment) ? alignment.GetInt32() : 1));
                    }
                }
                if (root.TryGetProperty("graphics", out var graphicsItems))
                {
                    if (graphicsItems.GetArrayLength() > 8) throw new InvalidDataException("Maximum eight graphics assets");
                    foreach (var item in graphicsItems.EnumerateArray())
                    {
                        string asset = item.GetProperty("asset").GetString() ?? throw new InvalidDataException("Graphics asset is required");
                        string name = item.GetProperty("name").GetString() ?? throw new InvalidDataException("Graphics name is required");
                        var tiles = Graphics.MariaTileSet.Parse(project.ReadText(asset));
                        var placement = item.TryGetProperty("placement",out var config) ? config.Deserialize<Graphics.MariaPlacement>() : Graphics.MariaDisplayLayout.DefaultPlacement(tiles,(bankSources?.Length ?? 1)-1);
                        var layout = Graphics.MariaDisplayLayout.Generate(tiles,placement,mapperName == "Linear");
                        linkSections.Add(new(name+"_dll",layout.Dll.Bank,layout.Dll.Bytes,layout.Dll.Address));
                        linkSections.Add(new(name+"_lists",layout.Lists.Bank,layout.Lists.Bytes,layout.Lists.Address));
                        linkSections.Add(new(name+"_graphics",layout.Graphics.Bank,layout.Graphics.Bytes,layout.Graphics.Address));
                    }
                }
            }
            else source = settings.SelectSource(project, activeFile);
            if (!settings.IsSource(source) || !output.EndsWith(".a78", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Expected a recognized source (" + string.Join(", ", settings.SourceExtensions) + ") and .a78 output");
            source = project.RelativePath(project.FullPath(source));
            string destination = project.FullPath(output);
            var flattened = new StringBuilder();
            var stack = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int fileCount = 0;
            void Expand(string path, int depth)
            {
                if (depth > 8 || ++fileCount > 64) throw new InvalidDataException("Include depth/count limit exceeded");
                string full = project.FullPath(path);
                if (!stack.Add(full)) throw new InvalidDataException("Cyclic include: " + path);
                try
                {
                    string text = project.ReadText(path);
                    if (text.Length > 32768) throw new InvalidDataException("Source file exceeds 32 KiB: " + path);
                    string[] lines = text.Replace("\r\n", "\n").Split('\n');
                    for (int i = 0; i < lines.Length; i++)
                    {
                        var include = Regex.Match(lines[i], "^\\s*\\.include\\s+\"([^\"]+)\"\\s*(?:;.*)?$", RegexOptions.IgnoreCase);
                        var binary = Regex.Match(lines[i], "^\\s*\\.incbin\\s+\"([^\"]+)\"\\s*(?:;.*)?$", RegexOptions.IgnoreCase);
                        if (binary.Success)
                        {
                            string name = binary.Groups[1].Value;
                            if (Path.IsPathRooted(name) || !name.EndsWith(".bin", StringComparison.OrdinalIgnoreCase))
                                throw new AssemblerException(path, i + 1, lines[i], "incbin must reference a project .bin file");
                            string binaryPath = project.FullPath(Path.Combine(Path.GetDirectoryName(path) ?? "", name));
                            long length = new FileInfo(binaryPath).Length;
                            if (length is < 1 or > 4096) throw new AssemblerException(path, i + 1, lines[i], "Binary import must contain 1–4096 bytes");
                            byte[] bytes = File.ReadAllBytes(binaryPath);
                            if (bytes.Length != length) throw new InvalidDataException("Binary changed while reading");
                            for (int offset = 0; offset < bytes.Length; offset += 16)
                            {
                                string directive = ".byte " + string.Join(",", bytes.Skip(offset).Take(16).Select(b => $"${b:X2}"));
                                if (flattened.Length + directive.Length + 1 > 32768) throw new InvalidDataException("Expanded source exceeds 32 KiB");
                                flattened.AppendLine(directive); map.Add(new(path, i + 1));
                            }
                        }
                        else if (include.Success)
                        {
                            string name = include.Groups[1].Value;
                            if (Path.IsPathRooted(name) || !(settings.IsSource(name) || name.EndsWith(".inc", StringComparison.OrdinalIgnoreCase)))
                                throw new AssemblerException(path, i + 1, lines[i], "Include must reference a recognized project source or .inc file");
                            string relative = project.RelativePath(project.FullPath(Path.Combine(Path.GetDirectoryName(path) ?? "", name)));
                            Expand(relative, depth + 1);
                        }
                        else
                        {
                            if (flattened.Length + lines[i].Length + 1 > 32768) throw new InvalidDataException("Expanded source exceeds 32 KiB");
                            flattened.AppendLine(lines[i]); map.Add(new(path, i + 1));
                        }
                    }
                }
                finally { stack.Remove(full); }
            }
            var compiler = new ThingVCS7800.Web.CartridgeBuilder();
            byte[] image;
            if (bankSources is null)
            {
                Expand(source, 0);
                var linked = LinearLinker.Link(flattened.ToString(),project.Name,romSize,linkSections,pokeyAddress);
                image=linked.Image; linkedSymbols=linked.Symbols; placedSections=linked.Sections; diagnostics=linked.Diagnostics;
            }
            else
            {
                var banks = new List<string>();
                for (int i = 0; i < bankSources.Length; i++)
                {
                    string bankSource = bankSources[i];
                    if (!settings.IsSource(bankSource)) throw new InvalidDataException("Bank source must have a recognized source extension");
                    flattened.Clear(); map.Clear();
                    Expand(project.RelativePath(project.FullPath(bankSource)), 0);
                    banks.Add(flattened.ToString()); bankMaps.Add(map.ToArray());
                }
                if(codeInputs.Count>0)
                {
                    var modules=new List<CodeSection>();
                    foreach(var input in codeInputs)
                    {
                        if(!settings.IsSource(input.File))throw new InvalidDataException("Code section source must have a recognized source extension");
                        flattened.Clear();map.Clear();Expand(project.RelativePath(project.FullPath(input.File)),0);
                        if(!codeMaps.TryAdd(input.Name,map.ToArray()))throw new InvalidDataException("Duplicate code section name");
                        modules.Add(new(input.Name,flattened.ToString(),input.Bank,input.Alignment));
                    }
                    var plan=CodeSectionPlanner.Prepare(banks,modules,linkSections);
                    banks=plan.Sources.ToList();linkSections=plan.Data.ToList();codePlacements=plan.Code;
                    foreach(var placed in codePlacements)
                    {
                        var input=codeInputs.Single(i=>i.Name==placed.Name);
                        bankMaps[placed.Bank]=[..bankMaps[placed.Bank],new(input.File,1),new(input.File,1),..codeMaps[placed.Name],new(input.File,1)];
                    }
                }
                var linked = BankLinker.Link(banks, project.Name, mapperName == "SuperGameRam",linkSections,pokeyAddress);
                image = linked.Image; linkedSymbols = linked.Symbols; placedSections = linked.Sections; diagnostics=linked.Diagnostics;
            }
            string directory = Path.GetDirectoryName(destination)!;
            if (!Directory.Exists(directory)) throw new DirectoryNotFoundException("Output folder does not exist");
            temporary = Path.Combine(directory, ".build-" + Guid.NewGuid().ToString("N"));
            File.WriteAllBytes(temporary, image);
            if(diagnostics is null || !diagnostics.LayoutMatches || !diagnostics.MatchesFile(File.ReadAllBytes(temporary))) throw new InvalidDataException("Produced cartridge does not match linked layout/hash");
            File.Move(temporary, destination, overwrite: true); temporary = null;
            var messages = new List<BuildMessage> { new($"{output}: {mapperName} {romSize / 1024} KiB cartridge from {source} ({fileCount} source files)") };
            if (pokeyAddress != 0) messages.Add(new("POKEY: $4000–$400F (mirrored through $7FFF), A78 flags $" + CartridgeOptions.Flags(mapperName,romSize,pokeyAddress).ToString("X4") + "; functional core audio, not cycle-exact hardware certification"));
            try
            {
                string labels = Path.ChangeExtension(destination, ".labels");
                File.WriteAllText(labels, SymbolLabels.Format(linkedSymbols));
                messages.Add(new($"Labels: {Path.ChangeExtension(output, ".labels")} (bank-qualified exported symbols)"));
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                messages.Add(new("Warning: ROM built, but labels could not be written: " + error.Message));
            }
            if (bankSources is not null)
            {
                for (int bank = 0; bank < bankSources.Length; bank++) messages.Add(new($"Bank {bank}: {bankSources[bank]}, payload offset ${bank * 16384:X5}, CPU {(bank == bankSources.Length - 1 ? "$C000–$FFFF fixed" : "$8000–$BFFF switchable")}"));

                foreach (var symbol in linkedSymbols) messages.Add(new($"Export {symbol.Name}: bank {symbol.Bank}, CPU ${symbol.Address:X4}"));
                messages.Add(new("Imports resolve addresses only. .farcall generates fixed-bank trampolines: reserve RAM $2400 and initialize it to the selected bank; reserve fixed ROM $F000–$F7FF."));
            }
            foreach(var section in codePlacements)messages.Add(new($"Code {section.Name}: bank {section.Bank}, ${section.Address:X4}–${section.Address+section.Bytes.Length-1:X4}, {section.Bytes.Length} bytes"));
            foreach (var section in placedSections) messages.Add(new($"Section {section.Name}: bank {section.Bank}, ${section.Address:X4}–${section.Address+section.Bytes.Length-1:X4}, {section.Bytes.Length} bytes"));
            if (bankSources is null) foreach (var symbol in linkedSymbols) messages.Add(new($"Export {symbol.Name}: bank 0, CPU ${symbol.Address:X4}"));
            foreach(var warning in diagnostics.Warnings)messages.Add(new("Warning: "+warning));
            foreach(var bank in diagnostics.Banks)messages.Add(new($"Bank {bank.Bank}: {bank.Used} used, {bank.Reserved} reserved, {bank.Free} free bytes"));
            return new(true, messages, output.Replace('\\', '/')) {Diagnostics=diagnostics};
        }
        catch(CodeSectionAssemblyException ex)
        {
            var locations=codeMaps[ex.SectionName];int index=ex.Error.Line-2;
            var location=index>=0&&index<locations.Length?locations[index]:new Location(codeInputs.First(i=>i.Name==ex.SectionName).File,Math.Max(1,ex.Error.Line-1));
            return new(false,[new BuildMessage($"{location.File}({location.Line}), section {ex.SectionName}: {ex.Error.Reason}",true,location.File,location.Line)],null);
        }
        catch (BankAssemblyException ex)
        {
            var locations = bankMaps[ex.Bank];
            Location location = ex.Error.Line > 0 && ex.Error.Line <= locations.Length ? locations[ex.Error.Line - 1] : new(bankSources![ex.Bank], ex.Error.Line);
            return new(false, [new BuildMessage($"{location.File}({location.Line}), bank {ex.Bank}: {ex.Error.Reason}", true, location.File, location.Line)], null);
        }
        catch (AssemblerException ex)
        {
            Location location = ex.SourceName == "source" && ex.Line > 0 && ex.Line <= map.Count ? map[ex.Line - 1] : new(ex.SourceName, ex.Line);
            return new(false, [new BuildMessage($"{location.File}({location.Line}): {ex.Reason}", true, location.File, location.Line)], null);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException or KeyNotFoundException or InvalidOperationException or ArgumentException or FormatException or OverflowException)
        { return new(false, [new BuildMessage(ex.Message, true)], null); }
        finally { if (temporary is not null && File.Exists(temporary)) File.Delete(temporary); }
    }
}
