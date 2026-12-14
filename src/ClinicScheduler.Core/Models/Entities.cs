namespace ClinicScheduler.Core.Models;

/// <summary>A tenant. Every other entity belongs to exactly one clinic.</summary>
public sealed record Clinic(int Id, string Name);

/// <summary>A kind of visit offered by a clinic (e.g. consultation, X-ray) with a fixed duration.</summary>
public sealed record Procedure(int ClinicId, string Code, string Name, int DurationMinutes);

public sealed record Doctor(
    int Id,
    int ClinicId,
    string Name,
    IReadOnlyCollection<string> ProcedureCodes,
    IReadOnlyCollection<DayOfWeek> WorkDays,
    TimeSpan WorkStart,
    TimeSpan WorkEnd)
{
    public bool Performs(string procedureCode) =>
        ProcedureCodes.Any(c => string.Equals(c, procedureCode, StringComparison.OrdinalIgnoreCase));

    /// <summary>Working-hours rule: the whole visit must fit inside one working day.</summary>
    public bool WorksAt(DateTime start, DateTime end) =>
        start.Date == end.Date
        && WorkDays.Contains(start.DayOfWeek)
        && start.TimeOfDay >= WorkStart
        && end.TimeOfDay <= WorkEnd;
}

public sealed record Room(
    int Id,
    int ClinicId,
    string Name,
    IReadOnlyCollection<string> ProcedureCodes)
{
    public bool Supports(string procedureCode) =>
        ProcedureCodes.Any(c => string.Equals(c, procedureCode, StringComparison.OrdinalIgnoreCase));
}

public sealed record Appointment(
    int Id,
    int ClinicId,
    string PatientName,
    int DoctorId,
    int RoomId,
    string ProcedureCode,
    DateTime Start,
    DateTime End)
{
    /// <summary>Half-open interval overlap: back-to-back visits (10:00-10:30, 10:30-11:00) do not overlap.</summary>
    public bool Overlaps(DateTime otherStart, DateTime otherEnd) => Start < otherEnd && otherStart < End;
}

/// <summary>A concrete bookable (or already booked) combination of time, doctor and room.</summary>
public sealed record SlotOption(
    DateTime Start,
    DateTime End,
    int DoctorId,
    string DoctorName,
    int RoomId,
    string RoomName,
    string ProcedureName);

/// <summary>Read model for schedule views.</summary>
public sealed record ScheduleEntry(
    int AppointmentId,
    DateTime Start,
    DateTime End,
    string PatientName,
    string ProcedureCode,
    string DoctorName,
    string RoomName,
    string ProcedureName);

/// <summary>Per-clinic (tenant) configuration. Changing it affects only that clinic.</summary>
public sealed record ClinicSettings(int ClinicId, int MaxDaysAhead)
{
    public const int DefaultMaxDaysAhead = 90;
    public const int MinAllowedMaxDaysAhead = 1;
    public const int MaxAllowedMaxDaysAhead = 365;

    public static ClinicSettings Default(int clinicId) => new ClinicSettings(clinicId, DefaultMaxDaysAhead);
}

public enum UserRole
{
    /// <summary>Can book, cancel and change the clinic's settings.</summary>
    Admin,

    /// <summary>Can book and view, but cannot cancel appointments or change settings.</summary>
    Registrar,
}

/// <summary>A login account. It always belongs to exactly one clinic.</summary>
public sealed record AppUser(int Id, int ClinicId, string Email, string PasswordHash, UserRole Role);
