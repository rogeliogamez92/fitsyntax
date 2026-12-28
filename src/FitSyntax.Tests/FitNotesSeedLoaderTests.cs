using FitSyntax.Services;
using NUnit.Framework;

namespace FitSyntax.Tests;

[TestFixture]
public sealed class FitNotesSeedLoaderTests
{
    [TestCase(85, "lbs", 8, "PR: 85lb × 8")]
    [TestCase(62.5, "kg", 5, "PR: 62.5kg × 5")]
    [TestCase(0, "lbs", 12, "PR: BW × 12")]
    public void FormatPrLabelFormatsExpectedOutput(double weight, string unit, int reps, string expected)
    {
        Assert.That(FitNotesSeedLoader.FormatPrLabel(weight, unit, reps), Is.EqualTo(expected));
    }

    [TestCase(70, 12, "70 × 12")]
    [TestCase(0, 15, "BW × 15")]
    public void FormatPrevSummaryFormatsExpectedOutput(double weight, int reps, string expected)
    {
        Assert.That(FitNotesSeedLoader.FormatPrevSummary(weight, reps), Is.EqualTo(expected));
    }

    [Test]
    public void FormatRelativeLastDoneFormatsTodayAndDaysAgo()
    {
        var today = new DateTime(2026, 12, 28);
        Assert.That(FitNotesSeedLoader.FormatRelativeLastDone(today, today), Is.EqualTo("Today"));
        Assert.That(FitNotesSeedLoader.FormatRelativeLastDone(today.AddDays(-1), today), Is.EqualTo("1d ago"));
        Assert.That(FitNotesSeedLoader.FormatRelativeLastDone(today.AddDays(-12), today), Is.EqualTo("12d ago"));
        Assert.That(FitNotesSeedLoader.FormatRelativeLastDone(new DateTime(2026, 11, 1), today), Is.EqualTo("Nov 1"));
    }
}
