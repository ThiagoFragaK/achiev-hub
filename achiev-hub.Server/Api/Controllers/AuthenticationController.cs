using System.Security.Claims;
using achiev_hub.Server.Application.Auth;
using achiev_hub.Server.Application.Auth.Interfaces;
using achiev_hub.Server.Application.Common.Interfaces;
using achiev_hub.Server.Domain.Entities;
using achiev_hub.Server.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace achiev_hub.Server.Api.Controllers;

[ApiController]
[Route("api")]
[EnableRateLimiting("auth")]
public class AuthenticationController : ControllerBase
{
    private readonly IAuthenticationService _authenticationService;
    private readonly IRepository<User> _users;
    private readonly JwtSettings _jwtSettings;

    public AuthenticationController(
        IAuthenticationService AuthenticationService,
        IRepository<User> users,
        IOptions<JwtSettings> jwtSettings)
    {
        _authenticationService = AuthenticationService;
        _users = users;
        _jwtSettings = jwtSettings.Value;
    }

    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.SteamId) || string.IsNullOrWhiteSpace(request.Password))
        {
            return UnprocessableEntity(new { message = "Steam ID and password are required" });
        }

        var response = await _authenticationService.LoginAsync(request.SteamId, request.Password, cancellationToken);
        if (AuthResult.IsError(response, out var error))
        {
            return StatusCode(error.HttpStatus, new { message = error.Message });
        }

        return Ok(IssueSession((LoginResponseDto)response));
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<IActionResult> Me(CancellationToken cancellationToken)
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userIdClaim, out var userId))
        {
            return Unauthorized(new { message = "Invalid token" });
        }

        var user = await _users.FirstOrDefaultAsync(u => u.Id == userId, trackChanges: false, cancellationToken);
        if (user is null)
        {
            return Unauthorized(new { message = "User not found" });
        }

        return Ok(new
        {
            success = true,
            data = new
            {
                user = new AuthUserDto
                {
                    Id = user.Id,
                    Email = user.Email,
                    SteamId = user.SteamId,
                    Role = user.Role,
                    ShowGoals = user.ShowGoals
                }
            }
        });
    }

    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userIdClaim, out var userId))
        {
            return Unauthorized(new { message = "Invalid token" });
        }

        await _authenticationService.LogoutAsync(userId, cancellationToken);
        AuthCookie.Delete(Response, Request);
        return Ok(new { success = true, message = "Logged out successfully" });
    }

    private object IssueSession(LoginResponseDto login)
    {
        AuthCookie.Append(Response, Request, login.AccessToken, _jwtSettings.ExpiryMinutes);
        return new
        {
            success = true,
            message = "Login successful",
            data = new
            {
                accessToken = (string?)null,
                tokenType = "Cookie",
                user = login.User
            }
        };
    }
}
