namespace ClinicScheduler.Core.Services;

/// <param name="DoctorId">Optional: when null the system picks any suitable free doctor.</param>
public sealed record BookingRequest(string PatientName, string ProcedureCode, DateTime Start, int? DoctorId = null);
