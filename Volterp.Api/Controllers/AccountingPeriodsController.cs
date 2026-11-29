using Volterp.Application.DTOs.AccountingPeriodDtos;

namespace Volterp.Api.Controllers;

[ApiController]
[Route("api/accounting-periods")]
[Authorize]
public class AccountingPeriodsController(IServiceManager serviceManager) : BaseController
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<AccountingPeriodDto>>> GetAccountingPeriods(
        [FromQuery] PaginationParameters pagination,
        CancellationToken ct = default)
    {
        EnsureTenant();
        var result = await serviceManager.AccountingPeriods
            .GetAllAsync(pagination.PageNumber, pagination.PageSize, GetCurrentUserCompanyId(), ct);

        return Ok(result);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<AccountingPeriodDto>> GetAccountingPeriod(Guid id, CancellationToken ct = default)
    {
        EnsureTenant();
        var result = await serviceManager.AccountingPeriods.GetByIdAsync(id, GetCurrentUserCompanyId(), ct);

        return result.Match<ActionResult<AccountingPeriodDto>>(
            error => BadRequest(new ErrorResponse(error.Message)),
            period => period is null
                ? NotFound(new ErrorResponse(Volterp.Application.Helpers.Constants.AccountingPeriodNotFoundMessage))
                : Ok(period));
    }

    [HttpPost]
    [Authorize(Roles = "Admin,SuperAdmin")]
    public async Task<ActionResult<AccountingPeriodDto>> CreateAccountingPeriod(
        [FromBody] CreateAccountingPeriodRequest request,
        CancellationToken ct = default)
    {
        var companyId = GetCurrentUserCompanyId();
        var userId = GetCurrentUserId();
        var result = await serviceManager.AccountingPeriods.CreateAsync(request, companyId, userId, ct);

        return result.Match<ActionResult<AccountingPeriodDto>>(
            error => BadRequest(new ErrorResponse(error.Message)),
            period => CreatedAtAction(nameof(GetAccountingPeriod), new { id = period.Id }, period));
    }

    [HttpPost("{id}/close")]
    [Authorize(Roles = "Admin,SuperAdmin")]
    public async Task<ActionResult<AccountingPeriodDto>> CloseAccountingPeriod(Guid id, CancellationToken ct = default)
    {
        var companyId = GetCurrentUserCompanyId();
        var userId = GetCurrentUserId();
        var result = await serviceManager.AccountingPeriods.CloseAsync(id, companyId, userId, ct);

        return result.Match<ActionResult<AccountingPeriodDto>>(
            error => BadRequest(new ErrorResponse(error.Message)),
            period => Ok(period));
    }

    [HttpPost("{id}/reopen")]
    [Authorize(Roles = "Admin,SuperAdmin")]
    public async Task<ActionResult<AccountingPeriodDto>> ReopenAccountingPeriod(Guid id,
        [FromBody] ReopenAccountingPeriodRequest request,
        CancellationToken ct = default)
    {
        var companyId = GetCurrentUserCompanyId();
        var userId = GetCurrentUserId();
        var result = await serviceManager.AccountingPeriods.ReopenAsync(id, request, companyId, userId, ct);

        return result.Match<ActionResult<AccountingPeriodDto>>(
            error => BadRequest(new ErrorResponse(error.Message)),
            period => Ok(period));
    }
}
