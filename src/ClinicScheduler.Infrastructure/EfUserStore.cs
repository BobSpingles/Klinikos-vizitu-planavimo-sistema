using ClinicScheduler.Core.Abstractions;
using ClinicScheduler.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace ClinicScheduler.Infrastructure;

public sealed class EfUserStore : IUserStore
{
    private readonly ClinicDbContext _db;

    public EfUserStore(ClinicDbContext db) => _db = db;

    public AppUser? FindByEmail(string email)
    {
        var normalized = email.Trim().ToLowerInvariant();
        return _db.Users.AsNoTracking().FirstOrDefault(u => u.Email == normalized);
    }
}
