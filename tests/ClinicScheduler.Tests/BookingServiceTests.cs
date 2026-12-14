using ClinicScheduler.Core.Data;
using ClinicScheduler.Core.Services;
using Xunit;

namespace ClinicScheduler.Tests;

public class BookingServiceTests
{
    private static BookingService ClinicA(InMemoryClinicStore store) =>
        new BookingService(1, store, TestFixtures.Clock());

    private static BookingRequest Consult(string patient, DateTime start, int? doctorId = 101) =>
        new BookingRequest(patient, "CONSULT", start, doctorId);

    // ---------- normal case ----------

    [Fact]
    public void Book_FreeSlot_IsConfirmedWithCorrectDoctorRoomAndEndTime()
    {
        var store = TestFixtures.SingleDoctorStore();

        var result = ClinicA(store).Book(Consult("Jonas Kazlauskas", TestFixtures.NextMonday10));

        Assert.Equal(BookingStatus.Confirmed, result.Status);
        Assert.Equal(101, result.Appointment!.DoctorId);
        Assert.Equal(11, result.Appointment.RoomId);
        Assert.Equal(new DateTime(2026, 11, 23, 10, 0, 0), result.Appointment.Start);
        Assert.Equal(new DateTime(2026, 11, 23, 10, 30, 0), result.Appointment.End); // consultation = 30 min
        Assert.Single(ClinicA(store).GetSchedule(TestFixtures.NextMonday10));
    }

    [Fact]
    public void Book_WithoutDoctor_PicksFreeDoctorAndFreeRoom()
    {
        var store = TestFixtures.TwoDoctorStore(clinic1Rooms: 2);
        var service = ClinicA(store);
        service.Book(Consult("First Patient", TestFixtures.NextMonday10, doctorId: 101));

        var result = service.Book(Consult("Second Patient", TestFixtures.NextMonday10, doctorId: null));

        Assert.Equal(BookingStatus.Confirmed, result.Status);
        Assert.Equal(102, result.Appointment!.DoctorId); // Petras is busy, Arturas takes it
        Assert.Equal(12, result.Appointment.RoomId);     // room 11 is busy
    }

    // ---------- conflict / boundary cases ----------

    [Fact]
    public void Book_DoctorAlreadyBusy_ReturnsConflictWithExactNearestAlternatives()
    {
        var store = TestFixtures.SingleDoctorStore();
        var service = ClinicA(store);
        service.Book(Consult("First Patient", TestFixtures.NextMonday10)); // Petras 10:00-10:30

        var result = service.Book(Consult("Second Patient", TestFixtures.NextMonday10));

        Assert.Equal(BookingStatus.Conflict, result.Status);
        Assert.Equal(Messages.DoctorBusy, result.Errors[0]);
        Assert.Equal(
            new[]
            {
                new DateTime(2026, 11, 23, 10, 30, 0), // right after the first visit ends
                new DateTime(2026, 11, 23, 10, 45, 0),
                new DateTime(2026, 11, 23, 11, 0, 0),
            },
            result.Alternatives.Select(a => a.Start).ToArray());
        Assert.Single(service.GetSchedule(TestFixtures.NextMonday10)); // nothing was double-booked
    }

    [Fact]
    public void Book_RoomOccupiedByOtherDoctor_ReturnsConflictAboutRoom()
    {
        var store = TestFixtures.TwoDoctorStore(clinic1Rooms: 1);
        var service = ClinicA(store);
        service.Book(Consult("First Patient", TestFixtures.NextMonday10, doctorId: 101)); // takes the only room

        var result = service.Book(Consult("Second Patient", TestFixtures.NextMonday10, doctorId: 102));

        Assert.Equal(BookingStatus.Conflict, result.Status);
        Assert.Equal(Messages.NoFreeRoom, result.Errors[0]);
        Assert.Equal(new DateTime(2026, 11, 23, 10, 30, 0), result.Alternatives[0].Start);
        Assert.Equal(102, result.Alternatives[0].DoctorId); // the requested doctor is preferred
    }

    [Fact]
    public void Book_VisitEndingExactlyAtClosingTime_IsAccepted_ButOneStepLaterIsConflict()
    {
        var store = TestFixtures.SingleDoctorStore();
        var service = ClinicA(store);
        var monday = TestFixtures.NextMonday10.Date;

        var endsAtClosing = service.Book(Consult("Patient A", monday.AddHours(16).AddMinutes(30))); // 16:30-17:00
        var endsAfterClosing = service.Book(Consult("Patient B", monday.AddHours(16).AddMinutes(45))); // 16:45-17:15

        Assert.Equal(BookingStatus.Confirmed, endsAtClosing.Status);
        Assert.Equal(BookingStatus.Conflict, endsAfterClosing.Status);
        Assert.Equal(Messages.OutsideWorkingHours, endsAfterClosing.Errors[0]);
    }

    [Fact]
    public void Book_BeforeWorkingHours_SuggestsFirstMomentOfWorkingDay()
    {
        var store = TestFixtures.SingleDoctorStore();

        var result = ClinicA(store).Book(Consult("Early Bird", TestFixtures.NextMonday10.Date.AddHours(8)));

        Assert.Equal(BookingStatus.Conflict, result.Status);
        Assert.Equal(new DateTime(2026, 11, 23, 9, 0, 0), result.Alternatives[0].Start);
    }

