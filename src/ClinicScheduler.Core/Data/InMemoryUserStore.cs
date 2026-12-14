using ClinicScheduler.Core.Abstractions;
using ClinicScheduler.Core.Models;

namespace ClinicScheduler.Core.Data;

public sealed class InMemoryUserStore : IUserStore
{
    private readonly List<AppUser> _users;

    public InMemoryUserStore(IEnumerable<AppUser> users) => _users = users.ToList();

    public AppUser? FindByEmail(string email) =>
        _users.FirstOrDefault(u => string.Equals(u.Email, email.Trim(), StringComparison.OrdinalIgnoreCase));
}
