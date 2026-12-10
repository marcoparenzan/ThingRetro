using System.ComponentModel;
using Microsoft.Extensions.AI;
using RalfAI.Contexts;
using ThingMOS.Asm;

namespace ThingVCS7800.WebStudio.Assistant;

public sealed class AtariAgentContext(Project project, IStudioHost host, IChatClient vision) : IAgentContext
{
    public string Name => "thingvcs7800";
    public string Description => "Atari 7800 project files, 6502 assembly, bounded builds and runs";
    public string BuildSystemPrompt(string targetFolder) => $"""
        You are RalfAI in ThingVCS7800 Studio, working on project {project.Name}. Answer in the user's language.
        All paths are relative to the project. Read _structure.md when it exists and keep it updated.
        Machine: SALLY 6502, RIOT, MARIA. No C64 BASIC, KERNAL, VIC-II, SID, drives or cassette commands.
        MARIA background is $20, palette colors $21-$3F excluding control registers; DPPH $2C, DPPL $30, CTRL $3C.
        The current project compiler creates linear 16 KiB A78 starting at $C000, reset label 'reset'.
        thingvcs7800.json has target Atari7800, source and output. Only bounded .include text imports within the
        project are supported. Do not use assembly loops, binary imports or external files.
        .maria.json holds 160A tiles of eight bytes, four 2-bit pixels per byte, MSB first; Colors is four Atari bytes.
        Generated .inc uses tile_000 etc. Palette, DLL and display lists must be configured by the program.
        Palette and timing are functional approximations, not hardware-certified. Never claim an untested build ran.
        Read before editing. Do not edit ROMs or .ralfai internal files. Respect unsaved editor changes.
        After changes, build, inspect errors, fix and rebuild. Run only after a successful build when requested.
        Do not change Studio layout, colors, panel positions or reinterpret the Thing64 design.
        """;
    public IEnumerable<AITool> GetTools(string targetFolder) =>
    [
        AIFunctionFactory.Create(ListFiles, "Files_List"), AIFunctionFactory.Create(ReadFile, "Files_Read"),
        AIFunctionFactory.Create(WriteFile, "Files_Write"), AIFunctionFactory.Create(Build, "Project_Build"),
        AIFunctionFactory.Create(Run, "Project_Run"), AIFunctionFactory.Create(Instruction, "Asm_Instruction"),
        AIFunctionFactory.Create(LookAtImage, "Image_Look")
    ];
    [Description("Lists project files.")]
    public string ListFiles()
    {
        var lines = new List<string>();
        void Visit(ProjectEntry entry) { foreach (var child in entry.Children) { if (child.IsFolder) Visit(child); else lines.Add(child.Path); } }
        Visit(project.Tree()); return string.Join("\n", lines);
    }
    [Description("Reads a text file within the project, at most 64 KiB.")]
    public string ReadFile(string path)
    {
        var full = project.FullPath(path);
        if (new FileInfo(full).Length > 65536) throw new InvalidDataException("Text file exceeds 64 KiB");
        return project.ReadText(path);
    }
    [Description("Writes a text file within the project unless it has unsaved editor changes.")]
    public async Task<string> WriteFile(string path, string content)
    {
        string full = project.FullPath(path);
        string relative = project.RelativePath(full);
        if (relative.StartsWith(".ralfai/", StringComparison.OrdinalIgnoreCase) || !new[] { ".asm", ".inc", ".json", ".md", ".txt" }.Contains(Path.GetExtension(full).ToLowerInvariant()))
            throw new InvalidDataException("Only project text sources may be written");
        if (content.Length > 65536) throw new InvalidDataException("Content exceeds 64 KiB");
        if (await host.HasUnsavedChangesAsync(relative)) return "Refused: save or discard unsaved changes first.";
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        await File.WriteAllTextAsync(full, content);
        await host.FilesChangedAsync([relative]); return "Written " + relative;
    }
    [Description("Builds the project's manifest and reports errors.")]
    public async Task<string> Build()
    {
        if (await host.HasUnsavedChangesAsync("")) return "Build refused: unsaved editor changes.";
        var report = project.Build(null); await host.FilesChangedAsync([]);
        return (report.Succeeded ? "Build succeeded\n" : "Build failed\n") + string.Join("\n", report.Messages.Select(m => m.Text));
    }
    [Description("Builds then runs the cartridge in the Studio Computer.")]
    public async Task<string> Run()
    {
        if (await host.HasUnsavedChangesAsync("")) return "Run refused: unsaved editor changes.";
        var report = project.Build(null); await host.FilesChangedAsync([]);
        if (!report.Succeeded || report.Run is null) return "Build failed: " + string.Join("\n", report.Messages.Select(m => m.Text));
        await host.RunAsync(report.Run); return "Running " + report.Run;
    }
    [Description("Describes a project image with the configured vision model.")]
    public async Task<string> LookAtImage(string path, string question)
    {
        string type = Path.GetExtension(path).ToLowerInvariant() switch { ".png" => "image/png", ".jpg" or ".jpeg" => "image/jpeg", ".gif" => "image/gif", ".webp" => "image/webp", _ => throw new NotSupportedException("Not a supported image") };
        byte[] data = project.ReadBytes(path); if (data.Length > 2_000_000) throw new InvalidDataException("Vision image exceeds 2 MB");
        var response = await vision.GetResponseAsync([new ChatMessage(ChatRole.User, [new TextContent(question), new DataContent(data, type)])]);
        return response.Text;
    }
    [Description("Describes a 6502 instruction.")]
    public static string Instruction(string mnemonic) => InstructionSet.Describe(mnemonic) ?? "Unknown 6502 instruction";
}
