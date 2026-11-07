using Volterp.Application.DTOs.JournalEntryDtos;

namespace Volterp.Api.Controllers;

[ApiController]
[Route("api/journal-entries")]
[Authorize]
public class JournalEntriesController(IServiceManager serviceManager) : BaseController
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<JournalEntryDto>>> GetAllJournalEntries(
        [FromQuery] PaginationParameters pagination,
        CancellationToken ct = default)
    {
        EnsureTenant();
        var result = await serviceManager
            .JournalEntries
            .GetAllAsync(pagination.PageNumber, pagination.PageSize, ct);

        return Ok(result);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<JournalEntryDto>> GetJournalEntry(Guid id, CancellationToken ct = default)
    {
        EnsureTenant();
        var result = await serviceManager.JournalEntries.GetByIdAsync(id, ct);

        return result.Match<ActionResult<JournalEntryDto>>(
            error => BadRequest(new ErrorResponse(error.Message)),
            entry => entry is null
                ? NotFound(new ErrorResponse(Volterp.Application.Helpers.Constants.JournalEntryNotFoundMessage))
                : Ok(entry));
    }

    [HttpPost]
    [Authorize(Roles = "Admin,SuperAdmin")]
    public async Task<ActionResult<JournalEntryDto>> CreateJournalEntry(
        [FromBody] CreateJournalEntryRequest request,
        CancellationToken ct = default)
    {
        var companyId = GetCurrentUserCompanyId();
        var userId = GetCurrentUserId();
        var result = await serviceManager.JournalEntries.CreateAsync(request, companyId, userId, ct);

        return result.Match<ActionResult<JournalEntryDto>>(
            error => BadRequest(new ErrorResponse(error.Message)),
            entry => CreatedAtAction(nameof(GetJournalEntry), new { id = entry.Id }, entry));
    }

    [HttpPut("{id}")]
    [Authorize(Roles = "Admin,SuperAdmin")]
    public async Task<ActionResult<JournalEntryDto>> UpdateJournalEntry(Guid id,
        [FromBody] UpdateJournalEntryRequest request,
        CancellationToken ct = default)
    {
        var companyId = GetCurrentUserCompanyId();
        var userId = GetCurrentUserId();
        var result = await serviceManager.JournalEntries.UpdateAsync(id, request, companyId, userId, ct);

        return result.Match<ActionResult<JournalEntryDto>>(
            error => BadRequest(new ErrorResponse(error.Message)),
            entry => Ok(entry));
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "Admin,SuperAdmin")]
    public async Task<ActionResult> DeleteJournalEntry(Guid id, CancellationToken ct = default)
    {
        var companyId = GetCurrentUserCompanyId();
        var result = await serviceManager.JournalEntries.DeleteAsync(id, companyId, ct);

        return result.Match<ActionResult>(
            error => BadRequest(new ErrorResponse(error.Message)),
            _ => NoContent());
    }

    [HttpPost("{id}/reverse")]
    [Authorize(Roles = "Admin,SuperAdmin")]
    public async Task<ActionResult<JournalEntryDto>> ReverseJournalEntry(Guid id, CancellationToken ct = default)
    {
        var companyId = GetCurrentUserCompanyId();
        var userId = GetCurrentUserId();
        var result = await serviceManager.JournalEntries.ReverseAsync(id, companyId, userId, ct);

        return result.Match<ActionResult<JournalEntryDto>>(
            error => BadRequest(new ErrorResponse(error.Message)),
            entry => CreatedAtAction(nameof(GetJournalEntry), new { id = entry.Id }, entry));
    }
}
