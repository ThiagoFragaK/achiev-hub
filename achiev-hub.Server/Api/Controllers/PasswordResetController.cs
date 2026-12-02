using achiev_hub.Server.Application.Auth;
using achiev_hub.Server.Application.Auth.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace achiev_hub.Server.Api.Controllers;

[ApiController]
[Route("api/password-reset")]
[EnableRateLimiting("auth")]
public class PasswordResetController : ControllerBase
{
    private readonly IPasswordResetService _service;

    public PasswordResetController(IPasswordResetService service)
    {
        _service = service;
    }

    [AllowAnonymous]
    [HttpPost("send-code")]
    public async Task<IActionResult> SendCode(
        [FromBody] SendPasswordResetCodeRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _service.SendCodeAsync(request.Email, request.SteamId, cancellationToken);
            if (AuthResult.IsError(result, out var error))
            {
                return StatusCode(error.HttpStatus, new { message = error.Message });
            }

            return Ok(result);
        }
        catch (InvalidOperationException ex)
        {
            return StatusCode(503, new { message = ex.Message });
        }
    }

    [AllowAnonymous]
    [HttpPost("confirm-code")]
    public async Task<IActionResult> ConfirmCode(
        [FromBody] ConfirmPasswordResetCodeRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _service.ConfirmCodeAsync(
            request.Email,
            request.SteamId,
            request.Code,
            cancellationToken);
        if (AuthResult.IsError(result, out var error))
        {
            return StatusCode(error.HttpStatus, new { message = error.Message });
        }

        return Ok(new
        {
            success = true,
            message = "Code verified",
            data = result
        });
    }

    [AllowAnonymous]
    [HttpPost("reset")]
    public async Task<IActionResult> Reset(
        [FromBody] ResetPasswordRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _service.ResetPasswordAsync(
            request.Email,
            request.SteamId,
            request.PasswordResetToken,
            request.Password,
            cancellationToken);
        if (AuthResult.IsError(result, out var error))
        {
            return StatusCode(error.HttpStatus, new { message = error.Message });
        }

        return Ok(result);
    }
}
