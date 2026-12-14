using ClinicScheduler.Core.Models;

namespace ClinicScheduler.Core.Services.Rules;

/// <summary>Everything a rule may look at: the request, the clinic's own settings and "now".</summary>
public sealed record BookingContext(BookingRequest Request, ClinicSettings Settings, DateTime Now);

/// <summary>
/// One booking-policy rule. <see cref="BookingService"/> runs every rule it was given, so a new
/// policy is a new class - the service and the existing rules stay unchanged (open/closed principle).
/// </summary>
public interface IBookingRule
{
    /// <summary>Returns an error message when the request breaks the rule, otherwise null.</summary>
    string? Check(BookingContext context);
}
