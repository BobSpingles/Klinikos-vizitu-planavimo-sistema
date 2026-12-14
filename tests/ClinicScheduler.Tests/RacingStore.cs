using ClinicScheduler.Core.Abstractions;
using ClinicScheduler.Core.Models;

namespace ClinicScheduler.Tests;

/// <summary>
/// Test double that simulates a second server process: the first save "loses the race" -
/// the other process stores a booking for the same slot first and the storage rejects ours
/// (exactly what the PostgreSQL exclusion constraint does).
/// </summary>
internal sealed class RacingStore : IClinicDataStore
{
    private readonly IClinicDataStore _inner;
    private bool _loseNextRace = true;

    public RacingStore(IClinicDataStore inner) => _inner = inner;

    public Appointment AddAppointment(Appointment appointment)
    {
        if (_loseNextRace)
        {
            _loseNextRace = false;
            _inner.AddAppointment(appointment with { Id = 0, PatientName = "Kitas procesas" });
            throw new SlotUnavailableException();
        }

        return _inner.AddAppointment(appointment);
    }

    public IReadOnlyList<Clinic> GetClinics() => _inner.GetClinics();
    public IReadOnlyList<Doctor> GetDoctors(int clinicId) => _inner.GetDoctors(clinicId);
    public IReadOnlyList<Room> GetRooms(int clinicId) => _inner.GetRooms(clinicId);
    public IReadOnlyList<Procedure> GetProcedures(int clinicId) => _inner.GetProcedures(clinicId);
    public Procedure? GetProcedure(int clinicId, string code) => _inner.GetProcedure(clinicId, code);
    public IReadOnlyList<Appointment> GetAppointments(int clinicId) => _inner.GetAppointments(clinicId);
    public Appointment? GetAppointment(int clinicId, int appointmentId) => _inner.GetAppointment(clinicId, appointmentId);
    public bool RemoveAppointment(int clinicId, int appointmentId) => _inner.RemoveAppointment(clinicId, appointmentId);
    public ClinicSettings GetSettings(int clinicId) => _inner.GetSettings(clinicId);
    public void SaveSettings(ClinicSettings settings) => _inner.SaveSettings(settings);
}
