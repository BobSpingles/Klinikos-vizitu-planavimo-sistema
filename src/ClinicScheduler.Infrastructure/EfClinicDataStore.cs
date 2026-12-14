using ClinicScheduler.Core.Abstractions;
using ClinicScheduler.Core.Models;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ClinicScheduler.Infrastructure;

/// <summary>
/// PostgreSQL implementation of the storage contract. Every method filters by clinic id,
/// and nothing is cached in the process: each call reads from / writes to the database.
/// </summary>
public sealed class EfClinicDataStore : IClinicDataStore
{
    private readonly ClinicDbContext _db;

    public EfClinicDataStore(ClinicDbContext db) => _db = db;

    public IReadOnlyList<Clinic> GetClinics() =>
        _db.Clinics.AsNoTracking().OrderBy(c => c.Id).ToList();

    public IReadOnlyList<Doctor> GetDoctors(int clinicId) =>
        _db.Doctors.AsNoTracking().Where(d => d.ClinicId == clinicId).OrderBy(d => d.Id).ToList();

    public IReadOnlyList<Room> GetRooms(int clinicId) =>
        _db.Rooms.AsNoTracking().Where(r => r.ClinicId == clinicId).OrderBy(r => r.Id).ToList();

    public IReadOnlyList<Procedure> GetProcedures(int clinicId) =>
        _db.Procedures.AsNoTracking().Where(p => p.ClinicId == clinicId).OrderBy(p => p.Code).ToList();

    public Procedure? GetProcedure(int clinicId, string code)
    {
        var wanted = code?.Trim() ?? "";
        return GetProcedures(clinicId)
            .FirstOrDefault(p => string.Equals(p.Code, wanted, StringComparison.OrdinalIgnoreCase));
    }

    public IReadOnlyList<Appointment> GetAppointments(int clinicId) =>
        _db.Appointments.AsNoTracking().Where(a => a.ClinicId == clinicId).OrderBy(a => a.Start).ToList();

    public Appointment? GetAppointment(int clinicId, int appointmentId) =>
        _db.Appointments.AsNoTracking().FirstOrDefault(a => a.ClinicId == clinicId && a.Id == appointmentId);

    public Appointment AddAppointment(Appointment appointment)
    {
        try
        {
            _db.Appointments.Add(appointment);
            _db.SaveChanges(); // the database assigns the Id
            return appointment;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.ExclusionViolation })
        {
            // The overlap constraint rejected the row: another request booked the same doctor or room first.
            _db.ChangeTracker.Clear();
            throw new SlotUnavailableException(ex);
        }
    }

    public bool RemoveAppointment(int clinicId, int appointmentId) =>
        _db.Appointments.Where(a => a.ClinicId == clinicId && a.Id == appointmentId).ExecuteDelete() > 0;

    public ClinicSettings GetSettings(int clinicId) =>
        _db.Settings.AsNoTracking().FirstOrDefault(s => s.ClinicId == clinicId) ?? ClinicSettings.Default(clinicId);

    public void SaveSettings(ClinicSettings settings)
    {
        var existing = _db.Settings.FirstOrDefault(s => s.ClinicId == settings.ClinicId);
        if (existing is null)
        {
            _db.Settings.Add(settings);
        }
        else
        {
            _db.Entry(existing).CurrentValues.SetValues(settings);
        }

        _db.SaveChanges();
    }
}
