using ClinicScheduler.Core.Models;

namespace ClinicScheduler.Api.Endpoints;

public sealed record LoginRequest(string? Email, string? Password);

public sealed record LoginResponse(string Token, DateTime ExpiresUtc, string Role, int ClinicId);

/// <summary>Note: there is deliberately no clinic id here - the clinic always comes from the token.</summary>
public sealed record BookAppointmentRequest(string? PatientName, string? ProcedureCode, DateTime Start, int? DoctorId);

public sealed record BookingResponse(
    string Status,
    Appointment? Appointment,
    SlotOption? Slot,
    IReadOnlyList<string> Errors,
    IReadOnlyList<SlotOption> Alternatives);

public sealed record UpdateSettingsRequest(int MaxDaysAhead);
