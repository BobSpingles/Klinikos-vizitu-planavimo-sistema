using ClinicScheduler.Core.Abstractions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ClinicScheduler.Tests.Integration;

/// <summary>
/// Starts the real API in memory: real routing, real JWT login and role checks. Only the storage
/// (in-memory instead of PostgreSQL) and the clock (fixed "now") differ from production.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Jwt:Key", "integration-test-secret-key-0123456789-abcdef");
        builder.UseSetting("ConnectionStrings:Default", ""); // empty = in-memory storage, whatever the machine's environment says

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IClock>();
            services.AddSingleton<IClock>(new FixedClock(TestFixtures.Now));
        });
    }
}
