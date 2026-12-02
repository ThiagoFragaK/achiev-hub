using System.Security.Cryptography;
using System.Text;
using achiev_hub.Server.Application.Auth.Interfaces;
using achiev_hub.Server.Application.Common.Interfaces;
using achiev_hub.Server.Domain.Entities;

namespace achiev_hub.Server.Application.Auth;

public class PasswordResetService : IPasswordResetService
{
    public const int ResendCooldownSeconds = 60;
    public const int MaxFailedAttempts = 5;
    private static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan ConsumeTokenLifetime = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);
    private const string GenericCodeInvalid = "Verification code is invalid or expired";
    private const string GenericResetInvalid = "Password reset is invalid or expired";

    private readonly IRepository<User> _users;
    private readonly IRepository<PasswordReset> _resets;
    private readonly IEmailSender _emailSender;
    private readonly IEmailAddressValidator _emailAddressValidator;
    private readonly ILogger<PasswordResetService> _logger;

    public PasswordResetService(
        IRepository<User> users,
        IRepository<PasswordReset> resets,
        IEmailSender emailSender,
        IEmailAddressValidator emailAddressValidator,
        ILogger<PasswordResetService> logger)
    {
        _users = users;
        _resets = resets;
        _emailSender = emailSender;
        _emailAddressValidator = emailAddressValidator;
        _logger = logger;
    }

    public async Task<object> SendCodeAsync(
        string email,
        string steamId,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = NormalizeEmail(email);
        var normalizedSteamId = NormalizeSteamId(steamId);

        if (string.IsNullOrWhiteSpace(normalizedEmail) || string.IsNullOrWhiteSpace(normalizedSteamId))
        {
            return AuthResult.Fail("Steam ID and email are required", 422);
        }

        var user = await _users.FirstOrDefaultAsync(
            u => u.Email == normalizedEmail && u.SteamId == normalizedSteamId,
            trackChanges: false,
            cancellationToken);

        // Anti-enumeration: same success path when no matching account.
        if (user is null)
        {
            return new { success = true, message = "Password reset code sent", cooldownSeconds = ResendCooldownSeconds };
        }

        var existing = await _resets.FirstOrDefaultAsync(
            r => r.Email == normalizedEmail,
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
            existing = new PasswordReset
            {
                Email = normalizedEmail,
                SteamId = normalizedSteamId
            };
            await _resets.AddAsync(existing, cancellationToken);
        }

        existing.SteamId = normalizedSteamId;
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
            "Your Achievements Hub password reset code",
            $"Your password reset code is {code}. It expires in 15 minutes.",
            cancellationToken);

        await _resets.SaveChangesAsync(cancellationToken);

        return new { success = true, message = "Password reset code sent", cooldownSeconds = ResendCooldownSeconds };
    }

    public async Task<object> ConfirmCodeAsync(
        string email,
        string steamId,
        string code,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = NormalizeEmail(email);
        var normalizedSteamId = NormalizeSteamId(steamId);

        if (string.IsNullOrWhiteSpace(normalizedEmail)
            || string.IsNullOrWhiteSpace(normalizedSteamId)
            || string.IsNullOrWhiteSpace(code))
        {
            return AuthResult.Fail("Steam ID, email, and code are required", 422);
        }

        var reset = await _resets.FirstOrDefaultAsync(
            r => r.Email == normalizedEmail && r.SteamId == normalizedSteamId,
            trackChanges: true,
            cancellationToken);

        var now = DateTime.UtcNow;
        if (reset is null || reset.ExpiresAt < now)
        {
            return AuthResult.Fail(GenericCodeInvalid, 400);
        }

        if (reset.LockedUntil is DateTime lockedUntil && lockedUntil > now)
        {
            return AuthResult.Fail("Too many failed attempts. Please try again later.", 429);
        }

        if (!SecureEquals(reset.CodeHash, HashValue(code.Trim())))
        {
            reset.FailedAttempts++;
            if (reset.FailedAttempts >= MaxFailedAttempts)
            {
                reset.LockedUntil = now.Add(LockoutDuration);
            }

            await _resets.SaveChangesAsync(cancellationToken);
            return AuthResult.Fail(GenericCodeInvalid, 400);
        }

        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        reset.VerifiedAt = now;
        reset.ConsumeTokenHash = HashValue(token);
        reset.ConsumeTokenExpiresAt = now.Add(ConsumeTokenLifetime);
        reset.CodeHash = string.Empty;
        reset.FailedAttempts = 0;
        reset.LockedUntil = null;

        await _resets.SaveChangesAsync(cancellationToken);

        return new ConfirmPasswordResetCodeResponseDto { PasswordResetToken = token };
    }

    public async Task<object> ResetPasswordAsync(
        string email,
        string steamId,
        string passwordResetToken,
        string password,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = NormalizeEmail(email);
        var normalizedSteamId = NormalizeSteamId(steamId);

        if (string.IsNullOrWhiteSpace(normalizedEmail)
            || string.IsNullOrWhiteSpace(normalizedSteamId)
            || string.IsNullOrWhiteSpace(passwordResetToken)
            || string.IsNullOrWhiteSpace(password))
        {
            return AuthResult.Fail("Steam ID, email, reset token, and password are required", 422);
        }

        if (!PasswordValidator.IsValid(password, out var passwordError))
        {
            return AuthResult.Fail(passwordError, 422);
        }

        var reset = await _resets.FirstOrDefaultAsync(
            r => r.Email == normalizedEmail && r.SteamId == normalizedSteamId,
            trackChanges: true,
            cancellationToken);

        if (reset is null
            || reset.VerifiedAt is null
            || reset.ConsumeTokenHash is null
            || reset.ConsumeTokenExpiresAt is null
            || reset.ConsumeTokenExpiresAt < DateTime.UtcNow
            || !SecureEquals(reset.ConsumeTokenHash, HashValue(passwordResetToken)))
        {
            return AuthResult.Fail(GenericResetInvalid, 400);
        }

        var user = await _users.FirstOrDefaultAsync(
            u => u.Email == normalizedEmail && u.SteamId == normalizedSteamId,
            trackChanges: true,
            cancellationToken);

        if (user is null)
        {
            return AuthResult.Fail(GenericResetInvalid, 400);
        }

        user.Password = BCrypt.Net.BCrypt.HashPassword(password);
        user.TokenVersion++;

        _resets.Remove(reset);

        await _users.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Password reset completed for user {UserId}", user.Id);

        return new { success = true, message = "Password has been reset. You can log in now." };
    }

    private static string NormalizeEmail(string? email) =>
        string.IsNullOrWhiteSpace(email) ? string.Empty : email.Trim().ToLowerInvariant();

    private static string NormalizeSteamId(string? steamId) =>
        string.IsNullOrWhiteSpace(steamId) ? string.Empty : steamId.Trim();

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
