using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;
using ThingVCS7800.WebStudio;
using ThingVCS7800.WebStudio.Components;

var builder = WebApplication.CreateBuilder(args);
// Source-hosted Release needs the framework/Razor static-asset providers as well as physical wwwroot.
builder.WebHost.UseStaticWebAssets();
builder.Services.AddRazorComponents().AddInteractiveServerComponents()
    .AddHubOptions(options => options.MaximumReceiveMessageSize = 4 * 1024 * 1024); // Whole source/asset saves, as in Thing64; memory stays in the browser.
builder.Services.AddSingleton<CaptureWriter>();
builder.Services.AddSingleton<ImageImporter>();
builder.Services.AddSingleton<ProjectCompiler>();
builder.Services.AddSingleton<ThingVCS7800.WebStudio.Assistant.AssistantSettings>();
builder.Services.AddSingleton<ThingVCS7800.WebStudio.Graphics.MariaImageConverter>();
builder.Services.AddSingleton<ThingVCS7800.WebStudio.Graphics.MariaPreviewBuilder>();
builder.Services.AddSingleton<ProjectStore>();

// Copied from Thing64: serve the separately published machine from the Studio's own origin.
var computer = new WebComputerSite(Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath,
    builder.Configuration["Studio:ComputerFolder"] ?? @"D:\Dev\BuildArtifacts\ThingVCS7800\web\wwwroot")));
builder.Services.AddSingleton(computer);

var app = builder.Build();
var types = new FileExtensionContentTypeProvider();
types.Mappings[".wasm"] = "application/wasm";
types.Mappings[".dat"] = "application/octet-stream";
if (computer.Available)
{
    var files = new PhysicalFileProvider(computer.Folder);
    app.Lifetime.ApplicationStopped.Register(files.Dispose);
    app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = files, RequestPath = "/computer" });
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = files,
        RequestPath = "/computer",
        ContentTypeProvider = types,
        OnPrepareResponse = context => context.Context.Response.Headers.CacheControl = "no-cache"
    });
}
else
{
    app.Logger.LogWarning("No web computer in {Folder}: publish with dotnet publish ThingVCS7800/src/ThingVCS7800.WebComputer/ThingVCS7800.WebComputer -c Release -o D:\\Dev\\BuildArtifacts\\ThingVCS7800\\web", computer.Folder);
}

// Deliver branding explicitly: source-hosted static asset endpoints must not return an empty SVG response.
app.Use(async (context, next) =>
{
    string? asset = context.Request.Path.Value switch
    {
        "/img/thingvcs7800-logo.svg" => "img/thingvcs7800-logo.svg",
        "/img/thingvcs7800-chip.svg" => "img/thingvcs7800-chip.svg",
        "/js/editor.js" => "js/editor.js",
        "/js/asm6502.js" => "js/asm6502.js",
        "/js/project-create.js" => "js/project-create.js",
        "/js/memory-view.js" => "js/memory-view.js",
        "/js/memory-maria.js" => "js/memory-maria.js",
        "/js/hex-view.js" => "js/hex-view.js",
        "/js/assistant.js" => "js/assistant.js",
        "/js/sprite-editor.js" => "js/sprite-editor.js",
        _ => null
    };
    if (asset is null) { await next(context); return; }
    string path = Path.Combine(app.Environment.WebRootPath, asset);
    context.Response.ContentType = asset.EndsWith(".svg", StringComparison.Ordinal) ? "image/svg+xml; charset=utf-8" : "application/javascript; charset=utf-8";
    context.Response.Headers.CacheControl = "no-cache";
    await context.Response.WriteAsync(await File.ReadAllTextAsync(path, context.RequestAborted), context.RequestAborted);
});
app.UseStaticFiles();
app.UseAntiforgery();
app.MapStaticAssets();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
app.Run();
