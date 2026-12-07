using Bunit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ThingVCS7800.WebStudio;
using ThingVCS7800.WebStudio.Assistant;
using ThingVCS7800.WebStudio.Components.Pages;
using ThingVCS7800.WebStudio.Graphics;

namespace ThingVCS7800.Web.Tests;

public sealed class ConversionDialogTests
{
    public static IEnumerable<object[]> Cases => from capture in new[] { false, true }
        from mode in MariaModeCodec.Modes
        from choice in new[] { "advanced", "cancel", "invalid", "decline" }
        select new object[] { capture, mode, choice };

    [Theory, MemberData(nameof(Cases))]
    public async Task ImageAndCaptureShareValidatedChoicesAndNeverWriteOnCancellation(bool capture, string mode, string choice)
    {
        string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        string folder = Path.Combine(root, "test"); Directory.CreateDirectory(folder);
        var image = new RgbImage(16, 8);
        for (int y = 0; y < 8; y++) for (int x = 0; x < 16; x++) image[x, y] = 0xff304050u + (uint)(x * 300 + y * 500);
        byte[] png = Png.Write(image); File.WriteAllBytes(Path.Combine(folder, "test.png"), png);
        var options = choice switch
        {
            "cancel" => null,
            "invalid" => new MariaConversionOptions { Brightness = 256 },
            _ => new MariaConversionOptions { Brightness = 20, Contrast = 1.2, FloydSteinberg = true, ApproximatePalette = true }
        };
        try
        {
            using var context = new BunitContext();
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Studio:ProjectsFolder"] = root }).Build();
            context.Services.AddSingleton(new ProjectStore(config));
            context.Services.AddSingleton<WebComputerSite>(); context.Services.AddSingleton<CaptureWriter>();
            context.Services.AddSingleton<ImageImporter>(); context.Services.AddSingleton<ProjectCompiler>();
            context.Services.AddSingleton<MariaImageConverter>(); context.Services.AddSingleton<MariaPreviewBuilder>();
            context.Services.AddSingleton(new AssistantSettings(config));
            context.JSInterop.Mode = JSRuntimeMode.Loose;
            var module = context.JSInterop.SetupModule("./js/editor.js");
            var editor = module.SetupModule("create", _ => true);
            editor.Setup<string?>("chooseConversionMode", _ => true).SetResult(mode);
            editor.Setup<MariaConversionOptions?>("chooseConversionOptions", _ => true).SetResult(options);
            editor.Setup<bool>("confirmConversion", _ => true).SetResult(choice != "decline");
            var cut = context.Render<ProjectPage>(p => p.Add(x => x.Name, "test"));
            var panel = cut.FindComponent<CapturePanel>();
            if (capture) await cut.InvokeAsync(() => panel.Instance.OnMakeGraphics.InvokeAsync("test.png"));
            else
            {
                await cut.InvokeAsync(() => panel.Instance.OnOpen.InvokeAsync("test.png"));
                await cut.InvokeAsync(() => cut.FindComponent<ImageViewer>().Instance.OnMakeGraphics.InvokeAsync("320A"));
                Assert.Equal("320A", Assert.Single(editor.Invocations["chooseConversionMode"]).Arguments[0]);
            }
            Assert.Single(editor.Invocations["chooseConversionOptions"]);
            if (choice is "cancel" or "invalid") Assert.Empty(editor.Invocations["confirmConversion"]);
            else
            {
                var invocation = Assert.Single(editor.Invocations["confirmConversion"]);
                Assert.Equal(mode, invocation.Arguments[0]);
                Assert.Contains("Brightness: 20; contrast: 1.2", Assert.IsType<string>(invocation.Arguments[1]));
                Assert.Contains("FloydSteinberg", Assert.IsType<string>(invocation.Arguments[1]));
                Assert.Contains("approximate", Assert.IsType<string>(invocation.Arguments[1]));
            }
            string[] assets = Directory.GetFiles(folder, "*.maria.json", SearchOption.AllDirectories);
            if (choice == "advanced")
            {
                string asset = Assert.Single(assets);
                var fitted = capture ? CaptureImageFit.Resize(image, CaptureImageFit.Plan(image.Width, image.Height, mode)) : image;
                var expected = new MariaImageConverter().Convert(fitted, mode, options);
                Assert.Equal(expected.Tiles.Json(), File.ReadAllText(asset));
                string original = File.ReadAllText(asset);
                if (capture) await cut.InvokeAsync(() => panel.Instance.OnMakeGraphics.InvokeAsync("test.png"));
                else
                {
                    await cut.InvokeAsync(() => panel.Instance.OnOpen.InvokeAsync("test.png"));
                    await cut.InvokeAsync(() => cut.FindComponent<ImageViewer>().Instance.OnMakeGraphics.InvokeAsync(mode));
                }
                Assert.Equal(original, File.ReadAllText(asset));
                Assert.Equal(capture ? 2 : 1, Directory.GetFiles(folder, "*.maria.json").Length);
            }
            else Assert.Empty(assets);
            Assert.Equal(png, File.ReadAllBytes(Path.Combine(folder, "test.png")));
        }
        finally { Directory.Delete(root, true); }
    }
}
