using ClinicScheduler.Core.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ClinicScheduler.Infrastructure;

public static class StorageRegistration
{
    /// <summary>Registers PostgreSQL storage. One DbContext (and one connection) per HTTP request; no shared state.</summary>
    public static IServiceCollection AddPostgresStorage(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<ClinicDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<IClinicDataStore, EfClinicDataStore>();
        services.AddScoped<IUserStore, EfUserStore>();
        return services;
    }
}
