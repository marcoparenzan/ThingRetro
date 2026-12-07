using System.Buffers.Binary;
using System.Diagnostics;
using System.Text;
using ThingMOS.Asm;
using ThingVCS7800.WebStudio;

try
{
    if (args.Length < 2) { Help(); return 2; }
    string file = Path.GetFullPath(args[1]);
    switch (args[0].ToLowerInvariant())
    {
        case "new":
            if (Directory.Exists(file) || File.Exists(file)) throw new IOException("Destination already exists");
            var files = Templates.Create(Path.GetFileName(file), args.Length > 2 ? args[2] : "Empty", args.Length > 3 ? args[3] : "160A");
            Directory.CreateDirectory(file);
            foreach (var entry in files) File.WriteAllText(Path.Combine(file, entry.Key), entry.Value);
            Console.WriteLine(file);
            return 0;
        case "build":
            if (Path.GetFileName(file) != Project.ManifestName) throw new ArgumentException("Build expects thingvcs7800.json");
            var project = new Project(new DirectoryInfo(Path.GetDirectoryName(file)!).Name, Path.GetDirectoryName(file)!);
            var result = new ProjectCompiler().Build(project, null);
            foreach (var message in result.Messages) Console.WriteLine($"{(message.IsError ? "error" : "info")}: {message.Text}");
            return result.Succeeded ? 0 : 1;
        case "asm":
            var assembled = Assembler.Assemble(File.ReadAllText(file));
            string output = args.Length > 2 ? Path.GetFullPath(args[2]) : Path.ChangeExtension(file, ".bin");
            if (output == file) throw new ArgumentException("Output must differ from input");
            File.WriteAllBytes(output, assembled.Bytes);
            File.WriteAllLines(Path.ChangeExtension(output, ".labels"), assembled.Symbols.OrderBy(s => s.Key).Select(s => $"al C:{s.Value:X4} .{s.Key}"));
            Console.WriteLine($"{output}: {assembled.Bytes.Length} bytes at ${assembled.Origin:X4}");
            return 0;
        case "samples":
            bool succeeded = true;
            foreach (var sample in SampleProjects.Read(file))
            {
                var built = new ProjectCompiler().Build(sample, null);
                Console.WriteLine(sample.Name + ": " + (built.Succeeded ? "built" : "failed"));
                foreach (var message in built.Messages.Where(m => m.IsError)) Console.Error.WriteLine(message.Text);
                succeeded &= built.Succeeded;
            }
            return succeeded ? 0 : 1;
        case "inspect":
            byte[] bytes = File.ReadAllBytes(file);
            if (bytes.Length < 128 || !bytes.AsSpan(1, 9).SequenceEqual("ATARI7800"u8)) throw new InvalidDataException("Not an A78 cartridge");
            uint capacity = BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(49, 4));
            if (capacity != bytes.Length - 128) throw new InvalidDataException("A78 declared length disagrees with file");
            Console.WriteLine($"Title: {Encoding.ASCII.GetString(bytes,17,32).TrimEnd('\0',' ')}\nROM bytes: {capacity}\nMapper flags: ${BinaryPrimitives.ReadUInt16BigEndian(bytes.AsSpan(53,2)):X4}");
            return 0;
        case "run":
            if (!File.Exists(file)) throw new FileNotFoundException("Cartridge not found", file);
            string? computer = Environment.GetEnvironmentVariable("THINGVCS7800_COMPUTER");
            if (string.IsNullOrEmpty(computer) || !File.Exists(computer)) throw new InvalidOperationException("Set THINGVCS7800_COMPUTER to the desktop Computer executable.");
            var start = new ProcessStartInfo(computer) { UseShellExecute = false };
            start.ArgumentList.Add(file);
            Process.Start(start)?.Dispose();
            return 0;
        default: Help(); return 2;
    }
}
catch (Exception error) when (error is IOException or ArgumentException or InvalidOperationException or UnauthorizedAccessException)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}

static void Help() => Console.WriteLine("thingvcs7800 new <folder> [Empty|Display|SuperGame] [160A|160B|320A|320B|320C|320D] | build <thingvcs7800.json> | samples <samples.json> | asm <source.asm> [output.bin] | inspect <file.a78> | run <file.a78>");
