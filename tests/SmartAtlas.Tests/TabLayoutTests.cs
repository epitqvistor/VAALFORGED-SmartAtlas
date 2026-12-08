using System.Text;
using System.Text.RegularExpressions;
using Xunit;

namespace SmartAtlas.Tests;

/// <summary>Static checks of the tab's .ui file: the game rejects the whole window for one malformed line.</summary>
public class TabLayoutTests
{
    static string Layout()
    {
        byte[] bytes = File.ReadAllBytes(RepoPaths.Mod(Path.Combine("client-assets", SmartAtlasProtocol.TabUiPath)));
        Assert.True(bytes.Length > 2 && bytes[0] == 0xFF && bytes[1] == 0xFE, "UTF-16LE with BOM");
        return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
    }

    [Fact]
    public void Layout_EveryPropertyLine_IsOneWellFormedAssignment()
    {
        var property = new Regex(@"^\s*[a-z_]+ = [^"";]*(""[^""]*""[^"";]*)*;$");
        string[] lines = Layout().Split("\r\n");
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

    [Fact]
    public void Layout_BlocksBalance_AndIdsAreUnique()
    {
        string[] lines = Layout().Split("\r\n").Select(l => l.Trim()).ToArray();
        Assert.Equal(lines.Count(l => l.StartsWith("begin ")), lines.Count(l => l == "end"));
        string[] ids = [.. lines.Where(l => l.StartsWith("id = ")).Select(l => l[5..^1])];
        Assert.Equal(ids.Length, ids.Distinct().Count());
    }
}
