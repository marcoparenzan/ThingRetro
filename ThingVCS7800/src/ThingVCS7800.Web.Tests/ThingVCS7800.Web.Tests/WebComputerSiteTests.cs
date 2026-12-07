using ThingVCS7800.WebStudio;

namespace ThingVCS7800.Web.Tests;

public sealed class WebComputerSiteTests
{
    [Fact]
    public void AvailabilityTracksPublishAndRemoval()
    {
        string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var site = new WebComputerSite(folder);
        Assert.False(site.Available);
        Directory.CreateDirectory(folder);
        try
        {
            Assert.False(site.Available);
            File.WriteAllText(Path.Combine(folder, "index.html"), "<!doctype html>");
            Assert.True(site.Available);
            File.Delete(Path.Combine(folder, "index.html"));
            Assert.False(site.Available);
        }
        finally { Directory.Delete(folder, true); }
    }
}
