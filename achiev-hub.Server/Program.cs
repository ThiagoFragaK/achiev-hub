using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using achiev_hub.Server.Api.ExceptionHandling;
using achiev_hub.Server.Application.Achievements;
using achiev_hub.Server.Application.Achievements.Interfaces;
using achiev_hub.Server.Application.Auth;
using achiev_hub.Server.Application.Auth.Interfaces;
using achiev_hub.Server.Application.Common;
using achiev_hub.Server.Application.Common.Interfaces;
using achiev_hub.Server.Application.Games;
using achiev_hub.Server.Application.Games.Interfaces;
using achiev_hub.Server.Application.Goals;
using achiev_hub.Server.Application.Goals.Interfaces;
using achiev_hub.Server.Application.Stats;
using achiev_hub.Server.Application.Stats.Interfaces;
using achiev_hub.Server.Application.Steam;
using achiev_hub.Server.Application.Steam.Interfaces;
using achiev_hub.Server.Application.Users;
using achiev_hub.Server.Application.Users.Interfaces;
using achiev_hub.Server.Domain.Entities;
using achiev_hub.Server.Domain.Interfaces;
using achiev_hub.Server.Infrastructure.Auth;
using achiev_hub.Server.Infrastructure.Email;
using achiev_hub.Server.Infrastructure.HealthChecks;
using achiev_hub.Server.Infrastructure.HealthChecks.Interfaces;
using achiev_hub.Server.Infrastructure.Messaging;
using achiev_hub.Server.Infrastructure.Messaging.Interfaces;
using achiev_hub.Server.Infrastructure.Options;
using achiev_hub.Server.Infrastructure.Persistence;
using achiev_hub.Server.Infrastructure.Persistence.Repository;
using achiev_hub.Server.Infrastructure.Security;
using achiev_hub.Server.Infrastructure.Startup;
using achiev_hub.Server.Infrastructure.Startup.Interfaces;
using achiev_hub.Server.Infrastructure.Steam;
using achiev_hub.Server.Infrastructure.Workers;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

SecurityConfiguration.Validate(builder.Configuration, builder.Environment);

if (builder.Environment.IsDevelopment())
{
    builder.Configuration.AddJsonFile(
        "appsettings.Development.local.json",
        optional: true,
        reloadOnChange: true);
}

builder.Services.Configure<SteamApiOptions>(builder.Configuration.GetSection(SteamApiOptions.SectionName));
builder.Services.Configure<SteamOpenIdOptions>(builder.Configuration.GetSection(SteamOpenIdOptions.SectionName));
builder.Services.Configure<AuthOptions>(builder.Configuration.GetSection(AuthOptions.SectionName));
builder.Services.Configure<PostmarkOptions>(builder.Configuration.GetSection(PostmarkOptions.SectionName));
builder.Services.Configure<ZeroBounceOptions>(builder.Configuration.GetSection(ZeroBounceOptions.SectionName));
builder.Services.Configure<RabbitMqOptions>(builder.Configuration.GetSection(RabbitMqOptions.SectionName));
builder.Services.Configure<JwtSettings>(builder.Configuration.GetSection("Jwt"));
builder.Services.Configure<StartupHealthCheckOptions>(builder.Configuration.GetSection(StartupHealthCheckOptions.SectionName));
builder.Services.AddSingleton<IJwtTokenService, JwtTokenService>();
builder.Services.AddExceptionHandler<DomainExceptionHandler>();
builder.Services.AddProblemDetails();
builder.Services.AddHttpClient<ISteamApiClient, SteamApiClient>();
builder.Services.AddHttpClient<IEmailAddressValidator, ZeroBounceEmailValidator>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(35);
});
builder.Services.AddHttpClient("SteamOpenId");
builder.Services.AddScoped<IAuthOneTimeTokenRepository, AuthOneTimeTokenRepository>();
builder.Services.AddScoped<ISteamOpenIdValidator>(sp =>
{
    var httpClient = sp.GetRequiredService<IHttpClientFactory>().CreateClient("SteamOpenId");
    return new SteamOpenIdValidator(
        httpClient,
        sp.GetRequiredService<IAuthOneTimeTokenRepository>(),
        sp.GetRequiredService<IOptions<SteamOpenIdOptions>>());
});
builder.Services.AddSingleton<IRabbitMqConnectionFactory, RabbitMqConnectionFactory>();
builder.Services.AddSingleton<ISteamSyncClient, SteamSyncClient>();

