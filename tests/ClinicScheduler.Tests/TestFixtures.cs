using ClinicScheduler.Core.Abstractions;
using ClinicScheduler.Core.Data;
using ClinicScheduler.Core.Models;

namespace ClinicScheduler.Tests;

internal sealed class FixedClock : IClock
{
    public FixedClock(DateTime now) => Now = now;
    public DateTime Now { get; }
}

/// <summary>Small, fully known data sets so tests can assert exact results.</summary>
internal static class TestFixtures
{
    /// <summary>"Today" for all tests: Monday 2026-11-16 08:00.</summary>
    public static readonly DateTime Now = new DateTime(2026, 11, 16, 8, 0, 0);

    /// <summary>Monday 2026-11-23 10:00 (a working day in the future).</summary>
    public static readonly DateTime NextMonday10 = new DateTime(2026, 11, 23, 10, 0, 0);

    private static readonly DayOfWeek[] Weekdays =
    {
        DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday
    };

    public static FixedClock Clock() => new FixedClock(Now);

    /// <summary>Clinic 1: Petras (101) + one consultation room. Clinic 2: Jonas (201) + one room.</summary>
    public static InMemoryClinicStore SingleDoctorStore() => Build(new[] { Petras() }, clinic1Rooms: 1);

    /// <summary>Clinic 1: Petras (101) and Arturas (102) with the given number of rooms. Clinic 2 as above.</summary>
    public static InMemoryClinicStore TwoDoctorStore(int clinic1Rooms) =>
        Build(new[] { Petras(), Arturas() }, clinic1Rooms);

    private static Doctor Petras() =>
        new Doctor(101, 1, "Petras Petraitis", new[] { "CONSULT" }, Weekdays, TimeSpan.FromHours(9), TimeSpan.FromHours(17));

    private static Doctor Arturas() =>
        new Doctor(102, 1, "Arturas Vožtuvas", new[] { "CONSULT" }, Weekdays, TimeSpan.FromHours(9), TimeSpan.FromHours(17));

    private static InMemoryClinicStore Build(IEnumerable<Doctor> clinic1Doctors, int clinic1Rooms)
    {
        var clinics = new[] { new Clinic(1, "Clinic A"), new Clinic(2, "Clinic B") };

        var procedures = new[]
        {
            new Procedure(1, "CONSULT", "Consultation", 30),
            new Procedure(2, "CONSULT", "Consultation", 30),
        };

        var doctors = clinic1Doctors.Concat(new[]
        {
            new Doctor(201, 2, "Jonas Jonaitis", new[] { "CONSULT" }, Weekdays, TimeSpan.FromHours(9), TimeSpan.FromHours(17)),
        }).ToList();

        var rooms = Enumerable.Range(0, clinic1Rooms)
            .Select(i => new Room(11 + i, 1, $"Room {i + 1}", new[] { "CONSULT" }))
            .Concat(new[] { new Room(21, 2, "Room 1", new[] { "CONSULT" }) })
            .ToList();

        return new InMemoryClinicStore(clinics, doctors, rooms, procedures);
    }
}
