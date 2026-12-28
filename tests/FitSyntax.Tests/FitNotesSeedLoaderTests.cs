using FitSyntax.Services;
using Xunit;

namespace FitSyntax.Tests;

public sealed class FitNotesSeedLoaderTests
{
    [Theory]
    [InlineData(85, "lbs", 8, "PR: 85lb × 8")]
    [InlineData(62.5, "kg", 5, "PR: 62.5kg × 5")]
    [InlineData(0, "lbs", 12, "PR: BW × 12")]
    public void FormatPrLabelFormatsExpectedOutput(double weight, string unit, int reps, string expected)
    {
        Assert.Equal(expected, FitNotesSeedLoader.FormatPrLabel(weight, unit, reps));
    }

    [Theory]
    [InlineData(70, 12, "70 × 12")]
    [InlineData(0, 15, "BW × 15")]
    public void FormatPrevSummaryFormatsExpectedOutput(double weight, int reps, string expected)
    {
        Assert.Equal(expected, FitNotesSeedLoader.FormatPrevSummary(weight, reps));
    }

    [Fact]
    public void FormatRelativeLastDoneFormatsTodayAndDaysAgo()
    {
        var today = new DateTime(2026, 12, 28);
        Assert.Equal("Today", FitNotesSeedLoader.FormatRelativeLastDone(today, today));
        Assert.Equal("1d ago", FitNotesSeedLoader.FormatRelativeLastDone(today.AddDays(-1), today));
        Assert.Equal("12d ago", FitNotesSeedLoader.FormatRelativeLastDone(today.AddDays(-12), today));
        Assert.Equal("Nov 1", FitNotesSeedLoader.FormatRelativeLastDone(new DateTime(2026, 11, 1), today));
    }
}
