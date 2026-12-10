namespace ThingVCS7800.WebStudio;

// Copied from Thing64: location of the separately published computer, not a Server emulation route.
public sealed record WebComputerSite(string Folder = @"D:\Dev\BuildArtifacts\ThingVCS7800\web\wwwroot")
{
    // Re-evaluate for project pages after a publish; middleware still requires a Studio restart.
    public bool Available => File.Exists(Path.Combine(Folder, "index.html"));
}
