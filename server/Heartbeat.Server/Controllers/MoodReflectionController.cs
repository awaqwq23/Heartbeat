using Heartbeat.Core.DTOs.Reflections;
using Heartbeat.Server.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Heartbeat.Server.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/reflections")]
public sealed class MoodReflectionController(
    MoodReflectionService service,
    ICurrentUserService currentUser) : ControllerBase
{
    [HttpGet("daily")]
    public async Task<ActionResult<DailyMoodReflectionResponse>> Daily(
        [FromQuery] long deviceId,
        [FromQuery] DateOnly date,
        [FromQuery] bool includeUnselected = false,
        CancellationToken ct = default)
    {
        var result = await service.GetDailyAsync(
            currentUser.GetUserId(), deviceId, date, includeUnselected, ct);
        return result == null ? NotFound() : result;
    }

    [HttpPut("{id:long}")]
    public async Task<ActionResult<MoodReflectionItem>> Save(
        long id, [FromBody] SaveMoodReflectionRequest request, CancellationToken ct = default)
    {
        try
        {
            var result = await service.SaveAsync(currentUser.GetUserId(), id, request, ct);
            return result == null ? NotFound() : result;
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }
}
