using System.Security.Claims;
using achiev_hub.Server.Application.Auth;
using achiev_hub.Server.Application.Auth.Interfaces;
using achiev_hub.Server.Infrastructure.Auth;
using achiev_hub.Server.Infrastructure.Options;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace achiev_hub.Server.Api.Controllers;

[ApiController]
[Route("api/auth/steam")]
[EnableRateLimiting("auth")]
public class SteamOpenIdController : ControllerBase
{
    private readonly ISteamOpenIdValidator _openId;
    private readonly IAuthenticationService _auth;
    private readonly SteamOpenIdOptions _options;
    private readonly JwtSettings _jwtSettings;

    public SteamOpenIdController(
        ISteamOpenIdValidator openId,
        IAuthenticationService auth,
        IOptions<SteamOpenIdOptions> options,
        IOptions<JwtSettings> jwtSettings)
    {
        _openId = openId;
        _auth = auth;
        _options = options.Value;
        _jwtSettings = jwtSettings.Value;
    }

    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> Begin([FromQuery] bool link = false, CancellationToken cancellationToken = default)
    {
        var state = _openId.CreateState();
        if (link)
        {
            if (User.Identity?.IsAuthenticated != true)
            {
                return Unauthorized(new { message = "Login required to link a Steam account." });
            }

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(userId, out var id))
            {
                return Unauthorized();
            }

            try
            {
                await _auth.BeginSteamLinkAsync(id, state, cancellationToken);
            }
            catch (InvalidOperationException)
            {
                return StatusCode(StatusCodes.Status500InternalServerError, new { message = "Unable to start Steam link." });
            }
        }

        Response.Cookies.Append(
            SteamOpenIdValidator.StateCookieName,
            state,
            new CookieOptions
            {
                HttpOnly = true,
                Secure = Request.IsHttps,
                SameSite = SameSiteMode.Lax,
                IsEssential = true,
                MaxAge = TimeSpan.FromMinutes(10),
                Path = "/"
            });

        var redirectUri = await _openId.BuildLoginRedirectUriAsync(state, Request, cancellationToken);
        return Redirect(redirectUri.ToString());
    }

    [AllowAnonymous]
    [HttpGet("callback")]
    public async Task<IActionResult> Callback(CancellationToken cancellationToken)
    {
        Request.Cookies.TryGetValue(SteamOpenIdValidator.StateCookieName, out var stateCookie);
        Response.Cookies.Delete(SteamOpenIdValidator.StateCookieName);

        var validation = await _openId.ValidateCallbackAsync(Request.Query, stateCookie, cancellationToken);
        if (!validation.Success)
        {
            return Redirect($"{_options.FrontendErrorPath}?steam_error={Uri.EscapeDataString(validation.Error ?? "openid_failed")}");
        }

        var authResult = await _auth.CompleteSteamOpenIdAsync(
            validation.SteamId!,
            stateCookie,
            cancellationToken);

        if (AuthResult.IsError(authResult, out var error))
        {
            var q = error.HttpStatus == 404
                ? $"steamId={Uri.EscapeDataString(validation.SteamId!)}&steam_error={Uri.EscapeDataString(error.Message)}"
                : $"steam_error={Uri.EscapeDataString(error.Message)}";
            return Redirect($"{_options.FrontendErrorPath}?{q}");
        }

        var complete = (SteamOpenIdCompleteDto)authResult;
        return Redirect($"/login?steam_code={Uri.EscapeDataString(complete.ExchangeCode)}");
    }

    [AllowAnonymous]
    [HttpPost("exchange")]
    public async Task<IActionResult> Exchange(
        [FromBody] SteamCodeExchangeRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Code))
        {
            return BadRequest(new { message = "code is required" });
        }

        var result = await _auth.ExchangeSteamCodeAsync(request.Code, cancellationToken);
        if (AuthResult.IsError(result, out var error))
        {
            return StatusCode(error.HttpStatus, new { message = error.Message });
        }

        var login = (LoginResponseDto)result;
        AuthCookie.Append(Response, Request, login.AccessToken, _jwtSettings.ExpiryMinutes);
        return Ok(new
        {
            success = true,
            data = new
            {
                accessToken = (string?)null,
                tokenType = "Cookie",
                user = login.User
            }
        });
    }
}

public sealed class SteamCodeExchangeRequest
{
    public string Code { get; set; } = string.Empty;
}
