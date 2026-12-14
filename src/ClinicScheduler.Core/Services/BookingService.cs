using ClinicScheduler.Core.Abstractions;
using ClinicScheduler.Core.Models;
using ClinicScheduler.Core.Services.Rules;

namespace ClinicScheduler.Core.Services;

/// <summary>
/// Main module: validates a booking request, applies the booking rules, checks doctor / room /
/// working-hours availability, saves the visit or returns a conflict with alternatives.
/// One instance works for exactly ONE clinic (tenant): the clinic id is fixed in the
/// constructor and passed to every storage call, so another clinic's data is never visible.
/// </summary>
public sealed class BookingService
{
    private const int AlternativeCount = 3;

    // In-process guard that makes check-then-save atomic inside one server process.
    // Several API instances share no memory, so the database constraint is the real
    // protection against double booking (see SlotUnavailableException handling in Book).
    private static readonly object Gate = new();

    private readonly int _clinicId;
    private readonly IClinicDataStore _store;
    private readonly IClock _clock;
    private readonly IReadOnlyList<IBookingRule> _rules;

    public BookingService(int clinicId, IClinicDataStore store, IClock clock, IEnumerable<IBookingRule>? rules = null)
    {
        _clinicId = clinicId;
        _store = store;
        _clock = clock;
        _rules = (rules ?? DefaultRules()).ToList();
    }

    /// <summary>Policy rules every clinic gets. Pass your own list to the constructor to add more.</summary>
    public static IReadOnlyList<IBookingRule> DefaultRules() =>
        new IBookingRule[] { new NotInPastRule(), new MaxDaysAheadRule() };

    public BookingResult Book(BookingRequest request)
    {
        lock (Gate)
        {
            var doctors = _store.GetDoctors(_clinicId);
            var procedure = _store.GetProcedure(_clinicId, request.ProcedureCode);
            var settings = _store.GetSettings(_clinicId);

            var errors = Validate(request, procedure, doctors, settings, out var requestedDoctor);
            if (errors.Count > 0)
            {
                return BookingResult.Invalid(errors);
            }

            var proc = procedure!;
            var eligible = doctors.Where(d => d.Performs(proc.Code)).ToList();
            if (eligible.Count == 0)
            {
                return BookingResult.Invalid(new[] { Messages.NoDoctorForProcedure(proc.Name) });
            }

            var candidates = requestedDoctor is null ? eligible : new List<Doctor> { requestedDoctor };

            // Alternatives may use any suitable doctor, but the requested one is preferred.
            var byPreference = eligible
                .OrderBy(d => requestedDoctor is not null && d.Id == requestedDoctor.Id ? 0 : 1)
                .ToList();
            var horizon = Horizon(settings);

            var planner = new SlotPlanner(_store.GetRooms(_clinicId), _store.GetAppointments(_clinicId));
            var slot = planner.TryFindSlot(proc, candidates, request.Start);
            if (slot is null)
            {
                var reason = planner.ExplainConflict(proc, candidates, request.Start);
                var alternatives = planner.FindAlternatives(proc, byPreference, request.Start, AlternativeCount, horizon);
                return BookingResult.Conflict(reason, alternatives);
            }

            Appointment saved;
            try
            {
                saved = _store.AddAppointment(new Appointment(
                    Id: 0,
                    ClinicId: _clinicId,
                    PatientName: request.PatientName.Trim(),
                    DoctorId: slot.DoctorId,
                    RoomId: slot.RoomId,
                    ProcedureCode: proc.Code,
                    Start: slot.Start,
                    End: slot.End));
            }
            catch (SlotUnavailableException)
            {
                // Another server process booked the same doctor/room between our check and our save.
                var fresh = new SlotPlanner(_store.GetRooms(_clinicId), _store.GetAppointments(_clinicId));
                var alternatives = fresh.FindAlternatives(proc, byPreference, request.Start, AlternativeCount, horizon);
                return BookingResult.Conflict(Messages.SlotJustTaken, alternatives);
            }

            return BookingResult.Confirmed(saved, slot);
        }
    }

