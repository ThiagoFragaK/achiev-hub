using achiev_hub.Server.Application.Common;
using achiev_hub.Server.Application.Goals;
using achiev_hub.Server.Application.Goals.Interfaces;
using achiev_hub.Server.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace achiev_hub.Server.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/goals")]
public class GoalsController : ApiControllerBase
{
    private readonly IGoalService _goalService;

    public GoalsController(IGoalService goalService)
    {
        _goalService = goalService;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResultDto<GoalDto>>> GetAll(
        [FromQuery] GoalStatus? status,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 15,
        [FromQuery] int? appId = null,
        [FromQuery] decimal? minCompletion = null,
        [FromQuery] decimal? minEndGoal = null,
        CancellationToken cancellationToken = default)
    {
        if (ResolveUserId() is not int userId)
        {
            return Ok(PagedResultDto<GoalDto>.Empty(pageSize <= 0 ? 15 : pageSize));
        }

        var filters = new GoalListFilterDto
        {
            Status = status,
            AppId = appId,
            MinCompletion = minCompletion,
            MinEndGoal = minEndGoal
        };

        return Ok(await _goalService.GetForUserAsync(userId, page, pageSize, filters, cancellationToken));
    }

    [HttpGet("filter-games")]
    public async Task<ActionResult<IReadOnlyList<GoalFilterGameDto>>> GetFilterGames(
        [FromQuery] GoalStatus? status,
        CancellationToken cancellationToken)
    {
        if (ResolveUserId() is not int userId)
        {
            return Ok(Array.Empty<GoalFilterGameDto>());
        }

        return Ok(await _goalService.GetFilterGamesAsync(userId, status, cancellationToken));
    }

    [HttpGet("eligible-games")]
    public async Task<ActionResult<IReadOnlyList<EligibleGameDto>>> GetEligibleGames(
        [FromQuery] string? q,
        CancellationToken cancellationToken)
    {
        if (ResolveUserId() is not int userId)
        {
            return Ok(Array.Empty<EligibleGameDto>());
        }

        return Ok(await _goalService.GetEligibleGamesAsync(userId, q, cancellationToken));
    }

    [HttpGet("completed-series")]
    public async Task<ActionResult<GoalsCompletedSeriesDto>> GetCompletedSeries(CancellationToken cancellationToken)
    {
        if (ResolveUserId() is not int userId)
        {
            return Ok(new GoalsCompletedSeriesDto());
        }

        return Ok(await _goalService.GetCompletedSeriesAsync(userId, cancellationToken));
    }

    [HttpGet("unacknowledged-completed")]
    public async Task<ActionResult<IReadOnlyList<UnacknowledgedCompletedGoalDto>>> GetUnacknowledgedCompleted(
        CancellationToken cancellationToken)
    {
        if (ResolveUserId() is not int userId)
        {
            return Ok(Array.Empty<UnacknowledgedCompletedGoalDto>());
        }

        return Ok(await _goalService.GetUnacknowledgedCompletedAsync(userId, cancellationToken));
    }

    [HttpPost("acknowledge")]
    public async Task<IActionResult> Acknowledge(CancellationToken cancellationToken)
    {
        if (ResolveUserId() is not int userId)
        {
            return Unauthorized();
        }

        try
        {
            await _goalService.AcknowledgeCompletedAsync(userId, cancellationToken);
            return NoContent();
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    [HttpGet("by-game/{appId:int}")]
    public async Task<ActionResult<GoalDto>> GetActiveByGame(int appId, CancellationToken cancellationToken)
    {
        if (ResolveUserId() is not int userId)
        {
            return NotFound(new { message = "No active goal for this game." });
        }

        var goal = await _goalService.GetActiveByAppIdAsync(userId, appId, cancellationToken);
        if (goal is null)
        {
            return NotFound(new { message = "No active goal for this game." });
        }

        return Ok(goal);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<GoalDto>> GetById(int id, CancellationToken cancellationToken)
    {
        if (ResolveUserId() is not int userId)
        {
            return Unauthorized();
        }

        try
        {
            return Ok(await _goalService.GetByIdAsync(userId, id, cancellationToken));
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    [HttpPost]
    public async Task<ActionResult<GoalDto>> Create(CreateGoalRequest request, CancellationToken cancellationToken)
    {
        if (ResolveUserId() is not int userId)
        {
            return Unauthorized();
        }

        try
        {
            var created = await _goalService.CreateAsync(userId, request, cancellationToken);
            return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<GoalDto>> Update(int id, UpdateGoalRequest request, CancellationToken cancellationToken)
    {
        if (ResolveUserId() is not int userId)
        {
            return Unauthorized();
        }

        try
        {
            return Ok(await _goalService.UpdateAsync(userId, id, request, cancellationToken));
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    [HttpGet("{id:int}/achievements")]
    public async Task<ActionResult<IReadOnlyList<GoalAchievementDetailDto>>> GetAchievements(
        int id,
        CancellationToken cancellationToken)
    {
        if (ResolveUserId() is not int userId)
        {
            return Unauthorized();
        }

        try
        {
            return Ok(await _goalService.GetAchievementsAsync(userId, id, cancellationToken));
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    [HttpPost("{id:int}/achievements")]
    public async Task<ActionResult<GoalDto>> AttachAchievements(
        int id,
        AttachGoalAchievementsRequest request,
        CancellationToken cancellationToken)
    {
        if (ResolveUserId() is not int userId)
        {
            return Unauthorized();
        }

        try
        {
            return Ok(await _goalService.AttachAchievementsAsync(userId, id, request, cancellationToken));
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    [HttpDelete("{id:int}/achievements/{achievementId:int}")]
    public async Task<ActionResult<GoalDto>> DetachAchievement(
        int id,
        int achievementId,
        CancellationToken cancellationToken)
    {
        if (ResolveUserId() is not int userId)
        {
            return Unauthorized();
        }

        try
        {
            return Ok(await _goalService.DetachAchievementAsync(userId, id, achievementId, cancellationToken));
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    [HttpPut("{id:int}/achievements")]
    public async Task<ActionResult<GoalDto>> ReplaceAchievements(
        int id,
        ReplaceGoalAchievementsRequest request,
        CancellationToken cancellationToken)
    {
        if (ResolveUserId() is not int userId)
        {
            return Unauthorized();
        }

        try
        {
            return Ok(await _goalService.ReplaceAchievementsAsync(userId, id, request, cancellationToken));
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    [HttpPost("{id:int}/abandon")]
    public async Task<ActionResult<GoalDto>> Abandon(int id, CancellationToken cancellationToken)
    {
        if (ResolveUserId() is not int userId)
        {
            return Unauthorized();
        }

        try
        {
            return Ok(await _goalService.AbandonAsync(userId, id, cancellationToken));
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    [HttpPost("{id:int}/reopen")]
    public async Task<ActionResult<GoalDto>> Reopen(int id, CancellationToken cancellationToken)
    {
        if (ResolveUserId() is not int userId)
        {
            return Unauthorized();
        }

        try
        {
            return Ok(await _goalService.ReopenAsync(userId, id, cancellationToken));
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        if (ResolveUserId() is not int userId)
        {
            return Unauthorized();
        }

        try
        {
            await _goalService.DeleteAsync(userId, id, cancellationToken);
            return NoContent();
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }
}
