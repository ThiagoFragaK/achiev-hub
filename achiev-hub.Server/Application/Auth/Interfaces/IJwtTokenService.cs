using achiev_hub.Server.Domain.Entities;

namespace achiev_hub.Server.Application.Auth.Interfaces;

public interface IJwtTokenService
{
    string GenerateToken(User user);
}
