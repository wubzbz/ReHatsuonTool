using System.Collections.Generic;

namespace ReHatsuonTool.Services;

/// <summary>One measured point of the speech-rate curve.</summary>
internal readonly record struct VoiceSpeedPoint(int Speed, double Base, double Scale);

/// <summary>
/// AquesTalk1 WAV durations measured by synthesizing calibration projects.
/// All values are seconds at speed 100; <see cref="VoiceSpeedPoint"/>
/// scales them for other speeds.
/// </summary>
internal static class VoiceDurationTable
{
    /// <summary>Fixed lead/tail silence for the default voice group (f1,f2,m1,m2,imd1,jgr,dvd,r1).</summary>
    public const double DefaultIntercept = 0.10916;

    /// <summary>Fixed lead/tail silence for f3, which has its own duration table.</summary>
    public const double F3Intercept = 0.19684;

    /// <summary>f3 differs from the default group only by this base-silence offset.</summary>
    public const double F3BaseOffset = 0.08768;

    /// <summary>Start-of-utterance っ (accent placeholder).</summary>
    public const double CcStart = 0.17351;

    /// <summary>Geminated っ.</summary>
    public const double CcMid = 0.16003;

    /// <summary>Long-vowel mark ー (manual notation only; not emitted by yukkurimandarin).</summary>
    public const double LongVowel = 0.09;

    /// <summary>Half-width comma pause (manual notation only).</summary>
    public const double CommaPause = 0.13;

    /// <summary>Fallback for a kana that never appeared in the calibration corpus.</summary>
    public const double UnknownMora = 0.15;

    public static readonly IReadOnlyDictionary<string, double> DefaultUnits =
        new Dictionary<string, double>
        {
            ["あ"] = 0.0877,
            ["い"] = 0.09311,
            ["う"] = 0.09101,
            ["うぇ"] = 0.12584,
            ["え"] = 0.09209,
            ["お"] = 0.09958,
            ["か"] = 0.12828,
            ["が"] = 0.12591,
            ["く"] = 0.13283,
            ["ぐ"] = 0.13471,
            ["け"] = 0.12464,
            ["げ"] = 0.12158,
            ["こ"] = 0.14043,
            ["ご"] = 0.10779,
            ["さ"] = 0.14033,
            ["ざ"] = 0.13024,
            ["し"] = 0.13692,
            ["しぇ"] = 0.14381,
            ["しゃ"] = 0.15065,
            ["しゅ"] = 0.14283,
            ["しょ"] = 0.13525,
            ["じ"] = 0.13413,
            ["じゃ"] = 0.1203,
            ["じゅ"] = 0.13834,
            ["じょ"] = 0.13489,
            ["す"] = 0.13304,
            ["ず"] = 0.11881,
            ["せ"] = 0.13929,
            ["ぜ"] = 0.12502,
            ["そ"] = 0.15447,
            ["ぞ"] = 0.14031,
            ["た"] = 0.14044,
            ["だ"] = 0.12608,
            ["ち"] = 0.13876,
            ["ちぇ"] = 0.13806,
            ["ちゃ"] = 0.14126,
            ["ちゅ"] = 0.14538,
            ["ちょ"] = 0.13783,
            ["つ"] = 0.13659,
            ["つぁ"] = 0.15886,
            ["つぇ"] = 0.16065,
            ["つぉ"] = 0.1425,
            ["て"] = 0.13017,
            ["てぃ"] = 0.13254,
            ["で"] = 0.1039,
            ["でぃ"] = 0.12841,
            ["と"] = 0.14315,
            ["ど"] = 0.12535,
            ["な"] = 0.12321,
            ["に"] = 0.12795,
            ["にゃ"] = 0.13673,
            ["にゅ"] = 0.11798,
            ["ぬ"] = 0.13524,
            ["ね"] = 0.13714,
            ["の"] = 0.13083,
            ["は"] = 0.1259,
            ["ば"] = 0.12408,
            ["ぱ"] = 0.13956,
            ["び"] = 0.13112,
            ["びゃ"] = 0.12563,
            ["ぴ"] = 0.14029,
            ["ぴゃ"] = 0.13874,
            ["ふ"] = 0.12479,
            ["ふぁ"] = 0.1363,
            ["ふぇ"] = 0.14641,
            ["ふぉ"] = 0.13578,
            ["ぶ"] = 0.11391,
            ["ぷ"] = 0.13017,
            ["へ"] = 0.15828,
            ["べ"] = 0.12061,
            ["ぺ"] = 0.14443,
            ["ほ"] = 0.13382,
            ["ぼ"] = 0.11664,
            ["ぽ"] = 0.11978,
            ["ま"] = 0.12537,
            ["み"] = 0.12431,
            ["みゃ"] = 0.13161,
            ["む"] = 0.11956,
            ["め"] = 0.12064,
            ["も"] = 0.12204,
            ["や"] = 0.11271,
            ["ゆ"] = 0.12435,
            ["よ"] = 0.12907,
            ["ら"] = 0.12921,
            ["り"] = 0.10846,
            ["りゃ"] = 0.13435,
            ["る"] = 0.10994,
            ["れ"] = 0.09799,
            ["ろ"] = 0.09925,
            ["わ"] = 0.12277,
            ["を"] = 0.11734,
            ["ん"] = 0.09782,
        };

