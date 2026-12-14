using ClinicScheduler.Api.Auth;
using ClinicScheduler.Api.Endpoints;
using ClinicScheduler.Core.Abstractions;
using ClinicScheduler.Core.Data;
using ClinicScheduler.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// ---- configuration: everything comes from environment variables / appsettings (no secrets in code) ----
builder.Services.AddOptions<JwtOptions>().Bind(builder.Configuration.GetSection("Jwt"));

var connectionString = builder.Configuration.GetConnectionString("Default");
var usePostgres = !string.IsNullOrWhiteSpace(connectionString);
if (usePostgres)
{
    builder.Services.AddPostgresStorage(connectionString!);
}
else
{
    // Local run without Docker / PostgreSQL (and used by the integration tests): data lives in memory.
    builder.Services.AddSingleton<IClinicDataStore>(_ => SampleData.CreateStore());
    builder.Services.AddSingleton<IUserStore>(_ => new InMemoryUserStore(SampleData.CreateUsers()));
}

builder.Services.AddSingleton<IClock, SystemClock>();
builder.Services.AddSingleton<TokenService>();
builder.Services.AddScoped<ClinicServices>();

// ---- authentication (JWT) and roles ----
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<JwtOptions>>((options, jwt) =>
    {
        options.MapInboundClaims = false; // keep claim names exactly as written in the token
        options.TokenValidationParameters = jwt.Value.ToValidationParameters();
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(Policies.AdminOnly, policy => policy.RequireRole(nameof(ClinicScheduler.Core.Models.UserRole.Admin)));
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "Clinic Scheduler API", Version = "v1" });
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Gaukite žetoną per POST /api/auth/login ir įklijuokite čia (be žodžio Bearer).",
    });
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" } },
            Array.Empty<string>()
        },
    });
});

var app = builder.Build();

if (usePostgres)
{
    InitializeDatabase(app);
}

// Shows which server process answered (the API keeps no request state, any instance can answer).
app.Use(async (context, next) =>
{
    context.Response.Headers["X-Instance"] = Environment.MachineName;
    await next();
});

app.UseSwagger();
app.UseSwaggerUI();
app.UseAuthentication();
app.UseAuthorization();
app.MapClinicApi();

app.Run();

static void InitializeDatabase(WebApplication app)
{
    // The database container may still be starting: retry for a short time.
    for (var attempt = 1; ; attempt++)
    {
        try
        {
            using var scope = app.Services.CreateScope();
            DatabaseInitializer.Initialize(scope.ServiceProvider.GetRequiredService<ClinicDbContext>());
            return;
        }
        catch (Exception ex) when (attempt < 20)
        {
            app.Logger.LogWarning("Database not ready (attempt {Attempt}): {Message}", attempt, ex.Message);
            Thread.Sleep(2000);
        }
    }
}

// Makes the entry point visible to WebApplicationFactory in the integration tests.
public partial class Program
{
}
