using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ClinicScheduler.Core.Data;

namespace ClinicScheduler.Tests.Integration;

internal static class ApiClient
{
    public static async Task<HttpClient> LoginAsync(ApiFactory factory, string email, string password)
    {
        var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
        response.EnsureSuccessStatusCode();

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body.GetProperty("token").GetString());
        return client;
    }

    public static Task<HttpClient> AdminOfClinic1(ApiFactory f) => LoginAsync(f, "admin1@saules.lt", SampleData.DemoAdminPassword);
    public static Task<HttpClient> RegistrarOfClinic1(ApiFactory f) => LoginAsync(f, "reg1@saules.lt", SampleData.DemoRegistrarPassword);
    public static Task<HttpClient> AdminOfClinic2(ApiFactory f) => LoginAsync(f, "admin2@silo.lt", SampleData.DemoAdminPassword);
    public static Task<HttpClient> RegistrarOfClinic2(ApiFactory f) => LoginAsync(f, "reg2@silo.lt", SampleData.DemoRegistrarPassword);

    public static Task<HttpResponseMessage> BookAsync(HttpClient client, string patient, string procedure, DateTime start, int? doctorId) =>
        client.PostAsJsonAsync("/api/appointments", new { patientName = patient, procedureCode = procedure, start, doctorId });

    public static async Task<int> AppointmentIdAsync(HttpResponseMessage bookingResponse)
    {
        var body = await bookingResponse.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("appointment").GetProperty("id").GetInt32();
    }

    public static async Task<int> CountAppointmentsAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<JsonElement>("/api/appointments")).GetArrayLength();
}
