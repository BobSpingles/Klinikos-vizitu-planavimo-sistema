namespace ClinicScheduler.Core.Abstractions;

/// <summary>Thrown by a store when it refuses to save an overlapping doctor/room booking.</summary>
public sealed class SlotUnavailableException : Exception
{
    public SlotUnavailableException()
        : base("The doctor or the room was booked by another request at the same time.")
    {
    }

    public SlotUnavailableException(Exception inner)
        : base("The doctor or the room was booked by another request at the same time.", inner)
    {
    }
}
