using System.Security.Claims;
using ClinicScheduler.Api.Auth;
using ClinicScheduler.Core.Abstractions;
using ClinicScheduler.Core.Services;

namespace ClinicScheduler.Api.Endpoints;

/// <summary>
/// Creates the Core services for the clinic of the CALLER. Nothing is kept between requests:
/// the services are built from the token's clinic id and the (database-backed) store of this request.
/// </summary>
public sealed class ClinicServices
{
    private readonly IClinicDataStore _store;
    private readonly IClock _clock;

    public ClinicServices(IClinicDataStore store, IClock clock)
    {
        _store = store;
        _clock = clock;
    }

    public BookingService Bookings(ClaimsPrincipal user) => new BookingService(user.GetClinicId(), _store, _clock);

    public ClinicSettingsService Settings(ClaimsPrincipal user) => new ClinicSettingsService(user.GetClinicId(), _store);
}
