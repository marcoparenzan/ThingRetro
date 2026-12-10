using Bunit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ThingVCS7800.WebStudio;
using ThingVCS7800.WebStudio.Assistant;
using ThingVCS7800.WebStudio.Components.Pages;
using ThingVCS7800.WebStudio.Graphics;

namespace ThingVCS7800.Web.Tests;

public sealed class CaptureAssetTests
{
    [Theory]
    [InlineData("160A")]
    [InlineData("160B")]
    [InlineData("320A")]
    [InlineData("320B")]
    [InlineData("320C")]
    [InlineData("320D")]
    public void SavesUniqueAssetsThroughExistingConverterWithoutChangingPng(string mode)
    {
        string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "captures"));
        try
        {
            var project = new Project("test", root);
            byte[] png = Png.Write(new RgbImage(8, 8, Enumerable.Repeat(0xff123456u, 64).ToArray()));
            File.WriteAllBytes(project.FullPath("captures/test.png"), png);
            var converter = new MariaImageConverter();
            var expected = converter.Convert(Png.Read(png), mode);
            var first = CaptureAssetWriter.Save(project, "captures/test.png", mode, converter);
            byte[] originalAsset = project.ReadBytes(first.Path);
            var second = CaptureAssetWriter.Save(project, "captures/test.png", mode, converter);
            Assert.NotEqual(first.Path, second.Path);
            Assert.StartsWith("captures/test", second.Path);
            Assert.Equal(expected.Tiles.Json(), project.ReadText(second.Path));
            Assert.Equal(expected.ChangedPairs, second.Result.ChangedPairs);
            Assert.Equal(originalAsset, project.ReadBytes(first.Path));
            Assert.Equal(png, project.ReadBytes("captures/test.png"));
        }
        finally { Directory.Delete(root, true); }
    }

    [Theory]
    [InlineData(320, 242)] // Actual monitor capture: no implicit cropping.
    [InlineData(320, 240)] // Tile count exceeds the standard 256 limit.
    [InlineData(7, 8)]
    public void RejectsStandardDimensionAndTileLimitsWithoutOutput(int width, int height)
    {
        string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var project = new Project("test", root);
            byte[] png = Png.Write(new RgbImage(width, height));
            File.WriteAllBytes(project.FullPath("test.png"), png);
            Assert.Throws<InvalidDataException>(() => CaptureAssetWriter.Save(project, "test.png", "160A", new MariaImageConverter()));
            Assert.Equal(png, project.ReadBytes("test.png"));
            Assert.Single(Directory.GetFiles(root));
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public async Task PanelActionPassesSavedPathAndHonorsBusy()
    {
        using var context = new BunitContext();
        string? requested = null;
        var cut = context.Render<CapturePanel>(p => p.Add(x => x.Visible, true).Add(x => x.OnMakeGraphics, path => requested = path));
        await cut.InvokeAsync(() => cut.Instance.Add(new ScreenCapture("test.png", "captures/test.png", "data:image/png;base64,", 320, 242)));
        cut.Find("button[title^='Convert saved PNG']").Click();
        Assert.Equal("captures/test.png", requested);
        cut.Render(p => p.Add(x => x.Busy, true));
        Assert.True(cut.Find("button[title^='Convert saved PNG']").HasAttribute("disabled"));
        Assert.Contains("w-[27rem]", cut.Find("aside").ClassName);
        Assert.Contains("h-[75px] w-[120px]", cut.Find("img").ClassName);
    }

    [Theory]
    [InlineData(null, false, false, 8, 8)]
    [InlineData("320A", false, false, 8, 8)]
    [InlineData("320A", true, true, 8, 8)]
    [InlineData("320A", true, true, 320, 242)]
    [InlineData("160A", true, true, 320, 242)]
    [InlineData("160B", true, true, 320, 242)]
    [InlineData("320B", true, true, 320, 242)]
    [InlineData("320C", true, true, 320, 242)]
    [InlineData("320D", true, true, 320, 242)]
    [InlineData("160A", false, false, 320, 242)]
    [InlineData("160B", false, false, 320, 242)]
    [InlineData("320A", false, false, 320, 242)]
    [InlineData("320B", false, false, 320, 242)]
    [InlineData("320C", false, false, 320, 242)]
    [InlineData("320D", false, false, 320, 242)]
    public async Task DirectCaptureActionUsesModeAndConfirmationBeforeSaving(string? mode, bool confirm, bool creates, int width, int height)
    {
        string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        string folder = Path.Combine(root, "test");
        Directory.CreateDirectory(Path.Combine(folder, "captures"));
        byte[] png = Png.Write(new RgbImage(width, height));
        File.WriteAllBytes(Path.Combine(folder, "captures/test.png"), png);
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
            editor.Setup<MariaConversionOptions?>("chooseConversionOptions", _ => true).SetResult(new());
            editor.Setup<bool>("confirmConversion", _ => true).SetResult(confirm);
            var cut = context.Render<ProjectPage>(p => p.Add(x => x.Name, "test"));
            var panel = cut.FindComponent<CapturePanel>();
            await cut.InvokeAsync(() => panel.Instance.Add(new ScreenCapture("test.png", "captures/test.png", "data:image/png;base64," + Convert.ToBase64String(png), width, height)));
            await cut.InvokeAsync(() => panel.Instance.OnMakeGraphics.InvokeAsync("captures/test.png"));
            Assert.Single(editor.Invocations["chooseConversionMode"]);
            if (mode is null) Assert.Empty(editor.Invocations["confirmConversion"]);
            else
            {
                var confirmation = Assert.Single(editor.Invocations["confirmConversion"]);
                Assert.Equal(mode, confirmation.Arguments[0]);
                string details = Assert.IsType<string>(confirmation.Arguments[1]);
                var plan = CaptureImageFit.Plan(width, height, mode);
                Assert.Contains($"Original PNG: {width}×{height}", details);
                Assert.Contains($"Target: {plan.Width}×{plan.Height}", details);
                if (plan.Resized) { Assert.Contains("Opt in", details); Assert.Contains("lossy nearest-neighbor", details); }
            }
            string stem = "captures/test" + (mode == "160A" ? "" : "." + mode?.ToLowerInvariant());
            Assert.Equal(creates, File.Exists(Path.Combine(folder, stem + ".maria.json")));
            Assert.Equal(png, File.ReadAllBytes(Path.Combine(folder, "captures/test.png")));
            if (creates)
            {
                Assert.Single(cut.FindComponents<MariaTileEditor>());
                await cut.InvokeAsync(() => panel.Instance.OnMakeGraphics.InvokeAsync("captures/test.png"));
                Assert.True(File.Exists(Path.Combine(folder, stem + "-1.maria.json")));
            }
            else Assert.Empty(Directory.GetFiles(folder, "*.maria.json", SearchOption.AllDirectories));
            if (creates && height == 242) Assert.Contains("without cropping", cut.Markup);
        }
        finally { Directory.Delete(root, true); }
    }
}
