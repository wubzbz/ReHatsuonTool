using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;

using ReHatsuonTool.Localization;

namespace ReHatsuonTool.Services;

public static class YmmpAppender
{
    public record AppendResult(bool Success, string? Error, int AppendedCount);

    public static AppendResult Append(
        string ymmpPath,
        string targetTimelineName,
        string? globalCharacterSettingsPath,
        IEnumerable<(string CharacterName, string Serif, string Hatsuon)> lines,
        bool createBackup)
    {
        if (!File.Exists(ymmpPath))
            return new AppendResult(false, Texts.YmmpAppendFileNotFound, 0);

        var validLines = lines.Where(l => !string.IsNullOrWhiteSpace(l.Serif)).ToList();
        if (validLines.Count == 0)
            return new AppendResult(false, Texts.YmmpAppendNoValidLines, 0);

        try
        {
            string json;
            long originalLength;
            DateTime originalWriteTime;
            try
            {
                json = File.ReadAllText(ymmpPath);
                var info = new FileInfo(ymmpPath);
                originalLength = info.Length;
                originalWriteTime = info.LastWriteTimeUtc;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // The usual cause is a project that is still open in YukkuriMovieMaker.
                return new AppendResult(false,
                    string.Format(Texts.YmmpAppendFileAccessFailed, ex.Message), 0);
            }

            var root = JsonNode.Parse(json);
            if (root == null) return new AppendResult(false, Texts.YmmpAppendJsonParseFailed, 0);

            var timelines = root["Timelines"]?.AsArray();
            if (timelines == null || timelines.Count == 0)
                return new AppendResult(false, Texts.YmmpAppendNoTimelinesFound, 0);

            if (string.IsNullOrWhiteSpace(targetTimelineName))
                return new AppendResult(false, Texts.YmmpAppendTimelineNotSelected, 0);

            // Find target timeline by name. Never fall back to another timeline:
            // writing the lines into an unintended timeline is worse than failing.
            JsonNode? targetTimeline = null;
            var matchCount = 0;
            foreach (var tl in timelines)
            {
                if (tl?["Name"] is not JsonValue nameValue ||
                    !nameValue.TryGetValue<string>(out var name) ||
                    name != targetTimelineName)
                    continue;

                targetTimeline = tl;
                matchCount++;
            }

            if (matchCount == 0)
                return new AppendResult(false,
                    string.Format(Texts.YmmpAppendTimelineNotFound, targetTimelineName), 0);
            if (matchCount > 1)
                return new AppendResult(false,
                    string.Format(Texts.YmmpAppendTimelineAmbiguous, targetTimelineName), 0);

            if (targetTimeline is null)
                return new AppendResult(false,
                    string.Format(Texts.YmmpAppendTimelineNotFound, targetTimelineName), 0);

            var items = targetTimeline["Items"]?.AsArray();
            if (items == null)
            {
                items = [];
                targetTimeline["Items"] = items;
            }

            // Build character config map, adding missing characters from global settings
            var requiredChars = validLines.Select(l => l.CharacterName).Distinct().ToList();
            var charMap = EnsureCharacters(root, globalCharacterSettingsPath, requiredChars);

            // Refuse to create voice items for characters that exist neither in the project
            // nor in the global character settings: they would reference a voice that
            // YukkuriMovieMaker cannot resolve.
            var missingChars = requiredChars.Where(n => !charMap.ContainsKey(n)).ToList();
            if (missingChars.Count > 0)
                return new AppendResult(false,
                    string.Format(Texts.YmmpAppendCharacterMissing, string.Join(", ", missingChars)), 0);

            // Read FPS from the target timeline; fall back to a sibling timeline when the target
            // does not declare one, and refuse to guess a frame rate.
            var fps = ReadFps(targetTimeline) ?? ReadFps(timelines);
            if (fps is null or <= 0)
                return new AppendResult(false, Texts.YmmpAppendFpsMissing, 0);
            var framesPerSecond = fps.Value;

            // Append after the item that ends last. The Items array is not
            // guaranteed to be sorted by frame, so the last array element is not
            // necessarily the last item in time.
            int startFrame = 0;
            foreach (var item in items)
            {
                var frame = item?["Frame"]?.GetValue<int>() ?? 0;
                var length = item?["Length"]?.GetValue<int>() ?? 0;
                if (frame + length > startFrame)
                    startFrame = frame + length;
            }

            // Fallback for voices the duration model does not cover: the previous
            // one second default, so behaviour stays predictable.
            int fallbackDuration = framesPerSecond;
            int currentFrame = startFrame;

            foreach (var line in validLines)
            {
                var charConfig = charMap.GetValueOrDefault(line.CharacterName);
                var voice = ReadVoiceSettings(charConfig);
                var audioSeconds = VoiceDurationEstimator.Estimate(
                    line.Hatsuon, voice.Api, voice.VoiceId, voice.Speed);
                int duration = audioSeconds is > 0
                    ? LengthFromDuration(
                        audioSeconds.Value, voice.PlaybackRate, voice.AdditionalTime, framesPerSecond)
                    : fallbackDuration;

                JsonObject newItem = CreateVoiceItem(
                    line, charConfig, currentFrame, duration, voice.AdditionalTime);
                items.Add(newItem);
                currentFrame += duration;
            }

            // Update timeline Length and MaxLayer
            UpdateTimelineMeta(targetTimeline, framesPerSecond);

            // Write back with Japanese text preserved
            var options = new JsonSerializerOptions
            {
                // Required: JsonNode.ToJsonString freezes a custom options instance, and that
                // throws unless a type info resolver is set (even though only nodes are written).
                TypeInfoResolver = new System.Text.Json.Serialization.Metadata.DefaultJsonTypeInfoResolver(),
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.Create(
                    System.Text.Unicode.UnicodeRanges.All)
            };

            // Write to a sibling file first, then swap it in: a failed or interrupted write must
            // never leave the user's project truncated. The previous version is kept as
            // <project>.ymmp.bak only when the user asked for it.
            var directory = Path.GetDirectoryName(Path.GetFullPath(ymmpPath))!;
            var tempPath = Path.Combine(directory,
                Path.GetFileName(ymmpPath) + "." + Guid.NewGuid().ToString("N")[..8] + ".tmp");

            try
            {
                File.WriteAllText(tempPath, root.ToJsonString(options));
            }
            catch (Exception ex)
            {
                TryDelete(tempPath);
                return new AppendResult(false,
                    string.Format(Texts.YmmpAppendTempWriteFailed, ex.Message), 0);
            }

            // Refuse to overwrite edits made by another program while the lines were converted:
            // the snapshot in memory is older than what is on disk now. Checked before the backup
            // so a failed append leaves the previous .bak untouched as well.
            var current = new FileInfo(ymmpPath);
            if (current.Length != originalLength || current.LastWriteTimeUtc != originalWriteTime)
            {
                TryDelete(tempPath);
                return new AppendResult(false, Texts.YmmpAppendFileChanged, 0);
            }

            if (createBackup)
            {
                try
                {
                    File.Copy(ymmpPath, ymmpPath + ".bak", overwrite: true);
                }
                catch (Exception ex)
                {
                    TryDelete(tempPath);
                    return new AppendResult(false,
                        string.Format(Texts.YmmpAppendBackupFailed, ex.Message), 0);
                }
            }

            try
            {
                ReplaceFile(tempPath, ymmpPath);
            }
            catch (Exception ex)
            {
                TryDelete(tempPath);
                return new AppendResult(false,
                    string.Format(Texts.YmmpAppendReplaceFailed, ex.Message), 0);
            }

            return new AppendResult(true, null, validLines.Count);
        }
        catch (Exception ex)
        {
            return new AppendResult(false, ex.Message, 0);
        }
    }

