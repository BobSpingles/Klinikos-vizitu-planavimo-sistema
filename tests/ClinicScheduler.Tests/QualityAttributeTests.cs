using ClinicScheduler.Core.Data;
using ClinicScheduler.Core.Models;
using ClinicScheduler.Core.Services;
using Xunit;
using Xunit.Abstractions;

namespace ClinicScheduler.Tests;

/// <summary>
/// Quality attribute from Stage I: "correct operation".
/// Setup: 100 booking requests for 5 doctors, 6 rooms and 8 procedure types (clinic 3), squeezed into
/// three mornings so that many requests collide. A fixed random seed makes the run repeatable.
/// Success criteria: 0 overlapping bookings, 100 % of saved bookings obey the rules,
/// every conflict offers valid alternatives, every invalid input returns an error message.
/// </summary>
public class QualityAttributeTests
{
    private const int ClinicId = 3;
    private readonly ITestOutputHelper _output;

    public QualityAttributeTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void HundredRequests_ProduceNoOverlaps_ValidBookings_AndValidAlternatives()
    {
        var store = SampleData.CreateStore();
        var service = new BookingService(ClinicId, store, TestFixtures.Clock());
        var procedures = store.GetProcedures(ClinicId);
        var random = new Random(42);
        var mornings = new[] { new DateTime(2026, 11, 17), new DateTime(2026, 11, 18), new DateTime(2026, 11, 19) };

        var confirmed = 0;
        var conflicts = 0;
        var invalid = 0;
        var invalidAlternatives = 0;
        var conflictsWithoutAlternatives = 0;

        for (var i = 0; i < 100; i++)
        {
            var procedure = procedures[random.Next(procedures.Count)];
            var start = mornings[random.Next(mornings.Length)].AddMinutes(8 * 60 + 15 * random.Next(16)); // 08:00-11:45
            var result = service.Book(new BookingRequest($"Pacientas {i}", procedure.Code, start, null));

            if (result.Status == BookingStatus.Confirmed)
            {
                confirmed++;
            }
            else if (result.Status == BookingStatus.Conflict)
            {
                conflicts++;
                if (result.Alternatives.Count == 0)
                {
                    conflictsWithoutAlternatives++;
                }

                invalidAlternatives += result.Alternatives.Count(a => !IsValidFreeSlot(store, procedure.Code, a));
            }
            else
            {
                invalid++;
            }
        }

        var appointments = store.GetAppointments(ClinicId);
        var overlaps = CountOverlaps(appointments, a => a.DoctorId) + CountOverlaps(appointments, a => a.RoomId);
        var ruleViolations = appointments.Count(a => !ObeysRules(store, a));

        _output.WriteLine($"Requests: 100 | confirmed: {confirmed} | conflicts: {conflicts} | invalid: {invalid}");
        _output.WriteLine($"Overlapping bookings: {overlaps} | rule violations: {ruleViolations}");
        _output.WriteLine($"Conflicts without alternatives: {conflictsWithoutAlternatives} | invalid alternatives: {invalidAlternatives}");

        Assert.Equal(100, confirmed + conflicts + invalid);
        Assert.True(confirmed > 0 && conflicts > 0); // the run really exercised both outcomes
        Assert.Equal(confirmed, appointments.Count);
        Assert.Equal(0, overlaps);
        Assert.Equal(0, ruleViolations);
        Assert.Equal(0, conflictsWithoutAlternatives);
        Assert.Equal(0, invalidAlternatives);
    }

    [Fact]
    public void InvalidInput_AlwaysReturnsAnErrorMessage_AndSavesNothing()
    {
        var store = SampleData.CreateStore();
        var service = new BookingService(ClinicId, store, TestFixtures.Clock());
        var monday = new DateTime(2026, 11, 23, 10, 0, 0);

        var results = new[]
        {
            service.Book(new BookingRequest("Gitanas Nausėda", "AKIU_ISEMIMAS", monday, 999)),
            service.Book(new BookingRequest("", "CONSULT", monday, null)),
            service.Book(new BookingRequest("Pacientas", "CONSULT", new DateTime(2026, 11, 1, 10, 0, 0), null)),
            service.Book(new BookingRequest("Pacientas", "XRAY", monday, 301)), // doctor 301 does not do X-rays
        };

        Assert.All(results, r => Assert.Equal(BookingStatus.Invalid, r.Status));
        Assert.All(results, r => Assert.True(r.Errors.Count > 0));
        Assert.Empty(store.GetAppointments(ClinicId));
    }

    private static int CountOverlaps(IReadOnlyList<Appointment> appointments, Func<Appointment, int> resource)
    {
        var overlaps = 0;
        foreach (var group in appointments.GroupBy(resource))
        {
            var sorted = group.OrderBy(a => a.Start).ToList();
            for (var i = 0; i + 1 < sorted.Count; i++)
            {
                if (sorted[i].End > sorted[i + 1].Start)
                {
                    overlaps++;
                }
            }
        }

        return overlaps;
    }

    /// <summary>Independent re-check of a saved booking (does not use the planner that created it).</summary>
    private static bool ObeysRules(InMemoryClinicStore store, Appointment a)
    {
        var doctor = store.GetDoctors(ClinicId).Single(d => d.Id == a.DoctorId);
        var room = store.GetRooms(ClinicId).Single(r => r.Id == a.RoomId);
        return doctor.Performs(a.ProcedureCode) && room.Supports(a.ProcedureCode) && doctor.WorksAt(a.Start, a.End);
    }

    /// <summary>Independent check that an offered alternative could really be booked right now.</summary>
    private static bool IsValidFreeSlot(InMemoryClinicStore store, string procedureCode, SlotOption slot)
    {
        var doctor = store.GetDoctors(ClinicId).Single(d => d.Id == slot.DoctorId);
        var room = store.GetRooms(ClinicId).Single(r => r.Id == slot.RoomId);
        var taken = store.GetAppointments(ClinicId)
            .Any(a => (a.DoctorId == slot.DoctorId || a.RoomId == slot.RoomId) && a.Overlaps(slot.Start, slot.End));

        return doctor.Performs(procedureCode) && room.Supports(procedureCode)
            && doctor.WorksAt(slot.Start, slot.End) && !taken;
    }
}