    [Fact]
    public void Cancel_FreesTheSlotForAnotherBooking()
    {
        var store = TestFixtures.SingleDoctorStore();
        var service = ClinicA(store);
        var booked = service.Book(Consult("First Patient", TestFixtures.NextMonday10));

        var cancel = service.Cancel(booked.Appointment!.Id);
        var rebooked = service.Book(Consult("Second Patient", TestFixtures.NextMonday10));

        Assert.True(cancel.Success);
        Assert.Equal(BookingStatus.Confirmed, rebooked.Status);
    }

    [Fact]
    public void Book_TwentySimultaneousRequestsForSameSlot_ExactlyOneSucceeds()
    {
        var store = TestFixtures.SingleDoctorStore();
        var results = new BookingResult[20];

        Parallel.For(0, results.Length, i =>
        {
            results[i] = ClinicA(store).Book(Consult($"Patient {i}", TestFixtures.NextMonday10));
        });

        Assert.Equal(1, results.Count(r => r.Status == BookingStatus.Confirmed));
        Assert.Single(ClinicA(store).GetSchedule(TestFixtures.NextMonday10));
    }

    // ---------- error cases ----------

    [Fact]
    public void Book_UnknownProcedureAndUnknownDoctor_ReturnsInvalidWithBothErrors_AndSavesNothing()
    {
        var store = TestFixtures.SingleDoctorStore();
        var service = ClinicA(store);

        var result = service.Book(new BookingRequest("Gitanas Nausėda", "EYE_REMOVAL", TestFixtures.NextMonday10, 999));

        Assert.Equal(BookingStatus.Invalid, result.Status);
        Assert.Contains(Messages.UnknownProcedure("EYE_REMOVAL"), result.Errors);
        Assert.Contains(Messages.UnknownDoctor(999), result.Errors);
        Assert.Empty(service.GetSchedule(TestFixtures.NextMonday10));
    }

    [Fact]
    public void Book_TimeInThePast_ReturnsInvalid()
    {
        var store = TestFixtures.SingleDoctorStore();

        var result = ClinicA(store).Book(Consult("Time Traveller", new DateTime(2026, 11, 10, 10, 0, 0)));

        Assert.Equal(BookingStatus.Invalid, result.Status);
        Assert.Equal(Messages.PastTime, result.Errors.Single());
    }

    [Fact]
    public void Book_EmptyPatientName_ReturnsInvalid()
    {
        var store = TestFixtures.SingleDoctorStore();

        var result = ClinicA(store).Book(Consult("   ", TestFixtures.NextMonday10));

        Assert.Equal(BookingStatus.Invalid, result.Status);
        Assert.Equal(Messages.PatientNameRequired, result.Errors.Single());
    }

    // ---------- nearest slot, upcoming list, weekends ----------

    [Fact]
    public void FindNearestSlot_ReturnsFirstFreeQuarterHour_AndSkipsBookedTime()
    {
        var store = TestFixtures.SingleDoctorStore();
        var service = ClinicA(store);

        var first = service.FindNearestSlot("CONSULT", null);
        service.Book(Consult("Patient", first!.Start, doctorId: null));
        var second = service.FindNearestSlot("CONSULT", null);

        Assert.Equal(new DateTime(2026, 11, 16, 9, 0, 0), first.Start); // "now" is Monday 08:00, doctor starts at 09:00
        Assert.Equal(new DateTime(2026, 11, 16, 9, 30, 0), second!.Start); // 09:00-09:30 is taken
    }

    [Fact]
    public void GetUpcoming_ReturnsAppointmentsSortedFromEarliestToLatest()
    {
        var store = TestFixtures.SingleDoctorStore();
        var service = ClinicA(store);
        service.Book(Consult("Later", new DateTime(2026, 12, 1, 10, 0, 0)));
        service.Book(Consult("Earlier", TestFixtures.NextMonday10));

        var upcoming = service.GetUpcoming();

        Assert.Equal(new[] { "Earlier", "Later" }, upcoming.Select(e => e.PatientName).ToArray());
    }

    [Fact]
    public void Book_OnSaturdayWhenDoctorWorksOnlyWeekdays_SuggestsNextMonday()
    {
        var store = TestFixtures.SingleDoctorStore();
        var saturday = new DateTime(2026, 11, 21, 10, 0, 0);

        var result = ClinicA(store).Book(Consult("Patient", saturday));

        Assert.Equal(BookingStatus.Conflict, result.Status);
        Assert.Equal(Messages.OutsideWorkingHours, result.Errors[0]);
        Assert.Equal(new DateTime(2026, 11, 23, 9, 0, 0), result.Alternatives[0].Start);
    }

    [Fact]
    public void Book_OnSaturdayWithWeekendDoctorFromSampleData_IsConfirmed()
    {
        var store = SampleData.CreateStore();

        var result = ClinicA(store).Book(
            new BookingRequest("Patient", "CONSULT", new DateTime(2026, 11, 21, 11, 0, 0), 102)); // Arturas works Mon-Sat

        Assert.Equal(BookingStatus.Confirmed, result.Status);
        Assert.Equal(102, result.Appointment!.DoctorId);
    }
}
