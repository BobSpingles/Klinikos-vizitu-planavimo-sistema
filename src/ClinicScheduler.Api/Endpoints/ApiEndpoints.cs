using System.Security.Claims;
using ClinicScheduler.Api.Auth;
using ClinicScheduler.Core.Abstractions;
using ClinicScheduler.Core.Security;
using ClinicScheduler.Core.Services;

namespace ClinicScheduler.Api.Endpoints;

public static class ApiEndpoints
{
    public static void MapClinicApi(this WebApplication app)
    {
        app.MapGet("/health", () => Results.Ok(new { status = "ok", instance = Environment.MachineName }))
            .AllowAnonymous();

        app.MapPost("/api/auth/login", Login).AllowAnonymous();

        // Everything below requires a valid token.
        var api = app.MapGroup("/api").RequireAuthorization();

        api.MapGet("/appointments", (ClaimsPrincipal user, ClinicServices services) =>
            Results.Ok(services.Bookings(user).GetUpcoming()));

        api.MapPost("/appointments", (BookAppointmentRequest body, ClaimsPrincipal user, ClinicServices services) =>
        {
            var result = services.Bookings(user).Book(
                new BookingRequest(body.PatientName ?? "", body.ProcedureCode ?? "", body.Start, body.DoctorId));
            return ToHttp(result);
        });

        // Role check: only Admin. Registrar gets 403 here.
        api.MapDelete("/appointments/{id:int}", (int id, ClaimsPrincipal user, ClinicServices services) =>
        {
            var result = services.Bookings(user).Cancel(id);
            return result.Success ? Results.NoContent() : Results.NotFound(new { error = result.Error });
        }).RequireAuthorization(Policies.AdminOnly);

        api.MapGet("/slots/nearest", (string procedure, int? doctorId, ClaimsPrincipal user, ClinicServices services) =>
        {
            var slot = services.Bookings(user).FindNearestSlot(procedure, doctorId);
            return slot is null ? Results.NotFound(new { error = "Laisvo laiko nerasta." }) : Results.Ok(slot);
        });

        api.MapGet("/doctors", (ClaimsPrincipal user, IClinicDataStore store) =>
            Results.Ok(store.GetDoctors(user.GetClinicId())));

        api.MapGet("/rooms", (ClaimsPrincipal user, IClinicDataStore store) =>
            Results.Ok(store.GetRooms(user.GetClinicId())));

        api.MapGet("/procedures", (ClaimsPrincipal user, IClinicDataStore store) =>
            Results.Ok(store.GetProcedures(user.GetClinicId())));

        api.MapGet("/settings", (ClaimsPrincipal user, ClinicServices services) =>
            Results.Ok(services.Settings(user).Get()));

        api.MapPut("/settings", (UpdateSettingsRequest body, ClaimsPrincipal user, ClinicServices services) =>
        {
            var result = services.Settings(user).UpdateMaxDaysAhead(body.MaxDaysAhead);
            return result.Success ? Results.Ok(result.Settings) : Results.BadRequest(new { error = result.Error });
        }).RequireAuthorization(Policies.AdminOnly);
    }

    private static IResult Login(LoginRequest body, IUserStore users, TokenService tokens)
    {
        var user = users.FindByEmail(body.Email ?? "");
        if (user is null || !PasswordHasher.Verify(body.Password ?? "", user.PasswordHash))
        {
            return Results.Json(new { error = Messages.InvalidCredentials }, statusCode: StatusCodes.Status401Unauthorized);
        }

        var (token, expires) = tokens.Create(user);
        return Results.Ok(new LoginResponse(token, expires, user.Role.ToString(), user.ClinicId));
    }

    private static IResult ToHttp(BookingResult result)
    {
        var body = new BookingResponse(
            result.Status.ToString(), result.Appointment, result.Slot, result.Errors, result.Alternatives);

        return result.Status switch
        {
            BookingStatus.Confirmed => Results.Json(body, statusCode: StatusCodes.Status201Created),
            BookingStatus.Conflict => Results.Json(body, statusCode: StatusCodes.Status409Conflict),
            _ => Results.Json(body, statusCode: StatusCodes.Status400BadRequest),
        };
    }
}
