using System.IO;
using ReHatsuonTool.Services;
using Xunit;

namespace ReHatsuonTool.Tests;

public sealed class YmmpValidatorTests : IDisposable
{
    private readonly TestDirectory _dir = TestDirectory.Create();

    public void Dispose() => _dir.Dispose();

    [Fact]
    public void AcceptsAMinimalProject()
    {
        var path = TestYmmps.Write(_dir.Path, "valid.ymmp", TestYmmps.Create());

        var result = YmmpValidator.Validate(path);

        Assert.True(result.IsValid, result.ErrorMessage ?? "expected a valid project");
        Assert.Equal(0, result.VoiceItemCount);
        Assert.Equal(1, result.TimelineNames?.Count);
    }

    [Fact]
    public void RejectsAProjectWithoutTimelines()
    {
        var path = Path.Combine(_dir.Path, "no-timelines.ymmp");
        File.WriteAllText(path, "{}");

        var result = YmmpValidator.Validate(path);

        Assert.False(result.IsValid);
        Assert.Contains("Timelines", result.ErrorMessage ?? "");
    }

    [Fact]
    public void RejectsATimelineWithoutItems()
    {
        var project = TestYmmps.Create();
        project["Timelines"]!.AsArray()[0]!.AsObject().Remove("Items");
        var path = TestYmmps.Write(_dir.Path, "no-items.ymmp", project);

        var result = YmmpValidator.Validate(path);

        Assert.False(result.IsValid);
    }
}
