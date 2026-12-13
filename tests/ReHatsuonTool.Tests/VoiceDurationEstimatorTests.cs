using ReHatsuonTool.Services;
using Xunit;

namespace ReHatsuonTool.Tests;

public sealed class VoiceDurationEstimatorTests
{
    private static double Estimate(string hatsuon, string voiceId = "f1", int speed = 100) =>
        VoiceDurationEstimator.Estimate(hatsuon, "AquesTalk", voiceId, speed)!.Value;

    [Fact]
    public void EstimatesASingleMora()
    {
        var seconds = Estimate("あ");

        Assert.InRange(seconds, 0.15, 0.25);
    }

    [Fact]
    public void AccentAndPhraseMarksAddNoDuration()
    {
        Assert.Equal(Estimate("あい"), Estimate("あ'い"), 6);
        Assert.Equal(Estimate("あい"), Estimate("あ/い"), 6);
    }

    [Fact]
    public void TrailingPunctuationAddsNoPause()
    {
        Assert.Equal(Estimate("あ"), Estimate("あ。"), 6);
        Assert.Equal(Estimate("あ"), Estimate("あ?"), 6);
    }

    [Fact]
    public void PunctuationInsideTheLineAddsAPause()
    {
        Assert.True(Estimate("あ、い") > Estimate("あい") + 0.2);
        Assert.True(Estimate("あ。い") > Estimate("あ、い"));
    }

    [Fact]
    public void StartSokuonAddsThePlaceholderMora()
    {
        Assert.True(Estimate("/っどん") > Estimate("/どん") + 0.1);
    }

    [Fact]
    public void FasterSpeechIsShorter()
    {
        var slow = Estimate("はじめまして", speed: 70);
        var normal = Estimate("はじめまして", speed: 100);
        var fast = Estimate("はじめまして", speed: 150);

        Assert.True(slow > normal, "speed 70 should be slower than 100");
        Assert.True(normal > fast, "speed 100 should be slower than 150");
    }

    [Fact]
    public void F3UsesItsOwnLongerTable()
    {
        Assert.True(Estimate("あ", "f3") > Estimate("あ", "f1") + 0.05);
    }

    [Fact]
    public void KatakanaAndDevoicingMarkStillEstimate()
    {
        Assert.True(Estimate("テレビ") > 0);
        Assert.True(Estimate("で_ス") > 0);
    }

    [Fact]
    public void UnknownKanaFallsBackInsteadOfThrowing()
    {
        Assert.InRange(Estimate("き"), 0.1, 0.4);
    }

    [Fact]
    public void NonAquesTalkVoicesAreNotEstimated()
    {
        Assert.Null(VoiceDurationEstimator.Estimate("あ", "VOICEVOX", "x", 100));
        Assert.Null(VoiceDurationEstimator.Estimate("あ", "AquesTalk10", "0", 100));
        Assert.Null(VoiceDurationEstimator.Estimate("あ", "CoeFont", "x", 100));
    }

    [Fact]
    public void EmptyOrUnpronounceableInputIsNotEstimated()
    {
        Assert.Null(VoiceDurationEstimator.Estimate("", "AquesTalk", "f1", 100));
        Assert.Null(VoiceDurationEstimator.Estimate("、。", "AquesTalk", "f1", 100));
    }

    [Fact]
    public void StaysCloseToMeasuredPilotValues()
    {
        // VoiceLength measured by running the pilot project in YMM4; independent
        // of the fit.
        AssertClose("あ", 0.182, 0.05);
        AssertClose("はじめまして", 0.932, 0.08);
        AssertClose("あ、い。う", 1.1945, 0.10);
        AssertClose("あっか", 0.50075, 0.06);
    }

    private static void AssertClose(string hatsuon, double measuredSeconds, double tolerance)
    {
        var estimated = VoiceDurationEstimator.Estimate(hatsuon, "AquesTalk", "f1", 100);
        Assert.NotNull(estimated);
        Assert.True(
            Math.Abs(estimated.Value - measuredSeconds) <= tolerance,
            $"{hatsuon}: estimated {estimated.Value:F4}s, measured {measuredSeconds:F4}s");
    }
}
