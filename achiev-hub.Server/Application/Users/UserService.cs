using achiev_hub.Server.Application.Auth;
using achiev_hub.Server.Application.Common;
using achiev_hub.Server.Application.Common.Interfaces;
using achiev_hub.Server.Application.Games;
using achiev_hub.Server.Application.Users.Interfaces;
using achiev_hub.Server.Domain.Entities;
using achiev_hub.Server.Domain.Enums;
using Microsoft.Extensions.Caching.Memory;

namespace achiev_hub.Server.Application.Users;

public class UserService : IUserService
{
    private readonly IRepository<User> _users;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IUserDataPurger _userDataPurger;
    private readonly IMemoryCache _cache;

    public UserService(
        IRepository<User> users,
        IUnitOfWork unitOfWork,
        IUserDataPurger userDataPurger,
        IMemoryCache cache)
    {
        _users = users;
        _unitOfWork = unitOfWork;
        _userDataPurger = userDataPurger;
        _cache = cache;
    }

    public async Task<UserDto> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        return Map(await GetRequiredAsync(id, cancellationToken));
    }

    public async Task<UserDto> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken = default)
    {
        if (!PasswordValidator.IsValid(request.Password, out var passwordError))
        {
            throw new BadRequestException(passwordError);
        }

        await EnsureEmailIsUniqueAsync(request.Email, null, cancellationToken);
        await EnsureSteamIdIsUniqueAsync(request.SteamId, null, cancellationToken);

        var user = new User
        {
            Email = request.Email.Trim(),
            SteamId = NormalizeSteamId(request.SteamId),
            Password = BCrypt.Net.BCrypt.HashPassword(request.Password),
            Role = "user",
            Status = (int)StatusEnum.Active,
            IsEmailVerified = true,
            TokenVersion = 0
        };

        await _users.AddAsync(user, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Map(user);
    }

    public async Task<UserDto> UpdateAsync(int id, UpdateUserRequest request, CancellationToken cancellationToken = default)
    {
        var user = await GetRequiredAsync(id, cancellationToken);
        await EnsureEmailIsUniqueAsync(request.Email, id, cancellationToken);
        await EnsureSteamIdIsUniqueAsync(request.SteamId, id, cancellationToken);

        var nextEmail = request.Email.Trim();
        var nextSteamId = NormalizeSteamId(request.SteamId);
        var credentialsChanged = !string.Equals(user.Email, nextEmail, StringComparison.Ordinal)
            || !string.Equals(user.SteamId, nextSteamId, StringComparison.Ordinal)
            || !string.IsNullOrWhiteSpace(request.Password);

        user.Email = nextEmail;
        user.SteamId = nextSteamId;
        if (!string.IsNullOrWhiteSpace(request.Password))
        {
            if (!PasswordValidator.IsValid(request.Password, out var passwordError))
            {
                throw new BadRequestException(passwordError);
            }

            user.Password = BCrypt.Net.BCrypt.HashPassword(request.Password);
        }

        if (credentialsChanged)
        {
            user.TokenVersion++;
        }

        _users.Update(user);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Map(user);
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        var user = await GetRequiredAsync(id, cancellationToken);
        var email = user.Email;
        var steamId = user.SteamId;

        await _userDataPurger.PurgeAsync(user.Id, email, steamId, cancellationToken);

        _users.Remove(user);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _cache.Remove($"token_version:{id}");
        if (!string.IsNullOrWhiteSpace(steamId))
        {
            _cache.Remove(RecentGamesCacheKeys.ForSteamId(steamId));
        }
    }

    private async Task<User> GetRequiredAsync(int id, CancellationToken cancellationToken)
    {
        return await _users.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"User {id} was not found.");
    }

    private async Task EnsureEmailIsUniqueAsync(string email, int? excludeId, CancellationToken cancellationToken)
    {
        var exists = await _users.AnyAsync(
            user => user.Email == email.Trim() && (!excludeId.HasValue || user.Id != excludeId.Value),
            cancellationToken);

        if (exists)
        {
            throw new ConflictException("Email is already in use.");
        }
    }

    private async Task EnsureSteamIdIsUniqueAsync(string? steamId, int? excludeId, CancellationToken cancellationToken)
    {
        var normalized = NormalizeSteamId(steamId);
        if (normalized is null)
        {
            return;
        }

        var exists = await _users.AnyAsync(
            user => user.SteamId == normalized && (!excludeId.HasValue || user.Id != excludeId.Value),
            cancellationToken);

        if (exists)
        {
            throw new ConflictException("Steam ID is already in use.");
        }
    }

    private static string? NormalizeSteamId(string? steamId)
    {
        return string.IsNullOrWhiteSpace(steamId) ? null : steamId.Trim();
    }

    private static UserDto Map(User user) => new()
    {
        Id = user.Id,
        Email = user.Email,
        SteamId = user.SteamId
    };
}
