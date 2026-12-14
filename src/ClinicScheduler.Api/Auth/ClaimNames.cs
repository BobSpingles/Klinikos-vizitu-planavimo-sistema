using System.Security.Claims;

namespace ClinicScheduler.Api.Auth;

public static class ClaimNames
{
    public const string Subject = "sub";
    public const string Role = "role";
    public const string ClinicId = "clinic_id";
}

public static class Policies
{
    /// <summary>Only the Admin role (cancel appointments, change clinic settings).</summary>
    public const string AdminOnly = "AdminOnly";
}

public static class ClaimsPrincipalExtensions
{
    /// <summary>
    /// The clinic the caller belongs to. It comes ONLY from the signed token, never from the URL,
    /// the query string or the request body - so the caller cannot ask for another clinic's data.
    /// </summary>
    public static int GetClinicId(this ClaimsPrincipal user)
    {
        var value = user.FindFirst(ClaimNames.ClinicId)?.Value;
        if (!int.TryParse(value, out var clinicId))
        {
            throw new InvalidOperationException("The token has no valid clinic_id claim.");
        }

        return clinicId;
    }
}
