using ClinicScheduler.Core.Models;

namespace ClinicScheduler.Core.Services;

/// <summary>
/// Pure scheduling rules (no I/O): doctor free, room free, inside working hours,
/// and the search for alternative times. Works on a snapshot of one clinic's data.
/// </summary>
internal sealed class SlotPlanner
{
    private static readonly TimeSpan Step = TimeSpan.FromMinutes(15);
    private const int SearchDays = 14;

    private readonly IReadOnlyList<Room> _rooms;
    private readonly IReadOnlyList<Appointment> _appointments;

    public SlotPlanner(IReadOnlyList<Room> rooms, IReadOnlyList<Appointment> appointments)
    {
        _rooms = rooms;
        _appointments = appointments;
    }

    /// <summary>Returns the first doctor (in the given order) + room that can take the visit at <paramref name="start"/>.</summary>
    public SlotOption? TryFindSlot(Procedure procedure, IEnumerable<Doctor> doctors, DateTime start)
    {
        var end = start.AddMinutes(procedure.DurationMinutes);

        foreach (var doctor in doctors)
        {
            if (!doctor.WorksAt(start, end) || IsDoctorBusy(doctor.Id, start, end))
            {
                continue;
            }

            var room = _rooms.FirstOrDefault(r => r.Supports(procedure.Code) && !IsRoomBusy(r.Id, start, end));
            if (room is null)
            {
                continue;
            }

            return new SlotOption(start, end, doctor.Id, doctor.Name, room.Id, room.Name, procedure.Name);
        }

        return null;
    }

    /// <summary>Scans forward in 15-minute steps and returns the nearest <paramref name="count"/> free start times.</summary>
    public IReadOnlyList<SlotOption> FindAlternatives(
        Procedure procedure,
        IReadOnlyList<Doctor> doctorsByPreference,
        DateTime from,
        int count,
        DateTime? endExclusive = null)
    {
        var results = new List<SlotOption>();
        var limit = from.AddDays(SearchDays);
        if (endExclusive is DateTime horizon && horizon < limit)
        {
            limit = horizon; // never suggest times the clinic's own booking rules would reject
        }

        for (var t = from; t < limit && results.Count < count; t += Step)
        {
            var slot = TryFindSlot(procedure, doctorsByPreference, t);
            if (slot is not null)
            {
                results.Add(slot);
            }
        }

        return results;
    }

    /// <summary>Human-readable reason why the requested slot cannot be used.</summary>
    public string ExplainConflict(Procedure procedure, IReadOnlyList<Doctor> doctors, DateTime start)
    {
        var end = start.AddMinutes(procedure.DurationMinutes);
        var working = doctors.Where(d => d.WorksAt(start, end)).ToList();

        if (working.Count == 0)
        {
            return Messages.OutsideWorkingHours;
        }

        if (working.All(d => IsDoctorBusy(d.Id, start, end)))
        {
            return working.Count == 1 ? Messages.DoctorBusy : Messages.AllDoctorsBusy;
        }

        return Messages.NoFreeRoom;
    }

    private bool IsDoctorBusy(int doctorId, DateTime start, DateTime end) =>
        _appointments.Any(a => a.DoctorId == doctorId && a.Overlaps(start, end));

    private bool IsRoomBusy(int roomId, DateTime start, DateTime end) =>
        _appointments.Any(a => a.RoomId == roomId && a.Overlaps(start, end));
}