    public static readonly IReadOnlyDictionary<string, double> F3Units =
        new Dictionary<string, double>
        {
            ["あ"] = 0.13406,
            ["い"] = 0.13461,
            ["う"] = 0.13439,
            ["うぇ"] = 0.13124,
            ["え"] = 0.13366,
            ["お"] = 0.13386,
            ["か"] = 0.13627,
            ["が"] = 0.14186,
            ["く"] = 0.12986,
            ["ぐ"] = 0.13626,
            ["け"] = 0.14102,
            ["げ"] = 0.13395,
            ["こ"] = 0.13326,
            ["ご"] = 0.13376,
            ["さ"] = 0.13145,
            ["ざ"] = 0.14011,
            ["し"] = 0.12576,
            ["しぇ"] = 0.14438,
            ["しゃ"] = 0.1474,
            ["しゅ"] = 0.14846,
            ["しょ"] = 0.13954,
            ["じ"] = 0.15009,
            ["じゃ"] = 0.14616,
            ["じゅ"] = 0.14837,
            ["じょ"] = 0.15725,
            ["す"] = 0.13518,
            ["ず"] = 0.13621,
            ["せ"] = 0.13702,
            ["ぜ"] = 0.13986,
            ["そ"] = 0.13384,
            ["ぞ"] = 0.134,
            ["た"] = 0.12975,
            ["だ"] = 0.13803,
            ["ち"] = 0.13978,
            ["ちぇ"] = 0.1588,
            ["ちゃ"] = 0.16036,
            ["ちゅ"] = 0.14975,
            ["ちょ"] = 0.15208,
            ["つ"] = 0.14087,
            ["つぁ"] = 0.152,
            ["つぇ"] = 0.1492,
            ["つぉ"] = 0.15055,
            ["て"] = 0.12612,
            ["てぃ"] = 0.12618,
            ["で"] = 0.12642,
            ["でぃ"] = 0.13667,
            ["と"] = 0.13222,
            ["ど"] = 0.12954,
            ["な"] = 0.13728,
            ["に"] = 0.13562,
            ["にゃ"] = 0.14718,
            ["にゅ"] = 0.1445,
            ["ぬ"] = 0.13702,
            ["ね"] = 0.13615,
            ["の"] = 0.13519,
            ["は"] = 0.12414,
            ["ば"] = 0.13613,
            ["ぱ"] = 0.13615,
            ["び"] = 0.13695,
            ["びゃ"] = 0.156,
            ["ぴ"] = 0.13217,
            ["ぴゃ"] = 0.15594,
            ["ふ"] = 0.12124,
            ["ふぁ"] = 0.13138,
            ["ふぇ"] = 0.13245,
            ["ふぉ"] = 0.13261,
            ["ぶ"] = 0.13159,
            ["ぷ"] = 0.12924,
            ["へ"] = 0.1352,
            ["べ"] = 0.13699,
            ["ぺ"] = 0.13378,
            ["ほ"] = 0.13299,
            ["ぼ"] = 0.13116,
            ["ぽ"] = 0.12643,
            ["ま"] = 0.13513,
            ["み"] = 0.13689,
            ["みゃ"] = 0.14448,
            ["む"] = 0.13511,
            ["め"] = 0.1335,
            ["も"] = 0.13652,
            ["や"] = 0.13471,
            ["ゆ"] = 0.14028,
            ["よ"] = 0.13398,
            ["ら"] = 0.13624,
            ["り"] = 0.1251,
            ["りゃ"] = 0.14612,
            ["る"] = 0.12622,
            ["れ"] = 0.12559,
            ["ろ"] = 0.1325,
            ["わ"] = 0.12413,
            ["を"] = 0.1343,
            ["ん"] = 0.13458,
        };

    public static readonly IReadOnlyDictionary<string, double> DefaultPauses =
        new Dictionary<string, double>
        {
            ["?"] = 0.56226,
            ["、"] = 0.32249,
            ["。"] = 0.56604,
        };

    public static readonly IReadOnlyDictionary<string, double> F3Pauses =
        new Dictionary<string, double>
        {
            ["?"] = 0.66524,
            ["、"] = 0.41495,
            ["。"] = 0.66378,
        };

    public static readonly VoiceSpeedPoint[] SpeedPoints =
    [
        new(50, 0.1885, 2),
        new(70, 0.14086, 1.42437),
        new(85, 0.12194, 1.17647),
        new(100, 0.10916, 1),
        new(115, 0.09714, 0.86957),
        new(130, 0.08684, 0.75319),
        new(150, 0.08074, 0.66667),
        new(175, 0.07236, 0.55573),
        new(200, 0.06727, 0.5),
        new(250, 0.05733, 0.38057),
        new(300, 0.05267, 0.3194),
    ];
}
