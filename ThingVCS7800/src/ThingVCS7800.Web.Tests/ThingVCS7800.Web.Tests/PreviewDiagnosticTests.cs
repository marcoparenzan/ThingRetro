using ThingVCS7800.WebStudio;
using ThingVCS7800.WebStudio.Graphics;

namespace ThingVCS7800.Web.Tests;

public class PreviewDiagnosticTests
{
    [Theory]
    [InlineData("160A",false)]
    [InlineData("320A",true)]
    public void PreviewIncludesVerifiedSectionsAndOccupancy(string mode,bool map)
    {
        var tiles=new MariaTileSet{Mode=mode};
        if(map){tiles.Columns=2;tiles.Cells=[new(0,0),new(0,1)];tiles.EnablePalettes();}
        var result=new MariaPreviewBuilder().BuildWithDiagnostics(tiles,"diagnostic");
        var diagnostic=Assert.IsType<RomDiagnostics>(result.Diagnostics);var usage=Assert.Single(diagnostic.Banks);
        Assert.True(diagnostic.LayoutMatches);Assert.True(diagnostic.MatchesFile(result.Image));Assert.Equal(3,result.Sections.Count);
        Assert.Equal(16384,usage.Used+usage.Reserved+usage.Free);Assert.True(usage.Free>0);Assert.Equal(0,usage.Reserved);
        foreach(var section in result.Sections)Assert.Equal(section.Bytes,result.Image.Skip(128+section.Address-0xc000).Take(section.Bytes.Length));
        Assert.Equal(result.Image,new MariaPreviewBuilder().Build(tiles,"diagnostic"));
    }
    [Fact]
    public void InvalidPreviewWritePreservesPreviousFileAndLeavesNoTemporaryFiles()
    {
        string folder=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);
        try
        {
            string destination=Path.Combine(folder,"preview.a78");
            var result=new MariaPreviewBuilder().BuildWithDiagnostics(new(),"verified");
            VerifiedRomWriter.Write(destination,result.Image,result.Diagnostics!);
            byte[] altered=(byte[])result.Image.Clone();altered[128]^=1;
            Assert.Throws<InvalidDataException>(()=>VerifiedRomWriter.Write(destination,altered,result.Diagnostics!));
            Assert.Equal(result.Image,File.ReadAllBytes(destination));Assert.Empty(Directory.GetFiles(folder,".build-*"));
        }
        finally{Directory.Delete(folder,true);}
    }
}
