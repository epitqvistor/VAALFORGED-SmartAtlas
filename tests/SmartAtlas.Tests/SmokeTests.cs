using System.Text.Json;
using Xunit;

namespace SmartAtlas.Tests;

public class SmokeTests
{
    [Fact]
    public void Manifest_IdMatchesFolder()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(RepoPaths.Mod("mod.json")));
        Assert.Equal("smartatlas", doc.RootElement.GetProperty("id").GetString());
        Assert.False(doc.RootElement.GetProperty("nativeClient").GetProperty("rawAccess").GetBoolean());
    }
}
