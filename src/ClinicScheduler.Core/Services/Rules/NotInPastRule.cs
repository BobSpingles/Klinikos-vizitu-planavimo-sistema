namespace ClinicScheduler.Core.Services.Rules;

public sealed class NotInPastRule : IBookingRule
{
    public string? Check(BookingContext context) =>
        context.Request.Start < context.Now ? Messages.PastTime : null;
}
