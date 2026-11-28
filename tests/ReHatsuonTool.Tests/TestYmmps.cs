using System.IO;
using System.Text.Json.Nodes;

namespace ReHatsuonTool.Tests;

/// <summary>
/// Builds minimal .ymmp projects in memory so the tests do not depend on a YMM4 installation
/// or on sample files.
/// </summary>
internal static class TestYmmps
{
    public const string TimelineName = "主合成";
    public const string CharacterName = "灵梦";

    public static JsonObject Create(string timelineName = TimelineName, int fps = 30)
    {
        return new JsonObject
        {
            ["Timelines"] = new JsonArray
            {
                new JsonObject
                {
                    ["Name"] = timelineName,
                    ["VideoInfo"] = new JsonObject { ["FPS"] = fps },
                    ["Items"] = new JsonArray(),
                    ["Length"] = 0,
                    ["MaxLayer"] = 0,
                },
            },
            ["Characters"] = new JsonArray
            {
                new JsonObject
                {
                    ["Name"] = CharacterName,
                    ["Layer"] = 0,
                    ["Color"] = "#FF8B0000",
                },
            },
        };
    }

    public static JsonObject AddItem(
        JsonObject project, int frame, int length, string character = CharacterName, int layer = 0)
    {
        var timeline = project["Timelines"]!.AsArray()[0]!;
        timeline["Items"]!.AsArray().Add(new JsonObject
        {
            ["$type"] = "YukkuriMovieMaker.Project.Items.VoiceItem, YukkuriMovieMaker",
            ["CharacterName"] = character,
            ["Frame"] = frame,
            ["Length"] = length,
            ["Layer"] = layer,
        });
        return project;
    }

    public static string Write(string directory, string fileName, JsonObject project)
    {
        var path = Path.Combine(directory, fileName);
        File.WriteAllText(path, project.ToJsonString());
        return path;
    }
}
