using Bunit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using ThingVCS7800.WebStudio;
using ThingVCS7800.WebStudio.Components.Pages;

namespace ThingVCS7800.Web.Tests;

public sealed class EditorInitializationTests
{
    [Theory]
    [InlineData("main.asm", false, false)]
    [InlineData("entry.s", true, false)]
    [InlineData("entry.src", true, true)]
    public async Task SourceOpenedDuringInitializationIsReplayed(string path, bool startup, bool custom)
    {
        string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "test"));
        File.WriteAllText(Path.Combine(root, "test", path), "; pending source");
        if (startup) File.WriteAllText(Path.Combine(root, "test", Project.ManifestName), System.Text.Json.JsonSerializer.Serialize(new
        {
            target = "Atari7800", source = path, output = "game.a78",
            editor = new { startupFile = path, sourceExtensions = custom ? new[] { ".src" } : new[] { ".asm", ".s", ".a65" } }
        }));
        try
        {
            using var context = new BunitContext();
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Studio:ProjectsFolder"] = root }).Build();
            context.Services.AddSingleton(new ProjectStore(config));
            context.Services.AddSingleton<WebComputerSite>();
            context.Services.AddSingleton<CaptureWriter>();
            context.Services.AddSingleton<ImageImporter>();
            context.Services.AddSingleton<ProjectCompiler>();
            context.Services.AddSingleton(new ThingVCS7800.WebStudio.Assistant.AssistantSettings(config));
            context.Services.AddSingleton<ThingVCS7800.WebStudio.Graphics.MariaImageConverter>();
            context.Services.AddSingleton<ThingVCS7800.WebStudio.Graphics.MariaPreviewBuilder>();
            var runtime = new DelayedRuntime();
            context.Services.AddSingleton<IJSRuntime>(runtime);
            var cut = context.Render<ProjectPage>(p => p.Add(x => x.Name, "test"));
            if (!startup)
            {
                var entry = cut.FindComponents<FileTreeEntry>().First(c => c.Instance.Entry.Name == path);
                await cut.InvokeAsync(() => entry.Instance.OnOpen.InvokeAsync(entry.Instance.Entry));
            }
            var editor = new RecordingEditor();
            Assert.Empty(editor.Opened);
            runtime.Ready.SetResult(editor);
            cut.WaitForAssertion(() => Assert.Contains(editor.Opened, call => call.Path == path && call.Text == "; pending source"), TimeSpan.FromSeconds(10));
        }
        finally { Directory.Delete(root, true); }
    }

    sealed class DelayedRuntime : IJSRuntime
    {
        public TaskCompletionSource<IJSObjectReference> Ready { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => InvokeAsync<TValue>(identifier, CancellationToken.None, args);
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
            ValueTask.FromResult(identifier == "import" ? (TValue)(object)new DelayedModule(Ready) : default!);
    }
    sealed class DelayedModule(TaskCompletionSource<IJSObjectReference> ready) : IJSObjectReference
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => InvokeAsync<TValue>(identifier, CancellationToken.None, args);
        public async ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
            identifier == "create" ? (TValue)(object)await ready.Task.WaitAsync(cancellationToken) : default!;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    sealed class RecordingEditor : IJSObjectReference
    {
        public List<(string Path, string Text)> Opened { get; } = [];
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => InvokeAsync<TValue>(identifier, CancellationToken.None, args);
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            if (identifier == "open") Opened.Add(((string)args![0]!, (string)args[1]!));
            return ValueTask.FromResult(default(TValue)!);
        }
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
