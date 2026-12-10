namespace ThingVCS7800.WebStudio;

public static class VerifiedRomWriter
{
    public static void Write(string destination,byte[] image,RomDiagnostics diagnostics)
    {
        if(!diagnostics.LayoutMatches || !diagnostics.MatchesFile(image))throw new InvalidDataException("ROM image does not match its diagnostics");
        string directory=Path.GetDirectoryName(destination) ?? throw new InvalidDataException("Output directory is required");
        if(!Directory.Exists(directory))throw new DirectoryNotFoundException(directory);
        string temporary=Path.Combine(directory,".build-"+Guid.NewGuid().ToString("N"));
        try
        {
            File.WriteAllBytes(temporary,image);
            if(!diagnostics.MatchesFile(File.ReadAllBytes(temporary)))throw new InvalidDataException("Written ROM differs from build image");
            File.Move(temporary,destination,overwrite:true);
        }
        finally{File.Delete(temporary);}
    }
}
