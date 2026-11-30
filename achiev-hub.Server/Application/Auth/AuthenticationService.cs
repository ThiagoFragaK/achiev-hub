using System.Text.Json;
using achiev_hub.Server.Application.Auth.Interfaces;
using achiev_hub.Server.Application.Common;
using achiev_hub.Server.Application.Common.Interfaces;
using achiev_hub.Server.Application.Steam.Interfaces;
using achiev_hub.Server.Domain.Entities;
using achiev_hub.Server.Domain.Enums;

namespace achiev_hub.Server.Application.Auth;

public class AuthenticationService : IAuthenticationService
{
    private static readonly TimeSpan LinkLifetime = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan ExchangeLifetime = TimeSpan.FromMinutes(2);

    private readonly IRepository<User> _users;
    private readonly IAuthOneTimeTokenRepository _tokens;
    private readonly IJwtTokenService _jwtTokenService;
    private readonly ISteamSyncClient _steamSyncClient;
    private readonly ILogger<AuthenticationService> _logger;

    public AuthenticationService(
        IRepository<User> users,
        IAuthOneTimeTokenRepository tokens,
        IJwtTokenService jwtTokenService,
        ISteamSyncClient steamSyncClient,
        ILogger<AuthenticationService> logger)
    {
        _users = users;
        _tokens = tokens;
        _jwtTokenService = jwtTokenService;
        _steamSyncClient = steamSyncClient;
        _logger = logger;
    }

    public async Task<object> LoginAsync(string steamId, string password, CancellationToken cancellationToken = default)
    {
        var normalizedSteamId = steamId.Trim();
        var user = await _users.FirstOrDefaultAsync(
            u => u.SteamId == normalizedSteamId,
            trackChanges: true,
            cancellationToken);

        if (user is null || !BCrypt.Net.BCrypt.Verify(password, user.Password))
        {
            return AuthResult.Fail("Invalid credentials", 401);
        }

        if (user.Status == (int)StatusEnum.Inactive)
        {
            return AuthResult.Fail("Account is inactive", 403);
        }

        user.LastLogin = DateTime.UtcNow;
        await _users.SaveChangesAsync(cancellationToken);

        return ToLoginResponse(user);
    }

