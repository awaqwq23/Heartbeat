using Heartbeat.Server.Services;

namespace Heartbeat.Server.Tests.Services;

public sealed class MoodReflectionScheduleTests
{
    private static readonly TimeZoneInfo ChinaTime = TimeZoneInfo.CreateCustomTimeZone(
        "Heartbeat-China-Test",
        TimeSpan.FromHours(8),
        "Heartbeat China Test Time",
        "Heartbeat China Test Time");

    [Theory]
    [InlineData("2026-07-28T08:05:00Z", "2026-07-28", 16)]
    [InlineData("2026-07-28T12:09:00Z", "2026-07-28", 20)]
    [InlineData("2026-07-28T16:03:00Z", "2026-07-28", 24)]
    public void GetDueSlot_MapsLocalScheduleToReflectionDate(
        string utcText, string expectedDate, int expectedSlot)
    {
        var result = MoodReflectionService.GetDueSlot(
            DateTimeOffset.Parse(utcText),
            ChinaTime,
            graceMinutes: 10);

        Assert.NotNull(result);
        Assert.Equal(DateOnly.Parse(expectedDate), result.Value.Date);
        Assert.Equal(expectedSlot, result.Value.Slot);
    }

    [Theory]
    [InlineData("2026-07-28T08:10:00Z")]
    [InlineData("2026-07-28T11:59:59Z")]
    [InlineData("2026-07-28T16:10:00Z")]
    public void GetDueSlot_ReturnsNullOutsideGraceWindow(string utcText)
    {
        var result = MoodReflectionService.GetDueSlot(
            DateTimeOffset.Parse(utcText),
            ChinaTime,
            graceMinutes: 10);

        Assert.Null(result);
    }

    [Theory]
    [InlineData(16, "2026-07-27T22:00:00Z", "2026-07-28T08:00:00Z")]
    [InlineData(20, "2026-07-27T22:00:00Z", "2026-07-28T12:00:00Z")]
    [InlineData(24, "2026-07-27T22:00:00Z", "2026-07-28T16:00:00Z")]
    public void GetWindow_UsesCumulativeWindowBeginningAtSix(
        int slot, string expectedStart, string expectedEnd)
    {
        var result = MoodReflectionService.GetWindow(
            new DateOnly(2026, 7, 28),
            slot,
            ChinaTime);

        Assert.Equal(DateTimeOffset.Parse(expectedStart), result.Start);
        Assert.Equal(DateTimeOffset.Parse(expectedEnd), result.End);
    }
}
