using ClinicScheduler.Core.Abstractions;
using ClinicScheduler.Core.Services;
using ClinicScheduler.Core.Services.Rules;
using Xunit;

namespace ClinicScheduler.Tests;

/// <summary>Design-choice tests: rules are pluggable (open/closed) and the storage race is handled.</summary>
public class BookingRulesTests
{
    private sealed class NoSundayRule : IBookingRule
    {
        public const string Message = "Sekmadieniais vizitai nepriimami.";

        public string? Check(BookingContext context) =>
            context.Request.Start.DayOfWeek == DayOfWeek.Sunday ? Message : null;
    }

    [Fact]
    public void NewRule_CanBeAddedWithoutChangingBookingServiceOrExistingRules()
    {
        var store = TestFixtures.SingleDoctorStore();
        var rules = BookingService.DefaultRules().Append(new NoSundayRule()).ToList();
        var service = new BookingService(1, store, TestFixtures.Clock(), rules);

        var sunday = service.Book(new BookingRequest("Patient", "CONSULT", new DateTime(2026, 11, 22, 10, 0, 0), 101));
        var past = service.Book(new BookingRequest("Patient", "CONSULT", new DateTime(2026, 11, 10, 10, 0, 0), 101));
        var monday = service.Book(new BookingRequest("Patient", "CONSULT", TestFixtures.NextMonday10, 101));

        Assert.Equal(BookingStatus.Invalid, sunday.Status);
        Assert.Contains(NoSundayRule.Message, sunday.Errors);        // the new rule works
        Assert.Contains(Messages.PastTime, past.Errors);              // the old rules still work
        Assert.Equal(BookingStatus.Confirmed, monday.Status);
    }

    [Fact]
    public void WhenStorageRejectsTheSaveBecauseAnotherProcessWon_ResultIsConflictWithFreshAlternatives()
    {
        var inner = TestFixtures.SingleDoctorStore();
        var service = new BookingService(1, new RacingStore(inner), TestFixtures.Clock());

        var result = service.Book(new BookingRequest("Loser of the race", "CONSULT", TestFixtures.NextMonday10, 101));

        Assert.Equal(BookingStatus.Conflict, result.Status);
        Assert.Equal(Messages.SlotJustTaken, result.Errors[0]);
        Assert.Equal(
            new[]
            {
                new DateTime(2026, 11, 23, 10, 30, 0),
                new DateTime(2026, 11, 23, 10, 45, 0),
                new DateTime(2026, 11, 23, 11, 0, 0),
            },
            result.Alternatives.Select(a => a.Start).ToArray());
        var stored = inner.GetAppointments(1);
        Assert.Single(stored);                       // exactly one booking exists...
        Assert.Equal("Kitas procesas", stored[0].PatientName); // ...and it is the winner's
    }
}