    public async Task<object> LoginWithVerifiedSteamIdAsync(string steamId, CancellationToken cancellationToken = default)
    {
        var normalizedSteamId = steamId.Trim();
        var user = await _users.FirstOrDefaultAsync(
            u => u.SteamId == normalizedSteamId,
            trackChanges: true,
            cancellationToken);

        var created = false;
        if (user is null)
        {
            user = new User
            {
                Email = $"steam_{normalizedSteamId}@steam.local",
                SteamId = normalizedSteamId,
                Password = BCrypt.Net.BCrypt.HashPassword(Guid.NewGuid().ToString("N")),
                Role = "user",
                Status = (int)StatusEnum.FirstSync,
                IsEmailVerified = false,
                TokenVersion = 0
            };

            await _users.AddAsync(user, cancellationToken);
            try
            {
                await _users.SaveChangesAsync(cancellationToken);
                created = true;
            }
            catch (ConflictException)
            {
                _users.Remove(user);
                user = await _users.FirstOrDefaultAsync(
                    u => u.SteamId == normalizedSteamId,
                    trackChanges: true,
                    cancellationToken);

                if (user is null)
                {
                    return AuthResult.Fail("Unable to complete Steam login. Please try again.", 500);
                }
            }
        }

        if (user.Status == (int)StatusEnum.Inactive)
        {
            return AuthResult.Fail("Account is inactive", 403);
        }

        user.LastLogin = DateTime.UtcNow;
        await _users.SaveChangesAsync(cancellationToken);

        if (created)
        {
            try
            {
                await _steamSyncClient.PublishFirstSyncAsync(user.Id, user.SteamId!, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to enqueue FirstSync for Steam-created user {UserId}", user.Id);
            }
        }

        return ToLoginResponse(user);
    }

    public async Task<object> LinkVerifiedSteamIdAsync(int userId, string steamId, CancellationToken cancellationToken = default)
    {
        var normalizedSteamId = steamId.Trim();
        var user = await _users.GetByIdAsync(userId, cancellationToken);
        if (user is null)
        {
            return AuthResult.Fail("User not found", 404);
        }

        var owner = await _users.FirstOrDefaultAsync(
            u => u.SteamId == normalizedSteamId,
            trackChanges: false,
            cancellationToken);

        if (owner is not null && owner.Id != userId)
        {
            return AuthResult.Fail("This Steam account is already linked to another user.", 409);
        }

        user.SteamId = normalizedSteamId;
        user.TokenVersion++;
        await _users.SaveChangesAsync(cancellationToken);
        return ToLoginResponse(user);
    }

    public async Task LogoutAsync(int userId, CancellationToken cancellationToken = default)
    {
        var user = await _users.GetByIdAsync(userId, cancellationToken);
        if (user is not null)
        {
            user.TokenVersion++;
            await _users.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task<AuthUserDto?> GetCurrentUserAsync(int userId, CancellationToken cancellationToken = default)
    {
        var user = await _users.FirstOrDefaultAsync(u => u.Id == userId, trackChanges: false, cancellationToken);
        if (user is null)
        {
            return null;
        }

        return new AuthUserDto
        {
            Id = user.Id,
            Email = user.Email,
            SteamId = user.SteamId,
            Role = user.Role,
            ShowGoals = user.ShowGoals
        };
    }

    public async Task<int?> GetTokenVersionAsync(int userId, CancellationToken cancellationToken = default)
    {
        var user = await _users.FirstOrDefaultAsync(u => u.Id == userId, trackChanges: false, cancellationToken);
        return user?.TokenVersion;
    }

    public async Task BeginSteamLinkAsync(int userId, string state, CancellationToken cancellationToken = default)
    {
        var linked = await _tokens.TryInsertAsync(
            AuthOneTimeTokenPurposes.Link,
            state,
            userId.ToString(),
            DateTimeOffset.UtcNow.Add(LinkLifetime),
            cancellationToken);

        if (!linked)
        {
            throw new InvalidOperationException("Unable to start Steam link.");
        }
    }

    public async Task<object> CompleteSteamOpenIdAsync(
        string steamId,
        string? linkStateCookie,
        CancellationToken cancellationToken = default)
    {
        object authResult;
        var (linkOk, linkPayload) = string.IsNullOrWhiteSpace(linkStateCookie)
            ? (false, (string?)null)
            : await _tokens.TryConsumeAsync(AuthOneTimeTokenPurposes.Link, linkStateCookie, cancellationToken);

        if (linkOk && int.TryParse(linkPayload, out var linkUserId))
        {
            authResult = await LinkVerifiedSteamIdAsync(linkUserId, steamId, cancellationToken);
        }
        else
        {
            authResult = await LoginWithVerifiedSteamIdAsync(steamId, cancellationToken);
        }

        if (AuthResult.IsError(authResult, out _))
        {
            return authResult;
        }

        var login = (LoginResponseDto)authResult;
        var code = Convert.ToBase64String(Guid.NewGuid().ToByteArray())
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

        var exchanged = await _tokens.TryInsertAsync(
            AuthOneTimeTokenPurposes.Exchange,
            code,
            JsonSerializer.Serialize(login),
            DateTimeOffset.UtcNow.Add(ExchangeLifetime),
            cancellationToken);

        if (!exchanged)
        {
            return AuthResult.Fail("Unable to complete Steam login.", 500);
        }

        return new SteamOpenIdCompleteDto
        {
            Login = login,
            ExchangeCode = code
        };
    }

    public async Task<object> ExchangeSteamCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        var (ok, json) = await _tokens.TryConsumeAsync(
            AuthOneTimeTokenPurposes.Exchange,
            code.Trim(),
            cancellationToken);

        if (!ok || string.IsNullOrEmpty(json))
        {
            return AuthResult.Fail("Invalid or expired Steam login code.", 401);
        }

        var login = JsonSerializer.Deserialize<LoginResponseDto>(json);
        if (login is null || string.IsNullOrWhiteSpace(login.AccessToken))
        {
            return AuthResult.Fail("Invalid or expired Steam login code.", 401);
        }

        return login;
    }

    private LoginResponseDto ToLoginResponse(User user) => new()
    {
        AccessToken = _jwtTokenService.GenerateToken(user),
        TokenType = "Bearer",
        User = new AuthUserDto
        {
            Id = user.Id,
            Email = user.Email,
            SteamId = user.SteamId,
            Role = user.Role,
            ShowGoals = user.ShowGoals
        }
    };
}

public static class AuthResult
{
    public static AuthError Fail(string message, int httpStatus) => new(message, httpStatus);

    public static bool IsError(object result, out AuthError error)
    {
        if (result is AuthError authError)
        {
            error = authError;
            return true;
        }

        error = null!;
        return false;
    }
}

public sealed record AuthError(string Message, int HttpStatus);
