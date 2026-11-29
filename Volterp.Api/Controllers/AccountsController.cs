using Volterp.Api.Authorization;
using Volterp.Application.DTOs.AccountDtos;

namespace Volterp.Api.Controllers;

[ApiController]
[Route("api/accounts")]
[Authorize]
public class AccountsController(IServiceManager serviceManager) : BaseController
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<AccountDto>>> GetAllAccounts(
        [FromQuery] PaginationParameters pagination,
        CancellationToken ct = default)
    {
        EnsureTenant();
        var result = await serviceManager
            .Accounts
            .GetAllAsync(pagination.PageNumber, pagination.PageSize, ct);

        return Ok(result);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<AccountDto>> GetAccount(Guid id, CancellationToken ct = default)
    {
        EnsureTenant();
        var result = await serviceManager.Accounts.GetByIdAsync(id, ct);

        return result.Match<ActionResult<AccountDto>>(
            error => BadRequest(new ErrorResponse(error.Message)),
            account => account is null
                ? NotFound(new ErrorResponse("Account not found."))
                : Ok(account));
    }

    [HttpPost]
    [Authorize(Policy = PermissionPolicies.AccountingWrite, Roles = "Admin,SuperAdmin")]
    public async Task<ActionResult<AccountDto>> CreateAccount([FromBody] CreateAccountRequest request,
        CancellationToken ct = default)
    {
        var companyId = GetCurrentUserCompanyId();
        var userId = GetCurrentUserId();
        var result = await serviceManager.Accounts.CreateAsync(request, companyId, userId, ct);

        return result.Match<ActionResult<AccountDto>>(
            error => BadRequest(new ErrorResponse(error.Message)),
            account => CreatedAtAction(nameof(GetAccount), new { id = account.Id }, account));
    }

    [HttpPut("{id}")]
    [Authorize(Policy = PermissionPolicies.AccountingWrite, Roles = "Admin,SuperAdmin")]
    public async Task<ActionResult<AccountDto>> UpdateAccount(Guid id, [FromBody] UpdateAccountRequest request,
        CancellationToken ct = default)
    {
        var companyId = GetCurrentUserCompanyId();
        var userId = GetCurrentUserId();
        var result = await serviceManager.Accounts.UpdateAsync(id, request, companyId, userId, ct);

        return result.Match<ActionResult<AccountDto>>(
            error => BadRequest(new ErrorResponse(error.Message)),
            account => Ok(account));
    }

    [HttpDelete("{id}")]
    [Authorize(Policy = PermissionPolicies.AccountingDelete, Roles = "Admin,SuperAdmin")]
    public async Task<ActionResult> DeleteAccount(Guid id, CancellationToken ct = default)
    {
        var companyId = GetCurrentUserCompanyId();
        var result = await serviceManager.Accounts.DeleteAsync(id, companyId, ct);

        return result.Match<ActionResult>(
            error => BadRequest(new ErrorResponse(error.Message)),
            _ => NoContent());
    }
}
