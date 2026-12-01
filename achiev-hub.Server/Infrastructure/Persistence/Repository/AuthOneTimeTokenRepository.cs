using System.Data;
using achiev_hub.Server.Application.Auth.Interfaces;
using achiev_hub.Server.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace achiev_hub.Server.Infrastructure.Persistence.Repository;

public sealed class AuthOneTimeTokenRepository : IAuthOneTimeTokenRepository
{
    private readonly ApplicationDbContext _db;

    public AuthOneTimeTokenRepository(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<bool> TryInsertAsync(
        string purpose,
        string key,
        string? payload,
        DateTimeOffset expiresAt,
        CancellationToken cancellationToken = default)
    {
        _db.AuthOneTimeTokens.Add(new AuthOneTimeToken
        {
            Purpose = purpose,
            Key = key,
            Payload = payload,
            ExpiresAt = expiresAt
        });

        try
        {
            await _db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            DetachAddedTokens();
            return false;
        }
    }

    public async Task<string?> TryGetPayloadAsync(
        string purpose,
        string key,
        CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.UtcNow;
        var token = await _db.AuthOneTimeTokens
            .AsNoTracking()
            .FirstOrDefaultAsync(
                t => t.Purpose == purpose
                    && t.Key == key
                    && t.ConsumedAt == null
                    && t.ExpiresAt > now,
                cancellationToken);

        return token?.Payload;
    }

    public async Task<(bool Success, string? Payload)> TryConsumeAsync(
        string purpose,
        string key,
        CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.UtcNow;

        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);

        var token = await _db.AuthOneTimeTokens
            .FirstOrDefaultAsync(
                t => t.Purpose == purpose
                    && t.Key == key
                    && t.ConsumedAt == null
                    && t.ExpiresAt > now,
                cancellationToken);

        if (token is null)
        {
            await tx.RollbackAsync(cancellationToken);
            return (false, null);
        }

        token.ConsumedAt = now;
        await _db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return (true, token.Payload);
    }

    public Task<int> PurgeExpiredAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.UtcNow;
        return _db.AuthOneTimeTokens
            .Where(t => t.ExpiresAt < now || t.ConsumedAt != null)
            .ExecuteDeleteAsync(cancellationToken);
    }

    private void DetachAddedTokens()
    {
        foreach (var entry in _db.ChangeTracker.Entries<AuthOneTimeToken>()
                     .Where(e => e.State == EntityState.Added)
                     .ToList())
        {
            entry.State = EntityState.Detached;
        }
    }

    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is PostgresException postgres
        && postgres.SqlState == PostgresErrorCodes.UniqueViolation;
}
