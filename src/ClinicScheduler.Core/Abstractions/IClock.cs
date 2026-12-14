namespace ClinicScheduler.Core.Abstractions;

/// <summary>Time source, so tests can use a fixed "now".</summary>
public interface IClock
{
    DateTime Now { get; }
}

public sealed class SystemClock : IClock
{
    public DateTime Now => DateTime.Now;
}
