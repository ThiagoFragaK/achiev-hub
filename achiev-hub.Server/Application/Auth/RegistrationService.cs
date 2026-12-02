using System.Security.Cryptography;
using System.Text;
using achiev_hub.Server.Application.Auth.Interfaces;
using achiev_hub.Server.Application.Common.Interfaces;
using achiev_hub.Server.Application.Steam;
using achiev_hub.Server.Application.Steam.Interfaces;
using achiev_hub.Server.Application.Users;
using achiev_hub.Server.Domain.Entities;
using achiev_hub.Server.Domain.Enums;
using achiev_hub.Server.Domain.Interfaces;
using achiev_hub.Server.Infrastructure.Options;
using achiev_hub.Server.Infrastructure.Steam.Models;
using Microsoft.Extensions.Options;

namespace achiev_hub.Server.Application.Auth;

public class RegistrationService : IRegistrationService
{
    public const int ResendCooldownSeconds = 60;
    public const int MaxFailedAttempts = 5;
    private static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan ConsumeTokenLifetime = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);
    private const string GenericRegistrationConflict = "Unable to complete registration with the provided details.";
    private const string GenericVerificationInvalid = "Verification code is invalid or expired";

    private readonly IRepository<User> _users;
    private readonly IRepository<EmailVerification> _verifications;
    private readonly IEmailSender _emailSender;
    private readonly IEmailAddressValidator _emailAddressValidator;
    private readonly AuthOptions _authOptions;
    private readonly ISteamApiClient _steamApiClient;
    private readonly ISteamSyncClient _steamSyncClient;
    private readonly IJwtTokenService _jwtTokenService;
    private readonly ILogger<RegistrationService> _logger;

    public RegistrationService(
        IRepository<User> users,
        IRepository<EmailVerification> verifications,
        IEmailSender emailSender,
        IEmailAddressValidator emailAddressValidator,
        IOptions<AuthOptions> authOptions,
        ISteamApiClient steamApiClient,
        ISteamSyncClient steamSyncClient,
        IJwtTokenService jwtTokenService,
        ILogger<RegistrationService> logger)
    {
        _users = users;
        _verifications = verifications;
        _emailSender = emailSender;
        _emailAddressValidator = emailAddressValidator;
        _authOptions = authOptions.Value;
        _steamApiClient = steamApiClient;
        _steamSyncClient = steamSyncClient;
        _jwtTokenService = jwtTokenService;
        _logger = logger;
    }

    public async Task<object> ValidateSteamAsync(string steamId, CancellationToken cancellationToken = default)
    {
        var validation = await _steamApiClient.ValidateIdAsync(steamId, cancellationToken);
        if (validation.Status == SteamIdValidationStatus.InvalidFormat)
        {
            return AuthResult.Fail("Steam ID must be a 17-digit SteamID64", 422);
        }

        if (validation.Status == SteamIdValidationStatus.NotFound)
        {
            return AuthResult.Fail("Steam profile was not found. Check the Steam ID and profile visibility.", 404);
        }

        if (await _users.AnyAsync(u => u.SteamId == validation.SteamId, cancellationToken))
        {
            return AuthResult.Fail(GenericRegistrationConflict, 409);
        }

        return new
        {
            success = true,
            message = validation.IsLibraryPublic
                ? "Steam ID is valid"
                : "Steam ID is valid, but the profile is private. You can register; library sync stays off until game details are public.",
            data = new
            {
                steamId = validation.SteamId,
                personaName = validation.PersonaName,
                avatar = validation.Avatar,
                isLibraryPublic = validation.IsLibraryPublic,
                communityVisibilityState = validation.CommunityVisibilityState
            }
        };
    }

    public async Task<object> SendVerificationAsync(
        string email,
        string steamId,
        CancellationToken cancellationToken = default)
    {
        var steamValidation = await ValidateSteamAsync(steamId, cancellationToken);
        if (AuthResult.IsError(steamValidation, out var steamError))
        {
            return steamError;
        }

        var normalizedEmail = NormalizeEmail(email);
        if (string.IsNullOrWhiteSpace(normalizedEmail))
        {
            return AuthResult.Fail("Email is required", 422);
        }

        // Anti-enumeration: same success path whether or not the email is already registered.
        if (await _users.AnyAsync(u => u.Email == normalizedEmail, cancellationToken))
        {
            return new { success = true, message = "Verification code sent", cooldownSeconds = ResendCooldownSeconds };
        }

        var existing = await _verifications.FirstOrDefaultAsync(
            v => v.Email == normalizedEmail,
            trackChanges: true,
            cancellationToken);

        var now = DateTime.UtcNow;
        if (existing is not null)
        {
            if (existing.LockedUntil is DateTime lockedUntil && lockedUntil > now)
            {
                return AuthResult.Fail("Too many failed attempts. Please try again later.", 429);
            }

            var elapsed = now - existing.LastSentAt;
            if (elapsed < TimeSpan.FromSeconds(ResendCooldownSeconds))
            {
                var remaining = (int)Math.Ceiling(ResendCooldownSeconds - elapsed.TotalSeconds);
                return AuthResult.Fail($"Please wait {remaining} seconds before requesting another code.", 429);
            }
        }

        if (!await _emailAddressValidator.IsValidForDeliveryAsync(normalizedEmail, cancellationToken))
        {
            return AuthResult.Fail("Email address is invalid or cannot be used.", 422);
        }

        var code = RandomNumberGenerator.GetInt32(10_000_000, 100_000_000).ToString();
        var codeHash = HashValue(code);

        if (existing is null)
        {
            existing = new EmailVerification { Email = normalizedEmail };
            await _verifications.AddAsync(existing, cancellationToken);
        }

        existing.CodeHash = codeHash;
        existing.ExpiresAt = now.Add(CodeLifetime);
        existing.LastSentAt = now;
        existing.VerifiedAt = null;
        existing.ConsumeTokenHash = null;
        existing.ConsumeTokenExpiresAt = null;
        existing.FailedAttempts = 0;
        existing.LockedUntil = null;

        await _emailSender.SendAsync(
            normalizedEmail,
            "Your Achievements Hub verification code",
            $"Your verification code is {code}. It expires in 15 minutes.",
            cancellationToken);

        await _verifications.SaveChangesAsync(cancellationToken);

        return new { success = true, message = "Verification code sent", cooldownSeconds = ResendCooldownSeconds };
    }

    public async Task<object> ConfirmCodeAsync(string email, string code, CancellationToken cancellationToken = default)
    {
        var normalizedEmail = NormalizeEmail(email);
        if (string.IsNullOrWhiteSpace(normalizedEmail) || string.IsNullOrWhiteSpace(code))
        {
            return AuthResult.Fail("Email and code are required", 422);
        }

        var verification = await _verifications.FirstOrDefaultAsync(
            v => v.Email == normalizedEmail,
            trackChanges: true,
            cancellationToken);

        var now = DateTime.UtcNow;
        if (verification is null || verification.ExpiresAt < now)
        {
            return AuthResult.Fail(GenericVerificationInvalid, 400);
        }

        if (verification.LockedUntil is DateTime lockedUntil && lockedUntil > now)
        {
            return AuthResult.Fail("Too many failed attempts. Please try again later.", 429);
        }

        if (!SecureEquals(verification.CodeHash, HashValue(code.Trim())))
        {
            verification.FailedAttempts++;
            if (verification.FailedAttempts >= MaxFailedAttempts)
            {
                verification.LockedUntil = now.Add(LockoutDuration);
            }

            await _verifications.SaveChangesAsync(cancellationToken);
            return AuthResult.Fail(GenericVerificationInvalid, 400);
        }

        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        verification.VerifiedAt = now;
        verification.ConsumeTokenHash = HashValue(token);
        verification.ConsumeTokenExpiresAt = now.Add(ConsumeTokenLifetime);
        verification.CodeHash = string.Empty;
        verification.FailedAttempts = 0;
        verification.LockedUntil = null;

        await _verifications.SaveChangesAsync(cancellationToken);

        return new ConfirmCodeResponseDto { EmailVerifiedToken = token };
    }

    public async Task<object> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default)
    {
        var normalizedEmail = NormalizeEmail(request.Email);
        var requireEmailVerification = _authOptions.RequireEmailVerification;

        if (string.IsNullOrWhiteSpace(normalizedEmail)
            || string.IsNullOrWhiteSpace(request.SteamId)
            || string.IsNullOrWhiteSpace(request.Password)
            || (requireEmailVerification && string.IsNullOrWhiteSpace(request.EmailVerifiedToken)))
        {
            return AuthResult.Fail(
                requireEmailVerification
                    ? "Steam ID, email, password, and verified email token are required"
                    : "Steam ID, email, and password are required",
                422);
        }

        var steamValidation = await ValidateSteamAsync(request.SteamId, cancellationToken);
        if (AuthResult.IsError(steamValidation, out var steamError))
        {
            return steamError;
        }

        if (!PasswordValidator.IsValid(request.Password, out var passwordError))
        {
            return AuthResult.Fail(passwordError, 422);
        }

        if (await _users.AnyAsync(u => u.Email == normalizedEmail, cancellationToken))
        {
            return AuthResult.Fail(GenericRegistrationConflict, 409);
        }

        EmailVerification? verification = null;
        if (requireEmailVerification)
        {
            verification = await _verifications.FirstOrDefaultAsync(
                v => v.Email == normalizedEmail,
                trackChanges: true,
                cancellationToken);

            if (verification is null
                || verification.VerifiedAt is null
                || verification.ConsumeTokenHash is null
                || verification.ConsumeTokenExpiresAt is null
                || verification.ConsumeTokenExpiresAt < DateTime.UtcNow
                || !SecureEquals(verification.ConsumeTokenHash, HashValue(request.EmailVerifiedToken)))
            {
                return AuthResult.Fail("Email has not been verified", 400);
            }
        }

        var steamId = NormalizeSteamId(request.SteamId)!;
        var user = new User
        {
            Email = normalizedEmail,
            SteamId = steamId,
            Password = BCrypt.Net.BCrypt.HashPassword(request.Password),
            Role = "user",
            Status = (int)StatusEnum.FirstSync,
            IsEmailVerified = requireEmailVerification,
            TokenVersion = 0
        };

        await _users.AddAsync(user, cancellationToken);
        if (verification is not null)
        {
            _verifications.Remove(verification);
        }

        await _users.SaveChangesAsync(cancellationToken);

        var syncEnqueued = true;
        string? syncEnqueueError = null;
        try
        {
            await _steamSyncClient.PublishFirstSyncAsync(user.Id, user.SteamId!, cancellationToken);
        }
        catch (Exception ex)
        {
            syncEnqueued = false;
            syncEnqueueError = "Failed to enqueue first sync. You can retry from the status screen.";
            _logger.LogWarning(ex, "Failed to enqueue FirstSync for user {UserId}", user.Id);
        }

        return new RegisterResponseDto
        {
            AccessToken = _jwtTokenService.GenerateToken(user),
            User = new AuthUserDto
            {
                Id = user.Id,
                Email = user.Email,
                SteamId = user.SteamId,
                Role = user.Role,
                ShowGoals = user.ShowGoals
            },
            Status = user.Status,
            StatusLabel = StatusEnum.FirstSync.ToString(),
            Sync = new RegisterSyncSummaryDto
            {
                Status = syncEnqueued ? "Pending" : "failed_enqueue",
                Enqueued = syncEnqueued,
                LastError = syncEnqueueError
            }
        };
    }

    private static string NormalizeEmail(string? email) =>
        string.IsNullOrWhiteSpace(email) ? string.Empty : email.Trim().ToLowerInvariant();

    private static string? NormalizeSteamId(string? steamId) =>
        string.IsNullOrWhiteSpace(steamId) ? null : steamId.Trim();

    private static string HashValue(string value)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        return Convert.ToHexString(bytes);
    }

    private static bool SecureEquals(string a, string b)
    {
        var aBytes = Encoding.UTF8.GetBytes(a);
        var bBytes = Encoding.UTF8.GetBytes(b);
        return aBytes.Length == bBytes.Length && CryptographicOperations.FixedTimeEquals(aBytes, bBytes);
    }
}
