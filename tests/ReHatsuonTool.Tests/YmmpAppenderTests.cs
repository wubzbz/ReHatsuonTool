using System.IO;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using ReHatsuonTool.Services;
using Xunit;

namespace ReHatsuonTool.Tests;

public sealed class YmmpAppenderTests : IDisposable
{
    private const string Timeline = TestYmmps.TimelineName;
    private const string Character = TestYmmps.CharacterName;

    private readonly TestDirectory _dir = TestDirectory.Create();

    public void Dispose() => _dir.Dispose();

    private string WriteProject(string name, Action<JsonObject>? mutate = null)
    {
        var project = TestYmmps.Create(Timeline);
        mutate?.Invoke(project);
        return TestYmmps.Write(_dir.Path, name, project);
    }

    private static (string, string, string)[] OneLine(string serif = "你好") =>
        new[] { (Character, serif, "よみ") };

    private static int LastFrame(string path)
    {
        var root = JsonNode.Parse(File.ReadAllText(path))!;
        foreach (var timeline in root["Timelines"]!.AsArray())
        {
            if (timeline!["Name"]!.GetValue<string>() != Timeline) continue;
            return timeline["Items"]!.AsArray()[^1]!["Frame"]!.GetValue<int>();
        }
        throw new InvalidOperationException("timeline not found");
    }

    private static JsonNode LastItem(string path)
    {
        var root = JsonNode.Parse(File.ReadAllText(path))!;
        foreach (var timeline in root["Timelines"]!.AsArray())
        {
            if (timeline!["Name"]!.GetValue<string>() != Timeline) continue;
            return timeline["Items"]!.AsArray()[^1]!;
        }
        throw new InvalidOperationException("timeline not found");
    }

