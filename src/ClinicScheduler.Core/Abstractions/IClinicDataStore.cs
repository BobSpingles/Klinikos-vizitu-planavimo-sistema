using ClinicScheduler.Core.Models;

namespace ClinicScheduler.Core.Abstractions;

/// <summary>
/// Storage abstraction. Every tenant-owned query takes the clinic id and only ever
/// returns / changes rows of that clinic, so isolation does not depend on the caller.
/// </summary>
public interface IClinicDataStore
{
    IReadOnlyList<Clinic> GetClinics();

    IReadOnlyList<Doctor> GetDoctors(int clinicId);
    IReadOnlyList<Room> GetRooms(int clinicId);
    IReadOnlyList<Procedure> GetProcedures(int clinicId);
    Procedure? GetProcedure(int clinicId, string code);

    IReadOnlyList<Appointment> GetAppointments(int clinicId);
    Appointment? GetAppointment(int clinicId, int appointmentId);

    /// <summary>
    /// Stores the appointment under its ClinicId and returns it with a generated Id.
    /// Throws <see cref="SlotUnavailableException"/> when the storage itself rejects an overlapping
    /// doctor/room booking (e.g. the database constraint hit by a concurrent request).
    /// </summary>
    Appointment AddAppointment(Appointment appointment);

    bool RemoveAppointment(int clinicId, int appointmentId);

    /// <summary>The clinic's settings, or <see cref="ClinicSettings.Default"/> when none were saved.</summary>
    ClinicSettings GetSettings(int clinicId);

    void SaveSettings(ClinicSettings settings);
}
