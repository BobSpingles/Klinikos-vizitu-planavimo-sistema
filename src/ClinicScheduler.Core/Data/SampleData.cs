using ClinicScheduler.Core.Models;
using ClinicScheduler.Core.Security;

namespace ClinicScheduler.Core.Data;

public sealed record SeedData(
    IReadOnlyList<Clinic> Clinics,
    IReadOnlyList<Procedure> Procedures,
    IReadOnlyList<Doctor> Doctors,
    IReadOnlyList<Room> Rooms);

/// <summary>
/// Pre-seeded clinics (tenants) and demo logins. Clinics 1 and 2 are the demo clinics;
/// clinic 3 mirrors the Stage I quality-test setup (5 doctors, 6 rooms, 8 procedure types).
/// </summary>
public static class SampleData
{
    public const string DemoAdminPassword = "Admin123!";
    public const string DemoRegistrarPassword = "Reg12345!";

    private static readonly DayOfWeek[] Weekdays =
    {
        DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday
    };

    private static readonly DayOfWeek[] MondayToSaturday =
    {
        DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday
    };

    private static readonly DayOfWeek[] WednesdayToSunday =
    {
        DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday
    };

    public static InMemoryClinicStore CreateStore()
    {
        var seed = Build();
        return new InMemoryClinicStore(seed.Clinics, seed.Doctors, seed.Rooms, seed.Procedures);
    }

    public static SeedData Build()
    {
        var clinics = new[]
        {
            new Clinic(1, "Saulės klinika"),
            new Clinic(2, "Šilo klinika"),
            new Clinic(3, "Testavimo klinika"),
        };

        var procedures = new[]
        {
            // Clinic 1
            new Procedure(1, "CONSULT", "Konsultacija", 30),
            new Procedure(1, "XRAY", "Rentgenas", 20),
            new Procedure(1, "ULTRASOUND", "Echoskopija", 40),
            // Clinic 2
            new Procedure(2, "CONSULT", "Konsultacija", 30),
            new Procedure(2, "XRAY", "Rentgenas", 20),
            // Clinic 3 (8 procedure types)
            new Procedure(3, "CONSULT", "Konsultacija", 30),
            new Procedure(3, "XRAY", "Rentgenas", 20),
            new Procedure(3, "ULTRASOUND", "Echoskopija", 40),
            new Procedure(3, "ECG", "EKG", 20),
            new Procedure(3, "BLOOD", "Kraujo tyrimas", 15),
            new Procedure(3, "VACCINE", "Vakcinacija", 15),
            new Procedure(3, "PHYSIO", "Fizioterapija", 45),
            new Procedure(3, "DERM", "Dermatologo apžiūra", 30),
        };

        var doctors = new[]
        {
            // Clinic 1
            new Doctor(101, 1, "Petras Petraitis", new[] { "CONSULT" }, Weekdays, TimeSpan.FromHours(9), TimeSpan.FromHours(17)),
            new Doctor(102, 1, "Arturas Vožtuvas", new[] { "CONSULT", "XRAY" }, MondayToSaturday, TimeSpan.FromHours(10), TimeSpan.FromHours(18)),
            new Doctor(103, 1, "Rūta Jankauskaitė", new[] { "ULTRASOUND" },
                new[] { DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday }, TimeSpan.FromHours(8), TimeSpan.FromHours(14)),
            // Clinic 2
            new Doctor(201, 2, "Jonas Jonaitis", new[] { "CONSULT" }, Weekdays, TimeSpan.FromHours(8), TimeSpan.FromHours(16)),
            new Doctor(202, 2, "Ona Onaitė", new[] { "CONSULT", "XRAY" }, WednesdayToSunday, TimeSpan.FromHours(9), TimeSpan.FromHours(17)),
            // Clinic 3 (5 doctors)
            new Doctor(301, 3, "Daktaras Pirmas", new[] { "CONSULT", "VACCINE", "BLOOD" }, Weekdays, TimeSpan.FromHours(8), TimeSpan.FromHours(18)),
            new Doctor(302, 3, "Daktaras Antras", new[] { "CONSULT", "DERM" }, Weekdays, TimeSpan.FromHours(8), TimeSpan.FromHours(18)),
            new Doctor(303, 3, "Daktaras Trečias", new[] { "XRAY", "ULTRASOUND" }, Weekdays, TimeSpan.FromHours(8), TimeSpan.FromHours(18)),
            new Doctor(304, 3, "Daktaras Ketvirtas", new[] { "ECG", "BLOOD", "VACCINE" }, Weekdays, TimeSpan.FromHours(8), TimeSpan.FromHours(18)),
            new Doctor(305, 3, "Daktaras Penktas", new[] { "PHYSIO", "CONSULT" }, Weekdays, TimeSpan.FromHours(8), TimeSpan.FromHours(18)),
        };

        var rooms = new[]
        {
            // Clinic 1
            new Room(11, 1, "Kab. 3002", new[] { "CONSULT" }),
            new Room(12, 1, "Kab. 3003", new[] { "CONSULT" }),
            new Room(13, 1, "Rentgeno kab.", new[] { "XRAY" }),
            new Room(14, 1, "Echoskopijos kab.", new[] { "ULTRASOUND" }),
            // Clinic 2
            new Room(21, 2, "Kab. 1", new[] { "CONSULT" }),
            new Room(22, 2, "Rentgeno kab.", new[] { "XRAY" }),
            // Clinic 3 (6 rooms)
            new Room(31, 3, "Kab. 1", new[] { "CONSULT", "DERM", "VACCINE" }),
            new Room(32, 3, "Kab. 2", new[] { "CONSULT", "DERM", "PHYSIO" }),
            new Room(33, 3, "Rentgeno kab.", new[] { "XRAY" }),
            new Room(34, 3, "Echoskopijos kab.", new[] { "ULTRASOUND" }),
            new Room(35, 3, "Procedūrų kab.", new[] { "ECG", "BLOOD", "VACCINE" }),
            new Room(36, 3, "Fizioterapijos kab.", new[] { "PHYSIO" }),
        };

        return new SeedData(clinics, procedures, doctors, rooms);
    }

    /// <summary>Demo logins: one admin and one registrar per demo clinic, one admin for the test clinic.</summary>
    public static IReadOnlyList<AppUser> CreateUsers()
    {
        var admin = PasswordHasher.Hash(DemoAdminPassword);
        var registrar = PasswordHasher.Hash(DemoRegistrarPassword);

        return new[]
        {
            new AppUser(1, 1, "admin1@saules.lt", admin, UserRole.Admin),
            new AppUser(2, 1, "reg1@saules.lt", registrar, UserRole.Registrar),
            new AppUser(3, 2, "admin2@silo.lt", admin, UserRole.Admin),
            new AppUser(4, 2, "reg2@silo.lt", registrar, UserRole.Registrar),
            new AppUser(5, 3, "admin3@test.lt", admin, UserRole.Admin),
        };
    }
}