    private static string Sha256(string path) =>
        Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));

    private string[] TempFiles() => Directory.GetFiles(_dir.Path, "*.tmp");

    [Fact]
    public void StartsAfterTheFurthestItem_NotAfterTheLastArrayElement()
    {
        var path = WriteProject("unordered.ymmp", project =>
        {
            TestYmmps.AddItem(project, frame: 0, length: 30);
            TestYmmps.AddItem(project, frame: 100, length: 30); // ends at 130
            TestYmmps.AddItem(project, frame: 60, length: 10);  // last element, ends at 70
        });

        var result = YmmpAppender.Append(path, Timeline, null, OneLine(), createBackup: false);

        Assert.True(result.Success, result.Error ?? "append failed");
        Assert.Equal(130, LastFrame(path));
    }

    [Fact]
    public void UnknownTimelineFailsWithoutTouchingTheFile()
    {
        var path = WriteProject("timeline.ymmp");
        var before = Sha256(path);

        var result = YmmpAppender.Append(path, "不存在的线", null, OneLine(), createBackup: false);

        Assert.False(result.Success);
        Assert.Contains("不存在的线", result.Error ?? "");
        Assert.Equal(before, Sha256(path));
    }

    [Fact]
    public void MissingCharacterFailsAndNamesIt()
    {
        var path = WriteProject("character.ymmp");
        var before = Sha256(path);

        var result = YmmpAppender.Append(path, Timeline, null,
            new[] { ("幽灵角色", "你好", "よみ") }, createBackup: false);

        Assert.False(result.Success);
        Assert.Contains("幽灵角色", result.Error ?? "");
        Assert.Equal(before, Sha256(path));
    }

    [Fact]
    public void TimelineWithoutItemsGetsOneAndStartsAtZero()
    {
        var path = WriteProject("no-items.ymmp", project =>
            project["Timelines"]!.AsArray()[0]!.AsObject().Remove("Items"));

        var result = YmmpAppender.Append(path, Timeline, null, OneLine(), createBackup: false);

        Assert.True(result.Success, result.Error ?? "append failed");
        Assert.Equal(0, LastFrame(path));
    }

    [Fact]
    public void RejectsAnEmptyTimelineName()
    {
        var path = WriteProject("empty-name.ymmp");
        var before = Sha256(path);

        var result = YmmpAppender.Append(path, "", null, OneLine(), createBackup: false);

        Assert.False(result.Success);
        Assert.Equal(before, Sha256(path));
    }

    [Fact]
    public void RejectsAmbiguousTimelineNames()
    {
        var path = WriteProject("duplicate.ymmp", project =>
        {
            var timelines = project["Timelines"]!.AsArray();
            timelines.Add(timelines[0]!.DeepClone());
        });
        var before = Sha256(path);

        var result = YmmpAppender.Append(path, Timeline, null, OneLine(), createBackup: false);

        Assert.False(result.Success);
        Assert.Contains("多条", result.Error ?? "");
        Assert.Equal(before, Sha256(path));
    }

    [Fact]
    public void UsesSiblingTimelineFpsWhenTargetHasNone()
    {
        var path = WriteProject("fps-fallback.ymmp", project =>
        {
            var timelines = project["Timelines"]!.AsArray();
            var sibling = (JsonObject)timelines[0]!.DeepClone();
            sibling["Name"] = "另一个";
            sibling["VideoInfo"] = new JsonObject { ["FPS"] = 60 };
            timelines.Add(sibling);
            timelines[0]!.AsObject().Remove("VideoInfo");
        });

        var result = YmmpAppender.Append(path, Timeline, null, OneLine(), createBackup: false);

        Assert.True(result.Success, result.Error ?? "append failed");
        var root = JsonNode.Parse(File.ReadAllText(path))!;
        var item = root["Timelines"]!.AsArray()[0]!["Items"]!.AsArray()[^1]!;
        Assert.Equal(60, item["Length"]!.GetValue<int>());
    }

    [Fact]
    public void RejectsAProjectWithoutAnyFps()
    {
        var path = WriteProject("no-fps.ymmp", project =>
            project["Timelines"]!.AsArray()[0]!.AsObject().Remove("VideoInfo"));

        var result = YmmpAppender.Append(path, Timeline, null, OneLine(), createBackup: false);

        Assert.False(result.Success);
        Assert.Contains("帧率", result.Error ?? "");
    }

    [Fact]
    public void BackupKeepsTheOriginalFile()
    {
        var path = WriteProject("backup.ymmp");
        var before = Sha256(path);

        var result = YmmpAppender.Append(path, Timeline, null, OneLine(), createBackup: true);

        Assert.True(result.Success, result.Error ?? "append failed");
        Assert.True(File.Exists(path + ".bak"), "backup file was not created");
        Assert.Equal(before, Sha256(path + ".bak"));
        Assert.Empty(TempFiles());
    }

    [Fact]
    public void NoBackupDoesNotCreateOrTouchTheBakFile()
    {
        var path = WriteProject("no-backup.ymmp");
        var bak = path + ".bak";
        File.WriteAllText(bak, "stale");

        var result = YmmpAppender.Append(path, Timeline, null, OneLine(), createBackup: false);

        Assert.True(result.Success, result.Error ?? "append failed");
        Assert.Equal("stale", File.ReadAllText(bak));
        Assert.Empty(TempFiles());
    }

    [Fact]
    public void SecondBackupRunRotatesToThePreviousVersion()
    {
        var path = WriteProject("rotate.ymmp");
        Assert.True(YmmpAppender.Append(path, Timeline, null, OneLine(), createBackup: true).Success);
        var afterFirst = Sha256(path);

        Assert.True(YmmpAppender.Append(path, Timeline, null, OneLine("再见"), createBackup: true).Success);

        Assert.Equal(afterFirst, Sha256(path + ".bak"));
    }

    [Fact]
    public void LockedFileFailsCleanly()
    {
        var path = WriteProject("locked.ymmp");
        var before = Sha256(path);

        YmmpAppender.AppendResult result;
        using (var stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.Read))
        {
            result = YmmpAppender.Append(path, Timeline, null, OneLine(), createBackup: false);
        }

        Assert.False(result.Success);
        Assert.Contains("无法读写", result.Error ?? "");
        Assert.Equal(before, Sha256(path));
        Assert.Empty(TempFiles());
    }

    [Fact]
    public void WrittenProjectKeepsUtf8WithoutBom()
    {
        var path = WriteProject("encoding.ymmp");

        Assert.True(YmmpAppender.Append(path, Timeline, null, OneLine(), createBackup: false).Success);

        var head = File.ReadAllBytes(path)[..3];
        Assert.False(head[0] == 0xEF && head[1] == 0xBB && head[2] == 0xBF);
    }

    [Fact]
    public void UsesTheDurationModelForAquesTalkCharacters()
    {
        var path = WriteProject("estimated.ymmp", project =>
            TestYmmps.AddAquesTalkCharacter(project, additionalTime: 0.15));

        var result = YmmpAppender.Append(
            path,
            Timeline,
            null,
            new[] { (TestYmmps.AquesTalkCharacterName, "你好", "あ") },
            createBackup: false);

        Assert.True(result.Success, result.Error ?? "append failed");
        var audio = VoiceDurationEstimator.Estimate("あ", "AquesTalk", "f1", 100);
        Assert.NotNull(audio);
        var expected = (int)Math.Ceiling((audio!.Value + 0.15) * 30 - 1e-9);

        var item = LastItem(path);
        Assert.Equal(expected, item["Length"]!.GetValue<int>());
        Assert.Equal(0.15, item["AdditionalTime"]!.GetValue<double>(), 6);
        Assert.NotEqual(30, item["Length"]!.GetValue<int>());
    }

    [Fact]
    public void PlaybackRateShortensTheEstimatedLength()
    {
        var path = WriteProject("playback.ymmp", project =>
            TestYmmps.AddAquesTalkCharacter(project, playbackRate: 200));

        var result = YmmpAppender.Append(
            path,
            Timeline,
            null,
            new[] { (TestYmmps.AquesTalkCharacterName, "你好", "あ") },
            createBackup: false);

        Assert.True(result.Success, result.Error ?? "append failed");
        var audio = VoiceDurationEstimator.Estimate("あ", "AquesTalk", "f1", 100)!.Value;
        var expected = (int)Math.Ceiling((audio * 100.0 / 200.0 + 0.15) * 30 - 1e-9);

        Assert.Equal(expected, LastItem(path)["Length"]!.GetValue<int>());
    }

    [Fact]
    public void UnsupportedVoicesFallBackToOneSecond()
    {
        var path = WriteProject("unsupported.ymmp", project =>
            project["Characters"]!.AsArray().Add(new JsonObject
            {
                ["Name"] = "VOICEVOX角色",
                ["Layer"] = 0,
                ["Voice"] = new JsonObject { ["API"] = "VOICEVOX", ["Arg"] = "x" },
                ["AdditionalTime"] = 0.3,
                ["PlaybackRate"] = 100.0,
            }));

        var result = YmmpAppender.Append(
            path,
            Timeline,
            null,
            new[] { ("VOICEVOX角色", "你好", "あ") },
            createBackup: false);

        Assert.True(result.Success, result.Error ?? "append failed");
        var item = LastItem(path);
        Assert.Equal(30, item["Length"]!.GetValue<int>());
        Assert.Equal(0.3, item["AdditionalTime"]!.GetValue<double>(), 6);
    }
}
