using achiev_hub.Server.Application.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace achiev_hub.Server.Api.ExceptionHandling;

public sealed class DomainExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var (status, title, detail, extensions) = Map(exception);
        if (status is null)
        {
            return false;
        }

        httpContext.Response.StatusCode = status.Value;

        if (exception is SteamSyncCooldownException cooldown)
        {
            httpContext.Response.Headers.RetryAfter = cooldown.RetryAfterSeconds.ToString();
        }

        var problem = new ProblemDetails
        {
            Status = status.Value,
            Title = title,
            Detail = detail,
            Type = $"https://httpstatuses.com/{status.Value}"
        };

        if (extensions is not null)
        {
            foreach (var (key, value) in extensions)
            {
                problem.Extensions[key] = value;
            }
        }

        await httpContext.Response.WriteAsJsonAsync(problem, cancellationToken);
        return true;
    }

    private static (int? Status, string Title, string Detail, Dictionary<string, object?>? Extensions) Map(
        Exception exception)
    {
        return exception switch
        {
            NotFoundException => (
                StatusCodes.Status404NotFound,
                "Not Found",
                exception.Message,
                null),
            ConflictException => (
                StatusCodes.Status409Conflict,
                "Conflict",
                exception.Message,
                null),
            BadRequestException => (
                StatusCodes.Status400BadRequest,
                "Bad Request",
                exception.Message,
                null),
            SteamSyncCooldownException cooldown => (
                StatusCodes.Status429TooManyRequests,
                "Too Many Requests",
                cooldown.Message,
                new Dictionary<string, object?>
                {
                    ["retryAfterSeconds"] = cooldown.RetryAfterSeconds,
                    ["message"] = cooldown.Message
                }),
            SteamApiException => (
                StatusCodes.Status503ServiceUnavailable,
                "Service Unavailable",
                SteamApiException.UserMessage,
                null),
            _ => (null, string.Empty, string.Empty, null)
        };
    }
}
