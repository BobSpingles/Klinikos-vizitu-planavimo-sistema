using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ClinicScheduler.Core.Services;
using Xunit;

namespace ClinicScheduler.Tests.Integration;

/// <summary>HTTP-level proof that the SERVER checks login, role and clinic. Fixed "now": Monday 2026-11-16 08:00.</summary>
public class ApiSecurityTests
{
    private static readonly DateTime Monday10 = TestFixtures.NextMonday10; // 2026-11-23 10:00

    [Fact]
    public async Task Login_WithWrongPassword_Returns401()
    {
        using var factory = new ApiFactory();

        var response = await factory.CreateClient()
            .PostAsJsonAsync("/api/auth/login", new { email = "admin1@saules.lt", password = "wrong" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Request_WithoutToken_Returns401()
    {
        using var factory = new ApiFactory();

        var response = await factory.CreateClient().GetAsync("/api/appointments");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Registrar_CanBook_ButCannotCancel_WhileAdminCan()
    {
        using var factory = new ApiFactory();
        var registrar = await ApiClient.RegistrarOfClinic1(factory);
        var admin = await ApiClient.AdminOfClinic1(factory);

        var booking = await ApiClient.BookAsync(registrar, "Jonas Jonaitis", "CONSULT", Monday10, 101);
        var id = await ApiClient.AppointmentIdAsync(booking);
        var cancelByRegistrar = await registrar.DeleteAsync($"/api/appointments/{id}");
        var stillThere = await ApiClient.CountAppointmentsAsync(admin);
        var cancelByAdmin = await admin.DeleteAsync($"/api/appointments/{id}");

        Assert.Equal(HttpStatusCode.Created, booking.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, cancelByRegistrar.StatusCode); // role without the right
        Assert.Equal(1, stillThere);                                          // and nothing was deleted
        Assert.Equal(HttpStatusCode.NoContent, cancelByAdmin.StatusCode);     // role with the right
    }

    [Fact]
    public async Task OtherClinicsAdmin_CannotSeeOrCancelAppointment_EvenWithTheRightId()
    {
        using var factory = new ApiFactory();
        var registrarA = await ApiClient.RegistrarOfClinic1(factory);
        var adminA = await ApiClient.AdminOfClinic1(factory);
        var adminB = await ApiClient.AdminOfClinic2(factory);
        var booking = await ApiClient.BookAsync(registrarA, "Patient of A", "CONSULT", Monday10, 101);
        var idOfA = await ApiClient.AppointmentIdAsync(booking);

        var listSeenByB = await ApiClient.CountAppointmentsAsync(adminB);
        var cancelByB = await adminB.DeleteAsync($"/api/appointments/{idOfA}"); // B guesses A's identifier

        Assert.Equal(0, listSeenByB);
        Assert.Equal(HttpStatusCode.NotFound, cancelByB.StatusCode);
        Assert.Equal(1, await ApiClient.CountAppointmentsAsync(adminA)); // A's appointment is untouched
    }

    [Fact]
    public async Task ClinicIdSentInTheRequestBody_IsIgnored_TheTokenDecidesTheClinic()
    {
        using var factory = new ApiFactory();
        var registrarB = await ApiClient.RegistrarOfClinic2(factory);
        var adminA = await ApiClient.AdminOfClinic1(factory);
        var adminB = await ApiClient.AdminOfClinic2(factory);

        var response = await registrarB.PostAsJsonAsync("/api/appointments", new
        {
            clinicId = 1, // clinic B's user tries to write into clinic A
            patientName = "Patient of B",
            procedureCode = "CONSULT",
            start = Monday10,
            doctorId = 201,
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(0, await ApiClient.CountAppointmentsAsync(adminA));
        Assert.Equal(1, await ApiClient.CountAppointmentsAsync(adminB));
    }

    [Fact]
    public async Task Registrar_CannotChangeClinicSettings()
    {
        using var factory = new ApiFactory();
        var registrar = await ApiClient.RegistrarOfClinic1(factory);

        var response = await registrar.PutAsJsonAsync("/api/settings", new { maxDaysAhead = 7 });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task ChangingTheSettingOfClinicA_ChangesTheResultOnlyForClinicA()
    {
        using var factory = new ApiFactory();
        var adminA = await ApiClient.AdminOfClinic1(factory);
        var adminB = await ApiClient.AdminOfClinic2(factory);
        var thursdayIn10Days = new DateTime(2026, 11, 26, 10, 0, 0);

        var changed = await adminA.PutAsJsonAsync("/api/settings", new { maxDaysAhead = 7 });
        var resultA = await ApiClient.BookAsync(adminA, "Patient of A", "CONSULT", thursdayIn10Days, 101);
        var resultB = await ApiClient.BookAsync(adminB, "Patient of B", "CONSULT", thursdayIn10Days, 201);
        var bodyA = await resultA.Content.ReadFromJsonAsync<JsonElement>();
        var settingsB = await adminB.GetFromJsonAsync<JsonElement>("/api/settings");

        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, resultA.StatusCode);   // clinic A now refuses 10 days ahead
        Assert.Equal(Messages.TooFarAhead(7), bodyA.GetProperty("errors")[0].GetString());
        Assert.Equal(HttpStatusCode.Created, resultB.StatusCode);       // clinic B is unchanged
        Assert.Equal(90, settingsB.GetProperty("maxDaysAhead").GetInt32());
    }
}
