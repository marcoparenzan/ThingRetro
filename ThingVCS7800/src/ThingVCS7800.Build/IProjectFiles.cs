namespace ThingVCS7800.WebStudio;

/// <summary>Confined project filesystem used by the build pipeline; no UI or ASP.NET dependency.</summary>
public interface IProjectFiles
{
    string Name { get; }
    string FullPath(string relative);
    string RelativePath(string full);
    string ReadText(string path);
}
