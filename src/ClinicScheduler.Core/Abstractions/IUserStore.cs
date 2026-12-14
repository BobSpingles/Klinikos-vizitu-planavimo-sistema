using ClinicScheduler.Core.Models;

namespace ClinicScheduler.Core.Abstractions;

public interface IUserStore
{
    AppUser? FindByEmail(string email);
}
