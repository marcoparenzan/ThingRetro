namespace ThingVCS7800.WebStudio.Assistant;

public interface IStudioHost
{
    Task RunAsync(string path);
    Task FilesChangedAsync(IReadOnlyCollection<string> paths);
    Task<bool> HasUnsavedChangesAsync(string path);
}

public sealed class AssistantSettings(IConfiguration configuration)
{
    public string ConfigPath { get; } = configuration["Assistant:ConfigPath"] ?? "";
    public string ContextKey { get; } = configuration["Assistant:ContextKey"] ?? "thingvcs7800";
#if RALFAI_ASSISTANT
    public bool EnabledInBuild => true;
#else
    public bool EnabledInBuild => false;
#endif
    public bool Available => EnabledInBuild && File.Exists(ConfigPath);
}
