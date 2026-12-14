using ClinicScheduler.Core.Security;
using Xunit;

namespace ClinicScheduler.Tests;

public class PasswordHasherTests
{
    [Fact]
    public void Verify_AcceptsCorrectPassword_AndRejectsWrongOrBrokenHash()
    {
        var hash = PasswordHasher.Hash("Admin123!");

        Assert.True(PasswordHasher.Verify("Admin123!", hash));
        Assert.False(PasswordHasher.Verify("admin123!", hash));
        Assert.False(PasswordHasher.Verify("Admin123!", "not-a-hash"));
    }

    [Fact]
    public void Hash_UsesRandomSalt_SoSamePasswordGivesDifferentHashes()
    {
        Assert.False(PasswordHasher.Hash("same") == PasswordHasher.Hash("same"));
    }
}
