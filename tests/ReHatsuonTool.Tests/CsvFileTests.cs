using System.Text;
using ReHatsuonTool.Services;
using Xunit;

namespace ReHatsuonTool.Tests;

public sealed class CsvFileTests
{
    private static readonly HashSet<string> Known = new() { "灵梦", "ずんだもん", "Yukari" };

    private static int Score(string text) => CsvFile.Parse(text).Count(row => Known.Contains(row.Character));

    [Fact]
    public void RoundTripsCommasQuotesAndLineBreaks()
    {
        var rows = new List<(string Character, string Text)>
        {
            ("灵梦", "你好，世界"),
            ("魔理沙", "他说\"你好\""),
            ("萃香", "第一行\n第二行"),
            ("灵梦", "末尾空格 "),
        };

        var parsed = CsvFile.Parse(CsvFile.Write(rows));

        Assert.Equal(rows.Count, parsed.Count);
        Assert.Equal("你好，世界", parsed[0].Text);
        Assert.Equal("他说\"你好\"", parsed[1].Text);
        Assert.Equal("第一行\n第二行", parsed[2].Text);
        Assert.Equal("末尾空格 ", parsed[3].Text);
    }

    [Fact]
    public void ReadsTheLegacyUnquotedFormat()
    {
        var parsed = CsvFile.Parse("灵梦,今天\n魔理沙,明天\n");

        Assert.Equal(2, parsed.Count);
        Assert.Equal("灵梦", parsed[0].Character);
        Assert.Equal("今天", parsed[0].Text);
    }

    [Fact]
    public void KeepsCommasInLegacyUnquotedSerifs()
    {
        // Old versions wrote the serif without quoting, so a comma was simply split across fields.
        var parsed = CsvFile.Parse("灵梦,你好,世界\n");

        Assert.Equal("灵梦", parsed[0].Character);
        Assert.Equal("你好,世界", parsed[0].Text);
    }

    [Fact]
    public void TreatsQuotesInsideLegacyUnquotedFieldsAsText()
    {
        // An unbalanced quote used to swallow the rest of the file into one field.
        var parsed = CsvFile.Parse("灵梦,她说\"再见\n魔理沙,身高6'2\"\n");

        Assert.Equal(2, parsed.Count);
        Assert.Equal("她说\"再见", parsed[0].Text);
        Assert.Equal("魔理沙", parsed[1].Character);
        Assert.Equal("身高6'2\"", parsed[1].Text);
    }

    [Fact]
    public void ReportsSkippedRecords()
    {
        var parsed = CsvFile.Parse(",空角色\n只有一列\n\n灵梦,有效\n", out var skipped);

        Assert.Single(parsed);
        Assert.Equal(2, skipped);
    }

    [Fact]
    public void SkipsRecordsWithoutCharacterOrSecondField()
    {
        var parsed = CsvFile.Parse(",空角色\n只有一列\n\n灵梦,有效\n");

        var row = Assert.Single(parsed);
        Assert.Equal("灵梦", row.Character);
        Assert.Equal("有效", row.Text);
    }

    [Fact]
    public void DecodesUtf8WithoutBom()
    {
        var bytes = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes("灵梦,今天\n");

        Assert.Equal("灵梦,今天\n", CsvFile.Decode(bytes, Score));
    }

    [Fact]
    public void DecodesUtf8WithBom()
    {
        var bytes = Encoding.UTF8.GetPreamble()
            .Concat(new UTF8Encoding(false).GetBytes("灵梦,今天\n"))
            .ToArray();

        Assert.Equal("灵梦,今天\n", CsvFile.Decode(bytes, Score));
    }

    [Fact]
    public void DecodesGbkEvenWhenCharacterNamesAreAscii()
    {
        // Regression: strict UTF-8 fails here, and Shift-JIS can decode the same bytes, so the
        // candidate that matches the character names (GBK) must win.
        var bytes = Encoding.GetEncoding("gbk").GetBytes("Yukari,今天是个好日子\n");

        Assert.Equal("Yukari,今天是个好日子\n", CsvFile.Decode(bytes, Score));
    }

    [Fact]
    public void DecodesShiftJisWhenNamesAreJapanese()
    {
        var bytes = Encoding.GetEncoding("shift_jis").GetBytes("ずんだもん,こんにちは\n");

        Assert.Equal("ずんだもん,こんにちは\n", CsvFile.Decode(bytes, Score));
    }

    [Fact]
    public void DecodesUtf16WithBom()
    {
        var bytes = Encoding.Unicode.GetPreamble()
            .Concat(Encoding.Unicode.GetBytes("灵梦,今天\n"))
            .ToArray();

        Assert.Equal("灵梦,今天\n", CsvFile.Decode(bytes, Score));
    }
}