// Startup sequence. Health checks run in registration order: Database first, then RabbitMQ.
builder.Services.AddSingleton<IStartupHealthCheck, DatabaseHealthCheck>();
builder.Services.AddSingleton<IStartupHealthCheck, RabbitMqHealthCheck>();
builder.Services.AddSingleton<IStartupTask, RabbitMqTopologyInitializer>();
builder.Services.AddSingleton<StartupOrchestrator>();
builder.Services.AddHostedService<AuthDataPurgeWorker>();
builder.Services.AddHostedService<SyncErrorLogPurgeWorker>();

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddMemoryCache(options =>
{
    options.SizeLimit = 2048;
});
builder.Services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();
builder.Services.AddScoped<IUsersGameRepository, UsersGameRepository>();
builder.Services.AddScoped<IUsersAchievementRepository, UsersAchievementRepository>();
builder.Services.AddScoped<IGameRepository, GameRepository>();
builder.Services.AddScoped<IAchievementRepository, AchievementRepository>();
builder.Services.AddScoped<IGoalRepository, GoalRepository>();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IUserSyncStatusRepository, UserSyncStatusRepository>();
builder.Services.AddScoped<IPlayersService, PlayersService>();
builder.Services.AddScoped<IGamesService, GamesService>();
builder.Services.AddScoped<ISteamSyncService, SteamSyncService>();
builder.Services.AddScoped<ISyncStatusService, SyncStatusService>();
builder.Services.AddScoped<IUserDataPurger, UserDataPurger>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IUserStatsService, UserStatsService>();
builder.Services.AddScoped<IAuthenticationService, AuthenticationService>();
builder.Services.AddScoped<IRegistrationService, RegistrationService>();
builder.Services.AddScoped<IPasswordResetService, PasswordResetService>();
builder.Services.AddScoped<IEmailSender, PostmarkEmailSender>();
builder.Services.AddScoped<IGameService, GameService>();
builder.Services.AddScoped<IAchievementService, AchievementService>();
builder.Services.AddScoped<IGoalService, GoalService>();
builder.Services.AddScoped<IUsersGameService, UsersGameService>();
builder.Services.AddScoped<IUsersAchievementService, UsersAchievementService>();
builder.Services.AddScoped<IGoalAchievementService, GoalAchievementService>();

var jwtSettings = builder.Configuration.GetSection("Jwt").Get<JwtSettings>() ?? new JwtSettings();
var key = Encoding.UTF8.GetBytes(jwtSettings.Key);

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtSettings.Issuer,
            ValidAudience = jwtSettings.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(key),
            ClockSkew = TimeSpan.Zero
        };

        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                // Prefer Authorization header when present; otherwise read HttpOnly auth cookie.
                if (string.IsNullOrEmpty(context.Token))
                {
                    context.Token = AuthCookie.Read(context.Request);
                }

                return Task.CompletedTask;
            },
            OnTokenValidated = async context =>
            {
                var userIdClaim = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier)
                    ?? context.Principal?.FindFirstValue(JwtRegisteredClaimNames.Sub);
                var tokenVersionClaim = context.Principal?.FindFirstValue("token_version");

                if (!int.TryParse(userIdClaim, out var userId) || !int.TryParse(tokenVersionClaim, out var tokenVersion))
                {
                    context.Fail("Invalid token claims.");
                    return;
                }

                var cache = context.HttpContext.RequestServices.GetRequiredService<IMemoryCache>();
                var cacheKey = $"token_version:{userId}";
                if (!cache.TryGetValue(cacheKey, out int cachedVersion))
                {
                    var auth = context.HttpContext.RequestServices.GetRequiredService<IAuthenticationService>();
                    var version = await auth.GetTokenVersionAsync(userId);
                    if (version is null)
                    {
                        context.Fail("Token has been revoked.");
                        return;
                    }

                    cachedVersion = version.Value;
                    cache.Set(
                        cacheKey,
                        cachedVersion,
                        new MemoryCacheEntryOptions
                        {
                            AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(45),
                            Size = 1
                        });
                }

                if (cachedVersion != tokenVersion)
                {
                    context.Fail("Token has been revoked.");
                }
            }
        };
    });

builder.Services.AddAuthorization();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddFixedWindowLimiter("auth", limiter =>
    {
        limiter.Window = TimeSpan.FromMinutes(1);
        limiter.PermitLimit = 20;
        limiter.QueueLimit = 0;
    });
    options.AddFixedWindowLimiter("steam", limiter =>
    {
        limiter.Window = TimeSpan.FromMinutes(1);
        limiter.PermitLimit = 60;
        limiter.QueueLimit = 0;
    });
});
builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor
        | ForwardedHeaders.XForwardedProto
        | ForwardedHeaders.XForwardedHost;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

var app = builder.Build();

if (!await app.Services.GetRequiredService<StartupOrchestrator>().RunAsync())
{
    app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Startup")
        .LogCritical("Startup checks failed; shutting down.");
    Environment.ExitCode = 1;
    return;
}

try
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    await DbSeeder.SeedAsync(db, app.Environment);
}
catch (Exception ex) when (ex is Npgsql.NpgsqlException or InvalidOperationException)
{
    var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Startup");
    logger.LogError(ex,
        "Database startup failed. Check ConnectionStrings__DefaultConnection (or appsettings) Host, Port, " +
        "Database, Username, and Password.");
    throw;
}

app.UseForwardedHeaders();
app.UseExceptionHandler();

app.UseDefaultFiles();
app.MapStaticAssets();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
else
{
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseSecurityHeaders();
app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.MapFallbackToFile("/index.html");

app.Run();

public partial class Program;
