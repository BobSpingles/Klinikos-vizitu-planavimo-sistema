using ClinicScheduler.Core.Services;
using Xunit;

namespace ClinicScheduler.Tests;

public class TenantIsolationTests
{
    [Fact]
    public void OtherClinic_CannotSeeOrCancelAppointment_AndOriginalStaysIntact()
    {
        var store = TestFixtures.SingleDoctorStore();
        var clinicA = new BookingService(1, store, TestFixtures.Clock());
        var clinicB = new BookingService(2, store, TestFixtures.Clock());
        var booked = clinicA.Book(new BookingRequest("Patient of A", "CONSULT", TestFixtures.NextMonday10, 101));

        var scheduleSeenByB = clinicB.GetSchedule(TestFixtures.NextMonday10);
        var cancelByB = clinicB.Cancel(booked.Appointment!.Id);

        Assert.Empty(scheduleSeenByB);
        Assert.False(cancelByB.Success);
        Assert.Single(clinicA.GetSchedule(TestFixtures.NextMonday10)); // still there
        Assert.Equal("Patient of A", clinicA.GetSchedule(TestFixtures.NextMonday10)[0].PatientName);
    }

    [Fact]
    public void OtherClinic_CannotBookUsingForeignDoctor()
    {
        var store = TestFixtures.SingleDoctorStore();
        var clinicB = new BookingService(2, store, TestFixtures.Clock());

        var result = clinicB.Book(new BookingRequest("Patient of B", "CONSULT", TestFixtures.NextMonday10, 101)); // 101 belongs to clinic 1

        Assert.Equal(BookingStatus.Invalid, result.Status);
        Assert.Contains(Messages.UnknownDoctor(101), result.Errors);
        Assert.Empty(clinicB.GetSchedule(TestFixtures.NextMonday10));
    }

    [Fact]
    public void SameTimeSlot_CanBeBookedIndependentlyInBothClinics()
    {
        var store = TestFixtures.SingleDoctorStore();
        var clinicA = new BookingService(1, store, TestFixtures.Clock());
        var clinicB = new BookingService(2, store, TestFixtures.Clock());

        var a = clinicA.Book(new BookingRequest("Patient of A", "CONSULT", TestFixtures.NextMonday10, 101));
        var b = clinicB.Book(new BookingRequest("Patient of B", "CONSULT", TestFixtures.NextMonday10, 201));

        Assert.Equal(BookingStatus.Confirmed, a.Status);
        Assert.Equal(BookingStatus.Confirmed, b.Status); // clinic A's booking must not block clinic B
        Assert.Equal(1, store.GetAppointments(1).Count);
        Assert.Equal(1, store.GetAppointments(2).Count);
    }
}
