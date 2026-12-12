using System.Text.Json;
using ReHatsuonTool.Models;
using Xunit;

namespace ReHatsuonTool.Tests;

public sealed class AppConfigTests
{
    [Fact]
    public void ConfigFilesWrittenBeforeTheAccentOptionKeepIncludingAccentMarks()
    {
        // Old versions never stored the key. Those configs must keep the previous output instead
        // of silently switching to accent-free hatsuon after an update.
        var config = JsonSerializer.Deserialize<AppConfig>(
            """{"Ymm4Directory":"C:\\YMM4","BackupBeforeAppend":true}""");

        Assert.NotNull(config);
        Assert.True(config!.IncludeAccentMarks);
    }

    [Fact]
    public void TheAccentOptionIsReadFromJson()
    {
        var off = JsonSerializer.Deserialize<AppConfig>("""{"IncludeAccentMarks":false}""");
        var on = JsonSerializer.Deserialize<AppConfig>("""{"IncludeAccentMarks":true}""");

        Assert.NotNull(off);
        Assert.NotNull(on);
        Assert.False(off.IncludeAccentMarks);
        Assert.True(on.IncludeAccentMarks);
    }
}
