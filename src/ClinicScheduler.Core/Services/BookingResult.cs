using ClinicScheduler.Core.Models;

namespace ClinicScheduler.Core.Services;

public enum BookingStatus
{
    /// <summary>Visit was saved.</summary>
    Confirmed,

    /// <summary>Input was valid but the requested slot is not available; alternatives are offered.</summary>
    Conflict,

    /// <summary>Input itself is wrong (unknown procedure/doctor, past date, ...).</summary>
    Invalid,
}

public sealed class BookingResult
{
    private BookingResult(
        BookingStatus status,
        Appointment? appointment,
        SlotOption? slot,
        IReadOnlyList<string> errors,
        IReadOnlyList<SlotOption> alternatives)
    {
        Status = status;
        Appointment = appointment;
        Slot = slot;
        Errors = errors;
        Alternatives = alternatives;
    }

    public BookingStatus Status { get; }
    public Appointment? Appointment { get; }
    public SlotOption? Slot { get; }
    public IReadOnlyList<string> Errors { get; }
    public IReadOnlyList<SlotOption> Alternatives { get; }

    public static BookingResult Confirmed(Appointment appointment, SlotOption slot) =>
        new BookingResult(BookingStatus.Confirmed, appointment, slot, Array.Empty<string>(), Array.Empty<SlotOption>());

    public static BookingResult Conflict(string reason, IReadOnlyList<SlotOption> alternatives) =>
        new BookingResult(BookingStatus.Conflict, null, null, new[] { reason }, alternatives);

    public static BookingResult Invalid(IEnumerable<string> errors) =>
        new BookingResult(BookingStatus.Invalid, null, null, errors.ToList(), Array.Empty<SlotOption>());
}

public sealed record CancelResult(bool Success, string? Error);
