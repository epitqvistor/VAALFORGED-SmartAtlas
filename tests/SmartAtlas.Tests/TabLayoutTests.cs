using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit;

namespace SmartAtlas.Tests;

/// <summary>Static checks of the tab's .ui file: the game rejects the whole window for one malformed line.</summary>
public class TabLayoutTests
{
    static string Layout(string path)
    {
        byte[] bytes = File.ReadAllBytes(RepoPaths.Mod(Path.Combine("client-assets", path)));
        Assert.True(bytes.Length > 2 && bytes[0] == 0xFF && bytes[1] == 0xFE, "UTF-16LE with BOM");
        return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
    }

    public static TheoryData<string> Paths =>
        new(SmartAtlasProtocol.TabUiFor(null), SmartAtlasProtocol.TabUiFor(1890f), SmartAtlasProtocol.TabUiFor(2330f));

    static string[] Ids(string path) =>
        [.. Layout(path).Split("\r\n").Select(l => l.Trim()).Where(l => l.StartsWith("id = ")).Select(l => l[5..^1])];

    [Fact]
    public void TabUiFor_PicksTheWidestLayoutThatFits()
    {
        Assert.Equal(SmartAtlasProtocol.TabUiPath, SmartAtlasProtocol.TabUiFor(null));
        Assert.Equal(SmartAtlasProtocol.TabUiPath, SmartAtlasProtocol.TabUiFor(1390f));
        Assert.EndsWith("TabCompact.ui", SmartAtlasProtocol.TabUiFor(1890f));
        Assert.EndsWith("TabWide.ui", SmartAtlasProtocol.TabUiFor(2330f));
        string manifest = File.ReadAllText(RepoPaths.Mod("mod.json"));
        foreach (string p in new[] { SmartAtlasProtocol.TabUiFor(null), SmartAtlasProtocol.TabUiFor(1890f), SmartAtlasProtocol.TabUiFor(2330f) })
            Assert.Contains($"\"{p}\"", manifest);
    }

    /// <summary>The code finds controls by id: the newer layouts have every one the first has, but for its headings.</summary>
    [Theory]
    [MemberData(nameof(Paths))]
    public void Layout_HasEveryControlTheCodeLooksFor(string path)
    {
        // The newer layouts page the saved trees and have no details row for a tenth value.
        string[] missing = [.. Ids(SmartAtlasProtocol.TabUiPath).Except(Ids(path)).Except(["sa_title", "sa_subtitle"])
            .Where(id => !Regex.IsMatch(id, "^(saved_[89]|row_9)_"))];
        Assert.Equal([], missing);
    }

    [Theory]
    [MemberData(nameof(Paths))]
    public void Layout_EveryControl_IsInsideItsParent(string path)
    {
        var sizes = new Stack<(float W, float H)>();
        float[] at = [];
        string id = "";
        // Only plain numbers: a const ($w) is the first layout's root, whose children are checked against its value.
        static float[] Pair(string l) => [.. l[(l.IndexOf('=') + 1)..^1].Replace("$w", "1390").Split(',').Select(float.Parse)];
        foreach (string l in Layout(path).Split("\r\n").Select(l => l.Trim()))
        {
            if (l.StartsWith("id = ")) id = l[5..^1];
            else if (l.StartsWith("location = ")) at = Pair(l);
            else if (l.StartsWith("size = "))
            {
                float[] size = Pair(l);
                if (sizes.TryPeek(out var parent))
                    Assert.True(at[0] >= 0 && at[1] >= 0 && at[0] + size[0] <= parent.W && at[1] + size[1] <= parent.H, id);
                sizes.Push((size[0], size[1]));
            }
            else if (l == "end") sizes.Pop();
        }
    }

    [Theory]
    [MemberData(nameof(Paths))]
    public void Layout_EveryPropertyLine_IsOneWellFormedAssignment(string path)
    {
        var property = new Regex(@"^\s*[a-z_]+ = [^"";]*(""[^""]*""[^"";]*)*;$");
        string[] lines = Layout(path).Split("\r\n");
        foreach (string line in lines.Where(l => l.Contains(" = ") && !l.TrimStart().StartsWith("//") && !l.StartsWith("const ")))
            Assert.Matches(property, line);
    }

