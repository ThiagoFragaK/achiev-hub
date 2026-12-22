using achiev_hub.Server.Application.Users.Interfaces;
using achiev_hub.Server.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace achiev_hub.Server.Infrastructure.Persistence;

public sealed class UserDataPurger : IUserDataPurger
{
    private readonly ApplicationDbContext _db;

    public UserDataPurger(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task PurgeAsync(int userId, string email, string? steamId, CancellationToken cancellationToken = default)
    {
        var normalizedEmail = email.Trim();
        var userIdPayload = userId.ToString();
        var emailJsonFragment = $"\"Email\":\"{normalizedEmail}\"";

        await _db.SyncErrorLogs
            .Where(log => log.UserId == userId)
            .ExecuteDeleteAsync(cancellationToken);

        await _db.EmailVerifications
            .Where(v => v.Email == normalizedEmail)
            .ExecuteDeleteAsync(cancellationToken);

        await _db.PasswordResets
            .Where(r =>
                r.Email == normalizedEmail
                || (steamId != null && r.SteamId == steamId))
            .ExecuteDeleteAsync(cancellationToken);

        await _db.AuthOneTimeTokens
            .Where(t =>
                (t.Purpose == AuthOneTimeTokenPurposes.Link && t.Payload == userIdPayload)
                || (t.Purpose == AuthOneTimeTokenPurposes.Exchange
                    && t.Payload != null
                    && t.Payload.Contains(emailJsonFragment)))
            .ExecuteDeleteAsync(cancellationToken);
    }
}