    public CancelResult Cancel(int appointmentId)
    {
        lock (Gate)
        {
            // Lookup is scoped to this clinic: an id that belongs to another clinic is simply "not found".
            if (_store.GetAppointment(_clinicId, appointmentId) is null)
            {
                return new CancelResult(false, Messages.AppointmentNotFound(appointmentId));
            }

            _store.RemoveAppointment(_clinicId, appointmentId);
            return new CancelResult(true, null);
        }
    }

    /// <summary>Earliest free slot (15-minute grid, starting from "now") for a procedure and an optional doctor.</summary>
    public SlotOption? FindNearestSlot(string procedureCode, int? doctorId)
    {
        lock (Gate)
        {
            var procedure = _store.GetProcedure(_clinicId, procedureCode);
            if (procedure is null)
            {
                return null;
            }

            var eligible = _store.GetDoctors(_clinicId)
                .Where(d => d.Performs(procedure.Code) && (doctorId is null || d.Id == doctorId))
                .ToList();
            if (eligible.Count == 0)
            {
                return null;
            }

            var planner = new SlotPlanner(_store.GetRooms(_clinicId), _store.GetAppointments(_clinicId));
            var horizon = Horizon(_store.GetSettings(_clinicId));
            return planner.FindAlternatives(procedure, eligible, RoundUpToQuarterHour(_clock.Now), 1, horizon).FirstOrDefault();
        }
    }

    /// <summary>All appointments of this clinic that have not ended yet, earliest first.</summary>
    public IReadOnlyList<ScheduleEntry> GetUpcoming()
    {
        var now = _clock.Now;
        return ToEntries(_store.GetAppointments(_clinicId).Where(a => a.End > now));
    }

    public IReadOnlyList<ScheduleEntry> GetSchedule(DateTime day) =>
        ToEntries(_store.GetAppointments(_clinicId).Where(a => a.Start.Date == day.Date));

    private IReadOnlyList<ScheduleEntry> ToEntries(IEnumerable<Appointment> appointments)
    {
        var doctors = _store.GetDoctors(_clinicId).ToDictionary(d => d.Id);
        var rooms = _store.GetRooms(_clinicId).ToDictionary(r => r.Id);
        var procedures = _store.GetProcedures(_clinicId).ToDictionary(p => p.Code, StringComparer.OrdinalIgnoreCase);

        return appointments
            .OrderBy(a => a.Start)
            .Select(a => new ScheduleEntry(
                a.Id, a.Start, a.End, a.PatientName, a.ProcedureCode,
                doctors[a.DoctorId].Name, rooms[a.RoomId].Name, procedures[a.ProcedureCode].Name))
            .ToList();
    }

    /// <summary>First moment that is already too far ahead for this clinic's setting (exclusive limit).</summary>
    private DateTime Horizon(ClinicSettings settings) => _clock.Now.Date.AddDays(settings.MaxDaysAhead + 1);

    private static DateTime RoundUpToQuarterHour(DateTime time)
    {
        var quarter = TimeSpan.FromMinutes(15).Ticks;
        return new DateTime((time.Ticks + quarter - 1) / quarter * quarter, time.Kind);
    }

    private List<string> Validate(
        BookingRequest request,
        Procedure? procedure,
        IReadOnlyList<Doctor> doctors,
        ClinicSettings settings,
        out Doctor? requestedDoctor)
    {
        var errors = new List<string>();
        requestedDoctor = null;

        if (string.IsNullOrWhiteSpace(request.PatientName))
        {
            errors.Add(Messages.PatientNameRequired);
        }

        if (procedure is null)
        {
            errors.Add(Messages.UnknownProcedure(request.ProcedureCode));
        }

        if (request.DoctorId is int doctorId)
        {
            requestedDoctor = doctors.FirstOrDefault(d => d.Id == doctorId);
            if (requestedDoctor is null)
            {
                errors.Add(Messages.UnknownDoctor(doctorId));
            }
            else if (procedure is not null && !requestedDoctor.Performs(procedure.Code))
            {
                errors.Add(Messages.DoctorDoesNotPerform(requestedDoctor.Name, procedure.Name));
            }
        }

        var context = new BookingContext(request, settings, _clock.Now);
        foreach (var rule in _rules)
        {
            var error = rule.Check(context);
            if (error is not null)
            {
                errors.Add(error);
            }
        }

        return errors;
    }
}
