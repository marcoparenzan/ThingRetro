using ThingVCS7800.WebStudio;
using ThingVCS7800.WebStudio.Graphics;

namespace ThingVCS7800.Web.Tests;

public sealed class ImageImporterTests
{
    [Fact]
    public void ImportPreservesPngBytesAndRefusesOverwrite()
    {
        string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "images"));
        try
        {
            var project = new Project("test", root);
            byte[] png = Png.Write(new RgbImage(2, 1, [0xFF123456, 0xFFABCDEF]));
            var importer = new ImageImporter();
            string path = importer.Import(project, "images", "test.png", png);
            Assert.Equal("images/test.png", path);
            Assert.Equal(png, project.ReadBytes(path));
            Assert.Throws<IOException>(() => importer.Import(project, "images", "test.png", png));
            Assert.Equal(png, project.ReadBytes(path));
        }
        finally { Directory.Delete(root, true); }
    }

    [Theory]
    [InlineData("../test.png")]
    [InlineData("test.jpg")]
    public void BadNamesAreRejected(string name) => Assert.Throws<InvalidDataException>(() => new ImageImporter().Import(new Project("test", Path.GetTempPath()), "", name, Png.Write(new RgbImage(1, 1))));

    [Fact]
    public void InvalidImageCreatesNoFile()
    {
        string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            Assert.Throws<InvalidDataException>(() => new ImageImporter().Import(new Project("test", root), "", "test.png", [1, 2, 3]));
            Assert.Empty(Directory.GetFiles(root));
        }
        finally { Directory.Delete(root); }
    }

    [Fact]
    public void ImportCannotEscapeProject()
    {
        var project = new Project("test", Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
        Assert.Throws<UnauthorizedAccessException>(() => new ImageImporter().Import(project, "..", "escape.png", Png.Write(new RgbImage(1, 1))));
    }
}
