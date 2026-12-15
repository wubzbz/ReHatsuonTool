using System.Collections.Generic;

namespace ReHatsuonTool.Services;

/// <summary>
/// Estimates the WAV duration AquesTalk1 produces for a hatsuon string, so
/// <see cref="YmmpAppender"/> can write the final item length.
/// </summary>
public static class VoiceDurationEstimator
{
    /// <summary>
    /// Returns the audio duration in seconds, or null when the voice is not
    /// AquesTalk1 (the caller keeps its default length).
    /// </summary>
    /// <param name="hatsuon">Pronunciation string, e.g. <c>/っいい'ば</c>.</param>
    /// <param name="api">Character voice API, e.g. <c>AquesTalk</c>.</param>
    /// <param name="voiceId">AquesTalk voice id, e.g. <c>f1</c> or <c>f3</c>.</param>
    /// <param name="speed">AquesTalk speed parameter (50-300).</param>
    public static double? Estimate(string? hatsuon, string? api, string? voiceId, int speed)
    {
        // Only AquesTalk1 (V1_7/V2_0 share the duration table).  AquesTalk2,
        // AquesTalk10 and the other engines are out of scope.
        if (!string.Equals(api, "AquesTalk", StringComparison.OrdinalIgnoreCase))
            return null;
        if (string.IsNullOrWhiteSpace(hatsuon))
            return null;

        var isF3 = string.Equals(voiceId, "f3", StringComparison.OrdinalIgnoreCase);
        var units = isF3 ? VoiceDurationTable.F3Units : VoiceDurationTable.DefaultUnits;
        var pauses = isF3 ? VoiceDurationTable.F3Pauses : VoiceDurationTable.DefaultPauses;

        var text = Normalize(hatsuon);
        double content = 0;
        var sawMora = false;
        var index = 0;
        while (index < text.Length)
        {
            var current = text[index];
            switch (current)
            {
                case '\'' or '/' or ';' or '+' or '_':
                    // Accent/phrase marks and the devoicing marker do not add time.
                    index++;
                    continue;

                case '、' or ',' or '。' or '?' or '？' or '！' or '!' or '，':
                    // Trailing punctuation adds no audible pause: measured
                    // lengths for "あ。" and "あ" are identical.
                    if (HasKanaAfter(text, index + 1))
                        content += PauseSeconds(current, pauses);
                    index++;
                    continue;

                case 'っ':
                    content += sawMora
                        ? VoiceDurationTable.CcMid
                        : VoiceDurationTable.CcStart;
                    index++;
                    continue;

                case 'ー':
                    content += VoiceDurationTable.LongVowel;
                    index++;
                    continue;

                case '<':
                    // AquesTalk tags (<NUMK ...>) are not emitted by the bundled
                    // yukkurimandarin; skip them instead of guessing a reading.
                    var close = text.IndexOf('>', index + 1);
                    index = close < 0 ? text.Length : close + 1;
                    continue;
            }

            if (index + 1 < text.Length && IsSmallKana(text[index + 1]) && IsKana(current))
            {
                // Youon and foreign combinations are one mora: きゃ, てぃ, うぇ.
                content += Lookup(units, text.Substring(index, 2));
                sawMora = true;
                index += 2;
                continue;
            }

            if (IsKana(current))
            {
                content += Lookup(units, current.ToString());
                sawMora = true;
            }

            index++;
        }

        if (!sawMora)
            return null;

        var (baseSilence, scale) = SpeedAt(speed, isF3);
        return baseSilence + scale * content;
    }

    private static string Normalize(string hatsuon)
    {
        var chars = hatsuon.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            // Katakana -> hiragana; the table stores hiragana keys.
            if (chars[i] is >= '\u30A1' and <= '\u30F6')
                chars[i] = (char)(chars[i] - 0x60);
        }
        return new string(chars);
    }

    private static double PauseSeconds(char mark, IReadOnlyDictionary<string, double> pauses)
    {
        var key = mark switch
        {
            ',' or '，' => null,
            '?' or '？' => "?",
            '!' or '！' => "。",
            '。' => "。",
            _ => "、",
        };
        if (key is null)
            return VoiceDurationTable.CommaPause;
        return pauses.TryGetValue(key, out var seconds) ? seconds : 0;
    }

    private static double Lookup(IReadOnlyDictionary<string, double> units, string mora) =>
        units.TryGetValue(mora, out var seconds) ? seconds : VoiceDurationTable.UnknownMora;

    private static bool HasKanaAfter(string text, int start)
    {
        for (var i = start; i < text.Length; i++)
        {
            if (IsKana(text[i]) || text[i] is 'っ' or 'ー')
                return true;
        }
        return false;
    }

    private static bool IsKana(char value) =>
        value is >= '\u3041' and <= '\u3096' or '々' or 'ー';

    private static bool IsSmallKana(char value) =>
        value is 'ゃ' or 'ゅ' or 'ょ' or 'ぁ' or 'ぃ' or 'ぅ' or 'ぇ' or 'ぉ' or 'ゎ';

    private static (double BaseSilence, double Scale) SpeedAt(int speed, bool isF3)
    {
        var points = VoiceDurationTable.SpeedPoints;
        speed = Math.Clamp(speed, points[0].Speed, points[^1].Speed);
        for (var i = 1; i < points.Length; i++)
        {
            if (speed > points[i].Speed)
                continue;
            var previous = points[i - 1];
            var next = points[i];
            var ratio = (speed - previous.Speed) / (double)(next.Speed - previous.Speed);
            var baseSilence = previous.Base + (next.Base - previous.Base) * ratio;
            var scale = previous.Scale + (next.Scale - previous.Scale) * ratio;
            if (isF3)
                baseSilence += VoiceDurationTable.F3BaseOffset;
            return (baseSilence, scale);
        }

        var last = points[^1];
        return (last.Base + (isF3 ? VoiceDurationTable.F3BaseOffset : 0), last.Scale);
    }
}
