using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace ClinicScheduler.Api.Auth;

/// <summary>Bound from configuration ("Jwt" section / Jwt__* environment variables). The key is never stored in code.</summary>
public sealed class JwtOptions
{
    public string Key { get; set; } = "";
    public string Issuer { get; set; } = "ClinicScheduler";
    public string Audience { get; set; } = "ClinicScheduler";
    public int ExpiresMinutes { get; set; } = 60;

    public SymmetricSecurityKey SigningKey()
    {
        if (string.IsNullOrWhiteSpace(Key) || Key.Length < 32)
        {
            throw new InvalidOperationException(
                "Configuration value 'Jwt:Key' (environment variable Jwt__Key) must be set to a secret of at least 32 characters.");
        }

        return new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Key));
    }

    public TokenValidationParameters ToValidationParameters() => new()
    {
        ValidateIssuer = true,
        ValidIssuer = Issuer,
        ValidateAudience = true,
        ValidAudience = Audience,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = SigningKey(),
        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromSeconds(30),
        NameClaimType = ClaimNames.Subject,
        RoleClaimType = ClaimNames.Role,
    };
}