    [Fact]
    public void Layout_SyntaxCheck_CatchesAnUnclosedQuote()
    {
        var property = new Regex(@"^\s*[a-z_]+ = [^"";]*(""[^""]*""[^"";]*)*;$");
        Assert.DoesNotMatch(property, "		text = \"Copies of your own trees.\"; Load it.\";");
        Assert.Matches(property, "		font = Fonts[ \"TextBox\" ].Normal;");
    }

    [Theory]
    [MemberData(nameof(Paths))]
    public void Layout_BlocksBalance_AndIdsAreUnique(string path)
    {
        string[] lines = Layout(path).Split("\r\n").Select(l => l.Trim()).ToArray();
        Assert.Equal(lines.Count(l => l.StartsWith("begin ")), lines.Count(l => l == "end"));
        string[] ids = [.. lines.Where(l => l.StartsWith("id = ")).Select(l => l[5..^1])];
        Assert.Equal(ids.Length, ids.Distinct().Count());
    }

    /// <summary>The black-red look of All The Commands 2.1: none of the old gold and brown values is left.</summary>
    [Theory]
    [MemberData(nameof(Paths))]
    public void Layout_HasNoOldColours(string path)
    {
        string text = Layout(path);
        foreach (string old in new[] { "226, 190, 126", "124, 98, 64", "136, 110, 76", "110, 58, 28", "96, 46, 22", "52, 45, 40",
                     "104, 86, 62", "206, 190, 160", "210, 176, 116", "186, 160, 116", "30, 26, 24", "34, 31, 30" })
            Assert.DoesNotContain(old, text);
    }

    /// <summary>The status sits on a green or red bar after a result (SmartAtlasTab shows one of them).</summary>
    [Theory]
    [MemberData(nameof(Paths))]
    public void Layout_HasTheStatusBars(string path)
    {
        string[] ids = Ids(path);
        Assert.Contains("status_bar_ok", ids);
        Assert.Contains("status_bar_error", ids);
    }

    /// <summary>LECE 1.8.0 refuses a package whose .ui names an image that the mod itself does not ship.</summary>
    [Theory]
    [MemberData(nameof(Paths))]
    public void Layout_UsesOnlyImagesThisModShips(string path)
    {
        HashSet<string> own = [.. Sprites().Select(s => s.GetProperty("name").GetString()!)];
        string[] used = [.. Regex.Matches(Layout(path), "\"(Art/[^\"]+)\"").Select(m => m.Groups[1].Value).Distinct()];
        Assert.Equal([], used.Except(own));
    }

    [Fact]
    public void Sprites_AreThisModsOwn_AndLieOnItsTexture()
    {
        string manifest = File.ReadAllText(RepoPaths.Mod("mod.json"));
        JsonElement[] sprites = Sprites();
        Assert.NotEmpty(sprites);
        Assert.Equal(sprites.Length, sprites.Select(s => s.GetProperty("name").GetString()).Distinct().Count());
        foreach (JsonElement sprite in sprites)
        {
            Assert.StartsWith("Art/2DArt/UIImages/Mods/smartatlas/", sprite.GetProperty("name").GetString());
            string texture = sprite.GetProperty("texture").GetString()!;
            byte[] dds = File.ReadAllBytes(RepoPaths.Mod(Path.Combine("client-assets", texture)));
            int height = BitConverter.ToInt32(dds, 12), width = BitConverter.ToInt32(dds, 16);
            int At(string edge) => sprite.GetProperty(edge).GetInt32();
            Assert.True(0 <= At("x1") && At("x1") <= At("x2") && At("x2") < width, sprite.ToString());
            Assert.True(0 <= At("y1") && At("y1") <= At("y2") && At("y2") < height, sprite.ToString());
            foreach (string file in new[] { texture, texture + ".header" })
            {
                Assert.True(File.Exists(RepoPaths.Mod(Path.Combine("client-assets", file))), file);
                Assert.Contains($"\"{file}\"", manifest[..manifest.IndexOf("\"spritePatches\"", StringComparison.Ordinal)]);
            }
        }
    }

    static JsonElement[] Sprites()
    {
        using JsonDocument manifest = JsonDocument.Parse(File.ReadAllText(RepoPaths.Mod("mod.json")));
        return manifest.RootElement.GetProperty("nativeClient").TryGetProperty("spritePatches", out JsonElement sprites)
            ? [.. sprites.Clone().EnumerateArray()] : [];
    }
}
