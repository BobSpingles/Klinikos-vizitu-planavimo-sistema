using ClinicScheduler.Core.Abstractions;
using ClinicScheduler.Core.Models;

namespace ClinicScheduler.Core.Data;

public sealed class InMemoryClinicStore : IClinicDataStore
{
    private readonly object _sync = new();
    private readonly List<Clinic> _clinics;
    private readonly List<Doctor> _doctors;
    private readonly List<Room> _rooms;
    private readonly List<Procedure> _procedures;
    private readonly List<Appointment> _appointments = new();
    private readonly Dictionary<int, ClinicSettings> _settings = new();
    private int _nextAppointmentId = 1;

    public InMemoryClinicStore(
        IEnumerable<Clinic> clinics,
        IEnumerable<Doctor> doctors,
        IEnumerable<Room> rooms,
        IEnumerable<Procedure> procedures)
    {
        _clinics = clinics.ToList();
        _doctors = doctors.ToList();
        _rooms = rooms.ToList();
        _procedures = procedures.ToList();
    }

    public IReadOnlyList<Clinic> GetClinics() => _clinics.ToList();

    public IReadOnlyList<Doctor> GetDoctors(int clinicId) =>
        _doctors.Where(d => d.ClinicId == clinicId).ToList();

    public IReadOnlyList<Room> GetRooms(int clinicId) =>
        _rooms.Where(r => r.ClinicId == clinicId).ToList();

    public IReadOnlyList<Procedure> GetProcedures(int clinicId) =>
        _procedures.Where(p => p.ClinicId == clinicId).ToList();

    public Procedure? GetProcedure(int clinicId, string code) =>
        _procedures.FirstOrDefault(p =>
            p.ClinicId == clinicId &&
            string.Equals(p.Code, code?.Trim(), StringComparison.OrdinalIgnoreCase));

    public IReadOnlyList<Appointment> GetAppointments(int clinicId)
    {
        lock (_sync)
        {
            return _appointments.Where(a => a.ClinicId == clinicId).ToList();
        }
    }

    public Appointment? GetAppointment(int clinicId, int appointmentId)
    {
        lock (_sync)
        {
            return _appointments.FirstOrDefault(a => a.ClinicId == clinicId && a.Id == appointmentId);
        }
    }

    public Appointment AddAppointment(Appointment appointment)
    {
        lock (_sync)
        {
            var stored = appointment with { Id = _nextAppointmentId++ };
            _appointments.Add(stored);
            return stored;
        }
    }

    public bool RemoveAppointment(int clinicId, int appointmentId)
    {
        lock (_sync)
        {
            return _appointments.RemoveAll(a => a.ClinicId == clinicId && a.Id == appointmentId) > 0;
        }
    }

    public ClinicSettings GetSettings(int clinicId)
    {
        lock (_sync)
        {
            return _settings.TryGetValue(clinicId, out var settings) ? settings : ClinicSettings.Default(clinicId);
        }
    }

    public void SaveSettings(ClinicSettings settings)
    {
        lock (_sync)
        {
            _settings[settings.ClinicId] = settings;
        }
    }
}
