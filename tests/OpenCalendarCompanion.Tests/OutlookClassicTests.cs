using Xunit;

namespace OpenCalendarCompanion.Tests;

public class OutlookClassicTests
{
    static readonly DateTime Start = new(2026, 12, 2, 9, 0, 0);
    static readonly DateTime End = new(2026, 12, 2, 9, 30, 0);

    [Fact]
    public void FindsMatchingAppointmentIncludingSmallClockDifference()
    {
        var wanted = new AppointmentCandidate("", "Design review", Start, End, false);
        var candidates = new[]
        {
            new AppointmentCandidate("other", "Design review", Start.AddHours(1), End.AddHours(1), false),
            new AppointmentCandidate("matching", "design review", Start.AddSeconds(30), End.AddSeconds(30), false),
        };
        Assert.Equal("matching", OutlookClassic.FindMatch(candidates, wanted));
    }

    [Fact]
    public void DoesNotOpenDifferentDurationOrAllDayAppointment()
    {
        var wanted = new AppointmentCandidate("", "Design review", Start, End, false);
        var candidates = new[]
        {
            new AppointmentCandidate("longer", "Design review", Start, End.AddHours(1), false),
            new AppointmentCandidate("all-day", "Design review", Start, End, true),
        };
        Assert.Null(OutlookClassic.FindMatch(candidates, wanted));
    }

    [Fact]
    public void RejectsAmbiguousAppointments()
    {
        var wanted = new AppointmentCandidate("", "Design review", Start, End, false);
        var candidates = new[]
        {
            new AppointmentCandidate("first", "Design review", Start, End, false),
            new AppointmentCandidate("second", "Design review", Start, End, false),
        };
        Assert.Throws<InvalidOperationException>(() => OutlookClassic.FindMatch(candidates, wanted));
    }
}
