namespace ClinicScheduler.Core.Services.Rules;

/// <summary>
/// Clinic setting: a visit may be booked at most <c>MaxDaysAhead</c> days ahead.
/// The last allowed day is included (today + MaxDaysAhead).
/// </summary>
public sealed class MaxDaysAheadRule : IBookingRule
{
    public string? Check(BookingContext context)
    {
        var lastAllowedDay = context.Now.Date.AddDays(context.Settings.MaxDaysAhead);
        return context.Request.Start.Date > lastAllowedDay
            ? Messages.TooFarAhead(context.Settings.MaxDaysAhead)
            : null;
    }
}
