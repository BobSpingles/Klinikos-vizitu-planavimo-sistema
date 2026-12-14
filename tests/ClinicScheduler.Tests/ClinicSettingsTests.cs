using ClinicScheduler.Core.Models;
using ClinicScheduler.Core.Services;
using Xunit;

namespace ClinicScheduler.Tests;

/// <summary>Per-clinic setting "max days ahead": boundary, tenant isolation of the setting, alternatives.</summary>
public class ClinicSettingsTests
{
    // Fixed "now" is Monday 2026-11-16 08:00, so with a 7-day limit the last allowed day is Monday 2026-11-23.

    [Fact]
    public void MaxDaysAhead_LastAllowedDayIsIncluded_AndNextDayIsRejected()
    {
        var store = TestFixtures.SingleDoctorStore();
        store.SaveSettings(new ClinicSettings(1, 7));
        var service = new BookingService(1, store, TestFixtures.Clock());

        var lastAllowedDay = service.Book(new BookingRequest("Patient A", "CONSULT", new DateTime(2026, 11, 23, 10, 0, 0), 101));
        var dayAfter = service.Book(new BookingRequest("Patient B", "CONSULT", new DateTime(2026, 11, 24, 10, 0, 0), 101));

        Assert.Equal(BookingStatus.Confirmed, lastAllowedDay.Status);
        Assert.Equal(BookingStatus.Invalid, dayAfter.Status);
        Assert.Contains(Messages.TooFarAhead(7), dayAfter.Errors);
    }

    [Fact]
    public void ChangingTheSettingOfOneClinic_DoesNotChangeTheResultForTheOtherClinic()
    {
        var store = TestFixtures.SingleDoctorStore();
        store.SaveSettings(new ClinicSettings(1, 7)); // only clinic 1 is restricted
        var thursdayIn10Days = new DateTime(2026, 11, 26, 10, 0, 0);

        var clinicA = new BookingService(1, store, TestFixtures.Clock())
            .Book(new BookingRequest("Patient of A", "CONSULT", thursdayIn10Days, 101));
        var clinicB = new BookingService(2, store, TestFixtures.Clock())
            .Book(new BookingRequest("Patient of B", "CONSULT", thursdayIn10Days, 201));

        Assert.Equal(BookingStatus.Invalid, clinicA.Status);
        Assert.Equal(BookingStatus.Confirmed, clinicB.Status);
        Assert.Equal(90, store.GetSettings(2).MaxDaysAhead); // clinic B keeps the default
    }

    [Fact]
    public void Alternatives_AreNeverOfferedBeyondTheBookingHorizon()
    {
        var store = TestFixtures.SingleDoctorStore();
        store.SaveSettings(new ClinicSettings(1, 7));
        var service = new BookingService(1, store, TestFixtures.Clock());
        var lastSlotOfLastDay = new DateTime(2026, 11, 23, 16, 30, 0);
        service.Book(new BookingRequest("First", "CONSULT", lastSlotOfLastDay, 101));

        var result = service.Book(new BookingRequest("Second", "CONSULT", lastSlotOfLastDay, 101));

        Assert.Equal(BookingStatus.Conflict, result.Status);
        Assert.Empty(result.Alternatives); // the next working day is already outside the 7-day limit
    }

    [Fact]
    public void UpdateMaxDaysAhead_RejectsValuesOutsideTheAllowedRange_AndSavesValidOnes()
    {
        var store = TestFixtures.SingleDoctorStore();
        var settings = new ClinicSettingsService(1, store);

        var tooSmall = settings.UpdateMaxDaysAhead(0);
        var tooBig = settings.UpdateMaxDaysAhead(366);
        var valid = settings.UpdateMaxDaysAhead(30);

        Assert.False(tooSmall.Success);
        Assert.Equal(Messages.InvalidMaxDays, tooBig.Error);
        Assert.True(valid.Success);
        Assert.Equal(30, store.GetSettings(1).MaxDaysAhead);
    }
}
