using System.Security.Claims;
using System.Text.Json;
using achiev_hub.Server.Application.Auth;
using achiev_hub.Server.Application.Auth.Interfaces;
using achiev_hub.Server.Domain.Entities;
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
    private static readonly TimeSpan LinkLifetime = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan ExchangeLifetime = TimeSpan.FromMinutes(2);

    private readonly SteamOpenIdValidator _openId;
    private readonly IAuthenticationService _auth;
    private readonly IAuthOneTimeTokenStore _tokens;
    private readonly SteamOpenIdOptions _options;
    private readonly JwtSettings _jwtSettings;

    public SteamOpenIdController(
        SteamOpenIdValidator openId,
        IAuthenticationService auth,
        IAuthOneTimeTokenStore tokens,
        IOptions<SteamOpenIdOptions> options,
        IOptions<JwtSettings> jwtSettings)
    {
        _openId = openId;
        _auth = auth;
        _tokens = tokens;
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

            var linked = await _tokens.TryInsertAsync(
                AuthOneTimeTokenPurposes.Link,
                state,
                id.ToString(),
                DateTimeOffset.UtcNow.Add(LinkLifetime),
                cancellationToken);

            if (!linked)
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

        object authResult;
        var (linkOk, linkPayload) = string.IsNullOrWhiteSpace(stateCookie)
            ? (false, (string?)null)
            : await _tokens.TryConsumeAsync(AuthOneTimeTokenPurposes.Link, stateCookie, cancellationToken);

        if (linkOk && int.TryParse(linkPayload, out var linkUserId))
        {
            authResult = await _auth.LinkVerifiedSteamIdAsync(linkUserId, validation.SteamId!, cancellationToken);
        }
        else
        {
            authResult = await _auth.LoginWithVerifiedSteamIdAsync(validation.SteamId!, cancellationToken);
        }

        if (AuthResult.IsError(authResult, out var error))
        {
            var q = error.HttpStatus == 404
                ? $"steamId={Uri.EscapeDataString(validation.SteamId!)}&steam_error={Uri.EscapeDataString(error.Message)}"
                : $"steam_error={Uri.EscapeDataString(error.Message)}";
            return Redirect($"{_options.FrontendErrorPath}?{q}");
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
            return Redirect($"{_options.FrontendErrorPath}?steam_error={Uri.EscapeDataString("Unable to complete Steam login.")}");
        }

        return Redirect($"/login?steam_code={Uri.EscapeDataString(code)}");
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

        var (ok, json) = await _tokens.TryConsumeAsync(
            AuthOneTimeTokenPurposes.Exchange,
            request.Code.Trim(),
            cancellationToken);

        if (!ok || string.IsNullOrEmpty(json))
        {
            return Unauthorized(new { message = "Invalid or expired Steam login code." });
        }

        var login = JsonSerializer.Deserialize<LoginResponseDto>(json);
        if (login is null || string.IsNullOrWhiteSpace(login.AccessToken))
        {
            return Unauthorized(new { message = "Invalid or expired Steam login code." });
        }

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
