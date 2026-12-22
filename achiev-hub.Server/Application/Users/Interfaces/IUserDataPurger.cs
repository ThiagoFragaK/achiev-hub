namespace achiev_hub.Server.Application.Users.Interfaces;

/// <summary>
/// Removes user-linked rows that are not covered by EF cascade deletes on <c>users</c>.
/// </summary>
public interface IUserDataPurger
{
    Task PurgeAsync(int userId, string email, string? steamId, CancellationToken cancellationToken = default);
}