    private sealed record VoiceSettings(
        string? Api,
        string? VoiceId,
        int Speed,
        double PlaybackRate,
        double AdditionalTime);

    private static VoiceSettings ReadVoiceSettings(JsonNode? charConfig) =>
        new(
            TryGetString(charConfig?["Voice"]?["API"]),
            TryGetString(charConfig?["Voice"]?["Arg"]),
            TryGetInt(charConfig?["VoiceParameter"]?["Speed"]) ?? 100,
            TryGetDouble(charConfig?["PlaybackRate"]) ?? 100.0,
            TryGetDouble(charConfig?["AdditionalTime"]) ?? 0.15);

    /// <summary>
    /// Converts an audio duration into item frames: the playback rate scales the
    /// audio, the character's trailing margin is added afterwards, and the result
    /// is rounded up so the audio is never cut.
    /// </summary>
    private static int LengthFromDuration(
        double audioSeconds, double playbackRate, double additionalTime, int framesPerSecond)
    {
        double rate = Math.Abs(playbackRate);
        if (rate < 1e-6)
            rate = 100.0;

        double seconds = audioSeconds * 100.0 / rate + Math.Max(0.0, additionalTime);
        if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds <= 0)
            return 1;

        return Math.Max(1, (int)Math.Ceiling(seconds * framesPerSecond - 1e-9));
    }

    private static string? TryGetString(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    private static int? TryGetInt(JsonNode? node)
    {
        if (node is not JsonValue value)
            return null;
        if (value.TryGetValue<int>(out var number))
            return number;
        if (value.TryGetValue<double>(out var asDouble))
            return (int)Math.Round(asDouble);
        return null;
    }

    private static double? TryGetDouble(JsonNode? node)
    {
        if (node is not JsonValue value)
            return null;
        if (value.TryGetValue<double>(out var number))
            return number;
        if (value.TryGetValue<int>(out var asInt))
            return asInt;
        return null;
    }

    private static int? ReadFps(JsonNode? timeline)
    {
        if (timeline?["VideoInfo"]?["FPS"] is not JsonValue fpsValue)
            return null;

        if (fpsValue.TryGetValue<int>(out var fps))
            return fps;

        // Some projects store the frame rate as a JSON number with a fractional part.
        if (fpsValue.TryGetValue<double>(out var asDouble) &&
            asDouble > 0 &&
            Math.Abs(asDouble - Math.Round(asDouble)) < 0.001)
            return (int)Math.Round(asDouble);

        return null;
    }

    private static int? ReadFps(JsonArray timelines)
    {
        foreach (var timeline in timelines)
        {
            var fps = ReadFps(timeline);
            if (fps is > 0) return fps;
        }
        return null;
    }

    private static Dictionary<string, JsonNode> EnsureCharacters(
        JsonNode root, string? globalSettingsPath, List<string> requiredNames)
    {        var map = new Dictionary<string, JsonNode>();
        var charsArray = root["Characters"]?.AsArray();
        if (charsArray == null)
        {
            charsArray = new JsonArray();
            root["Characters"] = charsArray;
        }

        // Index existing characters
        foreach (var c in charsArray)
        {
            var name = c?["Name"]?.GetValue<string>();
            if (name != null) map[name] = c!;
        }

        // Find missing characters from global settings
        var missing = requiredNames.Where(n => !map.ContainsKey(n)).ToList();
        if (missing.Count > 0 && !string.IsNullOrEmpty(globalSettingsPath) && File.Exists(globalSettingsPath))
        {
            try
            {
                var globalJson = File.ReadAllText(globalSettingsPath);
                var globalRoot = JsonNode.Parse(globalJson);
                var globalChars = globalRoot?["Characters"]?.AsArray();
                if (globalChars != null)
                {
                    foreach (var name in missing)
                    {
                        JsonNode? match = null;
                        foreach (var gc in globalChars)
                        {
                            if (gc?["Name"]?.GetValue<string>() == name)
                            {
                                match = gc!.DeepClone();
                                break;
                            }
                        }
                        if (match != null)
                        {
                            charsArray.Add(match);
                            map[name] = match;
                        }
                    }
                }
            }
            catch { }
        }

        return map;
    }

    private static JsonObject CreateVoiceItem(
        (string CharacterName, string Serif, string Hatsuon) line,
        JsonNode? charConfig,
        int frame,
        int length,
        double additionalTime)
    {
        var item = new JsonObject
        {
            ["$type"] = "YukkuriMovieMaker.Project.Items.VoiceItem, YukkuriMovieMaker",
            ["IsWaveformEnabled"] = false,
            ["CharacterName"] = line.CharacterName,
            ["Serif"] = line.Serif,
            ["Hatsuon"] = line.Hatsuon,
            ["Decorations"] = JsonValue.Create(Array.Empty<object>()),
            ["Pronounce"] = new JsonObject
            {
                ["$type"] = "YukkuriMovieMaker.Voice.AquesTalkVoicePronounce, YukkuriMovieMaker"
            },
            ["Frame"] = frame,
            ["Layer"] = charConfig?["Layer"]?.DeepClone() ?? 0,
            ["Length"] = length,
            ["KeyFrames"] = new JsonObject { ["Frames"] = JsonValue.Create(Array.Empty<object>()), ["Count"] = 0 },
            ["Group"] = 0,
            ["Remark"] = "",
            ["IsLocked"] = false,
            ["IsHidden"] = false,
            ["ContentOffset"] = "00:00:00",
            ["AdditionalTime"] = additionalTime,
            ["VoiceFadeIn"] = 0.0,
            ["VoiceFadeOut"] = 0.0,
            ["EchoIsEnabled"] = false,
            ["EchoInterval"] = 0.1,
            ["EchoAttenuation"] = 40.0,
            ["AudioEffects"] = JsonValue.Create(Array.Empty<object>()),
            ["JimakuVisibility"] = "UseCharacterSetting",
            ["Blend"] = "Normal",
            ["IsInverted"] = false,
            ["IsClippingWithObjectAbove"] = false,
            ["IsAlwaysOnTop"] = false,
            ["IsZOrderEnabled"] = false,
            ["Font"] = "",
            ["BasePoint"] = "CenterBottom",
            ["FontColor"] = "#FFFFFFFF",
            ["Style"] = "Border",
            ["StyleColor"] = "#FF000000",
            ["Bold"] = false,
            ["Italic"] = false,
            ["Underline"] = false,
            ["Strikethrough"] = false,
            ["IsTrimEndSpace"] = true,
            ["IsDevidedPerCharacter"] = false,
            ["DisplayInterval"] = 0.0,
            ["DisplayDirection"] = "FromFirst",
            ["HideInterval"] = 0.0,
            ["HideDirection"] = "FromFirst",
            ["JimakuVideoEffects"] = JsonValue.Create(Array.Empty<object>()),
            ["TachieFaceParameter"] = null,
            ["TachieFaceEffects"] = JsonValue.Create(Array.Empty<object>()),
            ["WordWrap"] = "NoWrap",
        };

        // Copy voice-related from character config
        static JsonNode? DeepCloneOrNull(JsonNode? node) => node?.DeepClone();

        item["PlaybackRate"] = charConfig?["PlaybackRate"]?.DeepClone() ?? 100.0;
        item["VoiceParameter"] = DeepCloneOrNull(charConfig?["VoiceParameter"]);
        item["Volume"] = DeepCloneOrNull(charConfig?["Volume"]);
        item["Pan"] = DeepCloneOrNull(charConfig?["Pan"]);
        item["FontSize"] = DeepCloneOrNull(charConfig?["FontSize"]);
        item["LineHeight2"] = DeepCloneOrNull(charConfig?["LineHeight2"]);
        item["LetterSpacing2"] = DeepCloneOrNull(charConfig?["LetterSpacing2"]);
        item["MaxWidth"] = DeepCloneOrNull(charConfig?["MaxWidth"]);
        item["Font"] = charConfig?["Font"]?.DeepClone() ?? "メイリオ";
        item["FontColor"] = charConfig?["FontColor"]?.DeepClone() ?? "#FFFFFFFF";
        item["Style"] = charConfig?["Style"]?.DeepClone() ?? "Border";
        item["StyleColor"] = charConfig?["StyleColor"]?.DeepClone() ?? "#FF000000";
        item["Bold"] = charConfig?["Bold"]?.DeepClone() ?? false;
        item["Italic"] = charConfig?["Italic"]?.DeepClone() ?? false;
        item["Underline"] = charConfig?["Underline"]?.DeepClone() ?? false;
        item["Strikethrough"] = charConfig?["Strikethrough"]?.DeepClone() ?? false;
        item["IsTrimEndSpace"] = charConfig?["IsTrimEndSpace"]?.DeepClone() ?? true;

        // Ensure animation properties use default values if missing
        EnsureAnimationDefault(item, "X", 0.0);
        EnsureAnimationDefault(item, "Y", 0.0);
        EnsureAnimationDefault(item, "Z", 0.0);
        EnsureAnimationDefault(item, "Opacity", 100.0);
        EnsureAnimationDefault(item, "Zoom", 100.0);
        EnsureAnimationDefault(item, "Rotation", 0.0);

        return item;
    }

    private static void EnsureAnimationDefault(JsonObject item, string key, double defaultValue)
    {
        if (item[key] != null) return;
        item[key] = new JsonObject
        {
            ["Values"] = new JsonArray { new JsonObject { ["Value"] = defaultValue } },
            ["Span"] = 0.0,
            ["AnimationType"] = "なし",
            ["Bezier"] = DefaultBezier()
        };
    }

    private static JsonObject DefaultBezier() => new()
    {
        ["Points"] = new JsonArray
        {
            new JsonObject
            {
                ["Point"] = new JsonObject { ["X"] = 0.0, ["Y"] = 0.0 },
                ["ControlPoint1"] = new JsonObject { ["X"] = -0.3, ["Y"] = -0.3 },
                ["ControlPoint2"] = new JsonObject { ["X"] = 0.3, ["Y"] = 0.3 }
            },
            new JsonObject
            {
                ["Point"] = new JsonObject { ["X"] = 1.0, ["Y"] = 1.0 },
                ["ControlPoint1"] = new JsonObject { ["X"] = -0.3, ["Y"] = -0.3 },
                ["ControlPoint2"] = new JsonObject { ["X"] = 0.3, ["Y"] = 0.3 }
            }
        },
        ["IsQuadratic"] = false
    };

    private static void UpdateTimelineMeta(JsonNode timeline, int fps)
    {
        var items = timeline["Items"]?.AsArray();
        if (items == null || items.Count == 0) return;

        int maxFrame = 0;
        int maxLayer = 0;
        foreach (var item in items)
        {
            var f = item?["Frame"]?.GetValue<int>() ?? 0;
            var l = item?["Length"]?.GetValue<int>() ?? 0;
            var layer = item?["Layer"]?.GetValue<int>() ?? 0;
            if (f + l > maxFrame) maxFrame = f + l;
            if (layer > maxLayer) maxLayer = layer;
        }
        timeline["Length"] = Math.Max(maxFrame, 1);
        timeline["MaxLayer"] = maxLayer;
    }

    /// <summary>
    /// Replaces <paramref name="targetPath"/> with <paramref name="tempPath"/>. Falls back to a
    /// plain move on file systems that do not support an atomic replace.
    /// </summary>
    private static void ReplaceFile(string tempPath, string targetPath)
    {
        try
        {
            File.Replace(tempPath, targetPath, destinationBackupFileName: null,
                ignoreMetadataErrors: true);
        }
        catch (NotSupportedException)
        {
            File.Move(tempPath, targetPath, overwrite: true);
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch
        {
            // Best effort: a leftover temp file must not mask the original error.
        }
    }
}
