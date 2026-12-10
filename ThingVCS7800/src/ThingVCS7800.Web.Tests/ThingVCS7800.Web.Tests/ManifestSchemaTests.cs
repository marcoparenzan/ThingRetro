using ThingVCS7800.WebStudio;

namespace ThingVCS7800.Web.Tests;

public sealed class ManifestSchemaTests
{
    [Theory]
    [InlineData("{}")]
    [InlineData("{\"target\":\"Atari7800\",\"source\":1,\"output\":\"game.a78\"}")]
    [InlineData("{\"target\":\"Atari7800\",\"source\":\"main.asm\",\"output\":\"game.a78\",\"mapper\":\"Unknown\"}")]
    [InlineData("{\"target\":\"Atari7800\",\"source\":\"main.asm\",\"output\":\"game.a78\",\"sections\":[{\"name\":\"data\",\"file\":\"data.bin\",\"bank\":-1}]}")]
    public void RejectsInvalidManifest(string json) => Assert.Throws<InvalidDataException>(() => ManifestSchema.Validate(json));

    [Fact]
    public void AcceptsAllOptionalArrays() => ManifestSchema.Validate("""
        {"target":"Atari7800","source":"fixed.asm","output":"game.a78","mapper":"SuperGame","romSize":65536,
        "banks":["a.asm","b.asm","c.asm","fixed.asm"],
        "sections":[{"name":"data","file":"data.bin","bank":1,"alignment":256}],
        "codeSections":[{"name":"logic","source":"logic.asm"}],
        "graphics":[{"name":"screen","asset":"screen.maria.json","placement":{}}]}
        """);
}
