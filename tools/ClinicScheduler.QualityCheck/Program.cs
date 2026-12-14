// Repeatable quality-attribute check ("correct operation") against the RUNNING system (API + PostgreSQL).
//
//   dotnet run --project tools/ClinicScheduler.QualityCheck [baseUrl ...]
//   default: http://localhost:8080 http://localhost:8081  (the two API containers from docker-compose.yml)
//   Requests are spread round-robin over all given URLs, i.e. over separate server processes.
//
// Phase 1: 100 booking requests (fixed random seed) for the test clinic (5 doctors, 6 rooms, 8 procedure
//          types), squeezed into three mornings so that many requests collide; sent 10 at a time.
// Phase 2: 20 simultaneous requests for the SAME doctor and time - exactly one may succeed.
// Success criteria: 0 overlapping bookings, no unexpected answers, every conflict offers alternatives,
//          exactly 1 of the 20 simultaneous requests succeeds.

using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

var baseUrls = args.Length > 0 ? args : new[] { "http://localhost:8080", "http://localhost:8081" };
var clients = baseUrls.Select(u => new HttpClient { BaseAddress = new Uri(u) }).ToList();
var http = clients[0];

var login = await http.PostAsJsonAsync("/api/auth/login", new { email = "admin3@test.lt", password = "Admin123!" });
if (!login.IsSuccessStatusCode)
{
    Console.WriteLine($"Login failed ({(int)login.StatusCode}). Is the system running at {baseUrls[0]}?");
    return 2;
}

// One token is accepted by every API instance: the servers keep no session state.
var token = (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString();
foreach (var client in clients)
{
    client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
}

var counter = 0;
HttpClient NextClient() => clients[Interlocked.Increment(ref counter) % clients.Count];

// Start from an empty schedule so that the run is repeatable.
foreach (var existing in (await http.GetFromJsonAsync<JsonElement>("/api/appointments")).EnumerateArray())
{
    await http.DeleteAsync($"/api/appointments/{existing.GetProperty("appointmentId").GetInt32()}");
}

var procedures = (await http.GetFromJsonAsync<JsonElement>("/api/procedures"))
    .EnumerateArray().Select(p => p.GetProperty("code").GetString()!).ToList();

var firstMonday = DateTime.Today.AddDays(1);
while (firstMonday.DayOfWeek != DayOfWeek.Monday)
{
    firstMonday = firstMonday.AddDays(1);
}

// ---------------- Phase 1: 100 requests ----------------
var random = new Random(42);
var requests = Enumerable.Range(0, 100).Select(i => new
{
    Patient = $"Pacientas {i}",
    Procedure = procedures[random.Next(procedures.Count)],
    Start = firstMonday.AddDays(random.Next(3)).AddMinutes(8 * 60 + 15 * random.Next(16)),
}).ToList();

int confirmed = 0, conflicts = 0, unexpected = 0, conflictsWithoutAlternatives = 0;
var throttle = new SemaphoreSlim(10);
await Task.WhenAll(requests.Select(async r =>
{
    await throttle.WaitAsync();
    try
    {
        var (status, body) = await BookAsync(r.Patient, r.Procedure, r.Start, null);
        if (status == 201)
        {
            Interlocked.Increment(ref confirmed);
        }
        else if (status == 409)
        {
            Interlocked.Increment(ref conflicts);
            if (body.GetProperty("alternatives").GetArrayLength() == 0)
            {
                Interlocked.Increment(ref conflictsWithoutAlternatives);
            }
        }
        else
        {
            Interlocked.Increment(ref unexpected);
        }
    }
    finally
    {
        throttle.Release();
    }
}));

var stored = (await http.GetFromJsonAsync<JsonElement>("/api/appointments")).EnumerateArray()
    .Select(a => new
    {
        Doctor = a.GetProperty("doctorName").GetString()!,
        Room = a.GetProperty("roomName").GetString()!,
        Start = a.GetProperty("start").GetDateTime(),
        End = a.GetProperty("end").GetDateTime(),
    }).ToList();

var overlaps = CountOverlaps(stored.Select(s => (s.Doctor, s.Start, s.End)))
             + CountOverlaps(stored.Select(s => (s.Room, s.Start, s.End)));

// ---------------- Phase 2: 20 simultaneous requests for one doctor and time ----------------
var raceDay = firstMonday.AddDays(7).AddHours(10);
var raceResults = await Task.WhenAll(Enumerable.Range(0, 20).Select(i => BookAsync($"Lenktynės {i}", "CONSULT", raceDay, 301)));
var raceConfirmed = raceResults.Count(r => r.Status == 201);
var raceConflicts = raceResults.Count(r => r.Status == 409);
var rejectedByDatabase = raceResults.Count(r =>
    r.Status == 409 && r.Body.GetProperty("errors")[0].GetString()!.Contains("ką tik"));

// ---------------- report ----------------
Console.WriteLine();
Console.WriteLine($"Phase 1: 100 requests -> confirmed {confirmed}, conflicts {conflicts}, unexpected {unexpected}");
Console.WriteLine($"         stored appointments: {stored.Count}, overlapping bookings: {overlaps}, conflicts without alternatives: {conflictsWithoutAlternatives}");
Console.WriteLine($"Servers used: {string.Join(", ", baseUrls)}");
Console.WriteLine($"Phase 2: 20 simultaneous requests -> confirmed {raceConfirmed}, conflicts {raceConflicts} (of them stopped by the database constraint: {rejectedByDatabase})");
Console.WriteLine();

var failures = 0;
failures += Check("0 overlapping bookings", overlaps == 0);
failures += Check("every confirmed booking is stored exactly once (phase 1)", stored.Count == confirmed);
failures += Check("no unexpected answers", unexpected == 0 && confirmed + conflicts == 100);
failures += Check("every conflict offers alternatives", conflictsWithoutAlternatives == 0);
failures += Check("exactly 1 of 20 simultaneous requests succeeded", raceConfirmed == 1 && raceConflicts == 19);
Console.WriteLine();
Console.WriteLine(failures == 0 ? "RESULT: success criteria met" : $"RESULT: {failures} criteria NOT met");
return failures == 0 ? 0 : 1;

async Task<(int Status, JsonElement Body)> BookAsync(string patient, string procedure, DateTime start, int? doctorId)
{
    var response = await NextClient().PostAsJsonAsync(
        "/api/appointments", new { patientName = patient, procedureCode = procedure, start, doctorId });
    var body = await response.Content.ReadFromJsonAsync<JsonElement>();
    return ((int)response.StatusCode, body);
}

static int CountOverlaps(IEnumerable<(string Resource, DateTime Start, DateTime End)> items)
{
    var overlaps = 0;
    foreach (var group in items.GroupBy(i => i.Resource))
    {
        var sorted = group.OrderBy(i => i.Start).ToList();
        for (var i = 0; i + 1 < sorted.Count; i++)
        {
            if (sorted[i].End > sorted[i + 1].Start)
            {
                overlaps++;
            }
        }
    }

    return overlaps;
}

static int Check(string criterion, bool passed)
{
    Console.WriteLine($"  [{(passed ? "PASS" : "FAIL")}] {criterion}");
    return passed ? 0 : 1;
}
